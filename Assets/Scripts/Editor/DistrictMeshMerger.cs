using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Performance: a kitbashed district has thousands of small renderers (4589 in the Workers District houses), and every
// one costs CPU to cull and draw. This merges each building (each direct child of the selected root) into one mesh per
// material, with two LODs: LOD0 from the pieces' own LOD0, LOD1 from their next LOD.
// NON-DESTRUCTIVE: the originals stay where they are; only their MeshRenderers are switched off (colliders, scripts
// and the hierarchy are untouched). Unmerge switches them back on. Edit the originals, then merge again.
// The merged meshes are a generated cache: merging again rebuilds them (the previous merged objects are replaced).
public static class DistrictMeshMerger
{
    const string MeshFolder = "Assets/Prefabs/Structures/Merged";
    const float Lod0Height = 0.12f, Lod1Height = 0.01f;

    [MenuItem("SRPG/Performance/Merge Selected District")]
    static void MergeMenu()
    {
        foreach (GameObject g in Selection.gameObjects) Debug.Log(Merge(g));
    }

    [MenuItem("SRPG/Performance/Unmerge Selected District")]
    static void UnmergeMenu()
    {
        foreach (GameObject g in Selection.gameObjects) Debug.Log(Unmerge(g));
    }

    static MergedGroup FindMerged(GameObject source)
    {
        foreach (MergedGroup m in Resources.FindObjectsOfTypeAll<MergedGroup>())
            if (m != null && m.source == source && m.gameObject.scene == source.scene) return m;
        return null;
    }

    public static string Unmerge(GameObject source)
    {
        if (source.GetComponent<MergedGroup>() != null) source = source.GetComponent<MergedGroup>().source;
        MergedGroup mg = FindMerged(source);
        if (mg == null) return source.name + ": not merged";
        int n = 0;
        foreach (Renderer r in mg.originals) if (r != null) { r.enabled = true; n++; }
        mg.originals.Clear();
        mg.gameObject.SetActive(false);
        EditorSceneManager.MarkSceneDirty(source.scene);
        return source.name + ": " + n + " original renderers back on, merged copy off";
    }

    class Bucket
    {
        public Material mat; public ShadowCastingMode shadows; public int layer;
        public List<Vector3> v = new List<Vector3>(); public List<Vector3> n = new List<Vector3>();
        public List<Vector4> t = new List<Vector4>();
        public List<Vector2>[] uv = { new List<Vector2>(), new List<Vector2>(), new List<Vector2>(), new List<Vector2>() };
        public bool[] uvUsed = new bool[4];
        public List<Color> c = new List<Color>(); public bool colorUsed;
        public List<int> tri = new List<int>();
    }

    public static string Merge(GameObject source)
    {
        if (source.GetComponent<MergedGroup>() != null) source = source.GetComponent<MergedGroup>().source;
        Unmerge(source);   // start from the originals as they are now

        MergedGroup mg = FindMerged(source);
        if (mg == null)
        {
            var go = new GameObject(source.name + " (Merged)");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, source.scene);
            mg = go.AddComponent<MergedGroup>();
            mg.source = source;
        }
        mg.gameObject.SetActive(true);
        // the previous merged objects are a cache: replace them
        for (int i = mg.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(mg.transform.GetChild(i).gameObject);

        if (!AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.CreateFolder("Assets/Prefabs/Structures", "Merged");
        string assetPath = MeshFolder + "/" + Safe(source.scene.name + "_" + source.name) + ".asset";
        var holder = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        if (holder == null) { holder = new Mesh { name = "holder" }; AssetDatabase.CreateAsset(holder, assetPath); }
        foreach (Object o in AssetDatabase.LoadAllAssetRepresentationsAtPath(assetPath)) Object.DestroyImmediate(o, true);

        int before = 0, after = 0, skipped = 0;
        var units = new List<Transform>();
        foreach (Transform c in source.transform) if (c.gameObject.activeInHierarchy) units.Add(c);
        if (units.Count == 0) units.Add(source.transform);

        foreach (Transform unit in units)
        {
            var lod0 = new Dictionary<string, Bucket>();
            var lod1 = new Dictionary<string, Bucket>();
            var used = new List<Renderer>();
            foreach (MeshRenderer r in unit.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (!r.enabled) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                if (HasScript(r.transform, source.transform)) { skipped++; continue; }   // animated/scripted: leave it alone
                before += r.sharedMaterials.Length;
                int lod = LodIndex(r, out int lodCount);
                bool in0 = lod <= 0;
                bool in1 = lodCount <= 1 ? true : lod == 1;
                if (lod > 1) { used.Add(r); continue; }   // lower LODs are not needed: LOD1 covers the far view
                if (in0) Add(lod0, r, mf.sharedMesh, unit);
                if (in1) Add(lod1, r, mf.sharedMesh, unit);
                used.Add(r);
            }
            if (used.Count == 0) continue;

            var u = new GameObject(unit.name);
            u.transform.SetParent(mg.transform, false);
            u.transform.SetPositionAndRotation(unit.position, unit.rotation);
            u.transform.localScale = Vector3.one;
            var r0 = Build(lod0, u.transform, "LOD0", holder, ref after);
            var r1 = Build(lod1, u.transform, "LOD1", holder, ref after);
            var group = u.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(Lod0Height, r0.ToArray()), new LOD(Lod1Height, r1.ToArray()) });
            group.RecalculateBounds();

            foreach (Renderer r in used) { r.enabled = false; mg.originals.Add(r); }
        }

