using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Replaces the Workers District "Wall Run" stone walls (hundreds of heavy kit pieces) with light box walls:
/// each wall is ONE mesh of 5 quads (two faces, a cap, two ends), about 10 triangles, textured with the
/// Lakeside Town stone-block material in world-scale UVs (no stretching, one 2 m tile everywhere).
/// - Double rows of runs on the same line (the two faces of one wall) become one wall with their real thickness.
/// - The bottom and top follow the ground at both ends (sloped streets), sunk a little into the ground.
/// - One BoxCollider per wall keeps the player out.
/// The original runs are switched OFF, never deleted (Restore() turns them back on).
/// Meshes are saved in WorkersDistrict_WallBoxes_Meshes.asset.
/// </summary>
public static class WorkersDistrictWallBoxes
{
    const string SceneName = "Kirkestrand";
    const string RootName = "Workers District Walls (Box)";
    const string MaterialPath = "Assets/Materials/M_StoneWall_03_Dark.mat";   // darker copy of Lakeside Town M_StoneWall_03
    const string MeshAsset = "Assets/Prefabs/Structures/WorkersDistrict/Meshes/WorkersDistrict_WallBoxes_Meshes.asset";
    const float Tile = 2f;          // metres per texture tile (the source quad: 2 m wide, 1.5 tiles over 3 m)
    const float Sink = 0.12f;       // into the ground, so no gap shows on uneven ground
    const float MinThick = 0.45f, MaxThick = 1.2f;
    const string ReplacedList = "Assets/Prefabs/Structures/WorkersDistrict/Meshes/WorkersDistrict_WallBoxes_Replaced.txt";
    const float MaxHeightJump = 0.8f;   // walls of clearly different heights stay separate walls

    // loose wall pieces of these meshes would be converted too. EMPTY on purpose: the SM_StoneWall_01 pieces in the
    // city are canal retaining walls and edging laid on their side, not freestanding walls (tested 2026-12-12)
    static readonly string[] PieceMeshes = { };
    static readonly string[] SkipPaths = { "Wall Swap Test", "SM_StoneWall_Interior", "Houses (Kitbash)", "Lower Street (Kitbash)",
                                           "Forge Yard", "Slums", "/Gates/", "Workers District Walls (Box)" };

    class Run
    {
        public Transform t;
        public float angle, across, a0, a1, w0, w1;
        public float bot0, bot1, top0, top1;   // at a0 and a1
        public float H => 0.5f * ((top0 - bot0) + (top1 - bot1));
    }

    [MenuItem("SRPG/Workers District/Wall Boxes - Build")]
    public static void BuildMenu() => Debug.Log(Build());

    [MenuItem("SRPG/Workers District/Wall Boxes - Restore Originals")]
    public static void RestoreMenu() => Debug.Log(Restore());

    public static string Build()
    {
        Scene scene = SceneManager.GetSceneByName(SceneName);
        if (!scene.isLoaded) return "Kirkestrand is not open";
        var sb = new StringBuilder();
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat == null) return "material missing: " + MaterialPath;

        // the sources: every Wall Run / Stone Run and every freestanding stone wall piece that is on, plus the ones a
        // previous build switched off
        var replaced = LoadReplaced();
        var runs = new List<Run>();
        Transform parent = null;
        foreach (Transform t in Collect(scene, replaced))
        {
            Run r = Measure(t);
            if (r == null) continue;
            runs.Add(r);
            if (parent == null && t.name == "Wall Run") parent = t.parent != null ? t.parent.parent : null;
        }
        if (runs.Count == 0) return "no walls found";

        // old result: switched off (never deleted), a new one is built
        foreach (GameObject g in scene.GetRootGameObjects())
            foreach (Transform t in g.GetComponentsInChildren<Transform>(true))
                if (t.name == RootName && t.gameObject.activeSelf) { t.gameObject.SetActive(false); t.name = RootName + " (old)"; }

