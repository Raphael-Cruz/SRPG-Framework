using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Upper street of Kirkestrand_Industrial (in front of the Furnace Hall), after the user's reference render:
/// - narrower street: raised sidewalks with curbs (copies of the user's SM_Curb) on both sides;
/// - one track (two rails) along the street that climbs out of the lower street on both sides, continuing the
///   rail curves of "Rail Curves (from splines)": east up the walled lane, west on an embankment outside the
///   yard wall; both exits closed by iron gates (copies of the lower yard's Office Gate);
/// - dressing: market stall, cart, barrels, crates, sacks, brazier, wall lanterns, string lights, puddles,
///   steel portal over the west gate.
/// Every piece is its own object under the root "Industrial Upper Street" (Industrial scene).
/// Nothing is deleted: replaced pieces are switched off, terrain heights/trees and lifted props are backed up,
/// and "Remove (restore)" puts everything back.
/// </summary>
public static class IndustrialUpperStreet
{
    const string RootName = "Industrial Upper Street";
    const string IndScene = "Kirkestrand_Industrial";
    const string MeshDir = "Assets/Art/IndustrialRebuild/RailMeshes/UpperStreet";
    const string RailPrefab = "Assets/LeartesStudios/Dark_Fantasy_Church/HDRP/Art/Prefabs/SM_Rail_Back.prefab";
    const string StateFile = "TerrainBackups/IndustrialUpperStreet_state.json";
    const string HeightsFile = "TerrainBackups/IndustrialUpperStreet_heights.bin";
    const string AlphaFile = "TerrainBackups/IndustrialUpperStreet_alpha.bin";

    // heights: rail pivot = ground - Gr (same as the user's street rails: top just above the cobbles)
    const float Gr = 1.145f;
    const float Y0 = 3.5f - Gr, Y1 = 7.0f - Gr;
    const float StreetY = 7.0f, WalkY = 7.14f, CurbY = 7.12f;
    const float R = 7f, Half = 1.34f;
    const float ZS = -270f;                                       // track centre line in the street
    static readonly Vector2 EastLeg = new Vector2(-190f, -301.36f); // top of the east curve (lower street)
    static readonly Vector2 WestLeg = new Vector2(-279.11f, -301.44f);
    const float ZTop = -277f;                                     // inclines end / top curves start here
    const float XStreetEast = -197f, XStreetWest = -272.11f;
    const float Lt = 5f;                                          // vertical transition length of the inclines

    // backup region of the terrain (world)
    const float BX0 = -292f, BX1 = -180f, BZ0 = -306f, BZ1 = -255f;

    [System.Serializable] class Off { public string id; public string name; }
    [System.Serializable] class Lift { public string id; public string name; public float dy; public float dx; public float dz; }
    [System.Serializable] class TreeFix { public int index; public float y; }
    [System.Serializable] class State { public List<Off> off = new List<Off>(); public List<Lift> lifted = new List<Lift>(); public List<TreeFix> trees = new List<TreeFix>(); public int x0, z0, w, h; public int ax0, az0, aw, ah, al; }

    // ------------------------------------------------------------------ menus

    [MenuItem("SRPG/Additions/Industrial - Upper Street (Reference) - Build")]
    public static void BuildMenu() { Debug.Log("[UpperStreet] " + Build()); }

    [MenuItem("SRPG/Additions/Industrial - Upper Street (Reference) - Remove (restore)")]
    public static void RemoveMenu() { Debug.Log("[UpperStreet] " + Remove()); }

    // ------------------------------------------------------------------ build

    public static string Build()
    {
        var ind = SceneManager.GetSceneByName(IndScene);
        var kir = SceneManager.GetSceneByName("Kirkestrand");
        if (!ind.isLoaded || !kir.isLoaded) return "open Kirkestrand + Kirkestrand_Industrial first";
        if (ind.GetRootGameObjects().Any(g => g.name == RootName)) return "already built (use Remove first) - not touching your edits";
        var log = new System.Text.StringBuilder();
        var st = new State();
        Directory.CreateDirectory("TerrainBackups");
        if (!AssetDatabase.IsValidFolder(MeshDir)) AssetDatabase.CreateFolder("Assets/Art/IndustrialRebuild/RailMeshes", "UpperStreet");

        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Upper street");
        SceneManager.MoveGameObjectToScene(root, ind);

        // ---- switch off what the new street replaces
        SwitchOff(st, log, kir, "East Rail North (north leg)", "East Rail South (north leg)", "West Rail North (north leg)", "West Rail South (north leg)");
        SwitchOffAt(st, log, ind, "Wall Segment", new Vector3(-270.08f, 6.91f, -273.64f));
        SwitchOffAt(st, log, ind, "Wall Segment", new Vector3(-270.08f, 6.91f, -268.75f));
        SwitchOffAt(st, log, ind, "Pillar", new Vector3(-270.08f, 6.91f, -271.16f));
        SwitchOffAt(st, log, ind, "Pillar", new Vector3(-191.14f, 6.91f, -276.25f));
        SwitchOffAt(st, log, ind, "Wall Segment", new Vector3(-193.62f, 6.91f, -276.25f));
        SwitchOffAt(st, log, ind, "Wall Segment (6)", new Vector3(-191.88f, 3.48f, -276.99f));
        SwitchOffAt(st, log, ind, "Wall Segment", new Vector3(-188.10f, 3.48f, -278.03f));

        // ---- terrain (backup first)
        var T = Terrain.activeTerrains.First(t => t.name == "Terrain" && t.gameObject.scene == kir);
        log.Append(ShapeTerrain(T, st));

        // ---- props standing on the raised sidewalks go up with them
        LiftProps(st, log, ind, root.transform);

        // ---- rails
        var rails = Group(root.transform, "Rails");
        log.Append(BuildRails(rails));

        // ---- curbs, gates, walls
        BuildCurbs(Group(root.transform, "Curbs"), ind, log);
        BuildGates(Group(root.transform, "Gates and Posts"), ind, log);

        // ---- dressing
        BuildDressing(Group(root.transform, "Dressing"), ind, T, log);
        MoveRock(st, log, kir);
        PaintTrackbed(T, st, log);

        File.WriteAllText(StateFile, JsonUtility.ToJson(st, true));
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(ind); EditorSceneManager.MarkSceneDirty(kir);
        return log.ToString();
    }

