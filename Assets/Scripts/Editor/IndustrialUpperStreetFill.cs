using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// "Street Fill" for the Industrial upper street: makes the street look lived in. Four groups under
/// "Industrial Upper Street/Street Fill", one object per piece, nothing existing is moved, switched off or deleted:
///  1. Rail Wagons  - a plank flatcar and a coal tub standing on the street track (z -270, rails at +-1.34), a hand cart at the south curb.
///  2. South Wall Clutter - small groups of wood, iron, crates and sacks against the yard wall, in the bays between its pillars.
///  3. Hall Facade - two hanging metal signs on Furnace Hall pilasters.
///  4. Street People - copies of the district's own idle NPCs (vendor, customer, two talking, one leaning, one by the wagons).
/// Remove destroys "Street Fill" (and nothing else). Box meshes are saved in UpperStreetMeshes as US_Fill_*.
/// </summary>
public static partial class IndustrialUpperStreetFill
{
    const string MeshDir = "Assets/Art/IndustrialRebuild/UpperStreetMeshes";
    const string MatDir = "Assets/Art/IndustrialRebuild/Materials";
    const string LS = "Assets/LeartesStudios/";
    const string MLT = LS + "MedievalLakesideTown/HDRP/Art/Prefabs/";
    const string DV = LS + "DemonicVillage/Art/Prefabs/";
    const string FWT = LS + "FireWatchTower/HDRP/Art/Prefabs/";
    const string LA = LS + "Art/Prefabs/";
    const float ST = 7.0f, W = 7.14f;           // street / sidewalk top
    const float TrackZ = -270f, Rail = 1.34f;   // track centre line, half gauge
    const float WallS = -275.9f;                // inner face of the south yard wall

    [MenuItem("SRPG/Additions/Industrial - Upper Street (Reference) - Street Fill Build")]
    public static void BuildMenu() { Debug.Log("[StreetFill] " + Build()); }
    [MenuItem("SRPG/Additions/Industrial - Upper Street (Reference) - Street Fill Remove")]
    public static void RemoveMenu() { Debug.Log("[StreetFill] " + Remove()); }

    static Transform Root()
    {
        var s = SceneManager.GetSceneByName("Kirkestrand_Industrial");
        if (!s.isLoaded) return null;
        var r = s.GetRootGameObjects().FirstOrDefault(g => g.name == "Industrial Upper Street");
        return r ? r.transform : null;
    }

    static Material wood, iron, coal;
    static System.Text.StringBuilder log;

    public static string Build()
    {
        var root = Root(); if (!root) return "Kirkestrand_Industrial / Industrial Upper Street not found";
        if (root.Find("Street Fill")) return "already built (Remove first)";
        if (!AssetDatabase.IsValidFolder(MeshDir)) AssetDatabase.CreateFolder("Assets/Art/IndustrialRebuild", "UpperStreetMeshes");
        log = new System.Text.StringBuilder(); meshN = 0; meshPrefix = "US_Fill_";
        wood = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/IR_DoorWood.mat");   // M_Wood turns white on vertical faces here
        iron = DarkIron();
        coal = CoalMaterial();

        var fill = new GameObject("Street Fill"); Undo.RegisterCreatedObjectUndo(fill, "Street Fill"); fill.transform.SetParent(root, false);
        RailWagons(Group(fill.transform, "Rail Wagons"));
        SouthWall(Group(fill.transform, "South Wall Clutter"));
        HallFacade(Group(fill.transform, "Hall Facade"));
        People(Group(fill.transform, "Street People"));
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        return "built" + log;
    }

    public static string Remove()
    {
        var root = Root(); if (!root) return "not found";
        var f = root.Find("Street Fill"); if (!f) return "nothing to remove";
        Undo.DestroyObjectImmediate(f.gameObject);
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        return "Street Fill removed";
    }

