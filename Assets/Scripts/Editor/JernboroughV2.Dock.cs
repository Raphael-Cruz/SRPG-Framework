// Jernborough v2 - a concrete loading dock around the Parcels Annex (reference: an industrial rail-side dock - a raised
// concrete block with a lighter coping, panel piers on its faces, a timber fender on the rail edge, iron bollards,
// pipe railings, steps to the platform, a cart ramp, lamps and freight).
// Follows the annex wherever the user put it (its position and rotation); one object per piece; works on the OPEN
// Jernborough scene and does not save it. The annex is raised to the dock's top so its door opens onto the dock.

using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class JernboroughBuilder
{
    const string V2DockRoot = "Parcels Dock (concrete)";
    const float V2DockH = 0.9f;

    [MenuItem("Tools/SRPG/Jernborough v2/7. Parcels Annex - Concrete Dock")]
    public static void V2ParcelsDockMenu() { Debug.Log("[Jernborough v2] " + V2ParcelsDock()); }

    public static string V2ParcelsDock()
    {
        Scene scene = SceneManager.GetSceneByName("Jernborough");
        if (!scene.isLoaded) return "open the Jernborough scene first";
        Transform annex = null;
        foreach (GameObject r in scene.GetRootGameObjects())
            foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
                if (t.name == "Parcels Annex") { annex = t; break; }
        if (annex == null) return "Parcels Annex not found";

        foreach (GameObject r in scene.GetRootGameObjects()) if (r.name == V2DockRoot) Object.DestroyImmediate(r);
        string dir = V2Dir + "/Meshes/Jernborough Dock";   // its own folder: the station rebuild clears Meshes/Jernborough
        if (AssetDatabase.IsValidFolder(dir)) AssetDatabase.DeleteAsset(dir);
        System.IO.Directory.CreateDirectory(dir); AssetDatabase.Refresh();
        _dockDir = dir; _dockMeshes.Clear();

        Material concrete = AssetDatabase.LoadAssetAtPath<Material>(V2Dir + "/Materials/V2_Stone.mat");
        Material coping = AssetDatabase.LoadAssetAtPath<Material>(V2Dir + "/Materials/V2_PlatformTop.mat");
        Material iron = AssetDatabase.LoadAssetAtPath<Material>(V2Dir + "/Materials/V2_Iron.mat");
        Material wood = AssetDatabase.LoadAssetAtPath<Material>(V2Dir + "/Materials/V2_DarkWood.mat");

        // the annex stands on the dock: its floor at the dock's top
        Undo.RecordObject(annex, "Parcels dock");
        Vector3 ap = annex.position;
        float ground = ap.y > V2DockH * 0.5f ? ap.y - V2DockH : ap.y;   // already raised by an earlier run
        annex.position = new Vector3(ap.x, ground + V2DockH, ap.z);

        var root = new GameObject(V2DockRoot);
        SceneManager.MoveGameObjectToScene(root, scene);
        root.transform.SetPositionAndRotation(new Vector3(ap.x, ground, ap.z), Quaternion.Euler(0f, annex.eulerAngles.y, 0f));
        Transform R = root.transform;

        // the annex: 14 long (local X) x 9 deep (local Z), door side local -Z
        const float x0 = -10.5f, x1 = 8.2f, z0 = -10f, z1 = 7f, H = V2DockH;
        float L = x1 - x0, D = z1 - z0, cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f;

        // body and top
        Box(R, "Dock Body", concrete, new Vector3(cx, (H - 0.35f) * 0.5f, cz), new Vector3(L, H + 0.35f, D), true);
        // coping all round: a lighter, slightly proud lip
        const float cw = 0.42f, ch = 0.1f, over = 0.07f;
        Box(R, "Coping North", coping, new Vector3(x1 - cw * 0.5f + over, H - ch * 0.5f + 0.03f, cz), new Vector3(cw, ch, D + over * 2f), true);
        Box(R, "Coping South", coping, new Vector3(x0 + cw * 0.5f - over, H - ch * 0.5f + 0.03f, cz), new Vector3(cw, ch, D + over * 2f), true);
        Box(R, "Coping Front", coping, new Vector3(cx, H - ch * 0.5f + 0.03f, z0 + cw * 0.5f - over), new Vector3(L - cw * 2f, ch, cw), true);
        Box(R, "Coping Back", coping, new Vector3(cx, H - ch * 0.5f + 0.03f, z1 - cw * 0.5f + over), new Vector3(L - cw * 2f, ch, cw), true);

        // panel piers on the faces (every ~3.2 m)
        var piers = Group(R, "Piers");
        int pi = 0;
        for (float x = x0 + 1.6f; x < x1 - 0.8f; x += 3.2f)
        {
            Box(piers, "Pier Front " + (++pi), concrete, new Vector3(x, (H - 0.4f) * 0.5f, z0 - 0.04f), new Vector3(0.34f, H + 0.3f - 0.12f, 0.1f), false);
            Box(piers, "Pier Back " + pi, concrete, new Vector3(x, (H - 0.4f) * 0.5f, z1 + 0.04f), new Vector3(0.34f, H + 0.3f - 0.12f, 0.1f), false);
        }
        pi = 0;
        for (float z = z0 + 1.6f; z < z1 - 0.8f; z += 3.2f)
            Box(piers, "Pier South " + (++pi), concrete, new Vector3(x0 - 0.04f, (H - 0.4f) * 0.5f, z), new Vector3(0.1f, H + 0.3f - 0.12f, 0.34f), false);

        // the rail edge (north, local +X): timber fender and iron bollards
        var edge = Group(R, "Rail Edge");
        Box(edge, "Fender", wood, new Vector3(x1 + 0.12f, H - 0.32f, cz), new Vector3(0.16f, 0.26f, D - 0.6f), true);
        for (int i = 0; i < 6; i++)
            Box(edge, "Fender Bolt " + (i + 1), iron, new Vector3(x1 + 0.21f, H - 0.32f, z0 + 0.8f + i * (D - 1.6f) / 5f), new Vector3(0.04f, 0.1f, 0.1f), false);
        Bollard(edge, "Bollard 1", iron, new Vector3(x1 - 0.55f, H, z0 + 1.4f));
        Bollard(edge, "Bollard 2", iron, new Vector3(x1 - 0.55f, H, z1 - 1.4f));

        // steps down to the platform (front, door side): the platform is 0.35 high
        var steps = Group(R, "Steps to Platform");
        float plat = 0.35f;
        int nSteps = 3; float rise = (H - plat) / nSteps, run = 0.36f, sw = 4f, sx = -1f;
        for (int i = 0; i < nSteps; i++)
        {
            float top = H - rise * (i + 1);
            Box(steps, "Step " + (i + 1), coping, new Vector3(sx, (top + plat - 0.05f) * 0.5f, z0 - run * (i + 0.5f)), new Vector3(sw, top - plat + 0.05f + 0.001f, run), true);
        }
        Box(steps, "Cheek North", concrete, new Vector3(sx + sw * 0.5f + 0.12f, (H + plat) * 0.5f - 0.1f, z0 - run * nSteps * 0.5f), new Vector3(0.24f, H - plat + 0.2f, run * nSteps), true);
        Box(steps, "Cheek South", concrete, new Vector3(sx - sw * 0.5f - 0.12f, (H + plat) * 0.5f - 0.1f, z0 - run * nSteps * 0.5f), new Vector3(0.24f, H - plat + 0.2f, run * nSteps), true);

        // the cart ramp (south side, down to the yard)
        var ramp = Group(R, "Cart Ramp");
        const float rl = 5f, rw = 2.8f, rz = 2.6f;
        RampPiece(ramp, "Ramp", concrete, new Vector3(x0, H, rz), new Vector3(x0 - rl, 0.02f, rz), rw);
        Wedge(ramp, "Ramp Side West", concrete, new Vector3(x0, H, rz - rw * 0.5f - 0.1f), new Vector3(x0 - rl, 0f, rz - rw * 0.5f - 0.1f), 0.2f);
        Wedge(ramp, "Ramp Side East", concrete, new Vector3(x0, H, rz + rw * 0.5f + 0.1f), new Vector3(x0 - rl, 0f, rz + rw * 0.5f + 0.1f), 0.2f);

        // pipe railings: the back edge and the south edge (gap for the ramp)
        var rails = Group(R, "Railings");
        Railing(rails, "Railing Back", iron, new Vector3(x0 + 0.25f, H, z1 - 0.2f), new Vector3(x1 - 0.25f, H, z1 - 0.2f));
        Railing(rails, "Railing South A", iron, new Vector3(x0 + 0.2f, H, z0 + 0.25f), new Vector3(x0 + 0.2f, H, rz - rw * 0.5f - 0.15f));
        Railing(rails, "Railing South B", iron, new Vector3(x0 + 0.2f, H, rz + rw * 0.5f + 0.15f), new Vector3(x0 + 0.2f, H, z1 - 0.25f));

        // lamps: copies of the platform's own lantern post
        int lamps = 0;
        Transform lantern = null;
        foreach (GameObject r in scene.GetRootGameObjects())
            foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("Platform Lantern")) { lantern = t; break; }
        if (lantern != null)
            foreach (Vector3 at in new[] { new Vector3(x1 - 0.5f, H, z0 + 0.5f), new Vector3(x0 + 0.6f, H, z1 - 0.6f) })
            {
                var l = Object.Instantiate(lantern.gameObject, R);
                l.name = "Dock Lantern " + (++lamps);
                l.transform.SetPositionAndRotation(R.TransformPoint(at), lantern.rotation);
            }

        // freight on the dock (the same prop packs the yard uses)
        var cargo = Group(R, "Freight");
        string F = "Assets/LeartesStudios/";
        var props = new (string path, Vector3 at, float yaw)[]
        {
            (F + "Cyberpunk Port City/HDRP/Art/Prefabs/SM_Pallet.prefab", new Vector3(x1 - 1.6f, H, -7.8f), 8f),
            (F + "MedievalLakesideTown/HDRP/Art/Prefabs/SM_Wooden_Crate.prefab", new Vector3(x1 - 1.6f, H + 0.15f, -7.8f), 12f),
            (F + "MedievalLakesideTown/HDRP/Art/Prefabs/SM_Wooden_Crate.prefab", new Vector3(x1 - 2.9f, H, -8.4f), -20f),
            (F + "UnderwaterShip/Art/Prefabs/SM_Crate.prefab", new Vector3(x1 - 1.4f, H, 4.9f), 3f),
            (F + "MedievalLakesideTown/HDRP/Art/Prefabs/SM_SackSet01_LOD0.prefab", new Vector3(-8.6f, H, -8.6f), 40f),
            (F + "FireWatchTower/HDRP/Art/Prefabs/SM_Box01.prefab", new Vector3(-9.1f, H, 5.6f), 0f),
            ("Assets/Art/Props/Barrel Blue/SM_Barrel_2_Blue.prefab", new Vector3(x1 - 1.1f, H, 2.9f), 0f),
            ("Assets/Art/Props/Barrel Blue/SM_Barrel_2_Blue.prefab", new Vector3(x1 - 1.9f, H, 3.3f), 70f),
        };
        int placed = 0;
        foreach (var p in props)
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>(p.path);
            if (pf == null) continue;
            var g = (GameObject)PrefabUtility.InstantiatePrefab(pf, scene);
            g.transform.SetParent(cargo, false);
            g.transform.localPosition = p.at;
            g.transform.localRotation = Quaternion.Euler(0f, p.yaw, 0f);
            placed++;
        }
        // the crate on the pallet sits on it
        AssetDatabase.SaveAssets();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        return $"dock {L:0.#} x {D:0.#} m, {H} m high; annex raised to {annex.position.y:0.00}; {lamps} lamps, {placed} props (scene not saved)";
    }

    static string _dockDir;
    static readonly Dictionary<string, Mesh> _dockMeshes = new Dictionary<string, Mesh>();



    // a box with world-scale UVs (1 tile = 2.5 m), one object, its own collider
    static void Box(Transform parent, string name, Material m, Vector3 local, Vector3 size, bool collide)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = local;
        g.AddComponent<MeshFilter>().sharedMesh = BoxMesh(size);
        g.AddComponent<MeshRenderer>().sharedMaterial = m;
        if (collide) g.AddComponent<BoxCollider>().size = size;
        g.isStatic = true;
    }

    static Mesh BoxMesh(Vector3 s)
    {
        string key = s.x.ToString("0.###") + "x" + s.y.ToString("0.###") + "x" + s.z.ToString("0.###");
        if (_dockMeshes.TryGetValue(key, out Mesh cached)) return cached;
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        Vector3 h = s * 0.5f;
        void Face(Vector3 nrm, Vector3 u, Vector3 w, float su, float sw)
        {
            int i = v.Count;
            Vector3 c = Vector3.Scale(nrm, h);
            Vector3[] q = { c - u - w, c + u - w, c + u + w, c - u + w };
            foreach (Vector3 p in q) { v.Add(p); n.Add(nrm); }
            uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(su, 0)); uv.Add(new Vector2(su, sw)); uv.Add(new Vector2(0, sw));
            if (Vector3.Dot(Vector3.Cross(q[1] - q[0], q[2] - q[0]), nrm) > 0f) { t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3); }
            else { t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2); }
        }
        const float T = 2.5f;
        Face(Vector3.up, new Vector3(h.x, 0, 0), new Vector3(0, 0, h.z), s.x / T, s.z / T);
        Face(Vector3.down, new Vector3(h.x, 0, 0), new Vector3(0, 0, h.z), s.x / T, s.z / T);
        Face(Vector3.right, new Vector3(0, 0, h.z), new Vector3(0, h.y, 0), s.z / T, s.y / T);
        Face(Vector3.left, new Vector3(0, 0, h.z), new Vector3(0, h.y, 0), s.z / T, s.y / T);
        Face(Vector3.forward, new Vector3(h.x, 0, 0), new Vector3(0, h.y, 0), s.x / T, s.y / T);
        Face(Vector3.back, new Vector3(h.x, 0, 0), new Vector3(0, h.y, 0), s.x / T, s.y / T);
        return SaveDockMesh(key, v, n, uv, t);
    }

    static Mesh SaveDockMesh(string key, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t)
    {
        var m = new Mesh { name = "Dock " + key };
        m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
        m.RecalculateTangents(); m.RecalculateBounds();
        AssetDatabase.CreateAsset(m, _dockDir + "/Dock_" + key.Replace(".", "_") + "_" + _dockMeshes.Count + ".asset");
        _dockMeshes[key] = m;
        return m;
    }

    // a sloped slab from a (top) to b (bottom), its centre line; the body underneath is a wedge (one object)
    static void RampPiece(Transform parent, string name, Material m, Vector3 a, Vector3 b, float width)
    {
        Vector3 dir = b - a; dir.y = 0f; Vector3 side = Vector3.Cross(Vector3.up, dir.normalized) * (width * 0.5f);
        float len = dir.magnitude;
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        Vector3 a0 = a - side, a1 = a + side, b0 = b - side, b1 = b + side;
        Vector3 ga0 = new Vector3(a0.x, 0f, a0.z), ga1 = new Vector3(a1.x, 0f, a1.z);
        void Q(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 want, float su, float sv)
        {
            int i = v.Count; Vector3 nr = Vector3.Cross(p1 - p0, p2 - p0).normalized;
            bool flip = Vector3.Dot(nr, want) < 0f; if (flip) nr = -nr;
            foreach (Vector3 p in new[] { p0, p1, p2, p3 }) { v.Add(p); n.Add(nr); }
            uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(su, 0)); uv.Add(new Vector2(su, sv)); uv.Add(new Vector2(0, sv));
            if (!flip) { t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3); }
            else { t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2); }
        }
        Q(a0, b0, b1, a1, Vector3.up, len / 2.5f, width / 2.5f);                 // the slope
        Q(ga0, a0, a1, ga1, -dir.normalized * -1f, width / 2.5f, a.y / 2.5f);    // the back (against the dock)
        // sides: triangles as degenerate quads
        Q(ga0, b0, a0, a0, -side, len / 2.5f, a.y / 2.5f);
        Q(ga1, b1, a1, a1, side, len / 2.5f, a.y / 2.5f);
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        Mesh mesh = SaveDockMesh(parent.name + "_" + name, v, n, uv, t);
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        g.AddComponent<MeshRenderer>().sharedMaterial = m;
        g.AddComponent<MeshCollider>().sharedMesh = mesh;
        g.isStatic = true;
    }

    // a low side wall along the ramp: a wedge from a (high) to b (low), thickness w
    static void Wedge(Transform parent, string name, Material m, Vector3 a, Vector3 b, float w)
    {
        RampPiece(parent, name, m, a + Vector3.up * 0.12f, b + Vector3.up * 0.12f, w);
    }

    static void Bollard(Transform parent, string name, Material m, Vector3 at)
    {
        var g = Group(parent, name);
        g.localPosition = at;
        var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        body.name = "Post"; body.transform.SetParent(g, false);
        body.transform.localPosition = new Vector3(0f, 0.3f, 0f); body.transform.localScale = new Vector3(0.28f, 0.3f, 0.28f);
        body.GetComponent<MeshRenderer>().sharedMaterial = m;
        var cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cap.name = "Cap"; cap.transform.SetParent(g, false);
        cap.transform.localPosition = new Vector3(0f, 0.62f, 0f); cap.transform.localScale = new Vector3(0.38f, 0.04f, 0.38f);
        cap.GetComponent<MeshRenderer>().sharedMaterial = m;
        Object.DestroyImmediate(cap.GetComponent<Collider>());
    }

    // posts every ~1.7 m with two pipe rails
    static void Railing(Transform parent, string name, Material m, Vector3 a, Vector3 b)
    {
        var g = Group(parent, name);
        Vector3 d = b - a; float len = d.magnitude;
        int n = Mathf.Max(1, Mathf.RoundToInt(len / 1.7f));
        for (int i = 0; i <= n; i++)
        {
            Vector3 p = Vector3.Lerp(a, b, i / (float)n);
            var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            post.name = "Post " + (i + 1); post.transform.SetParent(g, false);
            post.transform.localPosition = p + Vector3.up * 0.52f; post.transform.localScale = new Vector3(0.06f, 0.52f, 0.06f);
            post.GetComponent<MeshRenderer>().sharedMaterial = m;
            Object.DestroyImmediate(post.GetComponent<Collider>());
        }
        foreach (float y in new[] { 0.55f, 1.02f })
        {
            var rail = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rail.name = y < 0.8f ? "Rail Mid" : "Rail Top"; rail.transform.SetParent(g, false);
            rail.transform.localPosition = (a + b) * 0.5f + Vector3.up * y;
            rail.transform.localRotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
            rail.transform.localScale = new Vector3(0.05f, len * 0.5f, 0.05f);
            rail.GetComponent<MeshRenderer>().sharedMaterial = m;
            if (y < 0.8f) Object.DestroyImmediate(rail.GetComponent<Collider>());
            else { var c = rail.GetComponent<CapsuleCollider>(); if (c != null) c.radius = 1.6f; }   // keeps the player on the dock
        }
    }
}
