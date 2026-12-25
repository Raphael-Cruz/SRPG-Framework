// The warehouse of Jernborough (scene Jernborough_Warehouse), rebuilt on 2026-12-24 after the user's picture: a brick
// railway warehouse at dusk. The room tells the case of The Missing Shipment:
//   gone      food, medicine and lamp oil: one whole rack and two bays, each in its own section, with the shapes left in the dust
//   untouched weapons, fittings, machine parts and tools: sealed, an arm's length from the empty shelves
//   the way   the loading gate stands open, no force marks, the padlock cut clean through; cart tracks run from the rack to it
//
// The pieces come from three models in Assets/Art/JernboroughV2/Warehouse (Room, Racks, Props): one object per piece, all in
// room coordinates. Room coordinates: x along the window wall, z towards the window wall, the camera's corner at (0, 0).
// The scene is edited by hand after this, so there is NO menu on purpose: a second run would wipe that work.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using static OfficeRebuild;

public static class WarehouseRebuild
{
    const string Art = "Assets/Art/JernboroughV2/Warehouse", Scn = "Jernborough_Warehouse";
    const string L = "Assets/LeartesStudios/";
    static readonly Vector3 Off = new Vector3(-6.35f, 0f, -9.7f);   // room coordinates -> the scene's root
    static readonly string[] Files = { "Warehouse_Room", "Warehouse_Racks", "Warehouse_Props" };
    static readonly Vector3 Eye = new Vector3(0f, 4.6f, 0f);
    static readonly Color Warm = new Color(1f, 0.83f, 0.62f), Dusk = new Color(0.42f, 0.60f, 0.88f), Bounce = new Color(1f, 0.89f, 0.78f);
    static readonly Vector3[] Lamps = { new Vector3(2.34f, 3.86f, 6.33f), new Vector3(3.17f, 3.62f, 12.4f), new Vector3(3.85f, 3.70f, 18.4f), new Vector3(9.55f, 3.62f, 18.6f), new Vector3(11.15f, 3.75f, 16.58f), new Vector3(10.55f, 3.66f, 10.48f), new Vector3(9.56f, 3.72f, 4.79f) };

    // ------------------------------------------------------------------------------------------------ materials

