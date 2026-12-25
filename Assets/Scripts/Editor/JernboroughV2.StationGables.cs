// Jernborough v2 - Station: the two triangular holes between the raised side walls (the user's "Cube (2)" west and
// "Cube (3)" east, T_IR_BrickDirty) and the roof slopes (2026-12-21). Each fill is a triangular prism in the station's
// space: base on the wall top, sides along the underside of the two roof slopes, as thick as the wall below, and
// with that wall's own brick mapping carried on upwards so the brick runs on without a seam. One object per gable,
// children of the Station. Replaces only its own two objects; OPEN scene, not saved.
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static partial class JernboroughBuilder
{
    [MenuItem("Tools/SRPG/Jernborough v2/10. Station - Fill Roof Gables (dirty brick)")]
    public static void V2StationGablesMenu() { Debug.Log("[Jernborough v2] " + V2StationGables()); }

    public static string V2StationGables()
    {
        var stGo = GameObject.Find("Jernborough v2 (generated)/Buildings/Engine Shed and Workshops/Station");
        if (stGo == null) return "Station not found";
        Transform st = stGo.transform;
        Transform front = st.Find("Roof Front Slope"), back = st.Find("Roof Back Slope");
        if (front == null || back == null) return "roof slopes not found";
        Material brick = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/IndustrialRebuild/Materials/T_IR_BrickDirty.mat");

        // underside line of a slope at one end: its two lowest (eave, ridge) points in station space, as y = a + k z
        (float a, float k) Under(Transform slope, bool west)
        {
            var pts = new List<Vector3>();
            Vector3[] vs = slope.GetComponent<MeshFilter>().sharedMesh.vertices;
            float ex = west ? float.MaxValue : float.MinValue;
            foreach (Vector3 v in vs) { Vector3 p = st.InverseTransformPoint(slope.TransformPoint(v)); ex = west ? Mathf.Min(ex, p.x) : Mathf.Max(ex, p.x); }
            foreach (Vector3 v in vs) { Vector3 p = st.InverseTransformPoint(slope.TransformPoint(v)); if (Mathf.Abs(p.x - ex) < 0.05f) pts.Add(p); }
            // two groups: the eave end (low) and the ridge end (high); the underside is the lower point of each
            pts.Sort((p, q) => p.y.CompareTo(q.y));
            float midY = (pts[0].y + pts[pts.Count - 1].y) * 0.5f;
            Vector3 eave = pts[0], ridge = pts[pts.Count - 1];
            foreach (Vector3 p in pts) if (p.y > midY && p.y < ridge.y) ridge = p;
            float k = (ridge.y - eave.y) / (ridge.z - eave.z);
            return (eave.y - k * eave.z, k);
        }

        string dir = V2Dir + "/Meshes/Station Gables";
        if (!AssetDatabase.IsValidFolder(dir)) { System.IO.Directory.CreateDirectory(dir); AssetDatabase.Refresh(); }
        var log = new System.Text.StringBuilder();
        foreach (var (wallName, west, objName) in new[] { ("Cube (2)", true, "Gable Fill West"), ("Cube (3)", false, "Gable Fill East") })
        {
            Transform wall = st.Find(wallName);
            if (wall == null) { log.Append(wallName + " missing; "); continue; }
            Mesh cube = wall.GetComponent<MeshFilter>().sharedMesh;
            // the wall's box in station space
            Vector3 mn = Vector3.positiveInfinity, mx = Vector3.negativeInfinity;
            foreach (Vector3 cv0 in cube.vertices) { Vector3 p = st.InverseTransformPoint(wall.TransformPoint(cv0)); mn = Vector3.Min(mn, p); mx = Vector3.Max(mx, p); }
            float top = mx.y, x0 = mn.x, x1 = mx.x;

            var (af, kf) = Under(front, west);
            var (ab, kb) = Under(back, west);
            // where each underside meets the wall top, and where they meet each other (the ridge)
            float zf = (top - af) / kf, zb = (top - ab) / kb;
            float zr = (ab - af) / (kf - kb), yr = af + kf * zr;
            const float tuck = 0.06f;   // slides a little under the roof so no light line shows
            Vector2 A = new Vector2(Mathf.Min(zf, zb) - tuck, top), B = new Vector2(Mathf.Max(zf, zb) + tuck, top), C = new Vector2(zr, yr + tuck);

            // the wall cube's brick mapping, carried on upwards: uv = affine map of the cube-local point, per outward face
            Matrix4x4 toCube = wall.worldToLocalMatrix * st.localToWorldMatrix;
            System.Func<Vector3, Vector3, Vector2> UV = FaceMap(cube, toCube, west ? Vector3.left : Vector3.right);
            System.Func<Vector3, Vector3, Vector2> UVin = FaceMap(cube, toCube, west ? Vector3.right : Vector3.left);

            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            void Face(Vector3[] q, Vector3 nr, System.Func<Vector3, Vector3, Vector2> map)
            {
                int b0 = v.Count;
                foreach (Vector3 p in q) { v.Add(p); n.Add(nr); uv.Add(map != null ? map(p, nr) : new Vector2((p.z + p.y) / 2.5f, p.x / 2.5f)); }
                Vector3 fn = Vector3.Cross(q[1] - q[0], q[2] - q[0]);
                bool flip = Vector3.Dot(fn, nr) < 0f;
                for (int i = 1; i + 1 < q.Length; i++) { if (!flip) { t.Add(b0); t.Add(b0 + i); t.Add(b0 + i + 1); } else { t.Add(b0); t.Add(b0 + i + 1); t.Add(b0 + i); } }
            }
            Vector3 P(float x, Vector2 zy) => new Vector3(x, zy.y, zy.x);
            float xo = west ? x0 : x1, xi = west ? x1 : x0;
            Face(new[] { P(xo, A), P(xo, B), P(xo, C) }, west ? Vector3.left : Vector3.right, UV);     // outside
            Face(new[] { P(xi, A), P(xi, B), P(xi, C) }, west ? Vector3.right : Vector3.left, UVin);   // inside
            Vector3 nf = new Vector3(0f, C.x - A.x, -(C.y - A.y)).normalized; if (nf.z > 0f) nf = -nf;   // under the front slope
            Face(new[] { P(x0, A), P(x1, A), P(x1, C), P(x0, C) }, nf, null);
            Vector3 nb = new Vector3(0f, B.x - C.x, -(B.y - C.y)).normalized; if (nb.z < 0f) nb = -nb;   // under the back slope
            Face(new[] { P(x0, C), P(x1, C), P(x1, B), P(x0, B) }, nb, null);

            var m = new Mesh { name = "Station " + objName };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateTangents(); m.RecalculateBounds();
            string mp = dir + "/Station_" + objName.Replace(" ", "") + ".asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(mp);
            if (old != null) { EditorUtility.CopySerialized(m, old); m = old; } else AssetDatabase.CreateAsset(m, mp);

            Transform go = st.Find(objName);
            if (go == null)
            {
                var g = new GameObject(objName); Undo.RegisterCreatedObjectUndo(g, "Station gables");
                g.transform.SetParent(st, false); go = g.transform;
                g.AddComponent<MeshFilter>(); g.AddComponent<MeshRenderer>();
            }
            go.localPosition = Vector3.zero; go.localRotation = Quaternion.identity; go.localScale = Vector3.one;
            go.GetComponent<MeshFilter>().sharedMesh = m;
            go.GetComponent<MeshRenderer>().sharedMaterial = brick;
            go.gameObject.isStatic = wall.gameObject.isStatic;
            go.gameObject.layer = wall.gameObject.layer;
            log.Append($"{objName}: z {A.x:0.00}..{B.x:0.00}, ridge {C.y:0.00} (wall top {top:0.00}); ");
        }
        AssetDatabase.SaveAssets();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(stGo.scene);
        return log + "(scene not saved)";
    }

    // the affine uv map of a cube mesh face (the one whose normal, in station space, is closest to want), in station space
    static System.Func<Vector3, Vector3, Vector2> FaceMap(Mesh cube, Matrix4x4 toCube, Vector3 want)
    {
        Vector3[] cv = cube.vertices, cn = cube.normals; Vector2[] cu = cube.uv;
        Matrix4x4 toSt = toCube.inverse;
        int[] tri = cube.triangles;
        float best = -2f; int bt = 0;
        for (int i = 0; i < tri.Length; i += 3)
        {
            Vector3 nn = toSt.MultiplyVector(cn[tri[i]]).normalized;
            float d = Vector3.Dot(nn, want);
            if (d > best) { best = d; bt = i; }
        }
        // three corners of that face, in cube space; the two in-plane axes are the ones the normal does not use
        Vector3 p0 = cv[tri[bt]], p1 = cv[tri[bt + 1]], p2 = cv[tri[bt + 2]];
        Vector2 u0 = cu[tri[bt]], u1 = cu[tri[bt + 1]], u2 = cu[tri[bt + 2]];
        Vector3 fnrm = cn[tri[bt]];
        int ax = Mathf.Abs(fnrm.x) > 0.5f ? 1 : 0, ay = Mathf.Abs(fnrm.x) > 0.5f ? 2 : (Mathf.Abs(fnrm.y) > 0.5f ? 2 : 1);
        Vector2 Q(Vector3 p) => new Vector2(p[ax], p[ay]);
        Vector2 q0 = Q(p0), e1 = Q(p1) - q0, e2 = Q(p2) - q0;
        float det = e1.x * e2.y - e1.y * e2.x;
        return (p, nr) =>
        {
            Vector2 q = Q(toCube.MultiplyPoint3x4(p)) - q0;
            float s = (q.x * e2.y - q.y * e2.x) / det, r = (e1.x * q.y - e1.y * q.x) / det;
            return u0 + (u1 - u0) * s + (u2 - u0) * r;
        };
    }
}
