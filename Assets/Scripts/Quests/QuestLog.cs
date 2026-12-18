using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The player's quests. States: LOCKED (nothing yet) -> AVAILABLE (exists in the world, its deadline runs; still
/// stage -1) -> ACTIVE (stage 0, 1, 2...) -> COMPLETED (999) / FAILED (-2) / EXPIRED (-3, its days ran out).
/// StageOf(quest) gives the stage number QuestConditions use.
///
/// Deadlines (QuestData.timeLimitDays) count from the day the quest became available (or started, if it never was
/// "available" first) and include the last day. MAIN quests never expire. A quest the party is deployed on does not
/// expire while they are away.
/// Saved by SaveSystem (Export / Import).
/// </summary>
public static class QuestLog
{
    class Progress
    {
        public int stage = -1;
        public readonly HashSet<string> done = new HashSet<string>();   // objectives done in the current stage
        public int startDay = 1;      // in-game day the quest started
        public int stageDay = 1;      // in-game day the current stage began (QuestCondition.afterDays)
        public int availableDay = 0;  // in-game day it became available (0 = never "available" before starting)
    }

    [Serializable]
    public class SavedQuest
    {
        public string id;
        public int stage, startDay, stageDay, availableDay;
        public List<string> done = new List<string>();
    }

    static readonly Dictionary<string, Progress> _quests = new Dictionary<string, Progress>();
    static readonly Dictionary<string, QuestData> _known = new Dictionary<string, QuestData>();

    /// <summary>Something changed in this quest (available, started, an objective, a new stage, completed, expired).</summary>
    public static event Action<QuestData> Changed;
    /// <summary>A message for the player (QuestToastUI shows it): header, text.</summary>
    public static event Action<string, string> Message;

    /// <summary>The quest the party is deployed on right now (it does not expire while they are away).</summary>
    public static QuestData Deployed { get; set; }

    static readonly LocalizedText HNewQuest = new LocalizedText("NEW QUEST", "NOVA MISSÃO");
    static readonly LocalizedText HObjectiveDone = new LocalizedText("OBJECTIVE COMPLETE", "OBJETIVO CONCLUÍDO");
    static readonly LocalizedText HNewObjective = new LocalizedText("NEW OBJECTIVE", "NOVO OBJETIVO");
    static readonly LocalizedText HQuestDone = new LocalizedText("QUEST COMPLETE", "MISSÃO CONCLUÍDA");
    static readonly LocalizedText HQuestFailed = new LocalizedText("QUEST FAILED", "MISSÃO FALHOU");
    static readonly LocalizedText HQuestExpired = new LocalizedText("QUEST EXPIRED", "MISSÃO EXPIRADA");

    static string Key(QuestData q) => q == null ? "" : (string.IsNullOrEmpty(q.id) ? q.name : q.id);

    static Progress Of(QuestData q, bool create)
    {
        string k = Key(q);
        if (_quests.TryGetValue(k, out Progress p)) return p;
        if (!create) return null;
        p = new Progress(); _quests[k] = p; _known[k] = q;
        return p;
    }

    public static int StageOf(QuestData q)
    {
        if (q == null) return -1;
        Progress p = Of(q, false);
        return p == null ? -1 : p.stage;
    }

    public static bool IsActive(QuestData q) { int s = StageOf(q); return s >= 0 && s != QuestCondition.Completed; }
    public static bool IsCompleted(QuestData q) => StageOf(q) == QuestCondition.Completed;
    public static bool IsFailed(QuestData q) => StageOf(q) == QuestCondition.Failed;
    public static bool IsExpired(QuestData q) => StageOf(q) == QuestCondition.Expired;
    /// <summary>Over: completed, failed or expired.</summary>
    public static bool IsFinished(QuestData q) { int s = StageOf(q); return s == QuestCondition.Completed || s == QuestCondition.Failed || s == QuestCondition.Expired; }
    /// <summary>Exists in the world but not taken yet.</summary>
    public static bool IsAvailable(QuestData q) { Progress p = Of(q, false); return p != null && p.stage == -1 && p.availableDay > 0; }

    /// <summary>In-game days since the quest's current stage began (completed / failed count too; 0 if not started).</summary>
    public static int DaysInStage(QuestData q)
    {
        Progress p = Of(q, false);
        return p == null || p.stage == -1 ? 0 : GameCalendar.Day - p.stageDay;
    }

