using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// SRPG > Ritual > Replace Worshippers With Cultists   (run it with the ChapelScene open)
//
//  1. Turns OFF the placeholder "Worshipper" objects (they are only disabled, never deleted).
//  2. Every Caped_Cultist placed in the scene (the unrigged .obj) is swapped for the rigged, bowing prefab in
//     EXACTLY the same place, rotation, scale, parent and name. The old object is disabled, not deleted.
//     Cultists that already are the rigged prefab are kept and only configured.
//  3. Each cultist bows when the priest (PriestRig) walks past him, and stays bowed.
// Everything is undoable (Ctrl+Z) and the scene is marked as changed: save it to keep the result.
public static class ReplaceWorshippersWithCultists
{
    private const string ObjPath = "Assets/Art/3D assets/3D Models/NPCS/Caped_Cultist.obj";
    private const string RiggedFbx = "Assets/Art/3D assets/3D Models/NPCS/Caped_Cultist_Rigged/Caped_Cultist_Rigged.fbx";
    private const string PrefabPath = "Assets/Art/3D assets/3D Models/NPCS/Caped_Cultist_Rigged/Caped_Cultist_Bowing.prefab";

    [MenuItem("SRPG/Ritual/Replace Worshippers With Cultists")]
    public static void Run()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
        {
            CultistBowSetup.Run(); // builds the controller and the prefab
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        }
        if (prefab == null)
        {
            Debug.LogError("[ReplaceWorshippers] The bowing cultist prefab could not be created. Run SRPG > Setup Cultist Bow and check the Console.");
            return;
        }

        var scene = EditorSceneManager.GetActiveScene();
        List<GameObject> all = AllObjects();

        Transform priest = FindPriest(all);
        if (priest == null)
            Debug.LogWarning("[ReplaceWorshippers] The priest was not found (PriestRig / CongregationController.lookTarget). " +
                             "The cultists will react to the player; drag the priest into their 'Target' field.");

        Undo.SetCurrentGroupName("Replace Worshippers With Cultists");
        int group = Undo.GetCurrentGroup();

        // 1) Placeholder worshippers off (only the top-most one of each group).
        int worshippers = 0;
        foreach (GameObject go in all)
        {
            if (!go.name.StartsWith("Worshipper") || !go.activeSelf) continue;
            if (go.transform.parent != null && go.transform.parent.name.StartsWith("Worshipper")) continue;

            Undo.RecordObject(go, "Disable worshipper");
            go.SetActive(false);
            worshippers++;
        }

        // 2) Cultists: swap the .obj ones, configure the rigged ones.
        int swapped = 0, configured = 0;
        foreach (GameObject go in all)
        {
            if (go == null || !PrefabUtility.IsOutermostPrefabInstanceRoot(go)) continue;

            string source = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);

            if (source == ObjPath)
            {
                if (!go.activeSelf) continue; // already replaced earlier

                GameObject cultist = (GameObject)PrefabUtility.InstantiatePrefab(prefab, go.scene);
                Undo.RegisterCreatedObjectUndo(cultist, "Create cultist");

                Transform t = cultist.transform;
                t.SetParent(go.transform.parent, false);
                t.SetSiblingIndex(go.transform.GetSiblingIndex() + 1);
                t.localPosition = go.transform.localPosition;
                t.localRotation = go.transform.localRotation;
                t.localScale = go.transform.localScale;
                cultist.name = go.name;

                Configure(cultist, priest);

                Undo.RecordObject(go, "Disable old cultist");
                go.SetActive(false);
                go.name = go.name + " (OLD - unrigged)";
                swapped++;
            }
            else if (source == PrefabPath || source == RiggedFbx)
            {
                Configure(go, priest);
                configured++;
            }
        }

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(scene);

        Debug.Log($"[ReplaceWorshippers] Worshippers disabled: {worshippers}. Cultists swapped: {swapped}. " +
                  $"Rigged cultists configured: {configured}. Priest: {(priest != null ? priest.name : "none")}. Save the scene to keep it.");
    }

    private static void Configure(GameObject cultist, Transform priest)
    {
        BowWhenPassing bow = cultist.GetComponent<BowWhenPassing>();
        if (bow == null) bow = Undo.AddComponent<BowWhenPassing>(cultist);

        SerializedObject so = new SerializedObject(bow);
        if (priest != null) so.FindProperty("target").objectReferenceValue = priest;
        so.FindProperty("triggerMode").enumValueIndex = (int)BowWhenPassing.TriggerMode.PassesBy;
        so.ApplyModifiedProperties();
    }

    // The priest: whoever the congregation looks at, else the walking rig, else an object named PriestRig / Priest.
    private static Transform FindPriest(List<GameObject> all)
    {
        Ritual.CongregationController congregation = Object.FindObjectOfType<Ritual.CongregationController>(true);
        if (congregation != null && congregation.lookTarget != null) return congregation.lookTarget;

        Ritual.PriestWalkBob walk = Object.FindObjectOfType<Ritual.PriestWalkBob>(true);
        if (walk != null && walk.walkRig != null) return walk.walkRig;

        GameObject named = all.FirstOrDefault(g => g.name == "PriestRig") ?? all.FirstOrDefault(g => g.name == "Priest");
        return named != null ? named.transform : null;
    }

    private static List<GameObject> AllObjects()
    {
        var result = new List<GameObject>();
        foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                result.Add(t.gameObject);
        return result;
    }
}
