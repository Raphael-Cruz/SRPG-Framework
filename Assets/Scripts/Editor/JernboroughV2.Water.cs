// Jernborough v2 - water in the station's terrain holes (the user paints the holes with the terrain Paint Holes tool;
// this fills them like Kirkestrand's river: M_NormalWater + WaterSurface, a spline outline to edit, banks, water sound).
// Works on the OPEN Jernborough scene and does not save it.

using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;
using Unity.Mathematics;

public static partial class JernboroughBuilder
{
    const string V2WaterRoot = "Jernborough Water (from terrain holes)";
    const float V2HoleWaterY = -0.6f;     // the yard is at 0: a quay-edge drop

    [MenuItem("Tools/SRPG/Jernborough v2/6b. Station Water - Quay Walls Only")]
    public static void V2QuayWallsMenu() { Debug.Log("[Jernborough v2] " + V2QuayWalls()); }

    [MenuItem("Tools/SRPG/Jernborough v2/6. Station Water (fill terrain holes)")]
    public static void V2HoleWaterMenu() { Debug.Log("[Jernborough v2] " + V2HoleWater()); }

    public static string V2HoleWater()
    {
        Scene scene = SceneManager.GetSceneByName("Jernborough");
        if (!scene.isLoaded) return "open the Jernborough scene first";
        Terrain terr = null;
        foreach (GameObject r in scene.GetRootGameObjects()) { terr = r.GetComponentInChildren<Terrain>(true); if (terr != null) break; }
        if (terr == null) return "no terrain in Jernborough";

        TerrainData d = terr.terrainData;
        int n = d.holesResolution;
        bool[,] solid = d.GetHoles(0, 0, n, n);
        var hole = new bool[n, n];
        int count = 0;
        for (int z = 0; z < n; z++) for (int x = 0; x < n; x++) if (!solid[z, x]) { hole[z, x] = true; count++; }
        if (count == 0) return "the terrain has no holes";

        Vector3 tp = terr.transform.position, size = d.size;
        float cx = size.x / n, cz = size.z / n;
        Vector3 Corner(int x, int z) => new Vector3(tp.x + x * cx, 0f, tp.z + z * cz);
        float H(Vector3 w) => terr.SampleHeight(w) + tp.y;

        // the user's edits to the previous fill are kept: the water's height, the walls' height and which walls were deleted
        float waterY = V2HoleWaterY;
        _keepWalls = null; _wallsOffset = Vector3.zero;
        foreach (GameObject r in scene.GetRootGameObjects())
        {
            if (r.name != V2WaterRoot) continue;
            Transform w = r.transform.Find("Water");
            if (w != null) waterY = w.position.y;
            CaptureWalls(r.transform);
        }
        // replace the previous fill (only ours)
        foreach (GameObject r in scene.GetRootGameObjects()) if (r.name == V2WaterRoot) Object.DestroyImmediate(r);
        var root = new GameObject(V2WaterRoot);
        SceneManager.MoveGameObjectToScene(root, scene);
        var log = new System.Text.StringBuilder();

        // ---- the water: outline of the holes grown by 2 cells (it slides under the rim), one spline per region
        bool[,] grown = Grow(hole, n, 2);
        List<List<Vector2Int>> loops = Loops(grown, n);
        Material water = AssetDatabase.LoadAssetAtPath<Material>("Assets/LeartesStudios/SpanishCottage/HDRP/Art/Materials/M_NormalWater.mat");
        int wi = 0;
        foreach (List<Vector2Int> loop in loops)
        {
            if (loop.Count < 12) continue;   // specks
            var pts = new List<Vector3>();
            foreach (Vector2Int c in loop) pts.Add(Corner(c.x, c.y));
            pts = Simplify(pts, 0.7f);
            if (pts.Count < 3) continue;
            Vector3 mid = Vector3.zero; foreach (Vector3 p in pts) mid += p; mid /= pts.Count;
            if (Area(pts) < 0f) continue;   // inner loops (solid islands): the terrain covers the water there anyway

            var go = new GameObject(wi == 0 ? "Water" : "Water " + (wi + 1));
            go.transform.SetParent(root.transform, false);
            go.transform.position = new Vector3(mid.x, waterY, mid.z);
            var box = go.AddComponent<SplineContainer>();
            var spline = new Spline();
            foreach (Vector3 p in pts) spline.Add(new BezierKnot(new float3(p.x - mid.x, 0f, p.z - mid.z)), TangentMode.Linear);
            spline.Closed = true;
            box.Spline = spline;
            go.AddComponent<MeshFilter>();
            go.AddComponent<MeshRenderer>().sharedMaterial = water;
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var sw = go.AddComponent<SplineWaterSurface>();
            sw.Rebuild();
            go.AddComponent<WaterSurface>();
            log.Append(go.name + " " + pts.Count + " knots; ");
            wi++;
        }

        // ---- the banks: a stone face on every hole edge, from the ground (or the water) down below the water
        var p0 = new BankMesh();
        int edges = 0;
        for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                if (!hole[z, x]) continue;
                // each side of a hole cell that touches solid ground: the face looks into the hole
                if (z == 0 || !hole[z - 1, x]) { BankFace(p0, Corner(x + 1, z), Corner(x, z), H, waterY); edges++; }
                if (z == n - 1 || !hole[z + 1, x]) { BankFace(p0, Corner(x, z + 1), Corner(x + 1, z + 1), H, waterY); edges++; }
                if (x == 0 || !hole[z, x - 1]) { BankFace(p0, Corner(x, z), Corner(x, z + 1), H, waterY); edges++; }
                if (x == n - 1 || !hole[z, x + 1]) { BankFace(p0, Corner(x + 1, z + 1), Corner(x + 1, z), H, waterY); edges++; }
            }
        var banks = new GameObject("Banks");
        banks.transform.SetParent(root.transform, false);
        Mesh bm = p0.ToMesh("Jernborough Water Banks");
        Material stone = AssetDatabase.LoadAssetAtPath<Material>(V2Dir + "/Materials/V2_Stone.mat");
        string dir = V2Dir + "/Meshes/Jernborough Water";   // not under Meshes/Jernborough: the station rebuild clears that folder
        if (!AssetDatabase.IsValidFolder(dir)) { System.IO.Directory.CreateDirectory(dir); AssetDatabase.Refresh(); }
        string mp = dir + "/Water Banks.asset";
        if (AssetDatabase.LoadAssetAtPath<Mesh>(mp) != null) AssetDatabase.DeleteAsset(mp);
        AssetDatabase.CreateAsset(bm, mp);
        banks.AddComponent<MeshFilter>().sharedMesh = bm;
        banks.AddComponent<MeshRenderer>().sharedMaterial = stone;
        banks.AddComponent<MeshCollider>().sharedMesh = bm;
        log.Append("banks " + edges + " faces; ");

