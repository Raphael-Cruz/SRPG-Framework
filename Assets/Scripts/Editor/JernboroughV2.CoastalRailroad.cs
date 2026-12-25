// Jernborough v2 - a railroad built from the CoastalBridge pack along the user's splines (2026-12-20).
// "Spline (1)": spline 0 is the main line, every other spline is a branch that starts on it. The pack's meshes are bent
// along the line: the 39 ft rail pair (one object per rail length), the ballast mound (one object per 6 m) and the
// ties (merged per rail length, a few damaged ones mixed in). The track sits on the ground under it (terrain, or the
// viaduct deck), not on the knots' heights. A branch leaves the main line tangentially like a turnout: long shared ties
// while the tracks are close, the rails cross at the frog, a switch stand and a tie rod at the points, a buffer stop at
// a dead end. Replaces only its own root; works on the OPEN Jernborough scene and does not save it.
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;

public static partial class JernboroughBuilder
{
    const string CRRoot = "Coastal Railroad (from splines)";
    const string CRPack = "Assets/Art/CoastalBridge/Prefabs/Railroad/";
    const float CRStep = 0.25f;         // path sample spacing
    const float CRRailLift = 0.30f;     // rail foot above the ground
    const float CRGaugeHalf = 0.7535f;  // rail centre from the track centre (1435 mm gauge)
    const float CRTieGap = 0.6f;
    const float CRTrackClear = 2.9f;    // closer than this the two tracks share long ties

    [MenuItem("Tools/SRPG/Jernborough v2/8. Coastal Railroad (follow Spline (1))")]
    public static void V2CoastalRailroadMenu() { Debug.Log("[Jernborough v2] " + V2CoastalRailroad()); }

    class CRPath
    {
        public List<Vector3> p = new List<Vector3>();   // every CRStep metres
        public float Length => (p.Count - 1) * CRStep;
        public Vector3 Pos(float s)
        {
            float f = Mathf.Clamp(s / CRStep, 0f, p.Count - 1.001f); int i = (int)f;
            return Vector3.Lerp(p[i], p[i + 1], f - i);
        }
        public Vector3 Fwd(float s)   // 3D (follows the grade)
        {
            Vector3 d = Pos(s + 0.6f) - Pos(s - 0.6f);
            return d.sqrMagnitude < 1e-8f ? Vector3.forward : d.normalized;
        }
        public Vector3 Lat(float s) { Vector3 f = Fwd(s); f.y = 0f; f.Normalize(); return Vector3.Cross(f, Vector3.up); }
    }

    // adds track along another spline WITHOUT touching the railroad already there (the user's deletions stay deleted):
    // it starts tangent to the existing rail end nearest the spline's first knot. Select the spline object first,
    // otherwise the object named "Spline" is used. Running it again replaces only that spline's extension.
    [MenuItem("Tools/SRPG/Jernborough v2/8b. Coastal Railroad - Extend Along Selected Spline (keeps the rest)")]
    public static void V2CoastalRailroadExtendMenu()
    {
        GameObject sel = Selection.activeGameObject;
        string n = sel != null && sel.GetComponent<SplineContainer>() != null ? sel.name : "Spline";
        Debug.Log("[Jernborough v2] " + V2CoastalRailroad(n, true));
    }

    public static string V2CoastalRailroad() => V2CoastalRailroad("Spline (1)", false);

