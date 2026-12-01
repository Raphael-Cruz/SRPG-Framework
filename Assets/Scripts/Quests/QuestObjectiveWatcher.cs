using UnityEngine;

/// <summary>
/// Completes a quest objective by itself when something happens in the world:
///   - Enter District: the player arrives in that district (scene name, e.g. 'Kirkestrand_Industrial');
///   - Side Quest Started: any SIDE quest starts (e.g. A Day Off's "Discover optional side quests").
/// Put it on an object of the city that stays (e.g. QuestWorld). Nothing happens while the quest is not active.
/// </summary>
public class QuestObjectiveWatcher : MonoBehaviour
{
    public enum When { EnterDistrict, SideQuestStarted }

    public QuestData quest;
    public string objective = "";
    public When when = When.EnterDistrict;
    [Tooltip("Enter District: the district's scene name.")]
    public string district = "";

    void Awake()
    {
        ExplorationDistrict.Switching += OnSwitching;
        QuestLog.Changed += OnQuest;
    }

    void OnDestroy()
    {
        ExplorationDistrict.Switching -= OnSwitching;
        QuestLog.Changed -= OnQuest;
    }

    void Start() { Check(); }

    void OnSwitching(ExplorationDistrict from, ExplorationDistrict to)
    {
        if (this == null || when != When.EnterDistrict || to == null) return;
        if (to.gameObject.scene.name == district) Done();
    }

    void OnQuest(QuestData q)
    {
        if (this == null) return;
        if (when == When.SideQuestStarted && q != null && q.kind == QuestKind.Side && QuestLog.IsActive(q)) Done();
        if (q == quest) Check();
    }

    // already true when the quest starts (a side quest taken before, the player already there)
    void Check()
    {
        if (quest == null || !QuestLog.IsActive(quest)) return;
        if (when == When.SideQuestStarted)
        {
            foreach (QuestData q in GameDatabase.Quests)
                if (q != null && q.kind == QuestKind.Side && QuestLog.StageOf(q) != -1) { Done(); return; }
        }
        else if (ExplorationDistrict.Current != null && ExplorationDistrict.Current.gameObject.scene.name == district) Done();
    }

    void Done()
    {
        if (quest != null && QuestLog.IsActive(quest) && !QuestLog.IsDone(quest, objective)) QuestLog.Complete(quest, objective);
    }
}
