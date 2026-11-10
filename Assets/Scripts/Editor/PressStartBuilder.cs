using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Title;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Tools > Title > Build Press Start Scene
/// Makes "PressStartScene" as a COPY of ChapelScene (the chapel is not touched) and turns it into the title screen:
///  - characters (cultists, bishop, worshippers), Timelines, the ritual scripts and their canvases/sounds are switched
///    off (never deleted, so anything can be switched back on by hand);
///  - a "TitleCameraPose" looking down the nave at the altar and the rose window (move it to reframe);
///  - warm god rays from the rose window and dust floating in them (materials/textures saved as assets: build-safe);
///  - the PressStartScreen (logo, PRESS START in English/Portuguese, music, fade, next scene);
///  - the scene is added first in the Build Settings.
/// Running it again on an existing PressStartScene only re-applies these steps (the scene is not copied again).
/// </summary>
public static class PressStartBuilder
{
    const string ChapelPath = "Assets/Scenes/ChapelScene.unity";
    const string ScenePath = "Assets/Scenes/PressStartScene.unity";
    const string Dir = "Assets/Title";
    const string LogoPath = "Assets/Art/Logo/Logo.png";
    const string FontPath = "Assets/TextMesh Pro/Fonts/EBGaramond-VariableFont_wght SDF.asset";
    const string MusicPath = "Assets/OST/Clockwork Oath.mp3";