    static Dictionary<string, Def> New()
    {
        string T(string n) => Art + "/Textures/T_WH_" + n + ".png"; const string wd = "T_OF_WoodDark", wdN = "T_OF_WoodDark_N", wl = "T_OF_WoodLight", wlN = "T_OF_WoodLight_N", st = "T_OF_SteelPlate", pg = "T_OF_PaintGrey";
        Def Wood(string t, Color c, float s) => new Def { tex = t, nrm = t == wd ? wdN : wlN, c = c, smooth = s, alphaSmooth = true, nrmScale = 0.8f };
        Def Metal(string t, Color c, float s, float m) => new Def { tex = t, c = c, smooth = s, metal = m, alphaSmooth = true };
        Def Decal(string t, Color c, int q, float s = 0.1f) => new Def { tex = T(t), c = c, smooth = s, transparent = true, queue = q };
        return new Dictionary<string, Def>
        {
            ["Brick"] = new Def { tex = "T_OF_Brick", nrm = "T_OF_Brick_N", c = C(1.50f, 1.66f, 1.68f), smooth = 0.7f, alphaSmooth = true, nrmScale = 0.8f },
            ["Planks"] = new Def { tex = T("Planks"), nrm = T("Planks_N"), c = C(1.22f, 1.32f, 1.38f), smooth = 0.72f, alphaSmooth = true, nrmScale = 0.9f },
            ["Burlap"] = new Def { tex = T("Burlap"), nrm = T("Burlap_N"), c = C(1.32f, 1.32f, 1.30f), smooth = 0.2f, alphaSmooth = true, nrmScale = 0.6f },
            ["Shelf"] = Wood(wl, C(0.385f, 0.285f, 0.205f), 0.6f), ["CrateDark"] = Wood(wl, C(0.55f, 0.45f, 0.34f), 0.45f), ["BarrelWood"] = Wood(wl, C(0.40f, 0.29f, 0.20f), 0.55f), ["GunWood"] = Wood(wl, C(0.36f, 0.215f, 0.125f), 1.0f),
            ["GateBoard"] = Wood(wd, C(1.12f, 1.06f, 0.98f), 0.6f), ["RoofBoard"] = Wood(wd, C(0.92f, 0.90f, 0.90f), 0.4f),
            ["GateIron"] = Metal(st, C(0.40f, 0.38f, 0.37f), 0.8f, 0.4f), ["PostIron"] = Metal(st, C(0.50f, 0.46f, 0.43f), 0.8f, 0.35f), ["StripSteel"] = Metal(st, C(0.78f, 0.86f, 0.92f), 0.85f, 0.45f), ["CopperDark"] = Metal("T_OF_Copper", C(0.60f, 0.52f, 0.50f), 0.85f, 0.45f), ["PartIron"] = Metal(st, C(0.50f, 0.50f, 0.52f), 1f, 0.65f), ["GunSteel"] = Metal(st, C(0.62f, 0.64f, 0.68f), 1.2f, 0.6f),
            ["PartBrass"] = Metal("T_OF_Brass", C(0.8f, 0.75f, 0.68f), 0.9f, 0.7f), ["TinDark"] = Metal(pg, C(0.20f, 0.20f, 0.205f), 1.1f, 0.6f), ["OldPaint"] = Metal(pg, C(0.245f, 0.265f, 0.225f), 0.8f, 0.2f),
            ["Drum"] = Metal(L + "Cyberpunk Port City/HDRP/Art/Textures/T_Tilable_Rust_BC.PNG", C(0.50f, 0.56f, 0.62f), 0.45f, 0.35f), ["ArchBrick"] = Metal(pg, C(0.27f, 0.125f, 0.085f), 0.2f, 0f), ["Coal"] = new Def { c = C(0.018f, 0.018f, 0.020f), smooth = 0.55f },
            ["Stencil"] = Decal("Stencil", Color.white, 2980), ["ShelfDust"] = Decal("ShelfDust", C(1.5f, 1.46f, 1.42f), 2970), ["WheelRut"] = Decal("WheelRut", C(1.1f, 1.1f, 1.1f), 2960), ["BootPrints"] = Decal("Boots", C(1.15f, 1.15f, 1.15f), 2962), ["OilStain"] = Decal("OilStain", Color.white, 2965, 0.45f),
            ["Plates"] = new Def { tex = T("Plates"), c = C(0.42f, 0.40f, 0.37f), smooth = 0.7f, alphaSmooth = true },
            ["WindowGlass"] = new Def { tex = T("WindowGlass"), c = C(1.30f, 1.24f, 1.16f, 1f), unlit = true, transparent = true }, ["DoorGlass"] = new Def { tex = T("DoorGlass"), c = C(1.0f, 1.05f, 1.08f, 0.9f), unlit = true, transparent = true },
            ["YardBackdrop"] = new Def { tex = T("YardBackdrop"), c = C(1.55f, 1.55f, 1.50f), unlit = true, both = true }, ["YardGround"] = new Def { c = C(0.22f, 0.29f, 0.36f), unlit = true, both = true },
        };
    }