    // ------------------------------------------------------------------ remove

    public static string Remove()
    {
        var ind = SceneManager.GetSceneByName(IndScene);
        var kir = SceneManager.GetSceneByName("Kirkestrand");
        if (!File.Exists(StateFile)) return "no state file - nothing to restore";
        var st = JsonUtility.FromJson<State>(File.ReadAllText(StateFile));
        var log = new System.Text.StringBuilder();
        foreach (var o in st.off) { var g = Resolve(o.id); if (g) { Undo.RecordObject(g, "Upper street remove"); g.SetActive(true); } else log.Append("missing " + o.name + "\n"); }
        foreach (var l in st.lifted) { var g = Resolve(l.id); if (g) { Undo.RecordObject(g.transform, "Upper street remove"); g.transform.position -= new Vector3(l.dx, l.dy, l.dz); } }
        var T = Terrain.activeTerrains.First(t => t.name == "Terrain" && t.gameObject.scene == kir);
        if (File.Exists(HeightsFile))
        {
            var td = T.terrainData; Undo.RegisterCompleteObjectUndo(td, "Upper street remove");
            var bytes = File.ReadAllBytes(HeightsFile); var hts = new float[st.h, st.w];
            System.Buffer.BlockCopy(bytes, 0, hts, 0, bytes.Length);
            td.SetHeights(st.x0, st.z0, hts);
            var trees = td.treeInstances;
            foreach (var f in st.trees) if (f.index < trees.Length) { var ti = trees[f.index]; ti.position = new Vector3(ti.position.x, f.y, ti.position.z); trees[f.index] = ti; }
            td.treeInstances = trees;
        }
        if (File.Exists(AlphaFile) && st.aw > 0)
        {
            var td = T.terrainData; Undo.RegisterCompleteObjectUndo(td, "Upper street remove");
            var bytes = File.ReadAllBytes(AlphaFile); var al = new float[st.ah, st.aw, st.al];
            System.Buffer.BlockCopy(bytes, 0, al, 0, bytes.Length);
            td.SetAlphamaps(st.ax0, st.az0, al);
        }
        var root = ind.GetRootGameObjects().FirstOrDefault(g => g.name == RootName);
        if (root) Undo.DestroyObjectImmediate(root);
        EditorSceneManager.MarkSceneDirty(ind); EditorSceneManager.MarkSceneDirty(kir);
        File.Move(StateFile, StateFile.Replace(".json", "_restored_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".json"));
        return log.Append("restored").ToString();
    }

    // ------------------------------------------------------------------ helpers

    static Transform Group(Transform p, string n)
    {
        var g = new GameObject(n); Undo.RegisterCreatedObjectUndo(g, "Upper street"); g.transform.SetParent(p, false); return g.transform;
    }

    static string Id(GameObject g) => GlobalObjectId.GetGlobalObjectIdSlow(g).ToString();
    static GameObject Resolve(string id) { return GlobalObjectId.TryParse(id, out var gid) ? GlobalObjectId.GlobalObjectIdentifierToObjectSlow(gid) as GameObject : null; }

    static IEnumerable<Transform> All(Scene s) { foreach (var r in s.GetRootGameObjects()) foreach (var t in r.GetComponentsInChildren<Transform>(true)) yield return t; }

    static void DoOff(State st, System.Text.StringBuilder log, GameObject g)
    {
        if (!g.activeSelf) return;
        Undo.RecordObject(g, "Upper street"); g.SetActive(false);
        st.off.Add(new Off { id = Id(g), name = g.name }); log.Append("off: " + g.name + " " + g.transform.position.ToString("F2") + "\n");
    }

    static void SwitchOff(State st, System.Text.StringBuilder log, Scene s, params string[] names)
    {
        foreach (var n in names) { var t = All(s).FirstOrDefault(x => x.name == n); if (t) DoOff(st, log, t.gameObject); else log.Append("NOT FOUND " + n + "\n"); }
    }

    static void SwitchOffAt(State st, System.Text.StringBuilder log, Scene s, string name, Vector3 at)
    {
        var t = All(s).Where(x => x.name == name).OrderBy(x => (x.position - at).sqrMagnitude).FirstOrDefault();
        if (t && (t.position - at).sqrMagnitude < 0.05f) DoOff(st, log, t.gameObject); else log.Append("NOT FOUND " + name + " at " + at + "\n");
    }

    static GameObject FindAt(Scene s, string name, Vector3 at)
    {
        var t = All(s).Where(x => x.name == name).OrderBy(x => (x.position - at).sqrMagnitude).FirstOrDefault();
        return t && (t.position - at).sqrMagnitude < 0.05f ? t.gameObject : null;
    }

    static GameObject Place(string path, Transform parent, Vector3 pos, float rotY, float scale = 1f, string name = null)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (!pf) { Debug.LogWarning("[UpperStreet] missing " + path); return null; }
        var g = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent.gameObject.scene);
        Undo.RegisterCreatedObjectUndo(g, "Upper street");
        g.transform.SetParent(parent, false);
        g.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, rotY, 0));
        g.transform.localScale = Vector3.one * scale;
        if (name != null) g.name = name;
        return g;
    }

    static GameObject Copy(GameObject src, Transform parent, string name)
    {
        var g = Object.Instantiate(src, parent);
        Undo.RegisterCreatedObjectUndo(g, "Upper street");
        g.name = name; g.SetActive(true);
        return g;
    }

    // ------------------------------------------------------------------ rail path

    // smooth incline: parabolic transitions of length Lt at both ends, straight grade between
    static float Prof(float u, float L, float ya, float yb, out float slope)
    {
        float g = (yb - ya) / (L - Lt);
        if (u < Lt) { slope = g * u / Lt; return ya + g * u * u / (2 * Lt); }
        if (u > L - Lt) { float w = L - u; slope = g * w / Lt; return yb - g * w * w / (2 * Lt); }
        slope = g; return ya + g * (u - Lt / 2f);
    }

    delegate void PathFn(float f, out Vector3 c, out Vector3 t, out float dydu);   // f 0..1 over the piece; t horizontal unit

    static string BuildRails(Transform parent)
    {
        var log = new System.Text.StringBuilder();
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(RailPrefab);
        var src = pf.GetComponentInChildren<MeshFilter>().sharedMesh;
        var refRail = GameObject.Find("SM_Rail_Back (7)");
        var mat = refRail.GetComponentInChildren<MeshRenderer>().sharedMaterial;
        var flags = GameObjectUtility.GetStaticEditorFlags(refRail);
        var dense = Subdivide(src, 0.3f);

        float Le = ZTop - EastLeg.y, Lw = ZTop - WestLeg.y;
        // East incline (north, up), two pieces
        for (int p = 0; p < 2; p++)
        {
            float u0 = Le * p / 2f, u1 = Le * (p + 1) / 2f;
            PathFn fn = (float f, out Vector3 c, out Vector3 t, out float s) => { float u = Mathf.Lerp(u0, u1, f); float y = Prof(u, Le, Y0, Y1, out s); c = new Vector3(EastLeg.x, y, EastLeg.y + u); t = Vector3.forward; };
            Bend(parent, $"East Incline {p + 1}", dense, mat, flags, fn, log);
        }
        // East top curve: north -> west, centre (XStreetEast, ZTop)
        {
            PathFn fn = (float f, out Vector3 c, out Vector3 t, out float s) => { float a = f * Mathf.PI / 2f; c = new Vector3(XStreetEast + R * Mathf.Cos(a), Y1, ZTop + R * Mathf.Sin(a)); t = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)); s = 0; };
            Bend(parent, "East Top Curve", dense, mat, flags, fn, log);
        }
        // Street: straight prefab pieces heading west
        {
            float len = XStreetEast - XStreetWest; int n = 5; float pl = len / n;
            var col = refRail.GetComponent<BoxCollider>();
            foreach (var side in new[] { -1, 1 })
                for (int i = 0; i < n; i++)
                {
                    var g = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent.gameObject.scene);
                    Undo.RegisterCreatedObjectUndo(g, "Upper street");
                    g.transform.SetParent(parent, false);
                    g.name = $"Street Rail {(side < 0 ? "A" : "B")} {i + 1}";
                    g.transform.rotation = Quaternion.Euler(0, 270, 0);
                    float s = pl / src.bounds.size.z;
                    g.transform.localScale = new Vector3(1, 1, s);
                    var start = new Vector3(XStreetEast - pl * i, Y1, ZS + side * Half);   // right of a west-going track = north (+z)
                    g.transform.position = start + g.transform.forward * (-src.bounds.min.z * s);
                    var bc = g.GetComponent<BoxCollider>();
                    if (bc && col) { bc.center = col.center; bc.size = col.size; }
                    GameObjectUtility.SetStaticEditorFlags(g, flags);
                }
            log.Append($"street: 2 x {n} straight pieces of {pl:F2} m\n");
        }
        // West top curve: west -> south, centre (XStreetWest, ZTop)
        {
            PathFn fn = (float f, out Vector3 c, out Vector3 t, out float s) => { float b = f * Mathf.PI / 2f; c = new Vector3(XStreetWest - R * Mathf.Sin(b), Y1, ZTop + R * Mathf.Cos(b)); t = new Vector3(-Mathf.Cos(b), 0, -Mathf.Sin(b)); s = 0; };
            Bend(parent, "West Top Curve", dense, mat, flags, fn, log);
        }
        // West incline (south, down), two pieces
        for (int p = 0; p < 2; p++)
        {
            float u0 = Lw * p / 2f, u1 = Lw * (p + 1) / 2f;
            PathFn fn = (float f, out Vector3 c, out Vector3 t, out float s) => { float u = Mathf.Lerp(u0, u1, f); float y = Prof(u, Lw, Y1, Y0, out s); c = new Vector3(WestLeg.x, y, ZTop - u); t = Vector3.back; };
            Bend(parent, $"West Incline {p + 1}", dense, mat, flags, fn, log);
        }
        return log.ToString();
    }

    // one bent copy of the rail mesh per rail (A = left of travel, B = right), mesh +z along travel, +x to the right
    static void Bend(Transform parent, string name, Mesh src, Material mat, StaticEditorFlags flags, PathFn fn, System.Text.StringBuilder log)
    {
        var b = src.bounds; float zmin = b.min.z, zmax = b.max.z;
        var v = src.vertices; var nrm = src.normals;
        foreach (var side in new[] { -1, 1 })
        {
            float o = side * Half;
            System.Func<float, (Vector3 p, Vector3 T, Vector3 r)> F = f =>
            {
                fn(f, out var c, out var t, out var dy);
                var r = new Vector3(t.z, 0, -t.x);
                var T3 = new Vector3(t.x, dy, t.z).normalized;
                return (c + r * o, T3, r);
            };
            var piv = F(0.5f).p;
            var nv = new Vector3[v.Length]; var nn = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                float f = (v[i].z - zmin) / (zmax - zmin);
                var (p, T3, r) = F(f);
                var up = Vector3.Cross(T3, r);
                nv[i] = p + r * v[i].x + up * v[i].y - piv;
                var n0 = nrm[i]; nn[i] = (r * n0.x + up * n0.y + T3 * n0.z).normalized;
            }
            string rn = side < 0 ? "A" : "B";
            var m = Object.Instantiate(src); m.name = $"Rail_Upper_{name.Replace(' ', '_')}_{rn}";
            m.vertices = nv; m.normals = nn; m.RecalculateTangents(); m.RecalculateBounds();
            AssetDatabase.CreateAsset(m, AssetDatabase.GenerateUniqueAssetPath($"{MeshDir}/{m.name}.asset"));
            var go = new GameObject($"{name} Rail {rn}");
            Undo.RegisterCreatedObjectUndo(go, "Upper street");
            go.transform.SetParent(parent, false); go.transform.position = piv;
            go.AddComponent<MeshFilter>().sharedMesh = m;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.AddComponent<MeshCollider>().sharedMesh = m;
            GameObjectUtility.SetStaticEditorFlags(go, flags);
        }
        log.Append(name + " built\n");
    }

    static Mesh Subdivide(Mesh m, float maxZ)
    {
        var v = new List<Vector3>(m.vertices); var n = new List<Vector3>(m.normals);
        var uv = new List<Vector2>(m.uv); var uv2 = m.uv2.Length > 0 ? new List<Vector2>(m.uv2) : null;
        var tris = new List<int>(m.triangles);
        var mid = new Dictionary<long, int>();
        int Mid(int a, int b)
        {
            long k = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
            if (mid.TryGetValue(k, out int i)) return i;
            v.Add((v[a] + v[b]) * 0.5f); n.Add((n[a] + n[b]).normalized); uv.Add((uv[a] + uv[b]) * 0.5f);
            if (uv2 != null) uv2.Add((uv2[a] + uv2[b]) * 0.5f);
            mid[k] = v.Count - 1; return v.Count - 1;
        }
        for (int pass = 0; pass < 8; pass++)
        {
            var next = new List<int>(tris.Count * 2); bool any = false;
            for (int i = 0; i < tris.Count; i += 3)
            {
                int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                float ab = Mathf.Abs(v[a].z - v[b].z), bc = Mathf.Abs(v[b].z - v[c].z), ca = Mathf.Abs(v[c].z - v[a].z);
                float mx = Mathf.Max(ab, Mathf.Max(bc, ca));
                if (mx <= maxZ) { next.Add(a); next.Add(b); next.Add(c); continue; }
                any = true;
                if (mx == ab) { int d = Mid(a, b); next.AddRange(new[] { a, d, c, d, b, c }); }
                else if (mx == bc) { int d = Mid(b, c); next.AddRange(new[] { a, b, d, a, d, c }); }
                else { int d = Mid(c, a); next.AddRange(new[] { a, b, d, d, b, c }); }
            }
            tris = next; if (!any) break;
        }
        var o = new Mesh { name = m.name, indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
        o.SetVertices(v); o.SetNormals(n); o.SetUVs(0, uv); if (uv2 != null) o.SetUVs(1, uv2);
        o.SetTriangles(tris, 0); return o;
    }

    // ------------------------------------------------------------------ terrain

    static bool InNorthWalk(float x, float z) => x >= -270f && x <= -215f && z >= -266f && z <= -261f;
    static bool InSouthWalk(float x, float z) => x >= -270f && x <= -196.5f && z >= -276f && z <= -274f;

    static string ShapeTerrain(Terrain T, State st)
    {
        var td = T.terrainData; var tp = T.transform.position; int res = td.heightmapResolution;
        float cx = td.size.x / (res - 1), cz = td.size.z / (res - 1), sy = td.size.y;
        int x0 = Mathf.FloorToInt((BX0 - tp.x) / cx), x1 = Mathf.CeilToInt((BX1 - tp.x) / cx);
        int z0 = Mathf.FloorToInt((BZ0 - tp.z) / cz), z1 = Mathf.CeilToInt((BZ1 - tp.z) / cz);
        int w = x1 - x0 + 1, h = z1 - z0 + 1;
        var hts = td.GetHeights(x0, z0, w, h);
        var bytes = new byte[hts.Length * 4]; System.Buffer.BlockCopy(hts, 0, bytes, 0, bytes.Length);
        File.WriteAllBytes(HeightsFile, bytes);
        st.x0 = x0; st.z0 = z0; st.w = w; st.h = h;
        Undo.RegisterCompleteObjectUndo(td, "Upper street terrain");

        // west centre line samples (ground height)
        var west = new List<Vector3>();
        float Lw = ZTop - WestLeg.y;
        for (float u = 0; u <= Lw; u += 0.25f) west.Add(new Vector3(WestLeg.x, Prof(u, Lw, Y1, Y0, out _) + Gr, ZTop - u));
        for (float b = 0; b <= Mathf.PI / 2f; b += 0.02f) west.Add(new Vector3(XStreetWest - R * Mathf.Sin(b), StreetY, ZTop + R * Mathf.Cos(b)));
        for (float x = XStreetWest; x <= -266f; x += 0.25f) west.Add(new Vector3(x, StreetY, ZS));
        float Le = ZTop - EastLeg.y;
        var changed = new bool[h, w]; int nChanged = 0;
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                float x = tp.x + (x0 + i) * cx, z = tp.z + (z0 + j) * cz;
                float old = hts[j, i] * sy, nw = old;
                // east lane: the whole lane between its walls becomes the ramp
                if (x >= -198.75f && x <= -186.75f && z >= EastLeg.y && z <= -275.5f)
                    nw = z >= ZTop ? StreetY : Prof(z - EastLeg.y, Le, Y0, Y1, out _) + Gr;
                // west embankment
                if (x < -269.5f && x > -292f && z > -306f && z < -261f)
                {
                    float best = 1e9f, gh = 0;
                    foreach (var p in west) { float d = (p.x - x) * (p.x - x) + (p.z - z) * (p.z - z); if (d < best) { best = d; gh = p.y; } }
                    float dist = Mathf.Sqrt(best);
                    if (dist <= 2.6f) nw = gh;
                    else nw = Mathf.Max(old, gh - (dist - 2.6f) / 1.5f);
                }
                // sidewalks (only on the flat yard floor)
                if ((InNorthWalk(x, z) || InSouthWalk(x, z)) && old > 6.85f && old < 7.2f) nw = WalkY;
                if (Mathf.Abs(nw - old) > 0.001f) { hts[j, i] = nw / sy; changed[j, i] = true; nChanged++; }
            }
        td.SetHeights(x0, z0, hts);

        // terrain trees standing on changed ground follow it
        var trees = td.treeInstances; int nt = 0;
        for (int k = 0; k < trees.Length; k++)
        {
            var p = trees[k].position; float wx = tp.x + p.x * td.size.x, wz = tp.z + p.z * td.size.z;
            int i = Mathf.RoundToInt((wx - tp.x) / cx) - x0, j = Mathf.RoundToInt((wz - tp.z) / cz) - z0;
            if (i < 0 || j < 0 || i >= w || j >= h || !changed[j, i]) continue;
            st.trees.Add(new TreeFix { index = k, y = p.y });
            p.y = T.SampleHeight(new Vector3(wx, 0, wz)) / sy; var ti = trees[k]; ti.position = p; trees[k] = ti; nt++;
        }
        td.treeInstances = trees;
        return $"terrain: {nChanged} height cells changed, {nt} trees moved to the new ground (backup {HeightsFile})\n";
    }

    // small props standing on the sidewalk floor go up by the sidewalk height
    static void LiftProps(State st, System.Text.StringBuilder log, Scene s, Transform mine)
    {
        float dy = WalkY - StreetY; var done = new HashSet<GameObject>();
        foreach (var r in s.GetRootGameObjects())
        {
            if (r.transform == mine || r.name.StartsWith("Industrial Rebuild") || r.name.StartsWith("Industrial Lower Yard") || r.name == "NPC" || r.name.StartsWith("Mads") || r.name == "QuestWorld") continue;
            foreach (var rend in r.GetComponentsInChildren<Renderer>())
            {
                // the object to move = the prefab instance root (or the renderer's own object)
                if (rend is ParticleSystemRenderer) continue;
                GameObject g = PrefabUtility.GetNearestPrefabInstanceRoot(rend.gameObject);
                if (g == null) { var lg = rend.GetComponentInParent<LODGroup>(); g = lg ? lg.gameObject : rend.gameObject; }
                if (done.Contains(g)) continue;
                var b = new Bounds(); bool first = true;
                foreach (var rr in g.GetComponentsInChildren<Renderer>()) { if (first) { b = rr.bounds; first = false; } else b.Encapsulate(rr.bounds); }
                if (first || b.min.y < 6.85f || b.min.y > 7.12f || b.size.x > 4f || b.size.z > 4f) continue;
                var c = b.center;
                if (!InNorthWalk(c.x, c.z) && !InSouthWalk(c.x, c.z)) continue;
                done.Add(g);
                Undo.RecordObject(g.transform, "Upper street");
                g.transform.position += Vector3.up * dy;
                st.lifted.Add(new Lift { id = Id(g), name = g.name, dy = dy });
            }
        }
        log.Append($"lifted {done.Count} props onto the sidewalks\n");
    }

    // ------------------------------------------------------------------ curbs

    static void BuildCurbs(Transform parent, Scene s, System.Text.StringBuilder log)
    {
        var tpl = All(s).FirstOrDefault(t => t.name == "SM_Curb" && t.parent == null);
        if (!tpl) { log.Append("SM_Curb template not found - no curbs\n"); return; }
        var along = tpl.TransformDirection(Vector3.forward);     // the 4 m axis
        var rotN = tpl.rotation;
        // the user's curb: sidewalk on +z side; the south row faces the other way
        var rotS = Quaternion.Euler(0, 180, 0) * rotN;
        float step = 3.95f; int n = 0;
        void Row(string label, float xa, float xb, float z, Quaternion rot)
        {
            for (float x = xa + 2f; x <= xb - 1.9f; x += step)
            {
                var g = Copy(tpl.gameObject, parent, $"Curb {label} {++n}");
                g.transform.SetPositionAndRotation(new Vector3(x, CurbY, z), rot);
            }
        }
        if (Mathf.Abs(along.x) < 0.9f) log.Append("curb template is not along x - check rotation\n");
        Row("North", -270f, -215f, -266f, rotN);
        Row("South", -270f, -210.7f, -274f, rotS);
        Row("South", -206.3f, -196.5f, -274f, rotS);
        log.Append($"curbs: {n}\n");
    }

    // ------------------------------------------------------------------ gates

    static void BuildGates(Transform parent, Scene s, System.Text.StringBuilder log)
    {
        var pillar = FindAt(s, "Pillar", new Vector3(-270.08f, 6.91f, -276.12f));
        var wallW = FindAt(s, "Wall Segment", new Vector3(-270.08f, 6.91f, -273.64f));    // switched off, used as template
        var pillarE = FindAt(s, "Pillar", new Vector3(-195.85f, 6.91f, -276.25f));
        var wallE = FindAt(s, "Wall Segment", new Vector3(-193.62f, 6.91f, -276.25f));
        var gate = All(s).FirstOrDefault(t => t.name == "Office Gate");
        if (!pillar || !wallW || !pillarE || !wallE || !gate) { log.Append("gate templates missing\n"); return; }

        // West: new post + short wall, gate between it and the existing pillar at z -266.27
        var p1 = Copy(pillar, parent, "West Gate Post South"); p1.transform.SetPositionAndRotation(new Vector3(-270.08f, 6.91f, -273.2f), Quaternion.Euler(0, 90, 0));
        var w1 = Copy(wallW, parent, "West Gate Wall (short)"); w1.transform.SetPositionAndRotation(new Vector3(-270.08f, 6.91f, -274.66f), Quaternion.Euler(0, 90, 0));
        w1.transform.localScale = new Vector3(1.87f / 5.06f, 1, 1);
        Gate(gate.gameObject, parent, "West Rail Gate", new Vector3(-270.08f, 7.04f, -269.74f), 90f, 5.87f);

        // East (top of the lane): new post + short wall, gate between it and the pillar at x -186.65
        var p2 = Copy(pillarE, parent, "East Gate Post West"); p2.transform.SetPositionAndRotation(new Vector3(-193.0f, 6.91f, -276.25f), Quaternion.identity);
        var w2 = Copy(wallE, parent, "East Gate Wall (short)"); w2.transform.SetPositionAndRotation(new Vector3(-194.43f, 6.91f, -276.25f), Quaternion.identity);
        w2.transform.localScale = new Vector3(1.8f / 5.06f, 1, 1);
        Gate(gate.gameObject, parent, "East Rail Gate", new Vector3(-189.83f, 7.04f, -276.25f), 0f, 5.3f);
        log.Append("gates: west + east, closed\n");
    }

    static void Gate(GameObject tpl, Transform parent, string name, Vector3 pos, float rotY, float width)
    {
        var g = Copy(tpl, parent, name);
        g.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, rotY, 0));
        g.transform.localScale = new Vector3(width / 4.16f, 1, 1);
        foreach (Transform c in g.transform) if (c.name.StartsWith("Gate Leaf")) c.localRotation = Quaternion.identity;   // closed
    }

    // ------------------------------------------------------------------ dressing

    const string MLT = "Assets/LeartesStudios/MedievalLakesideTown/HDRP/Art/Prefabs/";
    const string Lantern = "Assets/LeartesStudios/UnderwaterShip/Art/Prefabs/SM_Lantern01.prefab";

    static void BuildDressing(Transform parent, Scene s, Terrain T, System.Text.StringBuilder log)
    {
        float W = WalkY;
        // north sidewalk, between the furnace mouths
        var stall = Group(parent, "Market Stall");
        Place(MLT + "SM_Stall_01.prefab", stall, new Vector3(-263.8f, W, -261.8f), 90f);
        Place(MLT + "SM_Crate_01.prefab", stall, new Vector3(-262.9f, W, -263.9f), 15f);
        Place(MLT + "SM_Crate_01.prefab", stall, new Vector3(-262.3f, W, -263.7f), -10f);
        Place(MLT + "SM_Barrel_01.prefab", stall, new Vector3(-260.9f, W, -262.0f), 0f);

        var bar = Group(parent, "Barrels");
        Place(MLT + "SM_Barrel_01.prefab", bar, new Vector3(-254.6f, W, -262.0f), 0f);
        Place(MLT + "SM_Barrel_01.prefab", bar, new Vector3(-253.6f, W, -262.1f), 40f);
        Place(MLT + "SM_Barrel_02.prefab", bar, new Vector3(-254.1f, W, -263.0f), 80f);
        Place(MLT + "SM_Barrel_01.prefab", bar, new Vector3(-250.6f, W, -275.2f), 10f);   // south side
        Place(MLT + "SM_Barrel_02.prefab", bar, new Vector3(-249.7f, W, -275.3f), 60f);

        var cart = Group(parent, "Carts");
        Place(MLT + "SM_Cart.prefab", cart, new Vector3(-246.4f, W, -263.6f), 90f);
        Place(MLT + "SM_WoodCart01.prefab", cart, new Vector3(-239.5f, W, -275.1f), 0f);

        var crates = Group(parent, "Crates and Sacks");
        Place(MLT + "SM_Wooden_Crate.prefab", crates, new Vector3(-237.6f, W, -262.0f), 0f);
        Place(MLT + "SM_Wooden_Crate.prefab", crates, new Vector3(-237.0f, W, -262.1f), 8f);
        Place(MLT + "SM_Wooden_Crate.prefab", crates, new Vector3(-237.3f, W + 0.27f, -262.05f), -6f);
        Place(MLT + "SM_Crate_01.prefab", crates, new Vector3(-236.6f, W, -262.9f), 30f);
        Place(MLT + "SM_SackSet01_LOD0.prefab", crates, new Vector3(-229.0f, W, -262.3f), 90f);
        Place(MLT + "SM_Wooden_Crate.prefab", crates, new Vector3(-262.0f, W, -275.3f), 90f);
        Place(MLT + "SM_Wooden_Crate.prefab", crates, new Vector3(-261.3f, W, -275.3f), 85f);
        Place(MLT + "SM_Wooden_Crate.prefab", crates, new Vector3(-261.65f, W + 0.27f, -275.3f), 95f);
        Place(MLT + "SM_Crate_01.prefab", crates, new Vector3(-226.4f, W, -275.2f), 20f);
        Place(MLT + "SM_Sack_02.prefab", crates, new Vector3(-216.3f, W, -275.3f), 0f);
        Place(MLT + "SM_Sack_03.prefab", crates, new Vector3(-215.6f, W, -275.2f), 50f);
        Place("Assets/LeartesStudios/Art/Prefabs/SM_ToolCart.prefab", crates, new Vector3(-221.5f, W, -275.2f), 0f);

        // brazier at the curb
        var braz = Group(parent, "Brazier");
        var bz = Place(MLT + "SM_Barrel_3_01.prefab", braz, new Vector3(-229.8f, W, -265.2f), 0f, 0.8f, "Brazier Drum");
        float top = bz ? Top(bz) : W + 0.9f;
        Place("Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Fire/CFXR Fire.prefab", braz, new Vector3(-229.8f, top - 0.05f, -265.2f), 0f, 0.45f, "Brazier Fire");
        AddLight(braz, "Brazier Light", new Vector3(-229.8f, top + 0.6f, -265.2f), new Color(1f, 0.55f, 0.25f), 5.5f, 2.2f);

        // wall lanterns on the hall pilasters (copies of the lower yard's Wall Lantern)
        var wl = All(s).FirstOrDefault(t => t.name == "Wall Lantern" && t.parent && t.parent.name == "Door Canopies and Lamps");
        if (wl)
        {
            var g = Group(parent, "Wall Lanterns");
            foreach (var x in new[] { -264.05f, -244.75f, -225.4f })
            {
                var c = Copy(wl.gameObject, g, "Wall Lantern");
                c.transform.SetPositionAndRotation(new Vector3(x, StreetY + 3.6f, -261.65f), Quaternion.identity);
            }
        }

        // string lights across the street: hall front -> parapet pillar tops
        var sl = Group(parent, "String Lights");
        var wireMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/IndustrialRebuild/Materials/IR_Iron.mat");
        StringLight(sl, "String Light 1", new Vector3(-257.6f, 12.6f, -261.7f), new Vector3(-257.15f, 11.1f, -275.9f), wireMat);
        StringLight(sl, "String Light 2", new Vector3(-244.7f, 12.6f, -261.7f), new Vector3(-243.0f, 11.1f, -275.9f), wireMat);
        StringLight(sl, "String Light 3", new Vector3(-225.4f, 12.6f, -261.7f), new Vector3(-227.0f, 11.1f, -275.9f), wireMat);

        // steel portal over the west rail gate, two hanging lanterns
        var por = Group(parent, "West Gate Portal");
        const string HB = "Assets/LeartesStudios/Art/Prefabs/";
        foreach (var z in new[] { -273.7f, -265.9f })
        {
            var post = Place(HB + "SM_Hbeam_8m.prefab", por, new Vector3(-268.7f, StreetY, z), 0f, 1f, "Portal Post");
            if (post) post.transform.localScale = new Vector3(0.55f, 0.75f, 0.55f);
            var bs = Place(HB + "SM_Hbeam_Base.prefab", por, new Vector3(-268.7f, StreetY, z), 0f, 0.6f, "Portal Post Base");
            var col = new GameObject("Post Collider"); Undo.RegisterCreatedObjectUndo(col, "Upper street");
            col.transform.SetParent(por, false); col.transform.position = new Vector3(-268.7f, StreetY + 3f, z);
            col.AddComponent<BoxCollider>().size = new Vector3(0.6f, 6f, 0.6f);
        }
        var beam = Place(HB + "SM_Hbeam_4m.prefab", por, new Vector3(-268.7f, StreetY + 6.0f, -265.6f), 0f, 1f, "Portal Beam");
        if (beam) { beam.transform.rotation = Quaternion.Euler(0, 90, 0) * Quaternion.Euler(0, 0, 270); beam.transform.localScale = new Vector3(0.5f, 8.4f / 4f, 0.5f); }
        foreach (var z in new[] { -268.0f, -271.6f })
            Place(Lantern, por, new Vector3(-268.7f, StreetY + 5.1f, z), 0f, 0.9f, "Portal Lantern");

        // puddles in the street
        AddPuddles(Group(parent, "Puddles"));

        log.Append("dressing: stall, barrels, carts, crates, sacks, brazier, 3 wall lanterns, 3 string lights, west portal, 7 puddles\n");
    }

    static float Top(GameObject g) { float t = g.transform.position.y; foreach (var r in g.GetComponentsInChildren<Renderer>()) t = Mathf.Max(t, r.bounds.max.y); return t; }

    static void AddLight(Transform parent, string name, Vector3 pos, Color c, float range, float intensity)
    {
        var g = new GameObject(name); Undo.RegisterCreatedObjectUndo(g, "Upper street");
        g.transform.SetParent(parent, false); g.transform.position = pos;
        var l = g.AddComponent<Light>(); l.type = LightType.Point; l.color = c; l.range = range; l.intensity = intensity; l.shadows = LightShadows.None;
    }

    static Vector3 Cat(Vector3 a, Vector3 b, float sag, float t) => Vector3.Lerp(a, b, t) + Vector3.down * (4f * sag * t * (1 - t));

    static void StringLight(Transform parent, string name, Vector3 a, Vector3 b, Material mat)
    {
        var g = Group(parent, name);
        // the wire: thin 6-sided tube along a sagging curve
        int seg = 24, sides = 6; float rad = 0.018f, sag = 1.0f;
        var verts = new List<Vector3>(); var tris = new List<int>(); var nrm = new List<Vector3>();
        var mid = Cat(a, b, sag, 0.5f);
        for (int i = 0; i <= seg; i++)
        {
            float t = i / (float)seg; var p = Cat(a, b, sag, t);
            var tan = (Cat(a, b, sag, Mathf.Min(1, t + 0.01f)) - Cat(a, b, sag, Mathf.Max(0, t - 0.01f))).normalized;
            var n1 = Vector3.Cross(tan, Vector3.up).normalized; var n2 = Vector3.Cross(n1, tan);
            for (int k = 0; k < sides; k++) { float an = k * Mathf.PI * 2 / sides; var d = n1 * Mathf.Cos(an) + n2 * Mathf.Sin(an); verts.Add(p + d * rad - mid); nrm.Add(d); }
        }
        for (int i = 0; i < seg; i++) for (int k = 0; k < sides; k++)
            {
                int a0 = i * sides + k, a1 = i * sides + (k + 1) % sides, b0 = a0 + sides, b1 = a1 + sides;
                tris.AddRange(new[] { a0, b0, a1, a1, b0, b1 });
            }
        var m = new Mesh { name = "UpperStreet_" + name.Replace(' ', '_') };
        m.SetVertices(verts); m.SetNormals(nrm); m.SetTriangles(tris, 0); m.RecalculateBounds();
        AssetDatabase.CreateAsset(m, AssetDatabase.GenerateUniqueAssetPath($"{MeshDir}/{m.name}.asset"));
        var w = new GameObject("Wire"); Undo.RegisterCreatedObjectUndo(w, "Upper street");
        w.transform.SetParent(g, false); w.transform.position = mid;
        w.AddComponent<MeshFilter>().sharedMesh = m; w.AddComponent<MeshRenderer>().sharedMaterial = mat;
        foreach (var t in new[] { 0.2f, 0.4f, 0.6f, 0.8f })
            Place(Lantern, g, Cat(a, b, sag, t) + Vector3.down * 0.05f, 0f, 0.45f, "Bulb Lantern");
        AddLight(g, "String Light Glow", mid + Vector3.down * 0.4f, new Color(1f, 0.78f, 0.5f), 7f, 1.2f);
    }

    const string PuddleTex = "Assets/Art/IndustrialRebuild/Textures/T_IND_Puddle.png";
    const string PuddleMat = "Assets/Art/IndustrialRebuild/Materials/M_IND_Puddle.mat";

    // soft, irregular puddle: dark glossy water with a damp rim, alpha fades out (made once, user-tweakable)
    static Material PuddleMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(PuddleMat);
        if (m) return m;
        int N = 256; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
        var px = new Color[N * N];
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float u = x / (N - 1f) * 2 - 1, v = y / (N - 1f) * 2 - 1;
                float a = Mathf.Atan2(v, u), r = Mathf.Sqrt(u * u + v * v);
                float edge = 0.72f + 0.12f * Mathf.Sin(a * 3 + 1.3f) + 0.07f * Mathf.Sin(a * 7 + 0.4f) + 0.05f * (Mathf.PerlinNoise(u * 3 + 5, v * 3 + 5) - 0.5f) * 2;
                float water = Mathf.Clamp01((edge - r) / 0.10f);
                float damp = Mathf.Clamp01((edge + 0.18f - r) / 0.18f) * 0.45f;
                float al = Mathf.Max(water * 0.85f, damp);
                px[y * N + x] = new Color(0.10f, 0.11f, 0.12f, al);
            }
        tex.SetPixels(px); tex.Apply();
        File.WriteAllBytes(PuddleTex, tex.EncodeToPNG()); Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(PuddleTex);
        var ti = (TextureImporter)AssetImporter.GetAtPath(PuddleTex); ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport();
        var tpl = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Jernborough/Materials/JB_Puddle.mat");
        m = new Material(tpl) { name = "M_IND_Puddle" };
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(PuddleTex));
        m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", 0.92f);
        AssetDatabase.CreateAsset(m, PuddleMat);
        return m;
    }

    static void Puddle(Transform parent, string name, Vector3 c, float r, System.Random rnd, Material mat)
    {
        float sx = 1f + (float)rnd.NextDouble() * 0.7f;
        var v = new[] { new Vector3(-r * sx, 0, -r), new Vector3(r * sx, 0, -r), new Vector3(-r * sx, 0, r), new Vector3(r * sx, 0, r) };
        var uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
        var m = new Mesh { name = "UpperStreet_" + name.Replace(' ', '_') };
        m.vertices = v; m.uv = uv; m.triangles = new[] { 0, 2, 1, 1, 2, 3 }; m.RecalculateNormals(); m.RecalculateBounds();
        AssetDatabase.CreateAsset(m, AssetDatabase.GenerateUniqueAssetPath($"{MeshDir}/{m.name}.asset"));
        var g = new GameObject(name); Undo.RegisterCreatedObjectUndo(g, "Upper street");
        g.transform.SetParent(parent, false); g.transform.position = c; g.transform.rotation = Quaternion.Euler(0, (float)rnd.NextDouble() * 180f, 0);
        g.AddComponent<MeshFilter>().sharedMesh = m;
        var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // the cliff rock "SM_Grouped_Rock_74 (11)" stood on the west incline's outer rail: 1.5 m west
    static void MoveRock(State st, System.Text.StringBuilder log, Scene kir)
    {
        var t = All(kir).FirstOrDefault(x => x.name == "SM_Grouped_Rock_74 (11)" && x.parent && x.parent.name == "Rocks (1)");
        if (!t) { log.Append("rock not found\n"); return; }
        var d = new Vector3(-1.5f, 0, 0);
        Undo.RecordObject(t, "Upper street"); t.position += d;
        st.lifted.Add(new Lift { id = Id(t.gameObject), name = t.name, dx = d.x, dy = 0, dz = d.z });
        log.Append("moved rock " + t.name + " 1.5 m west (off the west rails)\n");
    }

    // cobble trackbed on the west embankment (TL_IND_CobblesLime), soft edges
    static void PaintTrackbed(Terrain T, State st, System.Text.StringBuilder log)
    {
        var td = T.terrainData; var tp = T.transform.position;
        int layer = System.Array.FindIndex(td.terrainLayers, l => l && l.name == "TL_IND_CobblesLime");
        if (layer < 0) { log.Append("no TL_IND_CobblesLime layer - trackbed not painted\n"); return; }
        int res = td.alphamapResolution; float cx = td.size.x / res, cz = td.size.z / res;
        int x0 = Mathf.FloorToInt((-292f - tp.x) / cx), x1 = Mathf.CeilToInt((-268f - tp.x) / cx);
        int z0 = Mathf.FloorToInt((-306f - tp.z) / cz), z1 = Mathf.CeilToInt((-261f - tp.z) / cz);
        int w = x1 - x0, h = z1 - z0, L = td.alphamapLayers;
        var al = td.GetAlphamaps(x0, z0, w, h);
        var bytes = new byte[al.Length * 4]; System.Buffer.BlockCopy(al, 0, bytes, 0, bytes.Length);
        File.WriteAllBytes(AlphaFile, bytes);
        st.ax0 = x0; st.az0 = z0; st.aw = w; st.ah = h; st.al = L;
        Undo.RegisterCompleteObjectUndo(td, "Upper street paint");
        var line = new List<Vector2>();
        float Lw = ZTop - WestLeg.y;
        for (float u = 0; u <= Lw; u += 0.25f) line.Add(new Vector2(WestLeg.x, ZTop - u));
        for (float b = 0; b <= Mathf.PI / 2f; b += 0.02f) line.Add(new Vector2(XStreetWest - R * Mathf.Sin(b), ZTop + R * Mathf.Cos(b)));
        for (float x = XStreetWest; x <= -270f; x += 0.25f) line.Add(new Vector2(x, ZS));
        int n = 0;
        for (int j = 0; j < h; j++) for (int i = 0; i < w; i++)
            {
                var p = new Vector2(tp.x + (x0 + i + 0.5f) * cx, tp.z + (z0 + j + 0.5f) * cz);
                float best = 1e9f; foreach (var q in line) best = Mathf.Min(best, (q - p).sqrMagnitude);
                float d = Mathf.Sqrt(best);
                float k = Mathf.Clamp01((3.2f - d) / 1.0f);
                if (k <= 0) continue;
                for (int l = 0; l < L; l++) al[j, i, l] = Mathf.Lerp(al[j, i, l], l == layer ? 1f : 0f, k);
                n++;
            }
        td.SetAlphamaps(x0, z0, al);
        log.Append($"trackbed painted: {n} texels (backup {AlphaFile})\n");
    }

    /// <summary>For a street built before these fixes: rock off the rails, trackbed paint, soft puddles.</summary>
    public static string ApplyFixes()
    {
        var ind = SceneManager.GetSceneByName(IndScene); var kir = SceneManager.GetSceneByName("Kirkestrand");
        var st = JsonUtility.FromJson<State>(File.ReadAllText(StateFile));
        var log = new System.Text.StringBuilder();
        if (!st.lifted.Any(l => l.name == "SM_Grouped_Rock_74 (11)")) MoveRock(st, log, kir);
        var T = Terrain.activeTerrains.First(t => t.name == "Terrain" && t.gameObject.scene == kir);
        if (st.aw == 0) PaintTrackbed(T, st, log);
        var root = ind.GetRootGameObjects().First(g => g.name == RootName);
        var pud = root.transform.Find("Dressing/Puddles");
        if (pud)
        {
            for (int i = pud.childCount - 1; i >= 0; i--) Undo.DestroyObjectImmediate(pud.GetChild(i).gameObject);   // own objects only
            AddPuddles(pud);
            log.Append("puddles rebuilt (soft)\n");
        }
        File.WriteAllText(StateFile, JsonUtility.ToJson(st, true));
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(ind); EditorSceneManager.MarkSceneDirty(kir);
        return log.ToString();
    }

    static void AddPuddles(Transform pud)
    {
        var pmat = PuddleMaterial();
        var rnd = new System.Random(7); int k = 0;
        foreach (var p in new[] { new Vector3(-258f, 0, -272.6f), new Vector3(-247.2f, 0, -267.3f), new Vector3(-238.6f, 0, -270.1f), new Vector3(-251.5f, 0, -270.4f), new Vector3(-229.5f, 0, -272.9f), new Vector3(-215.5f, 0, -271.2f), new Vector3(-203.5f, 0, -270.3f) })
            Puddle(pud, $"Puddle {++k}", new Vector3(p.x, StreetY + 0.012f, p.z), 0.8f + (float)rnd.NextDouble() * 0.9f, rnd, pmat);
    }
}
