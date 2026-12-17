using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Second pass on the Industrial upper street, closer to the user's reference render:
/// low brick fronts on the south side (with the remodeled windows, wooden doors, lean-to slate roofs),
/// a pipe run along the Furnace Hall with drops/valves, a pipe bridge with an iron arch over the west gate,
/// strings of bulbs along both sides, a short boiler-house spur with a buffer stop at the east end,
/// a wet sheen on the street and more puddles. Everything goes under "Industrial Upper Street" in its own
/// groups (one object per piece); "Remove Additions" takes only these groups away.
/// </summary>
public static class IndustrialUpperStreetMore
{
    const string RootName = "Industrial Upper Street";
    const string MeshDir = "Assets/Art/IndustrialRebuild/UpperStreetMeshes";
    const string MatDir = "Assets/Art/IndustrialRebuild/Materials/";
    const string PA = "Assets/LeartesStudios/Art/Prefabs/";
    const string Window = "Assets/Art/IndustrialRebuild/Prefabs/RailWorksHall_Window_Upper.prefab";
    const string RailPrefab = "Assets/LeartesStudios/Dark_Fantasy_Church/HDRP/Art/Prefabs/SM_Rail_Back.prefab";
    static readonly string[] Groups = { "South Fronts", "Hall Pipes", "Pipe Bridge", "Bulb Strings", "Boiler Spur", "Wet Street" };

    const float B = 7.12f;            // facade base (just under the 7.14 sidewalk)
    const float ZF = -275.3f;         // facade front face (north)
    const float ZW = -275.9f;         // back face = parapet face
    const float StreetY = 7.0f;

    static Material brick, stone, wood, roof, iron;

    class Opening { public char kind; public float cx, w, y0, y1; }
    class Front { public string name; public float x0, x1, H; public List<Opening> ops = new List<Opening>(); public bool chimney; }

    [MenuItem("SRPG/Additions/Industrial - Upper Street (Reference) - Build Additions")]
    public static void BuildMenu() { Debug.Log("[UpperStreet+] " + Build()); }

    [MenuItem("SRPG/Additions/Industrial - Upper Street (Reference) - Remove Additions")]
    public static void RemoveMenu() { Debug.Log("[UpperStreet+] " + Remove()); }

    public static string Remove()
    {
        var root = Root(); if (!root) return "no upper street";
        int n = 0;
        foreach (var g in Groups) { var t = root.transform.Find(g); if (t) { Undo.DestroyObjectImmediate(t.gameObject); n++; } }
        var old = root.transform.Find("Dressing/String Lights"); if (old) { Undo.RecordObject(old.gameObject, "Upper street +"); old.gameObject.SetActive(true); }
        EditorSceneManager.MarkSceneDirty(root.scene);
        return $"removed {n} groups";
    }

    static GameObject Root()
    {
        var s = SceneManager.GetSceneByName("Kirkestrand_Industrial");
        return s.isLoaded ? s.GetRootGameObjects().FirstOrDefault(g => g.name == RootName) : null;
    }

    public static string Build()
    {
        var root = Root();
        if (!root) return "build the upper street first";
        if (root.transform.Find("South Fronts")) return "additions already built (Remove Additions first) - not touching your edits";
        if (!AssetDatabase.IsValidFolder(MeshDir)) AssetDatabase.CreateFolder("Assets/Art/IndustrialRebuild", "UpperStreetMeshes");
        brick = M("T_IR_BrickDirty"); stone = M("IR_Stone"); wood = M("IR_DoorWood"); roof = M("T_IR_RoofDirty"); iron = M("IR_Iron");
        var log = new System.Text.StringBuilder();
        var fronts = Fronts();
        BuildFronts(G(root.transform, "South Fronts"), fronts, log);
        MoveSouthProps(root.transform, log);
        BuildHallPipes(G(root.transform, "Hall Pipes"), log);
        BuildPipeBridge(G(root.transform, "Pipe Bridge"), log);
        BuildBulbStrings(G(root.transform, "Bulb Strings"), fronts, log);
        BuildSpur(G(root.transform, "Boiler Spur"), log);
        BuildWet(G(root.transform, "Wet Street"), log);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(root.scene);
        return log.ToString();
    }

    // ------------------------------------------------------------------ helpers

    static Material M(string n) => AssetDatabase.LoadAssetAtPath<Material>(MatDir + n + ".mat");

    static Transform G(Transform p, string n)
    {
        var g = new GameObject(n); Undo.RegisterCreatedObjectUndo(g, "Upper street +"); g.transform.SetParent(p, false); return g.transform;
    }

