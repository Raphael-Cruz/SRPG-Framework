using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Late-afternoon mood for Kirkestrand: low warm sun, dusky trilight ambient, light haze and a warmed copy of the sky.
/// Works on the open Kirkestrand scene (left unsaved, with Undo). The day values are written to
/// LightingBackups/kirkestrand_day.json the first time, and "Restore Day" puts them back.
/// </summary>
public static class KirkestrandDusk
{
    const string ScenePath = "Assets/Scenes/Kirkestrand.unity";
    const string SkyFolder = "Assets/Art/Kirkestrand/Lighting";
    const string DuskSky = SkyFolder + "/M_Kirk_DuskSky.mat";

    // tuned by looking at the slums street renders
    public static float SunElevation = 7f;
    public static Color SunColor = new Color(1f, 0.58f, 0.32f);
    public static float SunIntensity = 1.35f;
    public static Color AmbSky = new Color(0.30f, 0.29f, 0.38f);
    public static Color AmbEquator = new Color(0.30f, 0.22f, 0.18f);
    public static Color AmbGround = new Color(0.07f, 0.055f, 0.045f);
    public static Color FogColor = new Color(0.47f, 0.38f, 0.36f);
    public static float FogDensity = 0.006f;
    public static Color SkyTint = new Color(0.66f, 0.50f, 0.40f);
    public static float SkyExposure = 0.8f;

    [System.Serializable]
    class DayValues
    {
        public Vector3 sunEuler; public Color sunColor; public float sunIntensity;
        public AmbientMode ambientMode; public Color ambSky, ambEq, ambGround; public float ambIntensity;
        public bool fog; public FogMode fogMode; public Color fogColor; public float fogDensity;
        public string skyboxPath; public float reflectionIntensity;
    }

    static string BackupFile => Path.Combine(Directory.GetParent(Application.dataPath).FullName, "LightingBackups", "kirkestrand_day.json");

    [MenuItem("Tools/Kirkestrand/Lighting/Apply Dusk")]
    public static void ApplyMenu() { Debug.Log("[KirkestrandDusk] " + Apply()); }

    [MenuItem("Tools/Kirkestrand/Lighting/Restore Day")]
    public static void RestoreMenu() { Debug.Log("[KirkestrandDusk] " + Restore()); }

    static Light Sun(Scene scene)
    {
        if (RenderSettings.sun && RenderSettings.sun.gameObject.scene == scene) return RenderSettings.sun;
        foreach (var r in scene.GetRootGameObjects())
            foreach (var l in r.GetComponentsInChildren<Light>(true))
                if (l.type == LightType.Directional) return l;
        return null;
    }

    public static string Apply()
    {
        var scene = SceneManager.GetSceneByPath(ScenePath);
        if (!scene.isLoaded) return "Kirkestrand is not open";
        if (SceneManager.GetActiveScene() != scene) SceneManager.SetActiveScene(scene);   // RenderSettings belong to the active scene
        var sun = Sun(scene); if (!sun) return "no directional light";

        if (!File.Exists(BackupFile))
        {
            var d = new DayValues
            {
                sunEuler = sun.transform.eulerAngles, sunColor = sun.color, sunIntensity = sun.intensity,
                ambientMode = RenderSettings.ambientMode, ambSky = RenderSettings.ambientSkyColor, ambEq = RenderSettings.ambientEquatorColor,
                ambGround = RenderSettings.ambientGroundColor, ambIntensity = RenderSettings.ambientIntensity,
                fog = RenderSettings.fog, fogMode = RenderSettings.fogMode, fogColor = RenderSettings.fogColor, fogDensity = RenderSettings.fogDensity,
                skyboxPath = RenderSettings.skybox ? AssetDatabase.GetAssetPath(RenderSettings.skybox) : "", reflectionIntensity = RenderSettings.reflectionIntensity,
            };
            Directory.CreateDirectory(Path.GetDirectoryName(BackupFile));
            File.WriteAllText(BackupFile, JsonUtility.ToJson(d, true));
        }

        Undo.RecordObject(sun.transform, "Kirkestrand dusk");
        Undo.RecordObject(sun, "Kirkestrand dusk");
        var e = sun.transform.eulerAngles;
        sun.transform.rotation = Quaternion.Euler(SunElevation, e.y, 0f);
        sun.useColorTemperature = false;
        sun.color = SunColor; sun.intensity = SunIntensity;

        var renderSettings = GetRenderSettingsObject();
        if (renderSettings) Undo.RecordObject(renderSettings, "Kirkestrand dusk");
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = AmbSky; RenderSettings.ambientEquatorColor = AmbEquator; RenderSettings.ambientGroundColor = AmbGround;
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogColor = FogColor; RenderSettings.fogDensity = FogDensity;
        RenderSettings.skybox = SkyMaterial();
        RenderSettings.sun = sun;
        DynamicGI.UpdateEnvironment();

        EditorSceneManager.MarkSceneDirty(scene);
        return $"dusk applied (sun {SunElevation}° {SunIntensity}, fog {FogDensity}); day values in {BackupFile}";
    }

