using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Dresses Kirkestrand's "Slums West Side" (the Meshy shacks stay as the buildings) with purchased assets:
/// cobbled floor, steampunk pipes on the walls, catwalks / clotheslines / tarps across the street, wall lamps,
/// hanging lanterns, chimneys with steam and Abandoned District clutter.
/// Everything is fitted by raycasting the real Meshy walls in the open Kirkestrand scene, so if the shacks move, rebuild.
/// Output: Assets/Prefabs/Structures/Slums/Slums_WestSide.prefab (world coordinates, root at 0,0,0).
/// "Place In Kirkestrand" puts the prefab in the scene (the Meshy slums stay on).
/// </summary>
public static class SlumsBuilder
{
    public const string Folder = "Assets/Prefabs/Structures/Slums";
    public const string PrefabPath = Folder + "/Slums_WestSide.prefab";
    public const string InstanceName = "Slums West Side Dressing";
    const string CobbleMatPath = Folder + "/M_Slums_Cobble.mat";

    // the walkable areas Kirkestrand already has (RoadBounds "Cortiços"): the street and the yard
    const float StreetX = -405f, StreetSouth = -389f, StreetNorth = -331f, StreetHalf = 3.8f;
    static readonly Rect Yard = Rect.MinMaxRect(-437f, -334f, -391f, -308.5f);
    static readonly Vector3 Gunnar = new Vector3(-430f, 0f, -334f);

    static readonly string[] Clutter = { "PF_TrashBag_TrashBag3", "PF_WaterBarrel_5", "PF_CartonGarbage09_35", "PF_Tire3", "PF_TrashBag_TrashBag2_17", "PF_WaterBarrel1_123", "PF_CartonGarbage07_74", "PF_Brick_2", "PF_CartonGarbage01_62", "PF_Newspaper01_56", "PF_TrashBag_TrashBag2_002_22", "PF_CartonGarbage08_53" };
    static readonly string[] Hanging = { "SM_Cloth_A", "SM_Cloth_B", "SM_Cloth_D", "SM_Cloth_E" };

    [MenuItem("Tools/Kirkestrand/Slums/Build Dressing Prefab")]
    public static void BuildMenu() { Debug.Log("[SlumsBuilder] " + Build()); }

    [MenuItem("Tools/Kirkestrand/Slums/Place Dressing In Kirkestrand")]
    public static void PlaceMenu() { Debug.Log("[SlumsBuilder] " + Place()); }

    class Ctx
    {
        public Scene scene; public GameObject root; public Terrain terrain; public System.Random rnd = new System.Random(1208);
        public List<Transform> meshy = new List<Transform>();
        public Dictionary<string, Transform> groups = new Dictionary<string, Transform>();
        public Dictionary<string, GameObject> cache = new Dictionary<string, GameObject>();
        public System.Text.StringBuilder log = new System.Text.StringBuilder();
        public int lights, spans, pipes, clutter;
        public float R() => (float)rnd.NextDouble();
    }

    // =====================================================================
    public static string Build()
    {
        var kirk = SceneManager.GetSceneByPath("Assets/Scenes/Kirkestrand.unity");
        if (!kirk.isLoaded) return "open Kirkestrand first (the dressing is fitted to its Meshy shacks)";
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Prefabs/Structures", "Slums");
        var c = new Ctx();
        c.terrain = FindTerrain(new Vector3(-414, 0, -350));
        var area = new Bounds(new Vector3(-414, 5, -350), new Vector3(70, 40, 120));
        foreach (var r in kirk.GetRootGameObjects())
            if (r.activeInHierarchy && (r.name == "Slums West Side" || (r.name.StartsWith("Meshy_AI_") && area.Contains(r.transform.position)))) c.meshy.Add(r.transform);
        if (c.meshy.Count == 0) return "no Meshy slums found (switched off?)";
        Physics.SyncTransforms();

        c.scene = EditorSceneManager.NewPreviewScene();
        try
        {
            c.root = new GameObject("Slums_WestSide_Dressing");
            SceneManager.MoveGameObjectToScene(c.root, c.scene);

            Floor(c, "Street", Rect.MinMaxRect(StreetX - StreetHalf - 0.6f, StreetSouth, StreetX + StreetHalf + 0.6f, StreetNorth + 1f));
            Floor(c, "Yard", Rect.MinMaxRect(Yard.xMin - 1f, Yard.yMin - 1f, Yard.xMax, Yard.yMax + 0.5f));

            Spans(c);
            WallPipes(c);
            WallLamps(c);
            WallClutter(c);
            Chimneys(c);
            Statics(c);

            PrefabUtility.SaveAsPrefabAsset(c.root, PrefabPath, out bool ok);
            c.log.Append($"saved {ok}: spans {c.spans}, pipe runs {c.pipes}, lights {c.lights}, clutter {c.clutter}");
        }
        finally { EditorSceneManager.ClosePreviewScene(c.scene); }
        return c.log.ToString();
    }