    public static string V2CoastalRailroad(string splineName, bool extend)
    {
        Scene scene = SceneManager.GetSceneByName("Jernborough");
        if (!scene.isLoaded) return "open the Jernborough scene first";
        SplineContainer box = null; Terrain terr = null;
        foreach (GameObject r in scene.GetRootGameObjects())
        {
            if (r.name == splineName) box = r.GetComponent<SplineContainer>();
            if (terr == null) terr = r.GetComponentInChildren<Terrain>(true);
        }
        if (box == null || box.Splines.Count == 0) return splineName + " not found";

        GameObject Pf(string n) => AssetDatabase.LoadAssetAtPath<GameObject>(CRPack + n + ".prefab");
        GameObject railPf = Pf("SM_RR_Rails_1435_39ft"), tiePf = Pf("SM_RR_Tie_01a"), rodPf = Pf("SM_RR_Rod");
        GameObject moundPf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/CoastalBridge/Prefabs/SM_Grade_Mound_Tiled_01a.prefab");
        var damaged = new List<GameObject>();
        foreach (string n in new[] { "SM_RR_Tie_Damaged_01a", "SM_RR_Tie_Damaged_01c", "SM_RR_Tie_Damaged_01d", "SM_RR_Tie_Damaged_01e" }) { var g = Pf(n); if (g != null) damaged.Add(g); }
        if (railPf == null || tiePf == null || moundPf == null) return "CoastalBridge railroad prefabs missing (run its importer)";
        Material iron = AssetDatabase.LoadAssetAtPath<Material>(V2Dir + "/Materials/V2_Iron.mat");
        Material red = AssetDatabase.LoadAssetAtPath<Material>(V2Dir + "/Materials/V2_SignalRed.mat");
        Material wood = AssetDatabase.LoadAssetAtPath<Material>(V2Dir + "/Materials/V2_DarkWood.mat");

        // ground under the track: terrain, or the viaduct deck where the terrain drops into the gorge
        float Ground(Vector3 q)
        {
            float g = terr != null ? terr.SampleHeight(q) + terr.transform.position.y : 0f;
            foreach (RaycastHit h in Physics.RaycastAll(new Vector3(q.x, q.y + 30f, q.z), Vector3.down, 80f))
            {
                Transform t = h.collider.transform; bool deck = false;
                for (Transform u = t; u != null; u = u.parent) if (u.name == "Deck" || u.name == "Viaduct") { deck = true; break; }
                if (deck && h.point.y > g) g = h.point.y;
            }
            return g;
        }
        // lay a list of xz points on the ground (smoothed), resampled every CRStep
        CRPath Lay(List<Vector3> pts)
        {
            var path = new CRPath();
            var raw = new List<Vector3> { pts[0] };
            float acc = 0f;
            for (int i = 1; i < pts.Count; i++)
            {
                Vector3 a = pts[i - 1], b = pts[i]; a.y = b.y = 0f;
                float l = Vector3.Distance(a, b);
                if (l < 1e-5f) continue;
                while (acc + l >= CRStep) { float t = (CRStep - acc) / l; a = Vector3.Lerp(a, b, t); raw.Add(a); l = Vector3.Distance(a, b); acc = 0f; }
                acc += l;
            }
            var hs = new float[raw.Count];
            for (int i = 0; i < raw.Count; i++) hs[i] = Ground(raw[i]);
            // gaps narrower than ~8 m (the seam between the ground and the viaduct deck, a terrain hole) are bridged
            var hm = new float[raw.Count];
            for (int i = 0; i < raw.Count; i++)
            {
                float a = float.MinValue, b = float.MinValue;
                for (int k = Mathf.Max(0, i - 16); k <= i; k++) a = Mathf.Max(a, hs[k]);
                for (int k = i; k <= Mathf.Min(raw.Count - 1, i + 16); k++) b = Mathf.Max(b, hs[k]);
                hm[i] = Mathf.Max(hs[i], Mathf.Min(a, b));
            }
            hs = hm;
            const int W = 12;   // +-3 m smoothing
            for (int i = 0; i < raw.Count; i++)
            {
                float sum = 0f; int n = 0;
                for (int k = Mathf.Max(0, i - W); k <= Mathf.Min(raw.Count - 1, i + W); k++) { sum += hs[k]; n++; }
                path.p.Add(new Vector3(raw[i].x, Mathf.Max(sum / n, hs[i]) + CRRailLift, raw[i].z));
            }
            return path;
        }
        List<Vector3> Sample(Spline sp)
        {
            var l = new List<Vector3>();
            float len = sp.GetLength(); int n = Mathf.Max(8, Mathf.CeilToInt(len / 0.1f));
            for (int i = 0; i <= n; i++) l.Add(box.transform.TransformPoint((Vector3)SplineUtility.EvaluatePosition(sp, i / (float)n)));
            return l;
        }

        List<Vector3> mainPts = Sample(box.Splines[0]);
        string joinNote = "";
        GameObject existingRoot = null;
        foreach (GameObject r in scene.GetRootGameObjects()) if (r.name == CRRoot) existingRoot = r;
        if (extend)
        {
            // the existing rail end nearest the spline's start (either end of the spline), and its direction
            Vector3 S0 = mainPts[0], S1 = mainPts[mainPts.Count - 1];
            float best = float.MaxValue; Transform bestRail = null; bool atStart = true;
            if (existingRoot != null)
                foreach (Transform t in existingRoot.GetComponentsInChildren<Transform>(true))
                {
                    if (!t.name.StartsWith("Rail ") || t.GetComponent<MeshFilter>() == null) continue;
                    if (t.parent != null && t.parent.parent != null && t.parent.parent.name == "Extension - " + splineName) continue;
                    foreach (Vector3 lv in t.GetComponent<MeshFilter>().sharedMesh.vertices)
                    {
                        Vector3 w = t.TransformPoint(lv); w.y = 0f;
                        float d0 = (w - new Vector3(S0.x, 0f, S0.z)).sqrMagnitude, d1 = (w - new Vector3(S1.x, 0f, S1.z)).sqrMagnitude;
                        if (d0 < best) { best = d0; bestRail = t; atStart = true; }
                        if (d1 < best) { best = d1; bestRail = t; atStart = false; }
                    }
                }
            if (!atStart) { mainPts.Reverse(); }
            if (bestRail != null && best < 6f * 6f)
            {
                var wv = new List<Vector3>();
                foreach (Vector3 lv in bestRail.GetComponent<MeshFilter>().sharedMesh.vertices) { Vector3 w = bestRail.TransformPoint(lv); w.y = 0f; wv.Add(w); }
                Vector3 cen = Vector3.zero; foreach (Vector3 w in wv) cen += w; cen /= wv.Count;
                Vector3 far = cen; float fd = 0f; foreach (Vector3 w in wv) { float dd = (w - cen).sqrMagnitude; if (dd > fd) { fd = dd; far = w; } }
                Vector3 axis = (far - cen).normalized;
                Vector3 st = mainPts[0]; st.y = 0f;
                bool towardsPlus = Vector3.Dot(st - cen, axis) > 0f;   // which end of the rail the spline starts at
                float tEnd = towardsPlus ? float.MinValue : float.MaxValue;
                foreach (Vector3 w in wv) { float t = Vector3.Dot(w - cen, axis); tEnd = towardsPlus ? Mathf.Max(tEnd, t) : Mathf.Min(tEnd, t); }
                float back = tEnd > 0f ? -4f : 4f;
                Vector3 A = Vector3.zero, B = Vector3.zero; int na = 0, nb = 0;
                foreach (Vector3 w in wv)
                {
                    float t = Vector3.Dot(w - cen, axis);
                    if (Mathf.Abs(t - tEnd) < 0.25f) { A += w; na++; }
                    if (Mathf.Abs(t - (tEnd + back)) < 0.25f) { B += w; nb++; }
                }
                if (na > 0 && nb > 0)
                {
                    A /= na; B /= nb;
                    Vector3 D = (A - B).normalized;
                    // drop spline samples behind the join, then ease from the straight continuation into the spline
                    while (mainPts.Count > 2 && Vector3.Dot(new Vector3(mainPts[0].x, 0f, mainPts[0].z) - A, D) < 0.05f) mainPts.RemoveAt(0);
                    var eased = new List<Vector3> { A };
                    float u = 0f, total = 0f;
                    for (int i = 1; i < mainPts.Count; i++) total += Vector3.Distance(mainPts[i - 1], mainPts[i]);
                    float Lb = Mathf.Min(35f, total * 0.5f);
                    for (int i = 0; i < mainPts.Count; i++)
                    {
                        if (i > 0) u += Vector3.Distance(mainPts[i - 1], mainPts[i]);
                        Vector3 q = mainPts[i]; q.y = 0f;
                        float w = Mathf.SmoothStep(0f, 1f, u / Lb);
                        eased.Add(Vector3.Lerp(A + D * (u + Vector3.Distance(A, new Vector3(mainPts[0].x, 0f, mainPts[0].z))), q, w));
                    }
                    mainPts = eased;
                    joinNote = $"joined {bestRail.parent.parent.name}/{bestRail.name} tangentially; ";
                }
            }
            if (joinNote == "") joinNote = "no rail end near the spline start, laid as drawn; ";
        }
        CRPath main = Lay(mainPts);
        if (main.p.Count < 10) return "the main spline is too short";

        // branches: project on the main line, then ease the offset in so the branch leaves tangentially
        var branches = new List<(CRPath path, float s0, float sEnd, float[] off, bool deadEnd)>();
        for (int b = 1; b < box.Splines.Count; b++)
        {
            List<Vector3> bp = Sample(box.Splines[b]);
            if (bp.Count < 4) continue;
            var sd = new List<Vector2>();   // (s on main, lateral offset)
            foreach (Vector3 q in bp)
            {
                int best = 0; float bd = float.MaxValue;
                for (int i = 0; i < main.p.Count; i++) { Vector3 m = main.p[i]; float dd = (m.x - q.x) * (m.x - q.x) + (m.z - q.z) * (m.z - q.z); if (dd < bd) { bd = dd; best = i; } }
                float s = best * CRStep;
                Vector3 rel = q - main.Pos(s); rel.y = 0f;
                sd.Add(new Vector2(s, Vector3.Dot(rel, main.Lat(s))));
            }
            if (sd[sd.Count - 1].x < sd[0].x) sd.Reverse();
            float sj = sd[0].x, se = sd[sd.Count - 1].x;
            if (se - sj < 8f) continue;
            float s0 = Mathf.Max(0f, sj - 2f), ease = Mathf.Min(24f, (se - s0) * 0.7f);
            float D(float s)
            {
                if (s <= sd[0].x) return 0f;
                for (int i = 1; i < sd.Count; i++) if (sd[i].x >= s) { float t = (s - sd[i - 1].x) / Mathf.Max(1e-4f, sd[i].x - sd[i - 1].x); return Mathf.Lerp(sd[i - 1].y, sd[i].y, t); }
                return sd[sd.Count - 1].y;
            }
            int nOff = Mathf.CeilToInt((se - s0) / CRStep) + 1;
            var off = new float[nOff]; var pts = new List<Vector3>();
            for (int i = 0; i < nOff; i++)
            {
                float s = s0 + i * CRStep, w = Mathf.SmoothStep(0f, 1f, (s - s0) / ease);
                off[i] = D(s) * w;
                pts.Add(main.Pos(s) + main.Lat(s) * off[i]);
            }
            // a dead end unless the branch finishes back on the main line
            bool deadEnd = Mathf.Abs(off[nOff - 1]) > CRTrackClear;
            branches.Add((Lay(pts), s0, se, off, deadEnd));
        }

        // ---- replace our own root
        Transform root;
        string extName = "Extension - " + splineName;
        if (extend)
        {
            // keep everything already there; replace only this spline's own extension
            if (existingRoot == null) { existingRoot = new GameObject(CRRoot); SceneManager.MoveGameObjectToScene(existingRoot, scene); }
            root = existingRoot.transform;
            Transform old = root.Find(extName);
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
            _dockDir = V2Dir + "/Meshes/Coastal Railroad " + splineName.Replace("(", "").Replace(")", "").Trim();
            branches.Clear();
        }
        else
        {
            foreach (GameObject r in scene.GetRootGameObjects()) if (r.name == CRRoot) Object.DestroyImmediate(r);
            var rootGo = new GameObject(CRRoot);
            SceneManager.MoveGameObjectToScene(rootGo, scene);
            root = rootGo.transform;
            _dockDir = V2Dir + "/Meshes/Coastal Railroad";   // our generated meshes only
        }
        if (AssetDatabase.IsValidFolder(_dockDir)) AssetDatabase.DeleteAsset(_dockDir);
        System.IO.Directory.CreateDirectory(_dockDir); AssetDatabase.Refresh();
        _dockMeshes.Clear();
        _crMeshCount = 0;
        var rnd = new System.Random(20261220);

        // offset of a branch at main distance s (0 outside it)
        float BranchOff(int b, float s)
        {
            var br = branches[b];
            if (s < br.s0 || s > br.sEnd) return 0f;
            float f = (s - br.s0) / CRStep; int i = Mathf.Clamp((int)f, 0, br.off.Length - 2);
            return Mathf.Lerp(br.off[i], br.off[i + 1], f - i);
        }

        int rails = 0, mounds = 0, ties = 0;
        void Track(CRPath path, Transform parent, System.Func<float, bool> tieHere, System.Func<float, float> mainTieReach, float ballastFrom, float ballastDrop)
        {
            // rails: one piece per 39 ft length
            var gr = Group(parent, "Rails");
            float RL = 11.89f; int nr = Mathf.Max(1, Mathf.RoundToInt(path.Length / RL)); float rl = path.Length / nr;
            for (int i = 0; i < nr; i++) { Bent(gr, "Rail " + (i + 1), railPf, path, i * rl, rl, -0.02f, false); rails++; }
            // ballast: one piece per 6 m
            var gb = Group(parent, "Ballast");
            float ML = 6f; float from = Mathf.Clamp(ballastFrom, 0f, path.Length - 1f);
            int nm = Mathf.Max(1, Mathf.RoundToInt((path.Length - from) / ML)); float ml = (path.Length - from) / nm;
            for (int i = 0; i < nm; i++) { Bent(gb, "Ballast " + (i + 1), moundPf, path, from + i * ml, ml, -0.14f - ballastDrop, true); mounds++; }
            // ties, merged per rail length
            var gt = Group(parent, "Ties");
            for (int i = 0; i < nr; i++)
            {
                var acc = new CRMerge();
                for (float s = i * rl + CRTieGap * 0.5f; s < (i + 1) * rl; s += CRTieGap)
                {
                    if (!tieHere(s)) continue;
                    float reach = mainTieReach(s);   // >0: the tie also carries a branch track at that offset
                    GameObject pf = damaged.Count > 0 && rnd.NextDouble() < 0.12 ? damaged[rnd.Next(damaged.Count)] : tiePf;
                    Vector3 lat = path.Lat(s);
                    float lo = -1.3f, hi = 1.3f;
                    if (reach > 0f) hi = reach + 1.3f; else if (reach < 0f) lo = reach - 1.3f;
                    float jit = ((float)rnd.NextDouble() - 0.5f) * 0.05f, yaw = ((float)rnd.NextDouble() - 0.5f) * 2.5f;
                    Vector3 c = path.Pos(s + jit) + lat * ((lo + hi) * 0.5f) + Vector3.up * -0.09f;
                    Quaternion rot = Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.LookRotation(lat, Vector3.up);
                    acc.Add(pf, Matrix4x4.TRS(c, rot, new Vector3(1f, 1f, (hi - lo) / 2.6f)));
                    ties++;
                }
                acc.Build(gt, "Ties " + (i + 1), path.Pos((i + 0.5f) * rl));
            }
        }

        // main line: its ties reach over to a close branch
        var mainG = Group(root, extend ? extName : "Main Line");
        Track(main, mainG, s => true, s =>
        {
            for (int b = 0; b < branches.Count; b++) { float o = BranchOff(b, s); if (Mathf.Abs(o) > 0.15f && Mathf.Abs(o) < CRTrackClear) return o; }
            return 0f;
        }, 0f, 0f);
        Buffer(mainG, main, 0f, -1f, wood, iron);   // neither end is closed by the user; the far end gets a stop only if it ends on land
        int switches = 0;
        for (int b = 0; b < branches.Count; b++)
        {
            var br = branches[b];
            var g = Group(root, "Branch " + b);
            int bi = b;
            // its own ties only once clear of the main line's long ties; its ballast once it has moved off
            float ballastFrom = 0f;
            for (int i = 0; i < br.off.Length; i++) if (Mathf.Abs(br.off[i]) > 1.2f) { ballastFrom = i * CRStep; break; }
            Track(br.path, g, s => Mathf.Abs(BranchOffAlong(br.off, s)) >= CRTrackClear, s => 0f, ballastFrom, 0.03f);
            if (br.deadEnd) Buffer(g, br.path, br.path.Length, 1f, wood, iron);
            // the points: tie rod between the rails, switch stand on the far side of the main line
            float sp0 = br.s0 + 0.8f;
            Vector3 mp = main.Pos(sp0), ml = main.Lat(sp0), mf = main.Fwd(sp0); mf.y = 0f; mf.Normalize();
            float side = Mathf.Sign(br.off[Mathf.Min(br.off.Length - 1, Mathf.RoundToInt(10f / CRStep))]);
            if (rodPf != null)
            {
                var rod = (GameObject)PrefabUtility.InstantiatePrefab(rodPf, scene);
                rod.name = "Switch Rod"; rod.transform.SetParent(g, true);
                rod.transform.position = mp + Vector3.up * 0.02f;
                rod.transform.rotation = Quaternion.LookRotation(ml, Vector3.up);
            }
            var stand = Group(g, "Switch Stand");
            stand.position = mp - ml * side * 2.3f - Vector3.up * CRRailLift * 0.6f;
            stand.rotation = Quaternion.LookRotation(mf, Vector3.up);
            Box(stand, "Base", iron, new Vector3(0f, 0.15f, 0f), new Vector3(0.45f, 0.3f, 0.45f), true);
            Box(stand, "Spindle", iron, new Vector3(0f, 0.85f, 0f), new Vector3(0.08f, 1.1f, 0.08f), false);
            Box(stand, "Target", red, new Vector3(0f, 1.45f, 0f), new Vector3(0.5f, 0.32f, 0.03f), false);
            Box(stand, "Lever", iron, new Vector3(0f, 0.36f, 0.35f), new Vector3(0.05f, 0.05f, 0.7f), false);
            switches++;
        }

        AssetDatabase.SaveAssets();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        return joinNote + $"railroad: {(extend ? extName : "main")} {main.Length:0} m, {branches.Count} branch(es); {rails} rail lengths, {mounds} ballast pieces, {ties} ties, {switches} switch(es) (scene not saved)";
    }