    static GameObject Place(string path, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, string name = null)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (!pf) { Debug.LogWarning("[UpperStreet+] missing " + path); return null; }
        var g = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent.gameObject.scene);
        Undo.RegisterCreatedObjectUndo(g, "Upper street +");
        g.transform.SetParent(parent, false);
        g.transform.SetPositionAndRotation(pos, rot);
        g.transform.localScale = scale;
        if (name != null) g.name = name;
        return g;
    }

    // a box piece: own mesh asset (uv in metres / tile), own collider
    static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Material mat, float tile = 2.5f, bool collider = true, Quaternion? rot = null)
    {
        var m = BoxMesh(size, tile, name);
        var g = new GameObject(name); Undo.RegisterCreatedObjectUndo(g, "Upper street +");
        g.transform.SetParent(parent, false);
        g.transform.SetPositionAndRotation(center, rot ?? Quaternion.identity);
        g.AddComponent<MeshFilter>().sharedMesh = m;
        g.AddComponent<MeshRenderer>().sharedMaterial = mat;
        if (collider) g.AddComponent<BoxCollider>().size = size;
        GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);
        return g;
    }

    static int meshN;
    static Mesh BoxMesh(Vector3 s, float tile, string name)
    {
        var h = s * 0.5f; var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        void Face(Vector3 nrm, Vector3 u, Vector3 w, float su, float sw)
        {
            int i = v.Count; var c = Vector3.Scale(nrm, h);
            var hu = u * (su / 2); var hw = w * (sw / 2);
            v.Add(c - hu - hw); v.Add(c + hu - hw); v.Add(c + hu + hw); v.Add(c - hu + hw);
            for (int k = 0; k < 4; k++) n.Add(nrm);
            uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(su / tile, 0)); uv.Add(new Vector2(su / tile, sw / tile)); uv.Add(new Vector2(0, sw / tile));
            t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
        }
        Face(Vector3.back, Vector3.left, Vector3.up, s.x, s.y);
        Face(Vector3.forward, Vector3.right, Vector3.up, s.x, s.y);
        Face(Vector3.left, Vector3.forward, Vector3.up, s.z, s.y);
        Face(Vector3.right, Vector3.back, Vector3.up, s.z, s.y);
        Face(Vector3.up, Vector3.left, Vector3.forward, s.x, s.z);
        Face(Vector3.down, Vector3.right, Vector3.forward, s.x, s.z);
        var m = new Mesh { name = "US_" + name.Replace(' ', '_') + "_" + (++meshN) };
        m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateTangents(); m.RecalculateBounds();
        AssetDatabase.CreateAsset(m, AssetDatabase.GenerateUniqueAssetPath($"{MeshDir}/{m.name}.asset"));
        return m;
    }

    // ------------------------------------------------------------------ south fronts

    static Opening W(float cx) => new Opening { kind = 'W', cx = cx, w = 2.0f, y0 = 1.02f, y1 = 3.86f };
    static Opening D(float cx) => new Opening { kind = 'D', cx = cx, w = 1.2f, y0 = 0f, y1 = 2.5f };
    static Opening DD(float cx, float w = 2.3f, float hgt = 2.8f) => new Opening { kind = 'L', cx = cx, w = w, y0 = 0f, y1 = hgt };

    static List<Front> Fronts() => new List<Front>
    {
        new Front { name = "Front A (Cooper's)", x0 = -269.6f, x1 = -259.4f, H = 5.0f, chimney = true, ops = { W(-267.4f), D(-264.5f), W(-261.6f) } },
        new Front { name = "Front B (Loading Shed)", x0 = -258.6f, x1 = -248.6f, H = 5.6f, ops = { W(-256.6f), DD(-253.0f, 2.8f, 3.4f), W(-250.0f) } },
        new Front { name = "Front C (Fitters)", x0 = -247.8f, x1 = -237.0f, H = 5.0f, ops = { W(-245.6f), D(-242.5f), W(-239.4f) } },
        new Front { name = "Front D (Store)", x0 = -229.5f, x1 = -219.5f, H = 5.2f, chimney = true, ops = { DD(-225.8f), W(-222.0f) } },
        new Front { name = "Front E (Lamp Room)", x0 = -218.8f, x1 = -211.2f, H = 4.8f, ops = { D(-216.6f), W(-213.6f) } },
        new Front { name = "Front F (Weigh House)", x0 = -206.0f, x1 = -199.4f, H = 4.8f, ops = { W(-204.3f), D(-201.4f) } },
    };

    static void BuildFronts(Transform parent, List<Front> fronts, System.Text.StringBuilder log)
    {
        float d = ZF - ZW; // negative thickness sign: ZF > ZW
        float zc = (ZF + ZW) / 2f, th = ZF - ZW;
        int pieces = 0;
        foreach (var f in fronts)
        {
            var g = G(parent, f.name);
            var ops = f.ops.OrderBy(o => o.cx).ToList();
            // piers and the parts above/below each opening
            float x = f.x0; int k = 0;
            foreach (var o in ops)
            {
                float ox0 = o.cx - o.w / 2, ox1 = o.cx + o.w / 2;
                if (ox0 - x > 0.01f) { Box(g, $"Pier {++k}", new Vector3((x + ox0) / 2, B + f.H / 2, zc), new Vector3(ox0 - x, f.H, th), brick); pieces++; }
                if (o.y0 > 0.01f) { Box(g, $"Wall Under {o.kind} {k}", new Vector3(o.cx, B + o.y0 / 2, zc), new Vector3(o.w, o.y0, th), brick); pieces++; }
                Box(g, $"Wall Over {o.kind} {k}", new Vector3(o.cx, B + (o.y1 + f.H) / 2, zc), new Vector3(o.w, f.H - o.y1, th), brick); pieces++;
                if (o.kind == 'W')
                {
                    // the user's remodeled window (lit), same placement as on the halls (pivot 0.57 behind the face)
                    Place(Window, g, new Vector3(o.cx, B + o.y0 + 0.18f, ZF - 0.57f), Quaternion.Euler(0, 180, 0), Vector3.one, $"Window {k}");
                    Box(g, $"Sill {k}", new Vector3(o.cx, B + o.y0 - 0.06f, ZF + 0.06f), new Vector3(o.w + 0.3f, 0.12f, 0.2f), stone, 1f, false); pieces++;
                }
                else
                {
                    // timber door(s) set back in the opening + stone lintel
                    if (o.kind == 'L')
                    {
                        Box(g, $"Door Leaf L {k}", new Vector3(o.cx - o.w / 4, B + o.y1 / 2, ZF - 0.15f), new Vector3(o.w / 2 - 0.02f, o.y1, 0.08f), wood, 1.2f);
                        Box(g, $"Door Leaf R {k}", new Vector3(o.cx + o.w / 4, B + o.y1 / 2, ZF - 0.15f), new Vector3(o.w / 2 - 0.02f, o.y1, 0.08f), wood, 1.2f);
                        Box(g, $"Door Brace {k}", new Vector3(o.cx, B + o.y1 * 0.5f, ZF - 0.1f), new Vector3(o.w - 0.1f, 0.14f, 0.05f), iron, 1f, false);
                        pieces += 3;
                    }
                    else { Box(g, $"Door {k}", new Vector3(o.cx, B + o.y1 / 2, ZF - 0.15f), new Vector3(o.w - 0.04f, o.y1, 0.08f), wood, 1.2f); pieces++; }
                    Box(g, $"Lintel {k}", new Vector3(o.cx, B + o.y1 + 0.14f, ZF + 0.04f), new Vector3(o.w + 0.4f, 0.28f, 0.1f), stone, 1f, false); pieces++;
                }
                x = ox1;
            }
            if (f.x1 - x > 0.01f) { Box(g, $"Pier {++k}", new Vector3((x + f.x1) / 2, B + f.H / 2, zc), new Vector3(f.x1 - x, f.H, th), brick); pieces++; }
            // stone base band and string course
            Box(g, "Plinth", new Vector3((f.x0 + f.x1) / 2, B + 0.06f, ZF + 0.03f), new Vector3(f.x1 - f.x0, 0.12f, 0.06f), stone, 1f, false);
            Box(g, "String Course", new Vector3((f.x0 + f.x1) / 2, B + f.H - 0.45f, ZF + 0.04f), new Vector3(f.x1 - f.x0 + 0.04f, 0.16f, 0.08f), stone, 1f, false);
            // lean-to slate roof from the eave over the street back onto the parapet
            float z0 = ZF + 0.25f, z1 = ZW - 0.75f, rise = 0.65f;
            var a = new Vector3(0, B + f.H, z0); var b = new Vector3(0, B + f.H + rise, z1);
            float len = Vector3.Distance(a, b); float ang = Mathf.Atan2(rise, z0 - z1) * Mathf.Rad2Deg;
            Box(g, "Roof Slope", new Vector3((f.x0 + f.x1) / 2, (a.y + b.y) / 2 + 0.08f, (z0 + z1) / 2), new Vector3(f.x1 - f.x0 + 0.3f, 0.14f, len), roof, 2f, true, Quaternion.Euler(-ang, 0, 0));
            Box(g, "Eave Board", new Vector3((f.x0 + f.x1) / 2, B + f.H - 0.04f, z0 + 0.02f), new Vector3(f.x1 - f.x0 + 0.3f, 0.2f, 0.06f), wood, 1.5f, false);
            pieces += 4;
            if (f.chimney)
            {
                Box(g, "Chimney", new Vector3(f.x1 - 1.6f, B + f.H + 1.1f, ZW - 0.3f), new Vector3(0.75f, 2.0f, 0.75f), brick, 1.5f);
                Box(g, "Chimney Cap", new Vector3(f.x1 - 1.6f, B + f.H + 2.15f, ZW - 0.3f), new Vector3(0.9f, 0.12f, 0.9f), stone, 1f, false);
                pieces += 2;
            }
        }
        log.Append($"south fronts: {fronts.Count} buildings, {pieces} pieces (+ windows)\n");
    }

    // my own props on the south sidewalk step forward (the fronts now stand where they were)
    static void MoveSouthProps(Transform root, System.Text.StringBuilder log)
    {
        int n = 0; var dr = root.Find("Dressing"); if (!dr) return;
        foreach (Transform grp in dr)
            foreach (Transform t in grp)
            {
                var p = t.position;
                if (p.z < -274.6f && p.z > -276f && p.y > 6.9f && p.y < 7.6f && t.GetComponentInChildren<Renderer>())
                { Undo.RecordObject(t, "Upper street +"); t.position = new Vector3(p.x, p.y, -274.62f); n++; }
            }
        log.Append($"moved {n} of my south-side props onto the narrower sidewalk\n");
    }

    // ------------------------------------------------------------------ hall pipes

    // pipes from the Leartes kit run along local -x from their pivot
    static Quaternion Along(Vector3 dir) => Quaternion.FromToRotation(Vector3.left, dir);
    // elbow: local +x = the way the run was going, local +y = where it turns to
    static Quaternion Elbow(Vector3 along, Vector3 turn) => Quaternion.LookRotation(Vector3.Cross(along, turn), turn);

    static void Run(Transform parent, string prefab, string name, Vector3 from, Vector3 to, float pieceLen, string ring = null, float ringScale = 1f)
    {
        var dir = (to - from).normalized; float L = Vector3.Distance(from, to);
        int n = Mathf.Max(1, Mathf.CeilToInt(L / pieceLen - 0.05f)); float pl = L / n;
        for (int i = 0; i < n; i++)
        {
            // pivot at the far end of each piece, the piece runs back toward 'from'
            var piv = from + dir * pl * (i + 1);
            var g = Place(prefab, parent, piv, Along(-dir), new Vector3(pl / pieceLen, 1, 1), $"{name} {i + 1}");
            if (ring != null && i < n - 1) Place(ring, parent, piv, Along(-dir), Vector3.one * ringScale, $"{name} Flange {i + 1}");
        }
    }

    static void BuildHallPipes(Transform parent, System.Text.StringBuilder log)
    {
        float y = 11.75f, z = -262.05f, xw = -269.5f, xe = -234.6f;
        string P2 = PA + "SM_Pipe_Medium_02.prefab", ring = PA + "SM_Pipe_Big_Ring_01.prefab";
        // main run west -> east, flanges at the joints
        Run(parent, P2, "Main Pipe", new Vector3(xw, y, z), new Vector3(xe, y, z), 4f, ring, 1f);
        // east end turns into the hall wall
        Place(PA + "SM_Pipe_Medium_Turning.prefab", parent, new Vector3(xe, y, z), Elbow(Vector3.right, Vector3.forward), Vector3.one * 1.2f, "Main Pipe Elbow (into wall)");
        // west end turns down and goes into the sidewalk
        Place(PA + "SM_Pipe_Medium_Turning.prefab", parent, new Vector3(xw, y, z), Elbow(Vector3.left, Vector3.down), Vector3.one * 1.2f, "Main Pipe Elbow (down)");
        float xd = xw - 0.63f * 1.2f, ytop = y - 0.69f * 1.2f;
        Run(parent, P2, "Down Pipe", new Vector3(xd, ytop, z), new Vector3(xd, 7.0f, z), 4f);
        Place(ring, parent, new Vector3(xd, 7.3f, z), Along(Vector3.down), Vector3.one * 1.1f, "Down Pipe Foot Flange");
        // two small drops with a valve and a gauge, into the sidewalk
        foreach (var xs in new[] { -257.6f, -244.7f })
        {
            var g = G(parent, $"Drop {xs:F0}");
            Run(g, PA + "SM_Pipe_Small_01.prefab", "Drop Pipe", new Vector3(xs, y - 0.3f, z - 0.05f), new Vector3(xs, 7.0f, z - 0.05f), 2f);
            Place(PA + "SM_Pipe_Small_Valve_01.prefab", g, new Vector3(xs, 8.9f, z - 0.05f), Quaternion.Euler(0, 180, 90), Vector3.one * 1.3f, "Valve");
            Place(PA + "SM_Pipe_Small_Meter.prefab", g, new Vector3(xs, 9.7f, z - 0.22f), Quaternion.Euler(0, 180, 0), Vector3.one * 1.6f, "Gauge");
        }
        log.Append("hall pipes: main run with flanges, elbow into the wall, down pipe, 2 drops with valve + gauge\n");
    }

    // ------------------------------------------------------------------ pipe bridge over the west gate

    static void BuildPipeBridge(Transform parent, System.Text.StringBuilder log)
    {
        float x = -268.7f, y = 13.9f;
        string BP = PA + "SM_Pipe_Big_01.prefab";
        // from inside the hall wall, south over the portal beam
        Run(parent, BP, "Bridge Pipe", new Vector3(x, y, -261.0f), new Vector3(x, y, -274.4f), 4f, PA + "SM_Pipe_Big_Ring_01.prefab", 1.7f);
        // turns down into the roof of front A
        Place(PA + "SM_Pipe_Big_Turning.prefab", parent, new Vector3(x, y, -274.4f), Elbow(Vector3.back, Vector3.down), Vector3.one, "Bridge Pipe Elbow (down)");
        Run(parent, BP, "Bridge Pipe Drop", new Vector3(x, y - 1.0f, -275.59f), new Vector3(x, 12.2f, -275.59f), 4f);
        // iron arch rib under the beam, post to post
        var m = ArchMesh(-265.9f, -273.7f, 11.2f, 12.55f, 0.28f, 0.32f);
        var g = new GameObject("Arch Rib"); Undo.RegisterCreatedObjectUndo(g, "Upper street +");
        g.transform.SetParent(parent, false); g.transform.position = new Vector3(x, 0, 0);
        g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterial = iron;
        // hangers from the beam to the rib
        foreach (var z in new[] { -267.4f, -269.8f, -272.2f })
        {
            float t = Mathf.InverseLerp(-265.9f, -273.7f, z); float ry = Mathf.Lerp(11.2f, 11.2f, t) + (12.55f - 11.2f) * Mathf.Sin(t * Mathf.PI);
            Box(parent, "Hanger", new Vector3(x, (ry + 12.75f) / 2, z), new Vector3(0.06f, 12.75f - ry, 0.06f), iron, 1f, false);
        }
        log.Append("pipe bridge: big pipe hall -> front A roof on the portal, arch rib + hangers\n");
    }

    static Mesh ArchMesh(float za, float zb, float yEnd, float yTop, float w, float h)
    {
        int seg = 24; var v = new List<Vector3>(); var t = new List<int>();
        for (int i = 0; i <= seg; i++)
        {
            float f = i / (float)seg; float z = Mathf.Lerp(za, zb, f); float y = yEnd + (yTop - yEnd) * Mathf.Sin(f * Mathf.PI);
            v.Add(new Vector3(-w / 2, y - h, z)); v.Add(new Vector3(w / 2, y - h, z)); v.Add(new Vector3(w / 2, y, z)); v.Add(new Vector3(-w / 2, y, z));
        }
        for (int i = 0; i < seg; i++) for (int k = 0; k < 4; k++)
            {
                int a0 = i * 4 + k, a1 = i * 4 + (k + 1) % 4, b0 = a0 + 4, b1 = a1 + 4;
                t.AddRange(new[] { a0, a1, b0, a1, b1, b0 });
            }
        var m = new Mesh { name = "US_ArchRib_" + (++meshN) };
        m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
        AssetDatabase.CreateAsset(m, AssetDatabase.GenerateUniqueAssetPath($"{MeshDir}/{m.name}.asset"));
        return m;
    }

    // ------------------------------------------------------------------ bulbs along the street

    static Vector3 Cat(Vector3 a, Vector3 b, float sag, float t) => Vector3.Lerp(a, b, t) + Vector3.down * (4f * sag * t * (1 - t));

    static void Strand(Transform parent, string name, List<Vector3> anchors, int lights)
    {
        var g = G(parent, name);
        float total = 0; for (int i = 1; i < anchors.Count; i++) total += Vector3.Distance(anchors[i - 1], anchors[i]);
        int bulbs = 0;
        for (int i = 1; i < anchors.Count; i++)
        {
            var a = anchors[i - 1]; var b = anchors[i]; float L = Vector3.Distance(a, b); float sag = Mathf.Min(0.6f, L * 0.05f);
            Wire(g, $"Wire {i}", a, b, sag);
            int nb = Mathf.Max(1, Mathf.FloorToInt(L / 1.5f));
            for (int k = 1; k <= nb; k++)
            {
                var p = Cat(a, b, sag, k / (nb + 1f));
                BulbAt(g, p + Vector3.down * 0.16f); bulbs++;
            }
        }
        // a few soft lights along the strand (no shadows)
        for (int l = 0; l < lights; l++)
        {
            float target = total * (l + 0.5f) / lights, acc = 0;
            for (int i = 1; i < anchors.Count; i++)
            {
                float L = Vector3.Distance(anchors[i - 1], anchors[i]);
                if (acc + L >= target) { var p = Vector3.Lerp(anchors[i - 1], anchors[i], (target - acc) / L) + Vector3.down * 0.9f; Light(g, "Strand Glow", p); break; }
                acc += L;
            }
        }
    }

    // glowing bulb: built-in sphere + the halls' lit-window material (emissive, build-safe), on a short drop cord
    public static void BulbAt(Transform parent, Vector3 p)
    {
        var g = new GameObject("Bulb"); Undo.RegisterCreatedObjectUndo(g, "Upper street +");
        g.transform.SetParent(parent, false); g.transform.position = p; g.transform.localScale = Vector3.one * 0.16f;
        g.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("New-Sphere.fbx");
        var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = M("IR_WindowLit"); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var c = new GameObject("Cord"); Undo.RegisterCreatedObjectUndo(c, "Upper street +");
        c.transform.SetParent(g.transform, false); c.transform.localPosition = new Vector3(0, 0.75f, 0); c.transform.localScale = new Vector3(0.12f, 0.5f, 0.12f);
        c.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        var cr = c.AddComponent<MeshRenderer>(); cr.sharedMaterial = M("IR_Iron"); cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // swaps the tiny kit bulbs of a first build for the glowing ones (same spots)
    public static string SwapBulbs()
    {
        var root = Root(); var bs = root ? root.transform.Find("Bulb Strings") : null; if (!bs) return "no bulb strings";
        brick = M("T_IR_BrickDirty"); iron = M("IR_Iron");
        var old = bs.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Bulb" && PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)).ToList();
        foreach (var t in old) { var p = t.position + Vector3.up * 0.28f; var par = t.parent; Undo.DestroyObjectImmediate(t.gameObject); BulbAt(par, p); }
        EditorSceneManager.MarkSceneDirty(root.scene);
        return $"swapped {old.Count} bulbs";
    }

    static void Light(Transform parent, string name, Vector3 p)
    {
        var g = new GameObject(name); Undo.RegisterCreatedObjectUndo(g, "Upper street +");
        g.transform.SetParent(parent, false); g.transform.position = p;
        var l = g.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.78f, 0.5f); l.range = 8f; l.intensity = 1.0f; l.shadows = LightShadows.None;
    }

    static void Wire(Transform parent, string name, Vector3 a, Vector3 b, float sag)
    {
        int seg = 20, sides = 5; float rad = 0.015f;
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
        var m = new Mesh { name = "US_Wire_" + (++meshN) };
        m.SetVertices(verts); m.SetNormals(nrm); m.SetTriangles(tris, 0); m.RecalculateBounds();
        AssetDatabase.CreateAsset(m, AssetDatabase.GenerateUniqueAssetPath($"{MeshDir}/{m.name}.asset"));
        var w = new GameObject(name); Undo.RegisterCreatedObjectUndo(w, "Upper street +");
        w.transform.SetParent(parent, false); w.transform.position = mid;
        w.AddComponent<MeshFilter>().sharedMesh = m; w.AddComponent<MeshRenderer>().sharedMaterial = iron;
    }

    static void BuildBulbStrings(Transform parent, List<Front> fronts, System.Text.StringBuilder log)
    {
        // north: along the hall pilasters, above the pipe
        Strand(parent, "Bulbs North (west)", new[] { -270.5f, -264.05f, -257.6f, -251.15f, -244.7f, -238.3f }.Select(x => new Vector3(x, 15.6f, -261.75f)).ToList(), 1);
        Strand(parent, "Bulbs North (east)", new[] { -231.8f, -225.4f, -218.9f, -212.5f }.Select(x => new Vector3(x, 15.6f, -261.75f)).ToList(), 1);
        // south: along the low fronts, under their eaves
        float Top(float x) { var f = fronts.FirstOrDefault(q => x >= q.x0 - 0.01f && x <= q.x1 + 0.01f); return (f != null ? B + f.H : 12f) - 0.35f; }
        Strand(parent, "Bulbs South", new[] { -269.4f, -261.0f, -253.6f, -246.0f, -237.1f, -229.3f, -221.5f, -211.4f, -205.8f, -199.6f }.Select(x => new Vector3(x, Top(x), ZF + 0.15f)).ToList(), 3);
        // the first pass's crosswise strings ended on the parapet pillars, now inside the new fronts: switched off (not deleted)
        var old = parent.parent.Find("Dressing/String Lights");
        if (old && old.gameObject.activeSelf) { Undo.RecordObject(old.gameObject, "Upper street +"); old.gameObject.SetActive(false); log.Append("first-pass 'String Lights' switched off\n"); }
        log.Append("bulb strings: north under the hall eave (2 strands) + south under the low fronts' eaves, 5 soft lights\n");
    }

    // ------------------------------------------------------------------ boiler house spur + buffer stop

    static void BuildSpur(Transform parent, System.Text.StringBuilder log)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(RailPrefab);
        var src = pf.GetComponentInChildren<MeshFilter>().sharedMesh;
        var refRail = GameObject.Find("SM_Rail_Back (7)");
        var col = refRail ? refRail.GetComponent<BoxCollider>() : null;
        float xEnd = -189.6f, xStart = -197f, len = xEnd - xStart, Y1 = 7.0f - 1.145f;
        foreach (var side in new[] { -1, 1 })
        {
            var g = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent.gameObject.scene);
            Undo.RegisterCreatedObjectUndo(g, "Upper street +");
            g.transform.SetParent(parent, false); g.name = $"Spur Rail {(side < 0 ? "A" : "B")}";
            g.transform.rotation = Quaternion.Euler(0, 270, 0);
            float s = len / src.bounds.size.z; g.transform.localScale = new Vector3(1, 1, s);
            var start = new Vector3(xEnd, Y1, -270f + side * 1.34f);
            g.transform.position = start + g.transform.forward * (-src.bounds.min.z * s);
            var bc = g.GetComponent<BoxCollider>(); if (bc && col) { bc.center = col.center; bc.size = col.size; }
            if (refRail) GameObjectUtility.SetStaticEditorFlags(g, GameObjectUtility.GetStaticEditorFlags(refRail));
        }
        // buffer stop: two short H-beam posts, a timber beam, two buffers
        var bs = G(parent, "Buffer Stop");
        foreach (var z in new[] { -271.34f, -268.66f })
        {
            Place(PA + "SM_Hbeam_4m.prefab", bs, new Vector3(-189.2f, StreetY, z), Quaternion.identity, new Vector3(0.4f, 0.3f, 0.4f), "Buffer Post");
            Place(PA + "SM_Pipe_Big_Cap.prefab", bs, new Vector3(-189.55f, StreetY + 0.85f, z), Quaternion.identity, Vector3.one * 0.5f, "Buffer");
        }
        Box(bs, "Buffer Beam", new Vector3(-189.4f, StreetY + 0.85f, -270f), new Vector3(0.3f, 0.35f, 3.6f), wood, 1.2f);
        log.Append("boiler spur: 7.4 m straight + buffer stop\n");
    }

    // ------------------------------------------------------------------ wet street

    const string SheenTex = "Assets/Art/IndustrialRebuild/Textures/T_IND_WetSheen.png";
    const string SheenMat = MatDir + "M_IND_WetSheen.mat";

    static Material SheenMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(SheenMat);
        if (m) return m;
        int N = 512; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false); var px = new Color[N * N];
        float Tn(float u, float v, float f, float o) { // tileable value noise via 4-way blend of Perlin
            float a = Mathf.PerlinNoise(u * f + o, v * f + o), b = Mathf.PerlinNoise((u - 1) * f + o, v * f + o);
            float c = Mathf.PerlinNoise(u * f + o, (v - 1) * f + o), d = Mathf.PerlinNoise((u - 1) * f + o, (v - 1) * f + o);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float u = x / (float)N, v = y / (float)N;
                float n = 0.6f * Tn(u, v, 4, 11.3f) + 0.3f * Tn(u, v, 9, 3.7f) + 0.1f * Tn(u, v, 23, 7.1f);
                float al = Mathf.Clamp01((n - 0.38f) * 1.6f) * 0.4f;
                px[y * N + x] = new Color(0.07f, 0.075f, 0.08f, al);
            }
        tex.SetPixels(px); tex.Apply();
        File.WriteAllBytes(SheenTex, tex.EncodeToPNG()); Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(SheenTex);
        var ti = (TextureImporter)AssetImporter.GetAtPath(SheenTex); ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Repeat; ti.SaveAndReimport();
        var tpl = M("M_IND_Puddle");
        m = new Material(tpl) { name = "M_IND_WetSheen" };
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(SheenTex));
        m.SetFloat("_Smoothness", 0.8f);
        m.renderQueue = 3000;
        AssetDatabase.CreateAsset(m, SheenMat);
        tpl.renderQueue = 3001; EditorUtility.SetDirty(tpl);   // puddles draw over the sheen
        return m;
    }

    static void BuildWet(Transform parent, System.Text.StringBuilder log)
    {
        var mat = SheenMaterial();
        float x0 = -270f, x1 = -197f, z0 = -274f, z1 = -266f; int n = 6; float w = (x1 - x0) / n;
        for (int i = 0; i < n; i++)
        {
            float a = x0 + w * i, b = a + w;
            var v = new[] { new Vector3(a, 0, z0), new Vector3(b, 0, z0), new Vector3(a, 0, z1), new Vector3(b, 0, z1) };
            var c = new Vector3((a + b) / 2, StreetY + 0.006f, (z0 + z1) / 2);
            var m = new Mesh { name = "US_WetSheen_" + (++meshN) };
            m.vertices = v.Select(p => p - new Vector3(c.x, 0, c.z)).ToArray();
            m.uv = v.Select(p => new Vector2(p.x / 7f, p.z / 7f)).ToArray();
            m.triangles = new[] { 0, 2, 1, 1, 2, 3 }; m.RecalculateNormals(); m.RecalculateBounds();
            AssetDatabase.CreateAsset(m, AssetDatabase.GenerateUniqueAssetPath($"{MeshDir}/{m.name}.asset"));
            var g = new GameObject($"Wet Sheen {i + 1}"); Undo.RegisterCreatedObjectUndo(g, "Upper street +");
            g.transform.SetParent(parent, false); g.transform.position = c;
            g.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        // more puddles (same soft puddle as the first pass)
        var pm = M("M_IND_Puddle"); var rnd = new System.Random(19); int k = 0;
        foreach (var p in new[] { new Vector2(-265.5f, -268.2f), new Vector2(-242.5f, -272.6f), new Vector2(-233.8f, -267.6f), new Vector2(-222f, -269.8f), new Vector2(-208.5f, -272.4f), new Vector2(-261.5f, -270.9f), new Vector2(-226f, -271.6f) })
        {
            float r = 0.6f + (float)rnd.NextDouble() * 0.8f, sx = 1f + (float)rnd.NextDouble() * 0.7f;
            var v = new[] { new Vector3(-r * sx, 0, -r), new Vector3(r * sx, 0, -r), new Vector3(-r * sx, 0, r), new Vector3(r * sx, 0, r) };
            var m = new Mesh { name = "US_Puddle_" + (++meshN) };
            m.vertices = v; m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            m.triangles = new[] { 0, 2, 1, 1, 2, 3 }; m.RecalculateNormals(); m.RecalculateBounds();
            AssetDatabase.CreateAsset(m, AssetDatabase.GenerateUniqueAssetPath($"{MeshDir}/{m.name}.asset"));
            var g = new GameObject($"Puddle {++k}"); Undo.RegisterCreatedObjectUndo(g, "Upper street +");
            g.transform.SetParent(parent, false); g.transform.position = new Vector3(p.x, StreetY + 0.012f, p.y);
            g.transform.rotation = Quaternion.Euler(0, (float)rnd.NextDouble() * 180f, 0);
            g.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = pm; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        log.Append($"wet street: {n} sheen tiles + {k} more puddles\n");
    }
}