        // ---- water sound along the shore (Kirkestrand's 3D_Water settings)
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Flooded_Grounds/Content/Sounds/Water.mp3");
        if (clip != null)
        {
            var shore = new List<Vector3>();
            for (int z = 1; z < n - 1; z++) for (int x = 1; x < n - 1; x++)
                if (hole[z, x] && (!hole[z + 1, x] || !hole[z - 1, x] || !hole[z, x + 1] || !hole[z, x - 1])) shore.Add(Corner(x, z) + new Vector3(cx, 0f, cz) * 0.5f);
            var placed = new List<Vector3>();
            foreach (Vector3 s in shore)
            {
                bool near = false;
                foreach (Vector3 q in placed) if ((q - s).sqrMagnitude < 45f * 45f) { near = true; break; }
                if (near) continue;
                placed.Add(s);
                var a = new GameObject("3D_Water " + placed.Count);
                a.transform.SetParent(root.transform, false);
                a.transform.position = new Vector3(s.x, waterY + 0.3f, s.z);
                var au = a.AddComponent<AudioSource>();
                au.clip = clip; au.loop = true; au.playOnAwake = true; au.volume = 1f;
                au.spatialBlend = 1f; au.rolloffMode = AudioRolloffMode.Linear; au.minDistance = 9.7f; au.maxDistance = 40.3f;
            }
            log.Append(placed.Count + " water sounds; ");
        }

        // asleep with the rest of the station when the player is in another Jernborough scene
        foreach (GameObject r in scene.GetRootGameObjects())
        {
            var dist = r.GetComponentInChildren<ExplorationDistrict>(true);
            if (dist == null) continue;
            var so = new SerializedObject(dist);
            SerializedProperty keep = so.FindProperty("keepActiveWhenAway");
            if (keep != null && keep.isArray)
                for (int i = 0; i < keep.arraySize; i++) if (keep.GetArrayElementAtIndex(i).objectReferenceValue == root) { keep.DeleteArrayElementAtIndex(i); break; }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        AssetDatabase.SaveAssets();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        log.Append(V2QuayWalls()).Append("; ");
        return log.ToString() + "(scene not saved)";
    }

