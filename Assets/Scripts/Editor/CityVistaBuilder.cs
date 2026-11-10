using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds a LIGHT copy of Kirkestrand's districts in the open scene, for far-away views (the forest intro):
/// only static meshes, lowest LOD, no colliders/scripts/NPCs/lights/small props, no shadows, merged by material
/// into a few big meshes saved under Assets/Cutscenes/ForestIntro/CityVista. The district scenes are only read.
/// The result is one object, "CityVista", that can be moved, rotated and scaled freely.
/// A rebuild never deletes the old copy: it is renamed "(old)" and turned off.
/// </summary>
public class CityVistaBuilder : EditorWindow
{
    [System.Serializable]
    public class Source
    {
        public string scenePath;
        public string objectName;
        public Source(string s, string o) { scenePath = s; objectName = o; }
    }

    public List<Source> sources = new List<Source>
    {
        // the workers district is split over several roots; overlapping roots are counted once
        new Source("Assets/Scenes/Kirkestrand.unity", "WorkerSDistrict 1"),
        new Source("Assets/Scenes/Kirkestrand.unity", "Workers District Houses"),
        new Source("Assets/Scenes/Kirkestrand.unity", "WorkersDistrictHouses"),
        new Source("Assets/Scenes/Kirkestrand.unity", "Old Canal Houses"),
        new Source("Assets/Scenes/Kirkestrand.unity", "Slums West Side"),
        new Source("Assets/Scenes/Kirkestrand.unity", "WorkersDistrictWall1"),
        new Source("Assets/Scenes/Kirkestrand.unity", "WorkersDistrictWall2"),
        new Source("Assets/Scenes/Kirkestrand.unity", "WorkersDistrictWall3"),
        new Source("Assets/Scenes/Kirkestrand.unity", "WorkersDistrictWall5"),
        new Source("Assets/Scenes/Kirkestrand.unity", "WorkersDistrictWall6"),
        new Source("Assets/Scenes/Kirkestrand.unity", "Inner Wall 1"),
        new Source("Assets/Scenes/Kirkestrand.unity", "MiddelWall "),
        new Source("Assets/Scenes/Kirkestrand.unity", "FloodWall"),
        new Source("Assets/Scenes/Kirkestrand.unity", "DtoneWall"),
        new Source("Assets/Scenes/Kirkestrand.unity", "DtoneWall (1)"),
        new Source("Assets/Scenes/Kirkestrand_Industrial.unity", "IndustrialDistrict"),
    };
    [Tooltip("Pieces smaller than this (metres, bounding box diagonal) are left out.")]
    public float minPieceSize = 1.5f;
    [Tooltip("Size of the merge cells (metres): one mesh per material per cell.")]
    public float cellSize = 120f;

    const string OutFolder = "Assets/Cutscenes/ForestIntro/CityVista";
    SerializedObject _so;

    [MenuItem("Tools/Cutscenes/City Vista Builder")]
    static void Open() => GetWindow<CityVistaBuilder>("City Vista");

    void OnEnable() { _so = new SerializedObject(this); }