    /// <summary>The last day the quest can still be done (-1 = no deadline: no limit, a main quest, or not running).</summary>
    public static int DeadlineDay(QuestData q)
    {
        if (q == null || q.timeLimitDays <= 0 || q.kind == QuestKind.Main) return -1;
        Progress p = Of(q, false);
        if (p == null || (p.stage < 0 && p.availableDay <= 0) || IsFinished(q)) return -1;
        int from = p.availableDay > 0 ? p.availableDay : p.startDay;
        return from + q.timeLimitDays;
    }

    /// <summary>Days left INCLUDING today (1 = today is the last day; -1 = no deadline).</summary>
    public static int DaysLeft(QuestData q)
    {
        int d = DeadlineDay(q);
        return d < 0 ? -1 : Mathf.Max(0, d - GameCalendar.Day + 1);
    }

    public static bool IsDone(QuestData q, string objectiveId)
    {
        Progress p = Of(q, false);
        return p != null && (p.stage == QuestCondition.Completed || p.done.Contains(objectiveId));
    }

    /// <summary>The quests the codex shows: started ones, and available ones that ask to be listed (active first).</summary>
    public static List<QuestData> All()
    {
        var list = new List<QuestData>();
        foreach (var kv in _known)
        {
            Progress p = _quests[kv.Key];
            if (p.stage != -1 || (p.availableDay > 0 && kv.Value.listedWhenAvailable)) list.Add(kv.Value);
        }
        list.Sort((a, b) => (IsActive(b) || IsAvailable(b)).CompareTo(IsActive(a) || IsAvailable(a)));
        return list;
    }

    /// <summary>The quest exists in the world now (its deadline starts). Done by itself for quests with Auto Available.</summary>
    public static void MakeAvailable(QuestData q)
    {
        if (q == null) return;
        Progress p = Of(q, true);
        if (p.stage != -1 || p.availableDay > 0) return;
        p.availableDay = GameCalendar.Day;
        Changed?.Invoke(q);
    }

    public static void Start(QuestData q)
    {
        if (q == null || StageOf(q) >= 0 || IsFinished(q)) return;
        Progress p = Of(q, true);
        p.stage = 0; p.done.Clear();
        p.startDay = p.stageDay = GameCalendar.Day;
        Message?.Invoke(HNewQuest.Current, q.title.Current);
        Changed?.Invoke(q);
        AnnounceStage(q, 0, false);
        GiveStageItem(q, 0);
        if (q.autoSaveOnStart) SaveSystem.AutoSaveSoon();
    }

    /// <summary>An objective of the CURRENT stage is done (ignored for other stages / quests not active).</summary>
    public static void Complete(QuestData q, string objectiveId)
    {
        if (!IsActive(q) || string.IsNullOrEmpty(objectiveId)) return;
        Progress p = Of(q, false);
        QuestStage stage = q.StageAt(p.stage);
        if (stage == null) return;
        QuestObjective obj = stage.objectives.Find(o => o.id == objectiveId);
        if (obj == null || !p.done.Add(objectiveId)) return;

        int need = stage.required > 0 ? Mathf.Min(stage.required, stage.objectives.Count) : stage.objectives.Count;
        bool over = string.IsNullOrEmpty(stage.endsWith) ? p.done.Count >= need : objectiveId == stage.endsWith;
        // objectives are not announced (too much on screen): only a new quest and the end of one are; the codex
        // and the minimap's blinking point show what to do next
        if (!over)
        {
            Changed?.Invoke(q);
            return;
        }

        // the stage is over: the next one, or the end of the quest
        p.done.Clear();
        p.stage++;
        p.stageDay = GameCalendar.Day;
        if (p.stage >= q.stages.Count)
        {
            p.stage = QuestCondition.Completed;
            p.stageDay = GameCalendar.Day;
            TakeQuestItems(q);
            GiveRewards(q);
            Message?.Invoke(HQuestDone.Current, q.title.Current);
            Changed?.Invoke(q);
            RefreshAvailability();
            return;
        }
        Changed?.Invoke(q);
        AnnounceStage(q, p.stage, true);
        GiveStageItem(q, p.stage);
    }