    // ------------------------------------------------------------------ 1. rail wagons
    static void RailWagons(Transform g)
    {
        // plank flatcar
        var fc = Group(g, "Flatcar (planks)"); float x = -245.6f, L = 4.8f, Wd = 2.9f;
        Wheels(fc, x, 1.55f);
        Box(fc, "Sill North", new Vector3(x, ST + 0.86f, TrackZ + 1.2f), new Vector3(L, 0.24f, 0.2f), iron, 1f, false);
        Box(fc, "Sill South", new Vector3(x, ST + 0.86f, TrackZ - 1.2f), new Vector3(L, 0.24f, 0.2f), iron, 1f, false);
        Box(fc, "Deck", new Vector3(x, ST + 1.04f, TrackZ), new Vector3(L, 0.12f, Wd), wood, 1.2f, true);
        foreach (var e in new[] { -1, 1 })
        {
            Box(fc, e < 0 ? "Headstock West" : "Headstock East", new Vector3(x + e * (L / 2 + 0.08f), ST + 0.86f, TrackZ), new Vector3(0.16f, 0.3f, Wd), iron, 1f, false);
            foreach (var bz in new[] { -0.8f, 0.8f })
                Box(fc, "Buffer", new Vector3(x + e * (L / 2 + 0.26f), ST + 0.86f, TrackZ + bz), new Vector3(0.2f, 0.16f, 0.16f), iron, 1f, false);
        }
        foreach (var sz in new[] { -1, 1 }) foreach (var sx in new[] { -1.9f, 0f, 1.9f })
                Box(fc, "Stake", new Vector3(x + sx, ST + 1.6f, TrackZ + sz * (Wd / 2 - 0.05f)), new Vector3(0.1f, 1.0f, 0.1f), wood, 1f, false);
        P(fc, FWT + "SM_WoodenPlanks", new Vector3(x, ST + 1.14f, TrackZ), 0, Vector3.one * 0.95f);
        Blocker(fc, new Vector3(x, ST + 1.1f, TrackZ), new Vector3(L + 0.6f, 2.2f, Wd));

        // coal tub coupled behind it (west)
        var ct = Group(g, "Coal Tub"); x = -251.2f; L = 3.6f; Wd = 2.5f; float yb = ST + 0.95f, h = 1.0f;
        Wheels(ct, x, 1.1f);
        Box(ct, "Floor", new Vector3(x, yb, TrackZ), new Vector3(L, 0.1f, Wd), wood, 1.2f, true);
        Box(ct, "Side North", new Vector3(x, yb + h / 2, TrackZ + Wd / 2 - 0.04f), new Vector3(L, h, 0.08f), wood, 1.2f, true);
        Box(ct, "Side South", new Vector3(x, yb + h / 2, TrackZ - Wd / 2 + 0.04f), new Vector3(L, h, 0.08f), wood, 1.2f, true);
        Box(ct, "End West", new Vector3(x - L / 2 + 0.04f, yb + h / 2, TrackZ), new Vector3(0.08f, h, Wd - 0.16f), wood, 1.2f, true);
        Box(ct, "End East", new Vector3(x + L / 2 - 0.04f, yb + h / 2, TrackZ), new Vector3(0.08f, h, Wd - 0.16f), wood, 1.2f, true);
        // iron rim and corner straps
        Box(ct, "Rim North", new Vector3(x, yb + h, TrackZ + Wd / 2 - 0.03f), new Vector3(L + 0.04f, 0.1f, 0.12f), iron, 1f, false);
        Box(ct, "Rim South", new Vector3(x, yb + h, TrackZ - Wd / 2 + 0.03f), new Vector3(L + 0.04f, 0.1f, 0.12f), iron, 1f, false);
        Box(ct, "Rim West", new Vector3(x - L / 2 + 0.03f, yb + h, TrackZ), new Vector3(0.12f, 0.1f, Wd), iron, 1f, false);
        Box(ct, "Rim East", new Vector3(x + L / 2 - 0.03f, yb + h, TrackZ), new Vector3(0.12f, 0.1f, Wd), iron, 1f, false);
        foreach (var sx in new[] { -1, 1 }) foreach (var sz in new[] { -1, 1 })
                Box(ct, "Corner Strap", new Vector3(x + sx * (L / 2 - 0.01f), yb + h / 2, TrackZ + sz * (Wd / 2 - 0.01f)), new Vector3(0.12f, h, 0.12f), iron, 1f, false);
        foreach (var sx in new[] { -0.6f, 0.6f })
        {
            Box(ct, "Band North", new Vector3(x + sx, yb + h / 2, TrackZ + Wd / 2 + 0.01f), new Vector3(0.1f, h, 0.03f), iron, 1f, false);
            Box(ct, "Band South", new Vector3(x + sx, yb + h / 2, TrackZ - Wd / 2 - 0.01f), new Vector3(0.1f, h, 0.03f), iron, 1f, false);
        }
        foreach (var e in new[] { -1, 1 }) foreach (var bz in new[] { -0.7f, 0.7f })
                Box(ct, "Buffer", new Vector3(x + e * (L / 2 + 0.12f), ST + 0.86f, TrackZ + bz), new Vector3(0.2f, 0.16f, 0.16f), iron, 1f, false);
        Box(ct, "Coal Bed", new Vector3(x, yb + h - 0.12f, TrackZ), new Vector3(L - 0.18f, 0.06f, Wd - 0.18f), coal, 1f, false);
        Blocker(ct, new Vector3(x, ST + 1.0f, TrackZ), new Vector3(L + 0.4f, 2.0f, Wd));
        Prim(ct, PrimitiveType.Sphere, "Coal Heap", new Vector3(x, yb + h - 0.1f, TrackZ), Quaternion.identity, new Vector3(L * 0.8f, 0.6f, Wd * 0.75f), coal);
        Prim(ct, PrimitiveType.Sphere, "Coal Heap Small", new Vector3(x + 0.9f, yb + h - 0.06f, TrackZ + 0.5f), Quaternion.Euler(0, 30, 0), new Vector3(1.1f, 0.4f, 0.9f), coal);
        Prim(ct, PrimitiveType.Sphere, "Coal Heap Small", new Vector3(x - 1.0f, yb + h - 0.06f, TrackZ - 0.45f), Quaternion.Euler(0, -20, 0), new Vector3(1.0f, 0.35f, 0.9f), coal);
        Box(ct, "Coupling", new Vector3((-245.6f - 2.4f - 0.36f + x + L / 2 + 0.22f) / 2, ST + 0.86f, TrackZ), new Vector3(0.5f, 0.06f, 0.06f), iron, 1f, false);

        // hand cart at the south curb, in the street
        P(g, MLT + "SM_Cart", new Vector3(-258.4f, ST, -272.7f), 96, Vector3.one);
        log.Append(", wagons");
    }