    public static string Restore()
    {
        var scene = SceneManager.GetSceneByPath(ScenePath);
        if (!scene.isLoaded) return "Kirkestrand is not open";
        if (!File.Exists(BackupFile)) return "no day backup";
        if (SceneManager.GetActiveScene() != scene) SceneManager.SetActiveScene(scene);
        var d = JsonUtility.FromJson<DayValues>(File.ReadAllText(BackupFile));
        var sun = Sun(scene);
        if (sun)
        {
            Undo.RecordObject(sun.transform, "Kirkestrand day"); Undo.RecordObject(sun, "Kirkestrand day");
            sun.transform.eulerAngles = d.sunEuler; sun.color = d.sunColor; sun.intensity = d.sunIntensity;
        }
        var renderSettings = GetRenderSettingsObject();
        if (renderSettings) Undo.RecordObject(renderSettings, "Kirkestrand day");
        RenderSettings.ambientMode = d.ambientMode; RenderSettings.ambientSkyColor = d.ambSky; RenderSettings.ambientEquatorColor = d.ambEq;
        RenderSettings.ambientGroundColor = d.ambGround; RenderSettings.ambientIntensity = d.ambIntensity;
        RenderSettings.fog = d.fog; RenderSettings.fogMode = d.fogMode; RenderSettings.fogColor = d.fogColor; RenderSettings.fogDensity = d.fogDensity;
        RenderSettings.skybox = string.IsNullOrEmpty(d.skyboxPath) ? null : AssetDatabase.LoadAssetAtPath<Material>(d.skyboxPath);
        RenderSettings.reflectionIntensity = d.reflectionIntensity;
        DynamicGI.UpdateEnvironment();
        EditorSceneManager.MarkSceneDirty(scene);
        return "day restored";
    }

    /// Our own warmed copy of the day sky, so the shared pack material stays untouched.
    static Material SkyMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(DuskSky);
        if (!m)
        {
            var src = RenderSettings.skybox;
            if (!src || src.name == "M_Kirk_DuskSky") return src;
            if (!AssetDatabase.IsValidFolder("Assets/Art/Kirkestrand")) AssetDatabase.CreateFolder("Assets/Art", "Kirkestrand");
            if (!AssetDatabase.IsValidFolder(SkyFolder)) AssetDatabase.CreateFolder("Assets/Art/Kirkestrand", "Lighting");
            m = new Material(src) { name = "M_Kirk_DuskSky" };
            AssetDatabase.CreateAsset(m, DuskSky);
        }
        if (m.HasProperty("_Tint")) m.SetColor("_Tint", SkyTint);
        if (m.HasProperty("_Exposure")) m.SetFloat("_Exposure", SkyExposure);
        EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m);
        return m;
    }

    static Object GetRenderSettingsObject()
    {
        var mi = typeof(RenderSettings).GetMethod("GetRenderSettings", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        return mi != null ? mi.Invoke(null, null) as Object : null;
    }
}