    /// <summary>The stage's QUEST ITEM (QuestStage.receiveKeyItem) goes to the Bag, with the 'Acquired' banner (it waits
    /// until the battle / loading / talk in front is over).</summary>
    static void GiveStageItem(QuestData q, int stageIndex)
    {
        QuestStage s = q.StageAt(stageIndex);
        if (s == null || string.IsNullOrEmpty(s.receiveKeyItem) || KeyItemBag.Has(s.receiveKeyItem)) return;
        KeyItemData item = KeyItemBag.Find(s.receiveKeyItem);
        if (item == null) { Debug.LogWarning("[QuestLog] key item not found: " + s.receiveKeyItem); return; }
        KeyItemBag.Add(s.receiveKeyItem);
        ItemPickupBanner.Show(item);
    }

    /// <summary>Quest items are kept until they are delivered: completing the quest takes them from the Bag.</summary>
    static void TakeQuestItems(QuestData q)
    {
        foreach (QuestStage s in q.stages)
            if (s != null && !string.IsNullOrEmpty(s.receiveKeyItem))
                KeyItemBag.Remove(s.receiveKeyItem, KeyItemBag.Count(s.receiveKeyItem));
    }

    /// <summary>A new day (GameCalendar): quests past their last day expire, then quests may become available.</summary>
    public static void OnNewDay()
    {
        var expired = new List<QuestData>();
        foreach (var kv in _known)
        {
            QuestData q = kv.Value;
            if (q == Deployed) continue;
            int last = DeadlineDay(q);
            if (last > 0 && GameCalendar.Day > last && (IsActive(q) || IsAvailable(q))) expired.Add(q);
        }
        foreach (QuestData q in expired) Expire(q);
        RefreshAvailability();
        // conditions with "after days" may have changed
        foreach (var kv in new List<QuestData>(_known.Values)) if (!expired.Contains(kv)) Changed?.Invoke(kv);
    }

    /// <summary>Quests with Auto Available whose conditions are met now become available.</summary>
    public static void RefreshAvailability()
    {
        foreach (QuestData q in GameDatabase.Quests)
        {
            if (q == null || !q.autoAvailable || StageOf(q) != -1 || IsAvailable(q)) continue;
            if (q.availableWhen != null && q.availableWhen.Met() && (q.availableAlsoWhen == null || q.availableAlsoWhen.Met())) MakeAvailable(q);
        }
        StartFollowUps();
    }

    /// <summary>A completed quest's follow-up starts by itself (also after loading a save made before it existed).</summary>
    public static void StartFollowUps()
    {
        foreach (QuestData q in GameDatabase.Quests)
            if (q != null && q.followUp != null && IsCompleted(q) && StageOf(q.followUp) == -1) Start(q.followUp);
    }

    public static void Fail(QuestData q)
    {
        if (!IsActive(q)) return;
        Progress p = Of(q, false);
        p.stage = QuestCondition.Failed; p.done.Clear(); p.stageDay = GameCalendar.Day;
        Message?.Invoke(HQuestFailed.Current, q.title.Current);
        Changed?.Invoke(q);
    }

    /// <summary>Its days ran out (available or active): the narrative can react to stage -3 (QuestCondition.Expired).</summary>
    public static void Expire(QuestData q)
    {
        if (q == null || !(IsActive(q) || IsAvailable(q))) return;
        Progress p = Of(q, false);
        bool wasTaken = p.stage >= 0;
        p.stage = QuestCondition.Expired; p.done.Clear(); p.stageDay = GameCalendar.Day;
        if (wasTaken || q.listedWhenAvailable) Message?.Invoke(HQuestExpired.Current, q.title.Current);
        Changed?.Invoke(q);
    }

    // ------------------------------------------------------------------ the main line between two main quests

    static readonly LocalizedText TInterlude = new LocalizedText("Preparations", "Preparativos");
    static readonly LocalizedText TInterludeText = new LocalizedText("Explore the city and prepare the party for the next mission.", "Explore a cidade e prepare o grupo para a próxima missão.");
    static readonly LocalizedText TInterludeObjective = new LocalizedText("Prepare for the next mission.", "Prepare-se para a próxima missão.");

    /// <summary>The main line never stops: while NO main quest is in progress, the main quest completed last shows
    /// its interlude ("Two Days Off"...) as the main quest in progress. Null = a main quest is active (or none done yet).</summary>
    public static QuestData InterludeOf()
    {
        QuestData last = null; int lastDay = int.MinValue;
        foreach (var kv in _known)
        {
            QuestData q = kv.Value;
            if (q.kind != QuestKind.Main) continue;
            if (IsActive(q)) return null;
            Progress p = _quests[kv.Key];
            if (p.stage == QuestCondition.Completed && p.stageDay >= lastDay) { last = q; lastDay = p.stageDay; }
        }
        return last;
    }

