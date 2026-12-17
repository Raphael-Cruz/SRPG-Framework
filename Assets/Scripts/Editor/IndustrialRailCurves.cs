using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Industrial street rails: the two straight lines of SM_Rail_Back (Kirkestrand scene) turn north at both ends,
/// following the user's Rail_Spline guides but as clean, mirrored 90-degree curves of the same radius.
/// Every rail of every curve is its own object (bent copy of the SM_Rail_Back mesh, saved as an asset);
/// the straight legs going north are plain SM_Rail_Back prefab instances. Root: "Rail Curves (from splines)".
/// </summary>
public static class IndustrialRailCurves
{
    const string Root = "Rail Curves (from splines)";
    const string MeshDir = "Assets/Art/IndustrialRebuild/RailMeshes";
    const string RailPrefab = "Assets/LeartesStudios/Dark_Fantasy_Church/HDRP/Art/Prefabs/SM_Rail_Back.prefab";
    const float R = 7f;           // centre-line radius of both curves
    const float PivotY = 2.53f;   // same height as the straight pieces

    [MenuItem("SRPG/Additions/Industrial - Rail Curves (from splines) - Build")]
    public static void BuildMenu() { Debug.Log("[RailCurves] " + Build()); }

    public static string Build()
    {
        var sc = UnityEngine.SceneManagement.SceneManager.GetSceneByName("Kirkestrand");
        var log = new System.Text.StringBuilder();
        var old = sc.GetRootGameObjects().FirstOrDefault(g => g.name == Root);
        if (old) Undo.DestroyObjectImmediate(old);   // only this builder's own root
        if (!AssetDatabase.IsValidFolder(MeshDir)) AssetDatabase.CreateFolder("Assets/Art/IndustrialRebuild", "RailMeshes");

        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(RailPrefab);
        var src = pf.GetComponentInChildren<MeshFilter>().sharedMesh;
        var mat = GameObject.Find("SM_Rail_Back (7)").GetComponentInChildren<MeshRenderer>().sharedMaterial;

        var root = new GameObject(Root);
        Undo.RegisterCreatedObjectUndo(root, "Rail curves");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, sc);

        // East end: the last straight pieces are shortened so the curve starts inside the yard, past the gate.
        float eastStart = -197f;
        foreach (var n in new[] { "SM_Rail_Back (7)", "SM_Rail_Back (11)" }) log.Append(Shorten(n, eastStart));
        float zN = GameObject.Find("SM_Rail_Back (7)").transform.position.z, zS = GameObject.Find("SM_Rail_Back (11)").transform.position.z;
        var east = Group(root.transform, "East Curve (north)");
        Curve(east, "East", src, mat, eastStart, (zN + zS) / 2f, new[] { zN, zS }, +1, -281f, log);

