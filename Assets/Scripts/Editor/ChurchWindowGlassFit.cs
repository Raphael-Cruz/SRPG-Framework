// SM_Church_C_Window_Large: the pack's glass is a plain rectangle that sticks out above the pointed arch (2026-12-20).
// This makes a copy of the mesh whose glass is clipped to the inside of the frame: the frame's inner outline is
// measured with rays in the glass plane, its convex hull is the window shape, and every glass triangle is clipped
// to it (UVs, normals, tangents interpolated). Frame and wood parts are copied unchanged. The FBX is untouched;
// instances in the open scenes are switched to the new mesh (undoable, the scene is not saved).
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class ChurchWindowGlassFit
{
    const string Fbx = "Assets/LeartesStudios/Abandoned Village/Art/Meshes/Structure/SM_Church_C_Window_Large.fbx";
    const string OutDir = "Assets/Art/Props/Church Window";
    const string MeshPath = OutDir + "/SM_Church_C_Window_Large_GlassFit.asset";
    const string PrefabPath = OutDir + "/SM_Church_C_Window_Large_GlassFit.prefab";
    const int GlassSub = 1;
    const float Tuck = 0.02f;   // glass goes this far under the frame

    [MenuItem("SRPG/Additions/Church Window Large - Fit Glass To Arch")]
    public static void Menu() { Debug.Log("[ChurchWindowGlassFit] " + Build()); }

    struct V { public Vector3 p, n; public Vector4 t; public Vector2 uv, uv2; }
    static V Lerp(V a, V b, float k) => new V {
        p = Vector3.Lerp(a.p, b.p, k), n = Vector3.Lerp(a.n, b.n, k).normalized, t = Vector4.Lerp(a.t, b.t, k),
        uv = Vector2.Lerp(a.uv, b.uv, k), uv2 = Vector2.Lerp(a.uv2, b.uv2, k) };

    public static string Build()
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        var smf = src ? src.GetComponentInChildren<MeshFilter>(true) : null;
        var sm = smf ? smf.sharedMesh : null;
        if (!sm || sm.subMeshCount != 3) return "source mesh not as expected";
        var mats = smf.GetComponent<MeshRenderer>().sharedMaterials;

        var pos = sm.vertices; var nor = sm.normals; var tan = sm.tangents; var uv = sm.uv; var uv2 = sm.uv2;
        bool hasT = tan.Length == pos.Length, hasUv2 = uv2.Length == pos.Length;
        V Get(int i) => new V { p = pos[i], n = nor[i], t = hasT ? tan[i] : Vector4.zero, uv = uv[i], uv2 = hasUv2 ? uv2[i] : Vector2.zero };

        // --- glass plane (x) and extent
        var gIdx = sm.GetTriangles(GlassSub);
        float gx = gIdx.Average(i => pos[i].x);
        float y0 = gIdx.Min(i => pos[i].y), y1 = gIdx.Max(i => pos[i].y);
        float zMin = gIdx.Min(i => pos[i].z), zMax = gIdx.Max(i => pos[i].z);
        float zc = (zMin + zMax) * 0.5f;

        // --- frame collider (everything but the glass) to measure the inner outline
        var fm = new Mesh(); fm.vertices = pos;
        fm.triangles = Enumerable.Range(0, sm.subMeshCount).Where(s => s != GlassSub).SelectMany(s => sm.GetTriangles(s)).ToArray();
        var probe = new GameObject("~ChurchWindowProbe"); probe.hideFlags = HideFlags.HideAndDontSave;
        var col = probe.AddComponent<MeshCollider>(); col.sharedMesh = fm;
        var pts = new List<Vector2>();   // (z, y) in the glass plane
        try
        {
            for (float y = y0 + 0.01f; y <= y1 + 0.3f; y += 0.01f)
                foreach (float dir in new[] { 1f, -1f })
                {
                    var o = new Vector3(gx, y, zc + dir * 0.06f);
                    if (col.Raycast(new Ray(o, new Vector3(0, 0, dir)), out var hit, 3f)) pts.Add(new Vector2(hit.point.z, y));
                }
            // apex: ray straight up from above the highest side hits
            float top = pts.Count > 0 ? pts.Max(q => q.y) : y1;
            foreach (float dz in new[] { -0.03f, 0f, 0.03f })
                if (col.Raycast(new Ray(new Vector3(gx, top - 0.2f, zc + dz), Vector3.up), out var hit, 2f)) pts.Add(new Vector2(zc + dz, hit.point.y));
        }
        finally { Object.DestroyImmediate(probe); Object.DestroyImmediate(fm); }
        if (pts.Count < 20) return "could not measure the frame outline (" + pts.Count + " hits)";
        // bottom corners of the original glass
        pts.Add(new Vector2(zMin, y0)); pts.Add(new Vector2(zMax, y0));

        var hull = Hull(pts);
        var cen = new Vector2(hull.Average(q => q.x), hull.Average(q => q.y));
        for (int i = 0; i < hull.Count; i++) { var d = (hull[i] - cen).normalized; hull[i] += d * Tuck; }

        // --- new mesh: copy all parts, clip the glass
        var vs = new List<V>(); var subs = new List<List<int>>();
        for (int s = 0; s < sm.subMeshCount; s++)
        {
            var tri = new List<int>(); subs.Add(tri);
            var idx = sm.GetTriangles(s);
            for (int i = 0; i < idx.Length; i += 3)
            {
                var poly = new List<V> { Get(idx[i]), Get(idx[i + 1]), Get(idx[i + 2]) };
                if (s == GlassSub) poly = Clip(poly, hull, cen);
                if (poly.Count < 3) continue;
                int b = vs.Count; vs.AddRange(poly);
                for (int k = 1; k + 1 < poly.Count; k++) { tri.Add(b); tri.Add(b + k); tri.Add(b + k + 1); }
            }
        }

        if (!AssetDatabase.IsValidFolder(OutDir)) AssetDatabase.CreateFolder("Assets/Art/Props", "Church Window");
        var m = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        bool isNew = !m; if (isNew) m = new Mesh();
        m.Clear(); m.name = "SM_Church_C_Window_Large_GlassFit";
        m.indexFormat = vs.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        m.SetVertices(vs.Select(q => q.p).ToList()); m.SetNormals(vs.Select(q => q.n).ToList());
        m.SetUVs(0, vs.Select(q => q.uv).ToList());
        if (hasUv2) m.SetUVs(1, vs.Select(q => q.uv2).ToList());
        if (hasT) m.SetTangents(vs.Select(q => q.t).ToList());
        m.subMeshCount = subs.Count;
        for (int s = 0; s < subs.Count; s++) m.SetTriangles(subs[s], s);
        if (!hasT) m.RecalculateTangents();
        m.RecalculateBounds();
        if (isNew) AssetDatabase.CreateAsset(m, MeshPath); else EditorUtility.SetDirty(m);

        // prefab with the pack's materials
        var root = new GameObject("SM_Church_C_Window_Large_GlassFit");
        root.AddComponent<MeshFilter>().sharedMesh = m;
        root.AddComponent<MeshRenderer>().sharedMaterials = mats;
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();

        // switch instances in the open scenes
        int swapped = 0;
        for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
        {
            var sc = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i); if (!sc.isLoaded) continue;
            foreach (var r in sc.GetRootGameObjects())
                foreach (var f in r.GetComponentsInChildren<MeshFilter>(true))
                    if (f.sharedMesh == sm)
                    {
                        Undo.RecordObject(f, "Church window glass fit"); f.sharedMesh = m;
                        var mc = f.GetComponent<MeshCollider>();
                        if (mc && mc.sharedMesh == sm) { Undo.RecordObject(mc, "Church window glass fit"); mc.sharedMesh = m; }
                        swapped++;
                    }
        }
        return $"outline {hull.Count} pts, glass {sm.GetTriangles(GlassSub).Length / 3} -> {subs[GlassSub].Count / 3} tris; {swapped} instance(s) switched (scene not saved)";
    }

    // convex hull (monotone chain), counter-clockwise
    static List<Vector2> Hull(List<Vector2> p)
    {
        var s = p.Distinct().OrderBy(q => q.x).ThenBy(q => q.y).ToList();
        if (s.Count < 3) return s;
        var h = new List<Vector2>();
        float Cr(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);
        foreach (var q in s) { while (h.Count >= 2 && Cr(h[h.Count - 2], h[h.Count - 1], q) <= 0) h.RemoveAt(h.Count - 1); h.Add(q); }
        int lo = h.Count + 1;
        for (int i = s.Count - 2; i >= 0; i--) { var q = s[i]; while (h.Count >= lo && Cr(h[h.Count - 2], h[h.Count - 1], q) <= 0) h.RemoveAt(h.Count - 1); h.Add(q); }
        h.RemoveAt(h.Count - 1);
        return h;
    }

    // Sutherland-Hodgman against the convex outline, in the (z, y) plane
    static List<V> Clip(List<V> poly, List<Vector2> hull, Vector2 cen)
    {
        for (int e = 0; e < hull.Count && poly.Count > 0; e++)
        {
            Vector2 a = hull[e], b = hull[(e + 1) % hull.Count];
            var nrm = new Vector2(-(b.y - a.y), b.x - a.x);
            if (Vector2.Dot(cen - a, nrm) < 0) nrm = -nrm;   // inside is where the centre is
            float D(V v) => Vector2.Dot(new Vector2(v.p.z, v.p.y) - a, nrm);
            var outp = new List<V>();
            for (int i = 0; i < poly.Count; i++)
            {
                var c = poly[i]; var pr = poly[(i + poly.Count - 1) % poly.Count];
                float dc = D(c), dp = D(pr);
                if (dc >= 0) { if (dp < 0) outp.Add(Lerp(pr, c, dp / (dp - dc))); outp.Add(c); }
                else if (dp >= 0) outp.Add(Lerp(pr, c, dp / (dp - dc)));
            }
            poly = outp;
        }
        return poly;
    }
}