    public static string InterludeTitle(QuestData q) => !string.IsNullOrEmpty(q.interludeTitle.Current) ? q.interludeTitle.Current : TInterlude.Current;
    public static string InterludeDescription(QuestData q) => !string.IsNullOrEmpty(q.interludeDescription.Current) ? q.interludeDescription.Current : TInterludeText.Current;
    public static List<string> InterludeObjectives(QuestData q)
    {
        var list = new List<string>();
        if (q.interludeObjectives != null) foreach (var o in q.interludeObjectives) if (!string.IsNullOrEmpty(o.Current)) list.Add(o.Current);
        if (list.Count == 0) list.Add(TInterludeObjective.Current);
        return list;
    }

    /// <summary>A message for the player that is not about one quest (e.g. "you were away for 2 days").</summary>
    public static void Notify(string header, string text) => Message?.Invoke(header, text);

    /// <summary>OFF: "new objective" messages are not shown (only new / completed / failed / expired quests).</summary>
    static readonly bool AnnounceObjectives = false;

    static void AnnounceStage(QuestData q, int stageIndex, bool isNew)
    {
        // new objectives are not announced any more (see Complete): kept as the one place to bring it back
        if (!AnnounceObjectives) return;
        QuestStage s = q.StageAt(stageIndex);
        if (s == null) return;
        foreach (QuestObjective o in s.objectives)
            Message?.Invoke(HNewObjective.Current, o.text.Current);
    }

    /// <summary>A quest WITH rewards (gold / items) was completed and they were given (the QUEST COMPLETE window).</summary>
    public static event Action<QuestData> Rewarded;

    public static bool HasRewards(QuestData q)
    {
        if (q == null) return false;
        if (q.rewardGold > 0) return true;
        if (q.rewardItems != null) foreach (string item in q.rewardItems) if (!string.IsNullOrEmpty(item)) return true;
        return false;
    }

    static void GiveRewards(QuestData q)
    {
        if (q.rewardGold > 0) PlayerWallet.Add(q.rewardGold);
        if (q.rewardItems != null) foreach (string item in q.rewardItems) if (!string.IsNullOrEmpty(item)) PartyInventory.Add(item);
        if (HasRewards(q)) Rewarded?.Invoke(q);
    }

    /// <summary>Objectives of the current stage, with done / not done (for menus).</summary>
    public static List<(QuestObjective objective, bool done)> CurrentObjectives(QuestData q)
    {
        var list = new List<(QuestObjective, bool)>();
        Progress p = Of(q, false);
        if (p == null || p.stage < 0 || p.stage == QuestCondition.Completed) return list;
        QuestStage s = q.StageAt(p.stage);
        if (s != null) foreach (QuestObjective o in s.objectives) list.Add((o, p.done.Contains(o.id)));
        return list;
    }

    // ------------------------------------------------------------------ save

    public static List<SavedQuest> Export()
    {
        var list = new List<SavedQuest>();
        foreach (var kv in _quests)
            list.Add(new SavedQuest { id = kv.Key, stage = kv.Value.stage, startDay = kv.Value.startDay, stageDay = kv.Value.stageDay, availableDay = kv.Value.availableDay, done = new List<string>(kv.Value.done) });
        return list;
    }

    /// <summary>Puts a saved game's quests back (nothing is announced or given again).</summary>
    public static void Import(List<SavedQuest> saved)
    {
        _quests.Clear(); _known.Clear(); Deployed = null;
        if (saved == null) return;
        foreach (SavedQuest s in saved)
        {
            QuestData q = GameDatabase.Quest(s.id);
            if (q == null) { Debug.LogWarning("[QuestLog] Saved quest '" + s.id + "' is not in the GameDatabase."); continue; }
            Progress p = Of(q, true);
            p.stage = s.stage; p.startDay = s.startDay; p.stageDay = s.stageDay; p.availableDay = s.availableDay;
            if (s.done != null) foreach (string d in s.done) p.done.Add(d);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _quests.Clear(); _known.Clear(); Changed = null; Message = null; Rewarded = null; Deployed = null; }
}
