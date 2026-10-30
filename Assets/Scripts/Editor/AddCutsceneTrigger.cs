using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Splines;

// ONE-TIME change (runs by itself once, or by hand: Tools > Add cutscene trigger): adds the CutsceneTrigger to the
// object named "cutscene" (it needs the Collider you already have), finds its spline and the dead NPC, and makes the
// Collider a Trigger. Nothing is deleted. Afterwards fill the "Music" field in the Inspector and save the scene.
// Then this file can be deleted.
[InitializeOnLoad]
public static class AddCutsceneTrigger
{
    const string DoneKey = "SRPG.AddCutsceneTrigger.v1";

    static AddCutsceneTrigger()
    {
        if (EditorPrefs.GetBool(DoneKey, false)) return;
        EditorApplication.delayCall += TryRun;
        EditorSceneManager.sceneOpened += (s, m) => EditorApplication.delayCall += TryRun;
    }

    [MenuItem("Tools/Add cutscene trigger")]
    static void RunByHand() { EditorPrefs.SetBool(DoneKey, false); TryRun(); }

    static void TryRun()
    {
        if (EditorPrefs.GetBool(DoneKey, false) || EditorApplication.isPlayingOrWillChangePlaymode) return;

        GameObject cut = null; UnityEngine.SceneManagement.Scene scene = default;
        for (int i = 0; i < EditorSceneManager.sceneCount && cut == null; i++)
        {
            var sc = EditorSceneManager.GetSceneAt(i);
            if (!sc.isLoaded) continue;
            cut = sc.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                .Select(t => t.gameObject).FirstOrDefault(g => g.name.ToLowerInvariant() == "cutscene");
            if (cut != null) scene = sc;
        }
        if (cut == null) { Debug.LogWarning("[Cutscene] No object named 'cutscene' in the open scenes."); return; }

        var trigger = cut.GetComponent<CutsceneTrigger>();
        if (trigger == null) trigger = Undo.AddComponent<CutsceneTrigger>(cut);

        var col = cut.GetComponent<Collider>();
        if (col == null) Debug.LogWarning("[Cutscene] 'cutscene' has no Collider on itself.", cut);
        else if (!col.isTrigger) { Undo.RecordObject(col, "Cutscene trigger"); col.isTrigger = true; }

        Undo.RecordObject(trigger, "Cutscene trigger");
        if (trigger.spline == null)
        {
            trigger.spline = cut.GetComponentInChildren<SplineContainer>(true);
            if (trigger.spline == null)
                trigger.spline = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<SplineContainer>(true))
                    .FirstOrDefault(s => s.name.ToLowerInvariant().Contains("cutscene"));
        }
        if (trigger.deadNpc == null)
        {
            var npc = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                .FirstOrDefault(t => t.name.ToLowerInvariant() == "dead_npc_dead");
            if (npc != null) trigger.deadNpc = npc;
        }
        EditorUtility.SetDirty(trigger);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorPrefs.SetBool(DoneKey, true);
        Debug.Log("[Cutscene] Trigger added to '" + cut.name + "'. Spline: " + (trigger.spline != null ? trigger.spline.name : "NOT FOUND (fill it in)")
            + ", dead NPC: " + (trigger.deadNpc != null ? trigger.deadNpc.name : "NOT FOUND") + ". Now choose the Music and save the scene.", cut);
    }
}