    /// <summary>Import settings, new materials (WH_), and the materials of the office (OF_) mapped onto the three models.</summary>
    public static string Assets_(bool refresh)
    {
        Directory.CreateDirectory(Art + "/Materials"); AssetDatabase.Refresh();
        foreach (string f in Directory.GetFiles(Art + "/Textures", "*.png"))
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(f.Replace('\\', '/')); string n = Path.GetFileNameWithoutExtension(f); bool nm = n.EndsWith("_N"), repeat = n.Contains("Planks") || n.Contains("Burlap") || n.Contains("Rut") || n.Contains("Boots"); int size = n.Contains("Planks") ? 4096 : 2048;
            if (ti.maxTextureSize == size && ti.anisoLevel == 8 && (ti.textureType == TextureImporterType.NormalMap) == nm) continue;
            ti.textureType = nm ? TextureImporterType.NormalMap : TextureImporterType.Default; ti.maxTextureSize = size; ti.anisoLevel = 8; ti.mipmapEnabled = true; ti.streamingMipmaps = true; ti.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            ti.alphaIsTransparency = n.Contains("Stencil") || n.Contains("Dust") || n.Contains("Rut") || n.Contains("Boots") || n.Contains("Oil") || n.Contains("Glass"); ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.SaveAndReimport();
        }
        var fresh = New(); foreach (var kv in fresh) Mat(kv.Key, kv.Value, refresh, Art + "/Materials/WH_"); AssetDatabase.SaveAssets();
        string miss = "";
        foreach (string f in Files)
        {
            string p = Art + "/" + f + ".fbx"; var mi = (ModelImporter)AssetImporter.GetAtPath(p); mi.importCameras = mi.importLights = mi.importAnimation = mi.importBlendShapes = mi.importVisibility = false; mi.animationType = ModelImporterAnimationType.None; mi.isReadable = false; mi.preserveHierarchy = false;
            mi.importNormals = ModelImporterNormals.Import; mi.importTangents = ModelImporterTangents.CalculateMikk; mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription; mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            foreach (string k in fresh.Keys.Concat(Defs().Keys)) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), k), AssetDatabase.LoadAssetAtPath<Material>(fresh.ContainsKey(k) ? Art + "/Materials/WH_" + k + ".mat" : "Assets/Art/JernboroughV2/Office/Materials/OF_" + k + ".mat"));
            mi.SaveAndReimport(); foreach (var m in AssetDatabase.LoadAssetAtPath<GameObject>(p).GetComponentsInChildren<MeshRenderer>().SelectMany(r => r.sharedMaterials).Where(m => m == null || !AssetDatabase.GetAssetPath(m).EndsWith(".mat")).Select(m => m == null ? "null" : m.name).Distinct()) miss += f + ":" + m + " ";
        }
        return fresh.Count + " new materials; unmapped: " + miss;
    }

    // ------------------------------------------------------------------------------------------------ the room

    static Vector3 W(float x, float y, float z) => new Vector3(x, y, z) + Off;

    static void Col(Transform p, string name, float x0, float x1, float y1, float z0, float z1, float yaw = 0f)
    {
        var g = new GameObject(name); g.transform.SetParent(p, false); g.transform.localPosition = W((x0 + x1) / 2, y1 / 2, (z0 + z1) / 2); g.transform.localEulerAngles = new Vector3(0f, yaw, 0f); g.AddComponent<BoxCollider>().size = new Vector3(x1 - x0, y1, z1 - z0); g.isStatic = true;
    }

    static Light Lamp(Transform p, string name, LightType type, Vector3 at, Color c, float intensity, float range, float spot = 0f, Vector3 dir = default, bool shadows = false, float flicker = 0f)
    {
        var g = new GameObject(name); g.transform.SetParent(p, false); g.transform.localPosition = at + Off; var l = g.AddComponent<Light>(); l.type = type; l.color = c; l.intensity = intensity; l.range = range; l.shadows = shadows ? LightShadows.Soft : LightShadows.None; l.shadowBias = 0.04f; l.shadowNormalBias = 0.3f; l.shadowStrength = 0.92f; l.bounceIntensity = 0f; l.lightmapBakeType = LightmapBakeType.Realtime;
        if (type == LightType.Spot) { l.spotAngle = spot; l.innerSpotAngle = spot * 0.35f; if (dir == default) dir = Vector3.down; g.transform.localRotation = Quaternion.LookRotation(dir, Mathf.Abs(dir.normalized.y) > 0.98f ? Vector3.forward : Vector3.up); }
        if (flicker > 0f) { var f = g.AddComponent<Title.FireFlicker>(); f.baseIntensity = intensity; f.amount = flicker; f.speed = 5f; }
        return l;
    }

    /// <summary>Replaces my old generated warehouse (the door object and the people are kept).</summary>
    public static string Room()
    {
        Scene scene = SceneManager.GetSceneByName(Scn); if (!scene.isLoaded) return "open " + Scn + " first"; SceneManager.SetActiveScene(scene);
        Transform gen = Root(scene, "Jernborough v2 (generated)"); foreach (Transform c in gen.Cast<Transform>().ToList()) if (c.name != "Door - Station Yard" && c.name != "People") Object.DestroyImmediate(c.gameObject);
        int n = 0;
        foreach (string f in Files)
        {
            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/" + f + ".fbx")); go.transform.SetParent(gen, false); go.transform.localPosition = Off; go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            foreach (Transform c in go.transform.Cast<Transform>().ToList())
            {
                int k = c.name.IndexOf("__"); if (k < 0) continue; string grp = c.name.Substring(0, k), nm = c.name.Substring(k + 2); c.name = nm; c.SetParent(Group(gen, grp), true); c.gameObject.isStatic = true; n++;
                var r = c.GetComponent<MeshRenderer>(); if (r.sharedMaterials.All(m => m != null && m.renderQueue >= 2900) || grp == "Outside" || grp == "Lamps" || grp == "Cables" || nm.StartsWith("Dust") || nm.StartsWith("Section")) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            Object.DestroyImmediate(go);
        }
        Colliders(gen); Lights(gen); Halos(gen); Smoke(gen); EditorSceneManager.MarkSceneDirty(scene); return n + " pieces";
    }

    static void Colliders(Transform gen)
    {
        Transform c = Group(gen, "Colliders"); var fl = new GameObject("Floor"); fl.transform.SetParent(c, false); fl.transform.localPosition = W(6.35f, -0.15f, 9.7f); fl.AddComponent<BoxCollider>().size = new Vector3(18f, 0.3f, 26f); fl.isStatic = true;
        Col(c, "Wall North", -1f, 13.7f, 5f, 20.94f, 21.4f); Col(c, "Wall South", -1f, 13.7f, 5f, -2f, -1.55f); Col(c, "Wall West", -1f, -0.54f, 5f, -2f, 21.4f); Col(c, "Wall East, north of the gate", 13.10f, 13.7f, 5f, 5.12f, 21.4f); Col(c, "Wall East, south of the gate", 13.10f, 13.7f, 5f, -2f, 4.16f); Col(c, "Beyond the Gate", 13.75f, 13.95f, 5f, 3.5f, 6f);
        foreach (var r in new[] { ("Rack 1 A", -0.27f, 3.29f, 7f), ("Rack 1 B", 3.33f, 6.98f, 7f), ("Rack 2 A", 0.25f, 3.60f, 11f), ("Rack 2 B", 3.60f, 7.15f, 11f), ("Rack 3 A", 0.73f, 4.07f, 15f), ("Rack 3 B", 4.07f, 7.55f, 15f) }) Col(c, r.Item1, r.Item2, r.Item3, 2.06f, r.Item4, r.Item4 + 1f);
        foreach (float z in new[] { 8.75f, 15.3f }) { Col(c, "Post East", 13.0f, 13.3f, 3f, z - 0.18f, z + 0.18f); Col(c, "Post West", -0.6f, -0.3f, 3f, z - 0.18f, z + 0.18f); }
        Col(c, "Rifles", 10.55f, 11.65f, 1.4f, 8.38f, 9.38f, -3f); Col(c, "Machine Parts", 10.7f, 11.74f, 0.9f, 6.95f, 7.89f, 5f); Col(c, "Fittings", 9.6f, 10.44f, 0.95f, 8.65f, 9.39f, -8f); Col(c, "Bales and Coal", 11.72f, 13.1f, 1f, 6.62f, 7.95f); Col(c, "Wood Rollers on the Floor", 11.5f, 12.55f, 0.12f, 5.5f, 6.15f);
        Col(c, "Far Bales", 10.1f, 13.1f, 1.1f, 18.75f, 20.9f); Col(c, "Far Crates", 9.35f, 10.1f, 0.5f, 18.9f, 19.5f); Col(c, "Roller Stack", 11.5f, 12.15f, 0.5f, 17f, 18.1f); Col(c, "Crates and Kegs East", 12.15f, 13.1f, 1f, 13.95f, 17.4f);
        Col(c, "Drums", 11.68f, 13.1f, 1f, 1.25f, 2.68f); Col(c, "Kegs", 9.2f, 11.85f, 1f, 0.5f, 1.6f); Col(c, "Pallet of Blankets", 6.75f, 8.5f, 1f, 0.95f, 2.5f, 3f); Col(c, "Heavy Crate", 7.6f, 9.1f, 1f, -0.6f, 0.7f, 9f); Col(c, "Crate of Gears", 4.88f, 5.96f, 0.95f, 1.45f, 2.51f, -9f); Col(c, "Coal Sacks", 3.72f, 4.8f, 0.7f, 1.35f, 2.9f); Col(c, "Netted Bale", 6.05f, 7.15f, 0.7f, -0.1f, 0.95f, 14f);
        Col(c, "Hand Truck", 6.88f, 7.5f, 1f, 2.62f, 3.25f); Col(c, "Wheelbarrow", -0.1f, 2.0f, 0.7f, 5.38f, 6.06f); Col(c, "Long Table", 1.7f, 6.6f, 0.9f, 19.68f, 20.9f); Col(c, "Handwheel", 7.6f, 8.5f, 1f, 20.4f, 20.95f); Col(c, "Cupboard", 0.1f, 1.45f, 2f, 20.3f, 20.95f); Col(c, "Drawer Chest", 0.7f, 1.5f, 1.3f, 18.6f, 19.2f);
    }

    static void Lights(Transform gen)
    {
        Transform g = Group(gen, "Lights"); int i = 1;
        foreach (var p in Lamps)
        {
            bool near = i == 1 || i == 2 || i >= 6; Lamp(g, "Cage Lamp " + i + " Light", LightType.Spot, p, Warm, 15f, 13f, 150f, Vector3.down, near); Lamp(g, "Cage Lamp " + i + " Glow", LightType.Point, p, Warm, 3.8f, 9f); i++;
        }
        foreach (var p in new[] { new Vector3(12.80f, 2.42f, 8.75f), new Vector3(12.80f, 2.42f, 15.3f), new Vector3(-0.10f, 2.30f, 8.75f), new Vector3(-0.10f, 2.42f, 15.3f) }) Lamp(g, "Wall Lantern Light", LightType.Point, p, Warm, 1.6f, 4.5f, flicker: 0.10f);
        i = 1; foreach (float x in new[] { 3.3f, 7.1f, 10.95f }) { Lamp(g, "Dusk through Window " + i, LightType.Spot, new Vector3(x, 4.6f, 23.6f), Dusk, 60f, 14f, 58f, new Vector3(0.05f, -0.60f, -1f), i == 2); Lamp(g, "Window Glow " + i, LightType.Point, new Vector3(x, 2.9f, 20.3f), Dusk, 1.6f, 4.5f); i++; }
        Lamp(g, "Dusk through the Loading Gate", LightType.Spot, new Vector3(16.6f, 3.0f, 4.65f), Dusk, 120f, 14f, 44f, new Vector3(-1f, -0.42f, 0f), true); Lamp(g, "Loading Gate Glow", LightType.Point, new Vector3(12.8f, 1.6f, 4.65f), Dusk, 1.4f, 3.6f); Lamp(g, "Side Door Glow", LightType.Point, new Vector3(12.7f, 1.8f, 17.85f), Dusk, 1.8f, 4f);
        // soft light the lamps would bounce off the walls and the floor
        Lamp(g, "Bounce Front", LightType.Point, new Vector3(4.2f, 2.6f, 3.0f), Bounce, 4.0f, 10f); Lamp(g, "Bounce Gate", LightType.Point, new Vector3(10.4f, 2.6f, 3.0f), Bounce, 3.4f, 10f); Lamp(g, "Bounce Hoist", LightType.Point, new Vector3(9.4f, 2.8f, 8.4f), Bounce, 3.0f, 10f); Lamp(g, "Bounce Racks", LightType.Point, new Vector3(3.4f, 3.3f, 9.6f), Bounce, 3.0f, 10f); Lamp(g, "Bounce Far", LightType.Point, new Vector3(9.8f, 2.8f, 14.6f), Bounce, 3.0f, 10f); Lamp(g, "Bounce Goods", LightType.Point, new Vector3(7.4f, 3.0f, 0.6f), Bounce, 3.2f, 7f); Lamp(g, "Bounce West", LightType.Point, new Vector3(0.6f, 2.6f, 4.0f), Bounce, 1.6f, 6f);
    }

    /// <summary>The glow around each flame and bulb: a plain picture turned to the fixed camera (the game draws no bloom).</summary>
    static void Halos(Transform gen)
    {
        Transform g = Group(gen, "Halos"); var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/JernboroughV2/Office/Materials/OF_HaloWarm.mat");
        void H(string n, Vector3 at, float size, float near)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(q.GetComponent<Collider>()); q.name = n; q.transform.SetParent(g, false); Vector3 to = (Eye - at).normalized; q.transform.localPosition = at + to * near + Off; q.transform.localRotation = Quaternion.LookRotation(-to); q.transform.localScale = Vector3.one * size;
            var r = q.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        }
        int i = 1; foreach (var p in Lamps) H("Halo Cage Lamp " + i++, p + Vector3.down * 0.02f, 1.7f, 0.4f);
        H("Halo Lantern East 1", new Vector3(12.90f, 2.42f, 8.75f), 1.0f, 0.2f); H("Halo Lantern East 2", new Vector3(12.90f, 2.42f, 15.3f), 1.0f, 0.2f); H("Halo Lantern West 1", new Vector3(-0.20f, 2.30f, 8.75f), 1.0f, 0.2f); H("Halo Lantern West 2", new Vector3(-0.20f, 2.42f, 15.3f), 1.0f, 0.2f);
    }

    /// <summary>Thin haze under the roof trusses, lit by the lamps.</summary>
    static void Smoke(Transform gen)
    {
        int i = 1;
        foreach (var at in new[] { new Vector3(5.2f, 4.1f, 14.2f), new Vector3(9.6f, 4.0f, 15.6f), new Vector3(12.1f, 3.4f, 9.8f) })
        {
            var t = Group(Group(gen, "Haze"), "Haze " + i++); t.localPosition = at + Off; t.localRotation = Quaternion.Euler(-90f, 0f, 0f); var ps = t.gameObject.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(7f, 11f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.04f, 0.10f); m.startSize = new ParticleSystem.MinMaxCurve(0.7f, 1.5f); m.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f); m.startColor = new Color(0.60f, 0.58f, 0.57f, 0.085f); m.maxParticles = 24; m.prewarm = true; m.simulationSpace = ParticleSystemSimulationSpace.Local; m.gravityModifier = 0f;
            var e = ps.emission; e.rateOverTime = 1.6f; var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(2.4f, 1.8f, 0.3f); var z = ps.sizeOverLifetime; z.enabled = true; z.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 1.6f)); var ro = ps.rotationOverLifetime; ro.enabled = true; ro.z = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);
            var c = ps.colorOverLifetime; c.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.35f), new GradientAlphaKey(0f, 1f) }); c.color = g;
            var r = t.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Jernborough/Materials/JB_Smoke.mat"); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; ps.Simulate(9f, true, true); ps.Play();
        }
    }

    /// <summary>Door, spawn, fixed camera, walkable floor, people and clues of the mission moved to the new room. The dialogues and the clue texts are not touched.</summary>
    public static string Logic()
    {
        Scene scene = SceneManager.GetSceneByName(Scn); if (!scene.isLoaded) return "open " + Scn + " first"; SceneManager.SetActiveScene(scene);
        Transform gen = Root(scene, "Jernborough v2 (generated)"), logic = Root(scene, "Jernborough v2 Logic"), quest = Root(scene, "Mission (quest)"); Mood(logic);

        // the way in and out: the loading gate that the thieves left open
        var door = gen.Find("Door - Station Yard"); door.localPosition = W(13.3f, 1.3f, 4.65f); door.localRotation = Quaternion.Euler(0f, 90f, 0f); var db = door.GetComponent<BoxCollider>(); db.isTrigger = true; db.center = Vector3.zero; db.size = new Vector3(1.3f, 2.6f, 0.7f);
        door.Find("Prompt").localPosition = new Vector3(0f, 0.75f, -0.6f); var sp = logic.Find("From Yard"); sp.localPosition = W(12.45f, 0.05f, 4.65f); sp.localEulerAngles = new Vector3(0f, 285f, 0f);

        // the fixed camera of the picture, and the floor the player may walk on (never where the camera cannot see)
        var dist = logic.GetComponent<ExplorationDistrict>(); dist.cameraStyle = ThirdPersonOrbitCamBasic.Style.Zones; EditorUtility.SetDirty(dist);
        var zone = Group(logic, "CameraZone"); zone.localPosition = W(6.35f, 3f, 9.7f); var zb = Need<BoxCollider>(zone); zb.isTrigger = true; zb.size = new Vector3(16f, 8f, 24f);
        var cz = Need<CameraZone>(zone); var pt = Group(zone, "CameraPoint"); pt.position = logic.position + Eye + Off; pt.rotation = Quaternion.Euler(17.84f, 40.03f, 0f);
        var so = new SerializedObject(cz); so.FindProperty("mode").enumValueIndex = (int)CameraZone.ZoneMode.FixedPoint; so.FindProperty("fixedPoint").objectReferenceValue = pt; so.FindProperty("lookAtPlayer").boolValue = false; so.FindProperty("alignWithRoad").boolValue = false; so.FindProperty("preset.fov").floatValue = 51.57f; so.FindProperty("preset.blendTime").floatValue = 0f; so.ApplyModifiedPropertiesWithoutUndo();
        int k = 1; foreach (var r in new[] { Rect.MinMaxRect(1.3f, 5.2f, 13.1f, 7f), Rect.MinMaxRect(3.4f, 3.2f, 13.1f, 5.4f), Rect.MinMaxRect(6.6f, 2.0f, 13.1f, 3.4f), Rect.MinMaxRect(12.6f, 4.1f, 13.9f, 5.2f), Rect.MinMaxRect(7.0f, 6.8f, 13.1f, 21f), Rect.MinMaxRect(-0.5f, 8f, 7.2f, 11f), Rect.MinMaxRect(-0.5f, 12f, 7.6f, 15f), Rect.MinMaxRect(-0.5f, 16f, 7.6f, 21f) })
        {
            var rb = Group(logic, "Walkable " + k++); rb.localPosition = W(r.center.x, 1f, r.center.y); var b = Need<BoxCollider>(rb); b.isTrigger = true; b.size = new Vector3(r.width, 2f, r.height);
            var rs = new SerializedObject(Need<RoadBounds>(rb)); rs.FindProperty("direction").enumValueIndex = (int)RoadBounds.DirectionMode.None; rs.ApplyModifiedPropertiesWithoutUndo();
        }

        // my placeholders of the first version (lamps, fittings, padlock) give way to the modelled ones
        Transform people = quest.Find("People"), objs = quest.Find("Objects"); var ql = quest.Find("Lamps"); if (ql != null) Object.DestroyImmediate(ql.gameObject);
        foreach (Transform c in objs.Cast<Transform>().ToList()) if (!c.TryGetComponent(out ClueSpot _)) Object.DestroyImmediate(c.gameObject);
        void Put(Transform p, string n, float x, float y, float z, float yaw) { var t = p.Find(n); t.localPosition = W(x, y, z); t.localEulerAngles = new Vector3(0f, yaw, 0f); }
        // each action has its own patch of floor, so one press never does two things: the spot is where the player stands, the prompt floats over the thing
        void Spot(string n, float x, float z, float r, Vector3 prompt) { Put(objs, n, x, 1f, z, 0f); var c = objs.Find(n).GetComponent<ClueSpot>(); c.radius = r; c.promptOffset = objs.Find(n).InverseTransformPoint(logic.position + prompt + Off); EditorUtility.SetDirty(c); }
        void Talk(string n, float ahead, float r) { var t = people.Find(n); var c = t.GetComponentsInChildren<SphereCollider>().First(q => q.isTrigger); c.radius = r / c.transform.lossyScale.x; c.center = c.transform.InverseTransformPoint(t.position + t.forward * ahead + Vector3.up); EditorUtility.SetDirty(c); }
        Put(people, "Warehouse Supervisor", 7.25f, 0f, 5.75f, 252f); Put(people, "Eirik", 9.05f, 0f, 8.95f, 168f); Talk("Warehouse Supervisor", 0.8f, 0.75f); Talk("Eirik", 0.7f, 0.9f);
        Spot("Object - The Empty Shelves", 4.75f, 6.30f, 0.9f, new Vector3(5.14f, 1.62f, 7.0f)); Spot("Object - The Untouched Crates", 2.50f, 6.30f, 0.9f, new Vector3(2.36f, 1.70f, 7.0f)); Spot("Object - The Cut Padlock", 11.50f, 4.70f, 0.75f, new Vector3(11.64f, 0.45f, 4.72f));
        Put(gen.Find("People"), "Warehouse Guard", 11.85f, 0f, 3.35f, 292f);
        // two hands of the day shift at the back: no lines, they only keep the place alive
        foreach (var w in new[] { ("Stock Worker 1", "JB_Worker2", 9.35f, 20.05f, 78f), ("Stock Worker 2", "JB_Worker3", 11.05f, 17.85f, 20f) })
        {
            Transform g = gen.Find("People"); if (g.Find(w.Item1) == null) { var c = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/NPC/Jernborough/" + w.Item2 + ".prefab"), g); c.name = w.Item1; c.AddComponent<NPCAnimOffset>(); }
            Put(g, w.Item1, w.Item3, 0f, w.Item4, w.Item5);
        }
        EditorSceneManager.MarkSceneDirty(scene); return "ok";
    }

    /// <summary>Ambient, fog and the weak sun: the look comes from the lights, the materials and the halos alone (no post-processing in the game).</summary>
    public static void Mood(Transform logic)
    {
        RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = C(0.385f, 0.395f, 0.435f); RenderSettings.ambientEquatorColor = C(0.40f, 0.385f, 0.385f); RenderSettings.ambientGroundColor = C(0.33f, 0.30f, 0.275f);
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = C(0.075f, 0.080f, 0.095f); RenderSettings.fogStartDistance = 9f; RenderSettings.fogEndDistance = 70f; RenderSettings.reflectionIntensity = 0.6f; logic.Find("Sun").GetComponent<Light>().intensity = 0.05f;
    }
}
