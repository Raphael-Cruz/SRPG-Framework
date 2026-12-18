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

    [Header("Availability and deadline")]
    [Tooltip("ON: the quest becomes AVAILABLE in the world by itself when the conditions below are met (its deadline " +
             "starts counting then, even if nobody has offered it to the player yet). OFF: it only exists once started.")]
    public bool autoAvailable = false;
    [Tooltip("When it becomes available (e.g. two days after another quest is completed).")]
    public QuestCondition availableWhen = new QuestCondition();
    [Tooltip("Optional second condition that must ALSO be met. Empty quest = ignored.")]
    public QuestCondition availableAlsoWhen = new QuestCondition();
    [Tooltip("ON: the codex lists it while it is only available (not taken yet), so the player sees the deadline coming.")]
    public bool listedWhenAvailable = false;
    [Tooltip("The game saves itself (AUTO slot) when this quest starts - e.g. A Day of Rest: the party has just " +
             "arrived in Kirkestrand after the intro battle.")]
    public bool autoSaveOnStart = false;
    [Tooltip("Days it can still be done, counted from the day it became available (or was started): available on day 10 " +
             "with 5 days = it can still be done on day 15, it EXPIRES on day 16. 0 = no limit. MAIN quests never expire.")]
    [Min(0)] public int timeLimitDays = 0;

    [Header("Deployment (from the War Room's codex)")]
    [Tooltip("ON: the party goes on this quest from the War Room (DEPLOY button in the codex) to a battle map.")]
    public bool deployable = false;
    [Tooltip("The battle map scene the party is deployed to (must be in the Build Profile).")]
    public string battleScene = "";
    [Tooltip("Objectives completed when the party DEPARTS (e.g. 'Travel to the mountain pass').")]
    public List<string> deployObjectives = new List<string>();
    [Tooltip("Objectives completed when the battle is WON (e.g. 'Eliminate the raiders').")]
    public List<string> battleObjectives = new List<string>();
    [Tooltip("Deploying is possible only from this stage on (0 = the first stage).")]
    [Min(0)] public int deployFromStage = 0;
    [Tooltip("Days the party is AWAY from the city on this operation (they pass when it ends, won or lost).")]
    [Min(0)] public int daysAway = 1;
    [Tooltip("Instead of a battle map: a place the party TRAVELS to and walks around in (e.g. Jernborough, by train). " +
             "It is loaded on top of the sleeping city; the party comes back by its TrainHome (ExpeditionTrip). " +
             "Set = DEPART travels there, the Battle Scene is not used.")]
    public string travelScene = "";
    [Tooltip("Object in the travel scene where the player arrives.")]
    public string travelSpawn = "SpawnPoint";

    /// <summary>The battle map exists in the Build Profile.</summary>
    public bool BattleSceneExists => !string.IsNullOrEmpty(battleScene) && Application.CanStreamedLevelBeLoaded(battleScene);

    /// <summary>DEPART is a trip to a walkable place (travelScene), not a battle.</summary>
    public bool IsTravel => !string.IsNullOrEmpty(travelScene);
    public bool TravelSceneExists => IsTravel && Application.CanStreamedLevelBeLoaded(travelScene);

    /// <summary>The party can be deployed on it right now (active, at or past the deploy stage, with a battle map or a travel scene).</summary>
    public bool CanDeploy => deployable && (IsTravel ? TravelSceneExists : BattleSceneExists) && QuestLog.IsActive(this) && QuestLog.StageOf(this) >= deployFromStage;

    [Tooltip("Starts by itself as soon as this quest is completed (e.g. 'Report to the Mayor' after 'The Mountain " +
             "Raiders'). Saves where this one is already done start it when loaded. Empty = none.")]
    public QuestData followUp;

    [Header("Interlude (MAIN quests): the main line between this quest and the next one")]
    [Tooltip("Shown as the main quest in progress (codex, War Room HUD, save slots) once this quest is completed, " +
             "until the next main quest starts. E.g. 'Two Days Off'. Empty = a general 'prepare for the next mission'.")]
    public LocalizedText interludeTitle;
    [Tooltip("E.g. 'Mads gave the party two days of rest. Explore the city and prepare for the next mission.'")]
    public LocalizedText interludeDescription;
    [Tooltip("What the player reads as the objectives meanwhile.")]
    public List<LocalizedText> interludeObjectives = new List<LocalizedText>();
    [Tooltip("After this many days of the interlude the party cannot rest any more until the next main quest starts " +
             "(e.g. A Day of Rest: 2 = Mads waits at his spot to start The Mountain Raiders). 0 = never locked.")]
    [Min(0)] public int interludeRestLockAfterDays = 0;
    [Tooltip("Why resting is locked during the interlude (shown to the player). Empty = a generic line.")]
    public LocalizedText interludeRestLockText;
    [Tooltip("Shown at the start of the day once the interlude locks resting (e.g. 'MADS IS WAITING FOR YOU'), with the " +
             "Interlude Rest Lock Text under it. Empty = no morning notice.")]
    public LocalizedText interludeRestLockNotice;

    [Header("Rewards (when the last stage is done)")]
    public int rewardGold;
    [Tooltip("Items given to the party inventory and listed in the QUEST COMPLETE window. A quest item (e.g. Favor of " +
             "the Forge) stays in the inventory until it is used or delivered.")]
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
    [Tooltip("Optional: the stage ends ONLY when this objective is done; the others are optional extras that never end it " +
             "(e.g. A Day Off: 'wait_mads' ends it, exploring and side quests do not). Empty = use Required.")]
    public string endsWith = "";
    [Tooltip("Main quests: after this many days in the stage the party cannot rest any more until the stage ends " +
             "(e.g. A Day Off: 2 = Mads is waiting). 0 = never locked.")]
    [Min(0)] public int restLockAfterDays = 0;
    [Tooltip("Why resting is locked (shown to the player). Empty = a generic line.")]
    public LocalizedText restLockText;
    [Tooltip("Shown at the start of the day once resting is locked (e.g. 'MADS IS WAITING FOR YOU'), with the Rest Lock " +
             "Text under it. Empty = no morning notice.")]
    public LocalizedText restLockNotice;

    [Tooltip("QUEST ITEM the party receives when this stage STARTS (a KeyItemData id in Resources/KeyItems, e.g. the " +
             "recovered shipment). It goes to the Bag with the 'Acquired' banner and stays there until it is DELIVERED: " +
             "it is taken away when the quest is completed. Empty = none.")]
    public string receiveKeyItem = "";
}

