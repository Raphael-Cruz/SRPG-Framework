// Jernborough v2 - the second concrete dock ("Parcels Dock (concrete) (1)" / Dock Body2) made into an island in the
// water (user's reference, 2026-12-20): the canal quay wall (brick_wall_1 in IR_CanalBrick_Lime, same as the walls
// round the station water) on all four sides from below the water up under the coping, stone corner piers with caps,
// iron bollards on the coping, iron ladders down to the water and two more dock lanterns on the free corners.
// The dock's own Piers are switched off (the wall replaces them; nothing deleted). Works on the OPEN scene, not saved.
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class JernboroughBuilder
{
    const string V2IslandRoot = "Dock Island (quay walls)";

    [MenuItem("Tools/SRPG/Jernborough v2/7b. Dock Body2 - Island Quay Walls")]
    public static void V2DockIslandMenu() { Debug.Log("[Jernborough v2] " + V2DockIsland()); }

    public static string V2DockIsland()
    {
        Scene scene = SceneManager.GetSceneByName("Jernborough");
        if (!scene.isLoaded) return "open the Jernborough scene first";
        Transform dock = null, body = null;
        foreach (GameObject r in scene.GetRootGameObjects())
            foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
                if (t.name == "Dock Body2") { body = t; dock = t.parent; }
        if (body == null) return "Dock Body2 not found";

        var pf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Old Sea Port/prefabs/brick_wall_1.prefab");
        var lime = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/IndustrialRebuild/Materials/IR_CanalBrick_Lime.mat");
        var stone = AssetDatabase.LoadAssetAtPath<Material>(V2Dir + "/Materials/V2_Stone.mat");
        var top = AssetDatabase.LoadAssetAtPath<Material>(V2Dir + "/Materials/V2_PlatformTop.mat");
        var iron = AssetDatabase.LoadAssetAtPath<Material>(V2Dir + "/Materials/V2_Iron.mat");
        if (pf == null || lime == null || stone == null || iron == null) return "a prefab or material is missing";

        float waterY = V2HoleWaterY;
        foreach (GameObject r in scene.GetRootGameObjects())
            if (r.name == V2WaterRoot) { Transform w = r.transform.Find("Water"); if (w != null) waterY = w.position.y; }

        // the dock's footprint (world): body mesh bounds through its transform
        Mesh bm = body.GetComponent<MeshFilter>().sharedMesh;
        Bounds lb = bm.bounds;
        Vector3 sc = body.lossyScale;
        float hx = lb.extents.x * sc.x, hz = lb.extents.z * sc.z;
        float deckY = body.TransformPoint(new Vector3(0f, lb.max.y, 0f)).y;
        Vector3 c = body.TransformPoint(lb.center); c.y = 0f;

        // replace only our own island
        foreach (GameObject r in scene.GetRootGameObjects()) if (r.name == V2IslandRoot) Object.DestroyImmediate(r);
        var rootGo = new GameObject(V2IslandRoot);
        SceneManager.MoveGameObjectToScene(rootGo, scene);
        Transform root = rootGo.transform;
        root.position = c;
        root.rotation = Quaternion.Euler(0f, body.eulerAngles.y, 0f);

        _dockDir = V2Dir + "/Meshes/Jernborough Dock Island";   // our generated meshes only
        if (AssetDatabase.IsValidFolder(_dockDir)) AssetDatabase.DeleteAsset(_dockDir);
        System.IO.Directory.CreateDirectory(_dockDir); AssetDatabase.Refresh();
        _dockMeshes.Clear();

        // brick_wall_1 depth (its local z) to put the outer face on the dock edge
        var probe = (GameObject)PrefabUtility.InstantiatePrefab(pf);
        probe.transform.position = Vector3.zero; probe.transform.rotation = Quaternion.identity;
        Bounds pb = default; bool any = false;
        foreach (Renderer r in probe.GetComponentsInChildren<Renderer>()) { if (!any) { pb = r.bounds; any = true; } else pb.Encapsulate(r.bounds); }
        Object.DestroyImmediate(probe);
        float pz0 = pb.min.z, pz1 = pb.max.z;

        const float PL = 5.04f, PH = 3.02f, PX0 = 0.52f;
        float y0 = waterY - 1.0f, y1 = deckY - 0.08f;   // from under the water up under the coping
        float edgeOut = 0.04f;

        var walls = Group(root, "Quay Walls");
        // sides in island-local space: corners (x, z), outward normal
        var corners = new[] { new Vector3(-hx, 0, -hz), new Vector3(hx, 0, -hz), new Vector3(hx, 0, hz), new Vector3(-hx, 0, hz) };
        int pieces = 0;
        for (int s = 0; s < 4; s++)
        {
            Vector3 a = corners[s], b = corners[(s + 1) % 4];
            Vector3 dir = (b - a).normalized;
            Vector3 nrm = Vector3.Cross(dir, Vector3.up);            // outward for a counter-clockwise (seen from above) ring
            if (Vector3.Dot(nrm, (a + b) * 0.5f) < 0f) nrm = -nrm;
            float L = Vector3.Distance(a, b) + 1.0f;                  // overlap into the corner piers
            var seg = new GameObject("Quay Wall " + (s + 1));
            seg.transform.SetParent(walls, false);
            seg.transform.localRotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, dir), Vector3.up);   // local -X along the side
            Vector3 f = seg.transform.localRotation * Vector3.forward;
            float sgn = Vector3.Dot(f, nrm) > 0f ? 1f : -1f;
            float outer = Mathf.Max(pz1 * sgn, pz0 * sgn);
            Vector3 mid = (a + b) * 0.5f;
            seg.transform.localPosition = new Vector3(mid.x, y0, mid.z) - dir * (L * 0.5f) + nrm * (edgeOut - outer);
            seg.isStatic = true;
            int nx = Mathf.Max(1, Mathf.RoundToInt(L / PL)), ny = Mathf.Max(1, Mathf.RoundToInt((y1 - y0) / (PH * 1.2f)));
            float sx = L / (nx * PL), sy = (y1 - y0) / (ny * PH);
            for (int iy = 0; iy < ny; iy++)
                for (int ix = 0; ix < nx; ix++)
                {
                    var w = (GameObject)PrefabUtility.InstantiatePrefab(pf, scene);
                    w.transform.SetParent(seg.transform, false);
                    w.transform.localPosition = new Vector3(-(PX0 + ix * PL) * sx, iy * PH * sy, 0f);
                    w.transform.localRotation = Quaternion.identity;
                    w.transform.localScale = new Vector3(sx, sy, 1f);
                    foreach (var wr in w.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        var mats = wr.sharedMaterials;
                        for (int i = 0; i < mats.Length; i++) mats[i] = lime;
                        wr.sharedMaterials = mats;
                    }
                    foreach (var t2 in w.GetComponentsInChildren<Transform>(true)) t2.gameObject.isStatic = true;
                    pieces++;
                }
        }

        // corner piers: dressed stone, a little proud of the walls and the deck, with a cap
        var piers = Group(root, "Corner Piers");
        float pierTop = deckY + 0.3f, pierBot = waterY - 1.0f;
        for (int i = 0; i < 4; i++)
        {
            Vector3 k = corners[i];
            Vector3 o = new Vector3(Mathf.Sign(k.x), 0f, Mathf.Sign(k.z)) * 0.3f;
            var g = Group(piers, "Corner Pier " + (i + 1));
            g.localPosition = new Vector3(k.x, 0f, k.z) + o;
            Box(g, "Pier", stone, new Vector3(0f, (pierTop + pierBot) * 0.5f, 0f), new Vector3(1.7f, pierTop - pierBot, 1.7f), true);
            Box(g, "Cap", top != null ? top : stone, new Vector3(0f, pierTop + 0.07f, 0f), new Vector3(1.95f, 0.14f, 1.95f), true);
        }

        // bollards on the coping, inside the railing
        var bol = Group(root, "Bollards");
        int nb = 0;
        foreach (float sx2 in new[] { -1f, 1f })
            for (float z = -hz + 8f; z <= hz - 7f; z += 12f)
                Bollard(bol, "Bollard " + (++nb), iron, new Vector3(sx2 * (hx - 0.75f), deckY, z));
        foreach (float sz in new[] { -1f, 1f })
            Bollard(bol, "Bollard " + (++nb), iron, new Vector3(0f, deckY, sz * (hz - 0.75f)));

        // iron ladders on the wall face, down into the water
        var lad = Group(root, "Ladders");
        var ladderAt = new[] {
            (new Vector3(hx, 0f, -hz * 0.35f), Vector3.right), (new Vector3(-hx, 0f, hz * 0.4f), Vector3.left),
            (new Vector3(hx * 0.3f, 0f, hz), Vector3.forward) };
        int nl = 0;
        foreach (var (at, n) in ladderAt)
        {
            var g = Group(lad, "Ladder " + (++nl));
            g.localPosition = at + n * (edgeOut + 0.1f);
            g.localRotation = Quaternion.LookRotation(n, Vector3.up);   // local +Z out of the wall
            float lb0 = waterY - 0.8f, lt = deckY + 0.55f;
            foreach (float side in new[] { -0.24f, 0.24f })
            {
                Box(g, side < 0 ? "Stile L" : "Stile R", iron, new Vector3(side, (lb0 + lt) * 0.5f, 0f), new Vector3(0.06f, lt - lb0, 0.06f), false);
                Box(g, side < 0 ? "Hook L" : "Hook R", iron, new Vector3(side, lt, -0.35f), new Vector3(0.06f, 0.06f, 0.75f), false);
            }
            int r = 0;
            for (float y = lb0 + 0.25f; y < deckY - 0.05f; y += 0.3f)
                Box(g, "Rung " + (++r), iron, new Vector3(0f, y, 0f), new Vector3(0.48f, 0.04f, 0.04f), false);
        }

        // two more lanterns on the corners the dock's own two lanterns leave free
        int lamps = 0;
        // a lantern that still has its post (the copies on this dock may have lost theirs; then the first dock's)
        Transform lantern = null;
        foreach (string dn in new[] { dock.name, "Parcels Dock (concrete)" })
            foreach (GameObject r in scene.GetRootGameObjects())
                if (lantern == null && r.name == dn)
                    foreach (Transform t in r.transform)
                        if (lantern == null && t.name.StartsWith("Dock Lantern") && t.Find("Post") != null && t.Find("Post").gameObject.activeSelf) lantern = t;
        if (lantern != null)
        {
            var taken = new List<Vector3>();
            foreach (Transform t in dock) if (t.name.StartsWith("Dock Lantern")) { Vector3 q = root.InverseTransformPoint(t.position); q.y = 0f; taken.Add(q); }
            var free = new List<Vector3>(corners);
            free.Sort((p, q) => Nearest(q, taken).CompareTo(Nearest(p, taken)));
            var lg = Group(root, "Lanterns");
            for (int i = 0; i < 2 && i < free.Count; i++)
            {
                Vector3 k = free[i];
                Vector3 at = new Vector3(k.x - Mathf.Sign(k.x) * 1.3f, 0f, k.z - Mathf.Sign(k.z) * 1.3f);
                var l = Object.Instantiate(lantern.gameObject, lg);
                l.name = "Island Lantern " + (i + 1);
                l.transform.position = root.TransformPoint(at) + Vector3.up * (lantern.position.y);
                l.transform.rotation = lantern.rotation;
                lamps++;
            }
        }

        // the old piers would poke through the new wall: switched off, not deleted
        Transform oldPiers = dock.Find("Piers");
        if (oldPiers != null && oldPiers.gameObject.activeSelf) { Undo.RecordObject(oldPiers.gameObject, "Dock island"); oldPiers.gameObject.SetActive(false); }

        AssetDatabase.SaveAssets();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        return $"island {hx * 2:0.#} x {hz * 2:0.#} m: {pieces} brick_wall_1 (lime), 4 corner piers, {nb} bollards, {nl} ladders, {lamps} lanterns; dock Piers switched off (scene not saved)";
    }

    static float Nearest(Vector3 p, List<Vector3> list)
    {
        float best = float.MaxValue;
        foreach (Vector3 q in list) best = Mathf.Min(best, (q - p).sqrMagnitude);
        return best;
    }
}