        // West end: starts where the southern straight ends; the northern line gets a short straight filler.
        float wzN = GameObject.Find("SM_Rail_Back (12)").transform.position.z, wzS = GameObject.Find("SM_Rail_Back (13)").transform.position.z;
        float westStart = GameObject.Find("SM_Rail_Back (13)").GetComponentInChildren<Renderer>().bounds.min.x;
        float northEnd = GameObject.Find("SM_Rail_Back (12)").GetComponentInChildren<Renderer>().bounds.min.x;
        var west = Group(root.transform, "West Curve (north)");
        if (northEnd - westStart > 0.05f) Straight(west, "West Rail North Filler", pf, new Vector3(westStart, PivotY, wzN), 90f, northEnd - westStart, src);
        Curve(west, "West", src, mat, westStart, (wzN + wzS) / 2f, new[] { wzN, wzS }, -1, -293.7f, log);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(sc);
        return log.ToString();
    }

    static Transform Group(Transform p, string n)
    {
        var g = new GameObject(n); Undo.RegisterCreatedObjectUndo(g, "Rail curves"); g.transform.SetParent(p, false); return g.transform;
    }

    static string Shorten(string name, float endX)
    {
        var t = GameObject.Find(name).transform; var r = t.GetComponentInChildren<Renderer>();
        float minX = r.bounds.min.x, maxX = r.bounds.max.x;
        if (Mathf.Abs(maxX - endX) < 0.02f) return name + " already ends at " + endX + "\n";
        Undo.RecordObject(t, "Rail curves");
        float len = endX - minX; float s = t.localScale.z * len / (maxX - minX);
        t.localScale = new Vector3(t.localScale.x, t.localScale.y, s);
        var b = r.bounds; // refresh
        t.position += new Vector3(minX - r.bounds.min.x, 0, 0);
        return $"{name}: shortened to {len:F2} m (ends x {endX})\n";
    }

    /// <param name="dir">+1 east end (track heads +x, turns left to north); -1 west end (heads -x, turns right to north).</param>
    static void Curve(Transform parent, string side, Mesh src, Material mat, float xs, float zc, float[] railZ, int dir, float endZ, System.Text.StringBuilder log)
    {
        var sb = src.bounds; float zmin = sb.min.z, zmax = sb.max.z;
        src = Subdivide(src, 0.3f);   // long faces would bend as straight chords (kinks)
        var v = src.vertices; var nrm = src.normals;
        var cx = xs; var cz = zc + R;
        for (int k = 0; k < railZ.Length; k++)
        {
            float d = railZ[k] - zc;      // + north
            float rho = R - d;            // north rail is the inner one at both ends
            string rn = k == 0 ? "North" : "South";
            // path point / mesh-forward tangent / right normal for angle a (0 at the street, pi/2 at the north leg)
            System.Func<float, Vector3> P = a => new Vector3(cx + dir * rho * Mathf.Sin(a), PivotY, cz - rho * Mathf.Cos(a));
            System.Func<float, Vector3> F = a => dir > 0 ? new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) : new Vector3(Mathf.Cos(a), 0, -Mathf.Sin(a));
            // mesh local +z always runs toward the street-side (east-going) direction of the straight pieces,
            // so the rail head stays on the same side: west curve is walked from the north leg down to the street.
            var piv = P(Mathf.PI / 4f);
            var nv = new Vector3[v.Length]; var nn = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                float f = (v[i].z - zmin) / (zmax - zmin);
                float a = dir > 0 ? f * Mathf.PI / 2f : (1f - f) * Mathf.PI / 2f;
                var T = F(a); var right = new Vector3(T.z, 0, -T.x);
                nv[i] = P(a) + right * v[i].x + Vector3.up * v[i].y - piv;
                var n0 = nrm[i]; nn[i] = (right * n0.x + Vector3.up * n0.y + T * n0.z).normalized;
            }
            var m = Object.Instantiate(src); m.name = $"Rail_Curve_{side}_{rn}";
            m.vertices = nv; m.normals = nn; m.RecalculateTangents(); m.RecalculateBounds();
            var path = AssetDatabase.GenerateUniqueAssetPath($"{MeshDir}/{m.name}.asset");
            AssetDatabase.CreateAsset(m, path);
            var go = new GameObject($"{side} Rail {rn} (curve)");
            Undo.RegisterCreatedObjectUndo(go, "Rail curves");
            go.transform.SetParent(parent, false); go.transform.position = piv;
            go.AddComponent<MeshFilter>().sharedMesh = m;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.AddComponent<MeshCollider>().sharedMesh = m;
            GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(GameObject.Find("SM_Rail_Back (7)")));
            // straight leg north
            var top = P(Mathf.PI / 2f);
            float len = endZ - top.z;
            if (len > 0.3f) Straight(parent, $"{side} Rail {rn} (north leg)", AssetDatabase.LoadAssetAtPath<GameObject>(RailPrefab), new Vector3(top.x, PivotY, dir > 0 ? top.z : endZ), dir > 0 ? 0f : 180f, len, src);   // west pieces run north->south (rot 180), so they start at the far end
            log.Append($"{side} {rn}: curve radius {rho:F2} m, north leg {len:F1} m\n");
        }
    }

    /// <summary>Splits every triangle longer than maxZ along the rail (z) at its longest-z edge until none is; shared edges
    /// share the new vertex so there are no cracks. Positions, normals, uv and uv2 are interpolated.</summary>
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

    /// <summary>One SM_Rail_Back instance stretched/shrunk along its length to cover [start, start+len] in its heading.</summary>
    static void Straight(Transform parent, string name, GameObject pf, Vector3 start, float rotY, float len, Mesh src)
    {
        var sb = src.bounds; float s = len / sb.size.z;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent.gameObject.scene);
        Undo.RegisterCreatedObjectUndo(go, "Rail curves");
        go.transform.SetParent(parent, false); go.name = name;
        go.transform.rotation = Quaternion.Euler(0, rotY, 0);
        go.transform.localScale = new Vector3(1, 1, s);
        var fwd = go.transform.forward;
        go.transform.position = start + fwd * (-sb.min.z * s);
    }
}
