using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The player's quests for the game session (a save system will store Export() / Import()).
/// StageOf(quest): -1 = not started, 0.. = the stage in progress, QuestCondition.Completed = done.
/// </summary>
public static class QuestLog
{
    class Progress
    {
        public int stage = -1;
        public readonly HashSet<string> done = new HashSet<string>();   // objectives done in the current stage
        public int startDay = 1;    // in-game day the quest started (time limits)
        public int stageDay = 1;    // in-game day the current stage began (QuestCondition.afterDays)
    }

    static readonly Dictionary<string, Progress> _quests = new Dictionary<string, Progress>();
    static readonly Dictionary<string, QuestData> _known = new Dictionary<string, QuestData>();

    /// <summary>Something changed in this quest (started, an objective, a new stage, completed).</summary>
    public static event Action<QuestData> Changed;
    /// <summary>A message for the player (QuestToastUI shows it): header, text.</summary>
    public static event Action<string, string> Message;

    static readonly LocalizedText HNewQuest = new LocalizedText("NEW QUEST", "NOVA MISSÃO");
    static readonly LocalizedText HObjectiveDone = new LocalizedText("OBJECTIVE COMPLETE", "OBJETIVO CONCLUÍDO");
    static readonly LocalizedText HNewObjective = new LocalizedText("NEW OBJECTIVE", "NOVO OBJETIVO");
    static readonly LocalizedText HQuestDone = new LocalizedText("QUEST COMPLETE", "MISSÃO CONCLUÍDA");
    static readonly LocalizedText HQuestFailed = new LocalizedText("QUEST FAILED", "MISSÃO FALHOU");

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

    /// <summary>In-game days since the quest's current stage began (completed / failed count too; 0 if not started).</summary>
    public static int DaysInStage(QuestData q)
    {
        Progress p = Of(q, false);
        return p == null || p.stage == -1 ? 0 : GameCalendar.Day - p.stageDay;
    }

    /// <summary>Days left to finish an active quest with a time limit (-1 = no limit / not active). 1 = the last day.</summary>
    public static int DaysLeft(QuestData q)
    {
        if (q == null || q.timeLimitDays <= 0 || !IsActive(q)) return -1;
        return Mathf.Max(0, q.timeLimitDays - (GameCalendar.Day - Of(q, false).startDay));
    }

    public static bool IsDone(QuestData q, string objectiveId)
    {
        Progress p = Of(q, false);
        return p != null && (p.stage == QuestCondition.Completed || p.done.Contains(objectiveId));
    }

    /// <summary>The quests started (active first), for the quest menu.</summary>
    public static List<QuestData> All()
    {
        var list = new List<QuestData>();
        foreach (var kv in _known) if (_quests[kv.Key].stage != -1) list.Add(kv.Value);
        list.Sort((a, b) => IsActive(b).CompareTo(IsActive(a)));
        return list;
    }

    public static void Start(QuestData q)
    {
        if (q == null || StageOf(q) >= 0) return;
        Progress p = Of(q, true);
        p.stage = 0; p.done.Clear();
        p.startDay = p.stageDay = GameCalendar.Day;
        Message?.Invoke(HNewQuest.Current, q.title.Current);
        Changed?.Invoke(q);
        AnnounceStage(q, 0, false);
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
        if (p.done.Count < need)
        {
            Message?.Invoke(HObjectiveDone.Current, obj.text.Current);
            Changed?.Invoke(q);
            return;
        }

        // the stage is over: the next one, or the end of the quest
        Message?.Invoke(HObjectiveDone.Current, obj.text.Current);
        p.done.Clear();
        p.stage++;
        p.stageDay = GameCalendar.Day;
        if (p.stage >= q.stages.Count)
        {
            p.stage = QuestCondition.Completed;
            p.stageDay = GameCalendar.Day;
            GiveRewards(q);
            Message?.Invoke(HQuestDone.Current, q.title.Current);
            Changed?.Invoke(q);
            return;
        }
        Changed?.Invoke(q);
        AnnounceStage(q, p.stage, true);
    }

    /// <summary>A night passed (GameCalendar.EndDay): quests whose time ran out fail.</summary>
    public static void OnNewDay()
    {
        var expired = new List<QuestData>();
        foreach (var kv in _known)
            if (IsActive(kv.Value) && kv.Value.timeLimitDays > 0 && GameCalendar.Day - _quests[kv.Key].startDay >= kv.Value.timeLimitDays)
                expired.Add(kv.Value);
        foreach (QuestData q in expired) Fail(q);
        // conditions with "after days" may have changed
        foreach (var kv in _known) if (!expired.Contains(kv.Value)) Changed?.Invoke(kv.Value);
    }

    public static void Fail(QuestData q)
    {
        if (!IsActive(q)) return;
        Progress p = Of(q, false);
        p.stage = QuestCondition.Failed; p.done.Clear(); p.stageDay = GameCalendar.Day;
        Message?.Invoke(HQuestFailed.Current, q.title.Current);
        Changed?.Invoke(q);
    }

    static void AnnounceStage(QuestData q, int stageIndex, bool isNew)
    {
        QuestStage s = q.StageAt(stageIndex);
        if (s == null) return;
        foreach (QuestObjective o in s.objectives)
            Message?.Invoke(isNew ? HNewObjective.Current : HNewObjective.Current, o.text.Current);
    }

    static void GiveRewards(QuestData q)
    {
        if (q.rewardGold > 0) PlayerWallet.Add(q.rewardGold);
        if (q.rewardItems != null) foreach (string item in q.rewardItems) if (!string.IsNullOrEmpty(item)) PartyInventory.Add(item);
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

    // ---- save system hooks
    public static Dictionary<string, (int stage, List<string> done, int startDay, int stageDay)> Export()
    {
        var d = new Dictionary<string, (int, List<string>, int, int)>();
        foreach (var kv in _quests) d[kv.Key] = (kv.Value.stage, new List<string>(kv.Value.done), kv.Value.startDay, kv.Value.stageDay);
        return d;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _quests.Clear(); _known.Clear(); Changed = null; Message = null; }
}
