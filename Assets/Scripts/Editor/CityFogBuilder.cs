using System.IO;
using ForestIntro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Tools > Cutscenes > Forest Intro - Fog Only Over The City
/// Unity's fog covers the whole view (it has no radius). This replaces it, during the forest intro, with banks of mist
/// that sit only over Kirkestrand: a particle system of very large, soft, slowly drifting mist cards spread over the
/// city's area (taken from the CityVista meshes). The forest and the mountains stay clear.
/// Build-safe: the mist texture and material are saved as assets and used by the particle system in the scene.
/// Running it again rebuilds "CityFog" (the old one is renamed "(old)" and switched off, never deleted).
/// </summary>
public static class CityFogBuilder
{
    const string Dir = "Assets/Cutscenes/ForestIntro/CityFog";

    [MenuItem("Tools/Cutscenes/Forest Intro - Fog Only Over The City")]
    static void Build()
    {
        Scene scene = SceneManager.GetActiveScene();
        ForestIntroDirector director = null;
        foreach (var go in scene.GetRootGameObjects())
            if (go.name == "ForestIntro" && go.activeSelf) { director = go.GetComponent<ForestIntroDirector>(); break; }
        if (director == null) { EditorUtility.DisplayDialog("City fog", "No active 'ForestIntro' in the open scene.", "OK"); return; }

        // the city area: the CityVista meshes, else the anchor
        Bounds city = default; bool found = false;
        foreach (var go in scene.GetRootGameObjects())
        {
            if (!go.activeInHierarchy || !go.name.StartsWith("CityVista") || go.name.Contains("(old)")) continue;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (!found) { city = r.bounds; found = true; } else city.Encapsulate(r.bounds);
            }
        }
        if (!found)
        {
            Transform anchor = null;
            foreach (var t in director.GetComponentsInChildren<Transform>(true)) if (t.name == "CityVistaAnchor") anchor = t;
            if (anchor == null) { EditorUtility.DisplayDialog("City fog", "No CityVista and no CityVistaAnchor found.", "OK"); return; }
            city = new Bounds(anchor.position + Vector3.up * 30f, new Vector3(500f, 60f, 500f));
        }

        Directory.CreateDirectory(Dir);
        var mat = MistMaterial();

        foreach (Transform c in director.transform)
            if (c.name == "CityFog") { Undo.RecordObject(c.gameObject, "City fog"); c.name = "CityFog (old)"; c.gameObject.SetActive(false); }

        var fogGo = new GameObject("CityFog");
        Undo.RegisterCreatedObjectUndo(fogGo, "City fog");
        fogGo.transform.SetParent(director.transform, true);
        // a layer of mist from the streets up over the roofs
        float baseY = city.min.y;
        float height = Mathf.Clamp(city.size.y * 0.6f, 25f, 90f);
        fogGo.transform.position = new Vector3(city.center.x, baseY + height * 0.5f, city.center.z);
        fogGo.transform.rotation = Quaternion.identity;

        var ps = fogGo.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        float area = city.size.x * city.size.z;
        float size = Mathf.Clamp(Mathf.Sqrt(area) * 0.22f, 60f, 220f);
        int count = Mathf.Clamp(Mathf.RoundToInt(area / (size * size) * 6f), 30, 220);

        var main = ps.main;
        main.loop = true; main.prewarm = true;
        main.duration = 60f;
        main.startLifetime = 60f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size * 1.3f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new Color(0.78f, 0.80f, 0.84f, 0.32f);
        main.maxParticles = count;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.playOnAwake = true;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;

        var em = ps.emission; em.rateOverTime = count / 60f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(city.size.x * 0.95f, height, city.size.z * 0.95f);

        // slow drift + slow turning, fade in and out over its life (no popping)
        var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f); vel.y = new ParticleSystem.MinMaxCurve(-0.1f, 0.15f); vel.z = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);
        var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.02f, 0.02f);
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        var pr = fogGo.GetComponent<ParticleSystemRenderer>();
        pr.renderMode = ParticleSystemRenderMode.Billboard;
        pr.sharedMaterial = mat;
        pr.shadowCastingMode = ShadowCastingMode.Off; pr.receiveShadows = false;
        pr.sortMode = ParticleSystemSortMode.Distance;
        pr.maxParticleSize = 5f;           // allow cards much bigger than the screen when the camera is close
        pr.minParticleSize = 0f;
        ps.Play();

        Undo.RecordObject(director, "City fog");
        director.cityFog = ps;
        director.fogOnlyOverCity = true;
        EditorUtility.SetDirty(director);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[CityFog] Mist over the city: {count} banks of ~{size:0} m over {city.size.x:0} x {city.size.z:0} m, {height:0} m high. " +
                  "The distance fog is off during the cutscene. Tune it on 'CityFog' (Start Color alpha = thickness).", fogGo);
    }

    /// <summary>URP Particles/Unlit, transparent, soft particles + camera fade, with a soft cloudy round texture.</summary>
    static Material MistMaterial()
    {
        string texPath = Dir + "/Mist.png", matPath = Dir + "/CityMist.mat";
        if (!File.Exists(texPath))
        {
            const int N = 256;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x / (N - 1f) * 2f - 1f, v = y / (N - 1f) * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float n = 0f, amp = 0.5f, f = 3f;
                    for (int o = 0; o < 4; o++) { n += amp * Mathf.PerlinNoise(x / (float)N * f + 13.1f * o, y / (float)N * f + 7.7f * o); amp *= 0.5f; f *= 2f; }
                    float edge = Mathf.Clamp01(1f - r);
                    float a = Mathf.SmoothStep(0f, 1f, edge) * Mathf.Lerp(0.55f, 1.15f, n);
                    px[y * N + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a * a));
                }
            tex.SetPixels(px); tex.Apply();
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath);
            var ti = (TextureImporter)AssetImporter.GetAtPath(texPath);
            ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.mipmapEnabled = true;
            ti.SaveAndReimport();
        }
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat != null) return mat;

        var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        mat = new Material(sh) { name = "CityMist" };
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Surface", 1f); mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;
        // soft where the mist meets the roofs, and fades out when the camera flies into it
        mat.SetFloat("_SoftParticlesEnabled", 1f); mat.EnableKeyword("_SOFTPARTICLES_ON");
        mat.SetVector("_SoftParticleFadeParams", new Vector4(0f, 1f / 25f, 0f, 0f));
        mat.SetFloat("_SoftParticlesNearFadeDistance", 0f); mat.SetFloat("_SoftParticlesFarFadeDistance", 25f);
        mat.SetFloat("_CameraFadingEnabled", 1f); mat.EnableKeyword("_FADING_ON");
        mat.SetFloat("_CameraNearFadeDistance", 15f); mat.SetFloat("_CameraFarFadeDistance", 60f);
        mat.SetVector("_CameraFadeParams", new Vector4(15f, 1f / 45f, 0f, 0f));
        AssetDatabase.CreateAsset(mat, matPath);
        return mat;
    }
}
