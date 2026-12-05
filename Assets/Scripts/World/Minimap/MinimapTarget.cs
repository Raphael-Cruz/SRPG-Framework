using UnityEngine;

/// <summary>
/// "Go here": the minimap's blinking point shows this object while 'When' is met and 'Objective' (if any) is not
/// done yet. Talks that complete an objective (QuestDialogue) and 'reach a place' areas (QuestArea) are found by
/// themselves; this is for anything else (e.g. a place to look at before an objective exists).
/// </summary>
public class MinimapTarget : MonoBehaviour
{
    public QuestCondition when = new QuestCondition();
    [Tooltip("Optional: the point goes away once this objective of 'When's quest is done.")]
    public string objectiveId = "";

    public bool Wanted(QuestData forQuest)
    {
        if (when.quest != forQuest || !when.Met()) return false;
        return string.IsNullOrEmpty(objectiveId) || !QuestLog.IsDone(when.quest, objectiveId);
    }
}
