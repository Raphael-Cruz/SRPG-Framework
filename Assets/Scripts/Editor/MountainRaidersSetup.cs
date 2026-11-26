using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tools > SRPG > Quests > Set Up The Mountain Raiders: puts the second main quest's meeting into Kirkestrand.
/// Two days after "A Day of Rest" is completed, Mads, Ingrid and Gunnar wait at Mads' first spot (copies of the
/// three NPCs under QuestWorld/Meeting - The Mountain Raiders); the usual Ingrid and Gunnar are away meanwhile.
/// Talking to Mads plays "Mads - Meeting at the Pub" and starts the quest; afterwards he reminds the player to
/// leave from the War Room (the codex's DEPLOY). The group leaves once the quest is completed.
/// Made once: if the meeting already exists nothing is changed.
/// </summary>
public static class MountainRaidersSetup
{
    const string Dlg = "Assets/Data/Dialogues/Quests/The Mountain Raiders/";

    [MenuItem("Tools/SRPG/Quests/Set Up The Mountain Raiders (Kirkestrand)")]
    public static void SetUp()
    {
        Scene city = SceneManager.GetSceneByName("Kirkestrand");
        if (!city.IsValid() || !city.isLoaded) { Debug.LogError("[MountainRaidersSetup] Open Kirkestrand first."); return; }
        if (city.isDirty) { Debug.LogError("[MountainRaidersSetup] Save Kirkestrand first (it has unsaved changes)."); return; }
        if (Wire(city) == null) return;
        EditorSceneManager.MarkSceneDirty(city);
        EditorSceneManager.SaveScene(city);
        Debug.Log("[MountainRaidersSetup] The Mountain Raiders meeting is in Kirkestrand.");
    }

    /// <summary>Builds the meeting in the scene (also usable in play mode for a test). Returns the group, or null.</summary>
    public static GameObject Wire(Scene city)
    {
        var q1 = AssetDatabase.LoadAssetAtPath<QuestData>("Assets/Data/Quests/A Day of Rest.asset");
        var q2 = AssetDatabase.LoadAssetAtPath<QuestData>("Assets/Data/Quests/The Mountain Raiders.asset");
        if (q1 == null || q2 == null) { Debug.LogError("[MountainRaidersSetup] Quest assets missing."); return null; }

        GameObject questWorld = Root(city, "QuestWorld");
        GameObject mads = Root(city, "Mads"), ingrid = Root(city, "Ingrid"), gunnar = Root(city, "Gunnar");
        if (questWorld == null || mads == null || ingrid == null || gunnar == null) { Debug.LogError("[MountainRaidersSetup] QuestWorld / Mads / Ingrid / Gunnar not found in Kirkestrand."); return null; }
        if (questWorld.transform.Find("Meeting - The Mountain Raiders") != null) { Debug.Log("[MountainRaidersSetup] Already set up."); return questWorld.transform.Find("Meeting - The Mountain Raiders").gameObject; }

        // the group: copies of the three, at Mads' first spot
        var group = new GameObject("Meeting - The Mountain Raiders");
        group.transform.SetParent(questWorld.transform, false);
        Transform spot = mads.transform;
        Vector3 right = spot.right; right.y = 0f; right.Normalize();
        Vector3 fwd = spot.forward; fwd.y = 0f; fwd.Normalize();

        GameObject madsCopy = Copy(mads, group.transform, "Mads (Meeting)", spot.position, spot.rotation);
        GameObject ingridCopy = Copy(ingrid, group.transform, "Ingrid (Meeting)", Ground(spot.position + right * 1.4f - fwd * 0.35f), spot.rotation * Quaternion.Euler(0f, -20f, 0f));
        GameObject gunnarCopy = Copy(gunnar, group.transform, "Gunnar (Meeting)", Ground(spot.position - right * 1.5f - fwd * 0.35f), spot.rotation * Quaternion.Euler(0f, 20f, 0f));

        Talk(madsCopy, new[]
        {
            Entry(Cond(q2, -1, -1), Cond(q1, QuestCondition.Completed, QuestCondition.Completed, 2), "Mads - Meeting at the Pub", QuestDialogue.Action.StartQuest),
            Entry(Cond(q2, 0, 0), null, "Mads - Reminder (War Room)", QuestDialogue.Action.None),
        });
        Talk(ingridCopy, new[]
        {
            Entry(Cond(q2, -1, -1), null, "Ingrid - Before the Meeting", QuestDialogue.Action.None),
            Entry(Cond(q2, 0, 0), null, "Ingrid - After the Meeting", QuestDialogue.Action.None),
        });
        Talk(gunnarCopy, new[]
        {
            Entry(Cond(q2, -1, -1), null, "Gunnar - Before the Meeting", QuestDialogue.Action.None),
            Entry(Cond(q2, 0, 0), null, "Gunnar - After the Meeting", QuestDialogue.Action.None),
        });
        group.SetActive(false);

        // there: two days after A Day of Rest, until The Mountain Raiders is done
        var here = new GameObject("Presence - Meeting (The Mountain Raiders)").AddComponent<QuestPresence>();
        here.transform.SetParent(questWorld.transform, false);
        here.when = Cond(q2, -1, 0);
        here.alsoWhen = Cond(q1, QuestCondition.Completed, QuestCondition.Completed, 2);
        here.targets = new List<GameObject> { group };

        // meanwhile the usual Ingrid and Gunnar are away
        var away = new GameObject("Presence - Ingrid and Gunnar at the meeting").AddComponent<QuestPresence>();
        away.transform.SetParent(questWorld.transform, false);
        away.when = Cond(q2, -1, 0);
        away.alsoWhen = Cond(q1, QuestCondition.Completed, QuestCondition.Completed, 2);
        away.hideWhileMet = true;
        away.targets = new List<GameObject> { ingrid, gunnar };
        return group;
    }

