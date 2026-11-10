using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Makes YOUR terrain follow the ForestIntro path: along the trail the ground is set to the height of the path points
/// (move a point up/down and fit again), with a soft slope back to your sculpt at the sides.
/// Optional: paints the trail, removes the trees and grass standing on it, puts the actors on the ground.
/// Safe: a backup copy of the TerrainData is saved first, and Ctrl+Z undoes it.
/// </summary>
public class FitTerrainToPath : EditorWindow
{
    [Tooltip("Empty = the active terrain of the scene.")]
    public Terrain terrain;
    [Tooltip("Empty = ForestIntro/Path of the open scene.")]
    public Transform pathRoot;

    [Header("Shape (metres)")]
    [Tooltip("Half width of the flat trail.")]
    public float halfWidth = 2.5f;
    [Tooltip("Width of the soft slope from the trail back to your terrain.")]
    public float falloff = 8f;
    [Tooltip("Ground this much below the path points (0 = feet exactly on the points).")]
    public float sink = 0.03f;
    [Tooltip("Extend the trail before the first point (the party starts behind it) and after the last.")]
    public float extendStart = 12f, extendEnd = 6f;

    [Header("Extras")]
    [Tooltip("Paint the trail with this layer (empty = no paint). Added to the terrain if it does not have it.")]
    public TerrainLayer trailLayer;
    public float paintHalfWidth = 2.2f;
    public bool removeTreesOnTrail = true;
    public float treeClearance = 4f;
    public bool removeGrassOnTrail = true;
    public float grassClearance = 1.6f;
    public bool snapActors = true;
    public bool makeBackup = true;

    SerializedObject _so;
    Vector2 _scroll;

    [MenuItem("Tools/Cutscenes/Fit Terrain To Path")]
    static void Open() => GetWindow<FitTerrainToPath>("Fit Terrain To Path");

    void OnEnable() { _so = new SerializedObject(this); }