    static float BranchOffAlong(float[] off, float s)
    {
        // the branch path starts where its offset array starts, so its own distance ~ main distance from s0
        int i = Mathf.Clamp(Mathf.RoundToInt(s / CRStep), 0, off.Length - 1);
        return off[i];
    }

    // a buffer stop: two posts, a cross beam and a few stacked ties, at path distance s facing back along the track
    static void Buffer(Transform parent, CRPath path, float s, float dirSign, Material wood, Material iron)
    {
        if (dirSign < 0f) return;   // only dead-end branches get one
        Vector3 p = path.Pos(s - 1.2f);
        Vector3 f = path.Fwd(s - 1.2f); f.y = 0f; f.Normalize();
        var g = Group(parent, "Buffer Stop");
        g.position = p - Vector3.up * 0.1f;
        g.rotation = Quaternion.LookRotation(f, Vector3.up);
        foreach (float x in new[] { -CRGaugeHalf, CRGaugeHalf })
        {
            Box(g, x < 0 ? "Post L" : "Post R", wood, new Vector3(x, 0.55f, 0.6f), new Vector3(0.25f, 1.3f, 0.25f), true);
            Box(g, x < 0 ? "Strut L" : "Strut R", wood, new Vector3(x, 0.35f, 1.25f), new Vector3(0.2f, 0.2f, 1.4f), false);
        }
        Box(g, "Beam", wood, new Vector3(0f, 0.95f, 0.45f), new Vector3(2.4f, 0.3f, 0.3f), true);
        Box(g, "Beam Plate", iron, new Vector3(0f, 0.95f, 0.29f), new Vector3(2.2f, 0.22f, 0.02f), false);
        for (int i = 0; i < 3; i++)
            Box(g, "Stacked Tie " + (i + 1), wood, new Vector3(0f, 0.1f + i * 0.2f, 1.9f + i * 0.05f), new Vector3(2.6f, 0.18f, 0.24f), i == 0);
    }