    static GameObject Root(Scene s, string name)
    {
        foreach (GameObject r in s.GetRootGameObjects()) if (r.name == name) return r;
        return null;
    }

    static GameObject Copy(GameObject src, Transform parent, string name, Vector3 pos, Quaternion rot)
    {
        bool was = src.activeSelf;
        GameObject c = Object.Instantiate(src, parent);
        c.name = name;
        c.SetActive(true);
        c.transform.SetPositionAndRotation(pos, rot);
        // only what the meeting says (their usual quest talks do not belong here)
        foreach (var qd in c.GetComponentsInChildren<QuestDialogue>(true)) qd.entries.Clear();
        foreach (var qa in c.GetComponentsInChildren<QuestAutoTalk>(true)) Object.DestroyImmediate(qa);
        return c;
    }

    static Vector3 Ground(Vector3 p)
    {
        Physics.SyncTransforms();
        if (Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 8f, ~0, QueryTriggerInteraction.Ignore)) return hit.point;
        Terrain t = Terrain.activeTerrain;
        if (t != null) p.y = t.SampleHeight(p) + t.transform.position.y;
        return p;
    }

    static QuestCondition Cond(QuestData q, int from, int to, int afterDays = 0) =>
        new QuestCondition { quest = q, fromStage = from, toStage = to, afterDays = afterDays };

    static QuestDialogue.Entry Entry(QuestCondition when, QuestCondition also, string dialogue, QuestDialogue.Action action)
    {
        return new QuestDialogue.Entry
        {
            when = when,
            alsoWhen = also ?? new QuestCondition(),
            dialogue = AssetDatabase.LoadAssetAtPath<DialogueSequence>(Dlg + dialogue + ".asset"),
            action = action,
        };
    }

    static void Talk(GameObject npc, QuestDialogue.Entry[] entries)
    {
        var trigger = npc.GetComponentInChildren<NPCDialogueTrigger>(true);
        if (trigger == null) { Debug.LogWarning("[MountainRaidersSetup] " + npc.name + " has no NPCDialogueTrigger."); return; }
        var qd = trigger.GetComponent<QuestDialogue>();
        if (qd == null) qd = trigger.gameObject.AddComponent<QuestDialogue>();
        qd.entries = new List<QuestDialogue.Entry>(entries);
    }
}
