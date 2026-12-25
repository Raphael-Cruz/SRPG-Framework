// The guard station of Jernborough (scene Jernborough_Office), rebuilt on 2026-12-24 after the user's picture: a brick
// railway office at dusk, with the L counter, the officer's desk, the safe, the stove and the boards.
//
// The pieces come from three models in Assets/Art/JernboroughV2/Office (Room, Furniture, Props): one object per piece, all
// in room coordinates, so each one can be moved, copied or deleted in the scene. Materials are made once and stay yours.
// Room coordinates: x along the window wall (west to east), z towards the window wall, the camera's corner at (0, 0).
//
// The scene is edited by hand after this, so there is NO menu on purpose: a second run would wipe that work.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public static class OfficeRebuild
{
    const string Dir = "Assets/Art/JernboroughV2/Office";
    const string L = "Assets/LeartesStudios/";
    public static readonly Vector3 Shift = new Vector3(-4.35f, 0f, -4.8f);   // room coordinates -> the scene's root
    static readonly string[] Models = { "Office_Room", "Office_Furniture", "Office_Props" };

    // ------------------------------------------------------------------------------------------------ materials

    internal class Def
    {
        public string tex, nrm; public Color c = Color.white; public float smooth = 0.3f, metal, nrmScale = 1f; public bool alphaSmooth, transparent, additive, unlit, both; public Color? emit; public string emitTex; public int queue;
    }

    internal static Color C(float r, float g, float b, float a = 1f) => new Color(r, g, b, a);

    internal static Dictionary<string, Def> Defs()
    {
        string wdN = "T_OF_WoodDark_N", mN = L + "MedievalLakesideTown/HDRP/Art/Textures/T_WoodTilingMaterial_N.PNG", wl = "T_OF_WoodLight", wlN = "T_OF_WoodLight_N";
        Def Wood(Color c, float s) => new Def { tex = "T_OF_WoodDark", nrm = wdN, c = c, smooth = s, alphaSmooth = true };
        Def Fine(string t, Color c, float s) => new Def { tex = t, nrm = t == wl ? wlN : mN, c = c, smooth = s, alphaSmooth = true, nrmScale = 0.7f };
        Def Flat(Color c, float s, float m = 0f) => new Def { c = c, smooth = s, metal = m };
        Def Metal(string t, Color c, float s, float m) => new Def { tex = t, c = c, smooth = s, metal = m, alphaSmooth = true };
        return new Dictionary<string, Def>
        {
            ["Brick"] = new Def { tex = "T_OF_Brick", c = C(1.20f, 1.44f, 1.50f), nrm = "T_OF_Brick_N", smooth = 0.9f, alphaSmooth = true, nrmScale = 0.9f },
            ["Parquet"] = new Def { tex = "T_OF_Parquet", c = C(0.92f, 0.92f, 0.90f), nrm = "T_OF_Parquet_N", smooth = 0.95f, alphaSmooth = true, nrmScale = 0.9f },
            ["Timber"] = Wood(C(0.86f, 0.88f, 0.90f), 0.6f), ["Wainscot"] = Wood(C(1.10f, 1.02f, 0.92f), 0.8f), ["Ceiling"] = Wood(C(0.72f, 0.74f, 0.76f), 0.4f), ["WoodDark"] = Wood(Color.white, 0.6f),
            ["Mahogany"] = Fine("T_OF_Mahogany", C(0.80f, 1f, 1.02f), 0.85f), ["CounterTop"] = Fine("T_OF_Mahogany", C(0.74f, 0.92f, 0.95f), 0.9f),
            ["DeskWood"] = Fine(wl, C(0.36f, 0.20f, 0.125f), 1f), ["DeskTop"] = Fine(wl, C(0.37f, 0.235f, 0.155f), 1.2f), ["TableWood"] = Fine(wl, C(0.37f, 0.225f, 0.145f), 1f), ["CrateWood"] = Fine(wl, C(0.50f, 0.385f, 0.27f), 0.5f),
            ["DoorPaint"] = Fine(wl, C(0.50f, 0.60f, 0.74f), 0.9f),
            ["SteelPlate"] = Metal("T_OF_SteelPlate", C(0.95f, 0.93f, 0.92f), 0.95f, 0.55f), ["Copper"] = Metal("T_OF_Copper", Color.white, 1f, 0.75f), ["Brass"] = Metal("T_OF_Brass", Color.white, 1f, 0.8f), ["BrassPolished"] = Metal("T_OF_Brass", Color.white, 1.25f, 0.9f),
            ["SafePaint"] = Metal("T_OF_SafePaint", C(1f, 1f, 1f), 1f, 0.35f), ["OlivePaint"] = Metal("T_OF_PaintGrey", C(0.235f, 0.235f, 0.155f), 0.9f, 0.2f),
            ["Iron"] = Metal("T_OF_SteelPlate", C(0.55f, 0.55f, 0.57f), 0.8f, 0.5f), ["StoveIron"] = Metal("T_OF_SteelPlate", C(0.50f, 0.48f, 0.47f), 0.75f, 0.4f), ["LampIron"] = Metal("T_OF_SteelPlate", C(0.42f, 0.42f, 0.44f), 0.9f, 0.5f),
            ["TrussIron"] = Metal(L + "Cyberpunk Port City/HDRP/Art/Textures/T_Tilable_Rust_BC.PNG", C(0.52f, 0.56f, 0.60f), 0.4f, 0.3f), ["Tin"] = Metal("T_OF_PaintGrey", C(0.42f, 0.42f, 0.42f), 1.2f, 0.75f),
            ["GreenEnamel"] = Metal("T_OF_PaintGrey", C(0.055f, 0.135f, 0.09f), 1.4f, 0.1f), ["BlackEnamel"] = Flat(C(0.022f, 0.022f, 0.024f), 0.72f), ["BlackGlass"] = Flat(C(0.02f, 0.025f, 0.032f), 0.92f), ["Rubber"] = Flat(C(0.02f, 0.02f, 0.02f), 0.3f), ["Black"] = Flat(C(0.008f, 0.008f, 0.008f), 0.1f), ["CoilGreen"] = Flat(C(0.05f, 0.15f, 0.09f), 0.45f),
            ["StampRed"] = Flat(C(0.36f, 0.035f, 0.025f), 0.78f), ["StampBrown"] = Flat(C(0.20f, 0.065f, 0.035f), 0.75f),
            ["LeatherRed"] = Metal("T_OF_PaintGrey", C(0.34f, 0.065f, 0.05f), 0.8f, 0f), ["LeatherGreen"] = Metal("T_OF_PaintGrey", C(0.075f, 0.16f, 0.085f), 0.8f, 0f), ["LeatherBrown"] = Metal("T_OF_PaintGrey", C(0.23f, 0.12f, 0.065f), 0.8f, 0f),
            ["PaperPlain"] = Flat(C(0.70f, 0.63f, 0.48f), 0.1f), ["Folder"] = Metal("T_OF_PaintGrey", C(0.56f, 0.43f, 0.26f), 0.2f, 0f), ["PaperEdge"] = new Def { tex = "T_OF_PaperEdge", c = C(0.92f, 0.88f, 0.82f), smooth = 0.1f },
            ["PaperSheets"] = new Def { tex = "T_OF_Papers", c = C(0.74f, 0.71f, 0.66f), smooth = 0.12f, both = true }, ["LedgerPages"] = new Def { tex = "T_OF_Ledger", c = C(0.78f, 0.75f, 0.70f), smooth = 0.12f, both = true }, ["LineMap"] = new Def { tex = "T_OF_Map", c = C(0.60f, 0.585f, 0.55f), smooth = 0.12f, both = true },
            ["Canvas"] = Metal("T_OF_PaintGrey", C(0.42f, 0.34f, 0.23f), 0.15f, 0f), ["Rope"] = Flat(C(0.36f, 0.28f, 0.17f), 0.1f), ["Chalk"] = Flat(C(0.8f, 0.79f, 0.74f), 0.1f),
            ["Stone"] = new Def { tex = L + "FireWatchTower/HDRP/Art/Textures/T_Concrete_B.PNG", c = C(0.42f, 0.38f, 0.35f), smooth = 0.3f }, ["Bark"] = new Def { tex = L + "Abandoned Village/Art/Textures/T_Bark_BaseColor.PNG", nrm = L + "Abandoned Village/Art/Textures/T_Bark_Normal.png", c = C(0.80f, 0.68f, 0.56f), smooth = 0.15f }, ["WoodEnd"] = new Def { tex = "T_OF_WoodEnd", smooth = 0.12f },
            ["Cork"] = new Def { tex = "T_OF_Cork", c = C(0.52f, 0.50f, 0.48f), smooth = 0.1f }, ["Blackboard"] = new Def { tex = "T_OF_Blackboard", smooth = 0.28f }, ["GaugeFace"] = new Def { tex = "T_OF_Gauge", smooth = 0.55f },
            ["FrostGlass"] = new Def { tex = "T_OF_Frost", c = C(1.15f, 1.2f, 1.2f, 0.62f), unlit = true, transparent = true }, ["CrackedGlass"] = new Def { tex = "T_OF_Crack", c = C(1.5f, 1.6f, 1.65f), unlit = true, transparent = true, queue = 3010 },
            ["Backdrop"] = new Def { tex = "T_OF_Backdrop", c = C(2.5f, 2.35f, 2.15f), unlit = true, both = true },
            ["SnowGround"] = new Def { c = C(0.205f, 0.265f, 0.325f), unlit = true, both = true },
            ["LampGlass"] = new Def { c = C(1f, 0.93f, 0.82f, 0.10f), smooth = 0.95f, transparent = true }, ["GreenGlass"] = new Def { c = C(0.12f, 0.34f, 0.19f), smooth = 0.88f, emit = new Color(0.62f, 0.80f, 0.30f) * 0.42f, both = true },
            ["BulbGlow"] = new Def { c = C(1f, 0.8f, 0.5f), smooth = 0.3f, emit = new Color(1f, 0.70f, 0.33f) * 1.7f }, ["Fire"] = new Def { c = Color.black, smooth = 0f, emit = Color.white * 1.5f, emitTex = "T_OF_Fire" },
            ["HaloWarm"] = new Def { tex = "T_OF_Halo", c = C(1.75f, 1.18f, 0.60f), unlit = true, transparent = true, additive = true, both = true, queue = 3050 }, ["HaloFire"] = new Def { tex = "T_OF_Halo", c = C(1.45f, 0.62f, 0.18f), unlit = true, transparent = true, additive = true, both = true, queue = 3050 }, ["HaloGreen"] = new Def { tex = "T_OF_Halo", c = C(0.95f, 0.98f, 0.45f), unlit = true, transparent = true, additive = true, both = true, queue = 3050 },
            ["Straw"] = new Def { tex = "T_OF_Straw", c = C(1.15f, 1.08f, 0.98f), smooth = 0.05f, transparent = true, queue = 2990 },
        };
    }

    static Texture2D Tex(string n) { if (string.IsNullOrEmpty(n)) return null; var t = AssetDatabase.LoadAssetAtPath<Texture2D>(n.StartsWith("Assets/") ? n : Dir + "/Textures/" + n + ".png"); if (t == null) Debug.LogWarning("OfficeRebuild: texture missing " + n); return t; }

    internal static Material Mat(string name, Def d, bool refresh, string prefix = Dir + "/Materials/OF_")
    {
        string path = prefix + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path); var sh = Shader.Find(d.unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
        if (m != null && !refresh) return m;
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        m.shader = sh; m.SetTexture("_BaseMap", Tex(d.tex)); m.SetColor("_BaseColor", d.c);
        if (!d.unlit)
        {
            m.SetFloat("_Smoothness", d.smooth > 1f ? 1f : d.smooth); m.SetFloat("_Metallic", d.metal); m.SetFloat("_SmoothnessTextureChannel", d.alphaSmooth ? 1f : 0f);
            if (d.alphaSmooth) m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A"); else m.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            var n = Tex(d.nrm); m.SetTexture("_BumpMap", n); m.SetFloat("_BumpScale", d.nrmScale); if (n != null) m.EnableKeyword("_NORMALMAP");
            if (d.emit.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", d.emit.Value); m.SetTexture("_EmissionMap", Tex(d.emitTex)); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; m.EnableKeyword("_EMISSION"); }
        }
        m.SetFloat("_Cull", d.both ? 0f : 2f); m.doubleSidedGI = d.both;
        if (d.transparent)
        {
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", d.additive ? 2f : 0f); m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)(d.additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha)); m.SetFloat("_SrcBlendAlpha", 1f); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = d.queue > 0 ? d.queue : (int)RenderQueue.Transparent; m.SetShaderPassEnabled("DepthOnly", false); m.SetShaderPassEnabled("ShadowCaster", false);
        }
        m.enableInstancing = true; EditorUtility.SetDirty(m); return m;
    }

    /// <summary>Import settings of the textures and models, and the materials. refresh = rewrite my own materials.</summary>
    public static string Assets_(bool refresh)
    {
        Directory.CreateDirectory(Dir + "/Materials"); AssetDatabase.Refresh();
        foreach (string f in Directory.GetFiles(Dir + "/Textures", "*.png"))
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(f.Replace('\\', '/')); string n = Path.GetFileNameWithoutExtension(f); bool nm = n.EndsWith("_N"); int size = n.Contains("Parquet") ? 4096 : 2048;
            bool clamp = n.Contains("Backdrop") || n.Contains("Crack") || n.Contains("Blackboard") || n.Contains("Map") || n.Contains("Ledger") || n.Contains("Gauge") || n.Contains("Frost") || n.Contains("Straw") || n.Contains("Fire") || n.Contains("Papers") || n.Contains("Halo");
            if (ti.maxTextureSize == size && ti.anisoLevel == 8 && (ti.textureType == TextureImporterType.NormalMap) == nm) continue;
            ti.textureType = nm ? TextureImporterType.NormalMap : TextureImporterType.Default; ti.maxTextureSize = size; ti.anisoLevel = 8; ti.mipmapEnabled = true; ti.streamingMipmaps = true; ti.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            ti.alphaIsTransparency = n.Contains("Crack") || n.Contains("Straw") || n.Contains("Frost"); ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.SaveAndReimport();
        }
        var defs = Defs(); foreach (var kv in defs) Mat(kv.Key, kv.Value, refresh);
        AssetDatabase.SaveAssets();
        foreach (string f in Models)
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath(Dir + "/" + f + ".fbx"); mi.importCameras = mi.importLights = mi.importAnimation = mi.importBlendShapes = mi.importVisibility = false; mi.animationType = ModelImporterAnimationType.None; mi.isReadable = false; mi.preserveHierarchy = false;
            mi.importNormals = ModelImporterNormals.Import; mi.importTangents = ModelImporterTangents.CalculateMikk; mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription; mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            foreach (var kv in defs) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), AssetDatabase.LoadAssetAtPath<Material>(Dir + "/Materials/OF_" + kv.Key + ".mat"));
            mi.SaveAndReimport();
        }
        return defs.Count + " materials";
    }

    // ------------------------------------------------------------------------------------------------ scene helpers

    internal static Transform Group(Transform p, string name) { var t = p.Find(name); if (t != null) return t; var g = new GameObject(name); g.transform.SetParent(p, false); return g.transform; }
    static Vector3 W(float x, float y, float z) => new Vector3(x, y, z) + Shift;

    static void Col(Transform p, string name, float x0, float x1, float y0, float y1, float z0, float z1, float yaw = 0f)
    {
        var g = new GameObject(name); g.transform.SetParent(p, false); g.transform.localPosition = W((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2); g.transform.localEulerAngles = new Vector3(0f, yaw, 0f); g.AddComponent<BoxCollider>().size = new Vector3(x1 - x0, y1 - y0, z1 - z0); g.isStatic = true;
    }

    static Light Lamp(Transform p, string name, LightType type, Vector3 at, Color c, float intensity, float range, float spot = 0f, Vector3 dir = default, LightShadows sh = LightShadows.None, float flicker = 0f)
    {
        var g = new GameObject(name); g.transform.SetParent(p, false); g.transform.localPosition = at + Shift; var l = g.AddComponent<Light>(); l.type = type; l.color = c; l.intensity = intensity; l.range = range; l.shadows = sh; l.shadowBias = 0.04f; l.shadowNormalBias = 0.3f; l.shadowStrength = 0.92f; l.bounceIntensity = 0f; l.lightmapBakeType = LightmapBakeType.Realtime;
        if (type == LightType.Spot) { l.spotAngle = spot; l.innerSpotAngle = spot * 0.35f; g.transform.rotation = Quaternion.LookRotation(dir == default ? Vector3.down : dir, Mathf.Abs(Vector3.Dot((dir == default ? Vector3.down : dir).normalized, Vector3.up)) > 0.98f ? Vector3.forward : Vector3.up); }
        if (flicker > 0f) { var f = g.AddComponent<Title.FireFlicker>(); f.baseIntensity = intensity; f.amount = flicker; f.speed = 5f; }
        return l;
    }

    static readonly Color Warm = new Color(1f, 0.80f, 0.56f), Fire = new Color(1f, 0.40f, 0.12f), Dusk = new Color(0.42f, 0.60f, 0.88f);

    // ------------------------------------------------------------------------------------------------ build

    internal static Transform Root(Scene s, string n) => s.GetRootGameObjects().FirstOrDefault(r => r.name == n)?.transform;

    /// <summary>The room itself: replaces my old generated room and furniture (the door object is kept).</summary>
    public static string Room()
    {
        Scene scene = SceneManager.GetSceneByName("Jernborough_Office"); if (!scene.isLoaded) return "open Jernborough_Office first"; SceneManager.SetActiveScene(scene);
        Transform gen = Root(scene, "Jernborough v2 (generated)");
        foreach (Transform c in gen.Cast<Transform>().ToList()) if (c.name != "Door - Station Yard") Object.DestroyImmediate(c.gameObject);
        int n = 0;
        foreach (string f in Models)
        {
            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Dir + "/" + f + ".fbx")); go.transform.SetParent(gen, false); go.transform.localPosition = Shift; go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // the FBX axes come in turned around
            foreach (Transform c in go.transform.Cast<Transform>().ToList())
            {
                int k = c.name.IndexOf("__"); if (k < 0) continue; string grp = c.name.Substring(0, k), nm = c.name.Substring(k + 2); c.name = nm; c.SetParent(Group(gen, grp), true); c.gameObject.isStatic = true; n++;
                var r = c.GetComponent<MeshRenderer>(); bool soft = r.sharedMaterials.Any(m => m != null && m.renderQueue >= 2900) && r.sharedMaterials.Length == 1;
                if (soft || grp == "Outside" || nm == "Fire") r.shadowCastingMode = ShadowCastingMode.Off;
            }
            Object.DestroyImmediate(go);
        }
        // the other three hanging lamps are copies of the first
        Transform lamps = gen.Find("Lamps"); Vector3 first = new Vector3(2.48f, 3.56f, 6.26f); int i = 2;
        foreach (var p in new[] { new Vector3(1.80f, 3.56f, 8.75f), new Vector3(6.80f, 3.56f, 7.55f), new Vector3(7.35f, 3.56f, 3.72f) })
        {
            foreach (string nm in new[] { "Cage Lamp ", "Chain " }) { var c = Object.Instantiate(lamps.Find(nm + "1").gameObject, lamps); c.name = nm + i; c.transform.localPosition += p - first; c.transform.Rotate(0f, 25f * i, 0f, Space.World); }
            i++;
        }
        foreach (var r in lamps.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off;   // the light sits inside the cage
        Colliders(gen); Lights(gen); Halos(gen);
        EditorSceneManager.MarkSceneDirty(scene); return n + " pieces";
    }

    static void Colliders(Transform gen)
    {
        Transform c = Group(gen, "Colliders");
        Col(c, "Floor", -1f, 9.7f, -0.3f, 0f, -1f, 11.5f); Col(c, "Wall North West", -0.8f, 3.74f, 0f, 4f, 10.09f, 10.6f); Col(c, "Wall North East", 5.21f, 9.5f, 0f, 4f, 10.09f, 10.6f); Col(c, "Doorway", 3.7f, 5.3f, 0f, 4f, 10.45f, 10.7f);
        Col(c, "Wall East", 9.14f, 9.5f, 0f, 4f, -0.8f, 10.6f); Col(c, "Wall West", -0.8f, -0.44f, 0f, 4f, -0.8f, 10.6f); Col(c, "Wall South", -0.8f, 9.5f, 0f, 4f, -0.8f, -0.44f);
        Col(c, "Counter Front", -0.5f, 2.0f, 0f, 1.02f, 5.10f, 5.95f); Col(c, "Counter Corner", 1.5f, 2.45f, 0f, 1.02f, 5.40f, 6.35f, 45f); Col(c, "Counter Side", 2.0f, 2.85f, 0f, 1.02f, 5.95f, 10.1f);
        Col(c, "Post North", 3.0f, 3.42f, 0f, 3f, 9.92f, 10.1f); Col(c, "Desk", 4.75f, 5.97f, 0f, 0.82f, 4.34f, 6.80f); Col(c, "Swivel Chair", 4.14f, 4.66f, 0f, 0.9f, 5.12f, 5.60f); Col(c, "Fallen Stool", 4.80f, 5.45f, 0f, 0.38f, 3.42f, 3.85f, 30f);
        Col(c, "Writing Table", 8.10f, 9.14f, 0f, 0.8f, 1.78f, 4.10f); Col(c, "Wooden Chair", 7.38f, 7.88f, 0f, 0.9f, 2.48f, 2.96f); Col(c, "Side Cabinet", 5.60f, 6.32f, 0f, 0.9f, 9.58f, 10.1f); Col(c, "Waste Bin", 5.21f, 5.51f, 0f, 0.36f, 9.65f, 9.95f);
        Col(c, "Filing Cabinets", 8.0f, 9.14f, 0f, 1.85f, 8.82f, 9.88f); Col(c, "Safe", 8.28f, 9.14f, 0f, 1.95f, 7.42f, 8.62f); Col(c, "Post East", 8.94f, 9.2f, 0f, 3f, 7.04f, 7.34f); Col(c, "Stove", 8.36f, 9.05f, 0f, 1f, 5.62f, 6.46f); Col(c, "Firewood", 8.44f, 9.02f, 0f, 0.55f, 4.62f, 5.34f); Col(c, "Crate with Sack", 8.32f, 8.80f, 0f, 0.6f, 4.12f, 4.60f);
    }

    static void Lights(Transform gen)
    {
        Transform g = Group(gen, "Lights"); int i = 1;
        foreach (var p in new[] { new Vector3(2.48f, 2.90f, 6.26f), new Vector3(1.80f, 2.90f, 8.75f), new Vector3(6.80f, 2.90f, 7.55f), new Vector3(7.35f, 2.90f, 3.72f) })
        {
            Lamp(g, "Cage Lamp " + i + " Light", LightType.Spot, p, Warm, 8.0f, 10f, 162f, Vector3.down, LightShadows.Soft);
            Lamp(g, "Cage Lamp " + i + " Glow", LightType.Point, p + Vector3.down * 0.05f, Warm, 3.8f, 7.5f); i++;
        }
        Lamp(g, "Banker Lamp Light", LightType.Point, new Vector3(5.60f, 1.12f, 4.80f), new Color(1f, 0.76f, 0.42f), 0.75f, 2.6f); Lamp(g, "Lantern Light", LightType.Point, new Vector3(5.76f, 1.22f, 6.10f), Warm, 0.7f, 3.4f, flicker: 0.12f);
        Lamp(g, "Oil Lamp Light", LightType.Point, new Vector3(8.72f, 1.22f, 3.32f), Warm, 0.7f, 3.2f, flicker: 0.12f); Lamp(g, "Stove Light", LightType.Spot, new Vector3(8.30f, 0.66f, 6.04f), Fire, 7f, 5.2f, 140f, new Vector3(-1f, -0.28f, -0.12f), LightShadows.Soft, 0.22f); Lamp(g, "Stove Glow", LightType.Point, new Vector3(8.10f, 0.60f, 6.04f), Fire, 0.6f, 2.2f, flicker: 0.25f);
        Lamp(g, "Dusk through West Window", LightType.Spot, new Vector3(1.0f, 3.6f, 12.6f), Dusk, 34f, 9.5f, 62f, new Vector3(0.10f, -0.62f, -1f), LightShadows.Soft); Lamp(g, "Dusk through East Window", LightType.Spot, new Vector3(7.2f, 3.6f, 12.6f), Dusk, 30f, 9f, 58f, new Vector3(-0.08f, -0.62f, -1f), LightShadows.Soft);
        Lamp(g, "Dusk through the Door", LightType.Spot, new Vector3(4.5f, 2.6f, 12.6f), Dusk, 34f, 8.5f, 50f, new Vector3(0f, -0.52f, -1f), LightShadows.Soft); Lamp(g, "West Window Glow", LightType.Point, new Vector3(1.35f, 2.1f, 9.55f), Dusk, 0.9f, 3.4f); Lamp(g, "East Window Glow", LightType.Point, new Vector3(7.4f, 2.2f, 9.55f), Dusk, 0.7f, 3f);
        // soft light that the lamps would bounce off the walls and the floor
        Lamp(g, "Bounce Ceiling West", LightType.Point, new Vector3(2.4f, 3.45f, 4.6f), new Color(1f, 0.84f, 0.68f), 1.0f, 8f); Lamp(g, "Bounce Ceiling East", LightType.Point, new Vector3(6.6f, 3.45f, 5.6f), new Color(1f, 0.84f, 0.68f), 1.0f, 8f); Lamp(g, "Bounce Front", LightType.Point, new Vector3(0.9f, 1.7f, 2.4f), new Color(1f, 0.84f, 0.68f), 2.6f, 7.5f); Lamp(g, "Bounce South East", LightType.Point, new Vector3(5.2f, 2.7f, 1.6f), new Color(1f, 0.84f, 0.68f), 2.8f, 8f);
    }

    // ------------------------------------------------------------------------------------------------ mood, camera, mission objects

    /// <summary>The glow around each flame and bulb: a plain picture turned to the fixed camera (the game draws no bloom).</summary>
    static void Halos(Transform gen)
    {
        Transform g = Group(gen, "Halos"); Vector3 eye = new Vector3(0f, 3.45f, 0f);
        void H(string n, float x, float y, float z, float size, string mat, float near)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(q.GetComponent<Collider>()); q.name = n; q.transform.SetParent(g, false); Vector3 at = new Vector3(x, y, z), to = (eye - at).normalized; q.transform.localPosition = at + to * near + Shift; q.transform.localRotation = Quaternion.LookRotation(-to); q.transform.localScale = Vector3.one * size;
            var r = q.GetComponent<MeshRenderer>(); r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Dir + "/Materials/OF_" + mat + ".mat"); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        }
        H("Halo Cage Lamp 1", 2.48f, 3.06f, 6.26f, 1.5f, "HaloWarm", 0.35f); H("Halo Cage Lamp 2", 1.80f, 3.06f, 8.75f, 1.5f, "HaloWarm", 0.35f); H("Halo Cage Lamp 3", 6.80f, 3.06f, 7.55f, 1.5f, "HaloWarm", 0.35f); H("Halo Cage Lamp 4", 7.35f, 3.06f, 3.72f, 1.5f, "HaloWarm", 0.35f);
        H("Halo Lantern", 5.76f, 1.0f, 6.10f, 0.75f, "HaloWarm", 0.2f); H("Halo Oil Lamp", 8.72f, 1.0f, 3.32f, 0.75f, "HaloWarm", 0.2f); H("Halo Banker Lamp", 5.60f, 1.12f, 4.80f, 0.9f, "HaloGreen", 0.25f); H("Halo Stove", 8.30f, 0.65f, 6.04f, 1.5f, "HaloFire", 0.2f);
    }

    /// <summary>A thin wisp that leaks out of the elbow of the stove pipe.</summary>
    static void Smoke(Transform gen)
    {
        var old = gen.Find("Lights/Flue Smoke"); if (old != null) Object.DestroyImmediate(old.gameObject);
        var t = Group(gen.Find("Lights"), "Flue Smoke"); t.localPosition = W(8.86f, 3.42f, 6.04f); t.localRotation = Quaternion.Euler(-90f, 0f, 0f); var ps = t.gameObject.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(3.2f, 4.8f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.16f, 0.26f); m.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.32f); m.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f); m.startColor = new Color(0.62f, 0.60f, 0.58f, 0.16f); m.maxParticles = 40; m.prewarm = true; m.simulationSpace = ParticleSystemSimulationSpace.Local; m.gravityModifier = 0f;
        var e = ps.emission; e.rateOverTime = 5f; var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 9f; sh.radius = 0.04f;
        var z = ps.sizeOverLifetime; z.enabled = true; z.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 2.4f)); var ro = ps.rotationOverLifetime; ro.enabled = true; ro.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
        var c = ps.colorOverLifetime; c.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.18f), new GradientAlphaKey(0f, 1f) }); c.color = g;
        var r = t.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Jernborough/Materials/JB_Smoke.mat"); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; ps.Simulate(6f, true, true); ps.Play();
    }

    internal static T Need<T>(Transform t) where T : Component => t.TryGetComponent(out T c) ? c : t.gameObject.AddComponent<T>();

    /// <summary>Volume, ambient, camera, walkable area, and the mission's people, clues, door and spawn moved to the new room.</summary>
    public static string Logic()
    {
        Scene scene = SceneManager.GetSceneByName("Jernborough_Office"); if (!scene.isLoaded) return "open Jernborough_Office first"; SceneManager.SetActiveScene(scene);
        Transform gen = Root(scene, "Jernborough v2 (generated)"), logic = Root(scene, "Jernborough v2 Logic"), quest = Root(scene, "Mission (quest)");
        // the game's camera draws no post-processing: the look comes from the lights, the materials and the halos alone
        logic.Find("Global Volume").GetComponent<Volume>().sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Art/JernboroughV2/JBV2_InteriorVolume.asset"); AssetDatabase.DeleteAsset(Dir + "/OF_Volume.asset");
        RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = C(0.385f, 0.395f, 0.435f); RenderSettings.ambientEquatorColor = C(0.40f, 0.385f, 0.385f); RenderSettings.ambientGroundColor = C(0.33f, 0.30f, 0.275f);
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = C(0.060f, 0.055f, 0.058f); RenderSettings.fogStartDistance = 7f; RenderSettings.fogEndDistance = 55f; RenderSettings.reflectionIntensity = 0.6f;
        logic.Find("Sun").GetComponent<Light>().intensity = 0.05f;

        // the way in and out: the open door in the window wall
        var door = gen.Find("Door - Station Yard"); door.localPosition = W(4.48f, 1.2f, 9.95f); door.localRotation = Quaternion.identity; var db = door.GetComponent<BoxCollider>(); db.isTrigger = true; db.center = new Vector3(0f, 0f, 0.225f); db.size = new Vector3(1.3f, 2.4f, 0.65f);
        var pr = door.Find("Prompt"); pr.localPosition = new Vector3(0f, 1.55f, -0.25f);
        var sp = logic.Find("From Yard"); sp.localPosition = W(4.80f, 0.05f, 8.55f); sp.localEulerAngles = new Vector3(0f, 185f, 0f);

        // the fixed camera of the picture, and where the player may walk (never under the camera)
        var dist = logic.GetComponent<ExplorationDistrict>(); dist.cameraStyle = ThirdPersonOrbitCamBasic.Style.Zones; EditorUtility.SetDirty(dist);
        var zone = Group(logic, "CameraZone"); zone.localPosition = W(4.35f, 2f, 4.8f); var zb = Need<BoxCollider>(zone); zb.isTrigger = true; zb.size = new Vector3(10.4f, 5f, 11.6f);
        var cz = Need<CameraZone>(zone); var pt = Group(zone, "CameraPoint"); pt.position = logic.position + W(0f, 3.45f, 0f); pt.rotation = Quaternion.Euler(17.3f, 38.4f, 0f);
        var so = new SerializedObject(cz); so.FindProperty("mode").enumValueIndex = (int)CameraZone.ZoneMode.FixedPoint; so.FindProperty("fixedPoint").objectReferenceValue = pt; so.FindProperty("lookAtPlayer").boolValue = false; so.FindProperty("alignWithRoad").boolValue = false; so.FindProperty("preset.fov").floatValue = 49.2f; so.FindProperty("preset.blendTime").floatValue = 0f; so.ApplyModifiedPropertiesWithoutUndo();
        int k = 1; foreach (var r in new[] { new Rect(2.6f, 3.9f, 6.6f, 6.25f), new Rect(4.0f, 1.0f, 5.2f, 3.2f), new Rect(1.0f, 3.5f, 3.4f, 1.8f) })
        {
            var rb = Group(logic, "Walkable " + k++); rb.localPosition = W(r.center.x, 1f, r.center.y); var b = Need<BoxCollider>(rb); b.isTrigger = true; b.size = new Vector3(r.width, 2f, r.height);
            var road = Need<RoadBounds>(rb); var rs = new SerializedObject(road); rs.FindProperty("direction").enumValueIndex = (int)RoadBounds.DirectionMode.None; rs.ApplyModifiedPropertiesWithoutUndo();
        }

        // my old guard room dressing (bed, spears, stools) and its lamps are not part of the picture
        foreach (string n in new[] { "Guard Room", "Lamps" }) { var t = quest.Find(n); if (t != null) Object.DestroyImmediate(t.gameObject); }
        Transform people = quest.Find("People"), objs = quest.Find("Objects");
        void Put(Transform p, string n, float x, float y, float z, float yaw) { var t = p.Find(n); t.localPosition = W(x, y, z); t.localEulerAngles = new Vector3(0f, yaw, 0f); }
        Put(people, "Voss", 4.32f, 0f, 6.28f, 98f); Put(people, "Cedric", 3.98f, 0f, 9.10f, 158f); Put(people, "Station Watchman", 8.32f, 0f, 6.98f, 250f);
        // each action has its own patch of floor, so one press never does two things: the spot is where the player stands, the prompt floats over the thing
        void Spot(string n, float x, float z, float r, Vector3 prompt) { Put(objs, n, x, 1f, z, 0f); var c = objs.Find(n).GetComponent<ClueSpot>(); c.radius = r; c.promptOffset = objs.Find(n).InverseTransformPoint(logic.position + prompt + Shift); EditorUtility.SetDirty(c); }
        void Talk(string n, float ahead, float r) { var t = people.Find(n); var c = t.GetComponentsInChildren<SphereCollider>().First(q => q.isTrigger); c.radius = r / c.transform.lossyScale.x; c.center = c.transform.InverseTransformPoint(t.position + t.forward * ahead + Vector3.up); EditorUtility.SetDirty(c); }
        Spot("Object - The Duty Roster", 8.10f, 4.70f, 0.80f, new Vector3(9.0f, 1.95f, 4.76f)); Spot("Object - The Incident Log", 6.45f, 5.10f, 0.85f, new Vector3(5.17f, 1.05f, 5.50f)); Spot("Object - The Alarm Bell", 5.72f, 9.32f, 0.65f, new Vector3(5.46f, 1.95f, 9.95f));
        Talk("Voss", 0f, 1.1f); Talk("Cedric", 0.8f, 0.75f); Talk("Station Watchman", 0.6f, 0.9f); Put(objs, "Alarm Bell", 5.46f, 2.32f, 10.02f, 0f);
        if (people.Find("Clerk") == null) { var pf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/NPC/Jernborough/JB_Clerk.prefab"); var c = (GameObject)PrefabUtility.InstantiatePrefab(pf, people); c.name = "Clerk"; }
        Put(people, "Clerk", 7.62f, 0f, 9.52f, 92f);
        Transform guard = people.Find("Cedric");
        foreach (var t in guard.GetComponentsInChildren<Transform>().Where(t => t.name == "Slung Rifle").ToList()) Object.DestroyImmediate(t.gameObject);
        {
            var chest = guard.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.UpperChest); var gun = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(L + "FireWatchTower/HDRP/Art/Prefabs/SM_Gun.prefab")); gun.name = "Slung Rifle";
            foreach (var cl in gun.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(cl);
            Vector3 back = -guard.forward, along = -(Vector3.up * 0.88f + guard.right * 0.42f).normalized; gun.transform.SetPositionAndRotation(chest.position + back * 0.21f + Vector3.up * 0.04f, Quaternion.LookRotation(back, Vector3.Cross(back, along))); gun.transform.localScale = Vector3.one * 0.82f; gun.transform.SetParent(chest, true);
        }
        Smoke(gen);
        EditorSceneManager.MarkSceneDirty(scene); return "ok";
    }
}