    void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "Copies the districts below into the OPEN scene as a light, far-view model (one 'CityVista' object). " +
            "The district scenes are opened read-only (additively) and closed without saving. " +
            "Object names are searched anywhere in the scene; missing ones are skipped.", MessageType.Info);
        _so.Update();
        EditorGUILayout.PropertyField(_so.FindProperty("sources"), true);
        EditorGUILayout.PropertyField(_so.FindProperty("minPieceSize"));
        EditorGUILayout.PropertyField(_so.FindProperty("cellSize"));
        _so.ApplyModifiedProperties();
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Target scene: " + SceneManager.GetActiveScene().name);
        if (GUILayout.Button("Build City Vista", GUILayout.Height(32))) Build(this);
    }

    // everything is copied out of the renderer while its scene is open (the scene is closed before merging)
    struct Piece { public Mesh mesh; public int sub; public Material mat; public Matrix4x4 m; public Bounds b; public int srcId; public Material[] mats; }

    public static GameObject Build(CityVistaBuilder settings)
    {
        Scene target = SceneManager.GetActiveScene();
        var pieces = new List<Piece>();
        var opened = new List<Scene>();
        var srcs = settings != null ? settings.sources : CreateInstance<CityVistaBuilder>().sources;
        float minSize = settings != null ? settings.minPieceSize : 1.5f;
        float cell = settings != null ? Mathf.Max(20f, settings.cellSize) : 120f;
        var taken = new HashSet<MeshRenderer>();

        try
        {
            foreach (var src in srcs)
            {
                if (string.IsNullOrEmpty(src.scenePath) || string.IsNullOrEmpty(src.objectName)) continue;
                Scene s = SceneManager.GetSceneByPath(src.scenePath);
                if (!s.IsValid() || !s.isLoaded)
                {
                    if (!File.Exists(src.scenePath)) { Debug.LogWarning("[CityVista] Scene not found: " + src.scenePath); continue; }
                    s = EditorSceneManager.OpenScene(src.scenePath, OpenSceneMode.Additive);
                    opened.Add(s);
                }
                if (s == target) { Debug.LogWarning("[CityVista] The source scene is the open scene; skipped: " + src.scenePath); continue; }

                Transform root = FindIn(s, src.objectName);
                if (root == null) { Debug.LogWarning($"[CityVista] '{src.objectName}' not found in {s.name}; skipped."); continue; }
                EditorUtility.DisplayProgressBar("City Vista", "Reading " + src.objectName, 0f);
                int before = pieces.Count;
                string why = Collect(root, minSize, pieces, taken, false);
                if (pieces.Count == before && !root.gameObject.activeInHierarchy)
                {
                    why = Collect(root, minSize, pieces, taken, true);   // the whole root is switched off in its scene: copy it anyway
                    why += " (root is inactive in its scene; copied anyway)";
                }
                Debug.Log($"[CityVista] {s.name} / {src.objectName}: {pieces.Count - before} mesh parts. {why}");
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            foreach (var s in opened) if (s.IsValid()) EditorSceneManager.CloseScene(s, true);
            SceneManager.SetActiveScene(target);
        }

        if (pieces.Count == 0) { EditorUtility.DisplayDialog("City Vista", "Nothing was found to copy (see the Console).", "OK"); return null; }

        // the old copy is kept, turned off
        foreach (var go in target.GetRootGameObjects())
            if (go.name == "CityVista") { go.name = "CityVista (old)"; go.SetActive(false); Undo.RegisterFullObjectHierarchyUndo(go, "Old City Vista"); }

        // center of everything = pivot of the new object
        Bounds all = pieces[0].b;
        foreach (var p in pieces) all.Encapsulate(p.b);
        Vector3 pivot = new Vector3(all.center.x, all.min.y, all.center.z);

        string folder = OutFolder + "/" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss");
        EnsureFolder(folder);

        var vista = new GameObject("CityVista");
        SceneManager.MoveGameObjectToScene(vista, target);
        vista.transform.position = pivot;
        Undo.RegisterCreatedObjectUndo(vista, "City Vista");

        // built in the city's own coordinates; then moved to the "CityVistaAnchor" of the scene, if there is one
        GameObject anchor = null;
        foreach (var go in target.GetRootGameObjects())
        {
            if (go.name == "CityVistaAnchor") { anchor = go; break; }
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (t.name == "CityVistaAnchor") { anchor = t.gameObject; break; }
            if (anchor != null) break;
        }

        // group: material + cell
        var groups = new Dictionary<(Material, int, int), List<Piece>>();
        foreach (var p in pieces)
        {
            var key = (p.mat, Mathf.FloorToInt(p.b.center.x / cell), Mathf.FloorToInt(p.b.center.z / cell));
            if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<Piece>();
            list.Add(p);
        }

        int meshes = 0, copies = 0, n = 0;
        var copied = new HashSet<int>();
        Matrix4x4 toLocal = Matrix4x4.Translate(-pivot);
        try
        {
            AssetDatabase.StartAssetEditing();   // one import at the end instead of one per mesh
            foreach (var kv in groups)
            {
                if (EditorUtility.DisplayCancelableProgressBar("City Vista", $"Merging meshes ({n}/{groups.Count})", n++ / (float)groups.Count))
                { Debug.LogWarning("[CityVista] Cancelled; the part built so far is kept."); break; }
                var combine = new List<CombineInstance>();
                foreach (var p in kv.Value)
                {
                    if (p.mesh == null) continue;
                    if (p.mesh.isReadable) combine.Add(new CombineInstance { mesh = p.mesh, subMeshIndex = p.sub, transform = toLocal * p.m });
                    else if (copied.Add(p.srcId)) { MakeCopy(vista.transform, p); copies++; }   // not readable: a plain light copy instead
                }
                for (int start = 0; start < combine.Count; start += 2000)
                {
                    var part = combine.GetRange(start, Mathf.Min(2000, combine.Count - start));
                    var mesh = new Mesh { indexFormat = IndexFormat.UInt32, name = "Vista_" + (kv.Key.Item1 != null ? kv.Key.Item1.name : "nomat") + "_" + meshes };
                    mesh.CombineMeshes(part.ToArray(), true, true, false);
                    mesh.RecalculateBounds();
                    if (mesh.vertexCount == 0) { DestroyImmediate(mesh); continue; }
                    MeshUtility.Optimize(mesh);
                    AssetDatabase.CreateAsset(mesh, $"{folder}/{SafeName(mesh.name)}.asset");

                    var go = new GameObject(mesh.name);
                    go.transform.SetParent(vista.transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    SetupFarRenderer(go.AddComponent<MeshRenderer>(), kv.Key.Item1);
                    GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
                    meshes++;
                }
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
            EditorUtility.ClearProgressBar();
        }
        if (anchor != null) vista.transform.SetPositionAndRotation(anchor.transform.position, anchor.transform.rotation);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(target);
        Selection.activeGameObject = vista;
        Debug.Log($"[CityVista] Built: {pieces.Count} parts -> {meshes} merged meshes + {copies} plain copies (meshes in {folder}).");
        return vista;
    }

    /// <summary>Adds the root's static meshes to outPieces; returns a short report of what was left out and why.</summary>
    static string Collect(Transform root, float minSize, List<Piece> outPieces, HashSet<MeshRenderer> taken, bool includeInactive)
    {
        // renderers that belong to a LOD other than the last one are skipped
        var skip = new HashSet<Renderer>();
        foreach (var lg in root.GetComponentsInChildren<LODGroup>(includeInactive))
        {
            var lods = lg.GetLODs();
            int last = -1;
            for (int i = lods.Length - 1; i >= 0; i--) if (HasMesh(lods[i].renderers)) { last = i; break; }
            for (int i = 0; i < lods.Length; i++)
                if (i != last) foreach (var r in lods[i].renderers) if (r != null) skip.Add(r);
        }

        // characters: an Animator that drives skinned meshes (an Animator on a plain building parent is ignored)
        var characters = new List<Transform>();
        foreach (var an in root.GetComponentsInChildren<Animator>(true))
            if (an.GetComponentInChildren<SkinnedMeshRenderer>(true) != null) characters.Add(an.transform);

        int off = 0, lod = 0, chars = 0, ph = 0, noMesh = 0, small = 0, dup = 0;
        foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(includeInactive))
        {
            if (!mr.enabled) { off++; continue; }
            if (skip.Contains(mr)) { lod++; continue; }
            if (IsUnderAny(mr.transform, characters)) { chars++; continue; }    // NPCs and animated people
            if (mr.name.StartsWith("PH_")) { ph++; continue; }                   // blockout placeholders
            var mf = mr.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) { noMesh++; continue; }
            if (mr.bounds.size.magnitude < minSize) { small++; continue; }
            if (!taken.Add(mr)) { dup++; continue; }                             // already taken through another root
            var mats = mr.sharedMaterials;
            int id = taken.Count;   // unique per renderer (taken just grew by one)
            for (int sub = 0; sub < mf.sharedMesh.subMeshCount; sub++)
            {
                Material mat = sub < mats.Length ? mats[sub] : (mats.Length > 0 ? mats[mats.Length - 1] : null);
                if (mat == null) continue;
                outPieces.Add(new Piece { mesh = mf.sharedMesh, sub = sub, mat = mat, m = mr.transform.localToWorldMatrix, b = mr.bounds, srcId = id, mats = mats });
            }
        }
        return $"Left out: {off} disabled, {lod} higher LODs, {chars} characters, {ph} PH_, {noMesh} no mesh, {small} small, {dup} already taken.";
    }

    static bool IsUnderAny(Transform t, List<Transform> parents)
    {
        foreach (var p in parents) if (t == p || t.IsChildOf(p)) return true;
        return false;
    }

    static bool HasMesh(Renderer[] rs) { foreach (var r in rs) if (r is MeshRenderer) return true; return false; }

    static void MakeCopy(Transform parent, Piece p)
    {
        // the whole renderer (all its submeshes and materials), as a light static copy
        var go = new GameObject(p.mesh.name);
        go.transform.SetParent(parent, true);
        go.transform.SetPositionAndRotation(p.m.GetColumn(3), p.m.rotation);
        go.transform.localScale = p.m.lossyScale;
        go.AddComponent<MeshFilter>().sharedMesh = p.mesh;
        var r = go.AddComponent<MeshRenderer>();
        SetupFarRenderer(r, null);
        r.sharedMaterials = p.mats;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
    }

    static void SetupFarRenderer(MeshRenderer r, Material mat)
    {
        if (mat != null) r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        r.allowOcclusionWhenDynamic = true;
    }

    static Transform FindIn(Scene s, string name)
    {
        foreach (var go in s.GetRootGameObjects())
        {
            if (go.name == name) return go.transform;
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
        }
        return null;
    }

    static void EnsureFolder(string path)
    {
        string[] parts = path.Split('/');
        string cur = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = cur + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
            cur = next;
        }
    }

    static string SafeName(string s)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return s;
    }
}