    static int _crMeshCount;

    // a pack mesh (long axis X) bent along the path from distance s for len metres, one object
    static void Bent(Transform parent, string name, GameObject pf, CRPath path, float s, float len, float yOff, bool collider)
    {
        MeshFilter mf = pf.GetComponentInChildren<MeshFilter>();
        Mesh src = mf.sharedMesh;
        Material[] mats = mf.GetComponent<MeshRenderer>().sharedMaterials;
        Vector3[] v = src.vertices, n = src.normals; Vector4[] t = src.tangents;
        float x0 = src.bounds.min.x, k = len / Mathf.Max(0.01f, src.bounds.size.x);
        Vector3 origin = path.Pos(s + len * 0.5f);
        var nv = new Vector3[v.Length]; var nn = new Vector3[v.Length]; var nt = new Vector4[t.Length];
        for (int i = 0; i < v.Length; i++)
        {
            float d = s + (v[i].x - x0) * k;
            Vector3 f = path.Fwd(d), lat = path.Lat(d), up = Vector3.Cross(lat, f).normalized;
            nv[i] = path.Pos(d) + lat * v[i].z + up * (v[i].y + yOff) - origin;
            if (n.Length == v.Length) nn[i] = (f * n[i].x + up * n[i].y + lat * n[i].z).normalized;
            if (t.Length == v.Length) { Vector3 tt = f * t[i].x + up * t[i].y + lat * t[i].z; nt[i] = new Vector4(tt.x, tt.y, tt.z, t[i].w); }
        }
        var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.vertices = nv;
        if (n.Length == v.Length) m.normals = nn;
        if (t.Length == v.Length) m.tangents = nt;
        m.uv = src.uv;
        m.subMeshCount = src.subMeshCount;
        for (int sm = 0; sm < src.subMeshCount; sm++) m.SetTriangles(src.GetTriangles(sm), sm);
        m.RecalculateBounds();
        AssetDatabase.CreateAsset(m, _dockDir + "/" + parent.parent.name.Replace(" ", "") + "_" + name.Replace(" ", "") + "_" + (_crMeshCount++) + ".asset");
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.position = origin;
        g.AddComponent<MeshFilter>().sharedMesh = m;
        g.AddComponent<MeshRenderer>().sharedMaterials = mats;
        if (collider) g.AddComponent<MeshCollider>().sharedMesh = m;
        g.isStatic = true;
    }

