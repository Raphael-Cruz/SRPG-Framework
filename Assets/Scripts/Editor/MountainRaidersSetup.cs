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
        GameObject ingridCopy = Copy(ingrid, group.transform, "Ingrid (Meeting)", Ground(spot.position + right * 2.3f - fwd * 0.6f), spot.rotation * Quaternion.Euler(0f, -20f, 0f));
        GameObject gunnarCopy = Copy(gunnar, group.transform, "Gunnar (Meeting)", Ground(spot.position - right * 2.4f - fwd * 0.6f), spot.rotation * Quaternion.Euler(0f, 20f, 0f));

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

    // ------------------------------------------------------------------ after the meeting: the party waits in the War Room

    public const string PartyFlag = "mountain_raiders:party_in_war_room";

    /// <summary>
    /// Tools > SRPG > Quests > The Mountain Raiders - Party To War Room (Kirkestrand + WarRoom open, both saved):
    /// once the quest is taken and Ivar walks away from the meeting (past the lamp at the top of Stairs 1, past the
    /// messenger boy, or through any door to another district) the three leave the meeting spot and wait, idle,
    /// spread around the War Room until the quest is over. Made once (nothing changes if it already exists).
    /// </summary>
    [MenuItem("Tools/SRPG/Quests/The Mountain Raiders - Party To War Room")]
    public static void PartyToWarRoomMenu()
    {
        Scene city = SceneManager.GetSceneByName("Kirkestrand"), war = SceneManager.GetSceneByName("WarRoom");
        if (!city.isLoaded || !war.isLoaded) { Debug.LogError("[MountainRaidersSetup] Open Kirkestrand and WarRoom first."); return; }
        if (city.isDirty || war.isDirty) { Debug.LogError("[MountainRaidersSetup] Save Kirkestrand and WarRoom first."); return; }
        Debug.Log("[MountainRaidersSetup] " + PartyToWarRoom(city, war));
        EditorSceneManager.MarkSceneDirty(city); EditorSceneManager.SaveScene(city);
        EditorSceneManager.MarkSceneDirty(war); EditorSceneManager.SaveScene(war);
    }

    public static string PartyToWarRoom(Scene city, Scene war)
    {
        var q2 = AssetDatabase.LoadAssetAtPath<QuestData>("Assets/Data/Quests/The Mountain Raiders.asset");
        GameObject questWorld = Root(city, "QuestWorld");
        Transform meeting = questWorld != null ? questWorld.transform.Find("Meeting - The Mountain Raiders") : null;
        if (q2 == null || meeting == null) return "The meeting is not set up in Kirkestrand (run Set Up The Mountain Raiders first).";
        string r = "";

        // 1) the meeting spot is empty once the flag is set
        Transform cityPresence = questWorld.transform.Find("Presence - Meeting (The Mountain Raiders)");
        if (cityPresence != null)
        {
            var p = cityPresence.GetComponent<QuestPresence>();
            p.worldFlag = PartyFlag; p.flagMustBeSet = false;
            EditorUtility.SetDirty(p);
            r += "meeting spot empties with the flag; ";
        }

        // 2) what sets the flag (while the quest is on): past the lamp, past the messenger boy, another district
        if (questWorld.transform.Find("Party Leaves The Meeting") == null)
        {
            var group = new GameObject("Party Leaves The Meeting").transform;
            group.SetParent(questWorld.transform, false);
            Box(group, "Past The Lamp (top of Stairs 1)", new Vector3(-258f, 4f, -364.2f), new Vector3(24f, 6f, 3f), q2);
            Box(group, "Past The Messenger Boy", new Vector3(-305.5f, 4.5f, -333.6f), new Vector3(3f, 6f, 24f), q2);
            var leave = new GameObject("Leaves Kirkestrand (any door)").AddComponent<QuestFlagTrigger>();
            leave.transform.SetParent(group, false);
            leave.when = Cond(q2, 0, 0); leave.worldFlag = PartyFlag; leave.leavesThisDistrict = true;
            r += "triggers added; ";
        }

        // 3) in the War Room: copies of the three, idle, spread around the room
        GameObject warWorld = Root(war, "QuestWorld (War Room)");
        if (warWorld == null)
        {
            warWorld = new GameObject("QuestWorld (War Room)");
            SceneManager.MoveGameObjectToScene(warWorld, war);
        }
        if (warWorld.transform.Find("Party (The Mountain Raiders)") == null)
        {
            var party = new GameObject("Party (The Mountain Raiders)");
            SceneManager.MoveGameObjectToScene(party, war);
            party.transform.SetParent(warWorld.transform, false);
            Place(meeting.Find("Mads (Meeting)"), party.transform, "Mads (War Room)", new Vector3(801.3f, 0f, 801.1f), 270f, war);
            Place(meeting.Find("Ingrid (Meeting)"), party.transform, "Ingrid (War Room)", new Vector3(797.3f, 0f, 803.4f), 160f, war);
            Place(meeting.Find("Gunnar (Meeting)"), party.transform, "Gunnar (War Room)", new Vector3(803.6f, 0f, 801.9f), 250f, war);
            party.SetActive(false);

            var here = new GameObject("Presence - Party (The Mountain Raiders)").AddComponent<QuestPresence>();
            SceneManager.MoveGameObjectToScene(here.gameObject, war);
            here.transform.SetParent(warWorld.transform, false);
            here.when = Cond(q2, 0, 0);
            here.alsoWhen = new QuestCondition();
            here.worldFlag = PartyFlag; here.flagMustBeSet = true;
            here.targets = new List<GameObject> { party };
            r += "party in the War Room; ";
        }
        return r == "" ? "Already set up." : r;
    }

    static void Box(Transform parent, string name, Vector3 center, Vector3 size, QuestData q2)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = center;
        var box = go.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = size;
        var t = go.AddComponent<QuestFlagTrigger>();
        t.when = Cond(q2, 0, 0); t.worldFlag = PartyFlag;
    }

    // a copy of a meeting NPC in the War Room: only its talks for while the quest is on (no "start the quest" talk)
    static void Place(Transform src, Transform parent, string name, Vector3 pos, float yaw, Scene war)
    {
        if (src == null) return;
        GameObject c = Object.Instantiate(src.gameObject);
        c.name = name;
        SceneManager.MoveGameObjectToScene(c, war);
        c.transform.SetParent(parent, false);
        c.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        c.SetActive(true);
        // their War Room talks ("Mads - War Room"...), when written
        var talk = AssetDatabase.LoadAssetAtPath<DialogueSequence>(Dlg + name.Replace(" (War Room)", "") + " - War Room.asset");
        foreach (var qd in c.GetComponentsInChildren<QuestDialogue>(true))
        {
            qd.entries.RemoveAll(e => e.when == null || e.when.fromStage < 0 || e.action == QuestDialogue.Action.StartQuest);
            if (talk != null) foreach (var e in qd.entries) e.dialogue = talk;
        }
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
