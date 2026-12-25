using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Splines;

/// <summary>
/// A flat water surface whose outline is a closed spline (lake, pond, flooded yard). Move, add or remove knots in
/// the Spline tool and the mesh follows. The mesh is made in the Editor and saved with the scene, so the build only
/// renders it. Put <see cref="WaterSurface"/> on the same object so the player stops at the bank.
/// The water level is this object's Y; the spline's own Y values are ignored.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(SplineContainer), typeof(MeshFilter), typeof(MeshRenderer))]
public class SplineWaterSurface : MonoBehaviour
{
    [Tooltip("Metres between outline samples on curved segments (linear segments use their knots only).")]
    [Min(0.25f)] public float sampleStep = 1.5f;
    [Tooltip("World metres per UV unit (M_NormalWater in Kirkestrand: a few hundred).")]
    [Min(1f)] public float uvSize = 400f;

    [SerializeField, HideInInspector] Mesh _mesh;

#if UNITY_EDITOR
    SplineContainer _box;

    void OnEnable()
    {
        _box = GetComponent<SplineContainer>();
        Spline.Changed += OnSplineChanged;
        if (!Application.isPlaying && (_mesh == null || GetComponent<MeshFilter>().sharedMesh != _mesh)) Rebuild();
    }

    void OnDisable() { Spline.Changed -= OnSplineChanged; }

    void OnValidate() { if (!Application.isPlaying && isActiveAndEnabled) UnityEditor.EditorApplication.delayCall += () => { if (this != null) Rebuild(); }; }

    void OnSplineChanged(Spline s, int knot, SplineModification m)
    {
        if (Application.isPlaying || _box == null) return;
        foreach (Spline own in _box.Splines) if (own == s) { Rebuild(); return; }
    }

    /// <summary>Rebuilds the mesh from the spline (Editor only; the mesh is saved with the scene).</summary>
    [ContextMenu("Rebuild Water Mesh")]
    public void Rebuild()
    {
        if (_box == null) _box = GetComponent<SplineContainer>();
        if (_mesh == null) { _mesh = new Mesh { name = name + " (water)" }; }
        _mesh.Clear();

        var verts = new List<Vector3>();
        var tris = new List<int>();
        foreach (Spline s in _box.Splines)
        {
            List<Vector2> poly = Outline(s);
            if (poly.Count < 3) continue;
            int b = verts.Count;
            foreach (Vector2 p in poly) verts.Add(new Vector3(p.x, 0f, p.y));
            foreach (int i in Triangulate(poly)) tris.Add(b + i);
        }
        var uv = new List<Vector2>(verts.Count);
        var nrm = new List<Vector3>(verts.Count);
        var tan = new List<Vector4>(verts.Count);
        foreach (Vector3 v in verts)
        {
            Vector3 w = transform.TransformPoint(v);
            uv.Add(new Vector2(w.x, w.z) / uvSize);
            nrm.Add(Vector3.up);
            tan.Add(new Vector4(1f, 0f, 0f, -1f));
        }
        _mesh.indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        _mesh.SetVertices(verts);
        _mesh.SetTriangles(tris, 0);
        _mesh.SetUVs(0, uv);
        _mesh.SetNormals(nrm);
        _mesh.SetTangents(tan);
        _mesh.RecalculateBounds();
        GetComponent<MeshFilter>().sharedMesh = _mesh;
        var mc = GetComponent<MeshCollider>();
        if (mc != null) { mc.sharedMesh = null; mc.sharedMesh = _mesh; }
        UnityEditor.EditorUtility.SetDirty(this);
        UnityEditor.EditorUtility.SetDirty(GetComponent<MeshFilter>());
    }

    // the spline in this object's space, flattened to XZ, sampled on curved segments, counter-clockwise
    List<Vector2> Outline(Spline s)
    {
        var pts = new List<Vector2>();
        int n = s.Count;
        if (n < 3) return pts;
        for (int i = 0; i < n; i++)
        {
            BezierCurve c = s.GetCurve(i);
            bool straight = math_len(c.Tangent0) < 1e-4f && math_len(c.Tangent1) < 1e-4f;
            float len = Vector3.Distance((Vector3)c.P0, (Vector3)c.P3);
            int steps = straight ? 1 : Mathf.Max(1, Mathf.CeilToInt(len / sampleStep));
            for (int k = 0; k < steps; k++)
            {
                Vector3 p = (Vector3)CurveUtility.EvaluatePosition(c, k / (float)steps);
                var q = new Vector2(p.x, p.z);
                if (pts.Count == 0 || (pts[pts.Count - 1] - q).sqrMagnitude > 1e-4f) pts.Add(q);
            }
            if (!s.Closed && i == n - 2) break;
        }
        if (pts.Count > 1 && (pts[0] - pts[pts.Count - 1]).sqrMagnitude < 1e-4f) pts.RemoveAt(pts.Count - 1);
        if (Area(pts) < 0f) pts.Reverse();
        return pts;
    }

    static float math_len(Unity.Mathematics.float3 v) => Unity.Mathematics.math.length(v);
#endif

    static float Area(List<Vector2> p)
    {
        float a = 0f;
        for (int i = 0, j = p.Count - 1; i < p.Count; j = i++) a += p[j].x * p[i].y - p[i].x * p[j].y;
        return a * 0.5f;
    }

    // ear clipping on a simple counter-clockwise polygon; returns triangles facing +Y
    static List<int> Triangulate(List<Vector2> p)
    {
        var res = new List<int>();
        var idx = new List<int>();
        for (int i = 0; i < p.Count; i++) idx.Add(i);
        int guard = 0;
        while (idx.Count > 3 && guard++ < p.Count * p.Count)
        {
            bool cut = false;
            for (int i = 0; i < idx.Count; i++)
            {
                int a = idx[(i + idx.Count - 1) % idx.Count], b = idx[i], c = idx[(i + 1) % idx.Count];
                Vector2 A = p[a], B = p[b], C = p[c];
                if (Cross(B - A, C - B) <= 1e-6f) continue;          // reflex
                bool inside = false;
                foreach (int k in idx)
                {
                    if (k == a || k == b || k == c) continue;
                    if (InTri(p[k], A, B, C)) { inside = true; break; }
                }
                if (inside) continue;
                res.Add(a); res.Add(c); res.Add(b);                   // clockwise seen from above = faces up
                idx.RemoveAt(i);
                cut = true;
                break;
            }
            if (!cut) break;   // degenerate outline: stop rather than loop
        }
        if (idx.Count == 3) { res.Add(idx[0]); res.Add(idx[2]); res.Add(idx[1]); }
        return res;
    }

    static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

    static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float d1 = Cross(b - a, p - a), d2 = Cross(c - b, p - b), d3 = Cross(a - c, p - c);
        return d1 >= 0f && d2 >= 0f && d3 >= 0f;
    }
}
