using System;
using System.Collections.Generic;
using UnityEngine;

public enum QuestKind { Main, Side }

/// <summary>
/// A quest (Create > SRPG > Quest): a title, and STAGES done one after the other. Each stage has objectives that
/// can be done in ANY order; the stage is over when all of them are done (or "Required" of them), then the next
/// one starts. The world reacts to the current stage: QuestPresence (who / what is where), QuestDialogue (what an
/// NPC says, and which talk starts the quest or completes an objective), QuestArea (reaching a place).
/// </summary>
[CreateAssetMenu(menuName = "SRPG/Quest", fileName = "New Quest")]
public class QuestData : ScriptableObject
{
    [Tooltip("Unique id (saved games and other quests refer to it).")]
    public string id;
    public LocalizedText title;
    public LocalizedText description;
    public QuestKind kind = QuestKind.Main;

    public List<QuestStage> stages = new List<QuestStage>();

    [Tooltip("In-game days to finish it once started (0 = no limit). Each night (a bed) is one day; when the days run out the quest FAILS.")]
    [Min(0)] public int timeLimitDays = 0;

    [Header("Rewards (when the last stage is done)")]
    public int rewardGold;
    [ItemSearch] public List<string> rewardItems = new List<string>();

    public QuestStage StageAt(int i) => i >= 0 && i < stages.Count ? stages[i] : null;
}

[Serializable]
public class QuestStage
{
    [Tooltip("Optional name of this part of the quest (e.g. a sub-quest: 'An Unexpected Discovery').")]
    public LocalizedText title;
    public List<QuestObjective> objectives = new List<QuestObjective>();
    [Tooltip("How many objectives must be done to finish the stage (0 = all of them).")]
    [Min(0)] public int required = 0;
}

[Serializable]
public class QuestObjective
{
    [Tooltip("Id used by QuestDialogue / QuestArea / code to complete it (e.g. 'find_ingrid').")]
    public string id;
    [Tooltip("What the player reads: 'Find Ingrid near the blacksmith.'")]
    public LocalizedText text;
}

/// <summary>"While quest Q is between stage From and To": stage -1 = not started yet, stages 0, 1, 2..., and
/// QuestCondition.Completed (999) = the quest is over, QuestCondition.Failed (-2) = it ran out of time.
/// After Days: only once that many in-game days have passed in the quest's current stage (e.g. stage 999 + After
/// Days 2 = "two days after the quest was completed").</summary>
[Serializable]
public class QuestCondition
{
    public QuestData quest;
    [Tooltip("-1 = not started, 0 = first stage, 1 = second... 999 = completed.")]
    public int fromStage = -1;
    [Tooltip("-1 = not started, 0 = first stage, 1 = second... 999 = completed.")]
    public int toStage = 999;
    [Tooltip("Only after this many in-game days in the quest's current stage (0 = right away). E.g. stage 999 + 2 = two days after it was completed.")]
    [Min(0)] public int afterDays = 0;

    public const int NotStarted = -1, Completed = 999, Failed = -2;

    public bool Met()
    {
        if (quest == null) return true;
        int s = QuestLog.StageOf(quest);
        if (s < fromStage || s > toStage) return false;
        return afterDays <= 0 || QuestLog.DaysInStage(quest) >= afterDays;
    }
}
