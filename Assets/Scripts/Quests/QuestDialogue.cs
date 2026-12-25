using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What an NPC says depending on the quests (put it next to its NPCDialogueTrigger). The first entry whose
/// condition is met replaces the NPC's normal dialogue; when that talk ends, the entry can START the quest or
/// COMPLETE an objective of it. With no entry matching, the NPC says its normal dialogue.
/// Each entry plays its First Time Lines the first time, then one of its Random Repeated Lines (if it has any).
/// </summary>
public class QuestDialogue : MonoBehaviour
{
    public enum Action { None, StartQuest, CompleteObjective }

    [Serializable]
    public class Entry
    {
        [Tooltip("When this entry is used: the quest and its stages (-1 = not started, 0 = first stage... 999 = completed).")]
        public QuestCondition when = new QuestCondition();
        [Tooltip("Optional second condition that must ALSO be met (e.g. 'two days after the previous quest'). Empty quest = ignored.")]
        public QuestCondition alsoWhen = new QuestCondition();
        public DialogueSequence dialogue;
        [Tooltip("Optional World Memory flag (e.g. 'party_joined:Einer'). Empty = ignored.")]
        public string worldFlag = "";
        [Tooltip("ON: only once the flag is remembered. OFF: only while it is NOT.")]
        public bool flagMustBeSet = true;
        [Tooltip("What finishing this talk does.")]
        public Action action = Action.None;
        [Tooltip("Complete Objective: the objective's id. The entry is skipped once that objective is done.")]
        public string objectiveId;
        [Tooltip("Optional: something Ivar learns when this talk ends (listed in the codex's MEMORIES tab).")]
        public MemoryEntry learn;
        [Tooltip("Optional: a clue (testimony) the investigator gets when this talk ends.")]
        public ClueData clue;
        [Tooltip("Optional World Memory flag set when this talk ends.")]
        public string setFlag = "";
        [Tooltip("Optional: after this talk the player can ask this witness questions.")]
        public InterviewData interview;
        [Tooltip("Optional: after this talk the player chooses one of the open routes of this case.")]
        public CaseData decideRouteOf;
    }

    public List<Entry> entries = new List<Entry>();

    /// <summary>The entry to use now (null = the NPC's normal dialogue).</summary>
    public Entry Current()
    {
        foreach (Entry e in entries)
        {
            if (e == null || e.dialogue == null || !e.when.Met() || (e.alsoWhen != null && !e.alsoWhen.Met())) continue;
            if (!string.IsNullOrEmpty(e.worldFlag) && WorldMemory.Has(e.worldFlag) != e.flagMustBeSet) continue;
            if (e.action == Action.CompleteObjective && QuestLog.IsDone(e.when.quest, e.objectiveId)) continue;
            return e;
        }
        return null;
    }

    /// <summary>The lines of an entry: its first-time lines the first time, then one random repeated line.</summary>
    public List<DialogueLine> LinesOf(Entry e)
    {
        var lines = new List<DialogueLine>();
        if (e == null || e.dialogue == null) return lines;
        string key = WorldMemory.KeyOf(this, "quest:" + entries.IndexOf(e));
        bool heard = WorldMemory.Has(key);
        if (!heard && e.dialogue.firstTimeLines != null && e.dialogue.firstTimeLines.Count > 0) lines.AddRange(e.dialogue.firstTimeLines);
        else if (e.dialogue.randomRepeatedLines != null && e.dialogue.randomRepeatedLines.Count > 0)
            lines.Add(e.dialogue.randomRepeatedLines[UnityEngine.Random.Range(0, e.dialogue.randomRepeatedLines.Count)]);
        else if (e.dialogue.firstTimeLines != null) lines.AddRange(e.dialogue.firstTimeLines);
        return lines;
    }

    /// <summary>The talk of this entry ended: remember it and do its action.</summary>
    /// <summary>Raised when one of this NPC's quest talks has been heard to the end (e.g. a RumorSeller then asks to pay).</summary>
    public event System.Action<Entry> Ended;

    public void Finished(Entry e)
    {
        if (e == null) return;
        Ended?.Invoke(e);
        WorldMemory.Set(WorldMemory.KeyOf(this, "quest:" + entries.IndexOf(e)));
        if (e.learn != null) IvarMemory.Learn(e.learn);
        if (!string.IsNullOrEmpty(e.setFlag)) WorldMemory.Set(e.setFlag);
        if (e.clue != null && CaseLog.Find(e.clue)) ClueCardUI.Announce(e.clue, null);
        if (e.interview != null) InterviewRunner.Begin(e.interview, Body());
        if (e.decideRouteOf != null) RouteDecision.Begin(e.decideRouteOf);
        switch (e.action)
        {
            case Action.StartQuest: QuestLog.Start(e.when.quest); break;
            case Action.CompleteObjective: QuestLog.Complete(e.when.quest, e.objectiveId); break;
        }
    }

    // the character this talk belongs to: the nearest object up the hierarchy that holds the animated model
    Transform Body()
    {
        Transform b = transform;
        while (b.parent != null && b.GetComponentInChildren<Animator>() == null) b = b.parent;
        return b;
    }

    /// <summary>The NPC has something to say for a quest right now (its "!" shows even without a normal dialogue).</summary>
    public bool HasSomething => Current() != null;
}