    void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "Sets the terrain along the trail to the height of the Path points, blending back into your sculpt at the sides. " +
            "To raise or lower a stretch: move that Path point up/down and press Fit again. " +
            "A backup of the TerrainData is saved first (Assets/Cutscenes/ForestIntro/Terrain/Backups) and Ctrl+Z undoes it.", MessageType.Info);
        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        _so.Update();
        var it = _so.GetIterator();
        it.NextVisible(true);
        while (it.NextVisible(false)) if (it.name != "m_Script") EditorGUILayout.PropertyField(it, true);
        _so.ApplyModifiedProperties();
        EditorGUILayout.EndScrollView();

        if (GUILayout.Button("Fit Terrain To Path", GUILayout.Height(32))) Fit();
        if (GUILayout.Button("Put Path points on the terrain (the opposite)")) PointsToGround();
    }

    // ===================================================================== fit

    void Fit()
    {
        Terrain t = terrain != null ? terrain : Terrain.activeTerrain;
        Transform pr = pathRoot != null ? pathRoot : FindPath();
        if (t == null || t.terrainData == null) { EditorUtility.DisplayDialog("Fit Terrain", "No terrain found in the open scene.", "OK"); return; }
        if (pr == null || pr.childCount < 2) { EditorUtility.DisplayDialog("Fit Terrain", "No ForestIntro/Path with 2+ points found.", "OK"); return; }

        var data = t.terrainData;
        if (makeBackup) Backup(data);
        Undo.RegisterCompleteObjectUndo(data, "Fit Terrain To Path");

        var path = Samples(pr);
        Vector3 tp = t.transform.position, size = data.size;
        int res = data.heightmapResolution;
        float reach = halfWidth + falloff;

        // only the area around the trail is touched
        GetRect(path, reach + 2f, tp, size, res - 1, out int x0, out int z0, out int w, out int h);
        if (w <= 0 || h <= 0) { EditorUtility.DisplayDialog("Fit Terrain", "The path is outside the terrain.", "OK"); return; }
        float[,] hs = data.GetHeights(x0, z0, w, h);
        int outOfRange = 0;
        for (int z = 0; z < h; z++)
            for (int x = 0; x < w; x++)
            {
                Vector3 p = tp + new Vector3((x0 + x) / (float)(res - 1) * size.x, 0, (z0 + z) / (float)(res - 1) * size.z);
                float dp = Nearest(p, path, out float y);
                if (dp > reach) continue;
                float m = dp <= halfWidth ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (dp - halfWidth) / Mathf.Max(0.01f, falloff));
                float target = (y - sink - tp.y) / size.y;
                if (target < 0f || target > 1f) { outOfRange++; target = Mathf.Clamp01(target); }
                hs[z, x] = Mathf.Lerp(hs[z, x], target, m);
            }
        data.SetHeights(x0, z0, hs);
        if (outOfRange > 0) Debug.LogWarning($"[FitTerrain] Some path points are above/below the terrain's height range ({size.y:0} m from y={tp.y:0.0}); clamped. Raise the terrain's Height in its settings or move the points.");

        if (trailLayer != null) Paint(t, path);
        if (removeTreesOnTrail) ClearTrees(t, path);
        if (removeGrassOnTrail) ClearGrass(t, path);
        if (snapActors) SnapActors(t, pr);

        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(t.gameObject.scene);
        Debug.Log($"[FitTerrain] '{t.name}' now follows '{pr.parent?.name}/{pr.name}' ({path.Count} samples). Ctrl+Z to undo.");
    }

    void Paint(Terrain t, List<Vector3> path)
    {
        var data = t.terrainData;
        var layers = new List<TerrainLayer>(data.terrainLayers);
        int li = layers.IndexOf(trailLayer);
        if (li < 0)
        {
            // a new layer starts at weight 0 everywhere, so nothing else changes
            layers.Add(trailLayer);
            data.terrainLayers = layers.ToArray();
            li = layers.Count - 1;
        }
        int ares = data.alphamapResolution, n = layers.Count;
        Vector3 tp = t.transform.position, size = data.size;
        GetRect(path, paintHalfWidth + 2f, tp, size, ares, out int x0, out int z0, out int w, out int h, true);
        if (w <= 0 || h <= 0) return;
        float[,,] a = data.GetAlphamaps(x0, z0, w, h);
        for (int z = 0; z < h; z++)
            for (int x = 0; x < w; x++)
            {
                Vector3 p = tp + new Vector3((x0 + x + 0.5f) / ares * size.x, 0, (z0 + z + 0.5f) / ares * size.z);
                float dp = Nearest(p, path, out _);
                float edge = paintHalfWidth + (Mathf.PerlinNoise(p.x * 0.5f, p.z * 0.5f) - 0.5f) * 0.9f;
                float k = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge - 0.8f, edge + 0.8f, dp));
                if (k <= 0f) continue;
                for (int l = 0; l < n; l++) a[z, x, l] = l == li ? Mathf.Lerp(a[z, x, l], 1f, k) : a[z, x, l] * (1f - k);
                float sum = 0f;
                for (int l = 0; l < n; l++) sum += a[z, x, l];
                if (sum > 0f) for (int l = 0; l < n; l++) a[z, x, l] /= sum;
            }
        data.SetAlphamaps(x0, z0, a);
    }

    void ClearTrees(Terrain t, List<Vector3> path)
    {
        var data = t.terrainData;
        var keep = new List<TreeInstance>();
        int removed = 0;
        Vector3 tp = t.transform.position, size = data.size;
        foreach (var tree in data.treeInstances)
        {
            Vector3 p = tp + Vector3.Scale(tree.position, size);
            if (Nearest(p, path, out _) < treeClearance) { removed++; continue; }
            keep.Add(tree);
        }
        if (removed > 0) { data.SetTreeInstances(keep.ToArray(), true); Debug.Log($"[FitTerrain] Removed {removed} trees standing on the trail (they are in the backup)."); }
    }

    void ClearGrass(Terrain t, List<Vector3> path)
    {
        var data = t.terrainData;
        int dres = data.detailResolution, layers = data.detailPrototypes.Length;
        if (dres <= 0 || layers == 0) return;
        Vector3 tp = t.transform.position, size = data.size;
        GetRect(path, grassClearance + 1f, tp, size, dres, out int x0, out int z0, out int w, out int h, true);
        if (w <= 0 || h <= 0) return;
        for (int l = 0; l < layers; l++)
        {
            int[,] d = data.GetDetailLayer(x0, z0, w, h, l);
            for (int z = 0; z < h; z++)
                for (int x = 0; x < w; x++)
                {
                    if (d[z, x] == 0) continue;
                    Vector3 p = tp + new Vector3((x0 + x + 0.5f) / dres * size.x, 0, (z0 + z + 0.5f) / dres * size.z);
                    if (Nearest(p, path, out _) < grassClearance) d[z, x] = 0;
                }
            data.SetDetailLayer(x0, z0, l, d);
        }
    }

    static void SnapActors(Terrain t, Transform pathRoot)
    {
        Transform root = pathRoot.parent;
        if (root == null) return;
        foreach (var name in new[] { "Party", "Bandits", "BanditStopPoints" })
        {
            var g = root.Find(name);
            if (g == null) continue;
            foreach (Transform c in g)
            {
                Undo.RecordObject(c, "Snap to terrain");
                var p = c.position; p.y = t.SampleHeight(p) + t.transform.position.y; c.position = p;
            }
        }
    }

    void PointsToGround()
    {
        Terrain t = terrain != null ? terrain : Terrain.activeTerrain;
        Transform pr = pathRoot != null ? pathRoot : FindPath();
        if (t == null || pr == null) { EditorUtility.DisplayDialog("Fit Terrain", "Terrain or Path not found.", "OK"); return; }
        foreach (Transform c in pr)
        {
            Undo.RecordObject(c, "Path on terrain");
            var p = c.position; p.y = t.SampleHeight(p) + t.transform.position.y; c.position = p;
        }
        if (snapActors) SnapActors(t, pr);
        EditorSceneManager.MarkSceneDirty(pr.gameObject.scene);
        Debug.Log("[FitTerrain] Path points put on the terrain.");
    }

    // ===================================================================== helpers

    static Transform FindPath()
    {
        foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
            if (go.name == "ForestIntro" && go.activeSelf) { var p = go.transform.Find("Path"); if (p != null) return p; }
        return null;
    }

    static void Backup(TerrainData data)
    {
        string src = AssetDatabase.GetAssetPath(data);
        if (string.IsNullOrEmpty(src)) return;
        string folder = "Assets/Cutscenes/ForestIntro/Terrain/Backups";
        string[] parts = folder.Split('/');
        string cur = parts[0];
        for (int i = 1; i < parts.Length; i++) { string next = cur + "/" + parts[i]; if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]); cur = next; }
        string baseName = System.IO.Path.GetFileNameWithoutExtension(src);
        // one backup per terrain (the first state before any fitting), so repeated fits do not fill the disk
        foreach (var g in AssetDatabase.FindAssets(baseName + "_before-fit", new[] { folder }))
        { Debug.Log($"[FitTerrain] Backup already exists: {AssetDatabase.GUIDToAssetPath(g)}"); return; }
        string dst = $"{folder}/{baseName}_before-fit_{System.DateTime.Now:yyyyMMdd_HHmmss}.asset";
        AssetDatabase.SaveAssets();   // the backup must hold the current state
        if (AssetDatabase.CopyAsset(src, dst)) Debug.Log($"[FitTerrain] Backup of the terrain before fitting: {dst}");
        else Debug.LogWarning("[FitTerrain] Could not make the backup copy; Ctrl+Z still works.");
    }

    List<Vector3> Samples(Transform pr)
    {
        var pts = new List<Vector3>();
        foreach (Transform c in pr) pts.Add(c.position);
        var s = new List<Vector3>();
        Vector3 d0 = Flat(pts[1] - pts[0]), d1 = Flat(pts[pts.Count - 1] - pts[pts.Count - 2]);
        if (extendStart > 0f) s.Add(pts[0] - d0 * extendStart);
        for (int i = 0; i < pts.Count - 1; i++)
        {
            Vector3 p0 = pts[Mathf.Max(0, i - 1)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Mathf.Min(pts.Count - 1, i + 2)];
            int steps = Mathf.Max(4, Mathf.CeilToInt(Vector3.Distance(p1, p2) / 1f));
            for (int k = 0; k < steps; k++) s.Add(CatmullRom(p0, p1, p2, p3, k / (float)steps));
        }
        s.Add(pts[pts.Count - 1]);
        if (extendEnd > 0f) s.Add(pts[pts.Count - 1] + d1 * extendEnd);
        return s;
    }

    static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }

    /// <summary>Flat distance from p to the trail, and the trail's height there.</summary>
    static float Nearest(Vector3 p, List<Vector3> path, out float y)
    {
        float best = float.MaxValue; y = path[0].y;
        Vector2 P = new Vector2(p.x, p.z);
        for (int i = 1; i < path.Count; i++)
        {
            Vector2 a = new Vector2(path[i - 1].x, path[i - 1].z), b = new Vector2(path[i].x, path[i].z);
            Vector2 ab = b - a;
            float k = Mathf.Clamp01(Vector2.Dot(P - a, ab) / Mathf.Max(1e-5f, ab.sqrMagnitude));
            float dist = (a + ab * k - P).sqrMagnitude;
            if (dist < best) { best = dist; y = Mathf.Lerp(path[i - 1].y, path[i].y, k); }
        }
        return Mathf.Sqrt(best);
    }

    /// <summary>Grid rectangle (in samples) covering the trail plus a margin.</summary>
    static void GetRect(List<Vector3> path, float margin, Vector3 tp, Vector3 size, int cells, out int x0, out int z0, out int w, out int h, bool texels = false)
    {
        float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
        foreach (var p in path) { minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z); }
        int max = texels ? cells - 1 : cells;   // heightmap: 0..res-1 samples; alpha/detail: 0..res-1 texels
        x0 = Mathf.Clamp(Mathf.FloorToInt((minX - margin - tp.x) / size.x * cells), 0, max);
        z0 = Mathf.Clamp(Mathf.FloorToInt((minZ - margin - tp.z) / size.z * cells), 0, max);
        int x1 = Mathf.Clamp(Mathf.CeilToInt((maxX + margin - tp.x) / size.x * cells), 0, max);
        int z1 = Mathf.Clamp(Mathf.CeilToInt((maxZ + margin - tp.z) / size.z * cells), 0, max);
        w = x1 - x0 + 1; h = z1 - z0 + 1;
        if (x1 < x0 || z1 < z0) { w = 0; h = 0; }
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude < 1e-6f ? Vector3.forward : v.normalized; }
}
