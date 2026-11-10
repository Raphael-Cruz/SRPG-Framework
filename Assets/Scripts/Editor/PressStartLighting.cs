using System.Linq;
using Title;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Tools > Title > Press Start - Cinematic Lighting (with PressStartScene open)
/// Rebuilds the title screen's lighting rig exactly as it was tuned against screenshots of this chapel:
/// a dark nave, the end stained glass lit from behind (it is translucent) as the main light, warm firelight at the
/// column feet, a warm shaft and god rays coming down the aisle, a thin near-black haze, and a warm graded image.
/// Everything lives under "TitleRig" (switch it off to see the chapel's own light). The positions are this chapel's
/// (floor at y 30.8, end window at z -8.2, camera at z 12.5), so this tool is for PressStartScene only.
/// Running it again renames the current "TitleRig" to "TitleRig (old)", switches it off and builds a new one.
/// </summary>
public static class PressStartLighting
{
    const string Dir = "Assets/Title";

    [MenuItem("Tools/Title/Press Start - Cinematic Lighting")]
    static void Apply()
    {
        Scene scene = SceneManager.GetActiveScene();
        var screen = Object.FindAnyObjectByType<PressStartScreen>();
        if (screen == null || scene.name != "PressStartScene") { EditorUtility.DisplayDialog("Title lighting", "Open PressStartScene first.", "OK"); return; }

        foreach (var r in scene.GetRootGameObjects())
        {
            if (r.name == "TitleRig") { Undo.RecordObject(r, "Title lighting"); r.name = "TitleRig (old)"; r.SetActive(false); }
            else if (r.name.StartsWith("TitleLighting") && r.activeSelf) { Undo.RecordObject(r, "Title lighting"); r.SetActive(false); }   // first attempts
        }
        var root = new GameObject("TitleRig");
        Undo.RegisterCreatedObjectUndo(root, "Title lighting");

        // ---- world
        RenderSettings.ambientIntensity = 0.6f;
        RenderSettings.reflectionIntensity = 0.5f;
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.012f; RenderSettings.fogColor = new Color(0.06f, 0.04f, 0.03f);
        // sun/moon at half of the chapel's own value (kept in the record of the first run, when there is one)
        var rec = Object.FindObjectsByType<TitleLightingRecord>(FindObjectsInactive.Include).FirstOrDefault(x => x.valid);
        if (rec != null) for (int i = 0; i < rec.lights.Count; i++) if (rec.lights[i] != null) rec.lights[i].intensity = rec.intensities[i] * 0.5f;
        // the chapel's cold vault fills become a dim warm glow
        foreach (var l in Object.FindObjectsByType<Light>()) if (l.name == "VaultFill") { Undo.RecordObject(l, "Title lighting"); l.intensity = 1.5f; l.color = new Color(1f, 0.72f, 0.5f); }
        // the magenta ritual fires in the hanging censers don't belong on the title screen
        foreach (var go in scene.GetRootGameObjects()) if (go.name == "CFXR Fire (3)" || go.name == "CFXR Fire (4)") { Undo.RecordObject(go, "Title lighting"); go.SetActive(false); }

        // ---- lights
        var key = MakeLight(root.transform, "WindowShaft", LightType.Spot, new Vector3(0f, 38.6f, -6.6f), new Color(1f, 0.62f, 0.32f), 700f, 30f);
        key.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 30.8f, 5f) - key.transform.position);
        key.spotAngle = 50f; key.innerSpotAngle = 20f; key.shadows = LightShadows.Soft; key.shadowStrength = 1f;
        MakeLight(root.transform, "WindowGlow", LightType.Point, new Vector3(0f, 34.2f, -2.2f), new Color(1f, 0.58f, 0.3f), 25f, 10f);
        foreach (float y in new[] { 33f, 36.5f, 39f })      // behind the translucent stained glass
            MakeLight(root.transform, "GlassBack_" + y, LightType.Point, new Vector3(0f, y, -9.3f), new Color(1f, 0.6f, 0.25f), 45f, 6f);
        int k = 0;
        foreach (float z in new[] { 9.5f, 4.5f, -0.5f })
            foreach (float x in new[] { -3.6f, 3.6f })
            {
                var f = MakeLight(root.transform, "Fire_" + k, LightType.Point, new Vector3(x, 32.4f, z), new Color(1f, 0.48f, 0.18f), 4.5f, 7.5f);
                var fl = f.gameObject.AddComponent<FireFlicker>(); fl.baseIntensity = 4.5f; fl.amount = 0.25f;
                if (k < 2) f.shadows = LightShadows.Soft;
                k++;
            }
        MakeLight(root.transform, "FrontFill", LightType.Point, new Vector3(0f, 34.5f, 12f), new Color(1f, 0.6f, 0.38f), 5f, 14f);

        // ---- look
        System.IO.Directory.CreateDirectory(Dir);
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Dir + "/TitleLook.asset");
        if (profile == null) { profile = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(profile, Dir + "/TitleLook.asset"); }
        Set<Tonemapping>(profile, c => c.mode.Override(TonemappingMode.ACES));
        Set<ColorAdjustments>(profile, c => { c.postExposure.Override(0.2f); c.contrast.Override(15f); c.saturation.Override(-15f); c.colorFilter.Override(new Color(1f, 0.95f, 0.88f)); });
        Set<SplitToning>(profile, c => { c.shadows.Override(new Color(0.45f, 0.45f, 0.5f)); c.highlights.Override(new Color(0.75f, 0.6f, 0.45f)); c.balance.Override(0f); });
        Set<LiftGammaGain>(profile, c => { c.lift.Override(new Vector4(1f, 1f, 1f, 0f)); c.gamma.Override(new Vector4(1f, 1f, 1f, 0f)); c.gain.Override(new Vector4(1f, 1f, 1f, 0f)); });
        Set<Bloom>(profile, c => { c.threshold.Override(0.95f); c.intensity.Override(0.8f); c.scatter.Override(0.75f); c.tint.Override(new Color(1f, 0.75f, 0.5f)); });
        Set<Vignette>(profile, c => { c.intensity.Override(0.35f); c.smoothness.Override(0.5f); c.color.Override(Color.black); });
        Set<FilmGrain>(profile, c => { c.type.Override(FilmGrainLookup.Thin1); c.intensity.Override(0.12f); c.response.Override(0.8f); });
        EditorUtility.SetDirty(profile);
        var vgo = new GameObject("TitleLookVolume"); vgo.transform.SetParent(root.transform, false);
        var vol = vgo.AddComponent<Volume>(); vol.isGlobal = true; vol.priority = 100f; vol.sharedProfile = profile;
        var cam = Camera.main;
        if (cam != null)
        {
            var data = cam.GetComponent<UniversalAdditionalCameraData>();
            if (data != null) { Undo.RecordObject(data, "Title lighting"); data.renderPostProcessing = true; }
            cam.allowHDR = true;
        }

        // ---- camera pose down the nave, god rays from the end window toward it, dust in the aisle
        Transform title = screen.transform;
        Transform pose = screen.cameraPose;
        if (pose != null)
        {
            Undo.RecordObject(pose, "Title lighting");
            Vector3 p = new Vector3(0f, 32.3f, 12.5f);
            pose.SetPositionAndRotation(p, Quaternion.LookRotation(new Vector3(0f, 34.3f, -6f) - p));
            if (cam != null) { cam.transform.SetPositionAndRotation(pose.position, pose.rotation); cam.fieldOfView = 58f; }
        }
        var oldRays = title.Find("GodRays");
        if (oldRays != null) { oldRays.name = "GodRays (old)"; oldRays.gameObject.SetActive(false); }
        var rayMat = AssetDatabase.LoadAssetAtPath<Material>(Dir + "/GodRay.mat");
        if (rayMat != null && pose != null)
        {
            rayMat.SetColor("_BaseColor", new Color(1.7f, 0.9f, 0.38f, 1f)); EditorUtility.SetDirty(rayMat);
            var group = new GameObject("GodRays").transform; group.SetParent(title, false);
            var rnd = new System.Random(3);
            for (int i = 0; i < 7; i++)
            {
                float u = (i / 6f) * 2f - 1f;
                Vector3 start = new Vector3(u * 1.6f, 37.2f + (float)rnd.NextDouble() * 1.2f, -7.9f);
                Vector3 end = new Vector3(u * 7.5f + ((float)rnd.NextDouble() - 0.5f), 30.85f, -1f + (float)rnd.NextDouble() * 4f);
                Vector3 d = end - start; float len = d.magnitude; Vector3 up = d / len;
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(q.GetComponent<Collider>());
                q.name = "Ray" + i; q.transform.SetParent(group, false);
                q.transform.position = (start + end) * 0.5f;
                Vector3 toCam = pose.position - q.transform.position; toCam -= Vector3.Project(toCam, up);
                q.transform.rotation = Quaternion.LookRotation(-toCam.normalized, -up);
                q.transform.localScale = new Vector3(1.3f + 1.4f * (float)rnd.NextDouble(), len, 1f);
                var r = q.GetComponent<MeshRenderer>(); r.sharedMaterial = rayMat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            }
        }
        var dust = title.Find("Dust");
        if (dust != null)
        {
            dust.position = new Vector3(0f, 34f, 1f); dust.rotation = Quaternion.identity;
            var sh = dust.GetComponent<ParticleSystem>().shape; sh.scale = new Vector3(7f, 6f, 14f);
        }

        // ---- the screen
        Undo.RecordObject(screen, "Title lighting");
        screen.vignetteStrength = 0.18f; screen.pressStartY = 0.12f; screen.logoHeight = 0.47f; screen.logoY = 0.6f;
        if (screen.logo == null)
            screen.logo = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Logo/Logo.png").OfType<Sprite>().OrderByDescending(s => s.rect.width * s.rect.height).FirstOrDefault();
        EditorUtility.SetDirty(screen);

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[TitleLighting] 'TitleRig' rebuilt (tuned values). Save the scene (Ctrl+S).", root);
    }

    static Light MakeLight(Transform parent, string name, LightType type, Vector3 pos, Color color, float intensity, float range)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var l = go.AddComponent<Light>();
        l.type = type; l.color = color; l.intensity = intensity; l.range = range;
        l.lightmapBakeType = LightmapBakeType.Realtime;
        l.shadows = LightShadows.None;
        return l;
    }

    static void Set<T>(VolumeProfile p, System.Action<T> setup) where T : VolumeComponent
    {
        if (!p.TryGet(out T c)) { c = p.Add<T>(true); AssetDatabase.AddObjectToAsset(c, p); }
        c.active = true;
        setup(c);
        EditorUtility.SetDirty(c);
    }
}