        // group the double rows
        var groups = new List<List<Run>>();
        var used = new bool[runs.Count];
        for (int i = 0; i < runs.Count; i++)
        {
            if (used[i]) continue;
            used[i] = true;
            var g = new List<Run> { runs[i] };
            for (int j = i + 1; j < runs.Count; j++)
            {
                if (used[j]) continue;
                if (SameWall(runs[i], runs[j])) { used[j] = true; g.Add(runs[j]); }
            }
            groups.Add(g);
        }

        // meshes go into one asset: an empty main mesh holds them (no editor-only type in the build); a rebuild
        // replaces this builder's own meshes
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(MeshAsset));
        var holderAsset = AssetDatabase.LoadMainAssetAtPath(MeshAsset);
        if (holderAsset == null)
        {
            holderAsset = new Mesh { name = "WorkersDistrict_WallBoxes" };
            AssetDatabase.CreateAsset(holderAsset, MeshAsset);
        }
        else
        {
            foreach (Object o in AssetDatabase.LoadAllAssetRepresentationsAtPath(MeshAsset))
                if (o is Mesh) Object.DestroyImmediate(o, true);
        }

        var root = new GameObject(RootName);
        SceneManager.MoveGameObjectToScene(root, scene);
        if (parent != null) root.transform.SetParent(parent, false);
        root.isStatic = true;

        // 1) each group (a single run or a double row) becomes a wall segment
        var walls = new List<Wall>();
        foreach (List<Run> g in groups) walls.Add(FromGroup(g));
        // 2) segments on the same straight line that touch or overlap become ONE continuous wall (no steps, no
        //    overlapping ends)
        bool merged = true;
        while (merged)
        {
            merged = false;
            walls.Sort((x, y) => (y.a1 - y.a0).CompareTo(x.a1 - x.a0));
            for (int i = 0; i < walls.Count && !merged; i++)
                for (int j = i + 1; j < walls.Count; j++)
                    if (TryChain(walls[i], walls[j])) { walls.RemoveAt(j); merged = true; break; }
        }

        int tris = 0, n = 0;
        foreach (Wall w in walls)
        {
            // the ground along the wall, sampled every ~1.5 m; the wall keeps the same height above it
            int samples = Mathf.Max(2, Mathf.CeilToInt((w.a1 - w.a0) / 1.5f) + 1);
            var along = new float[samples]; var ground = new float[samples];
            for (int k = 0; k < samples; k++)
            {
                along[k] = Mathf.Lerp(w.a0, w.a1, k / (float)(samples - 1));
                ground[k] = GroundAt(w, along[k]);
            }
            float minG = float.MaxValue, maxTop = float.MinValue;
            for (int k = 0; k < samples; k++) { minG = Mathf.Min(minG, ground[k]); maxTop = Mathf.Max(maxTop, ground[k] + w.height); }

            Vector3 pivot = w.dir * ((w.a0 + w.a1) * 0.5f) + w.nrm * w.across;
            pivot.y = minG - Sink;
            Mesh mesh = StripMesh(w, along, ground, pivot);
            mesh.name = "WallBox_" + n;
            AssetDatabase.AddObjectToAsset(mesh, holderAsset);

            var go = new GameObject("Wall " + n + " (" + (w.a1 - w.a0).ToString("F1") + " m)");
            go.transform.SetParent(root.transform, false);
            go.transform.position = pivot;
            go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;

            var col = new GameObject("Collider");
            col.transform.SetParent(go.transform, false);
            float hMax = maxTop - pivot.y;
            col.transform.SetPositionAndRotation(pivot + Vector3.up * (hMax * 0.5f), Quaternion.LookRotation(w.dir));
            col.AddComponent<BoxCollider>().size = new Vector3(w.thick, hMax, w.a1 - w.a0);
            col.isStatic = true;

            foreach (Run r in w.runs) { r.t.gameObject.SetActive(false); replaced.Add(Id(r.t.gameObject)); }
            tris += mesh.triangles.Length / 3;
            n++;
        }
        System.IO.File.WriteAllLines(ReplacedList, replaced);
        AssetDatabase.ImportAsset(ReplacedList);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        sb.AppendLine("runs " + runs.Count + " -> walls " + n + ", triangles " + tris + ", draws " + n);
        return sb.ToString();
    }

    class Wall
    {
        public Vector3 dir, nrm;
        public float a0, a1, across, thick, height;
        public List<Vector2> refBottom = new List<Vector2>();   // (along, bottom y) from the original pieces
        public List<Run> runs = new List<Run>();
    }

    static Wall FromGroup(List<Run> g)
    {
        Run f = g[0];
        var w = new Wall();
        w.dir = Quaternion.Euler(0f, f.angle, 0f) * Vector3.forward;
        w.nrm = Quaternion.Euler(0f, f.angle + 90f, 0f) * Vector3.forward;
        float a0 = float.MaxValue, a1 = float.MinValue, w0 = float.MaxValue, w1 = float.MinValue, hSum = 0f, lSum = 0f;
        foreach (Run r in g)
        {
            Vector3 rd = Quaternion.Euler(0f, r.angle, 0f) * Vector3.forward;
            bool same = Vector3.Dot(rd, w.dir) >= 0;
            float ra0 = same ? r.a0 : -r.a1, ra1 = same ? r.a1 : -r.a0;
            a0 = Mathf.Min(a0, ra0); a1 = Mathf.Max(a1, ra1);
            float rw0 = same ? r.w0 : -r.w1, rw1 = same ? r.w1 : -r.w0;
            w0 = Mathf.Min(w0, rw0); w1 = Mathf.Max(w1, rw1);
            w.refBottom.Add(new Vector2(ra0, same ? r.bot0 : r.bot1));
            w.refBottom.Add(new Vector2(ra1, same ? r.bot1 : r.bot0));
            float len = ra1 - ra0;
            hSum += len * 0.5f * ((r.top0 - r.bot0) + (r.top1 - r.bot1)); lSum += len;
            w.runs.Add(r);
        }
        w.a0 = a0; w.a1 = a1; w.across = (w0 + w1) * 0.5f;
        w.thick = Mathf.Clamp(w1 - w0, MinThick, MaxThick);
        // stacked copies (a run raised on top of another to make the wall taller) count: the height is from the
        // lowest bottom to the highest top of the group
        float minBot = float.MaxValue, maxTop = float.MinValue;
        foreach (Run r in g) { minBot = Mathf.Min(minBot, 0.5f * (r.bot0 + r.bot1)); maxTop = Mathf.Max(maxTop, 0.5f * (r.top0 + r.top1)); }
        w.height = Mathf.Clamp(Mathf.Max(hSum / Mathf.Max(0.01f, lSum), maxTop - minBot), 0.6f, 6f);
        return w;
    }

    // b continues a on the same straight line: parallel, both of b's ends close to a's line, touching or overlapping
    static bool TryChain(Wall a, Wall b)
    {
        if (Mathf.Abs(Vector3.Dot(a.dir, b.dir)) < Mathf.Cos(8f * Mathf.Deg2Rad)) return false;
        if (Mathf.Abs(a.height - b.height) > MaxHeightJump) return false;
        Vector3 e0 = b.dir * b.a0 + b.nrm * b.across, e1 = b.dir * b.a1 + b.nrm * b.across;
        float x0 = Dot(e0, a.nrm) - a.across, x1 = Dot(e1, a.nrm) - a.across;
        if (Mathf.Abs(x0) > 0.9f || Mathf.Abs(x1) > 0.9f) return false;
        float p0 = Mathf.Min(Dot(e0, a.dir), Dot(e1, a.dir)), p1 = Mathf.Max(Dot(e0, a.dir), Dot(e1, a.dir));
        float gap = Mathf.Max(p0 - a.a1, a.a0 - p1);
        if (gap > 1.2f) return false;
        float la = a.a1 - a.a0, lb = p1 - p0;
        a.height = (a.height * la + b.height * lb) / (la + lb);
        a.thick = Mathf.Max(a.thick, b.thick);
        a.a0 = Mathf.Min(a.a0, p0); a.a1 = Mathf.Max(a.a1, p1);
        // b's reference points are along b's own axis: converted to a's
        foreach (Vector2 rb in b.refBottom)
        {
            Vector3 pt = b.dir * rb.x + b.nrm * b.across;
            a.refBottom.Add(new Vector2(Dot(pt, a.dir), rb.y));
        }
        a.runs.AddRange(b.runs);
        return true;
    }

    // the ground under the wall at this point: the walkable hit closest to the original pieces' bottom there
    static float GroundAt(Wall w, float along)
    {
        // reference: interpolate the original bottoms
        float refY = 0f, best = float.MaxValue;
        Vector2 lo = new Vector2(float.MinValue, 0f), hi = new Vector2(float.MaxValue, 0f);
        foreach (Vector2 r in w.refBottom)
        {
            if (r.x <= along && r.x > lo.x) lo = r;
            if (r.x >= along && r.x < hi.x) hi = r;
        }
        if (lo.x == float.MinValue) refY = hi.y;
        else if (hi.x == float.MaxValue) refY = lo.y;
        else refY = Mathf.Approximately(hi.x, lo.x) ? Mathf.Min(lo.y, hi.y) : Mathf.Lerp(lo.y, hi.y, (along - lo.x) / (hi.x - lo.x));
        float result = refY;
        foreach (float side in new[] { 0f, 1f, -1f })
        {
            Vector3 p = w.dir * along + w.nrm * (w.across + side * (w.thick * 0.5f + 0.25f));
            p.y = refY + 2.5f;
            foreach (RaycastHit h in Physics.RaycastAll(p, Vector3.down, 5f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.GetComponent<WaterSurface>() != null) continue;
                if (h.normal.y < 0.7f || h.collider.name.Contains("BLOCKER") || h.collider.transform.root.name.StartsWith("Wall Swap Test")) continue;
                if (h.collider.name == "Collider") continue;   // an older box wall
                float d = Mathf.Abs(h.point.y - refY);
                if (d < best && d < 1.2f) { best = d; result = h.point.y; }
            }
        }
        return result;
    }

    // a closed wall following the ground: two faces and a cap as strips, two ends; world-scale UVs (rows stay level)
    static Mesh StripMesh(Wall w, float[] along, float[] ground, Vector3 pivot)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        System.Func<float, float, float, Vector3> P = (a, side, y) => w.dir * a + w.nrm * (w.across + side * w.thick * 0.5f) + Vector3.up * y - pivot;

        void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector2 u0, Vector2 u1, Vector2 u2, Vector2 u3, Vector3 facing)
        {
            int s0 = v.Count;
            v.Add(p0); v.Add(p1); v.Add(p2); v.Add(p3);
            uv.Add(u0); uv.Add(u1); uv.Add(u2); uv.Add(u3);
            Vector3 nn = Vector3.Cross(p1 - p0, p2 - p0);
            if (Vector3.Dot(nn, facing) > 0f) tri.AddRange(new[] { s0, s0 + 1, s0 + 2, s0, s0 + 2, s0 + 3 });   // Cross(p1-p0, p2-p0) is the front normal
            else tri.AddRange(new[] { s0, s0 + 2, s0 + 1, s0, s0 + 3, s0 + 2 });
        }

        int n = along.Length;
        float h = w.height;
        for (int k = 0; k < n - 1; k++)
        {
            float a = along[k], b = along[k + 1];
            float ba = ground[k] - Sink, bb = ground[k + 1] - Sink, ta = ground[k] + h, tb = ground[k + 1] + h;
            foreach (float side in new[] { 1f, -1f })
                Quad(P(a, side, ba), P(b, side, bb), P(b, side, tb), P(a, side, ta),
                     new Vector2(side * a / Tile, ba / Tile), new Vector2(side * b / Tile, bb / Tile),
                     new Vector2(side * b / Tile, tb / Tile), new Vector2(side * a / Tile, ta / Tile), w.nrm * side);
            float c0 = -w.thick * 0.5f / Tile, c1 = w.thick * 0.5f / Tile;
            Quad(P(a, 1f, ta), P(b, 1f, tb), P(b, -1f, tb), P(a, -1f, ta),
                 new Vector2(a / Tile, c1), new Vector2(b / Tile, c1), new Vector2(b / Tile, c0), new Vector2(a / Tile, c0), Vector3.up);
        }
        {
            float c0 = -w.thick * 0.5f / Tile, c1 = w.thick * 0.5f / Tile;
            float a = along[0], b0 = ground[0] - Sink, t0 = ground[0] + h;
            Quad(P(a, 1f, b0), P(a, -1f, b0), P(a, -1f, t0), P(a, 1f, t0),
                 new Vector2(c1, b0 / Tile), new Vector2(c0, b0 / Tile), new Vector2(c0, t0 / Tile), new Vector2(c1, t0 / Tile), -w.dir);
            float e = along[n - 1], b1 = ground[n - 1] - Sink, t1 = ground[n - 1] + h;
            Quad(P(e, -1f, b1), P(e, 1f, b1), P(e, 1f, t1), P(e, -1f, t1),
                 new Vector2(c0, b1 / Tile), new Vector2(c1, b1 / Tile), new Vector2(c1, t1 / Tile), new Vector2(c0, t1 / Tile), w.dir);
        }
        var m = new Mesh();
        m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
        m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
        Unwrapping.GenerateSecondaryUVSet(m);
        return m;
    }

    public static string Restore()
    {
        Scene scene = SceneManager.GetSceneByName(SceneName);
        var replaced = LoadReplaced();
        int back = 0;
        foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
        {
            if (t.gameObject.scene != scene) continue;
            if (!t.gameObject.activeSelf && (t.name == "Wall Run" || replaced.Contains(Id(t.gameObject)))) { t.gameObject.SetActive(true); back++; }
            if (t.name == RootName) t.gameObject.SetActive(false);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        return "walls back on: " + back + " (box walls switched off)";
    }

    static string Id(GameObject g) => GlobalObjectId.GetGlobalObjectIdSlow(g).ToString();

    static HashSet<string> LoadReplaced()
    {
        var set = new HashSet<string>();
        if (System.IO.File.Exists(ReplacedList))
            foreach (string l in System.IO.File.ReadAllLines(ReplacedList)) if (l.Trim().Length > 0) set.Add(l.Trim());
        return set;
    }

    static List<Transform> Collect(Scene scene, HashSet<string> replaced)
    {
        var list = new List<Transform>();
        var seen = new HashSet<Transform>();
        foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
        {
            if (t.gameObject.scene != scene || EditorUtility.IsPersistent(t)) continue;
            string path = AnimationUtility.CalculateTransformPath(t, null);
            bool skip = false;
            foreach (string s in SkipPaths) if (path.Contains(s)) { skip = true; break; }
            if (skip) continue;
            bool on = t.gameObject.activeInHierarchy || replaced.Contains(Id(t.gameObject));
            bool isRun = t.name == "Wall Run" || t.name.StartsWith("Wall Run (") || (t.name == "Stone Run" && path.Contains("Phase 4 (Kitbash)/Walls"));
            if (isRun)
            {
                if (t.name == "Wall Run" || on) { list.Add(t); seen.Add(t); }
                continue;
            }
            var mf = t.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || System.Array.IndexOf(PieceMeshes, mf.sharedMesh.name) < 0) continue;
            if (!on) continue;
            // a piece inside a run is handled by its run
            bool inRun = false;
            for (Transform p = t.parent; p != null; p = p.parent) if (p.name.StartsWith("Wall Run") || p.name == "Stone Run") { inRun = true; break; }
            if (inRun) continue;
            // the prefab instance's own object (its root), so the whole piece is switched off
            Transform unit = t;
            var root = PrefabUtility.GetNearestPrefabInstanceRoot(t.gameObject);
            if (root != null && root.transform.GetComponentsInChildren<MeshFilter>(true).Length == 1) unit = root.transform;
            if (seen.Add(unit)) list.Add(unit);
        }
        return list;
    }

    // the street of the first swap test (its runs were switched off by hand-made tests)
    static bool InTestStreet(Transform t)
    {
        var b = Bounds(t);
        return b.HasValue && b.Value.center.x >= -275f && b.Value.center.x < -250f && b.Value.center.z >= -350f && b.Value.center.z < -325f;
    }

    static Bounds? Bounds(Transform t)
    {
        Bounds? bb = null;
        foreach (MeshRenderer r in t.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (r.GetComponentInParent<LODGroup>(true) != null && !r.name.EndsWith("LOD0")) continue;
            if (bb == null) bb = r.bounds; else { var x = bb.Value; x.Encapsulate(r.bounds); bb = x; }
        }
        return bb;
    }

    static Run Measure(Transform t)
    {
        var bs = new List<Bounds>();
        foreach (MeshRenderer r in t.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (r.GetComponentInParent<LODGroup>(true) != null && !r.name.EndsWith("LOD0")) continue;
            bs.Add(r.bounds);
        }
        if (bs.Count == 0) return null;
        // the run's direction: the angle whose length / width is the largest
        float best = 0f; var run = new Run { t = t };
        for (int a = 0; a < 180; a++)
        {
            Vector3 d = Quaternion.Euler(0f, a, 0f) * Vector3.forward, n = Quaternion.Euler(0f, a + 90f, 0f) * Vector3.forward;
            float mn = 1e9f, mx = -1e9f, wn = 1e9f, wx = -1e9f;
            foreach (Bounds b in bs)
                foreach (float px in new[] { b.min.x, b.max.x })
                    foreach (float pz in new[] { b.min.z, b.max.z })
                    {
                        float v = px * d.x + pz * d.z, w = px * n.x + pz * n.z;
                        mn = Mathf.Min(mn, v); mx = Mathf.Max(mx, v); wn = Mathf.Min(wn, w); wx = Mathf.Max(wx, w);
                    }
            float s = (mx - mn) / Mathf.Max(0.1f, wx - wn);
            if (s > best) { best = s; run.angle = a; run.a0 = mn; run.a1 = mx; run.w0 = wn; run.w1 = wx; }
        }
        run.across = (run.w0 + run.w1) * 0.5f;
        // bottom and top at each end, from the pieces near that end
        Vector3 dir = Quaternion.Euler(0f, run.angle, 0f) * Vector3.forward;
        float len = run.a1 - run.a0, near = Mathf.Min(1.5f, len * 0.4f);
        run.bot0 = run.bot1 = float.MaxValue; run.top0 = run.top1 = float.MinValue;
        foreach (Bounds b in bs)
        {
            float lo = Mathf.Min(Dot(b.min, dir), Dot(b.max, dir)), hi = Mathf.Max(Dot(b.min, dir), Dot(b.max, dir));
            if (lo - run.a0 < near) { run.bot0 = Mathf.Min(run.bot0, b.min.y); run.top0 = Mathf.Max(run.top0, b.max.y); }
            if (run.a1 - hi < near) { run.bot1 = Mathf.Min(run.bot1, b.min.y); run.top1 = Mathf.Max(run.top1, b.max.y); }
        }
        if (run.bot0 == float.MaxValue) { float lo = 1e9f, hi = -1e9f; foreach (Bounds b in bs) { lo = Mathf.Min(lo, b.min.y); hi = Mathf.Max(hi, b.max.y); } run.bot0 = run.bot1 = lo; run.top0 = run.top1 = hi; }
        if (run.bot1 == float.MaxValue) { run.bot1 = run.bot0; run.top1 = run.top0; }
        return run;
    }

    static float Dot(Vector3 p, Vector3 d) => p.x * d.x + p.z * d.z;

    // two runs are one wall: parallel, side by side (the double rows), mostly overlapping along
    static bool SameWall(Run a, Run b)
    {
        if (Mathf.Abs(a.H - b.H) > MaxHeightJump) return false;
        float dAng = Mathf.Abs(Mathf.DeltaAngle(a.angle, b.angle));
        if (dAng > 6f && dAng < 174f) return false;
        bool flip = dAng >= 174f;
        float bAcross = flip ? -b.across : b.across;
        if (Mathf.Abs(bAcross - a.across) > 1.6f) return false;
        float b0 = flip ? -b.a1 : b.a0, b1 = flip ? -b.a0 : b.a1;
        float overlap = Mathf.Min(a.a1, b1) - Mathf.Max(a.a0, b0);
        return overlap > 0.5f * Mathf.Min(a.a1 - a.a0, b1 - b0);
    }

    // a closed box: two faces, cap and two ends; bottom/top straight lines between the ends; UVs in world metres
    static Mesh BoxMesh(Vector3 dir, Vector3 nrm, float a0, float a1, float across, float thick,
                        float b0, float b1, float t0, float t1, Vector3 pivot)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        System.Func<float, float, float, Vector3> P = (a, side, y) => dir * a + nrm * (across + side * thick * 0.5f) + Vector3.up * y - pivot;

        void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector2 u0, Vector2 u1, Vector2 u2, Vector2 u3, Vector3 facing)
        {
            int s = v.Count;
            v.Add(p0); v.Add(p1); v.Add(p2); v.Add(p3);
            uv.Add(u0); uv.Add(u1); uv.Add(u2); uv.Add(u3);
            Vector3 n = Vector3.Cross(p1 - p0, p2 - p0);
            if (Vector3.Dot(n, facing) > 0f) { tri.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 }); }   // Cross(p1-p0, p2-p0) is the front normal
            else { tri.AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 }); }
        }

        // faces (u along the wall, v up)
        foreach (float side in new[] { 1f, -1f })
        {
            float us = side;   // mirrored on the back so the blocks read the same way
            Quad(P(a0, side, b0), P(a1, side, b1), P(a1, side, t1), P(a0, side, t0),
                 new Vector2(us * a0 / Tile, b0 / Tile), new Vector2(us * a1 / Tile, b1 / Tile),
                 new Vector2(us * a1 / Tile, t1 / Tile), new Vector2(us * a0 / Tile, t0 / Tile), nrm * side);
        }
        // cap
        float c0 = -thick * 0.5f / Tile, c1 = thick * 0.5f / Tile;
        Quad(P(a0, 1f, t0), P(a1, 1f, t1), P(a1, -1f, t1), P(a0, -1f, t0),
             new Vector2(a0 / Tile, c1), new Vector2(a1 / Tile, c1), new Vector2(a1 / Tile, c0), new Vector2(a0 / Tile, c0), Vector3.up);
        // ends
        Quad(P(a0, 1f, b0), P(a0, -1f, b0), P(a0, -1f, t0), P(a0, 1f, t0),
             new Vector2(c1, b0 / Tile), new Vector2(c0, b0 / Tile), new Vector2(c0, t0 / Tile), new Vector2(c1, t0 / Tile), -dir);
        Quad(P(a1, -1f, b1), P(a1, 1f, b1), P(a1, 1f, t1), P(a1, -1f, t1),
             new Vector2(c0, b1 / Tile), new Vector2(c1, b1 / Tile), new Vector2(c1, t1 / Tile), new Vector2(c0, t1 / Tile), dir);

        var m = new Mesh();
        m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
        m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
        Unwrapping.GenerateSecondaryUVSet(m);   // lightmap UVs
        return m;
    }
}