        EditorUtility.SetDirty(mg);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(source.scene);
        return source.name + ": " + before + " draws (LOD0 pieces) -> " + after + " merged renderers over " + units.Count + " buildings" + (skipped > 0 ? ", " + skipped + " scripted pieces left as they are" : "");
    }

    static bool HasScript(Transform t, Transform stop)
    {
        for (Transform p = t; p != null; p = p.parent)
        {
            foreach (MonoBehaviour mb in p.GetComponents<MonoBehaviour>()) if (mb != null) return true;
            if (p == stop) break;
        }
        return false;
    }

    // which LOD of its LODGroup a renderer belongs to (-1 = no LODGroup)
    static int LodIndex(Renderer r, out int count)
    {
        count = 0;
        var g = r.GetComponentInParent<LODGroup>();
        if (g == null) return -1;
        LOD[] lods = g.GetLODs();
        count = lods.Length;
        for (int i = 0; i < lods.Length; i++)
            foreach (Renderer x in lods[i].renderers) if (x == r) return i;
        return -1;   // in a LODGroup's hierarchy but not listed: drawn always
    }

    static void Add(Dictionary<string, Bucket> buckets, MeshRenderer r, Mesh mesh, Transform unit)
    {
        Matrix4x4 m = unit.worldToLocalMatrix * r.transform.localToWorldMatrix;
        Matrix4x4 nm = m.inverse.transpose;
        bool flip = m.determinant < 0f;
        Vector3[] v = mesh.vertices; Vector3[] n = mesh.normals; Vector4[] t = mesh.tangents;
        // every UV channel the pieces carry (the Leartes master material reads masks from UV2/UV3), colours only if present
        var uv = new List<Vector2>[4];
        for (int ch = 0; ch < 4; ch++) { uv[ch] = new List<Vector2>(); if (mesh.HasVertexAttribute((VertexAttribute)((int)VertexAttribute.TexCoord0 + ch))) mesh.GetUVs(ch, uv[ch]); }
        Color[] c = mesh.colors;
        Material[] mats = r.sharedMaterials;
        for (int s = 0; s < mesh.subMeshCount && s < mats.Length; s++)
        {
            Material mat = mats[s];
            if (mat == null) continue;
            string key = mat.GetEntityId() + "|" + (int)r.shadowCastingMode + "|" + r.gameObject.layer;
            if (!buckets.TryGetValue(key, out Bucket b)) buckets[key] = b = new Bucket { mat = mat, shadows = r.shadowCastingMode, layer = r.gameObject.layer };
            int[] idx = mesh.GetTriangles(s);
            var map = new Dictionary<int, int>();
            foreach (int i in idx)
            {
                if (map.ContainsKey(i)) continue;
                map[i] = b.v.Count;
                b.v.Add(m.MultiplyPoint3x4(v[i]));
                b.n.Add(n.Length > i ? nm.MultiplyVector(n[i]).normalized : Vector3.up);
                if (t.Length > i) { Vector3 tv = m.MultiplyVector(new Vector3(t[i].x, t[i].y, t[i].z)).normalized; b.t.Add(new Vector4(tv.x, tv.y, tv.z, flip ? -t[i].w : t[i].w)); }
                else b.t.Add(new Vector4(1, 0, 0, 1));
                for (int ch = 0; ch < 4; ch++) { bool has = uv[ch].Count > i; b.uv[ch].Add(has ? uv[ch][i] : Vector2.zero); if (has) b.uvUsed[ch] = true; }
                b.c.Add(c.Length > i ? c[i] : Color.white); if (c.Length > i) b.colorUsed = true;
            }
            for (int k = 0; k < idx.Length; k += 3)
            {
                int a = map[idx[k]], bb = map[idx[k + 1]], cc = map[idx[k + 2]];
                if (flip) { b.tri.Add(a); b.tri.Add(cc); b.tri.Add(bb); }
                else { b.tri.Add(a); b.tri.Add(bb); b.tri.Add(cc); }
            }
        }
    }

    static List<Renderer> Build(Dictionary<string, Bucket> buckets, Transform parent, string lodName, Mesh holder, ref int count)
    {
        var list = new List<Renderer>();
        var lodRoot = new GameObject(lodName).transform;
        lodRoot.SetParent(parent, false);
        foreach (Bucket b in buckets.Values)
        {
            var mesh = new Mesh { name = parent.name + " " + lodName + " " + b.mat.name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(b.v); mesh.SetNormals(b.n); mesh.SetTangents(b.t);
            for (int ch = 0; ch < 4; ch++) if (b.uvUsed[ch]) mesh.SetUVs(ch, b.uv[ch]);
            if (b.colorUsed) mesh.SetColors(b.c);
            mesh.SetTriangles(b.tri, 0);
            mesh.RecalculateBounds();
            AssetDatabase.AddObjectToAsset(mesh, holder);
            var g = new GameObject(b.mat.name);
            g.layer = b.layer;
            g.transform.SetParent(lodRoot, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = g.AddComponent<MeshRenderer>();
            mr.sharedMaterial = b.mat;
            mr.shadowCastingMode = lodName == "LOD0" ? b.shadows : ShadowCastingMode.Off;   // far LOD: no shadow pass
            list.Add(mr);
            count++;
        }
        return list;
    }

    static string Safe(string s)
    {
        foreach (char ch in System.IO.Path.GetInvalidFileNameChars()) s = s.Replace(ch, '_');
        return s.Replace(' ', '_').Replace('(', '_').Replace(')', '_');
    }
}
