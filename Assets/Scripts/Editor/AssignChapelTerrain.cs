using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// ONE-TIME change (runs by itself once when the ChapelScene is open): the chapel's terrain used the same data asset
// as the Kirkestrand ("New Terrain 1"), so editing one scene changed the other. This points the chapel's terrain
// (and its collider) to its own copy, "New Terrain Chapel". Nothing is deleted. Save the scene afterwards, then
// this file can be deleted.
[InitializeOnLoad]
public static class AssignChapelTerrain
{
    const string DoneKey = "SRPG.AssignChapelTerrain.v2";

    static AssignChapelTerrain()
    {
        if (EditorPrefs.GetBool(DoneKey, false)) return;
        EditorApplication.delayCall += TryRun;
        EditorSceneManager.sceneOpened += (s, m) => EditorApplication.delayCall += TryRun;
    }

    [MenuItem("Tools/Chapel: use its own terrain")]
    static void RunByHand() { EditorPrefs.SetBool(DoneKey, false); TryRun(); }

    static void TryRun()
    {
        if (EditorPrefs.GetBool(DoneKey, false) || EditorApplication.isPlayingOrWillChangePlaymode) return;
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.name != "ChapelScene") return;

        var copy = AssetDatabase.LoadAssetAtPath<TerrainData>("Assets/New Terrain Chapel.asset");
        var shared = AssetDatabase.LoadAssetAtPath<TerrainData>("Assets/New Terrain 1.asset");
        if (copy == null || shared == null) { Debug.LogWarning("[AssignChapelTerrain] Terrain assets not found."); return; }

        int n = 0;
        foreach (var t in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Terrain>(true)))
        {
            Debug.Log("[AssignChapelTerrain] Terrain \"" + t.name + "\" uses " + (t.terrainData != null ? AssetDatabase.GetAssetPath(t.terrainData) : "nothing"), t);
            if (t.terrainData != shared) continue;
            Undo.RecordObject(t, "Chapel terrain");
            t.terrainData = copy;
            var col = t.GetComponent<TerrainCollider>();
            if (col != null) { Undo.RecordObject(col, "Chapel terrain"); col.terrainData = copy; }
            n++;
        }
        if (n > 0) EditorSceneManager.MarkSceneDirty(scene);
        EditorPrefs.SetBool(DoneKey, true);
        Debug.Log("[AssignChapelTerrain] Done: " + n + " terrain(s) now use New Terrain Chapel. Save the scene (Ctrl+S).");
    }
}