[Serializable]
public class QuestObjective
{
    [Tooltip("Id used by QuestDialogue / QuestArea / code to complete it (e.g. 'find_ingrid').")]
    public string id;
    [Tooltip("What the player reads: 'Find Ingrid near the blacksmith.'")]
    public LocalizedText text;
}

/// <summary>"While quest Q is between stage From and To": stage -1 = not started yet (also while only available),
/// stages 0, 1, 2..., QuestCondition.Completed (999) = the quest is over, QuestCondition.Failed (-2) = it failed,
/// QuestCondition.Expired (-3) = its days ran out (e.g. a follow-up quest: "-3..-3" = after it expired).
/// After Days: only once that many in-game days have passed in the quest's current stage (e.g. stage 999 + After
/// Days 2 = "two days after the quest was completed"). Until Days: only before that many days in the current stage
/// (e.g. 2..999 + Until Days 1 = "until the day after it was completed").</summary>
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
    [Tooltip("Only BEFORE this many in-game days in the quest's current stage (0 = no limit). E.g. stage 2..999 + Until Days 1 = " +
             "from stage 2 until the day after the quest was completed.")]
    [Min(0)] public int untilDays = 0;

    public const int NotStarted = -1, Completed = 999, Failed = -2, Expired = -3;

    public bool Met()
    {
        if (quest == null) return true;
        int s = QuestLog.StageOf(quest);
        if (s < fromStage || s > toStage) return false;
        if (afterDays > 0 && QuestLog.DaysInStage(quest) < afterDays) return false;
        return untilDays <= 0 || QuestLog.DaysInStage(quest) < untilDays;
    }
}