    static void Wheels(Transform t, float x, float dx)
    {
        float r = 0.42f, y = ST + r;
        foreach (var sx in new[] { -dx, dx })
        {
            foreach (var sz in new[] { -1, 1 })
            {
                Prim(t, PrimitiveType.Cylinder, "Wheel", new Vector3(x + sx, y, TrackZ + sz * (Rail - 0.02f)), Quaternion.Euler(90, 0, 0), new Vector3(r * 2, 0.06f, r * 2), iron);
                Prim(t, PrimitiveType.Cylinder, "Wheel Flange", new Vector3(x + sx, y, TrackZ + sz * (Rail - 0.11f)), Quaternion.Euler(90, 0, 0), new Vector3(r * 2 + 0.1f, 0.025f, r * 2 + 0.1f), iron);
            }
            Prim(t, PrimitiveType.Cylinder, "Axle", new Vector3(x + sx, y, TrackZ), Quaternion.Euler(90, 0, 0), new Vector3(0.12f, Rail + 0.08f, 0.12f), iron);
            Box(t, "Axle Box North", new Vector3(x + sx, y + 0.12f, TrackZ + Rail + 0.12f), new Vector3(0.32f, 0.34f, 0.14f), iron, 1f, false);
            Box(t, "Axle Box South", new Vector3(x + sx, y + 0.12f, TrackZ - Rail - 0.12f), new Vector3(0.32f, 0.34f, 0.14f), iron, 1f, false);
        }
    }

