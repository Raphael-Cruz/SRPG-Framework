// Additions to Kirkestrand's slums (2026-12-14). Everything is ADDED under its own scene root; nothing that exists is moved.
//  - "Gunnar Yard": slum houses kitbashed from the Abandoned District panels replace the 5 Meshy shacks around Gunnar
//    (the Meshy objects are switched OFF, never deleted).
//  - "Upper Floors": overhanging upper storeys (jetties) on both sides of the slums street, a few rooftop towers and
//    two plank bridges between the sides: the street reads narrower and taller while its ground stays free
//    (doors, lamps and NPCs are kept clear; only thin posts touch the ground).
// Menus: SRPG/Additions/... Build rebuilds its own root; Remove switches the root OFF and the replaced Meshy back ON.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SlumsAdditions
{
    public const string YardRoot = "Slums Additions - Gunnar Yard";
    public const string UpperRoot = "Slums Additions - Upper Floors";
    const string StreetRoot = "Slums West Side (Abandoned District)";
    const string MeshyParent = "Slums West Side";
    const string Fbx = "Assets/LeartesStudios/AbondonedDistrict/Art/Meshes/FBX_Meshes/";
    static readonly string[] YardMeshy =
    {
        "Patchwork Villa", "Meshy_AI_Elevated_Wooden_Shed_0807103653_texture (8)", "Patchwork Shack (1)", "Patchwork Shack (3)",
        "Meshy_AI_Rustbound_Stairwell_0811005018_texture (1)",
    };

    // ------------------------------------------------------------------ menus
    [MenuItem("SRPG/Additions/Slums - Gunnar Yard Houses - Build")]
    public static void YardBuildMenu() { Debug.Log("[SlumsAdditions] " + BuildYard()); }
    [MenuItem("SRPG/Additions/Slums - Gunnar Yard Houses - Remove (Meshy back)")]
    public static void YardRemoveMenu() { Debug.Log("[SlumsAdditions] " + RemoveYard()); }
    [MenuItem("SRPG/Additions/Slums - Upper Floors - Build")]
    public static void UpperBuildMenu() { Debug.Log("[SlumsAdditions] " + BuildUpper()); }
    [MenuItem("SRPG/Additions/Slums - Upper Floors - Remove")]
    public static void UpperRemoveMenu() { Debug.Log("[SlumsAdditions] " + RemoveRoot(UpperRoot)); }

    // ------------------------------------------------------------------ kit
    // mesh axes as imported: 0 = x, 1 = y, 2 = z. u = along the width, v = up, n = thickness
    class Kit { public Mesh mesh; public int u, v, n; }
    static Dictionary<string, Kit> _kit;
    static Dictionary<string, Material> _mat;

    static Kit K(string name)
    {
        if (_kit == null) _kit = new Dictionary<string, Kit>();
        if (_kit.TryGetValue(name, out var k)) return k;
        Mesh mesh = null;
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(Fbx + name + ".FBX"))
            if (o is Mesh m && !m.name.StartsWith("UCX") && (mesh == null || m.name == name || m.name.EndsWith("_LOD0"))) mesh = m;
        if (!mesh) { Debug.LogWarning("[SlumsAdditions] missing mesh " + name); return null; }
        k = new Kit { mesh = mesh };
        switch (name)
        {
            case "SM_Metal_6": case "SM_Metal_4": case "SM_Metal_5": k.u = 0; k.v = 1; k.n = 2; break;   // sheet: 1.68 wide (x), 3.66 long (y)
            case "SM_Door": k.u = 0; k.v = 2; k.n = 1; break;
            case "SM_Railing": k.u = 1; k.v = 2; k.n = 0; break;
            case "SM_Wood_3": k.u = 2; k.v = 1; k.n = 0; break;                                            // beam along z
            case "SM_TriangleW": k.u = 0; k.v = 1; k.n = 2; break;
            default: k.u = 2; k.v = 1; k.n = 0; break;                                                       // wall panels: z wide, y up, x thick
        }
        _kit[name] = k; return k;
    }

    static Material M(string name)
    {
        if (_mat == null) _mat = new Dictionary<string, Material>();
        if (_mat.TryGetValue(name, out var m)) return m;
        foreach (var g in AssetDatabase.FindAssets(name + " t:Material"))
        {
            var p = AssetDatabase.GUIDToAssetPath(g);
            if (System.IO.Path.GetFileNameWithoutExtension(p) != name) continue;
            m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (p.Contains("/SlumsAD/")) break;
        }
        if (!m) Debug.LogWarning("[SlumsAdditions] missing material " + name);
        _mat[name] = m; return m;
    }

    // places a kit mesh so its bounding box fills the box origin + U*w + V*h + N*t (U, V, N orthonormal)
    static GameObject Put(Transform parent, string mesh, string mat, Vector3 origin, Vector3 U, Vector3 V, Vector3 N, float w, float h, float t)
    {
        var k = K(mesh); if (k == null) return null;
        var b = k.mesh.bounds;
        var cols = new Vector3[3]; cols[k.u] = U; cols[k.v] = V; cols[k.n] = N;
        var size = new float[3]; size[k.u] = w; size[k.v] = h; size[k.n] = t;
        var go = new GameObject(mesh);
        go.transform.SetParent(parent, false);
        var rot = Quaternion.LookRotation(cols[2], cols[1]);
        var sc = new Vector3[3];
        var s = new float[3];
        for (int a = 0; a < 3; a++)
        {
            float ms = b.size[a];
            s[a] = ms < 1e-4f ? 1f : size[a] / ms;
            if (ms < 1e-4f && size[a] > 1e-4f) s[a] = 1f;
        }
        // the x column of a proper rotation may point against the wanted one: mirror that axis instead
        if (Vector3.Dot(rot * Vector3.right, cols[0]) < 0) s[0] = -s[0];
        go.transform.rotation = rot;
        go.transform.localScale = new Vector3(s[0], s[1], s[2]);
        // shift so the mesh box starts at origin along U, V and N
        float minU = float.MaxValue, minV = float.MaxValue, minN = float.MaxValue;
        for (int c = 0; c < 8; c++)
        {
            var p = new Vector3((c & 1) == 0 ? b.min.x : b.max.x, (c & 2) == 0 ? b.min.y : b.max.y, (c & 4) == 0 ? b.min.z : b.max.z);
            var wp = rot * Vector3.Scale(p, go.transform.localScale);
            minU = Mathf.Min(minU, Vector3.Dot(wp, U)); minV = Mathf.Min(minV, Vector3.Dot(wp, V)); minN = Mathf.Min(minN, Vector3.Dot(wp, N));
        }
        go.transform.position = origin - U * minU - V * minV - N * minN;
        go.AddComponent<MeshFilter>().sharedMesh = k.mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = M(mat);
        go.isStatic = true;
        return go;
    }

    // single-sided planes (SM_Wall_Basic_02, SM_Window_05: one face, normal -x): place and turn the face toward 'face'
    static GameObject Plane(Transform parent, string mesh, string mat, Vector3 origin, Vector3 U, Vector3 V, Vector3 face, float w, float h)
    {
        var go = Put(parent, mesh, mat, origin, U, V, -face, w, h, 0f);
        if (!go) return null;
        var s = go.transform.localScale;
        var worldFace = -(go.transform.rotation * Vector3.right) * Mathf.Sign(s.x);
        if (Vector3.Dot(worldFace, face) < 0) go.transform.localScale = new Vector3(-s.x, s.y, s.z);
        return go;
    }

    static readonly string[] WallMats = { "M_Wall_14_Slums", "M_Wall_14_Slums", "M_Wall_10_Slums", "M_Wall_03_Slums" };
    static readonly string[] MetalMats = { "M_Metal_05", "M_Metal_05", "M_Metal_04", "M_Metal_03", "M_Metal_06" };
    static readonly string[] WoodMats = { "M_Wood_04_Slums", "M_Wood_03_Slums", "M_Wood_02_Slums", "M_Wood_05" };
    static string Pick(System.Random r, string[] a) => a[r.Next(a.Length)];

    // one wall run from a to a + along*len, height h, outward normal 'outN'; panels ~3 m, windows by chance
    // kind: 0 ground (few small windows), 1 upper (more windows, some metal patches), 2 blank
    static int Run(Transform t, System.Random r, Vector3 a, Vector3 along, Vector3 outN, float len, float y, float h, int kind, int doorAt, string wallMat)
    {
        if (len < 0.3f) return 0;
        int n = Mathf.Max(1, Mathf.RoundToInt(len / 3f)); float pw = len / n; int c = 0;
        for (int i = 0; i < n; i++)
        {
            var o = a + along * (pw * i) + Vector3.up * y;
            string mesh = "SM_Wall_Basic_01"; bool glass = false, door = i == doorAt;
            double x = r.NextDouble();
            if (door) mesh = "SM_Window_01";
            else if (kind == 0 && x < 0.45) { mesh = x < 0.15 ? "SM_Window_03" : "SM_Window_04"; glass = true; }
            else if (kind == 1 && x < 0.62) { mesh = x < 0.3 ? "SM_Window_03" : "SM_Window_04"; glass = true; }
            else if (x > 0.85) mesh = "SM_Wall_Basic_02";
            // panel faces: U along the run, V up, N inward (the textured side looks out)
            if (mesh == "SM_Wall_Basic_02") Plane(t, mesh, "M_Wall_10_Slums", o, along, Vector3.up, outN, pw, h);
            else Put(t, mesh, wallMat, o, along, Vector3.up, -outN, pw, h, 0.2f);
            c++;
            if (glass)
            {
                // fake lit (or dark) room behind the hole
                Plane(t, "SM_Window_05", r.NextDouble() < 0.4 ? "M_SlumWindow_05_SlumsLit" : "M_SlumWindow_05", o - outN * 0.35f, along, Vector3.up, outN, pw, h); c++;
            }
            if (door)
            {
                Put(t, "SM_Door", "M_Door_02_Slums", o + along * (pw * 0.5f - 0.55f) + outN * 0.02f, along, Vector3.up, -outN, 1.1f, 2.3f, 0.12f); c++;
            }
            else if (kind != 2 && r.NextDouble() < 0.22)
            {
                // a corrugated patch nailed over the plaster
                Put(t, "SM_Metal_6", Pick(r, MetalMats), o + along * (pw * 0.15f) + Vector3.up * 0.2f + outN * 0.06f, along, Vector3.up, outN, pw * 0.7f, h * 0.85f, 0.06f); c++;
            }
        }
        return c;
    }

    // mono-pitch corrugated roof over the rectangle origin + X*w + D*d, high at the D=0 edge, falling 'fall' metres
    static int Roof(Transform t, System.Random r, Vector3 origin, Vector3 X, Vector3 D, float w, float d, float y, float fall, float over)
    {
        string mat = Pick(r, MetalMats);
        int n = Mathf.CeilToInt((w + 2 * over) / 1.5f); float sw = (w + 2 * over) / n; int c = 0;
        float run = d + over; float len = Mathf.Sqrt(run * run + fall * fall);
        var down = (D * run - Vector3.up * fall).normalized;
        var nrm = Vector3.Cross(down, X).normalized; if (nrm.y < 0) nrm = -nrm;
        for (int i = 0; i < n; i++)
        {
            var o = origin + X * (sw * i - over) + Vector3.up * (y + 0.05f) - D * 0.15f;
            if (r.NextDouble() < 0.25) mat = Pick(r, MetalMats);
            Put(t, "SM_Metal_6", mat, o, X, down, nrm, sw + 0.12f, len + 0.15f, 0.06f); c++;
        }
        return c;
    }

    static float Ground(Vector3 p)
    {
        float best = float.MinValue;
        foreach (var hit in Physics.RaycastAll(new Vector3(p.x, 200f, p.z), Vector3.down, 400f, ~0, QueryTriggerInteraction.Ignore))
            if (hit.collider is TerrainCollider) best = Mathf.Max(best, hit.point.y);
        return best > float.MinValue ? best + 0.02f : 0.6f;
    }

    static List<Vector3> Npcs()
    {
        var l = new List<Vector3>();
        foreach (var a in Object.FindObjectsByType<Animator>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (a.gameObject.scene.name == "Kirkestrand") l.Add(a.transform.position);
        return l;
    }

    // ------------------------------------------------------------------ Gunnar yard
    class Shack { public string name; public Vector2 c; public float yaw; public float w, d; public int floors, doorSide, doorIdx, seed; }

    // footprints on the old Meshy shacks, trimmed to keep ~1 m from Gunnar, Hooded_Wayferer, Poor_Senile and Stern_Matriarch.
    // yaw = the way the front (side 0) looks; 90 = east (+X)
    static List<Shack> YardShacks() => new List<Shack>
    {
        new Shack { name = "Yard House North", c = new Vector2(-436.6f, -328.0f), yaw = 90f,  w = 8.6f, d = 5.6f, floors = 2, doorSide = 0, doorIdx = 1, seed = 301 },
        new Shack { name = "Yard House South", c = new Vector2(-435.0f, -340.4f), yaw = 90f,  w = 7.6f, d = 6.0f, floors = 3, doorSide = 0, doorIdx = 1, seed = 302 },
        new Shack { name = "Yard Shed",        c = new Vector2(-429.0f, -347.6f), yaw = 0f,   w = 5.6f, d = 4.6f, floors = 2, doorSide = 0, doorIdx = 0, seed = 303 },
        new Shack { name = "Yard Tenement",    c = new Vector2(-421.4f, -326.0f), yaw = 270f, w = 11.6f, d = 5.6f, floors = 3, doorSide = 0, doorIdx = 3, seed = 304 },
        new Shack { name = "Yard Stair House", c = new Vector2(-414.6f, -326.5f), yaw = 180f, w = 6.0f, d = 7.0f, floors = 2, doorSide = 0, doorIdx = 0, seed = 305 },
    };

    public static string BuildYard()
    {
        var scene = EditorSceneManager.GetSceneByName("Kirkestrand");
        if (!scene.isLoaded) return "open Kirkestrand first";
        _kit = null; _mat = null;
        DestroyOwn(scene, YardRoot);
        var root = new GameObject(YardRoot); SceneManager_Move(root, scene);
        Undo.RegisterCreatedObjectUndo(root, "Build Gunnar yard");
        var npcs = Npcs(); int pieces = 0; var log = new List<string>();
        foreach (var s in YardShacks())
        {
            pieces += BuildShack(root.transform, s, npcs, log);
        }
        // Meshy shacks off (never deleted)
        int off = 0;
        foreach (var g in scene.GetRootGameObjects())
            if (g.name == MeshyParent)
                foreach (Transform c in g.transform)
                    if (YardMeshy.Contains(c.name) && c.gameObject.activeSelf) { Undo.RecordObject(c.gameObject, "Meshy off"); c.gameObject.SetActive(false); off++; }
        EditorSceneManager.MarkSceneDirty(scene);
        return $"Gunnar yard: {YardShacks().Count} houses, {pieces} pieces, Meshy off {off}. {string.Join("; ", log)}";
    }

    public static string RemoveYard()
    {
        var scene = EditorSceneManager.GetSceneByName("Kirkestrand");
        string r = RemoveRoot(YardRoot); int on = 0;
        foreach (var g in scene.GetRootGameObjects())
            if (g.name == MeshyParent)
                foreach (Transform c in g.transform)
                    if (YardMeshy.Contains(c.name) && !c.gameObject.activeSelf) { Undo.RecordObject(c.gameObject, "Meshy on"); c.gameObject.SetActive(true); on++; }
        EditorSceneManager.MarkSceneDirty(scene);
        return r + $"; Meshy back on {on}";
    }

    static int BuildShack(Transform root, Shack s, List<Vector3> npcs, List<string> log)
    {
        var r = new System.Random(s.seed);
        var q = Quaternion.Euler(0, s.yaw, 0);
        Vector3 F = q * Vector3.forward, X = q * Vector3.right;      // front looks along F; X to the right when facing out
        var c = new Vector3(s.c.x, 0, s.c.y);
        // corner at front-left, seen from outside: walking along -X... keep it simple: corners
        Vector3 fl = c + F * (s.d * 0.5f) - X * (s.w * 0.5f);   // front-left (from inside looking out)
        Vector3 fr = fl + X * s.w, br = fr - F * s.d, bl = fl - F * s.d;
        float g = float.MinValue, gMin = float.MaxValue;
        foreach (var p in new[] { fl, fr, br, bl, c }) { float h = Ground(p); g = Mathf.Max(g, h); gMin = Mathf.Min(gMin, h); }
        foreach (var n in npcs)
        {
            var lp = Quaternion.Inverse(q) * (n - c);
            if (Mathf.Abs(lp.x) < s.w * 0.5f + 0.6f && Mathf.Abs(lp.z) < s.d * 0.5f + 0.6f) log.Add($"{s.name}: NPC close at {n:F1}");
        }
        var go = new GameObject(s.name); go.transform.SetParent(root, false);
        var t = go.transform; int cnt = 0;
        string wallMat = Pick(r, WallMats);
        float fh = 3f, y0 = g;
        for (int f = 0; f < s.floors; f++)
        {
            float y = y0 + fh * f; int kind = f == 0 ? 0 : 1;
            if (f > 0 && r.NextDouble() < 0.4) wallMat = Pick(r, WallMats);
            // front (fl -> fr, out = F), right (fr -> br, out = X), back (br -> bl, out = -F), left (bl -> fl, out = -X)
            // upper storeys jut out over the front a little more each floor (slum jetties)
            float ov = f == 0 ? 0f : 0.55f * f;
            var flo = fl + F * ov; var fro = fr + F * ov;
            cnt += Run(t, r, flo, X, F, s.w, y, fh, kind, f == 0 && s.doorSide == 0 ? s.doorIdx : -1, wallMat);
            cnt += Run(t, r, fro, -F, X, s.d + ov, y, fh, kind == 1 ? 1 : 0, -1, wallMat);
            cnt += Run(t, r, br, -X, -F, s.w, y, fh, kind == 1 ? 1 : 2, -1, wallMat);
            cnt += Run(t, r, bl, F, -X, s.d + ov, y, fh, kind == 1 ? 1 : 0, -1, wallMat);
            if (ov > 0f)
            {
                // soffit + joists under the jut
                Put(t, "SM_Wall_Basic_01", "M_Wall_10_Slums", fl + F * (ov - 0.55f) + Vector3.up * (y - 0.14f), X, F, Vector3.up, s.w, 0.6f, 0.12f); cnt++;
                string jw = Pick(r, WoodMats);
                for (float k = 0.25f; k < s.w; k += 1.2f)
                { Put(t, "SM_Wood_3", jw, fl + X * k + F * (ov - 0.9f) + Vector3.up * (y - 0.3f), F, Vector3.up, X, 1.1f, 0.15f, 0.12f); cnt++; }
            }
        }
        // plinth strip where the ground falls away
        if (g - gMin > 0.1f)
            foreach (var e in new[] { (fl, X, F, s.w), (fr, -F, X, s.d), (br, -X, -F, s.w), (bl, F, -X, s.d) })
            { Plane(t, "SM_Wall_Basic_02", "M_Wall_10_Slums", e.Item1 + Vector3.up * (gMin - 0.1f), e.Item2, Vector3.up, e.Item3, e.Item4, g - gMin + 0.1f); cnt++; }
        // roof falls toward the front or the back
        float top = y0 + fh * s.floors;
        float ovTop = s.floors > 1 ? 0.55f * (s.floors - 1) : 0f;
        fl += F * ovTop; fr += F * ovTop;
        float dTop = s.d + ovTop;
        // awning over the door, a drain pipe down a corner
        if (s.doorSide == 0 && s.doorIdx >= 0)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(s.w / 3f)); float pw = s.w / n;
            var dpos = fl - F * ovTop + X * (pw * s.doorIdx);
            if (s.floors == 1 || ovTop < 0.3f) cnt += Roof(t, r, dpos + Vector3.up * 0f, X, F, pw, 1.1f, y0 + 3.0f, 0.45f, 0.1f);
        }
        Put(t, "SM_Wood_3", "M_RustAtlas_03", br + X * 0.05f - F * 0.08f + Vector3.up * (y0 - 0.05f), Vector3.up, X, F, top - y0 + 0.6f, 0.12f, 0.12f); cnt++;
        // timber corner posts and a floor beam per storey break up the plaster boxes
        string cw = Pick(r, WoodMats);
        foreach (var (cp, ca, cb) in new[] { (fl - F * ovTop, X, F), (fr - F * ovTop, -X, F), (br, -X, -F), (bl, X, -F) })
        { Put(t, "SM_Wood_3", cw, cp - ca * 0.08f + cb * 0.02f + Vector3.up * (y0 - 0.05f), Vector3.up, ca, cb, 3.05f, 0.18f, 0.18f); cnt++; }
        for (int f = 1; f < s.floors; f++)
        {
            float ov = 0.55f * f; float yy = y0 + fh * f;
            Put(t, "SM_Wood_3", cw, fl - F * ovTop + F * (ov + 0.02f) + Vector3.up * (yy - 0.12f) - X * 0.1f, X, Vector3.up, F, s.w + 0.2f, 0.22f, 0.12f); cnt++;
        }
        bool toFront = r.NextDouble() < 0.5;
        if (toFront) cnt += Roof(t, r, bl + Vector3.up * 0, X, F, s.w, dTop, top + 0.9f, 0.9f, 0.45f);
        else cnt += Roof(t, r, fr, -X, -F, s.w, dTop, top + 0.9f, 0.9f, 0.45f);
        // the raised roof edge leaves a gap above the walls: close it with a band of planks along the high side and the two flanks
        cnt += Band(t, r, toFront ? bl : fr, toFront ? X : -X, toFront ? -F : F, s.w, top, 0.9f);
        // a wooden balcony on the top floor front, sometimes
        if (s.floors >= 2 && r.NextDouble() < 0.6)
        {
            float by = y0 + fh * (s.floors - 1);
            var bo = fl + X * (s.w * 0.25f);
            cnt += Balcony(t, r, bo, X, F, s.w * 0.5f, 1.1f, by);
        }
        var bc = go.AddComponent<BoxCollider>();
        bc.center = go.transform.InverseTransformPoint(c + Vector3.up * (y0 + top) * 0.5f);
        bc.size = new Vector3(Mathf.Abs(Vector3.Dot(X, Vector3.right)) > 0.5f ? s.w : s.d, top - y0 + 1f, Mathf.Abs(Vector3.Dot(X, Vector3.right)) > 0.5f ? s.d : s.w);
        go.isStatic = true;
        return cnt;
    }

    static int Band(Transform t, System.Random r, Vector3 a, Vector3 along, Vector3 outN, float len, float y, float h)
    {
        string mat = Pick(r, WoodMats);
        // a strip of boards closing the gap under the raised roof edge
        Put(t, "SM_Wall_Basic_01", "M_Wall_14_Slums", a + Vector3.up * y, along, Vector3.up, -outN, len, h, 0.12f);
        return 1;
    }

    // planks on beams + a railing, depth 'dep' out of the facade
    static int Balcony(Transform t, System.Random r, Vector3 a, Vector3 along, Vector3 outN, float len, float dep, float y)
    {
        string wood = Pick(r, WoodMats); int c = 0;
        // floor: plaster panel laid flat (reads as boards from below)
        Put(t, "SM_Wall_Basic_01", "M_Wall_10_Slums", a + Vector3.up * (y - 0.12f), along, outN, Vector3.up, len, dep, 0.12f); c++;
        for (float k = 0.1f; k < len; k += 1.2f)
        { Put(t, "SM_Wood_3", wood, a + along * k + Vector3.up * (y - 0.75f), outN, Vector3.up, along, dep, 0.12f, 0.1f); c++; }
        Put(t, "SM_Railing", "M_RustAtlas_03", a + outN * (dep - 0.05f) + Vector3.up * y, along, Vector3.up, outN, len, 1.0f, 0.05f); c++;
        return c;
    }

    // ------------------------------------------------------------------ upper floors over the street
    const float StreetX = -405f, Z0 = -388f, Z1 = -327f;
    const float WestOut1 = -410.4f, EastOut1 = -402.0f;     // tier 1 street face (ground facades ~ -412 / -397..-401)
    const float WestOut2 = -408.9f, EastOut2 = -403.3f;     // tier 2 leans further out (5.6 m of sky between them)
    const float Tier1Under = 4.4f, Tier1H = 3.0f, Tier2H = 2.8f;
    // where the ground facade itself has a door in the upper storey (west, z -355.3) no jetty is added
    static readonly Vector2[] WestSkip = { new Vector2(-357.6f, -353.0f) };

    public static string BuildUpper()
    {
        var scene = EditorSceneManager.GetSceneByName("Kirkestrand");
        if (!scene.isLoaded) return "open Kirkestrand first";
        var street = scene.GetRootGameObjects().FirstOrDefault(g => g.name == StreetRoot);
        if (!street) return "slums street not found";
        _kit = null; _mat = null;
        DestroyOwn(scene, UpperRoot);
        var probes = StreetColliders(street);
        var root = new GameObject(UpperRoot); SceneManager_Move(root, scene);
        Undo.RegisterCreatedObjectUndo(root, "Build slums upper floors");
        var npcs = Npcs();
        var avoid = new List<Vector3>(npcs);
        foreach (var tr in street.GetComponentsInChildren<Transform>())
            if (tr.parent && (tr.parent.name == "Lamps" || tr.parent.name == "Doors")) avoid.Add(tr.GetComponentInChildren<Renderer>() ? tr.GetComponentInChildren<Renderer>().bounds.center : tr.position);
        int pieces = 0, segs = 0, towers = 0, posts = 0, bridges = 0, infills = 0;
        var rnd = new System.Random(911);
        var made = new List<(int side, float z0, float z1, float outer, float top)>();
        try
        {
            foreach (int side in new[] { -1, 1 })
            {
                float z = Z0;
                while (z < Z1 - 2.5f)
                {
                    float len = 3f + (float)rnd.NextDouble() * 3.4f;
                    float za = z, zb = Mathf.Min(Z1, z + len);
                    z = zb + (rnd.NextDouble() < 0.35 ? 0.6f + (float)rnd.NextDouble() * 1.4f : 0.05f);
                    if (side < 0 && WestSkip.Any(s => zb > s.x && za < s.y)) continue;
                    float g = Ground(new Vector3(StreetX, 0, (za + zb) * 0.5f));
                    // the building behind at this height: facade distance at three probes, the furthest-in wins
                    float inner1 = Facade(side, za, zb, g + Tier1Under + 1.5f);
                    float ground = Facade(side, za, zb, g + 1.5f);
                    if (float.IsNaN(inner1) || float.IsNaN(ground)) continue;          // alley / no building behind
                    float out1 = side < 0 ? WestOut1 : EastOut1;
                    if (side < 0 ? out1 < ground + 0.6f : out1 > ground - 0.6f) continue; // street face would not stand out of the wall
                    var seg = new GameObject($"Jetty {(side < 0 ? "W" : "E")} {za:F0}..{zb:F0}"); seg.transform.SetParent(root.transform, false);
                    var r = new System.Random((int)(za * 13) + side * 7);
                    float yb = g + Tier1Under + (float)(r.NextDouble() * 0.5 - 0.15);
                    float inner = side < 0 ? Mathf.Min(inner1 - 0.3f, out1 - 1.2f) : Mathf.Max(inner1 + 0.3f, out1 + 1.2f);
                    inner = side < 0 ? Mathf.Max(inner, out1 - 6f) : Mathf.Min(inner, out1 + 6f);
                    pieces += Jetty(seg.transform, r, side, za, zb, inner, out1, yb, Tier1H);
                    float top = yb + Tier1H;
                    // second storey leaning further over the street on most segments
                    if (r.NextDouble() < 0.65)
                    {
                        float inner2 = Facade(side, za, zb, top + 1.5f);
                        float out2 = side < 0 ? WestOut2 : EastOut2;
                        float in2 = float.IsNaN(inner2) ? inner : (side < 0 ? Mathf.Min(inner2 - 0.3f, out2 - 1.2f) : Mathf.Max(inner2 + 0.3f, out2 + 1.2f));
                        in2 = side < 0 ? Mathf.Max(in2, out2 - 5f) : Mathf.Min(in2, out2 + 5f);
                        pieces += Jetty(seg.transform, r, side, za + 0.1f, zb - 0.1f, in2, out2, top, Tier2H);
                        top += Tier2H;
                        // a narrow tower out of the roofs now and then
                        if (r.NextDouble() < 0.35 && zb - za > 3.4f)
                        {
                            float tz = za + 0.6f + (float)r.NextDouble() * (zb - za - 3.6f);
                            float tx = side < 0 ? out2 - 3.4f : out2 + 0.4f;
                            pieces += Tower(seg.transform, r, new Vector3(tx, 0, tz), top, 3f, 2.8f + (float)r.NextDouble() * 1.6f);
                            towers++;
                        }
                    }
                    made.Add((side, za, zb, out1, top));
                    // lean-to shops / stores built under the overhang, on part of the segments, clear of doors, lamps and NPCs
                    if (Mathf.Abs(out1 - ground) > 1.4f && r.NextDouble() < 0.7)
                    {
                        float ia = za + 0.2f, ib = zb - 0.2f;
                        float face = out1 + side * 0.45f;   // a little inside the jetty's street face
                        float xa = Mathf.Min(ground, face) - 0.8f, xb = Mathf.Max(ground, face) + 0.8f;
                        foreach (var a in avoid)
                        {
                            if (a.x < xa || a.x > xb) continue;
                            if (a.z < ia - 1.3f || a.z > ib + 1.3f) continue;
                            // keep the longer free part
                            if (a.z - ia > ib - a.z) ib = Mathf.Min(ib, a.z - 1.3f); else ia = Mathf.Max(ia, a.z + 1.3f);
                        }
                        if (ib - ia >= 2.4f)
                        {
                            pieces += Infill(seg.transform, r, side, ia, ib, ground, face, g, yb - 0.35f);
                            infills++;
                        }
                    }
                    // posts under a deep overhang (more than 2.2 m beyond the ground facade), clear of doors, lamps and NPCs
                    float over = Mathf.Abs(out1 - ground);
                    if (over > 2.2f)
                        for (float pz = za + 0.4f; pz <= zb - 0.3f; pz += Mathf.Max(2.4f, (zb - za - 0.7f) / Mathf.Max(1, Mathf.Round((zb - za) / 3f))))
                        {
                            var pp = new Vector3(out1 - side * 0.12f, 0, pz);
                            if (avoid.Any(a => new Vector2(a.x - pp.x, a.z - pp.z).magnitude < 1.4f)) continue;
                            pieces += Post(seg.transform, r, pp, g, yb); posts++;
                        }
                    segs++;
                }
            }
            // plank bridges between facing tier-1 jetties
            var pairs = new List<(float z, float wo, float eo)>();
            foreach (var w0 in made.Where(m => m.side < 0))
                foreach (var e0 in made.Where(m => m.side > 0))
                {
                    float a0 = Mathf.Max(w0.z0, e0.z0), a1 = Mathf.Min(w0.z1, e0.z1);
                    if (a1 - a0 >= 2.2f) pairs.Add(((a0 + a1) * 0.5f, w0.outer, e0.outer));
                }
            var chosen = new List<(float z, float wo, float eo)>();
            foreach (var p in pairs.OrderBy(p => Mathf.Abs(p.z + 362f)).Concat(pairs.OrderBy(p => Mathf.Abs(p.z + 340f))))
                if (chosen.Count < 2 && chosen.All(c => Mathf.Abs(c.z - p.z) > 12f)) chosen.Add(p);
            foreach (var p in chosen)
            {
                float bz = p.z;
                var br = new GameObject($"Bridge {bz:F0}"); br.transform.SetParent(root.transform, false);
                float g = Ground(new Vector3(StreetX, 0, bz));
                pieces += Bridge(br.transform, new System.Random((int)bz), new Vector3(p.wo, g + Tier1Under + 0.05f, bz), new Vector3(p.eo, g + Tier1Under + 0.05f, bz));
                bridges++;
            }
        }
        finally { foreach (var p in probes) Object.DestroyImmediate(p); }
        EditorSceneManager.MarkSceneDirty(scene);
        return $"upper floors: {segs} jetty segments, {towers} towers, {posts} posts, {bridges} bridges, {infills} ground lean-tos, {pieces} pieces";
    }

    // the street's own meshes get temporary colliders on layer 30 so the facades can be measured exactly
    const int ProbeLayer = 30;
    static List<GameObject> StreetColliders(GameObject street)
    {
        var l = new List<GameObject>();
        foreach (var mf in street.GetComponentsInChildren<MeshFilter>())
        {
            if (!mf.sharedMesh) continue; var n = mf.sharedMesh.name;
            if (n.Contains("_LOD") && !n.EndsWith("LOD0")) continue;
            if (n.StartsWith("SM_Trash") || n.StartsWith("SM_Stone_") || n.Contains("Floor") || n.Contains("Cloth")) continue;
            var mr = mf.GetComponent<MeshRenderer>(); if (!mr || !mr.enabled) continue;
            var b = mr.bounds; if (b.size.y < 1.2f && b.size.x < 1.2f && b.size.z < 1.2f) continue;
            var go = new GameObject("_probe") { hideFlags = HideFlags.HideAndDontSave, layer = ProbeLayer };
            go.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation); go.transform.localScale = mf.transform.lossyScale;
            go.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh; l.Add(go);
        }
        Physics.SyncTransforms();
        return l;
    }

    // x of the nearest facade on 'side' at height y over z0..z1 (the deepest of 3 probes), NaN when open
    static float Facade(int side, float z0, float z1, float y)
    {
        bool bf = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = true;
        float best = float.NaN; int hits = 0;
        foreach (var z in new[] { z0 + 0.4f, (z0 + z1) * 0.5f, z1 - 0.4f })
        {
            if (Physics.Raycast(new Vector3(StreetX, y, z), side < 0 ? Vector3.left : Vector3.right, out var h, 14f, 1 << ProbeLayer))
            { hits++; best = float.IsNaN(best) ? h.point.x : (side < 0 ? Mathf.Min(best, h.point.x) : Mathf.Max(best, h.point.x)); }
        }
        Physics.queriesHitBackfaces = bf;
        return hits >= 2 ? best : float.NaN;
    }

    // a closed storey box between the facade (inner) and the street face (outer), z0..z1, from y up h metres
    static int Jetty(Transform t, System.Random r, int side, float z0, float z1, float inner, float outer, float y, float h)
    {
        int c = 0; string wall = Pick(r, WallMats);
        var Zd = Vector3.forward; var Out = side < 0 ? Vector3.right : Vector3.left;   // toward the street
        float len = z1 - z0, dep = Mathf.Abs(outer - inner);
        var face0 = new Vector3(outer, 0, z0);
        // street face, a door now and then (onto nothing - it is a slum) - no: only windows
        c += Run(t, r, face0, Zd, Out, len, y, h, 1, -1, wall);
        // flanks from the facade out to the street face
        c += Run(t, r, new Vector3(inner, 0, z0), Out, -Zd, dep, y, h, 1, -1, wall);
        c += Run(t, r, new Vector3(outer, 0, z1), -Out, Zd, dep, y, h, 1, -1, wall);
        // underside: a flat plaster soffit with joists showing
        Put(t, "SM_Wall_Basic_01", "M_Wall_10_Slums", new Vector3(inner, y - 0.18f, z0), Zd, Out, Vector3.up, len, dep, 0.12f);
        c++;
        string wood = Pick(r, WoodMats);
        for (float k = 0.3f; k < len; k += 1.1f)
        {
            Put(t, "SM_Wood_3", wood, new Vector3(inner, y - 0.32f, z0 + k), Out, Vector3.up, Zd, dep + 0.25f, 0.16f, 0.12f); c++;
            // diagonal strut down to the facade
            if (k % 2.2f < 1.1f)
            {
                var from = new Vector3(inner + (side < 0 ? 0.05f : -0.05f), y - 1.6f, z0 + k);
                var to = new Vector3(Mathf.Lerp(inner, outer, 0.75f), y - 0.3f, z0 + k);
                var dir = (to - from).normalized; var up = Vector3.Cross(Zd, dir).normalized; if (up.y < 0) up = -up;
                Put(t, "SM_Wood_3", wood, from, dir, up, Zd, (to - from).magnitude, 0.12f, 0.1f); c++;
            }
        }
        // roof falling toward the street
        c += Roof(t, r, new Vector3(inner, 0, z1), -Zd, Out, len, dep, y + h + 0.7f, 0.7f, 0.35f);
        c += Band(t, r, new Vector3(inner, 0, z0), Zd, -Out, len, y + h, 0.7f);
        return c;
    }

    // a closed ground-floor box from the old facade out to 'face', z0..z1, from the ground g up to 'top'
    static int Infill(Transform t, System.Random r, int side, float z0, float z1, float wallX, float face, float g, float top)
    {
        int c = 0; string wall = Pick(r, WallMats);
        var Zd = Vector3.forward; var Out = side < 0 ? Vector3.right : Vector3.left;
        float len = z1 - z0, dep = Mathf.Abs(face - wallX) + 0.3f, inner = wallX - (side < 0 ? 0.3f : -0.3f), h = top - g;
        var go = new GameObject("Lean-to"); go.transform.SetParent(t, false); var tt = go.transform;
        // shop front: windows (shutters) and a door that leads nowhere visible
        c += Run(tt, r, new Vector3(face, 0, z0), Zd, Out, len, g, h, 0, len > 3.5f && r.NextDouble() < 0.6 ? 0 : -1, wall);
        c += Run(tt, r, new Vector3(inner, 0, z0), Out, -Zd, dep, g, h, 2, -1, wall);
        c += Run(tt, r, new Vector3(face, 0, z1), -Out, Zd, dep, g, h, 2, -1, wall);
        var col = go.AddComponent<BoxCollider>();
        col.center = new Vector3((face + inner) * 0.5f, g + h * 0.5f, (z0 + z1) * 0.5f); col.size = new Vector3(dep, h, len);
        return c;
    }

    static int Tower(Transform t, System.Random r, Vector3 corner, float y, float w, float h)
    {
        int c = 0; string wall = Pick(r, WallMats);
        var X = Vector3.right; var Z = Vector3.forward;
        var a = corner; var b = a + X * w; var cc = b + Z * w; var d = a + Z * w;
        c += Run(t, r, a, X, -Z, w, y, h, 1, -1, wall);
        c += Run(t, r, b, Z, X, w, y, h, 1, -1, wall);
        c += Run(t, r, cc, -X, Z, w, y, h, 1, -1, wall);
        c += Run(t, r, d, -Z, -X, w, y, h, 1, -1, wall);
        c += Roof(t, r, a, X, Z, w, w, y + h + 0.8f, 0.8f, 0.4f);
        c += Band(t, r, a, X, -Z, w, y + h, 0.8f);
        return c;
    }

    static int Post(Transform t, System.Random r, Vector3 p, float g, float top)
    {
        var go = Put(t, "SM_Wood_3", Pick(r, WoodMats), new Vector3(p.x - 0.11f, g - 0.05f, p.z - 0.11f), Vector3.up, Vector3.forward, Vector3.right, top - g, 0.22f, 0.22f);
        if (go) { var bc = new GameObject("Post Collider"); bc.transform.SetParent(t, false); bc.transform.position = new Vector3(p.x, (g + top) * 0.5f, p.z); var col = bc.AddComponent<BoxCollider>(); col.size = new Vector3(0.3f, top - g, 0.3f); }
        return 1;
    }

    static int Bridge(Transform t, System.Random r, Vector3 a, Vector3 b)
    {
        int c = 0; var X = (b - a); float len = X.magnitude; X /= len; var Z = Vector3.forward; string wood = Pick(r, WoodMats);
        // deck, two stringers, railings both sides
        Put(t, "SM_Wall_Basic_01", "M_Wall_10_Slums", a - Z * 0.65f, X, Z, Vector3.up, len, 1.3f, 0.1f); c++;
        foreach (var s in new[] { -0.6f, 0.6f })
        { Put(t, "SM_Wood_3", wood, a + Z * s - Vector3.up * 0.25f - Z * 0.06f, X, Vector3.up, Z, len, 0.22f, 0.12f); c++; }
        Put(t, "SM_Railing", "M_RustAtlas_03", a - Z * 0.62f + Vector3.up * 0.05f, X, Vector3.up, Z, len, 1.0f, 0.05f); c++;
        Put(t, "SM_Railing", "M_RustAtlas_03", a + Z * 0.58f + Vector3.up * 0.05f, X, Vector3.up, Z, len, 1.0f, 0.05f); c++;
        return c;
    }

    // ------------------------------------------------------------------ helpers
    static void SceneManager_Move(GameObject go, UnityEngine.SceneManagement.Scene scene)
    {
        if (go.scene != scene) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
    }

    // only our own roots are ever destroyed (a rebuild replaces the previous build of the same addition)
    static void DestroyOwn(UnityEngine.SceneManagement.Scene scene, string name)
    {
        foreach (var g in scene.GetRootGameObjects()) if (g.name == name) Undo.DestroyObjectImmediate(g);
    }

    public static string RemoveRoot(string name)
    {
        var scene = EditorSceneManager.GetSceneByName("Kirkestrand");
        int n = 0;
        foreach (var g in scene.GetRootGameObjects()) if (g.name == name && g.activeSelf) { Undo.RecordObject(g, "Addition off"); g.SetActive(false); n++; }
        EditorSceneManager.MarkSceneDirty(scene);
        return $"{name}: switched off ({n})";
    }
}