    // ---------- Meshy raycasts ----------
    static bool IsMeshy(Ctx c, Collider col)
    {
        if (!col || col.isTrigger || col.name.Contains("Lantern")) return false;
        foreach (var m in c.meshy) if (col.transform.IsChildOf(m)) return true;
        return false;
    }

    /// Nearest Meshy wall from p along dir (horizontal), within max metres.
    static bool Wall(Ctx c, Vector3 p, Vector3 dir, float max, out RaycastHit hit)
    {
        hit = default; float best = float.MaxValue; bool any = false;
        foreach (var h in Physics.RaycastAll(p, dir, max, ~0, QueryTriggerInteraction.Ignore))
            if (h.distance < best && IsMeshy(c, h.collider)) { best = h.distance; hit = h; any = true; }
        return any;
    }

    /// Nearest real wall (not a roof or a floor) from (x,z) along dir, trying several heights above the ground.
    static bool WallAny(Ctx c, float x, float z, Vector3 dir, float max, float[] heights, out RaycastHit hit)
    {
        hit = default; bool any = false;
        foreach (var h in heights)
            if (Wall(c, At(c, x, h, z), dir, max, out var w) && Mathf.Abs(w.normal.y) < 0.35f && (!any || w.distance < hit.distance)) { hit = w; any = true; }
        return any;
    }

    static float H(Ctx c, float x, float z) => c.terrain.SampleHeight(new Vector3(x, 0, z)) + c.terrain.transform.position.y;
    static Vector3 At(Ctx c, float x, float h, float z) => new Vector3(x, H(c, x, z) + h, z);

    // ---------- placing ----------
    static Terrain FindTerrain(Vector3 w)
    {
        foreach (var t in Terrain.activeTerrains)
        {
            var p = t.transform.position; var s = t.terrainData.size;
            if (w.x >= p.x && w.x <= p.x + s.x && w.z >= p.z && w.z <= p.z + s.z) return t;
        }
        return Terrain.activeTerrain;
    }