    // ------------------------------------------------------------------ 2. south wall
    static void SouthWall(Transform g)
    {
        float z = WallS + 0.65f;
        // bay -266.9..-262.1: firewood and a ladder against the wall
        var b = Group(g, "Firewood and Ladder");
        P(b, FWT + "SM_WoodPile_02", new Vector3(-265.3f, W, z), 0, Vector3.one);
        P(b, MLT + "SM_Ladder", new Vector3(-263.4f, W, WallS + 0.05f), 180, Vector3.one);
        // bay -257.2..-252.5: long wood stack and a chopping block
        b = Group(g, "Wood Stack");
        P(b, FWT + "SM_WoodPile_01", new Vector3(-254.85f, W, WallS + 0.7f), 0, new Vector3(0.82f, 0.9f, 0.9f));
        P(b, MLT + "SM_ChoppingLog_AA", new Vector3(-253.6f, W, -274.45f), 0, Vector3.one);
        P(b, FWT + "SM_WoodPile", new Vector3(-256.3f, W + 0.2f, -274.55f), 40, Vector3.one * 0.6f);
        // bay -247.8..-243: iron stock (H-beams) and a bucket
        b = Group(g, "Iron Stock");
        Beam(b, new Vector3(-245.4f, W, WallS + 0.35f));
        Beam(b, new Vector3(-245.4f, W, WallS + 0.8f));
        Beam(b, new Vector3(-245.3f, W + 0.37f, WallS + 0.57f));
        P(b, FWT + "SM_Bucket01", new Vector3(-243.9f, W, -274.6f), 20, Vector3.one);
        // bay -238.1..-233.4: crates and sacks
        b = Group(g, "Crates and Sacks");
        P(b, MLT + "SM_Wooden_Crate", new Vector3(-236.9f, W, z - 0.1f), 90, Vector3.one * 1.4f);
        P(b, MLT + "SM_Wooden_Crate_02", new Vector3(-235.7f, W, z - 0.1f), 90, Vector3.one * 1.4f);
        P(b, MLT + "SM_Wooden_Crate", new Vector3(-236.3f, W + 0.43f, z - 0.1f), 84, Vector3.one * 1.4f);
        P(b, MLT + "SM_Sack_01", new Vector3(-234.6f, W, z - 0.15f), 10, Vector3.one * 1.3f);
        P(b, MLT + "SM_Sack_01", new Vector3(-234.1f, W, z + 0.25f), 70, Vector3.one * 1.3f);
        P(b, MLT + "SM_Sack_01", new Vector3(-234.35f, W + 0.45f, z + 0.05f), 140, Vector3.one * 1.25f);
        // bay -233.4..-226.9: a hand cart parked along the wall
        b = Group(g, "Parked Cart");
        P(b, MLT + "SM_Cart", new Vector3(-229.4f, W, WallS + 0.95f), 92, Vector3.one);
        P(b, MLT + "SM_Sack_01", new Vector3(-231.6f, W, z), 0, Vector3.one * 1.3f);
        // bay -221.8..-216.1: log pile and chopping block
        b = Group(g, "Log Pile");
        P(b, DV + "SM_Logs", new Vector3(-219.3f, W, WallS + 0.75f), 90, Vector3.one);
        P(b, MLT + "SM_ChoppingLog_AA", new Vector3(-217.4f, W, -274.6f), 0, Vector3.one);
        // bay -210.3..-205.3: crates, sacks, bucket
        b = Group(g, "Crates by the Gate Road");
        P(b, MLT + "SM_Wooden_Crate_02", new Vector3(-208.6f, W, z - 0.1f), 90, Vector3.one * 1.4f);
        P(b, MLT + "SM_Wooden_Crate", new Vector3(-208.6f, W + 0.43f, z - 0.1f), 96, Vector3.one * 1.4f);
        P(b, MLT + "SM_Sack_01", new Vector3(-207.3f, W, z), 30, Vector3.one * 1.3f);
        P(b, FWT + "SM_Bucket01", new Vector3(-206.5f, W, -274.7f), 0, Vector3.one);
        log.Append(", south wall");
    }

