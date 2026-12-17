// Kirkestrand_Industrial lower yard (the street along the canal), rebuilt after the user's reference (2026-12-15):
// a long brick rail-works hall with round-headed windows, a glazed monitor roof, skylights, downpipes, a lit arched
// doorway where scene doors B/C pass through and a loading dock with a timber canopy; a two-storey works office with
// its gable to the street; an iron truss walkway between them high over the inner yard. Every element is its own
// object (see Piece/Pieces). The canal, the rails and everything the user placed are not touched.
// It switches off (never deletes) the earlier Engine Shed / Machine Works and the yard-wall/pipe pieces that would sit
// inside the new buildings; Remove brings them back and restores the terrain trees it took out of the footprints.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class JernboroughBuilder
{
    const string LYRoot = "Industrial Lower Yard (Kitbash)";
    const string LYOffJson = "TerrainBackups/IndustrialLowerYard_off.json";
    const string LYTreesJson = "TerrainBackups/IndustrialLowerYard_trees.json";

    [System.Serializable] class LYOffList { public List<string> paths = new List<string>(); }
    [System.Serializable] class LYTree { public Vector3 position; public int proto; public float w, h, rot; public Color32 color, light; }
    [System.Serializable] class LYTreeList { public List<LYTree> trees = new List<LYTree>(); }

    // world footprints of the new buildings (xMin, xMax, zMin, zMax, top y)
    static readonly Vector4[] LYFoot =
    {
        new Vector4(-270.4f, -236.4f, -298.5f, -287f),   // rail works hall
        new Vector4(-271.4f, -263.8f, -301.3f, -298.5f), // loading dock
        new Vector4(-221f, -206.5f, -296f, -281f),       // works office
    };

    [MenuItem("SRPG/Additions/Industrial - Lower Yard (Reference) - Build")]
    public static void LYBuildMenu() { Debug.Log("[LowerYard] " + BuildLowerYard()); }

    [MenuItem("SRPG/Additions/Industrial - Lower Yard (Reference) - Remove (old pieces back)")]
    public static void LYRemoveMenu() { Debug.Log("[LowerYard] " + RemoveLowerYard()); }

    public static string BuildLowerYard()
    {
        Scene sc = SceneManager.GetSceneByName("Kirkestrand_Industrial");
        if (!sc.isLoaded) return "Kirkestrand_Industrial is not loaded";
        _irRnd = new System.Random(2612);
        IRMaterials();
        if (!_smoke) _smoke = SmokeMaterial();
        foreach (GameObject r in sc.GetRootGameObjects()) if (r.name == LYRoot) Undo.DestroyObjectImmediate(r);
        string meshDir = IRDir + "/LowerYardMeshes";
        if (AssetDatabase.IsValidFolder(meshDir)) AssetDatabase.DeleteAsset(meshDir);
        Directory.CreateDirectory(meshDir); AssetDatabase.Refresh();
        var rootGo = new GameObject(LYRoot);
        SceneManager.MoveGameObjectToScene(rootGo, sc);
        Undo.RegisterCreatedObjectUndo(rootGo, "Lower Yard");
        Transform root = rootGo.transform;
        var log = new System.Text.StringBuilder();
        string oldBase = _pieceBase; _pieceBase = meshDir;
        try
        {
            Transform b = Group(root, "Buildings");
            // --- the rail works hall: 34 x 11.5, front on the street at z -298.5; its big lit doorway at x -246.6 is
            // where scene doors B (street) / C (back yard) take the player through
            Hall(b, "Rail Works Hall", new Vector3(-253.4f, 3.5f, -292.75f), 34f, 11.5f, 9f, 1, 0f, new HallOpt
            {
                rise = 3.4f, monitor = true, skylights = 4, archedWindows = true, downpipes = true, stacks = 2,
                litWindows = 0.5f, plinthDown = 0.6f,
                doors = new List<(int, float, float, float, int, float)>
                {
                    (0, 6.8f, 3.8f, 4.8f, 3, 0f),     // big lit doorway (x -246.6)
                    (0, -13.6f, 3.2f, 3.8f, 3, 0f),   // loading door behind the dock (x -267)
                    (1, 6.8f, 3.4f, 4.2f, 1, 0f),     // back door to the yard behind (door C)
                    (3, 2.25f, 1.4f, 2.4f, 4, 6.0f),  // walkway door, east gable (z -290.5)
                },
            });
            // --- the works office: two storeys, its gable to the street (rotated: local X runs north->south)
            Hall(b, "Works Office", new Vector3(-213.75f, 3.5f, -288.5f), 15f, 14.5f, 10.5f, 1, 90f, new HallOpt
            {
                rise = 4.6f, archedWindows = true, downpipes = true, stacks = 1, litWindows = 0.55f, plinthDown = 0.6f,
                doors = new List<(int, float, float, float, int, float)>
                {
                    (3, 2f, 3f, 4.2f, 3, 0f),         // lit doorway on the street gable (x -211.75)
                    (0, 2f, 1.4f, 2.4f, 4, 6.0f),     // walkway door, west wall (z -290.5)
                },
            });
            log.Append("2 buildings; ");
            Walkway(Group(root, "Walkway"));
            Dock(Group(root, "Loading Dock"), sc);
            DoorDressing(Group(root, "Door Canopies and Lamps"));
            log.Append("walkway, loading dock, canopies; ");
        }
        finally { _pieceBase = oldBase; }

        log.Append(LYReapplyOff(sc)).Append("; ");
        { string old = _pieceBase; _pieceBase = meshDir; try { log.Append(StreetGate(sc, Group(root, "Office Gate"), -211.75f)).Append("; "); } finally { _pieceBase = old; } }
        log.Append(LYClearTrees()).Append("; ");
        log.Append(LYOverlaps(sc, root)).Append("; ");
        log.Append(NpcCheck(sc, root));
        EditorSceneManager.MarkSceneDirty(sc);
        AssetDatabase.SaveAssets();
        return log.ToString();
    }

    // =====================================================================================================  walkway

    static void Walkway(Transform g)
    {
        // an iron truss footbridge from the hall's east gable (x -236.4) to the office's west wall (x -221), deck at y 9.5
        g.position = new Vector3(-228.7f, 3.5f, -290.5f);
        var pcs = new Pieces(g, "Walkway");
        const float half = 7.6f, dy = 6f, wz = 1.0f, th = 1.15f;
        var deck = pcs.Get("Walkway Deck", new Vector3(0f, dy, 0f), true);
        deck.wood.Box(new Vector3(0f, dy + 0.04f, 0f), new Vector3(half * 2f, 0.08f, wz * 2f));
        foreach (float z in new[] { -wz, wz }) deck.iron.Box(new Vector3(0f, dy - 0.16f, z), new Vector3(half * 2f, 0.36f, 0.14f));
        for (float x = -half + 0.4f; x <= half; x += 1.5f) deck.iron.Box(new Vector3(x, dy - 0.12f, 0f), new Vector3(0.12f, 0.12f, wz * 2f));
        foreach (int side in new[] { -1, 1 })
        {
            var tr = pcs.Get(side < 0 ? "Walkway Truss South" : "Walkway Truss North", new Vector3(0f, dy, side * wz), true);
            float z = side * wz;
            tr.iron.Box(new Vector3(0f, dy + th, z), new Vector3(half * 2f, 0.1f, 0.12f));             // top chord / handrail
            tr.iron.Box(new Vector3(0f, dy + th * 0.5f, z), new Vector3(half * 2f, 0.05f, 0.05f));     // mid rail
            int n = 10; float step = half * 2f / n;
            for (int i = 0; i <= n; i++)
            {
                float x = -half + i * step;
                tr.iron.Box(new Vector3(x, dy + th * 0.5f, z), new Vector3(0.09f, th, 0.09f));
                if (i < n)
                {   // diagonals, alternating (a Warren truss)
                    Vector3 p0 = new Vector3(x, dy + (i % 2 == 0 ? 0.02f : th), z), p1 = new Vector3(x + step, dy + (i % 2 == 0 ? th : 0.02f), z);
                    Vector3 d = p1 - p0;
                    tr.iron.OBox((p0 + p1) * 0.5f, new Vector3(d.magnitude, 0.06f, 0.06f), Quaternion.FromToRotation(Vector3.right, d.normalized));
                }
            }
        }
        // knee braces under both ends, into the walls
        foreach (int e in new[] { -1, 1 })
        {
            var br = pcs.Get(e < 0 ? "Bracket West" : "Bracket East", new Vector3(e * half, dy, 0f), false);
            foreach (float z in new[] { -wz, wz })
            {
                Vector3 p0 = new Vector3(e * (half - 1.6f), dy - 0.3f, z), p1 = new Vector3(e * (half + 0.05f), dy - 1.8f, z);
                Vector3 d = p1 - p0;
                br.iron.OBox((p0 + p1) * 0.5f, new Vector3(d.magnitude, 0.12f, 0.12f), Quaternion.FromToRotation(Vector3.right, d.normalized));
            }
        }
        pcs.Flush();
        // a lamp hanging under the middle
        var lamp = PlaceHang(KitP + "SM_Light.prefab", g, new Vector3(0f, dy - 0.35f, 0f), 0f, Vector3.one * 0.8f);
        if (lamp) lamp.name = "Walkway Lamp";
        AddLamp(g, g.TransformPoint(new Vector3(0f, dy - 1.4f, 0f)), new Color(1f, 0.72f, 0.42f), 9f, 1.6f);
    }

    // =====================================================================================================  loading dock

    static void Dock(Transform g, Scene sc)
    {
        // timber loading platform on a brick base in front of the hall's loading door, steps at the west end,
        // a lean-to corrugated canopy on posts; crates, barrels and sacks on it
        g.position = new Vector3(-267f, 3.5f, -299.9f);
        var pcs = new Pieces(g, "LoadingDock");
        float x0 = -3.2f, x1 = 3.2f, z0 = -1.4f, z1 = 1.1f, top = 0.9f;   // local: dock -270.2..-263.8, z -301.3..-298.8
        var pl = pcs.Get("Dock Platform", Vector3.zero, true);
        pl.dark.Box(new Vector3(0f, (top - 0.4f) * 0.5f - 0.2f, (z0 + z1) * 0.5f + 0.05f), new Vector3(x1 - x0 - 0.2f, top - 0.4f + 0.4f, z1 - z0 - 0.1f));
        pl.wood.Box(new Vector3(0f, top - 0.06f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, 0.12f, z1 - z0));
        pl.wood.Box(new Vector3(0f, top - 0.25f, z0 + 0.06f), new Vector3(x1 - x0, 0.26f, 0.12f));   // fascia board
        var st = pcs.Get("Dock Steps", new Vector3(x0, 0f, 0f), true);
        for (int k = 1; k <= 2; k++)
        {
            float sx1 = x0 - 0.42f * (k - 1), sx0 = sx1 - 0.42f, sy = top - 0.3f * k;
            st.wood.Box(new Vector3((sx0 + sx1) * 0.5f, sy * 0.5f - 0.05f, -0.15f), new Vector3(0.42f, sy + 0.1f, 1.5f));
        }
        // canopy: posts on the front edge, a beam, the lean-to roof from the wall down to the beam
        float wallY = 5.0f, beamY = 4.3f, front = z0 - 0.2f;
        var can = pcs.Get("Dock Canopy", new Vector3(0f, beamY, 0f), false);
        foreach (float x in new[] { x0 + 0.2f, 0f, x1 - 0.2f })
        {
            var post = pcs.Get("Dock Post " + (x < -1f ? "West" : x > 1f ? "East" : "Middle"), new Vector3(x, top, z0 + 0.15f), true);
            post.wood.Box(new Vector3(x, (top + beamY) * 0.5f, z0 + 0.15f), new Vector3(0.2f, beamY - top, 0.2f));
        }
        can.wood.Box(new Vector3(0f, beamY + 0.1f, z0 + 0.15f), new Vector3(x1 - x0 + 0.4f, 0.22f, 0.2f));
        float run = z1 - front, rise = wallY - beamY;
        float tilt = -Mathf.Atan2(rise, run) * Mathf.Rad2Deg;   // rises toward +Z (the wall)
        can.iron.SlopedSlab(new Vector3(0f, (wallY + beamY) * 0.5f + 0.25f, (z1 + front) * 0.5f), new Vector2(x1 - x0 + 0.9f, Mathf.Sqrt(run * run + rise * rise) + 0.2f), 0.06f, tilt);
        foreach (float x in new[] { x0 + 0.2f, x1 - 0.2f })   // rafters to the wall
        {
            Vector3 p0 = new Vector3(x, beamY + 0.2f, z0 + 0.15f), p1 = new Vector3(x, wallY + 0.1f, z1);
            Vector3 d = p1 - p0;
            can.wood.OBox((p0 + p1) * 0.5f, new Vector3(0.14f, 0.16f, d.magnitude), Quaternion.FromToRotation(Vector3.forward, d.normalized));
        }
        pcs.Flush();
        // goods on the platform (prefabs, each its own object)
        string crate = "Assets/LeartesStudios/UnderwaterShip/Art/Prefabs/SM_Crate.prefab";
        string wcrate = "Assets/LeartesStudios/MedievalLakesideTown/HDRP/Art/Prefabs/SM_Wooden_Crate.prefab";
        string barrel = "Assets/LeartesStudios/MedievalLakesideTown/HDRP/Art/Prefabs/SM_Barrel_01.prefab";
        string sack = "Assets/LeartesStudios/MedievalLakesideTown/HDRP/Art/Prefabs/SM_Sack_01.prefab";
        var goods = Group(g, "Goods");
        PlaceOn(crate, goods, goods.InverseTransformPoint(g.TransformPoint(new Vector3(-2.2f, top, 0.3f))), Quaternion.Euler(0f, 8f, 0f), Vector3.one, true);
        PlaceOn(crate, goods, goods.InverseTransformPoint(g.TransformPoint(new Vector3(-2.1f, top + 1.2f, 0.35f))), Quaternion.Euler(0f, -12f, 0f), Vector3.one * 0.85f, true);
        PlaceOn(wcrate, goods, goods.InverseTransformPoint(g.TransformPoint(new Vector3(-0.9f, top, 0.4f))), Quaternion.Euler(0f, 90f, 0f), Vector3.one, true);
        PlaceOn(barrel, goods, goods.InverseTransformPoint(g.TransformPoint(new Vector3(2.0f, top, 0.5f))), Quaternion.identity, Vector3.one, true);
        PlaceOn(barrel, goods, goods.InverseTransformPoint(g.TransformPoint(new Vector3(2.7f, top, 0.0f))), Quaternion.Euler(0f, 40f, 0f), Vector3.one, true);
        PlaceOn(sack, goods, goods.InverseTransformPoint(g.TransformPoint(new Vector3(1.1f, top, -0.7f))), Quaternion.Euler(0f, 20f, 0f), Vector3.one, false);
        // a lantern under the canopy
        var lan = PlaceHang("Assets/LeartesStudios/UnderwaterShip/Art/Prefabs/SM_Lantern01.prefab", g, new Vector3(1.4f, beamY - 0.05f, z0 + 0.15f), 0f, Vector3.one);
        if (lan) lan.name = "Dock Lantern";
        AddLamp(g, g.TransformPoint(new Vector3(1.4f, beamY - 0.6f, z0 + 0.15f)), new Color(1f, 0.7f, 0.4f), 7f, 1.6f);
    }

    // =====================================================================================================  door canopies, wall lamps

    static void DoorDressing(Transform g)
    {
        var pcs = new Pieces(g, "DoorDressing");
        // corrugated canopy on iron brackets over the hall's big doorway (x -246.6, wall face z -298.8)
        Canopy(pcs, "Canopy Big Doorway", new Vector3(-246.6f, 3.5f + 5.75f, -298.8f), 5.2f, 1.7f, 0f);
        // and over the office door (x -211.75, wall face z -296.3)
        Canopy(pcs, "Canopy Office Door", new Vector3(-211.75f, 3.5f + 5.05f, -296.3f), 4.2f, 1.4f, 0f);
        pcs.Flush();
        // wall lanterns beside the big doorway and the office door
        foreach (var lp in new[] { new Vector3(-249.6f, 3.5f + 3.6f, -299.1f), new Vector3(-243.6f, 3.5f + 3.6f, -299.1f), new Vector3(-214.3f, 3.5f + 3.4f, -296.6f) })
        {
            var arm = new GameObject("Wall Lantern"); arm.transform.SetParent(g, false); arm.transform.position = lp; arm.isStatic = true;
            var lan = PlaceHang("Assets/LeartesStudios/UnderwaterShip/Art/Prefabs/SM_Lantern01.prefab", arm.transform, new Vector3(0f, 0f, -0.35f), 0f, Vector3.one * 0.9f);
            var bp = new Piece { go = new GameObject("Bracket"), pivot = Vector3.zero };
            bp.go.transform.SetParent(arm.transform, false);
            bp.iron.Box(new Vector3(0f, 0.04f, -0.2f), new Vector3(0.06f, 0.06f, 0.45f));
            bp.iron.Box(new Vector3(0f, -0.18f, 0f), new Vector3(0.12f, 0.45f, 0.06f));
            BuildPiece(bp, "DoorDressing");
            AddLamp(arm.transform, lp + new Vector3(0f, -0.5f, -0.5f), new Color(1f, 0.7f, 0.4f), 6.5f, 1.5f);
        }
    }

    /// <summary>A lean-to canopy on the wall: 'at' = middle of the wall edge, sticking out 'depth' toward -Z.</summary>
    static void Canopy(Pieces pcs, string name, Vector3 at, float width, float depth, float unused)
    {
        var p = pcs.Get(name, at - pcs.Parent.position, false);
        Vector3 c = at - pcs.Parent.position;
        float drop = 0.55f;
        p.iron.SlopedSlab(c + new Vector3(0f, -drop * 0.5f + 0.05f, -depth * 0.5f), new Vector2(width, Mathf.Sqrt(depth * depth + drop * drop) + 0.1f), 0.05f, -Mathf.Atan2(drop, depth) * Mathf.Rad2Deg);
        foreach (float x in new[] { -width * 0.5f + 0.3f, width * 0.5f - 0.3f })
        {
            Vector3 p0 = c + new Vector3(x, -1.3f, 0f), p1 = c + new Vector3(x, -drop + 0.02f, -depth + 0.15f);
            Vector3 d = p1 - p0;
            p.iron.OBox((p0 + p1) * 0.5f, new Vector3(0.08f, 0.08f, d.magnitude), Quaternion.FromToRotation(Vector3.forward, d.normalized));
            p.iron.Box(c + new Vector3(x, -drop * 0.5f - 0.3f, -0.04f), new Vector3(0.08f, 1.3f, 0.08f));
        }
    }

    // =====================================================================================================  street gate

    /// <summary>The street yard-wall segment(s) (running along X near z -302) that cross world x.</summary>
    static List<Transform> LYGateSegments(Transform ir, float x)
    {
        var res = new List<Transform>();
        var seg = ir.Find("Brick Yard Walls/Wall Segments"); if (!seg) return res;
        foreach (Transform c in seg)
        {
            var bc = c.GetComponent<BoxCollider>(); if (!bc) continue;
            Vector3 a = c.TransformPoint(bc.center - new Vector3(bc.size.x * 0.5f, 0f, 0f)), b = c.TransformPoint(bc.center + new Vector3(bc.size.x * 0.5f, 0f, 0f));
            if (Mathf.Abs(a.z - b.z) > 1.5f || (a.z + b.z) * 0.5f > -299.5f || (a.z + b.z) * 0.5f < -305f) continue;   // street walls only
            if (x > Mathf.Min(a.x, b.x) && x < Mathf.Max(a.x, b.x)) res.Add(c);
        }
        return res;
    }

    static string StreetGate(Scene sc, Transform g, float x)
    {
        GameObject ir = sc.GetRootGameObjects().FirstOrDefault(r => r.name == IRRoot);
        if (!ir) return "no gate (industrial rebuild root missing)";
        var segs = LYGateSegments(ir.transform, x);
        if (segs.Count == 0) return "no street wall in front of the office";
        Transform s = segs[0];
        var bc = s.GetComponent<BoxCollider>();
        float L = bc.size.x, H = bc.size.y;
        g.position = s.position; g.rotation = s.rotation;
        var pcs = new Pieces(g, "OfficeGate");
        // two iron leaves hinged at the pillars, swung open 65 degrees into the yard (local +Z or -Z: toward the office, north)
        Vector3 north = g.InverseTransformDirection(Vector3.forward);
        float inSign = -Mathf.Sign(north.z == 0f ? 1f : north.z);   // open into the yard, away from the street
        float lw = L * 0.5f - 0.45f, gh = Mathf.Min(H - 0.2f, 2.9f);
        foreach (int e in new[] { -1, 1 })
        {
            Vector3 hinge = new Vector3(e * (L * 0.5f - 0.45f), 0f, 0f);
            var leaf = pcs.Get(e < 0 ? "Gate Leaf West" : "Gate Leaf East", hinge, true);
            var tmp = new MB(2f);
            // built closed along -e from the hinge, then the piece object is rotated open
            tmp.Box(hinge + new Vector3(-e * lw * 0.5f, 0.12f, 0f), new Vector3(lw, 0.08f, 0.08f));
            tmp.Box(hinge + new Vector3(-e * lw * 0.5f, gh, 0f), new Vector3(lw, 0.08f, 0.08f));
            tmp.Box(hinge + new Vector3(-e * lw * 0.5f, gh * 0.55f, 0f), new Vector3(lw, 0.06f, 0.06f));
            for (float u = 0.05f; u <= lw; u += 0.16f) tmp.Box(hinge + new Vector3(-e * u, gh * 0.5f + 0.06f, 0f), new Vector3(0.035f, gh - 0.05f, 0.035f));
            for (float u = 0.05f; u <= lw; u += 0.16f) tmp.Box(hinge + new Vector3(-e * u, gh + 0.12f, 0f), new Vector3(0.05f, 0.18f, 0.05f));   // spear tops
            leaf.parts.Add((_irIron, tmp));
        }
        // a lintel bar with a sign plate between the pillars
        var top = pcs.Get("Gate Arch Bar", new Vector3(0f, gh + 0.9f, 0f), false);
        top.iron.Box(new Vector3(0f, gh + 0.9f, 0f), new Vector3(L - 0.6f, 0.1f, 0.1f));
        top.wood.Box(new Vector3(0f, gh + 1.2f, 0f), new Vector3(2.2f, 0.5f, 0.06f));
        pcs.Flush();
        foreach (Transform c in g)
            if (c.name.StartsWith("Gate Leaf")) c.localRotation = Quaternion.Euler(0f, (c.name.EndsWith("West") ? -65f : 65f) * inSign, 0f);
        return "iron gate in the street wall in front of the office";
    }

    // =====================================================================================================  replaced pieces

    static bool LYInside(Bounds b, float shrink)
    {
        foreach (var f in LYFoot)
            if (b.max.x > f.x + shrink && b.min.x < f.y - shrink && b.max.z > f.z + shrink && b.min.z < f.w - shrink && b.max.y > 3.6f) return true;
        return false;
    }

    /// <summary>Switches off (records) the earlier Engine Shed / Machine Works and any yard wall, pillar or pipe piece of the
    /// industrial rebuild that would stand inside the new buildings. Safe to call again (after an industrial rebuild).</summary>
    static string LYReapplyOff(Scene sc)
    {
        GameObject ly = sc.GetRootGameObjects().FirstOrDefault(r => r.name == LYRoot);
        GameObject ir = sc.GetRootGameObjects().FirstOrDefault(r => r.name == IRRoot);
        if (ly == null || ir == null) return "";
        var list = File.Exists(LYOffJson) ? JsonUtility.FromJson<LYOffList>(File.ReadAllText(LYOffJson)) : new LYOffList();
        int n = 0;
        void Off(GameObject go)
        {
            if (!go.activeSelf) return;
            Undo.RecordObject(go, "Lower Yard"); go.SetActive(false); n++;
            string p = PathOf(go.transform); if (!list.paths.Contains(p)) list.paths.Add(p);
        }
        var bld = ir.transform.Find("Buildings");
        if (bld) foreach (Transform c in bld) if (c.name == "Engine Shed" || c.name == "Machine Works") Off(c.gameObject);
        foreach (var grp in new[] { "Brick Yard Walls/Wall Segments", "Brick Yard Walls/Pillars", "Pipes and Gantries" })
        {
            var gt = ir.transform.Find(grp); if (!gt) continue;
            foreach (Transform c in gt)
            {
                var rs = c.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) continue;
                // pipe runs: test their pieces one by one
                if (grp == "Pipes and Gantries" && c.name.StartsWith("Pipe Run"))
                {
                    foreach (Transform pc in c) { var pr = pc.GetComponentsInChildren<Renderer>(); if (pr.Length == 0) continue; Bounds pb = pr[0].bounds; foreach (var r in pr) pb.Encapsulate(r.bounds); if (LYInside(pb, 0.3f)) Off(pc.gameObject); }
                    continue;
                }
                Bounds bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds);
                if (LYInside(bb, 0.3f)) Off(c.gameObject);
            }
        }
        // the street wall segment in front of the office door gives way to an iron gate
        foreach (var w in LYGateSegments(ir.transform, -211.75f)) Off(w.gameObject);
        Directory.CreateDirectory("TerrainBackups");
        File.WriteAllText(LYOffJson, JsonUtility.ToJson(list, true));
        return $"{n} older pieces switched off inside the new buildings";
    }

    static TerrainData LYTerrain()
    {
        foreach (var t in Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None)) if (t.terrainData && t.name == "Terrain" && t.gameObject.scene.name == "Kirkestrand") return t.terrainData;
        return null;
    }

    static string LYClearTrees()
    {
        var td = LYTerrain(); if (!td) return "terrain not found";
        var tr = Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None).First(t => t.terrainData == td);
        Vector3 o = tr.transform.position, s = td.size;
        var saved = File.Exists(LYTreesJson) ? JsonUtility.FromJson<LYTreeList>(File.ReadAllText(LYTreesJson)) : new LYTreeList();
        var keep = new List<TreeInstance>(); int cut = 0;
        foreach (var t in td.treeInstances)
        {
            Vector3 w = o + Vector3.Scale(t.position, s);
            bool inside = false;
            foreach (var f in LYFoot) if (w.x > f.x - 1f && w.x < f.y + 1f && w.z > f.z - 1f && w.z < f.w + 1f) inside = true;
            if (w.x > -236.6f && w.x < -220.8f && w.z > -291.8f && w.z < -289.2f) inside = true;   // under the walkway
            if (inside) { saved.trees.Add(new LYTree { position = t.position, proto = t.prototypeIndex, w = t.widthScale, h = t.heightScale, rot = t.rotation, color = t.color, light = t.lightmapColor }); cut++; }
            else keep.Add(t);
        }
        if (cut > 0)
        {
            Undo.RegisterCompleteObjectUndo(td, "Lower Yard trees");
            td.SetTreeInstances(keep.ToArray(), true);
            EditorUtility.SetDirty(td);
            File.WriteAllText(LYTreesJson, JsonUtility.ToJson(saved, true));
        }
        return $"{cut} terrain trees/bushes taken out of the footprints";
    }

    static string LYOverlaps(Scene sc, Transform root)
    {
        // anything not ours that pokes into the new buildings (left alone, reported)
        var hits = new List<string>();
        foreach (GameObject top in sc.GetRootGameObjects())
        {
            if (top.name == LYRoot || top.name == IRRoot || !top.activeInHierarchy) continue;
            foreach (var r in top.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is ParticleSystemRenderer) continue;
                if (!LYInside(r.bounds, 0.5f)) continue;
                string n = top.name + "/" + r.transform.parent?.name;
                if (!hits.Contains(n)) hits.Add(n);
            }
        }
        return hits.Count == 0 ? "nothing else inside the new buildings" : "inside the new buildings (left as is): " + string.Join(", ", hits.Take(30));
    }

    public static string RemoveLowerYard()
    {
        Scene sc = SceneManager.GetSceneByName("Kirkestrand_Industrial");
        if (!sc.isLoaded) return "Kirkestrand_Industrial is not loaded";
        foreach (GameObject r in sc.GetRootGameObjects()) if (r.name == LYRoot) Undo.DestroyObjectImmediate(r);
        int back = 0;
        if (File.Exists(LYOffJson))
        {
            var list = JsonUtility.FromJson<LYOffList>(File.ReadAllText(LYOffJson));
            var all = new Dictionary<string, GameObject>();
            foreach (GameObject top in sc.GetRootGameObjects()) foreach (var t in top.GetComponentsInChildren<Transform>(true)) all[PathOf(t)] = t.gameObject;
            foreach (var p in list.paths) if (all.TryGetValue(p, out var go) && !go.activeSelf) { Undo.RecordObject(go, "Lower Yard remove"); go.SetActive(true); back++; }
            File.Move(LYOffJson, LYOffJson + ".restored." + System.DateTime.Now.ToString("yyyyMMdd_HHmmss"));
        }
        string trees = "no trees to restore";
        var td = LYTerrain();
        if (td && File.Exists(LYTreesJson))
        {
            var saved = JsonUtility.FromJson<LYTreeList>(File.ReadAllText(LYTreesJson));
            var list = td.treeInstances.ToList();
            foreach (var t in saved.trees) list.Add(new TreeInstance { position = t.position, prototypeIndex = t.proto, widthScale = t.w, heightScale = t.h, rotation = t.rot, color = t.color, lightmapColor = t.light });
            Undo.RegisterCompleteObjectUndo(td, "Lower Yard trees back");
            td.SetTreeInstances(list.ToArray(), true); EditorUtility.SetDirty(td);
            File.Move(LYTreesJson, LYTreesJson + ".restored." + System.DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            trees = saved.trees.Count + " trees back";
        }
        EditorSceneManager.MarkSceneDirty(sc);
        return $"lower yard removed, {back} older pieces on again, {trees}";
    }
}