    static GameObject P(Ctx c, string name)
    {
        if (c.cache.TryGetValue(name, out var g)) return g;
        GameObject r = null;
        foreach (var guid in AssetDatabase.FindAssets(name + " t:Prefab"))
        {
            var p = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(p) == name && !p.Contains("eshy") && !p.StartsWith(Folder)) { r = AssetDatabase.LoadAssetAtPath<GameObject>(p); break; }
        }
        if (!r) c.log.Append("MISSING prefab " + name + "\n");
        c.cache[name] = r; return r;
    }

    static Transform G(Ctx c, string path)
    {
        if (c.groups.TryGetValue(path, out var t)) return t;
        Transform parent = c.root.transform; string acc = "";
        foreach (var part in path.Split('/'))
        {
            acc = acc.Length == 0 ? part : acc + "/" + part;
            if (!c.groups.TryGetValue(acc, out var child)) { child = new GameObject(part).transform; child.SetParent(parent, false); c.groups[acc] = child; }
            parent = child;
        }
        return parent;
    }

    static Bounds BB(GameObject g)
    {
        var b = new Bounds(g.transform.position, Vector3.zero); bool first = true;
        foreach (var r in g.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
        }
        return b;
    }

    static GameObject Spawn(Ctx c, string name, string group, Quaternion rot, Vector3 scale)
    {
        var pf = P(c, name); if (!pf) return null;
        var g = (GameObject)PrefabUtility.InstantiatePrefab(pf, c.scene);
        g.transform.SetParent(G(c, group), false);
        g.transform.SetPositionAndRotation(Vector3.zero, rot);
        g.transform.localScale = scale;
        return g;
    }

    /// Moves g so the bounds point at anchor (-1 min, 0 centre, +1 max per axis) lands on target (world).
    static void Anchor(GameObject g, Vector3 target, Vector3 anchor)
    {
        var b = BB(g);
        var a = new Vector3(Mathf.Lerp(b.min.x, b.max.x, (anchor.x + 1) / 2), Mathf.Lerp(b.min.y, b.max.y, (anchor.y + 1) / 2), Mathf.Lerp(b.min.z, b.max.z, (anchor.z + 1) / 2));
        g.transform.position += target - a;
    }

    static GameObject Put(Ctx c, string name, string group, Vector3 target, Vector3 euler, Vector3 anchor, float scale = 1f)
    {
        var g = Spawn(c, name, group, Quaternion.Euler(euler), Vector3.one * scale); if (!g) return null;
        Anchor(g, target, anchor); return g;
    }

    /// Puts g flat against a wall: its back (the bounds side facing into the wall) touches the wall point, bottom at height bottomY.
    static void OnWall(GameObject g, Vector3 point, Vector3 normal, float bottomY)
    {
        var b = BB(g);
        float ext = Mathf.Abs(normal.x) * b.extents.x + Mathf.Abs(normal.z) * b.extents.z;
        var want = point + normal * (ext + 0.02f);
        g.transform.position += new Vector3(want.x - b.center.x, bottomY - b.min.y, want.z - b.center.z);
    }

    static void AddLight(Ctx c, GameObject parent, Vector3 worldPos, float range, float intensity)
    {
        var lg = new GameObject("Glow"); lg.transform.SetParent(parent.transform, true); lg.transform.position = worldPos;
        var L = lg.AddComponent<Light>(); L.type = LightType.Point; L.color = new Color(1f, 0.6f, 0.28f);
        L.range = range; L.intensity = intensity; L.shadows = LightShadows.None;
        c.lights++;
    }

    static float Yaw(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;   // yaw that turns +Z onto v

    // ---------- floor ----------
    static Material CobbleMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(CobbleMatPath);
        if (m) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "M_Slums_Cobble" };
        const string tex = "Assets/LeartesStudios/MedievalLakesideTown/HDRP/Art/Textures/";
        var b = AssetDatabase.LoadAssetAtPath<Texture2D>(tex + "T_CobbleStone_01B_B.PNG");
        var n = AssetDatabase.LoadAssetAtPath<Texture2D>(tex + "T_CobbleStone_01B_N.PNG");
        if (b) m.SetTexture("_BaseMap", b);
        m.SetColor("_BaseColor", new Color(0.72f, 0.68f, 0.64f));
        if (n) { m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP"); }
        m.SetFloat("_Smoothness", 0.32f);
        m.enableInstancing = true;
        AssetDatabase.CreateAsset(m, CobbleMatPath);
        return m;
    }

    static void Floor(Ctx c, string name, Rect r)
    {
        int nx = Mathf.CeilToInt(r.width), nz = Mathf.CeilToInt(r.height);
        var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
        for (int iz = 0; iz <= nz; iz++)
            for (int ix = 0; ix <= nx; ix++)
            {
                float x = r.xMin + ix * r.width / nx, z = r.yMin + iz * r.height / nz;
                verts.Add(new Vector3(x, H(c, x, z) + 0.04f, z)); uvs.Add(new Vector2(x / 2.2f, z / 2.2f));
            }
        for (int iz = 0; iz < nz; iz++)
            for (int ix = 0; ix < nx; ix++) { int a = iz * (nx + 1) + ix; tris.AddRange(new[] { a, a + nx + 1, a + 1, a + 1, a + nx + 1, a + nx + 2 }); }
        string mp = Folder + "/Slums_Floor_" + name + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(mp);
        bool create = !mesh; if (create) mesh = new Mesh();
        mesh.Clear(); mesh.name = "Slums_Floor_" + name;
        mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
        if (create) AssetDatabase.CreateAsset(mesh, mp); else EditorUtility.SetDirty(mesh);
        var go = new GameObject("CobbleFloor_" + name); go.transform.SetParent(G(c, "Floor"), false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = CobbleMaterial();
        // no collider: the terrain stays the ground, the cobbles sit 4 cm above it
    }

    // ---------- across the street: catwalks, clotheslines, tarps ----------
    static void Spans(Ctx c)
    {
        int kind = 0; float last = -9999f;
        var hs = new[] { 4.6f, 5.2f, 5.8f, 6.4f };
        for (float z = StreetSouth + 2f; z < StreetNorth - 1f; z += 1f)
        {
            if (z - last < 4.5f) continue;
            if (!WallAny(c, StreetX, z, Vector3.left, 9f, hs, out var L) || !WallAny(c, StreetX, z, Vector3.right, 9f, hs, out var R)) continue;
            float x0 = L.point.x - 0.35f, x1 = R.point.x + 0.35f, w = x1 - x0;   // ends tucked into the walls
            if (w < 4f || w > 12f) continue;
            float y = Mathf.Min(L.point.y, R.point.y);
            string grp = "Street/Spans/" + z.ToString("F0");
            switch (kind % 3)
            {
                case 0: Catwalk(c, grp, x0, x1, y, z); break;
                case 1: Clothesline(c, grp, x0, x1, y + 0.6f, z); break;
                case 2:
                    var t = Spawn(c, "SM_Cloth_C", grp, Quaternion.Euler(c.R() < 0.5f ? 78f : -75f, 0, 0), Vector3.one * 3f);
                    if (t) { var tb = BB(t); t.transform.localScale = new Vector3(3f * w / Mathf.Max(0.1f, tb.size.x), 3f, 3f); Anchor(t, new Vector3((x0 + x1) * 0.5f, y - 0.3f, z), Vector3.zero); }
                    break;
            }
            kind++; c.spans++; last = z;
        }
    }

    static void Catwalk(Ctx c, string grp, float x0, float x1, float y, float z)
    {
        float w = x1 - x0; int n = Mathf.CeilToInt(w / 2.3f);
        for (int k = 0; k < n; k++)
        {
            var p = Spawn(c, "SM_Wood_Planks_01_SetA", grp, Quaternion.Euler(0, 0, 90), Vector3.one);
            if (p) Anchor(p, new Vector3(x0 + k * (w / n), y, z), new Vector3(-1, -1, 0));
        }
        foreach (var sz in new[] { -1.15f, 1.15f })
            for (float x = x0 + 1f; x < x1 - 0.8f; x += 2.2f)
            {
                var r = Spawn(c, "SM_Scaffolding_Railing_200m", grp, Quaternion.Euler(0, 90, 0), Vector3.one * 1.1f);
                if (r) Anchor(r, new Vector3(x + 1f, y + 0.2f, z + sz), new Vector3(0, -1, 0));
            }
        var lan = Put(c, "SM_Lantern01", grp, new Vector3((x0 + x1) * 0.5f, y - 1.2f, z), Vector3.zero, new Vector3(0, -1, 0), 0.8f);
        if (lan) AddLight(c, lan, BB(lan).center, 7f, 3f);
    }

    static void Clothesline(Ctx c, string grp, float x0, float x1, float y, float z)
    {
        var rope = Spawn(c, "SM_ClothesRope", grp, Quaternion.identity, Vector3.one);
        if (!rope) return;
        float len = BB(rope).size.x; rope.transform.localScale = new Vector3((x1 - x0) / Mathf.Max(0.1f, len), 1f, 1f);
        Anchor(rope, new Vector3((x0 + x1) * 0.5f, y, z), new Vector3(0, 1, 0));
        float sag = BB(rope).min.y;
        for (float x = x0 + 0.9f; x < x1 - 0.7f; x += 1.1f + c.R() * 0.5f)
        {
            if (c.R() < 0.2f) continue;
            float t = (x - x0) / (x1 - x0), yy = Mathf.Lerp(y, sag + 0.05f, 1f - Mathf.Abs(t - 0.5f) * 2f);
            Put(c, Hanging[c.rnd.Next(Hanging.Length)], grp, new Vector3(x, yy, z), new Vector3(0, c.R() * 20f - 10f, 0), new Vector3(0, 1, 0));
        }
    }

    // ---------- on the walls ----------
    struct Sample { public Vector3 p, n; }

    /// Wall samples along the street on one side (dir), every step metres, at height h.
    static List<Sample> SideSamples(Ctx c, Vector3 dir, float h, float step)
    {
        var list = new List<Sample>();
        for (float z = StreetSouth; z < StreetNorth; z += step)
            if (WallAny(c, StreetX, z, dir, 7f, new[] { h - 0.4f, h, h + 0.4f }, out var hit))
                list.Add(new Sample { p = hit.point, n = new Vector3(hit.normal.x, 0, hit.normal.z).normalized });
            else list.Add(new Sample { p = new Vector3(float.NaN, 0, z) });
        return list;
    }

    static void WallPipes(Ctx c)
    {
        foreach (var dir in new[] { Vector3.left, Vector3.right })
        {
            float h = dir.x < 0 ? 3.6f : 4.6f;
            var s = SideSamples(c, dir, h, 1f);
            int i = 0;
            while (i < s.Count)
            {
                if (float.IsNaN(s[i].p.x) || Mathf.Abs(s[i].n.x) < 0.9f) { i++; continue; }
                int j = i;   // run while the wall stays flat and facing the street
                while (j + 1 < s.Count && !float.IsNaN(s[j + 1].p.x) && Mathf.Abs(s[j + 1].p.x - s[i].p.x) < 0.25f && Mathf.Abs(s[j + 1].n.x) > 0.9f) j++;
                float z0 = s[i].p.z, z1 = s[j].p.z, x = s[i].p.x;
                if (z1 - z0 >= 3f)
                {
                    for (float z = z0; z < z1 - 1.5f; z += 3.9f)
                    {
                        var p = Spawn(c, "SM_Pipe_Big_01", "Street/Pipes", Quaternion.Euler(0, 90, 0), Vector3.one * 0.55f);
                        if (!p) break;
                        OnWall(p, new Vector3(x, 0, z), s[i].n, H(c, x, z) + h);
                        var b = BB(p); p.transform.position += new Vector3(0, 0, z - b.min.z);
                        if (BB(p).max.z > z1 + 0.5f) { Object.DestroyImmediate(p); break; }
                    }
                    c.pipes++;
                }
                i = j + 1;
            }
        }
    }

    static void WallLamps(Ctx c)
    {
        // street: every ~6.5 m, alternating sides
        int side = 0;
        for (float z = StreetSouth + 2f; z < StreetNorth; z += 6.5f, side++)
        {
            var dir = side % 2 == 0 ? Vector3.left : Vector3.right;
            var hs = new[] { 2.2f, 2.6f, 3.0f, 3.4f };
            bool ok = WallAny(c, StreetX, z, dir, 8f, hs, out var hit) && Mathf.Abs(hit.point.x - StreetX) > 2.8f;
            if (!ok) ok = WallAny(c, StreetX, z, -dir, 8f, hs, out hit) && Mathf.Abs(hit.point.x - StreetX) > 2.8f;
            if (ok) Lamp(c, "Street/Lamps", hit);
        }
        // yard: look outwards from a few points and light the walls found
        var seeds = new[] { new Vector3(-420f, 0, -318f), new Vector3(-405f, 0, -320f), new Vector3(-428f, 0, -326f) };
        var used = new List<Vector3>();
        foreach (var sd in seeds)
            for (int a = 0; a < 8; a++)
            {
                var d = Quaternion.Euler(0, a * 45f + 22.5f, 0) * Vector3.forward;
                if (!Wall(c, At(c, sd.x, 2.6f, sd.z), d, 16f, out var hit) || Mathf.Abs(hit.normal.y) > 0.35f) continue;
                if (used.Exists(u => (u - hit.point).sqrMagnitude < 36f)) continue;
                if (Vector2.Distance(new Vector2(hit.point.x, hit.point.z), new Vector2(Gunnar.x, Gunnar.z)) < 2.5f) continue;
                used.Add(hit.point); Lamp(c, "Yard/Lamps", hit);
            }
    }

    static void Lamp(Ctx c, string grp, RaycastHit hit)
    {
        var n = new Vector3(hit.normal.x, 0, hit.normal.z).normalized; if (n == Vector3.zero) return;
        // SM_DM_StreetLamp_01's arm points along +X at yaw 0
        var g = Spawn(c, "SM_DM_StreetLamp_01", grp, Quaternion.Euler(0, Yaw(n) - 90f, 0), Vector3.one);
        if (!g) return;
        OnWall(g, hit.point, n, hit.point.y - 0.4f);
        var b = BB(g);
        float reach = Mathf.Abs(n.x) * b.size.x + Mathf.Abs(n.z) * b.size.z;
        AddLight(c, g, new Vector3(hit.point.x, b.max.y - 0.6f, hit.point.z) + n * Mathf.Max(0.3f, reach - 0.5f), 8f, 3.5f);
    }

    static void WallClutter(Ctx c)
    {
        int ci = c.rnd.Next(Clutter.Length);
        var pts = new List<(Vector3 o, Vector3 d)>();
        for (float z = StreetSouth + 1f; z < StreetNorth; z += 1.6f + c.R() * 1.6f) pts.Add((new Vector3(StreetX, 0, z), c.R() < 0.5f ? Vector3.left : Vector3.right));
        for (float x = Yard.xMin + 2f; x < Yard.xMax - 1f; x += 2.2f + c.R() * 2f) pts.Add((new Vector3(x, 0, Yard.center.y), Vector3.forward));
        foreach (var (o, d) in pts)
        {
            if (!Wall(c, At(c, o.x, 0.5f, o.z), d, 14f, out var hit)) continue;
            var n = new Vector3(hit.normal.x, 0, hit.normal.z).normalized;
            var p = hit.point + n * (0.55f + c.R() * 0.3f);
            if (Vector3.Distance(new Vector3(p.x, 0, p.z), Gunnar) < 3f) continue;
            // keep away from the props and NPCs already there
            bool busy = false;
            foreach (var col in Physics.OverlapSphere(new Vector3(p.x, H(c, p.x, p.z) + 0.6f, p.z), 0.9f, ~0, QueryTriggerInteraction.Ignore))
                if (!IsMeshy(c, col) && !(col is TerrainCollider)) { busy = true; break; }
            if (busy) continue;
            var g = Put(c, Clutter[ci++ % Clutter.Length], d == Vector3.forward ? "Yard/Clutter" : "Street/Clutter", new Vector3(p.x, H(c, p.x, p.z) + 0.03f, p.z), new Vector3(0, c.R() * 360f, 0), new Vector3(0, -1, 0));
            AddBoxCollider(g); c.clutter++;
        }
    }

    // ---------- roofs ----------
    static void Chimneys(Ctx c)
    {
        int steam = 0;
        foreach (var m in c.meshy)
            foreach (var mr in m.GetComponentsInChildren<MeshRenderer>())
            {
                var b = mr.bounds;
                if (b.size.y < 5f || b.size.x < 5f || mr.name.Contains("Lantern") || mr.name.Contains("Stairwell") || mr.name.Contains("Riveted") || c.R() > 0.45f) continue;
                var top = new Vector3(b.center.x + (c.R() - 0.5f) * b.size.x * 0.3f, b.max.y + 2f, b.center.z + (c.R() - 0.5f) * b.size.z * 0.3f);
                RaycastHit roof = default; bool ok = false;
                foreach (var h in Physics.RaycastAll(top, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore))
                    if (h.collider.transform.IsChildOf(mr.transform)) { if (!ok || h.distance < roof.distance) { roof = h; ok = true; } }
                if (!ok) continue;
                var ch = Put(c, "SM_Chimney", "Roofs", roof.point + Vector3.down * 0.4f, Vector3.zero, new Vector3(0, -1, 0), 0.6f);
                if (ch && steam < 5 && c.R() < 0.7f) { var cb = BB(ch); Put(c, "PF_Steam", "Roofs", new Vector3(cb.center.x, cb.max.y, cb.center.z), Vector3.zero, Vector3.zero, 0.7f); steam++; }
            }
    }

    // ---------- finishing ----------
    static void AddBoxCollider(GameObject g)
    {
        if (!g || g.GetComponentInChildren<Collider>()) return;
        var b = BB(g); if (b.size.y < 0.35f) return;   // flat litter stays walk-over
        bool first = true; Bounds lb = default;
        foreach (var f in g.GetComponentsInChildren<MeshFilter>())
        {
            if (!f.sharedMesh) continue; var mb = f.sharedMesh.bounds; var m = g.transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                var p = m.MultiplyPoint3x4(new Vector3(i % 2 == 0 ? mb.min.x : mb.max.x, (i / 2) % 2 == 0 ? mb.min.y : mb.max.y, i / 4 == 0 ? mb.min.z : mb.max.z));
                if (first) { lb = new Bounds(p, Vector3.zero); first = false; } else lb.Encapsulate(p);
            }
        }
        if (first) return;
        var bc = g.AddComponent<BoxCollider>(); bc.center = lb.center; bc.size = lb.size;
    }

    static void Statics(Ctx c)
    {
        var flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;
        foreach (var t in c.root.GetComponentsInChildren<Transform>(true))
            if (!t.GetComponentInParent<ParticleSystem>() && !t.GetComponent<Light>()) GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);
    }

    // =====================================================================
    /// Puts the dressing prefab in the open Kirkestrand scene (once) and saves the scene. The Meshy slums stay on.
    public static string Place()
    {
        var scene = SceneManager.GetSceneByPath("Assets/Scenes/Kirkestrand.unity");
        if (!scene.isLoaded) return "open Kirkestrand first";
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (!pf) return "build the prefab first";
        foreach (var r in scene.GetRootGameObjects()) if (r.name == InstanceName) return "already placed (rebuilding the prefab updates it)";
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf, scene);
        inst.name = InstanceName; inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        Undo.RegisterCreatedObjectUndo(inst, "Place slums dressing");
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return "placed and saved";
    }
}