    // one H-beam lying along x, section ~0.37 m, length 2.4 m
    static void Beam(Transform t, Vector3 foot)
    {
        P(t, LA + "SM_Hbeam_2m", foot + new Vector3(1.2f, 0.185f, 0), 0, new Vector3(0.35f, 1.2f, 0.35f), Quaternion.Euler(0, 0, 90));
    }

    // ------------------------------------------------------------------ 3. hall facade
    static void HallFacade(Transform g)
    {
        var s = Group(g, "Hanging Signs");
        P(s, MLT + "SM_MetalSign_01", new Vector3(-251.15f, 10.2f, -262.55f), 0, Vector3.one);
        P(s, MLT + "SM_MetalSign_01", new Vector3(-238.3f, 10.2f, -262.55f), 0, Vector3.one);
        log.Append(", facade");
    }

    // ------------------------------------------------------------------ 4. people
    static void People(Transform g)
    {
        var s = g.gameObject.scene;
        var npc = s.GetRootGameObjects().FirstOrDefault(r => r.name == "NPC");
        if (!npc) { log.Append(", NO NPC root - people skipped"); return; }
        void Copy(string src, string name, Vector3 pos, float rotY)
        {
            var o = npc.transform.Find(src); if (!o) { log.Append(", missing NPC " + src); return; }
            var c = Object.Instantiate(o.gameObject); c.name = name; Undo.RegisterCreatedObjectUndo(c, "Street Fill");
            c.transform.SetParent(g, false); c.transform.localScale = o.localScale;
            c.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, rotY, 0));
            c.SetActive(true);
        }
        Copy("WomanWorker2@Holding Idle", "Stall Vendor", new Vector3(-247.3f, W, -262.7f), 180);
        Copy("Old_worker", "Stall Customer", new Vector3(-247.0f, W, -265.25f), 0);
        Copy("Male_worker3", "Talking Worker A", new Vector3(-241.8f, W, -263.6f), 113);
        Copy("WomanWorker1", "Talking Worker B", new Vector3(-240.4f, W, -264.2f), 293);
        Copy("WomanWorker3@One Shoulder Lean", "Leaning Worker", new Vector3(-259.6f, W, WallS + 0.25f), 0);   // back to the wall, like the original
        Copy("Boy_worker", "Boy by the Wagons", new Vector3(-254.0f, ST, -268.1f), 100);
        Copy("Male_Worker02", "Carter", new Vector3(-227.2f, W, -274.6f), 270);
        log.Append(", people");
    }

    // ------------------------------------------------------------------ helpers
    static Transform Group(Transform parent, string name)
    {
        var g = new GameObject(name); Undo.RegisterCreatedObjectUndo(g, "Street Fill"); g.transform.SetParent(parent, false); return g.transform;
    }

    static void P(Transform parent, string prefab, Vector3 pos, float rotY, Vector3 scale, Quaternion? extra = null)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(prefab + ".prefab"); if (!pf) { log.Append(", missing " + prefab); return; }
        var g = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent.gameObject.scene);
        Undo.RegisterCreatedObjectUndo(g, "Street Fill"); g.transform.SetParent(parent, false);
        g.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, rotY, 0) * (extra ?? Quaternion.identity));
        g.transform.localScale = scale;
    }

    static GameObject Prim(Transform parent, PrimitiveType type, string name, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
    {
        var g = GameObject.CreatePrimitive(type); g.name = name; Undo.RegisterCreatedObjectUndo(g, "Street Fill");
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false); g.transform.SetPositionAndRotation(pos, rot); g.transform.localScale = scale;
        g.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return g;
    }

    // one invisible box collider for the whole wagon, so the player walks around it, not under the deck
    static void Blocker(Transform t, Vector3 center, Vector3 size)
    {
        var c = Undo.AddComponent<BoxCollider>(t.gameObject); c.center = center - t.position; c.size = size;
    }

    // plain dark iron (no texture) for the wagon frames, wheels and straps
    static Material DarkIron()
    {
        var path = MatDir + "/M_IND_WagonIron.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        m = new Material(AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/IR_Iron.mat")) { name = "M_IND_WagonIron" };
        foreach (var t in m.GetTexturePropertyNames()) m.SetTexture(t, null);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.16f, 0.15f, 0.14f));
        if (m.HasProperty("_Color")) m.SetColor("_Color", new Color(0.16f, 0.15f, 0.14f));
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.55f);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.3f);
        m.DisableKeyword("_NORMALMAP"); m.DisableKeyword("_METALLICSPECGLOSSMAP");
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Material CoalMaterial()
    {
        var path = MatDir + "/M_IND_Coal.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        var src = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/IR_Iron.mat");
        m = new Material(src) { name = "M_IND_Coal" };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.07f, 0.07f, 0.075f));
        if (m.HasProperty("_Color")) m.SetColor("_Color", new Color(0.07f, 0.07f, 0.075f));
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.35f);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static int meshN;
    static string meshPrefix = "US_Fill_";
    static void Box(Transform parent, string name, Vector3 center, Vector3 size, Material mat, float tile, bool collider, Quaternion? rot = null)
    {
        var h = size * 0.5f; var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tr = new List<int>();
        void Face(Vector3 nrm, Vector3 u, Vector3 w, float su, float sw)
        {
            int i = v.Count; var c = Vector3.Scale(nrm, h); var hu = u * (su / 2); var hw = w * (sw / 2);
            v.Add(c - hu - hw); v.Add(c + hu - hw); v.Add(c + hu + hw); v.Add(c - hu + hw);
            for (int k = 0; k < 4; k++) n.Add(nrm);
            uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(su / tile, 0)); uv.Add(new Vector2(su / tile, sw / tile)); uv.Add(new Vector2(0, sw / tile));
            tr.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });   // clockwise seen from outside (Unity front face)
        }
        Face(Vector3.back, Vector3.left, Vector3.up, size.x, size.y); Face(Vector3.forward, Vector3.right, Vector3.up, size.x, size.y);
        Face(Vector3.left, Vector3.forward, Vector3.up, size.z, size.y); Face(Vector3.right, Vector3.back, Vector3.up, size.z, size.y);
        Face(Vector3.up, Vector3.left, Vector3.forward, size.x, size.z); Face(Vector3.down, Vector3.right, Vector3.forward, size.x, size.z);
        // a rebuild reuses the mesh asset of the same piece (same name and number) instead of leaving orphans behind
        var mName = meshPrefix + name.Replace(' ', '_') + "_" + (++meshN);
        var path = $"{MeshDir}/{mName}.asset";
        var m = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool isNew = !m;
        if (isNew) m = new Mesh { name = mName }; else m.Clear();
        m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tr, 0); m.RecalculateTangents(); m.RecalculateBounds();
        if (isNew) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
        var g = new GameObject(name); Undo.RegisterCreatedObjectUndo(g, "Street Fill");
        g.transform.SetParent(parent, false); g.transform.SetPositionAndRotation(center, rot ?? Quaternion.identity);
        g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterial = mat;
        if (collider) g.AddComponent<BoxCollider>().size = size;
    }
}