    // many small pack meshes merged into one object (per material submesh)
    class CRMerge
    {
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); readonly List<Vector4> t = new List<Vector4>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<Material> mats = new List<Material>(); readonly List<List<int>> tris = new List<List<int>>();
        public void Add(GameObject pf, Matrix4x4 m)
        {
            MeshFilter mf = pf.GetComponentInChildren<MeshFilter>(); Mesh src = mf.sharedMesh;
            Material[] ms = mf.GetComponent<MeshRenderer>().sharedMaterials;
            int b = v.Count;
            Vector3[] sv = src.vertices, sn = src.normals; Vector4[] st = src.tangents; Vector2[] su = src.uv;
            for (int i = 0; i < sv.Length; i++)
            {
                v.Add(m.MultiplyPoint3x4(sv[i]));
                n.Add(sn.Length == sv.Length ? m.MultiplyVector(sn[i]).normalized : Vector3.up);
                if (st.Length == sv.Length) { Vector3 tt = m.MultiplyVector(st[i]).normalized; t.Add(new Vector4(tt.x, tt.y, tt.z, st[i].w)); } else t.Add(new Vector4(1, 0, 0, 1));
                uv.Add(su.Length == sv.Length ? su[i] : Vector2.zero);
            }
            for (int sm = 0; sm < src.subMeshCount; sm++)
            {
                Material mat = sm < ms.Length ? ms[sm] : ms[ms.Length - 1];
                int k = mats.IndexOf(mat);
                if (k < 0) { mats.Add(mat); tris.Add(new List<int>()); k = mats.Count - 1; }
                foreach (int ix in src.GetTriangles(sm)) tris[k].Add(b + ix);
            }
        }
        public void Build(Transform parent, string name, Vector3 origin)
        {
            if (v.Count == 0) return;
            var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            var lv = new List<Vector3>(v.Count); foreach (Vector3 q in v) lv.Add(q - origin);
            m.SetVertices(lv); m.SetNormals(n); m.SetTangents(t); m.SetUVs(0, uv);
            m.subMeshCount = tris.Count;
            for (int i = 0; i < tris.Count; i++) m.SetTriangles(tris[i], i);
            m.RecalculateBounds();
            AssetDatabase.CreateAsset(m, _dockDir + "/" + parent.parent.name.Replace(" ", "") + "_" + name.Replace(" ", "") + "_" + (_crMeshCount++) + ".asset");
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.position = origin;
            g.AddComponent<MeshFilter>().sharedMesh = m;
            g.AddComponent<MeshRenderer>().sharedMaterials = mats.ToArray();
            g.isStatic = true;
        }
    }
}
