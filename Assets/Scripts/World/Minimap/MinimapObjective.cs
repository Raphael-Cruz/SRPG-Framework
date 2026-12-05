using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Where the minimap's blinking point goes: for the running quests (main ones first), the first that has
/// somewhere to go now -
///  1. a MinimapTarget, a QuestArea not reached yet, or an NPC whose talk completes an objective now
///     (QuestDialogue), nearest first, in the player's district;
///  2. the same in another loaded district: the door of this district that leads to that one;
///  3. a quest the party can deploy on: the War Room's door.
/// Null = nothing to show.
/// </summary>
public static class MinimapObjective
{
    public const string WarRoomScene = "WarRoom";

    static readonly List<QuestData> _quests = new List<QuestData>();

    public static Vector3? Find(ExplorationDistrict here, Vector3 from)
    {
        if (here == null) return null;
        _quests.Clear();
        foreach (QuestData q in QuestLog.All()) if (q != null && QuestLog.IsActive(q) && q.kind == QuestKind.Main) _quests.Add(q);
        foreach (QuestData q in QuestLog.All()) if (q != null && QuestLog.IsActive(q) && q.kind != QuestKind.Main) _quests.Add(q);

        var targets = FindObjects<MinimapTarget>();
        var areas = FindObjects<QuestArea>();
        var talks = FindObjects<QuestDialogue>();
        var doors = FindObjects<SceneDoor>();
        string hereScene = here.gameObject.scene.name;

        foreach (QuestData q in _quests)
        {
            Transform best = null; float bestD = float.MaxValue;
            string elsewhere = null;
            void Consider(Component c)
            {
                string scene = c.gameObject.scene.name;
                if (scene == hereScene)
                {
                    if (!c.gameObject.activeInHierarchy) return;      // not here now (an NPC who comes later)
                    float d = (c.transform.position - from).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = c.transform; }
                }
                else if (elsewhere == null) elsewhere = scene;
            }

            foreach (MinimapTarget t in targets) if (t.Wanted(q)) Consider(t);
            foreach (QuestArea a in areas)
                if (a.when.quest == q && !string.IsNullOrEmpty(a.objectiveId) && a.when.Met() && !QuestLog.IsDone(q, a.objectiveId)) Consider(a);
            foreach (QuestDialogue t in talks)
            {
                if (!t.enabled) continue;
                QuestDialogue.Entry e = t.Current();
                if (e != null && e.action == QuestDialogue.Action.CompleteObjective && e.when.quest == q) Consider(t);
            }

            if (best != null) return best.position;
            if (elsewhere != null)
            {
                Transform door = DoorTo(doors, hereScene, elsewhere);
                if (door != null) return door.position;
            }
            if (q.CanDeploy)
            {
                Transform door = DoorTo(doors, hereScene, WarRoomScene);
                if (door != null) return door.position;
            }
        }
        return null;
    }

    static T[] FindObjects<T>() where T : Object => Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);

    static Transform DoorTo(SceneDoor[] doors, string hereScene, string toScene)
    {
        foreach (SceneDoor d in doors)
            if (d.gameObject.scene.name == hereScene && d.gameObject.activeInHierarchy && d.TargetScene == toScene) return d.transform;
        return null;
    }
}
