using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// ONE-TIME change (runs by itself once, as soon as the ChapelScene is open in the Editor):
// the object named "Sparks" (alley) is replaced by the prefab "CFXR Electrified 3", in the same place, parent,
// rotation and scale. The old Sparks is only switched off and renamed "Sparks (OLD)", never deleted.
// One Undo step (Ctrl+Z). Save the scene to keep it. Afterwards this file can be deleted.
[InitializeOnLoad]
public static class ReplaceSparksWithElectrified
{
    const string SceneName = "ChapelScene";
    const string DoneKey = "SRPG.ReplaceSparks.v1";
    const string PrefabPath = "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Electric/CFXR Electrified 3.prefab";

    static ReplaceSparksWithElectrified()
    {
        if (EditorPrefs.GetBool(DoneKey, false)) return;
        EditorApplication.delayCall += TryRun;
        EditorSceneManager.sceneOpened += (s, m) => EditorApplication.delayCall += TryRun;
    }

    static void TryRun()
    {
        if (EditorPrefs.GetBool(DoneKey, false) || EditorApplication.isPlayingOrWillChangePlaymode) return;
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.name != SceneName) return;

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) { Debug.LogWarning("[ReplaceSparks] Prefab not found: " + PrefabPath); return; }

        var olds = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
            .Select(t => t.gameObject).Where(g => g.name == "Sparks").ToList();
        if (olds.Count == 0) { Debug.LogWarning("[ReplaceSparks] No object named 'Sparks' in " + SceneName); return; }

        Undo.IncrementCurrentGroup();
        foreach (var old in olds)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            Undo.RegisterCreatedObjectUndo(inst, "Replace Sparks");
            inst.transform.SetParent(old.transform.parent, false);
            inst.transform.SetPositionAndRotation(old.transform.position, old.transform.rotation);
            inst.transform.localScale = old.transform.localScale;
            inst.transform.SetSiblingIndex(old.transform.GetSiblingIndex() + 1);
            inst.SetActive(old.activeSelf);
            Undo.RecordObject(old, "Replace Sparks");
            old.SetActive(false);
            old.name = "Sparks (OLD)";
            inst.name = "Sparks";   // same name, so scripts/animation events that look for "Sparks" keep working
            Debug.Log("[ReplaceSparks] Replaced by CFXR Electrified 3 at " + inst.transform.position, inst);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorPrefs.SetBool(DoneKey, true);
        Debug.Log("[ReplaceSparks] Done. Save the scene (Ctrl+S). You can delete ReplaceSparksWithElectrified.cs.");
    }
}
