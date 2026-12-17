// Workers District - phase 4: the Meshy pieces still standing in Kirkestrand after phases 1-3 and the stone forge,
// rebuilt from kit meshes (DemonicVillage stone courses, Medieval Lakeside / Abandoned District pieces), never the packs'
// ready-made buildings. Built as one prefab + scene object; the Meshy originals are switched off (listed in a text file,
// the menu can bring them back), nothing is deleted.
//   Walls: river embankment (WallAroundRiver), the forge yard's east rampart, the bridge abutments, the old slums wall:
//          collinear Meshy pieces merge into continuous stone runs.
//   Lamps: the 13 Vintage Street Lamps become gas lamp posts with a warm light.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class WorkersDistrictBuilder
{
    const string Phase4Instance = "Workers District Phase 4 (Kitbash)";
    const string Phase4Prefab = OutFolder + "/WorkersDistrict_Phase4.prefab";
    const string Phase4OffList = OutFolder + "/WorkersDistrict_Phase4SwitchedOff.txt";

    [MenuItem("Tools/Kirkestrand/Workers District/Phase 4 - Build & Place")]
    public static void Build4Menu() { Debug.Log("[WorkersDistrictBuilder] " + Build4()); }

    [MenuItem("Tools/Kirkestrand/Workers District/Phase 4 - Show Meshy Again (Undo Swap)")]
    public static void Undo4Menu()
    {
        var scene = EditorSceneManager.GetSceneByName("Kirkestrand");
        if (System.IO.File.Exists(Phase4OffList))
            foreach (var line in System.IO.File.ReadAllLines(Phase4OffList)) { var g = FindInScene(scene, line); if (g) g.SetActive(true); }
        foreach (var r in scene.GetRootGameObjects()) if (r.name == Phase4Instance) r.SetActive(false);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    static bool IsMeshyMesh(Mesh m)
    {
        if (!m) return false;
        var p = AssetDatabase.GetAssetPath(m);
        return p.StartsWith("Assets/MeshyImports/") || p.ToLower().Contains("meshy") || m.name.ToLower().Contains("meshy");
    }

    // a Meshy piece as an oriented box: centre line along its longer horizontal side
    struct OBox { public Vector3 c, along; public float len, thick, bottom, top; public GameObject go; }

    static OBox Measure(GameObject g)
    {
        // Meshy imports are often turned 90 degrees on X: the transform axis that points most upward is the vertical one,
        // the other two (flattened) span the ground plane
        var ax = new[] { g.transform.right, g.transform.up, g.transform.forward };
        int v = 0; for (int i = 1; i < 3; i++) if (Mathf.Abs(ax[i].y) > Mathf.Abs(ax[v].y)) v = i;
        Vector3 R = Flat3(ax[(v + 1) % 3]); Vector3 F = Vector3.Cross(R, Vector3.up).normalized;
        float rMin = float.MaxValue, rMax = float.MinValue, fMin = float.MaxValue, fMax = float.MinValue, yMin = float.MaxValue, yMax = float.MinValue;
        foreach (var mf in g.GetComponentsInChildren<MeshFilter>())
        {
            if (!mf.sharedMesh) continue;
            var mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                var w = mf.transform.TransformPoint(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                float r = Vector3.Dot(w, R), f = Vector3.Dot(w, F);
                rMin = Mathf.Min(rMin, r); rMax = Mathf.Max(rMax, r); fMin = Mathf.Min(fMin, f); fMax = Mathf.Max(fMax, f);
                yMin = Mathf.Min(yMin, w.y); yMax = Mathf.Max(yMax, w.y);
            }
        }
        var o = new OBox { go = g, bottom = yMin, top = yMax };
        float rc = (rMin + rMax) * 0.5f, fc = (fMin + fMax) * 0.5f;
        o.c = R * rc + F * fc; o.c.y = 0;
        if (rMax - rMin >= fMax - fMin) { o.along = R; o.len = rMax - rMin; o.thick = fMax - fMin; }
        else { o.along = F; o.len = fMax - fMin; o.thick = rMax - rMin; }
        return o;
    }

    public static string Build4()
    {
        var scene = EditorSceneManager.GetSceneByName("Kirkestrand");
        if (!scene.isLoaded) return "Kirkestrand is not open";
        EnsureFolder(OutFolder); EnsureFolder(MatFolder);
        _mods = null; _mats = new Dictionary<Material, Material>(); _litGlass = null; _props = new Dictionary<string, GameObject>();
        var c = new Life();
        var old = scene.GetRootGameObjects().Where(r => r.name == Phase4Instance).ToList();
        foreach (var r in old) r.SetActive(false);
        // bring back what an earlier run switched off, so it is measured again
        if (System.IO.File.Exists(Phase4OffList))
            foreach (var line in System.IO.File.ReadAllLines(Phase4OffList)) { var g = FindInScene(scene, line); if (g) g.SetActive(true); }
        var root = new GameObject(Phase4Instance + " (building)");
        c.root = root.transform;
        var off = new List<GameObject>();
        int pieces;
        try
        {
            Physics.SyncTransforms();
            Walls4(c, scene, off);
            Lamps4(c, scene, off);
            Footbridges4(c, scene, off);
            Gates4(c, scene, off);
            Buildings4(c, scene, off);
            c.log.AppendLine(WorkersDistrictMerge.MergeUnits(root.transform, OutFolder + "/WorkersDistrict_Phase4_Meshes.asset"));
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                t.gameObject.isStatic = !(t.GetComponent<Light>() || t.GetComponent<ParticleSystem>() || t.GetComponentInParent<Animator>());
            pieces = root.GetComponentsInChildren<MeshRenderer>(true).Length;
            root.name = Phase4Instance;
            PrefabUtility.SaveAsPrefabAsset(root, Phase4Prefab, out bool ok);
            if (!ok) return "prefab save failed";
        }
        finally { Object.DestroyImmediate(root); }
        foreach (var r in old) Object.DestroyImmediate(r);
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Phase4Prefab), scene);
        inst.name = Phase4Instance;
        var lines = new List<string>();
        foreach (var g in off.Distinct()) { if (!g) continue; g.SetActive(false); lines.Add(PathOf(g.transform)); }
        System.IO.File.WriteAllLines(Phase4OffList, lines);
        EditorSceneManager.MarkSceneDirty(scene);
        return $"phase 4 placed: {pieces} renderers, {lines.Count} Meshy switched off\n{c.log}";
    }

    static string PathOf(Transform t) => t.parent ? PathOf(t.parent) + "/" + t.name : t.name;

    static List<GameObject> MeshyUnits(UnityEngine.SceneManagement.Scene scene, System.Func<Transform, bool> pick)
    {
        var list = new List<GameObject>();
        foreach (var r in scene.GetRootGameObjects())
        {
            if (!r.activeInHierarchy) continue;
            var units = new List<Transform>();
            if (r.GetComponent<MeshFilter>()) units.Add(r.transform); else foreach (Transform t in r.transform) units.Add(t);
            foreach (var u in units)
            {
                if (!u.gameObject.activeInHierarchy || !pick(u)) continue;
                if (u.GetComponentsInChildren<MeshFilter>().Any(mf => IsMeshyMesh(mf.sharedMesh))) list.Add(u.gameObject);
            }
        }
        return list;
    }

    // ------------------------------------------------------------------ walls
    static void Walls4(Life c, UnityEngine.SceneManagement.Scene scene, List<GameObject> off)
    {
        var units = MeshyUnits(scene, u =>
            (u.parent && (u.parent.name == "WallAroundRiver" || u.parent.name == "Bridge" || u.parent.name == "Bridge (1)") && u.name.Contains("Stone_Wall")) ||
            u.name.StartsWith("Meshy_AI_Rustbound_Rampart") ||
            (u.parent && u.parent.name == "Slums West Side" && u.name.Contains("Riveted_Stone_Wall")));
        var boxes = units.Select(Measure).ToList();
        // merge collinear neighbours into runs
        var runs = new List<OBox>();
        var used = new bool[boxes.Count];
        for (int i = 0; i < boxes.Count; i++)
        {
            if (used[i]) continue; used[i] = true;
            var run = boxes[i]; var dir = run.along;
            float lo = Vector3.Dot(run.c, dir) - run.len * 0.5f, hi = lo + run.len;
            float perp = Vector3.Dot(run.c, Vector3.Cross(Vector3.up, dir));
            bool grew = true;
            while (grew)
            {
                grew = false;
                for (int j = 0; j < boxes.Count; j++)
                {
                    if (used[j]) continue; var b = boxes[j];
                    if (Mathf.Abs(Vector3.Dot(b.along, dir)) < 0.995f) continue;
                    float bp = Vector3.Dot(b.c, Vector3.Cross(Vector3.up, dir));
                    if (Mathf.Abs(bp - perp) > 0.9f) continue;
                    float bc = Vector3.Dot(b.c, dir), blo = bc - b.len * 0.5f, bhi = bc + b.len * 0.5f;
                    if (blo > hi + 1.2f || bhi < lo - 1.2f) continue;
                    lo = Mathf.Min(lo, blo); hi = Mathf.Max(hi, bhi);
                    run.bottom = Mathf.Min(run.bottom, b.bottom); run.top = Mathf.Max(run.top, b.top); run.thick = Mathf.Max(run.thick, b.thick);
                    used[j] = true; grew = true;
                }
            }
            var side = Vector3.Cross(Vector3.up, dir);
            run.c = dir * ((lo + hi) * 0.5f) + side * perp; run.len = hi - lo;
            runs.Add(run);
        }
        foreach (var r in runs)
        {
            var A = r.c - r.along * (r.len * 0.5f); var B = r.c + r.along * (r.len * 0.5f);
            float thick = Mathf.Clamp(r.thick, 0.6f, 0.9f);
            // the run's local X is the wall's thickness; ForgeRun puts the line on the run's centre
            ForgeRun(c, "Walls", A, B, r.bottom, r.top - r.bottom, thick, 3.2f, 2.2f);
        }
        off.AddRange(units);
        c.log.AppendLine($"walls: {units.Count} Meshy pieces -> {runs.Count} stone runs");
    }

    // ------------------------------------------------------------------ street lamps: timber post, arm, hanging lantern
    static void Lamps4(Life c, UnityEngine.SceneManagement.Scene scene, List<GameObject> off)
    {
        var units = MeshyUnits(scene, u => u.name.StartsWith("Vintage Street Lamp"));
        foreach (var u in units)
        {
            var b = BB(u); var foot = new Vector3(b.center.x, b.min.y, b.center.z);
            var lamp = new GameObject("Street Lamp"); lamp.transform.SetParent(Group(c, "Lamps"), false);
            lamp.transform.SetPositionAndRotation(foot, Quaternion.Euler(0, u.transform.eulerAngles.y, 0));
            const float H = 4.3f;
            var post = Spawn(c, "SM_WoodBeam_01", "Lamps"); if (!post) continue;
            post.transform.SetParent(lamp.transform, false);
            post.transform.localScale = new Vector3(1.5f, H / 3f, 1.5f);
            Sit(post, foot);
            var arm = Spawn(c, "SM_WoodBeam_01", "Lamps");
            var dir = lamp.transform.forward;
            if (arm)
            {
                arm.transform.SetParent(lamp.transform, false);
                arm.transform.rotation = Quaternion.FromToRotation(Vector3.up, dir);
                arm.transform.localScale = new Vector3(1.1f, 1.1f / 3f, 1.1f);
                var ab = BB(arm); arm.transform.position += (foot + Vector3.up * (H - 0.18f) + dir * 0.5f) - ab.center;
            }
            var lan = Spawn(c, "SM_lantern", "Lamps");
            var hang = foot + Vector3.up * (H - 0.28f) + dir * 0.85f;
            if (lan)
            {
                lan.transform.SetParent(lamp.transform, false);
                lan.transform.localScale = Vector3.one * 1.6f;
                var lb = BB(lan); lan.transform.position += hang - new Vector3(lb.center.x, lb.max.y, lb.center.z);
            }
            var col = lamp.AddComponent<CapsuleCollider>(); col.radius = 0.16f; col.height = H; col.center = new Vector3(0, H * 0.5f, 0);
            AddLight(lamp, hang + Vector3.down * 0.55f, 10f, 3.2f);
        }
        off.AddRange(units);
        c.log.AppendLine($"lamps: {units.Count}");
    }

    // ------------------------------------------------------------------ the two canal footbridges (Stone Archway Bridge)
    static void Footbridges4(Life c, UnityEngine.SceneManagement.Scene scene, List<GameObject> off)
    {
        var units = MeshyUnits(scene, u => u.name.StartsWith("Stone Archway Bridge"));
        foreach (var u in units)
        {
            var o = Measure(u);
            var mine = new HashSet<Collider>(u.GetComponentsInChildren<Collider>(true));
            float Quay(Vector3 p)
            {
                float best = float.MinValue;
                foreach (var h in Physics.RaycastAll(new Vector3(p.x, o.top + 4f, p.z), Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore))
                    if (!mine.Contains(h.collider) && !Ours(c, h.collider.transform)) best = Mathf.Max(best, h.point.y);
                return best > float.MinValue ? best : o.bottom;
            }
            var e0 = o.c - o.along * (o.len * 0.5f + 0.6f); var e1 = o.c + o.along * (o.len * 0.5f + 0.6f);
            float q = Mathf.Max(Quay(e0), Quay(e1));
            var br = Spawn(c, "SM_Bridge_03", "Footbridges"); if (!br) continue;
            br.transform.rotation = Quaternion.LookRotation(o.along);
            br.transform.localScale = new Vector3(1.25f, 1.1f, (o.len + 1.2f) / 6.66f);
            br.transform.position = new Vector3(o.c.x, q, o.c.z);
            // walkable: mesh colliders on the bridge, then lift it so the deck meets the quay at its ends
            foreach (var mf in br.GetComponentsInChildren<MeshFilter>()) { var mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; }
            Physics.SyncTransforms();
            float deckEnd = float.MinValue; var endP = o.c + o.along * (o.len * 0.5f + 0.2f);
            foreach (var mc in br.GetComponentsInChildren<MeshCollider>())
                if (mc.Raycast(new Ray(new Vector3(endP.x, q + 8f, endP.z), Vector3.down), out var hit, 20f)) deckEnd = Mathf.Max(deckEnd, hit.point.y);
            if (deckEnd > float.MinValue) br.transform.position += Vector3.up * (q - deckEnd + 0.05f);
            c.log.AppendLine($"footbridge {u.name}: quay {q:F2}, deck end was {deckEnd:F2}");
        }
        off.AddRange(units);
    }

    // ------------------------------------------------------------------ gates and arches: stone piers, a kit arch, a lintel; closed ones get doors
    static void Gates4(Life c, UnityEngine.SceneManagement.Scene scene, List<GameObject> off)
    {
        var units = MeshyUnits(scene, u => u.name.StartsWith("Meshy_AI_Gothic_Arch_Gate") || u.name.StartsWith("Meshy_AI_Ironbound_Archway") || u.name == "Ancient Dungeon Gate");
        foreach (var u in units) StoneGate(c, Measure(u), u.name == "Ancient Dungeon Gate", u.name, u);
        off.AddRange(units);
        // the Industrial door keeps its object (SceneDoor, quest lock, colliders); only its Meshy look is hidden
        foreach (var r in scene.GetRootGameObjects())
        {
            if (r.name != "Door_To_Industrial") continue;
            var o = Measure(r);
            StoneGate(c, o, true, "Industrial Gate", r);
            foreach (var mr in r.GetComponentsInChildren<MeshRenderer>()) if (IsMeshyMesh(mr.GetComponent<MeshFilter>()?.sharedMesh)) mr.enabled = false;
            c.log.AppendLine("Door_To_Industrial: Meshy renderer hidden, door logic kept");
        }
        c.log.AppendLine($"gates: {units.Count}");
    }

    static void StoneGate(Life c, OBox o, bool closed, string name, GameObject meshy)
    {
        string G = "Gates/" + name;
        // the arch stands on what people walk on under the gate (a bridge deck, the street), centred where that walkway is
        var skip = new HashSet<Collider>(meshy.GetComponentsInChildren<Collider>(true));
        float half = o.len * 0.5f;
        float Walk(Vector3 p)
        {
            float w = float.MinValue;
            foreach (var h in Physics.RaycastAll(new Vector3(p.x, o.top + 2f, p.z), Vector3.down, o.top - o.bottom + 6f, ~0, QueryTriggerInteraction.Ignore))
                if (!skip.Contains(h.collider) && !Ours(c, h.collider.transform) && !h.collider.name.Contains("BLOCKER") && !h.collider.isTrigger) w = Mathf.Max(w, h.point.y);
            return w;
        }
        var ts = new List<float>(); var hs = new List<float>();
        for (float t = -half + 0.8f; t <= half - 0.8f; t += 0.5f) { ts.Add(t); hs.Add(Walk(o.c + o.along * t)); }
        float hmax = hs.Count > 0 ? hs.Max() : float.MinValue;
        float t0 = 0f, foot = o.bottom;
        if (hmax > o.bottom + 0.3f && hmax < o.top - 2.5f)
        {
            int bestA = 0, bestN = 0;
            for (int i = 0; i < hs.Count; i++)
            {
                if (hs[i] < hmax - 0.6f) continue;
                int j = i; while (j + 1 < hs.Count && hs[j + 1] >= hmax - 0.6f) j++;
                if (j - i + 1 > bestN) { bestN = j - i + 1; bestA = i; }
                i = j;
            }
            t0 = (ts[bestA] + ts[bestA + bestN - 1]) * 0.5f;
            if (bestN * 0.5f > o.len - 1.8f) t0 = 0f;    // walkable all along (a street): keep it centred
            foot = Walk(o.c + o.along * t0); if (foot < o.bottom) foot = hmax;
            c.log.AppendLine($"gate {name}: walkway at {foot:F2}, offset {t0:F1} m (Meshy foot {o.bottom:F2})");
        }
        float baseY = o.bottom;
        var oc = o.c + o.along * t0;
        float H = o.top - foot;
        float open = Mathf.Min(o.len * 0.5f, closed ? 3.4f : 4.4f);
        float s = (open + 0.55f) / 4.68f;
        float archH = 4.74f * s;
        if (archH > H - 0.4f) { s *= (H - 0.4f) / archH; archH = 4.74f * s; open = 4.68f * s - 0.55f; }
        float thick = Mathf.Clamp(o.thick, 0.9f, 1.6f);
        var side = Vector3.Cross(Vector3.up, o.along);
        var arch = Spawn(c, "SM_StoneEntranceArch_01", G);
        if (arch)
        {
            arch.transform.rotation = Quaternion.LookRotation(side);    // arch spans along o.along
            arch.transform.localScale = new Vector3(s, s, s * Mathf.Max(1f, thick / 0.63f));
            Sit(arch, oc + Vector3.up * foot);
        }
        float inner = open * 0.5f + 0.25f;
        float pierTop = foot + Mathf.Max(archH + 0.4f, H * 0.85f);
        if (t0 - inner + half > 0.3f) ForgeRun(c, G, o.c - o.along * half, oc - o.along * inner, baseY, pierTop - baseY, thick, 3.2f, 2.2f);
        if (half - (t0 + inner) > 0.3f) ForgeRun(c, G, oc + o.along * inner, o.c + o.along * half, baseY, pierTop - baseY, thick, 3.2f, 2.2f);
        if (H - archH > 0.8f)
            ForgeRun(c, G, oc - o.along * (inner + 0.1f), oc + o.along * (inner + 0.1f), foot + archH - 0.35f, H - archH + 0.35f, thick * 0.9f, 3.2f, 2.2f);
        o.c = oc; o.bottom = foot;
        if (closed)
        {
            for (int k = 0; k < 2; k++)
            {
                var d = Spawn(c, k == 0 ? "SM_ChurchDoor01" : "SM_ChurchDoor02", G); if (!d) continue;
                d.transform.rotation = Quaternion.LookRotation(side);
                var db = BB(d); float w = Mathf.Max(db.size.x, db.size.z);
                float ds = Mathf.Min(open * 0.5f / Mathf.Max(0.1f, w), (archH - 0.3f) / Mathf.Max(0.1f, db.size.y));
                d.transform.localScale *= ds;
                Sit(d, o.c + o.along * ((k == 0 ? -1 : 1) * open * 0.25f) + Vector3.up * o.bottom);
            }
            // a closed gate stays closed: one collider across the opening
            var blk = new GameObject("Gate Leaf Collider"); blk.transform.SetParent(Group(c, G), false);
            blk.transform.SetPositionAndRotation(o.c + Vector3.up * (o.bottom + archH * 0.5f), Quaternion.LookRotation(o.along));
            var bc = blk.AddComponent<BoxCollider>(); bc.size = new Vector3(0.5f, archH, open + 0.5f);
        }
    }

    // ------------------------------------------------------------------ buildings: the same half-timbered kit houses as phases 1-2,
    // sized to each Meshy footprint, facade on the side with the most open ground; foundries get a smoke stack
    static readonly string[] Buildings4Names =
    {
        "Fisherman's Winch House", "The Watchful House", "Old Canal Houses", "Clockwork Foundry", "Rustworks Foundry",
        "Meshy_AI_Rusty_Tin_Shack", "Meshy_AI_Stone_and_Timber_Shac",
    };

    static void Buildings4(Life c, UnityEngine.SceneManagement.Scene scene, List<GameObject> off)
    {
        var terrain = Terrain.activeTerrain;
        if (_mats == null) _mats = new Dictionary<Material, Material>();
        var units = MeshyUnits(scene, u => { foreach (var n in Buildings4Names) if (u.name.StartsWith(n)) return true; return false; });
        int seed = 401;
        foreach (var g in units)
        {
            var o = Measure(g);
            var mine = new HashSet<Collider>(g.GetComponentsInChildren<Collider>(true));
            var side = Vector3.Cross(Vector3.up, o.along);
            var dirs = new[] { side, -side, o.along, -o.along };
            var halves = new[] { o.thick * 0.5f, o.thick * 0.5f, o.len * 0.5f, o.len * 0.5f };
            int bestD = 0; float bestFree = -1f;
            for (int k = 0; k < 4; k++)
            {
                float free = 25f;
                var from = o.c + Vector3.up * (o.bottom + 1.6f) + dirs[k] * halves[k];
                foreach (var h in Physics.RaycastAll(from, dirs[k], 25f, ~0, QueryTriggerInteraction.Ignore))
                    if (!mine.Contains(h.collider) && !Ours(c, h.collider.transform) && !(h.collider is TerrainCollider)) free = Mathf.Min(free, h.distance);
                if (free > bestFree + 0.5f) { bestFree = free; bestD = k; }
            }
            var outDir = dirs[bestD];
            float width = bestD < 2 ? o.len : o.thick, depth = bestD < 2 ? o.thick : o.len;
            int w = Mathf.Max(6, Mathf.RoundToInt(width / S / 3f) * 3), d = Mathf.Max(6, Mathf.RoundToInt(depth / S / 3f) * 3);
            float H = o.top - o.bottom;
            int floors = Mathf.Clamp(Mathf.RoundToInt((H - 2.4f) / 2.7f), 1, 4);
            var front = o.c + outDir * (d * S * 0.5f);
            float face = Mathf.Atan2(outDir.x, outDir.z) * Mathf.Rad2Deg;
            var u = new Unit(g.name.Replace("Meshy_AI_", "").Split('_')[0] + " (kit)", front.x, front.z, face, w, d, floors, (w / 3) / 2, seed++);
            var grp = Group(c, "Buildings");
            int before = grp.childCount;
            BuildUnit(grp, u, terrain);
            if (g.name.Contains("Foundry") && grp.childCount > before)
            {
                var house = grp.GetChild(grp.childCount - 1);
                var stack = Spawn(c, "SM_Chimney_02", "Buildings");
                if (stack)
                {
                    stack.transform.SetParent(house, true);
                    var hb = BB(house.gameObject);
                    stack.transform.localScale *= 1.3f;
                    var sb = BB(stack);
                    var at = o.c - outDir * (d * S * 0.25f) + o.along * (Mathf.Min(o.len, w * S) * 0.3f);
                    stack.transform.position += new Vector3(at.x - sb.center.x, hb.max.y - 1.2f - sb.min.y, at.z - sb.center.z);
                }
            }
            c.log.AppendLine($"building {g.name}: {w}x{d} kit, {floors} floors, faces {face:F0}, free {bestFree:F1} m");
        }
        off.AddRange(units);
    }
}