    /// <summary>The Industrial District canal wall (brick_wall_1 of Old Sea Port in the lime IR_CanalBrick_Lime) all
    /// round the water: one "Quay Wall" per ~5 m run of the hole's edge, its brick_wall_1 instances as children, from
    /// under the water line up to the ground beside it. Replaces only its own "Quay Walls" group.</summary>
    public static string V2QuayWalls()
    {
        Scene scene = SceneManager.GetSceneByName("Jernborough");
        if (!scene.isLoaded) return "open the Jernborough scene first";
        GameObject rootGo = null; Terrain terr = null;
        foreach (GameObject r in scene.GetRootGameObjects())
        {
            if (r.name == V2WaterRoot) rootGo = r;
            if (terr == null) terr = r.GetComponentInChildren<Terrain>(true);
        }
        if (rootGo == null || terr == null) return "run 6. Station Water first";
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Old Sea Port/prefabs/brick_wall_1.prefab");
        var lime = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/IndustrialRebuild/Materials/IR_CanalBrick_Lime.mat");
        if (pf == null || lime == null) return "brick_wall_1 / IR_CanalBrick_Lime missing";

        Transform old = rootGo.transform.Find("Quay Walls");
        if (old != null) { if (_keepWalls == null) CaptureWalls(rootGo.transform); Object.DestroyImmediate(old.gameObject); }
        List<Bounds> keep = _keepWalls; Vector3 offset = _wallsOffset;
        _keepWalls = null; _wallsOffset = Vector3.zero;
        var g = new GameObject("Quay Walls");
        g.transform.SetParent(rootGo.transform, false);
        Transform waterT = rootGo.transform.Find("Water");
        float wy = waterT != null ? waterT.position.y : V2HoleWaterY;

        TerrainData d = terr.terrainData;
        int n = d.holesResolution;
        bool[,] solid = d.GetHoles(0, 0, n, n);
        var hole = new bool[n, n];
        for (int z = 0; z < n; z++) for (int x = 0; x < n; x++) hole[z, x] = !solid[z, x];
        Vector3 tp = terr.transform.position, size = d.size;
        float cx = size.x / n, cz = size.z / n;
        float H(float x, float z) => terr.SampleHeight(new Vector3(x, 0f, z)) + tp.y;
        bool HoleAt(float x, float z)
        {
            int ix = Mathf.FloorToInt((x - tp.x) / cx), iz = Mathf.FloorToInt((z - tp.z) / cz);
            return ix >= 0 && iz >= 0 && ix < n && iz < n && hole[iz, ix];
        }

        const float PL = 5.04f, PH = 3.02f, PX0 = 0.52f;   // brick_wall_1: 5.04 long towards -X from +0.52, 3.02 tall, 1.04 thick
        const float Run = 5f;
        float y0 = wy - 0.3f;
        int segs = 0, walls = 0, skipped = 0, dropped = 0;
        foreach (List<Vector2Int> loop in Loops(hole, n))
        {
            if (loop.Count < 12) continue;
            var pts = new List<Vector3>();
            foreach (Vector2Int c in loop) pts.Add(new Vector3(tp.x + c.x * cx, 0f, tp.z + c.y * cz));
            pts = Simplify(pts, 0.45f);
            // resample the closed outline into ~5 m chords
            float total = 0f;
            for (int i = 0; i < pts.Count; i++) total += Vector3.Distance(pts[i], pts[(i + 1) % pts.Count]);
            int count = Mathf.Max(3, Mathf.RoundToInt(total / Run));
            float step = total / count;
            var chord = new List<Vector3>();
            float acc = 0f; int k = 0;
            for (int c = 0; c < count; c++)
            {
                float want = c * step;
                while (k < pts.Count && acc + Vector3.Distance(pts[k], pts[(k + 1) % pts.Count]) < want) { acc += Vector3.Distance(pts[k], pts[(k + 1) % pts.Count]); k++; }
                Vector3 A = pts[k % pts.Count], B = pts[(k + 1) % pts.Count];
                float l = Vector3.Distance(A, B);
                chord.Add(l < 1e-4f ? A : Vector3.Lerp(A, B, (want - acc) / l));
            }
            for (int c = 0; c < chord.Count; c++)
            {
                Vector3 a = chord[c], b = chord[(c + 1) % chord.Count];
                Vector3 dir = b - a; dir.y = 0f;
                float L = dir.magnitude;
                if (L < 0.3f) continue;
                dir /= L;
                Vector3 nrm = Vector3.Cross(Vector3.up, dir);
                // the land side is the one that is not hole; the wall retains it
                Vector3 m = (a + b) * 0.5f;
                Vector3 landSide = HoleAt(m.x + nrm.x * 1.8f, m.z + nrm.z * 1.8f) ? -nrm : nrm;
                float land = -99f;
                foreach (float t in new[] { 0.05f, 0.5f, 0.95f })
                {
                    Vector3 q = Vector3.Lerp(a, b, t) + landSide * 1.8f;
                    land = Mathf.Max(land, H(q.x, q.z));
                }
                float y1 = land + 0.15f;
                if (y1 - y0 < 0.5f) { skipped++; continue; }   // the ground is below the water here (the gorge): no wall
                if (keep != null && !NearKept(keep, a, b)) { dropped++; continue; }   // the user deleted the wall here
                L += 0.6f;                                       // a little overlap closes the corners
                Vector3 start = new Vector3(m.x, y0, m.z) - dir * (L * 0.5f);
                var seg = new GameObject("Quay Wall");
                seg.transform.SetParent(g.transform, false);
                seg.transform.position = start;
                seg.transform.rotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, dir), Vector3.up);   // local -X runs along the wall like the prefab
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
                        walls++;
                    }
                segs++;
            }
        }
        g.transform.position += offset;                  // the height the user gave the walls
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        return $"quay walls: {segs} sections ({walls} brick_wall_1, lime), {skipped} left out over the gorge"
            + (keep != null ? $", {dropped} left out where you deleted them, raised {offset.y:0.00} m like yours" : "");
    }

    static List<Bounds> _keepWalls;
    static Vector3 _wallsOffset;

    // the walls the user kept (one flat box per section) and how far the user moved the group
    static void CaptureWalls(Transform root)
    {
        Transform q = root.Find("Quay Walls");
        if (q == null) return;
        _wallsOffset = q.localPosition;
        _keepWalls = new List<Bounds>();
        foreach (Transform sec in q)
        {
            if (!sec.gameObject.activeSelf) continue;
            bool any = false; Bounds b = default;
            foreach (Renderer r in sec.GetComponentsInChildren<Renderer>())
            {
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            if (any) { b.center = new Vector3(b.center.x, 0f, b.center.z); b.size = new Vector3(b.size.x, 1f, b.size.z); _keepWalls.Add(b); }
        }
    }

    static bool NearKept(List<Bounds> keep, Vector3 a, Vector3 b)
    {
        foreach (float t in new[] { 0.2f, 0.5f, 0.8f })
        {
            Vector3 p = Vector3.Lerp(a, b, t); p.y = 0f;
            foreach (Bounds k in keep) if (k.SqrDistance(p) < 3.5f * 3.5f) return true;
        }
        return false;
    }

    static void BankFace(BankMesh p, Vector3 a, Vector3 b, System.Func<Vector3, float> H, float wy)
    {
        float ha = H(a), hb = H(b);
        float ta = Mathf.Max(ha, wy) + 0.04f, tb = Mathf.Max(hb, wy) + 0.04f;
        float ba = Mathf.Min(ha, wy) - 1.6f, bb = Mathf.Min(hb, wy) - 1.6f;
        Vector3 dir = (b - a).normalized;
        p.Quad(new Vector3(a.x, ba, a.z), new Vector3(b.x, bb, b.z), new Vector3(b.x, tb, b.z), new Vector3(a.x, ta, a.z), new Vector3(dir.z, 0f, -dir.x));
    }

    /// <summary>Vertical bank faces, each facing into the hole; UVs in metres / 3 (stone tile).</summary>
    class BankMesh
    {
        readonly List<Vector3> v = new List<Vector3>(), nr = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> t = new List<int>();
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            int i = v.Count;
            foreach (Vector3 q in new[] { a, b, c, d }) { v.Add(q); nr.Add(normal); uv.Add(new Vector2((q.x + q.z) / 3f, q.y / 3f)); }
            bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f;
            if (!flip) { t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3); }
            else { t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2); }
        }
        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(v); m.SetNormals(nr); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }
    }

    static bool[,] Grow(bool[,] m, int n, int r)
    {
        var g = new bool[n, n];
        for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                if (!m[z, x]) continue;
                for (int dz = -r; dz <= r; dz++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        int u = x + dx, v = z + dz;
                        if (u >= 0 && v >= 0 && u < n && v < n && dx * dx + dz * dz <= r * r) g[v, u] = true;
                    }
            }
        return g;
    }

    // closed outlines (cell corners) of a mask, counter-clockwise around filled regions
    static List<List<Vector2Int>> Loops(bool[,] m, int n)
    {
        bool In(int x, int z) => x >= 0 && z >= 0 && x < n && z < n && m[z, x];
        var next = new Dictionary<Vector2Int, List<Vector2Int>>();
        void Edge(Vector2Int a, Vector2Int b) { if (!next.TryGetValue(a, out var l)) next[a] = l = new List<Vector2Int>(); l.Add(b); }
        for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                if (!m[z, x]) continue;
                if (!In(x, z - 1)) Edge(new Vector2Int(x, z), new Vector2Int(x + 1, z));
                if (!In(x + 1, z)) Edge(new Vector2Int(x + 1, z), new Vector2Int(x + 1, z + 1));
                if (!In(x, z + 1)) Edge(new Vector2Int(x + 1, z + 1), new Vector2Int(x, z + 1));
                if (!In(x - 1, z)) Edge(new Vector2Int(x, z + 1), new Vector2Int(x, z));
            }
        var loops = new List<List<Vector2Int>>();
        while (next.Count > 0)
        {
            var e = next.GetEnumerator(); e.MoveNext();
            Vector2Int start = e.Current.Key, cur = start;
            var loop = new List<Vector2Int>();
            int guard = 0;
            while (guard++ < 1000000)
            {
                loop.Add(cur);
                if (!next.TryGetValue(cur, out var outs) || outs.Count == 0) break;
                Vector2Int nx = outs[outs.Count - 1];
                outs.RemoveAt(outs.Count - 1);
                if (outs.Count == 0) next.Remove(cur);
                cur = nx;
                if (cur == start) break;
            }
            loops.Add(loop);
        }
        loops.Sort((a, b) => b.Count.CompareTo(a.Count));
        return loops;
    }

    static float Area(List<Vector3> p)
    {
        float a = 0f;
        for (int i = 0, j = p.Count - 1; i < p.Count; j = i++) a += p[j].x * p[i].z - p[i].x * p[j].z;
        return a * 0.5f;
    }

    // Douglas-Peucker on a closed polygon (XZ)
    static List<Vector3> Simplify(List<Vector3> pts, float eps)
    {
        if (pts.Count < 4) return pts;
        int far = 0; float fd = -1f;
        for (int i = 1; i < pts.Count; i++) { float dd = (pts[i] - pts[0]).sqrMagnitude; if (dd > fd) { fd = dd; far = i; } }
        var a = pts.GetRange(0, far + 1);
        var b = pts.GetRange(far, pts.Count - far); b.Add(pts[0]);
        var ra = DP(a, eps); var rb = DP(b, eps);
        ra.RemoveAt(ra.Count - 1);
        rb.RemoveAt(rb.Count - 1);
        ra.AddRange(rb);
        return ra;
    }

    static List<Vector3> DP(List<Vector3> p, float eps)
    {
        if (p.Count < 3) return new List<Vector3>(p);
        Vector3 a = p[0], b = p[p.Count - 1];
        int idx = 0; float best = -1f;
        for (int i = 1; i < p.Count - 1; i++)
        {
            float dd = SegDist(p[i], a, b);
            if (dd > best) { best = dd; idx = i; }
        }
        if (best <= eps) return new List<Vector3> { a, b };
        var l = DP(p.GetRange(0, idx + 1), eps);
        var r = DP(p.GetRange(idx, p.Count - idx), eps);
        l.RemoveAt(l.Count - 1);
        l.AddRange(r);
        return l;
    }

    static float SegDist(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector2 P = new Vector2(p.x, p.z), A = new Vector2(a.x, a.z), B = new Vector2(b.x, b.z);
        Vector2 ab = B - A; float t = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(P - A, ab) / ab.sqrMagnitude);
        return (P - (A + ab * t)).magnitude;
    }
}
