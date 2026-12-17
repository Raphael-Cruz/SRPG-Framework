using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Merges each kitbash unit (a house, a wall run, a gate, a lamp...) into one mesh per LOD level,
// one submesh per material, so a unit costs a handful of renderers instead of hundreds.
// Colliders, lights and scripts on the pieces stay; only their MeshRenderer/MeshFilter/LODGroup go.
public static class WorkersDistrictMerge
{
    public static string MergeUnits(Transform root, string meshAssetPath)
    {
        // kit pieces are prefab instances: unpack so their components can be removed
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t && PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject))
                PrefabUtility.UnpackPrefabInstance(t.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

        int before = root.GetComponentsInChildren<MeshRenderer>(true).Length;
        var meshes = new List<Mesh>();
        int units = 0;
        foreach (Transform group in root)
            foreach (Transform unit in group.Cast<Transform>().ToList())
                if (MergeUnit(unit, meshes)) units++;

        if (AssetDatabase.LoadMainAssetAtPath(meshAssetPath)) AssetDatabase.DeleteAsset(meshAssetPath);   // regenerated build output
        if (meshes.Count > 0)
        {
            AssetDatabase.CreateAsset(meshes[0], meshAssetPath);
            for (int i = 1; i < meshes.Count; i++) AssetDatabase.AddObjectToAsset(meshes[i], meshAssetPath);
            AssetDatabase.SaveAssets();
        }
        int after = root.GetComponentsInChildren<MeshRenderer>(true).Length;
        return $"merged {units} units: {before} -> {after} renderers, {meshes.Count} meshes";
    }

    static bool MergeUnit(Transform unit, List<Mesh> outMeshes)
    {
        var renderers = unit.GetComponentsInChildren<MeshRenderer>(true)
            .Where(r => r.enabled && r.GetComponent<MeshFilter>() && r.GetComponent<MeshFilter>().sharedMesh).ToList();
        if (renderers.Count < 2) return false;

        // LOD level of each renderer (-1 = not in a LOD group: drawn at every level)
        var level = new Dictionary<Renderer, int>(); var levels = new Dictionary<Renderer, int>();
        LOD[] template = null;
        foreach (var lg in unit.GetComponentsInChildren<LODGroup>(true))
        {
            var lods = lg.GetLODs();
            if (template == null || lods.Length > template.Length) template = lods;
            for (int k = 0; k < lods.Length; k++)
                foreach (var r in lods[k].renderers) if (r && !level.ContainsKey(r)) { level[r] = k; levels[r] = lods.Length; }
        }
        int L = template == null ? 1 : Mathf.Min(template.Length, 4);

        var toLocal = unit.worldToLocalMatrix;
        var merged = new Renderer[L];
        for (int k = 0; k < L; k++)
        {
            var byMat = new Dictionary<Material, List<CombineInstance>>();
            foreach (var r in renderers)
            {
                bool inLevel;
                if (!level.TryGetValue(r, out int lv)) inLevel = true;
                else inLevel = lv == k || (lv == levels[r] - 1 && k > lv) || (lv == L - 1 && k == L - 1 && levels[r] > L);
                if (!inLevel) continue;
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                var m = toLocal * r.localToWorldMatrix;
                if (m.determinant < 0) mesh = Flipped(mesh);
                var mats = r.sharedMaterials;
                for (int s = 0; s < mesh.subMeshCount && s < mats.Length; s++)
                {
                    if (!mats[s]) continue;
                    if (!byMat.TryGetValue(mats[s], out var list)) byMat[mats[s]] = list = new List<CombineInstance>();
                    list.Add(new CombineInstance { mesh = mesh, subMeshIndex = s, transform = m });
                }
            }
            if (byMat.Count == 0) continue;
            var parts = new List<CombineInstance>(); var partMats = new List<Material>();
            foreach (var kv in byMat)
            {
                var pm = new Mesh { indexFormat = IndexFormat.UInt32 };
                pm.CombineMeshes(kv.Value.ToArray(), true, true);
                parts.Add(new CombineInstance { mesh = pm, transform = Matrix4x4.identity });
                partMats.Add(kv.Key);
            }
            var final = new Mesh { indexFormat = IndexFormat.UInt32, name = $"{unit.name}_{unit.GetSiblingIndex()}_LOD{k}" };
            final.CombineMeshes(parts.ToArray(), false, false);
            final.RecalculateBounds();
            foreach (var p in parts) Object.DestroyImmediate(p.mesh);
            outMeshes.Add(final);

            var go = new GameObject("Merged LOD" + k);
            go.transform.SetParent(unit, false);
            go.AddComponent<MeshFilter>().sharedMesh = final;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = partMats.ToArray();
            mr.shadowCastingMode = ShadowCastingMode.On;
            merged[k] = mr;
        }

        // remove the pieces' render components and LOD groups, then empty leftovers
        foreach (var lg in unit.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(lg);
        foreach (var r in renderers) { var f = r.GetComponent<MeshFilter>(); Object.DestroyImmediate(r); if (f) Object.DestroyImmediate(f); }
        Prune(unit, unit);

        if (L > 1 && template != null)
        {
            var lods = new List<LOD>();
            for (int k = 0; k < L; k++)
                if (merged[k]) lods.Add(new LOD(template[Mathf.Min(k, template.Length - 1)].screenRelativeTransitionHeight * 0.6f, new[] { merged[k] }));
            var lgNew = unit.gameObject.AddComponent<LODGroup>();
            lgNew.SetLODs(lods.ToArray());
            lgNew.RecalculateBounds();
        }
        return true;
    }

    static void Prune(Transform t, Transform keep)
    {
        foreach (var ch in t.Cast<Transform>().ToList()) Prune(ch, keep);
        if (t != keep && t.childCount == 0 && t.GetComponents<Component>().Length == 1) Object.DestroyImmediate(t.gameObject);
    }

    static readonly Dictionary<Mesh, Mesh> _flipped = new Dictionary<Mesh, Mesh>();
    static Mesh Flipped(Mesh m)
    {
        if (_flipped.TryGetValue(m, out var f) && f) return f;
        f = Object.Instantiate(m);
        for (int s = 0; s < f.subMeshCount; s++) { var tri = f.GetTriangles(s); System.Array.Reverse(tri); f.SetTriangles(tri, s); }
        return _flipped[m] = f;
    }
}
