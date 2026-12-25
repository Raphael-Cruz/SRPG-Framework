// Jernborough v2 - environment enrichment (2026-12-21, brief "Environment Enrichment & Level Design").
// Everything goes under its own root, "Jernborough Enrichment", one group per zone, world coordinates, every piece its
// own object. Nothing that was already in the scene is moved or changed. Building again replaces ONLY that root (and its
// own meshes), so hand edits inside it are lost on a rebuild: the menu asks first. Works on the OPEN scene, not saved.
// Layout: Docs/Jernborough_Enrichment/Plan.md. The investigation clues are the user's and are not touched here.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static partial class JernboroughBuilder
{
    const string EnRootName = "Jernborough Enrichment";
    const string EnMeshDir = V2Dir + "/Meshes/Enrichment";
    const string EnTalkCtl = "Assets/Prefabs/NPC/Jernborough/JB_Talk.controller";
    const float EnWater = -0.6f;

    [MenuItem("Tools/SRPG/Jernborough v2/Enrichment/1. Build All Zones")]
    public static void EnrichMenu()
    {
        if (GameObject.Find(EnRootName) != null && !EditorUtility.DisplayDialog("Jernborough Enrichment", "This replaces the whole \"" + EnRootName + "\" object, with any change you made inside it.", "Replace", "Cancel")) return;
        Debug.Log("[Jernborough v2] " + Enrich());
    }

    public static string Enrich()
    {
        Scene sc = SceneManager.GetSceneByName(V2Station);
        if (!sc.isLoaded) return "open the Jernborough scene first";
        foreach (GameObject r in sc.GetRootGameObjects()) if (r.name == EnRootName) Object.DestroyImmediate(r);
        _v2Rnd = new System.Random(2112);
        if (AssetDatabase.IsValidFolder(EnMeshDir)) AssetDatabase.DeleteAsset(EnMeshDir);   // only this builder's meshes
        Directory.CreateDirectory(EnMeshDir); AssetDatabase.Refresh();
        _v2MeshDir = EnMeshDir;
        V2Materials();

        var rootGo = new GameObject(EnRootName);
        SceneManager.MoveGameObjectToScene(rootGo, sc);
        Transform root = rootGo.transform;
        EnRailway(Group(root, "Railway Operations"));
        EnCargo(Group(root, "Cargo Loading"));
        EnAdmin(Group(root, "Administration"));
        EnQuay(Group(root, "Waterfront"));
        EnStreet(Group(root, "Circulation"));
        EnGround(Group(root, "Ground Details"));
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = true;
        Transform people = Group(root, "Workers");
        EnPeople(people);
        EnNoBubbles(people);

        // like the yard's own people: not simulated while the player is over in the Lane
        foreach (ExplorationDistrict d in Object.FindObjectsByType<ExplorationDistrict>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (d.gameObject.scene == sc)
            {
                d.offWhileSharing.RemoveAll(g => g == null);
                d.offWhileSharing.Add(people.gameObject);
                EditorUtility.SetDirty(d);
            }
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(sc);
        return EnStats(root);
    }

    static string EnStats(Transform root)
    {
        int rend = 0; long tris = 0;
        foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>())
        {
            string n = r.name;
            if (n.Contains("LOD") && !n.EndsWith("LOD0")) continue;
            rend++;
            var mf = r.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null) for (int i = 0; i < mf.sharedMesh.subMeshCount; i++) tris += mf.sharedMesh.GetIndexCount(i) / 3;
        }
        return rend + " renderers, " + tris + " tris (LOD0), " + root.GetComponentsInChildren<Light>().Length + " lights, " + root.GetComponentsInChildren<Animator>().Length + " people";
    }

    // =====================================================================================================  small pieces

    static Vector3 W(float x, float z, float y = 0f) => new Vector3(x, y, z);

    /// <summary>A tube along a hanging line from a to b (rope, telegraph wire).</summary>
    static GameObject EnLine(Transform parent, string name, Material m, Vector3 a, Vector3 b, float sag, float r, int seg = 12)
    {
        var p = new VP(parent, name, a);
        Vector3 prev = a;
        for (int i = 1; i <= seg; i++)
        {
            float k = i / (float)seg;
            Vector3 q = Vector3.Lerp(a, b, k) + Vector3.down * (sag * 4f * k * (1f - k));
            Vector3 d = q - prev;
            p[m].OBox((prev + q) * 0.5f, new Vector3(r * 2f, r * 2f, d.magnitude * 1.02f), Quaternion.LookRotation(d));
            prev = q;
        }
        GameObject go = p.Done(0);
        if (r < 0.02f) go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    static void EnPallet(Transform parent, Vector3 at, float rotY, float w = 1.2f, float l = 1.2f)
    {
        var p = new VP(parent, "Pallet", at);
        Quaternion q = Quaternion.Euler(0f, rotY, 0f);
        for (int i = 0; i < 3; i++) p[_vDarkWood].OBox(at + q * new Vector3(0f, 0.05f, (i - 1) * (l * 0.5f - 0.06f)), new Vector3(w, 0.1f, 0.1f), q);
        for (int i = 0; i < 6; i++) p[_vPlanks].OBox(at + q * new Vector3((i - 2.5f) * w / 6f, 0.115f, 0f), new Vector3(w / 6f - 0.03f, 0.03f, l), q);
        p.Done(1);
    }

    static GameObject EnLantern(Transform parent, Vector3 at, float range = 6f, float intensity = 2.2f)
    {
        GameObject go = Prop(parent, "SM_lantern", "DemonicVillage", at, VR(0f, 360f), 0.75f, false);
        V2Light(parent, "Lantern Light", at + Vector3.up * 0.35f, Warm, range, intensity);
        return go;
    }

    static readonly Dictionary<string, Material> _enStain = new Dictionary<string, Material>();

    /// <summary>A soft stain lying on the ground (the renderer has no decal pass): a quad with a blotch texture.</summary>
    static void EnStain(Transform parent, string name, Color c, float smooth, Vector3 at, float w, float l, float rotY)
    {
        const string tex = V2Dir + "/Textures/T_JBV2_Stain.png";
        if (!File.Exists(tex))
        {
            const int N = 256; var t = new Texture2D(N, N, TextureFormat.RGBA32, false); var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x / (N - 1f) * 2f - 1f, v = y / (N - 1f) * 2f - 1f, d = Mathf.Sqrt(u * u + v * v);
                    float n = Mathf.PerlinNoise(u * 2.3f + 7f, v * 2.3f + 3f) * 0.6f + Mathf.PerlinNoise(u * 7f + 20f, v * 7f + 11f) * 0.4f;
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.98f, 0.35f, d + (n - 0.5f) * 0.75f)) * Mathf.InverseLerp(1f, 0.85f, d) * Mathf.Lerp(0.55f, 1f, n);
                    px[y * N + x] = new Color(1f, 1f, 1f, a);
                }
            t.SetPixels(px); File.WriteAllBytes(tex, t.EncodeToPNG()); Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(tex);
            var ti = (TextureImporter)AssetImporter.GetAtPath(tex); ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport();
        }
        if (!_enStain.TryGetValue(name, out Material m) || m == null)
        {
            m = V2Mat("V2_Stain" + name, null, c, smooth, 0f, true);
            if (m.GetTexture("_BaseMap") == null) { m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex)); EditorUtility.SetDirty(m); }
            // plain alpha: with "preserve specular" the whole quad would shine, not only the stain
            m.SetFloat("_BlendModePreserveSpecular", 0f); m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            EditorUtility.SetDirty(m);
            _enStain[name] = m;
        }
        const string mp = EnMeshDir + "/Stain_Quad.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(mp);
        if (mesh == null)
        {
            mesh = new Mesh { name = "Stain_Quad" };
            mesh.vertices = new[] { new Vector3(-.5f, 0, -.5f), new Vector3(-.5f, 0, .5f), new Vector3(.5f, 0, .5f), new Vector3(.5f, 0, -.5f) };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 }; mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, mp);
        }
        var go = new GameObject("Stain " + name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = at + Vector3.up * VR(0.012f, 0.02f);
        go.transform.localRotation = Quaternion.Euler(0f, rotY, 0f); go.transform.localScale = new Vector3(w, 1f, l);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = m; mr.shadowCastingMode = ShadowCastingMode.Off;
    }

    static void EnShovel(Transform parent, Vector3 foot, float rotY, float lean)
    {
        var p = new VP(parent, "Shovel", foot);
        Quaternion q = Quaternion.Euler(0f, rotY, 0f) * Quaternion.Euler(lean, 0f, 0f);
        p[_vWood].OBox(foot + q * new Vector3(0f, 0.85f, 0f), new Vector3(0.035f, 1.1f, 0.035f), q);
        p[_vWood].OBox(foot + q * new Vector3(0f, 1.42f, 0f), new Vector3(0.14f, 0.035f, 0.035f), q);
        p[_vIron].OBox(foot + q * new Vector3(0f, 0.17f, 0f), new Vector3(0.23f, 0.34f, 0.015f), q);
        p.Done(0);
    }

    static void EnTable(Transform parent, string name, Vector3 at, float rotY, float w, float d, float h)
    {
        var p = new VP(parent, name, at);
        Quaternion q = Quaternion.Euler(0f, rotY, 0f);
        for (int i = 0; i < 4; i++) p[_vPlanks].OBox(at + q * new Vector3(0f, h - 0.025f, (i - 1.5f) * d / 4f), new Vector3(w, 0.05f, d / 4f - 0.012f), q);
        foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f })
            p[_vDarkWood].OBox(at + q * new Vector3(x * (w * 0.5f - 0.1f), (h - 0.05f) * 0.5f, z * (d * 0.5f - 0.08f)), new Vector3(0.09f, h - 0.05f, 0.09f), q);
        p[_vDarkWood].OBox(at + q * new Vector3(0f, 0.22f, 0f), new Vector3(w - 0.2f, 0.06f, 0.08f), q);
        p.Done(1);
    }

    static void EnTint(GameObject go, Material m)
    {
        if (go == null) return;
        foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>())
        {
            var ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) ms[i] = m; r.sharedMaterials = ms;
        }
    }

    // =====================================================================================================  zones

    static void EnRailway(Transform g)
    {
        // coal heap by the track, between two retaining boards
        Transform coal = Group(g, "Coal Storage");
        EnTint(Prop(coal, "SM_Mudpile", "DemonicVillage", W(5968f, 6010.6f, -0.18f), 30f, 0.46f, true), _vCoal);
        VBox(coal, "Board Back", W(5968f, 6012.1f, 0.4f), new Vector3(3.4f, 0.8f, 0.07f), _vDarkWood, 1);
        VBox(coal, "Board Side", W(5966.3f, 6011.1f, 0.35f), new Vector3(0.07f, 0.7f, 2f), _vDarkWood, 1);
        foreach (Vector3 v in new[] { W(5966.3f, 6012.1f), W(5968f, 6012.2f), W(5969.7f, 6012.1f), W(5966.3f, 6010.1f) }) VBox(coal, "Board Post", v + Vector3.up * 0.5f, new Vector3(0.12f, 1f, 0.12f), _vDarkWood);
        for (int i = 0; i < 9; i++) VBox(coal, "Coal Lump", W(5968f + VR(-2.1f, 2.1f), 6008.9f + VR(-0.5f, 0.5f), 0.05f), Vector3.one * VR(0.09f, 0.17f), _vCoal, 0, Quaternion.Euler(VR(0, 90), VR(0, 90), VR(0, 90)));
        Prop(coal, "SM_Sack_02", "MedievalLakesideTown", W(5970.4f, 6010.4f), 20f, 1.1f, false);
        Prop(coal, "SM_Sack_01", "MedievalLakesideTown", W(5970.9f, 6010.9f), 130f, 1.1f, false);
        EnShovel(coal, W(5969.5f, 6011.72f), 0f, 14f);

        // maintenance post: bench with tools, tool cart, oil, spare ties
        Transform mt = Group(g, "Maintenance Post");
        EnTable(mt, "Tool Table", W(5961.4f, 5996.6f), 0f, 2.2f, 0.85f, 0.88f);
        Prop(mt, "SM_Wrench_02", "Art/Prefabs", W(5960.8f, 5996.6f, 0.88f), 70f, 1.2f, false);
        Prop(mt, "SM_Wrench_03", "Art/Prefabs", W(5961.2f, 5996.45f, 0.88f), 100f, 1.2f, false);
        Prop(mt, "SM_Hammer_01", "Art/Prefabs", W(5961.7f, 5996.7f, 0.88f), 35f, 1.2f, false);
        for (int i = 0; i < 4; i++) Prop(mt, "SM_RR_Plate", "CoastalBridge", W(5962.15f, 5996.5f, 0.88f + i * 0.03f), VR(-8f, 8f), 1f, false);
        Prop(mt, "SM_lantern", "DemonicVillage", W(5960.5f, 5996.8f, 0.88f), 0f, 0.75f, false);
        Prop(mt, "SM_ToolCart", "Art/Prefabs", W(5963.5f, 5996.6f), 12f, 1.15f);
        Prop(mt, "SM_Barrel_2_Blue", null, W(5959.6f, 5996.7f), 40f);
        Prop(mt, "SM_Bucket01", "FireWatchTower", W(5960.2f, 5997.6f), 40f, 1f, false);
        for (int i = 0; i < 5; i++) Prop(mt, "SM_RR_Tie_01a", "CoastalBridge", W(5960.3f + (i % 3) * 0.32f + (i > 2 ? 0.16f : 0f), 6000.6f, i > 2 ? 0.18f : 0f), 0f + VR(-2f, 2f));
        Prop(mt, "SM_RR_Rod", "CoastalBridge", W(5961.7f, 6000.4f), 8f, 1f, false);

        // spare rails on two sleepers, and a stack of ties
        Transform sp = Group(g, "Spare Rails and Ties");
        foreach (float x in new[] { 6025.6f, 6029.2f }) VBox(sp, "Bearer", W(x, 6010.1f, 0.08f), new Vector3(0.2f, 0.16f, 1.3f), _vSleeper);
        for (int i = 0; i < 5; i++)
        {
            bool top = i > 2; float z = 6009.65f + (top ? 0.16f + (i - 3) * 0.32f : i * 0.32f), y = 0.16f + (top ? 0.16f : 0f), x0 = 6027.4f + VR(-0.25f, 0.25f);
            var r = new VP(sp, "Spare Rail", W(x0, z, y));
            r[_vRail].Box(W(x0, z, y + 0.012f), new Vector3(6f, 0.024f, 0.15f));
            r[_vRail].Box(W(x0, z, y + 0.075f), new Vector3(6f, 0.11f, 0.025f));
            r[_vRail].Box(W(x0, z, y + 0.14f), new Vector3(6f, 0.035f, 0.07f));
            r.Done(1);
        }
        for (int i = 0; i < 7; i++) Prop(sp, i == 5 ? "SM_RR_Tie_Damaged_01c" : "SM_RR_Tie_01a", "CoastalBridge", W(6030.9f + (i % 4) * 0.3f + (i > 3 ? 0.15f : 0f), 6013.4f, i > 3 ? 0.18f : 0f), VR(-2f, 2f));

        // water column for the engine: standpipe with a swinging arm over the track, beside the west end of the yard line
        Transform wc = Group(g, "Water Column");
        Vector3 c = W(5995.4f, 6008.6f);
        VBox(wc, "Plinth", c + Vector3.up * 0.12f, new Vector3(1f, 0.24f, 1f), _vStone, 1);
        var col = new VP(wc, "Standpipe", c);
        col[_vIron].Cylinder(c + Vector3.up * 0.24f, 0.22f, 0.3f, 12);
        col[_vIron].Cylinder(c + Vector3.up * 0.5f, 0.14f, 3.7f, 12);
        col[_vIron].Cylinder(c + Vector3.up * 2.1f, 0.19f, 0.12f, 12);
        col[_vIron].Cylinder(c + Vector3.up * 4.1f, 0.2f, 0.25f, 12);
        col.Done(1);
        var arm = new VP(wc, "Swing Arm", c + Vector3.up * 4.05f);
        arm[_vIron].Box(c + new Vector3(0f, 4.1f, -1.25f), new Vector3(0.2f, 0.2f, 2.5f));
        arm[_vIron].Box(c + new Vector3(0f, 4.0f, 0.45f), new Vector3(0.3f, 0.3f, 0.35f));
        arm[_vLeather].Cylinder(c + new Vector3(0f, 3.15f, -2.45f), 0.12f, 0.95f, 10);
        arm.Done(0);
        var wh = new VP(wc, "Valve Wheel", c + new Vector3(0f, 1.15f, 0.25f));
        for (int i = 0; i < 8; i++) { float a = i * 45f; wh[_vRailSafe].OBox(c + new Vector3(0f, 1.15f, 0.27f) + Quaternion.Euler(0f, 0f, a) * new Vector3(0.17f, 0f, 0f), new Vector3(0.03f, 0.14f, 0.03f), Quaternion.Euler(0f, 0f, a)); }
        wh[_vRailSafe].Box(c + new Vector3(0f, 1.15f, 0.2f), new Vector3(0.03f, 0.03f, 0.2f));
        wh[_vRailSafe].Box(c + new Vector3(0f, 1.15f, 0.27f), new Vector3(0.34f, 0.025f, 0.02f)); wh[_vRailSafe].Box(c + new Vector3(0f, 1.15f, 0.27f), new Vector3(0.025f, 0.34f, 0.02f));
        wh.Done(0);
        V2Puddle(wc, W(5995.6f, 6007.6f), 0.55f);
    }
    static Material _vRailSafe => _vRail;

    static void EnCargo(Transform g)
    {
        Transform a = Group(g, "Crate Stack");
        EnPallet(a, W(6018.1f, 5991.2f), 3f, 1.5f, 1.3f); EnPallet(a, W(6019.8f, 5991.1f), -4f, 1.5f, 1.3f);
        Prop(a, "SM_Box02", "DemonicVillage", W(6017.95f, 5991.1f, 0.13f), 4f); Prop(a, "SM_Box01", "DemonicVillage", W(6019.75f, 5991.1f, 0.13f), -3f);
        Prop(a, "SM_WoodBox_02", "Dark_Fantasy_Church", W(6018f, 5991.1f, 0.98f), 82f); Prop(a, "SM_WoodBox_01", "Dark_Fantasy_Church", W(6019.5f, 5991.05f, 0.98f), 12f);
        Prop(a, "SM_WoodBox_01", "Dark_Fantasy_Church", W(6016.8f, 5991.6f), 25f); Prop(a, "SM_Crate", "UnderwaterShip", W(6016.85f, 5991.55f, 0.52f), 8f);

        Transform w = Group(g, "Loaded Wagon");
        Prop(w, "SM_Wagon", "DemonicVillage", W(6025.4f, 5991.7f), 0f);
        Prop(w, "SM_WoodBox_02", "Dark_Fantasy_Church", W(6024.0f, 5991.5f, 0.86f), 5f, 1f, false); Prop(w, "SM_WoodBox_01", "Dark_Fantasy_Church", W(6024.8f, 5991.95f, 0.86f), 20f, 1f, false);
        Prop(w, "SM_Sack_02", "MedievalLakesideTown", W(6025.4f, 5991.4f, 0.86f), 60f, 1.1f, false); Prop(w, "SM_Sack_01", "MedievalLakesideTown", W(6025.6f, 5991.95f, 0.86f), 10f, 1.1f, false);
        VBox(w, "Wheel Chock", W(6023.9f, 5992.85f, 0.08f), new Vector3(0.28f, 0.16f, 0.14f), _vDarkWood);

        Transform o = Group(g, "Oil and Barrels");
        Prop(o, "SM_Barrel_2", "FireWatchTower", W(6030.2f, 5990.4f), 10f); Prop(o, "SM_Barrel_2", "FireWatchTower", W(6031.1f, 5990.3f), 110f); Prop(o, "SM_Barrel_2_Blue", null, W(6030.7f, 5991.15f), 200f);
        EnPallet(o, W(6032.7f, 5990.6f), 0f, 1.4f, 1.2f); EnPallet(o, W(6032.72f, 5990.62f, 0.13f), 3f, 1.4f, 1.2f); EnPallet(o, W(6032.68f, 5990.6f, 0.26f), -5f, 1.4f, 1.2f);
        Prop(o, "SM_WoodBox_02", "Dark_Fantasy_Church", W(6032.7f, 5990.6f, 0.39f), 30f);
        V2Lantern(g, "Loading Lantern", W(6028.9f, 5989.7f), 0f);
    }

    static void EnAdmin(Transform g)
    {
        // railway notice board: papers without readable text
        Transform b = Group(g, "Notice Board");
        Vector3 c = W(5992.2f, 5991.7f);
        var fr = new VP(b, "Frame", c);
        foreach (float x in new[] { -1.05f, 1.05f }) fr[_vDarkWood].Box(c + new Vector3(x, 1.15f, 0f), new Vector3(0.13f, 2.3f, 0.13f));
        for (int i = 0; i < 5; i++) fr[_vPlanks].Box(c + new Vector3(0f, 0.98f + i * 0.24f, 0.02f), new Vector3(2f, 0.23f, 0.05f));
        fr.Done(1);
        var rf = new VP(b, "Little Roof", c + Vector3.up * 2.35f);
        rf[_vDarkWood].OBox(c + new Vector3(0f, 2.38f, 0.17f), new Vector3(2.5f, 0.05f, 0.46f), Quaternion.Euler(24f, 0f, 0f));
        rf[_vDarkWood].OBox(c + new Vector3(0f, 2.38f, -0.17f), new Vector3(2.5f, 0.05f, 0.46f), Quaternion.Euler(-24f, 0f, 0f));
        rf.Done(0);
        float[,] pp = { { -0.72f, 1.62f, 0.3f, 0.42f }, { -0.3f, 1.5f, 0.34f, 0.5f }, { 0.16f, 1.68f, 0.28f, 0.36f }, { 0.62f, 1.52f, 0.4f, 0.54f }, { -0.66f, 1.14f, 0.36f, 0.28f }, { 0.12f, 1.16f, 0.3f, 0.38f } };
        for (int i = 0; i < pp.GetLength(0); i++)
        {
            var n = new VP(b, "Notice " + (i + 1), c + new Vector3(pp[i, 0], pp[i, 1], 0.052f)); Quaternion q = Quaternion.Euler(0f, 0f, VR(-5f, 5f));
            Vector3 at = c + new Vector3(pp[i, 0], pp[i, 1], 0.052f);
            n[_vPaper].OBox(at, new Vector3(pp[i, 2], pp[i, 3], 0.006f), q);
            for (int l = 0; l < 4; l++) n[_vLeather].OBox(at + q * new Vector3(l == 3 ? -0.04f : 0f, pp[i, 3] * (0.3f - l * 0.17f), 0.004f), new Vector3(pp[i, 2] * (l == 3 ? 0.45f : 0.72f), 0.012f, 0.002f), q);
            n.Done(0);
        }
        // the tally clerk's desk
        Transform d = Group(g, "Tally Desk");
        EnTable(d, "Desk", W(5994.9f, 5991.9f), 0f, 1.5f, 0.75f, 0.8f);
        var led = new VP(d, "Open Ledger", W(5994.8f, 5991.95f, 0.8f));
        foreach (float s in new[] { -1f, 1f }) led[_vPaper].OBox(W(5994.8f + s * 0.14f, 5991.95f, 0.825f), new Vector3(0.27f, 0.025f, 0.36f), Quaternion.Euler(0f, 0f, s * -4f));
        led[_vLeather].Box(W(5994.8f, 5991.95f, 0.806f), new Vector3(0.6f, 0.012f, 0.4f));
        led.Done(0);
        EnLantern(d, W(5995.4f, 5991.8f, 0.8f));
        VBox(d, "Stool", W(5994.8f, 5991.1f, 0.24f), new Vector3(0.4f, 0.48f, 0.36f), _vDarkWood, 1);
    }

    static void EnQuay(Transform g)
    {
        // low mooring dock beyond the quay wall, with steps over the wall (view only: the quay edge stays closed)
        Transform d = Group(g, "Mooring Dock");
        Prop(d, "SM_Docks_01a", "CoastalBridge", W(6012f, 6020.9f, -1.5f), 0f, 1f, false); Prop(d, "SM_Docks_01a", "CoastalBridge", W(6012f, 6024.05f, -1.5f), 0f, 1f, false);
        VBox(d, "Step Low", W(6012f, 6017.0f, 0.17f), new Vector3(1.4f, 0.34f, 0.35f), _vPlanks, 1); VBox(d, "Step High", W(6012f, 6017.35f, 0.34f), new Vector3(1.4f, 0.68f, 0.35f), _vPlanks, 1);
        VBox(d, "Step Outside", W(6012f, 6019.25f, 0.42f), new Vector3(1.4f, 0.5f, 0.35f), _vPlanks);
        Prop(d, "SM_WoodBox_01", "Dark_Fantasy_Church", W(6013f, 6024.8f, 0.31f), 20f, 1f, false); Prop(d, "SM_basket02", "DemonicVillage", W(6012.9f, 6023.9f, 0.31f), 0f, 0.8f, false);

        Transform b = Group(g, "Moored Boats");
        Prop(b, "SM_Boat_1_01", "MedievalLakesideTown", W(6017.6f, 6021.6f, EnWater - 0.17f), 4f, 1f, false);
        Prop(b, "SM_Boat_01e", "CoastalBridge", W(6009.1f, 6022.4f, EnWater - 0.17f), 94f, 1f, false);
        Prop(b, "SM_Boat_01d", "CoastalBridge", W(6030.4f, 6021.4f, EnWater - 0.17f), -6f, 1f, false);
        EnLine(b, "Mooring Rope", _vRope, W(6014.8f, 6021.7f, 0.05f), W(6013.4f, 6022.4f, 0.5f), 0.12f, 0.018f, 8);
        EnLine(b, "Mooring Rope", _vRope, W(6009.2f, 6020.7f, 0.05f), W(6010.6f, 6019.5f, 0.5f), 0.12f, 0.018f, 8);
        EnLine(b, "Mooring Rope", _vRope, W(6028.8f, 6021.2f, 0.0f), W(6028.3f, 6018.4f, 1.0f), 0.15f, 0.018f, 8);

        // hand crane on the quay, with a crate over the boat
        Transform k = Group(g, "Quay Hand Crane");
        Vector3 c = W(6018.2f, 6016.0f);
        VBox(k, "Base", c + Vector3.up * 0.09f, new Vector3(1.9f, 0.18f, 1.9f), _vDarkWood, 1);
        var m = new VP(k, "Mast", c);
        m[_vDarkWood].Box(c + new Vector3(0f, 2.1f, 0f), new Vector3(0.28f, 3.9f, 0.28f));
        foreach (float s in new[] { -1f, 1f }) { m[_vDarkWood].OBox(c + new Vector3(s * 0.42f, 0.75f, 0f), new Vector3(0.13f, 1.45f, 0.13f), Quaternion.Euler(0f, 0f, s * 32f)); m[_vDarkWood].OBox(c + new Vector3(0f, 0.75f, s * 0.42f), new Vector3(0.13f, 1.45f, 0.13f), Quaternion.Euler(-s * 32f, 0f, 0f)); }
        m[_vIron].Box(c + new Vector3(0f, 3.55f, 0f), new Vector3(0.33f, 0.12f, 0.33f)); m[_vIron].Box(c + new Vector3(0f, 1.6f, 0f), new Vector3(0.33f, 0.1f, 0.33f));
        m.Done(1);
        Vector3 foot = c + new Vector3(0f, 1.7f, 0.12f), tip = W(6018.2f, 6021.3f, 4.6f), mid = (foot + tip) * 0.5f;
        var j = new VP(k, "Jib", foot);
        j[_vDarkWood].OBox(mid, new Vector3(0.2f, 0.22f, (tip - foot).magnitude), Quaternion.LookRotation(tip - foot));
        j[_vIron].Box(tip, new Vector3(0.28f, 0.3f, 0.3f));
        j.Done(0);
        EnLine(k, "Stay Rope", _vRope, c + new Vector3(0f, 3.95f, 0f), tip + Vector3.up * 0.1f, 0.05f, 0.022f, 6);
        EnLine(k, "Hoist Rope", _vRope, tip, W(6018.2f, 6021.3f, 1.75f), 0f, 0.018f, 1);
        EnLine(k, "Winch Rope", _vRope, c + new Vector3(0f, 0.95f, 0.5f), tip + Vector3.down * 0.15f, 0.05f, 0.016f, 6);
        var wn = new VP(k, "Winch", c + new Vector3(0f, 0.95f, 0.45f));
        wn[_vIron].OBox(c + new Vector3(0f, 0.95f, 0.45f), new Vector3(0.75f, 0.07f, 0.07f), Quaternion.identity);
        for (int i = 0; i < 4; i++) wn[_vRope].OBox(c + new Vector3(0f, 0.95f, 0.45f), new Vector3(0.42f, 0.2f, 0.2f), Quaternion.Euler(i * 22.5f, 0f, 0f));
        wn[_vIron].Box(c + new Vector3(0.4f, 1.08f, 0.45f), new Vector3(0.04f, 0.32f, 0.05f)); wn[_vWood].Box(c + new Vector3(0.52f, 1.23f, 0.45f), new Vector3(0.24f, 0.045f, 0.045f));
        wn.Done(0);
        Prop(k, "SM_WoodBox_02", "Dark_Fantasy_Church", W(6018.2f, 6021.3f, 0.85f), 25f, 1.2f, false);
        var sl = new VP(k, "Sling", W(6018.2f, 6021.3f, 1.55f)); Quaternion sq = Quaternion.Euler(0f, 25f, 0f);
        foreach (float sx in new[] { -1f, 1f }) foreach (float sz in new[] { -1f, 1f }) { Vector3 e = W(6018.2f, 6021.3f, 1.53f) + sq * new Vector3(sx * 0.33f, 0f, sz * 0.44f), t = W(6018.2f, 6021.3f, 1.95f); sl[_vRope].OBox((e + t) * 0.5f, new Vector3(0.025f, 0.025f, (t - e).magnitude), Quaternion.LookRotation(t - e)); }
        sl.Done(0);
        // cargo landed on the quay
        EnPallet(k, W(6020.4f, 6015.6f), 6f, 1.3f, 1.2f);
        Prop(k, "SM_WoodBox_02", "Dark_Fantasy_Church", W(6020.2f, 6015.7f, 0.13f), 10f); Prop(k, "SM_WoodBox_01", "Dark_Fantasy_Church", W(6020.85f, 6015.5f, 0.13f), -12f);

        // fishing corner: net on a drying rack, rope, barrel, baskets
        Transform n = Group(g, "Nets and Ropes");
        var rk = new VP(n, "Drying Rack", W(6026.8f, 6016.6f));
        foreach (float x in new[] { 6025.3f, 6028.3f }) rk[_vDarkWood].Box(W(x, 6016.6f, 0.95f), new Vector3(0.11f, 1.9f, 0.11f));
        rk[_vDarkWood].Box(W(6026.8f, 6016.6f, 1.84f), new Vector3(3.3f, 0.09f, 0.09f));
        rk.Done(1);
        Prop(n, "SM_FishingNet_01a", "CoastalBridge", W(6026.8f, 6016.5f, 0.2f), 0f, 1f, false);
        Prop(n, "SM_Rope_01b", "CoastalBridge", W(6029.6f, 6015.6f), 0f, 0.9f, false);
        Prop(n, "SM_WoodBox_02", "Dark_Fantasy_Church", W(6029.4f, 6016.8f), 15f); Prop(n, "SM_basket02", "DemonicVillage", W(6024.5f, 6015.7f), 30f, 0.85f, false); Prop(n, "SM_basket01", "DemonicVillage", W(6024.4f, 6016.5f), 100f, 0.85f, false);
        V2Lantern(g, "Quay Lantern", W(6022.9f, 6016.7f), 180f);
    }

    static void EnStreet(Transform g)
    {
        // a merchant's stall facing the track
        Transform s = Group(g, "Merchant Stall");
        Prop(s, "SM_Stall_03", "MedievalLakesideTown", W(6017.6f, 5998.9f), 90f);
        Prop(s, "SM_StallTable", "MedievalLakesideTown", W(6017.6f, 5999.4f), 90f, 1.25f);
        Prop(s, "SM_Bread", "MedievalLakesideTown", W(6016.9f, 5999.4f, 0.74f), 0f, 1f, false); Prop(s, "SM_Bread", "MedievalLakesideTown", W(6017.2f, 5999.55f, 0.74f), 70f, 1f, false);
        Prop(s, "SM_basket03", "DemonicVillage", W(6017.75f, 5999.4f, 0.74f), 0f, 0.8f, false);
        for (int i = 0; i < 4; i++) Prop(s, i % 2 == 0 ? "SM_Bottle_01" : "SM_Bottle_04", "FireWatchTower", W(6018.2f + (i % 2) * 0.16f, 5999.25f + (i / 2) * 0.2f, 0.74f), VR(0f, 360f), 1f, false);
        Prop(s, "SM_basket04", "DemonicVillage", W(6019.7f, 5999.1f), 20f, 0.9f, false); Prop(s, "SM_Sack_02", "MedievalLakesideTown", W(6019.7f, 5998.3f), 0f, 1.1f, false); Prop(s, "SM_Crate", "UnderwaterShip", W(6015.6f, 5998.6f), 15f);
        EnLantern(s, W(6016.45f, 5999.3f, 0.74f), 7f, 2.6f);

        // a bench by the Customs House
        Transform b = Group(g, "Resting Bench");
        Prop(b, "SM_Bench_01", "MedievalLakesideTown", W(6007.9f, 5991.4f), 0f);
        Prop(b, "SM_Bottle_01", "FireWatchTower", W(6008.9f, 5991.3f), 0f, 1f, false);
        Prop(b, "PF_Newspaper01_56", null, W(6007.6f, 5992.3f, 0.005f), 35f, 0.55f, false);

        // the old telegraph line along the yard wall: one wire, wooden poles
        Transform t = Group(g, "Telegraph Line");
        float[] px = { 6008.6f, 6022.4f, 6036.2f }; const float pz = 5989.0f; Vector3? last = null;
        foreach (float x in px)
        {
            Prop(t, "SM_UtilityPole_Old_Tall", "CoastalBridge", W(x, pz, -3f), VR(0f, 360f), 1f, true);
            var a = new VP(t, "Crossarm", W(x, pz, 7.1f));
            a[_vDarkWood].Box(W(x, pz + 0.16f, 7.1f), new Vector3(0.1f, 0.12f, 1.2f));
            foreach (float o in new[] { -0.45f, 0.45f }) a[_vGlass].Cylinder(W(x, pz + 0.16f + o, 7.16f), 0.045f, 0.13f, 8);
            a.Done(0);
            Vector3 top = W(x, pz + 0.61f, 7.27f);
            if (last.HasValue) EnLine(t, "Telegraph Wire", _vBlack, last.Value, top, 0.55f, 0.012f, 14);
            last = top;
        }
    }

    static void EnGround(Transform g)
    {
        Color oil = new Color(0.02f, 0.018f, 0.016f, 0.8f), coal = new Color(0.03f, 0.03f, 0.032f, 0.75f), mud = new Color(0.1f, 0.075f, 0.055f, 0.75f), rust = new Color(0.2f, 0.09f, 0.045f, 0.6f);
        void Oil(float x, float z, float s) => EnStain(g, "Oil", oil, 0.88f, W(x, z), s, s * VR(0.7f, 1.2f), VR(0f, 360f));
        void Coal(float x, float z, float s) => EnStain(g, "Coal Dust", coal, 0.15f, W(x, z), s, s * VR(0.7f, 1.2f), VR(0f, 360f));
        void Mud(float x, float z, float s) => EnStain(g, "Mud", mud, 0.55f, W(x, z), s, s * VR(0.6f, 1.2f), VR(0f, 360f));
        void Rust(float x, float z, float s) => EnStain(g, "Rust", rust, 0.25f, W(x, z), s, s * VR(0.7f, 1.2f), VR(0f, 360f));
        Coal(5968.4f, 6009.6f, 5f); Coal(5971f, 6008.6f, 2.6f); Coal(5964.6f, 6009f, 2f);
        Oil(5962.4f, 5998.2f, 2.2f); Oil(5959.8f, 5997.6f, 1.2f); Oil(6030.8f, 5992.1f, 2f); Oil(6032f, 5991.9f, 1f); Oil(5994f, 6003.2f, 1.6f);
        Mud(6017.6f, 6001.6f, 4.2f); Mud(6013f, 5993.2f, 4f); Mud(6024.6f, 5994.4f, 5f); Mud(6012f, 6015.6f, 3f); Mud(6021.8f, 6013.6f, 3.4f); Mud(6026.5f, 6000f, 4.5f); Mud(5993.4f, 5993.6f, 3.4f);
        Rust(6018.4f, 6014.6f, 2.4f); Rust(6027.6f, 6009f, 3.4f);
        V2Puddle(g, W(6025.2f, 6003.4f), 0.8f); V2Puddle(g, W(6014.4f, 5996.2f), 0.65f); V2Puddle(g, W(6019.3f, 6012.0f), 0.7f);
        Prop(g, "PF_Newspaper01_56", null, W(6020.6f, 5994.9f, 0.005f), 110f, 0.5f, false);
        for (int i = 0; i < 6; i++) VBox(g, "Broken Slat", W(6019f + VR(-2.4f, 2.4f), 5993f + VR(-0.35f, 0.35f), 0.02f), new Vector3(VR(0.3f, 0.7f), 0.03f, 0.08f), _vPlanks, 0, Quaternion.Euler(0f, VR(0f, 180f), 0f));
    }

    // =====================================================================================================  people

    static void EnPeople(Transform g)
    {
        var work = AssetDatabase.LoadAssetAtPath<AnimatorController>(WorkerAnimBuilder.ControllerPath);

        GameObject Worker(string prefab, string name, Vector3 at, float yaw)
        {
            GameObject go = V2Npc(g, prefab, name, at, yaw);
            go.GetComponentInChildren<Animator>().runtimeAnimatorController = work;
            go.GetComponentInChildren<Animator>().cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            var rb = go.GetComponent<Rigidbody>(); if (rb == null) rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true; rb.useGravity = false;
            return go;
        }
        WorkerRoutine Route(GameObject who, WorkerRoutine.Job job, params Vector3[] pts)
        {
            Transform rt = Group(g, who.name + " - Route"); var ts = new Transform[pts.Length];
            for (int i = 0; i < pts.Length; i++) { ts[i] = Group(rt, "Point " + (i + 1)); ts[i].localPosition = pts[i]; }
            var r = who.AddComponent<WorkerRoutine>(); r.job = job; r.points = ts;
            Vector3 d = pts[1] - pts[0]; d.y = 0f; who.transform.localRotation = Quaternion.LookRotation(d);
            return r;
        }
        Transform Load(string prefab, string hint, Vector3 at, float yaw, float scale, string name)
        {
            // pivot at the bottom centre, so the routine can carry it
            Transform h = Group(g, name); h.localPosition = at; h.localRotation = Quaternion.Euler(0f, yaw, 0f);
            GameObject p = Prop(h, prefab, hint, Vector3.zero, 0f, scale, false);
            foreach (Transform t in h.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
            foreach (Collider c in p.GetComponentsInChildren<Collider>()) c.enabled = false;
            return h;
        }

        // 1. unloads the quay: crate from the hand crane to the wagon
        GameObject l1 = Worker("JB_Worker1", "Loader - Quay to Wagon", W(6021.6f, 6013.4f), 0f);
        WorkerRoutine r1 = Route(l1, WorkerRoutine.Job.Carry, W(6021.6f, 6013.4f), W(6022.6f, 6008.2f), W(6022.6f, 6007.2f, 0.12f), W(6022.6f, 6004.4f, 0.12f), W(6022.6f, 6003.4f), W(6022.9f, 5998.4f), W(6022.9f, 5994.4f));
        r1.load = Load("SM_WoodBox_01", "Dark_Fantasy_Church", W(6021.2f, 6013.85f), -42f, 1f, "Carried Crate 1");
        // 2. from the Customs House to the crate stack
        GameObject l2 = Worker("JB_Worker2", "Loader - Customs to Stack", W(6007.6f, 5993.4f), 0f);
        WorkerRoutine r2 = Route(l2, WorkerRoutine.Job.Carry, W(6007.6f, 5993.4f), W(6015.4f, 5993.5f));
        r2.load = Load("SM_WoodBox_01", "Dark_Fantasy_Church", W(6007.0f, 5993.4f), -90f, 1f, "Carried Crate 2");
        foreach (WorkerRoutine r in new[] { r1, r2 }) { r.GetComponentInChildren<Animator>().cullingMode = AnimatorCullingMode.AlwaysAnimate;   r.loadOffset = new Vector3(0f, -0.02f, 0.4f); r.wait = new Vector2(1.5f, 4f); }
        // 3. pushes a cart round the loading area
        GameObject p1 = Worker("JB_Labourer", "Cart Pusher", W(6026.8f, 6002.4f), 90f);
        WorkerRoutine rp = Route(p1, WorkerRoutine.Job.Push, W(6026.8f, 6002.4f), W(6030.2f, 6002.4f), W(6030.8f, 5997.4f), W(6027.2f, 5996.8f));
        rp.load = Load("SM_WoodCart01", "MedievalLakesideTown", W(6028.8f, 6002.4f), 180f, 1.15f, "Hand Cart");
        Prop(rp.load, "SM_Sack_02", "MedievalLakesideTown", new Vector3(-0.35f, 0.5f, 0.1f), 0f, 1f, false); Prop(rp.load, "SM_WoodBox_01", "Dark_Fantasy_Church", new Vector3(-0.8f, 0.5f, 0f), 10f, 0.9f, false);
        foreach (Transform t in rp.load.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
        // levelled on its wheels: he walks between the shafts with his hands on the tail board
        foreach (Transform t in rp.load) t.RotateAround(rp.load.TransformPoint(new Vector3(-0.55f, 0.5f, 0f)), rp.load.forward, 8f);
        foreach (Collider c in rp.load.GetComponentsInChildren<Collider>()) c.enabled = false;
        var cartBox = rp.load.gameObject.AddComponent<BoxCollider>(); cartBox.center = new Vector3(-0.3f, 0.6f, 0f); cartBox.size = new Vector3(1.9f, 1.1f, 1.2f);
        rp.load.localScale = Vector3.one * 0.85f; rp.loadOffset = new Vector3(0f, 0f, 1.24f); rp.loadPitch = 20f; rp.loadAxle = new Vector3(0f, 0.36f, 0.26f); rp.grip = new Vector3(0.45f, 0.81f, 0.16f); rp.loadYaw = 90f; rp.loadSpeed = 0.62f; rp.turnSpeed = 40f;
        // 4. track inspector: walks the line and kneels to look at the rails
        GameObject ti = Worker("JB_Worker3", "Track Inspector", W(6004.6f, 6003.9f), 90f);
        WorkerRoutine rt2 = Route(ti, WorkerRoutine.Job.Patrol, W(6005.6f, 6003.7f), W(6009.5f, 6003.7f), W(6013.5f, 6003.7f), W(6018f, 6003.7f));
        rt2.kneelAtStops = true; rt2.wait = new Vector2(4f, 8f); rt2.walkSpeed = 1.1f;
        // 5. guard on the quay
        GameObject gd = Worker("JB_Guard", "Quay Guard", W(6016f, 6012.5f), 90f);
        WorkerRoutine rg = Route(gd, WorkerRoutine.Job.Patrol, W(6015.6f, 6012.5f), W(6030f, 6012.3f)); rg.wait = new Vector2(5f, 11f);

        // standing people
        AnimatorController talk = EnTalkController();
        void Talker(GameObject go, bool offset = true) { var an = go.GetComponentInChildren<Animator>(); if (talk != null && an.avatar != null && an.avatar.isHuman) an.runtimeAnimatorController = talk; if (offset && go.GetComponent<NPCAnimOffset>() == null) go.AddComponent<NPCAnimOffset>(); }
        GameObject Stand(string prefab, string name, Vector3 at, Vector3 look, bool talks)
        {
            Vector3 d = look - at; GameObject go = V2Npc(g, prefab, name, at, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
            if (talks) Talker(go); else if (go.GetComponent<NPCAnimOffset>() == null) go.AddComponent<NPCAnimOffset>();
            return go;
        }
        Stand("JB_WorkerWoman", "Merchant", W(6017.7f, 5998.2f), W(6017.4f, 6001f), true);
        Stand("JB_Clerk", "Railway Clerk", W(6017.3f, 6000.75f), W(6017.7f, 5998.2f), false);
        Stand("JB_WorkerOld", "Engineer", W(5988.6f, 6003.25f, 0.05f), W(5988.4f, 6006f), false);
        Stand("JB_Drifter", "Worker Whispering", W(6035.2f, 5992.4f), W(6036.1f, 5991.9f), true);
        Stand("JB_Labourer", "Worker Listening", W(6036.1f, 5991.9f), W(6035.2f, 5992.4f), false);
    }

    /// <summary>The prefabs' speech bubbles off: these people have no dialogue.</summary>
    static void EnNoBubbles(Transform g)
    {
        foreach (Canvas c in g.GetComponentsInChildren<Canvas>(true)) (c.transform.parent.name == "BubbleSpeech" ? c.transform.parent : c.transform).gameObject.SetActive(false);
    }

    static AnimatorController EnTalkController()
    {
        var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(EnTalkCtl);
        if (c != null) return c;
        // a looping copy of Gunnar's talk (his own clip plays once and stays as it is)
        const string own = "Assets/Prefabs/NPC/Jernborough/JB_Talking.anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(own);
        if (clip == null)
        {
            if (!AssetDatabase.CopyAsset("Assets/Art/3D assets/3D Models/Gunnar/Animations/Talking_Talking.anim", own)) return null;
            clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(own);
            var st = AnimationUtility.GetAnimationClipSettings(clip);
            st.loopTime = true; st.loopBlendOrientation = st.loopBlendPositionY = st.loopBlendPositionXZ = true;
            AnimationUtility.SetAnimationClipSettings(clip, st);
        }
        c = AnimatorController.CreateAnimatorControllerAtPathWithClip(EnTalkCtl, clip);
        return c;
    }
}
