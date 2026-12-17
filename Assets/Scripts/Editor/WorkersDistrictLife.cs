// Workers District phase 3 (needs phases 1 + 2 placed in the open Kirkestrand: it reads their houses).
// 1) the Meshy yard walls (WorkersDistrictWall1/2/3/6) rebuilt in the kit's stone, piece by piece on the same line;
//    pieces standing against a house front (in front of doors) are left out, so every door opens onto the street or quay.
// 2) the life pass, made from single meshes of several kits (never their ready-made scenes):
//    door lamps with warm light, door-side clutter, facade gas pipes with steam leaks, chimneys with smoke,
//    clotheslines and a steam-pipe bridge across the canal, a water-driven gear mill at the smithy, a small market on the
//    lower street and a low mist over the canal.
// Build3() writes WorkersDistrict_WallsLife.prefab; Place3() puts it in Kirkestrand and switches the Meshy walls OFF
// (never deletes; the list of what it switched off is kept next to the prefab so Revert3() can bring exactly those back).
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class WorkersDistrictBuilder
{
    public const string InstanceName3 = "Workers District Walls & Life (Kitbash)";
    const string PrefabPath3 = OutFolder + "/WorkersDistrict_WallsLife.prefab";
    const string SwitchedOffList = OutFolder + "/WorkersDistrict_WallsSwitchedOff.txt";
    const string AnimFolder = OutFolder + "/Anim";
    static readonly string[] WallRoots = { "WorkersDistrictWall1", "WorkersDistrictWall2", "WorkersDistrictWall3", "WorkersDistrictWall6" };
    static readonly string[] PropFolders =
    {
        "Assets/LeartesStudios/DemonicVillage/Art", "Assets/LeartesStudios/Art/Prefabs",
        "Assets/LeartesStudios/AbondonedDistrict/Prefabs", "Assets/LeartesStudios/MedievalLakesideTown", "Assets/LeartesStudios/Abandoned Village/Art/Prefabs",
    };
    const string SteamMatPath = "Assets/Prefabs/Structures/SlumsAD/Materials/M_SlumsAD_Steam.mat";
    const string MistMatPath = "Assets/Prefabs/Structures/SlumsAD/Materials/M_SlumsAD_Mist.mat";
    static readonly string[] DoorClutter = { "SM_barrel", "SM_barrel", "SM_pot01", "SM_basket01", "SM_Logs", "PF_WaterBarrel_5", "SM_Box01" };
    static readonly string[] Laundry = { "SM_Cloth_A", "SM_Cloth_B", "SM_Cloth_E", "SM_Cloth_A" };

    [MenuItem("Tools/Kirkestrand/Workers District/Phase 3 - Build Walls & Life Prefab")]
    public static void Build3Menu() { Debug.Log("[WorkersDistrictBuilder] " + Build3()); }

    [MenuItem("Tools/Kirkestrand/Workers District/Phase 3 - Place Walls & Life In Kirkestrand")]
    public static void Place3Menu() { Debug.Log("[WorkersDistrictBuilder] " + Place3()); }

    [MenuItem("Tools/Kirkestrand/Workers District/Phase 3 - Show Meshy Walls Again (Undo Swap)")]
    public static void Revert3Menu() { Debug.Log("[WorkersDistrictBuilder] " + Revert3()); }

    class House
    {
        public string name; public Transform t; public float w, d, roofY; public int floors; public bool hasDoor; public Vector3 door;
        public Vector3 X => t.right; public Vector3 Out => -t.forward; public float W => w * S; public float Floor => t.position.y;
        public Vector3 P(float lx, float ly, float lz) => t.TransformPoint(new Vector3(lx, ly, lz));
        public bool Chapel => name.StartsWith("Chapel");
    }

    class Life
    {
        public Transform root; public System.Random rnd = new System.Random(1911);
        public float R() => (float)rnd.NextDouble();
        public List<House> houses = new List<House>();
        public List<Vector3> keep = new List<Vector3>();
        public List<(Vector3 p, float r)> used = new List<(Vector3, float)>();
        public Dictionary<string, Transform> groups = new Dictionary<string, Transform>();
        public HashSet<Transform> mine = new HashSet<Transform>();
        public int walls, wallsSkipped, lamps, props, pipes, chimneys, lines, steam, bridges;
        public System.Text.StringBuilder log = new System.Text.StringBuilder();
    }

    // ------------------------------------------------------------------ build
    public static string Build3()
    {
        var scene = EditorSceneManager.GetSceneByName("Kirkestrand");
        if (!scene.isLoaded) return "Kirkestrand is not open";
        var terrain = Terrain.activeTerrain;
        EnsureFolder(OutFolder); EnsureFolder(MatFolder); EnsureFolder(AnimFolder);
        _mods = null; _mats = new Dictionary<Material, Material>(); _litGlass = null; _props = new Dictionary<string, GameObject>();
        var c = new Life();
        if (!ReadHouses(c, scene)) return "place phases 1 and 2 first (their houses are read from the scene)";
        ReadKeepClear(c, scene);
        // the copy placed earlier is hidden while building, so the checks only see the rest of the scene
        var placed = scene.GetRootGameObjects().Where(r => r.name == InstanceName3 && r.activeSelf).ToList();
        foreach (var r in placed) r.SetActive(false);
        var root = new GameObject(InstanceName3 + " (building)");
        c.root = root.transform;
        try
        {
            Walls(c, scene, terrain);
            DoorLife(c, terrain);
            FacadePipes(c, terrain);
            Chimneys(c);
            SteamMains(c);
            AcrossTheWater(c);
            Mill(c, terrain);
            Market(c, terrain);
            CanalMist(c, terrain);
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                t.gameObject.isStatic = !(t.GetComponent<Animator>() || t.GetComponentInParent<Animator>() || t.GetComponent<ParticleSystem>() || t.GetComponent<Light>());
            root.name = InstanceName3;
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath3, out bool ok);
            if (!ok) return "save failed";
        }
        finally { Object.DestroyImmediate(root); foreach (var r in placed) r.SetActive(true); }
        AssetDatabase.SaveAssets();
        return $"built {PrefabPath3}: wall runs {c.walls} (Meshy pieces left out at house fronts: {c.wallsSkipped}), lamps {c.lamps}, props {c.props}, " +
               $"pipe runs {c.pipes}, chimneys {c.chimneys}, steam {c.steam}, clotheslines {c.lines}, pipe bridges {c.bridges}\n{c.log}";
    }

    static bool ReadHouses(Life c, UnityEngine.SceneManagement.Scene scene)
    {
        foreach (var r in scene.GetRootGameObjects())
        {
            if (r.name != InstanceName && r.name != InstanceName2) continue;
            foreach (Transform t in r.transform)
            {
                var bc = t.GetComponent<BoxCollider>(); if (!bc || t.name == "Chapel") continue;   // the chapel is built in its own frame
                var h = new House { name = t.name, t = t, w = bc.size.x, d = bc.size.z };
                foreach (Transform p in t)
                {
                    if (p.name.StartsWith("SM_RoofClean02")) h.roofY = Mathf.Max(h.roofY, p.localPosition.y);
                    if (p.name.StartsWith("SM_Door01")) { h.hasDoor = true; h.door = t.TransformPoint(new Vector3(p.localPosition.x + 0.53f, 0, 0)); }
                }
                h.floors = Mathf.RoundToInt(h.roofY / 3f);
                c.houses.Add(h);
            }
        }
        return c.houses.Count > 0;
    }

    // NPCs, quest objects, doors to other scenes, camera zones: nothing is put on top of them
    static void ReadKeepClear(Life c, UnityEngine.SceneManagement.Scene scene)
    {
        var area = new Rect(-350f, -450f, 130f, 140f);
        foreach (var r in scene.GetRootGameObjects())
        {
            if (r.name.Contains("(Kitbash)")) continue;
            bool all = r.name == "QuestWorld" || r.name.StartsWith("NPC") || r.name.Contains("Quest");
            foreach (var t in r.GetComponentsInChildren<Transform>(true))
            {
                var p = t.position; if (!area.Contains(new Vector2(p.x, p.z))) continue;
                bool hit = all || t.name.Contains("Door_To") || t.name.Contains("Camera") || t.name.Contains("Lamp") || t.name.Contains("NPC")
                           || t.GetComponent<Animator>() || IsTrigger(t);
                if (hit) c.keep.Add(p);
            }
        }
    }

    // ------------------------------------------------------------------ 1) walls
    static void Walls(Life c, UnityEngine.SceneManagement.Scene scene, Terrain terrain)
    {
        // pieces already switched off by an earlier Place3 are still read (they are the source of the layout)
        var listed = System.IO.File.Exists(SwitchedOffList) ? new HashSet<string>(System.IO.File.ReadAllLines(SwitchedOffList)) : new HashSet<string>();
        foreach (var r in scene.GetRootGameObjects())
        {
            if (!WallRoots.Contains(r.name)) continue;
            foreach (Transform piece in r.transform)
            {
                if (!piece.gameObject.activeSelf && !listed.Contains(r.name + "/" + piece.name)) continue;
                var mf = piece.GetComponentInChildren<MeshFilter>(true); if (!mf || !mf.sharedMesh) continue;
                // the piece's footprint: the yaw whose across-extent is smallest gives its run direction
                var b = mf.sharedMesh.bounds; var m = mf.transform.localToWorldMatrix;
                var pts = new List<Vector3>();
                for (int i = 0; i < 8; i++)
                    pts.Add(m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
                float bestA = 0, bestW = float.MaxValue;
                for (int a = 0; a < 180; a++)
                {
                    var dir = Quaternion.Euler(0, a, 0) * Vector3.forward; var n = Vector3.Cross(Vector3.up, dir);
                    float lo = pts.Min(p => Vector3.Dot(p, n)), hi = pts.Max(p => Vector3.Dot(p, n));
                    if (hi - lo < bestW) { bestW = hi - lo; bestA = a; }
                }
                var D = Quaternion.Euler(0, bestA, 0) * Vector3.forward; var N = Vector3.Cross(Vector3.up, D);
                float a0 = pts.Min(p => Vector3.Dot(p, D)), a1 = pts.Max(p => Vector3.Dot(p, D));
                float nMid = (pts.Min(p => Vector3.Dot(p, N)) + pts.Max(p => Vector3.Dot(p, N))) * 0.5f;
                Vector3 A = D * a0 + N * nMid, B = D * a1 + N * nMid; A.y = B.y = 0;
                var mid = (A + B) * 0.5f;
                if (NearHouseFront(c, mid) || NearHouseFront(c, A + D * 0.6f) || NearHouseFront(c, B - D * 0.6f)) { c.wallsSkipped++; continue; }
                float top = pts.Max(p => p.y);
                float bottom = Mathf.Min(Ground(terrain, A), Ground(terrain, B), Ground(terrain, mid)) - 0.25f;
                StoneRun(c, A, B, bottom, Mathf.Clamp(top - bottom, 1.2f, 4.5f));
            }
        }
    }

    // in the 2.8 m strip in front of a facade (where the door opens); walls beside / behind houses stay (they close the district)
    static bool NearHouseFront(Life c, Vector3 p)
    {
        foreach (var h in c.houses)
        {
            var lp = h.t.InverseTransformPoint(new Vector3(p.x, h.Floor, p.z));
            float m = 0.5f / S;
            if (lp.x > -m && lp.x < h.w + m && lp.z > -2.8f / S && lp.z < 0.6f / S) return true;
        }
        return false;
    }

    // stone courses on the Meshy wall's line: SM_StoneWall is 2 m long on its Z (pivot at one end), 1.01 m tall
    static void StoneRun(Life c, Vector3 A, Vector3 B, float bottom, float height)
    {
        var dir = (B - A); float L = dir.magnitude; if (L < 0.5f) return; dir /= L;
        var run = new GameObject("Wall Run"); run.transform.SetParent(Group(c, "Walls"), false);
        run.transform.SetPositionAndRotation(new Vector3(A.x, bottom, A.z), Quaternion.LookRotation(dir));
        // 3 m long, ~2 m tall courses: half the pieces of the kit size, the stone still reads right at that stretch
        int n = Mathf.Max(1, Mathf.CeilToInt(L / 3f - 0.01f)); float len = L / n;
        int rows = Mathf.Max(1, Mathf.RoundToInt(height / 2.1f)); float rowH = height / rows;
        for (int r = 0; r < rows; r++)
            for (int k = 0; k < n; k++)
                Piece(run.transform, "SM_StoneWall", new Vector3(0, rowH * r, len * k), 0f, new Vector3(1.3f, rowH / 1.01f, len / 2f));
        var bc = run.AddComponent<BoxCollider>();
        bc.center = new Vector3(0, height * 0.5f, L * 0.5f); bc.size = new Vector3(0.62f, height, L);
        c.walls++;
    }

    // ------------------------------------------------------------------ 2) doors: lamps and clutter
    static void DoorLife(Life c, Terrain terrain)
    {
        int lights = 0;
        foreach (var h in c.houses)
        {
            if (!h.hasDoor) continue;
            Vector3 X = h.X, O = h.Out, d = h.door;
            float wall = 0.17f * S + 0.02f;
            int side = c.R() < 0.5f ? 1 : -1;
            // the chapel already has a quest lantern at its door
            if (!h.Chapel && (c.R() < 0.72f || h.name.Contains("War Room")) && lights < 15)
            {
                var g = Spawn(c, "SM_DM_StreetLamp_01", "Doors/Lamps");
                if (g)
                {
                    g.transform.rotation = Quaternion.Euler(0, Yaw(O) - 90f, 0);
                    var at = d + X * (side * 1.2f) + O * wall;
                    OnWall(g, at, O, h.Floor + 1.75f);
                    var bb = BB(g);
                    float reach = Mathf.Abs(O.x) * bb.size.x + Mathf.Abs(O.z) * bb.size.z;
                    AddLight(g, new Vector3(at.x, bb.max.y - 0.55f, at.z) + O * Mathf.Max(0.3f, reach - 0.45f), 9f, 3.2f);
                    lights++; c.lamps++;
                }
            }
            // a few things leaning on the wall on the other side of the door
            int count = h.Chapel ? 0 : 1 + c.rnd.Next(3);
            float off = 1.35f;
            for (int i = 0; i < count && off < h.W * 0.5f - 0.3f; i++)
            {
                var name = DoorClutter[c.rnd.Next(DoorClutter.Length)];
                var g = Spawn(c, name, "Doors/Clutter"); if (!g) continue;
                g.transform.rotation = Quaternion.Euler(0, c.R() * 360f, 0);
                var bb = BB(g); float r = Mathf.Max(bb.extents.x, bb.extents.z);
                var p = d + X * (-side * (off + r)) + O * (wall + r + 0.04f);
                p.y = FloorAt(c, p, h.Floor);
                if (!Free(c, p, r)) { Object.DestroyImmediate(g); off += 0.4f; continue; }
                Sit(g, p); Solid(g); c.used.Add((p, r)); c.props++;
                off += 2f * r + 0.1f;
            }
        }
    }

    // ------------------------------------------------------------------ 3) facade gas pipes with steam leaks
    static void FacadePipes(Life c, Terrain terrain)
    {
        foreach (var h in c.houses)
        {
            if (h.Chapel || c.R() > 0.7f) continue;
            float y = h.Floor + 2.45f, off = 0.17f * S + 0.18f;
            var a = h.P(0.12f, 0, 0) + h.Out * off; var b = h.P(h.w - 0.12f, 0, 0) + h.Out * off;
            a.y = b.y = y;
            PipeLine(c, "SM_Pipe_Medium_01_200m", 2f, 0.62f, a, b, "Pipes");
            var e = c.R() < 0.5f ? a : b;
            float g = FloorAt(c, e, h.Floor);
            PipeLine(c, "SM_Pipe_Medium_01_200m", 2f, 0.62f, new Vector3(e.x, g + 0.02f, e.z), e, "Pipes");
            var valve = Spawn(c, "SM_Pipe_Small_Valve_01", "Pipes");
            if (valve) { valve.transform.rotation = Quaternion.LookRotation(h.Out); Sit(valve, new Vector3(e.x, g + 1.25f, e.z) + h.Out * 0.12f); }
            if (c.R() < 0.5f)
            {
                var meter = Spawn(c, "SM_Pipe_Small_Meter", "Pipes");
                if (meter) { meter.transform.rotation = Quaternion.LookRotation(h.Out); meter.transform.localScale = Vector3.one * 2f; meter.transform.position = Vector3.Lerp(a, b, 0.3f + c.R() * 0.4f) + h.Out * 0.2f; }
            }
            if (c.R() < 0.35f) Steam(c, new Vector3(e.x, g + 0.25f, e.z) + h.Out * 0.1f, 0.4f, "Pipes");
            c.pipes++;
        }
    }

    // a straight pipe from p0 to p1 out of a kit piece that is 'len' long on its -X (pivot at the +X end)
    static void PipeLine(Life c, string piece, float len, float scale, Vector3 p0, Vector3 p1, string group)
    {
        var v = p1 - p0; float L = v.magnitude; if (L < 0.2f) return; var dir = v / L;
        int n = Mathf.Max(1, Mathf.RoundToInt(L / (len * scale)));
        float sx = L / (n * len);
        var rot = Quaternion.FromToRotation(Vector3.right, dir);
        for (int k = 0; k < n; k++)
        {
            var g = Spawn(c, piece, group); if (!g) return;
            g.transform.rotation = rot; g.transform.localScale = new Vector3(sx, scale, scale);
            g.transform.position = p0 + dir * (len * sx * (k + 1));
        }
    }

    // ------------------------------------------------------------------ 4) chimneys
    static void Chimneys(Life c)
    {
        foreach (var h in c.houses)
        {
            if (h.Chapel || c.R() > 0.5f) continue;
            var g = Spawn(c, "SM_Chimney_02", "Roofs"); if (!g) continue;
            g.transform.localScale = Vector3.one * 0.7f;
            Sit(g, h.P(h.w * 0.5f, h.roofY + 3.56f - 0.9f, h.d * (0.25f + c.R() * 0.5f)));
            var bb = BB(g);
            if (c.R() < 0.75f) Steam(c, new Vector3(bb.center.x, bb.max.y, bb.center.z), 0.8f, "Roofs");
            c.chimneys++;
        }
    }

    // ------------------------------------------------------------------ 5) across the canal / the lower street
    static void AcrossTheWater(Life c)
    {
        var done = new HashSet<string>();
        foreach (var h in c.houses.OrderBy(_ => c.R()))
        {
            if (h.Chapel || c.lines >= 7) continue;
            float along = h.W * (0.3f + c.R() * 0.4f);
            var p = h.P(along / S, 0, 0); p.y = h.Floor + 4.9f;
            var o = p + h.Out * 0.35f;
            if (!Physics.Raycast(o, h.Out, out var hit, 18f, ~0, QueryTriggerInteraction.Ignore)) continue;
            var other = c.houses.FirstOrDefault(x => x.t == hit.collider.transform);
            if (other == null || other == h || other.Chapel) continue;
            string key = string.Compare(h.name, other.name) < 0 ? h.name + other.name : other.name + h.name;
            if (done.Contains(key) || hit.distance < 4f) continue;
            if (Vector3.Dot(other.Out, h.Out) > -0.8f) continue;   // facing each other
            done.Add(key);
            Line(c, o - h.Out * 0.15f, hit.point - h.Out * 0.2f);
            c.lines++;
        }
    }

    // steam mains overhead between tall houses facing each other (3 storeys both sides), at most two, apart from each other
    static void SteamMains(Life c)
    {
        var done = new List<Vector3>();
        foreach (var h in c.houses.Where(x => !x.Chapel && x.floors >= 3).OrderBy(_ => c.R()))
        {
            if (c.bridges >= 2) break;
            foreach (var f in new[] { 0.5f, 0.3f, 0.7f })
            {
                var p = h.P(h.w * f, 0, 0); p.y = h.Floor + 4.6f;
                if (!Physics.Raycast(p + h.Out * 0.3f, h.Out, out var probe, 20f, ~0, QueryTriggerInteraction.Ignore)) continue;
                var other = c.houses.FirstOrDefault(x => x.t == probe.collider.transform);
                if (other == null || other == h || other.floors < 2 || Vector3.Dot(other.Out, h.Out) > -0.8f || probe.distance < 4f) continue;
                // just under the lower of the two eaves
                p.y = Mathf.Min(h.Floor + 3f * h.floors * S, other.Floor + 3f * other.floors * S) - 0.7f;
                var o = p + h.Out * 0.3f;
                if (!Physics.Raycast(o, h.Out, out var hit, 20f, ~0, QueryTriggerInteraction.Ignore) || hit.collider.transform != other.t) continue;
                var mid = (o + hit.point) * 0.5f;
                if (done.Any(d => Flat(d - mid) < 10f)) continue;
                var a = o; var b = hit.point - h.Out * 0.05f;
                PipeLine(c, "SM_Pipe_Big_01", 4.04f, 0.5f, a, b, "Across/Steam Mains");
                // wall brackets at both ends and a pressure gauge with a leak in the middle
                foreach (var e in new[] { a, b })
                {
                    var ring = Spawn(c, "SM_Pipe_Big_Ring_01", "Across/Steam Mains");
                    if (ring) { ring.transform.rotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, h.Out)); ring.transform.localScale = Vector3.one * 0.95f; ring.transform.position = e + (b - a).normalized * (e == a ? 0.3f : -0.3f); }
                }
                var gauge = Spawn(c, "SM_Pipe_Big_Display", "Across/Steam Mains");
                if (gauge) { gauge.transform.rotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, h.Out)); gauge.transform.localScale = Vector3.one * 0.6f; gauge.transform.position = mid; }
                Steam(c, mid + Vector3.up * 0.35f, 0.45f, "Across/Steam Mains");
                done.Add(mid); c.bridges++;
                break;
            }
        }
    }

    static void Line(Life c, Vector3 p0, Vector3 p1)
    {
        var rope = Spawn(c, "SM_ClothesRope", "Across/Clotheslines"); if (!rope) return;
        var rb = BB(rope); bool alongZ = rb.size.z > rb.size.x; float len = Mathf.Max(rb.size.x, rb.size.z);
        float dist = Vector3.Distance(p0, p1);
        var flat = p1 - p0; flat.y = 0;
        rope.transform.rotation = Quaternion.LookRotation(flat) * Quaternion.Euler(0, alongZ ? 0f : 90f, 0);
        rope.transform.localScale = alongZ ? new Vector3(1, 1, dist / len) : new Vector3(dist / len, 1, 1);
        var rb2 = BB(rope);
        rope.transform.position += (p0 + p1) * 0.5f - new Vector3(rb2.center.x, rb2.max.y, rb2.center.z);
        float sagY = BB(rope).min.y;
        var right = Vector3.Cross(Vector3.up, flat.normalized);
        for (float t = 0.9f; t < dist - 0.7f; t += 1.0f + c.R() * 0.6f)
        {
            if (c.R() < 0.18f) continue;
            float u = t / dist, y = Mathf.Lerp(p0.y, sagY, 1f - Mathf.Abs(u - 0.5f) * 2f);
            var cl = Spawn(c, Laundry[c.rnd.Next(Laundry.Length)], "Across/Clotheslines"); if (!cl) continue;
            cl.transform.rotation = Quaternion.LookRotation(right) * Quaternion.Euler(0, 90f + (c.R() - 0.5f) * 10f, 0);
            cl.transform.localScale = Vector3.one * (0.5f + c.R() * 0.2f);
            var at = Vector3.Lerp(p0, p1, u) + Vector3.up * (y - Mathf.Lerp(p0.y, p1.y, u) + 0.05f);
            var cb = BB(cl); cl.transform.position += at - new Vector3(cb.center.x, cb.max.y, cb.center.z);
        }
    }

    // ------------------------------------------------------------------ 6) the smithy's water mill
    static void Mill(Life c, Terrain terrain)
    {
        var h = c.houses.FirstOrDefault(x => x.name == "Smithy Row House"); if (h == null || !h.hasDoor) return;
        Vector3 O = h.Out, X = h.X, d = h.door;
        float edge = -1;
        for (float s = 0.5f; s < 12f; s += 0.25f) if (h.Floor - Ground(terrain, d + O * s) > 1.5f) { edge = s; break; }
        if (edge < 0) { c.log.AppendLine("mill: no canal edge in front of the smithy"); return; }
        var spinSlow = SpinController("WD_Spin_24s", 24f, 1f);
        var spinBack = SpinController("WD_Spin_16s_Back", 16f, -1f);
        var spinFast = SpinController("WD_Spin_6s", 6f, 1f);
        var sign = SpinController("WD_Spin_40s", 40f, 1f);
        // the wheel stands in the water against the canal wall, its axle running into the wall
        var wc = d + O * (edge + 1.35f) + X * 2.2f; float bed = Ground(terrain, wc); wc.y = bed + 2.55f;
        Spinner(c, "Mill Wheel", "SM_Machinery_05_Wheel", wc, O, Quaternion.identity, Vector3.one, spinSlow);
        PipeLine(c, "SM_Pipe_Medium_01", 4f, 0.95f, wc, wc - O * 2.2f, "Mill");
        // the gear train on the quay edge, driven by the axle
        var gp = d + O * (edge - 0.3f) + X * 2.2f; gp.y = h.Floor + 1.8f;
        if (Free(c, new Vector3(gp.x, h.Floor, gp.z), 0.3f))
        {
            Spinner(c, "Mill Gear", "SM_BigClock_Gear_02", gp, O, Quaternion.Euler(0, 90f, 0), Vector3.one, spinBack);
            Spinner(c, "Mill Pinion", "SM_Conveyer_Belt_Gold_Gear_01", gp + X * 2.05f + Vector3.down * 0.55f, O, Quaternion.identity, Vector3.one * 3.2f, spinFast);
            c.used.Add((new Vector3(gp.x, h.Floor, gp.z), 1.7f));
        }
        // the guild sign over the smithy door: a brass gear, slowly turning
        Spinner(c, "Smithy Sign", "SM_Conveyer_Belt_Gold_Gear_01", d + Vector3.up * (2.75f) + O * 0.28f, O, Quaternion.identity, Vector3.one * 3.5f, sign);
    }

    // pivot facing 'facing' (its Z), a spinning child with the animator, the mesh centred on the spin axis
    static void Spinner(Life c, string name, string prefab, Vector3 at, Vector3 facing, Quaternion meshRot, Vector3 meshScale, RuntimeAnimatorController ctrl)
    {
        var pivot = new GameObject(name); pivot.transform.SetParent(Group(c, "Mill"), false);
        pivot.transform.SetPositionAndRotation(at, Quaternion.LookRotation(facing));
        var spin = new GameObject("Spin"); spin.transform.SetParent(pivot.transform, false);
        var an = spin.AddComponent<Animator>(); an.runtimeAnimatorController = ctrl; an.cullingMode = AnimatorCullingMode.CullCompletely;
        var g = Spawn(c, prefab, "Mill"); if (!g) return;
        g.transform.SetParent(spin.transform, false);
        g.transform.localRotation = meshRot; g.transform.localScale = meshScale; g.transform.localPosition = Vector3.zero;
        var b = BB(g); g.transform.position += at - b.center;
    }

    static RuntimeAnimatorController SpinController(string name, float seconds, float sign)
    {
        string cPath = AnimFolder + "/" + name + ".controller", aPath = AnimFolder + "/" + name + ".anim";
        var existing = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(cPath);
        if (existing) return existing;
        var clip = new AnimationClip { name = name };
        clip.SetCurve("", typeof(Transform), "localEulerAnglesRaw.x", AnimationCurve.Constant(0, seconds, 0));
        clip.SetCurve("", typeof(Transform), "localEulerAnglesRaw.y", AnimationCurve.Constant(0, seconds, 0));
        clip.SetCurve("", typeof(Transform), "localEulerAnglesRaw.z", AnimationCurve.Linear(0, 0, seconds, 360f * sign));
        var st = AnimationUtility.GetAnimationClipSettings(clip); st.loopTime = true; AnimationUtility.SetAnimationClipSettings(clip, st);
        AssetDatabase.CreateAsset(clip, aPath);
        return AnimatorController.CreateAnimatorControllerAtPathWithClip(cPath, clip);
    }

    // ------------------------------------------------------------------ 7) a market stall against a house front
    // (lower street first, then the quays): a free stretch of facade beside the door with a wide walkable street in front
    static void Market(Life c, Terrain terrain)
    {
        var order = c.houses.Where(h => h.hasDoor && !h.Chapel)
                            .OrderBy(h => h.name.StartsWith("Tudor") || h.name.StartsWith("Gate") || h.name.StartsWith("Brick") ? 0 : 1).ThenBy(_ => c.R());
        int stalls = 0;
        foreach (var h in order)
        {
            if (stalls >= 2) break;
            foreach (var sideSign in new[] { 1f, -1f })
            {
                // room between the door (0.9 m each side kept clear) and the house corner on this side
                float doorAt = Vector3.Dot(h.door - h.P(0, 0, 0), h.X);
                float room = sideSign > 0 ? h.W - doorAt - 0.9f : doorAt - 0.9f;
                if (room < 2.9f) continue;
                float along = sideSign * (0.9f + room * 0.5f);
                var p = h.door + h.X * along + h.Out * (0.17f * S + 0.75f);
                // the street in front must stay at floor level for 4 m (not the canal edge)
                bool wide = true;
                for (float s = 1f; s <= 4.5f; s += 0.5f) if (Mathf.Abs(Ground(terrain, p + h.Out * s) - h.Floor) > 0.6f) { wide = false; break; }
                if (!wide) { c.log.Append("market: ").Append(h.name).AppendLine(" street not wide"); continue; }
                p.y = FloorAt(c, p, h.Floor);
                var rot = Quaternion.Euler(0, Yaw(h.X) - 90f, 0);
                string why = null;
                foreach (var k in c.keep) if (Flat(k - p) < 2.2f) { why = "keep " + k; break; }
                if (why == null) foreach (var u in c.used) if (Flat(u.p - p) < 1.4f + u.r) { why = "own prop"; break; }
                if (why == null)
                    foreach (var col in Physics.OverlapBox(p + Vector3.up * 0.7f, new Vector3(1.35f, 0.55f, 0.7f), rot, ~0, QueryTriggerInteraction.Ignore))
                        if (!(col is TerrainCollider) && !Ours(c, col.transform)) { why = col.transform.root.name + "/" + col.name; break; }
                if (why != null) { c.log.Append("market: ").Append(h.name).Append(" blocked by ").AppendLine(why); continue; }
                var table = Spawn(c, "SM_tableLong", "Market"); if (!table) return;
                table.transform.rotation = rot; table.transform.localScale = new Vector3(0.55f, 1f, 0.85f);
                Sit(table, p); Solid(table);
                var tb = BB(table);
                string[] goods = { "SM_basket01", "SM_pot01", "SM_basket01", "SM_pot02", "SM_pot01" };
                for (int i = 0; i < 3; i++)
                {
                    var g = Spawn(c, goods[c.rnd.Next(goods.Length)], "Market"); if (!g) continue;
                    g.transform.rotation = Quaternion.Euler(0, c.R() * 360f, 0); g.transform.localScale = Vector3.one * 0.75f;
                    Sit(g, p + h.X * (-0.8f + i * 0.8f) + Vector3.up * (tb.max.y - p.y - 0.02f));
                }
                var lamp = Spawn(c, "SM_lantern", "Market");
                if (lamp) { Sit(lamp, p - h.X * 1.15f + Vector3.up * (tb.max.y - p.y - 0.02f)); AddLight(lamp, BB(lamp).center + Vector3.up * 0.2f, 5f, 1.6f); }
                var bar = Spawn(c, c.R() < 0.6f ? "SM_barrel" : "PF_WaterBarrel_5", "Market");
                if (bar) { var q = p + h.X * (Mathf.Sign(along) * 1.8f); q.y = FloorAt(c, q, h.Floor); if (Free(c, q, 0.4f)) { Sit(bar, q); Solid(bar); } else Object.DestroyImmediate(bar); }
                c.used.Add((p, 1.9f)); c.props += 5; stalls++;
                break;
            }
        }
        if (stalls == 0) c.log.AppendLine("market: no free facade");
    }

    // ------------------------------------------------------------------ 8) mist over the canal
    static void CanalMist(Life c, Terrain terrain)
    {
        var pts = new List<(Vector3 mid, float width, float bed)>();
        foreach (var h in c.houses.Where(x => x.hasDoor && (x.name.StartsWith("Pair") || x.name.StartsWith("Canal Row") || x.name.StartsWith("Narrow"))))
        {
            float e1 = -1, e2 = -1;
            for (float s = 0.5f; s < 20f; s += 0.25f)
            {
                bool low = h.Floor - Ground(terrain, h.door + h.Out * s) > 1.5f;
                if (low && e1 < 0) e1 = s;
                if (!low && e1 > 0) { e2 = s; break; }
            }
            if (e1 < 0 || e2 < 0) continue;
            var mid = h.door + h.Out * ((e1 + e2) * 0.5f);
            pts.Add((mid, e2 - e1, Ground(terrain, mid)));
        }
        if (pts.Count < 2) { c.log.AppendLine("mist: canal not found"); return; }
        var far = pts.SelectMany(a => pts.Select(b => (a, b))).OrderByDescending(ab => Flat(ab.a.mid - ab.b.mid)).First();
        var A = far.a.mid; var B = far.b.mid; float bed = pts.Average(x => x.bed), width = pts.Average(x => x.width);
        var go = new GameObject("Canal Mist"); go.transform.SetParent(Group(c, "Atmosphere"), false);
        var flat = B - A; flat.y = 0;
        go.transform.SetPositionAndRotation(new Vector3((A.x + B.x) * 0.5f, bed + 2.3f, (A.z + B.z) * 0.5f), Quaternion.LookRotation(flat));
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true; main.prewarm = true; main.duration = 20f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(16f, 24f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.04f, 0.14f);
        main.startSize = new ParticleSystem.MinMaxCurve(3.5f, 6.5f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.66f, 0.66f, 0.66f, 0.18f), new Color(0.74f, 0.68f, 0.6f, 0.26f));
        main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 50; main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        var em = ps.emission; em.rateOverTime = 2.4f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(Mathf.Max(2f, width - 1.5f), 0.4f, flat.magnitude + 6f);
        var col = ps.colorOverLifetime; col.enabled = true;
        var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                                           new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        col.color = gr;
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Billboard; rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; rend.receiveShadows = false; rend.maxParticleSize = 3f;
        rend.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(MistMatPath);
    }

    // ------------------------------------------------------------------ helpers
    static Dictionary<string, GameObject> _props;
    static GameObject PropPrefab(string name)
    {
        if (_props.TryGetValue(name, out var pf)) return pf;
        pf = null;
        foreach (var folder in PropFolders)
        {
            foreach (var g in AssetDatabase.FindAssets(name + " t:Prefab", new[] { folder }))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (System.IO.Path.GetFileNameWithoutExtension(p) != name) continue;
                pf = AssetDatabase.LoadAssetAtPath<GameObject>(p); if (pf) break;
            }
            if (pf) break;
        }
        _props[name] = pf; return pf;
    }

    static GameObject Spawn(Life c, string name, string group)
    {
        var pf = PropPrefab(name);
        if (!pf) { c.log.AppendLine("missing prefab " + name); return null; }
        var g = (GameObject)PrefabUtility.InstantiatePrefab(pf);
        PrefabUtility.UnpackPrefabInstance(g, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        g.transform.SetParent(Group(c, group), false);
        g.transform.localPosition = Vector3.zero; g.transform.localRotation = Quaternion.identity;
        Dress(g);
        // legacy particle shaders don't draw in URP: the kit steam gets the slums' URP steam material
        foreach (var pr in g.GetComponentsInChildren<ParticleSystemRenderer>(true))
            if (pr.sharedMaterial && pr.sharedMaterial.shader && pr.sharedMaterial.shader.name.StartsWith("Legacy Shaders/Particles"))
                pr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(SteamMatPath);
        return g;
    }

    static void Steam(Life c, Vector3 at, float scale, string group)
    {
        var s = Spawn(c, "PF_Steam", group); if (!s) return;
        s.transform.position = at; s.transform.localScale = Vector3.one * scale;
        foreach (var ps in s.GetComponentsInChildren<ParticleSystem>(true)) { var m = ps.main; m.scalingMode = ParticleSystemScalingMode.Hierarchy; }
        c.steam++;
    }

    static Transform Group(Life c, string path)
    {
        if (c.groups.TryGetValue(path, out var t)) return t;
        var parent = c.root; var name = path;
        int i = path.LastIndexOf('/');
        if (i > 0) { parent = Group(c, path.Substring(0, i)); name = path.Substring(i + 1); }
        t = new GameObject(name).transform; t.SetParent(parent, false);
        c.groups[path] = t; return t;
    }

    static Bounds BB(GameObject g)
    {
        var b = new Bounds(g.transform.position, Vector3.zero); bool first = true;
        foreach (var r in g.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
        }
        return b;
    }

    // bottom-centre of the renderers onto p
    static void Sit(GameObject g, Vector3 p)
    {
        var b = BB(g); g.transform.position += p - new Vector3(b.center.x, b.min.y, b.center.z);
    }

    static void OnWall(GameObject g, Vector3 point, Vector3 normal, float bottomY)
    {
        var b = BB(g);
        float ext = Mathf.Abs(normal.x) * b.extents.x + Mathf.Abs(normal.z) * b.extents.z;
        var want = point + normal * (ext + 0.02f);
        g.transform.position += new Vector3(want.x - b.center.x, bottomY - b.min.y, want.z - b.center.z);
    }

    // one box collider around a prop people should not walk through
    static void Solid(GameObject g)
    {
        bool first = true; var lb = new Bounds();
        foreach (var mf in g.GetComponentsInChildren<MeshFilter>(true))
        {
            if (!mf.sharedMesh) continue;
            var mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                var w = mf.transform.TransformPoint(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                var l = g.transform.InverseTransformPoint(w);
                if (first) { lb = new Bounds(l, Vector3.zero); first = false; } else lb.Encapsulate(l);
            }
        }
        if (first) return;
        var bc = g.AddComponent<BoxCollider>(); bc.center = lb.center; bc.size = lb.size;
    }

    static void AddLight(GameObject parent, Vector3 worldPos, float range, float intensity)
    {
        var lg = new GameObject("Glow"); lg.transform.SetParent(parent.transform, true); lg.transform.position = worldPos;
        var L = lg.AddComponent<Light>(); L.type = LightType.Point; L.color = new Color(1f, 0.64f, 0.32f);
        L.range = range; L.intensity = intensity; L.shadows = LightShadows.None;
    }

    // the walkable surface under p (highest solid hit near refY that is not one of the new pieces)
    static float FloorAt(Life c, Vector3 p, float refY)
    {
        float best = float.MinValue;
        foreach (var hit in Physics.RaycastAll(new Vector3(p.x, refY + 1.5f, p.z), Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (Ours(c, hit.collider.transform)) continue;
            best = Mathf.Max(best, hit.point.y);
        }
        return best > float.MinValue ? best : refY;
    }

    static bool Free(Life c, Vector3 p, float r)
    {
        foreach (var k in c.keep) if (Flat(k - p) < r + 1.2f) return false;
        foreach (var u in c.used) if (Flat(u.p - p) < r + u.r) return false;
        foreach (var col in Physics.OverlapBox(p + Vector3.up * 0.75f, new Vector3(r * 0.8f, 0.5f, r * 0.8f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
            if (!(col is TerrainCollider) && !Ours(c, col.transform)) return false;
        return true;
    }

    // the new pieces, or the previously placed copy of them (rebuilding must not dodge its own old props)
    static bool Ours(Life c, Transform t) => t.IsChildOf(c.root);
    static bool IsTrigger(Transform t) { var col = t.GetComponent<Collider>(); return col != null && col.isTrigger; }
    static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
    static float Yaw(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;

    // ------------------------------------------------------------------ place / revert
    public static string Place3()
    {
        var scene = EditorSceneManager.GetSceneByName("Kirkestrand");
        if (!scene.isLoaded) return "Kirkestrand is not open";
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath3);
        if (!pf) return "build the prefab first";
        foreach (var r in scene.GetRootGameObjects())
            if (r.name == InstanceName3 || PrefabUtility.GetCorrespondingObjectFromSource(r) == pf) Undo.DestroyObjectImmediate(r);
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf, scene);
        inst.name = InstanceName3;
        Undo.RegisterCreatedObjectUndo(inst, "Place Workers District walls & life");
        var off = new List<string>();
        if (System.IO.File.Exists(SwitchedOffList)) off.AddRange(System.IO.File.ReadAllLines(SwitchedOffList));
        int now = 0;
        foreach (var r in scene.GetRootGameObjects())
        {
            if (!WallRoots.Contains(r.name)) continue;
            foreach (Transform c in r.transform)
            {
                if (!c.gameObject.activeSelf) continue;
                Undo.RecordObject(c.gameObject, "Meshy wall off"); c.gameObject.SetActive(false);
                off.Add(r.name + "/" + c.name); now++;
            }
        }
        System.IO.File.WriteAllLines(SwitchedOffList, off.Distinct());
        EditorSceneManager.MarkSceneDirty(scene);
        return $"placed {InstanceName3}; Meshy wall pieces switched off now: {now} (list kept in {SwitchedOffList})";
    }

    public static string Revert3()
    {
        var scene = EditorSceneManager.GetSceneByName("Kirkestrand");
        if (!scene.isLoaded) return "Kirkestrand is not open";
        var list = System.IO.File.Exists(SwitchedOffList) ? new HashSet<string>(System.IO.File.ReadAllLines(SwitchedOffList)) : new HashSet<string>();
        int on = 0;
        foreach (var r in scene.GetRootGameObjects())
        {
            if (r.name == InstanceName3) { Undo.RecordObject(r, "Walls & life off"); r.SetActive(false); }
            if (!WallRoots.Contains(r.name)) continue;
            foreach (Transform c in r.transform)
                if (list.Contains(r.name + "/" + c.name) && !c.gameObject.activeSelf) { Undo.RecordObject(c.gameObject, "Meshy wall on"); c.gameObject.SetActive(true); on++; }
        }
        EditorSceneManager.MarkSceneDirty(scene);
        return $"Meshy wall pieces back on ({on}); {InstanceName3} switched off";
    }
}