    [MenuItem("Tools/Title/Build Press Start Scene")]
    static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!File.Exists(ScenePath))
        {
            if (!AssetDatabase.CopyAsset(ChapelPath, ScenePath)) { EditorUtility.DisplayDialog("Press Start", "Could not copy " + ChapelPath, "OK"); return; }
            AssetDatabase.Refresh();
        }
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var log = new StringBuilder("[PressStart] " + ScenePath + "\n");

        // ---- 1. switch off the ritual: characters, timelines, ritual scripts, their canvases and sounds
        var roots = scene.GetRootGameObjects();
        foreach (var root in roots)
        {
            foreach (var anim in root.GetComponentsInChildren<Animator>(true))
            {
                if (anim.GetComponentInChildren<SkinnedMeshRenderer>(true) == null || !anim.gameObject.activeSelf) continue;
                if (anim.GetComponentsInParent<Animator>(true).Length > 1) continue;            // only the outer character
                Undo.RecordObject(anim.gameObject, "Press start"); anim.gameObject.SetActive(false);
                log.AppendLine("   off (character): " + PathOf(anim.transform));
            }
            foreach (var pd in root.GetComponentsInChildren<PlayableDirector>(true))
            {
                if (!pd.enabled) continue;
                Undo.RecordObject(pd, "Press start"); pd.playOnAwake = false; pd.enabled = false;
                log.AppendLine("   off (timeline): " + PathOf(pd.transform));
            }
            foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null || !mb.enabled) continue;
                string ns = mb.GetType().Namespace ?? "";
                if (ns != "Ritual") continue;
                Undo.RecordObject(mb, "Press start"); mb.enabled = false;
                log.AppendLine("   off (ritual script): " + mb.GetType().Name + " on " + PathOf(mb.transform));
            }
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                bool off = n == "FadeCanvas" || n == "FlashTransitionCanvas" || n == "AlleyDirector" || n == "AlleyGlobalVolume"
                           || n == "CandleExtinguish" || n == "CandleLighting" || n == "CandleReignite" || n == "Bishop_Path";
                if (!off || !t.gameObject.activeSelf) continue;
                Undo.RecordObject(t.gameObject, "Press start"); t.gameObject.SetActive(false);
                log.AppendLine("   off: " + PathOf(t));
            }
        }

        // ---- 2. title root + camera pose
        foreach (var r in scene.GetRootGameObjects())
            if (r.name == "PressStart") { Undo.RecordObject(r, "Press start"); r.name = "PressStart (old)"; r.SetActive(false); }
        var title = new GameObject("PressStart");
        Undo.RegisterCreatedObjectUndo(title, "Press start");
        var pose = new GameObject("TitleCameraPose").transform;
        pose.SetParent(title.transform, false);

        Renderer altar = Biggest(scene, n => n.Contains("altar") && !n.Contains("fire"));
        Renderer window = Highest(scene, n => n.Contains("window") || n.Contains("rose") || n.Contains("glass") || n.Contains("vitral"));
        var cam = Camera.main;
        Vector3 lookAt;
        if (altar != null)
        {
            Vector3 a = altar.bounds.center;
            float floorY = altar.bounds.min.y;
            // the nave runs from the altar towards the benches (or towards the camera if there are none)
            Vector3 benches = Centroid(scene, n => n.Contains("bench"));
            Vector3 nave = benches != Vector3.zero ? benches - a : (cam != null ? cam.transform.position - a : Vector3.back);
            nave.y = 0f; nave = nave.sqrMagnitude > 0.01f ? nave.normalized : Vector3.back;
            Vector3 camPos = a + nave * 15f; camPos.y = floorY + 1.7f;
            float lookY = window != null ? Mathf.Lerp(a.y, window.bounds.center.y, 0.45f) : a.y + 4f;
            lookAt = new Vector3(a.x, lookY, a.z);
            pose.SetPositionAndRotation(camPos, Quaternion.LookRotation(lookAt - camPos, Vector3.up));
            log.AppendLine($"   camera: 15 m down the nave from '{altar.name}', looking at the altar{(window != null ? " and '" + window.name + "'" : "")}");
        }
        else if (cam != null)
        {
            pose.SetPositionAndRotation(cam.transform.position, cam.transform.rotation);
            lookAt = cam.transform.position + cam.transform.forward * 15f;
            log.AppendLine("   camera: no altar found, the scene camera's pose is used (move TitleCameraPose to frame the shot)");
        }
        else lookAt = Vector3.forward * 15f;
        if (cam != null) { Undo.RecordObject(cam.transform, "Press start"); cam.transform.SetPositionAndRotation(pose.position, pose.rotation); }

        // ---- 3. god rays + dust
        Directory.CreateDirectory(Dir);
        Vector3 rayFrom = window != null ? window.bounds.center : lookAt + Vector3.up * 8f;
        Vector3 rayTo = altar != null ? new Vector3(pose.position.x, altar.bounds.min.y, pose.position.z) * 0.35f + altar.bounds.center * 0.65f
                                      : pose.position + pose.forward * 8f;
        rayTo.y = altar != null ? altar.bounds.min.y : rayTo.y;
        MakeGodRays(title.transform, rayFrom, rayTo, pose.position, window != null ? Mathf.Max(window.bounds.size.x, window.bounds.size.z) : 4f);
        MakeDust(title.transform, rayFrom, rayTo);

        // ---- 4. the screen
        var screen = title.AddComponent<PressStartScreen>();
        screen.cameraPose = pose;
        screen.logo = LogoSprite();
        screen.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        screen.music = AssetDatabase.LoadAssetAtPath<AudioClip>(MusicPath);
        screen.nextScene = "LogoIntro";

        // ---- 5. first in the Build Settings
        var list = EditorBuildSettings.scenes.ToList();
        list.RemoveAll(s => s.path == ScenePath);
        list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = list.ToArray();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        log.AppendLine("   logo " + (screen.logo ? "ok" : "MISSING") + ", font " + (screen.font ? "ok" : "MISSING") + ", music " + (screen.music ? screen.music.name : "MISSING") + ", next scene LogoIntro, first in Build Settings. Saved.");
        Debug.Log(log.ToString(), title);
    }

    // ------------------------------------------------------------------ god rays

    static void MakeGodRays(Transform parent, Vector3 from, Vector3 to, Vector3 camPos, float windowSize)
    {
        var mat = AdditiveMaterial("GodRay", RayTexture(), new Color(1f, 0.62f, 0.28f, 0.16f));
        var group = new GameObject("GodRays").transform;
        group.SetParent(parent, false);
        var rnd = new System.Random(5);
        Vector3 dir = (to - from); float len = dir.magnitude; dir /= Mathf.Max(0.01f, len);
        for (int i = 0; i < 6; i++)
        {
            Vector3 side = Vector3.Cross(dir, (camPos - from).normalized).normalized;
            float off = ((float)rnd.NextDouble() - 0.5f) * windowSize * 0.8f;
            Vector3 start = from + side * off;
            Vector3 end = to + side * off * 2.2f + new Vector3(((float)rnd.NextDouble() - 0.5f) * 1.5f, 0f, ((float)rnd.NextDouble() - 0.5f) * 1.5f);
            Vector3 d = end - start; float l = d.magnitude;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = "Ray" + i;
            q.transform.SetParent(group, false);
            q.transform.position = (start + end) * 0.5f;
            // long axis along the ray, face turned toward the title camera
            Vector3 up = d / l;
            Vector3 toCam = camPos - q.transform.position; toCam -= Vector3.Project(toCam, up);
            q.transform.rotation = Quaternion.LookRotation(-toCam.normalized, up);
            q.transform.localScale = new Vector3(windowSize * (0.18f + 0.22f * (float)rnd.NextDouble()), l, 1f);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        }
    }

    static void MakeDust(Transform parent, Vector3 from, Vector3 to)
    {
        var go = new GameObject("Dust");
        go.transform.SetParent(parent, false);
        go.transform.position = Vector3.Lerp(from, to, 0.55f);
        go.transform.rotation = Quaternion.LookRotation(Vector3.forward, (to - from).normalized);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true; main.prewarm = true; main.duration = 20f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(12f, 20f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.05f);
        main.startColor = new Color(1f, 0.78f, 0.5f, 0.8f);
        main.maxParticles = 600;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission; em.rateOverTime = 35f;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(4f, Mathf.Max(4f, (to - from).magnitude * 0.9f), 4f);
        var noise = ps.noise; noise.enabled = true; noise.strength = 0.08f; noise.frequency = 0.25f; noise.scrollSpeed = 0.05f;
        var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f); vel.y = new ParticleSystem.MinMaxCurve(-0.02f, 0.03f); vel.z = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = AdditiveMaterial("Dust", DotTexture(), Color.white);
        pr.shadowCastingMode = ShadowCastingMode.Off; pr.receiveShadows = false;
        ps.Play();
    }

    /// <summary>URP Particles/Unlit, additive, saved as an asset (the build keeps its shader variant).</summary>
    static Material AdditiveMaterial(string name, Texture2D tex, Color color)
    {
        string path = Dir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = name };
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f);        // additive
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.One);
        m.SetFloat("_ZWrite", 0f); m.SetFloat("_Cull", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.EnableKeyword("_BLENDMODE_ADD");
        m.renderQueue = (int)RenderQueue.Transparent;
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Texture2D RayTexture()
    {
        string path = Dir + "/GodRay.png";
        if (!File.Exists(path))
        {
            const int W = 64, H = 256;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = x / (W - 1f) * 2f - 1f, v = y / (H - 1f);
                    float across = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(u)), 2.2f);
                    float along = Mathf.SmoothStep(0f, 0.25f, v) * Mathf.SmoothStep(1f, 0.55f, v) + Mathf.SmoothStep(0.15f, 0.95f, v) * 0.6f;   // strongest near the window (top), fading to the floor
                    float streak = 0.75f + 0.25f * Mathf.PerlinNoise(x * 0.25f, 3.1f);
                    t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(across * along * streak)));
                }
            t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG()); Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path); ti.wrapMode = TextureWrapMode.Clamp; ti.alphaIsTransparency = true; ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Texture2D DotTexture()
    {
        string path = Dir + "/DustDot.png";
        if (!File.Exists(path))
        {
            const int N = 32;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x / (N - 1f) * 2f - 1f, v = y / (N - 1f) * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v)); a *= a;
                    t.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG()); Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path); ti.wrapMode = TextureWrapMode.Clamp; ti.alphaIsTransparency = true; ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    /// <summary>The user's logo sprite (their import settings are left alone; works for Single and Multiple sprite modes).</summary>
    static Sprite LogoSprite()
    {
        AssetDatabase.ImportAsset(LogoPath);
        return AssetDatabase.LoadAllAssetsAtPath(LogoPath).OfType<Sprite>().OrderByDescending(x => x.rect.width * x.rect.height).FirstOrDefault();
    }

    // ------------------------------------------------------------------ scene search helpers

    static IEnumerable<Renderer> Renderers(Scene scene) =>
        scene.GetRootGameObjects().Where(g => g.activeInHierarchy).SelectMany(g => g.GetComponentsInChildren<Renderer>()).Where(r => r.enabled && !(r is ParticleSystemRenderer));

    static Renderer Biggest(Scene scene, System.Func<string, bool> match) =>
        Renderers(scene).Where(r => match(r.name.ToLowerInvariant()) || match(r.transform.parent != null ? r.transform.parent.name.ToLowerInvariant() : ""))
                        .OrderByDescending(r => r.bounds.size.sqrMagnitude).FirstOrDefault();

    static Renderer Highest(Scene scene, System.Func<string, bool> match) =>
        Renderers(scene).Where(r => match(r.name.ToLowerInvariant()) || match(r.sharedMaterial != null ? r.sharedMaterial.name.ToLowerInvariant() : ""))
                        .OrderByDescending(r => r.bounds.center.y * 10f + r.bounds.size.magnitude).FirstOrDefault();

    static Vector3 Centroid(Scene scene, System.Func<string, bool> match)
    {
        var rs = Renderers(scene).Where(r => match(r.name.ToLowerInvariant())).ToList();
        if (rs.Count == 0) return Vector3.zero;
        Vector3 c = Vector3.zero; foreach (var r in rs) c += r.bounds.center; return c / rs.Count;
    }

    static string PathOf(Transform t)
    {
        string p = t.name;
        for (var x = t.parent; x != null; x = x.parent) p = x.name + "/" + p;
        return p;
    }
}
