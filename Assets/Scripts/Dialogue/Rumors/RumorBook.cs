using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What the city's NPCs talk about (the Rumor Mill). Sets in story order: a set is "on" while its quest condition is
/// met; an EXCLUSIVE set that is on drops every set above it (the story moved on: after the murder nobody talks about
/// the old news). Non-exclusive sets (a side quest done) add their rumors to the pool of the last exclusive set before
/// them. A rumor with lines of Speaker 1 is a conversation between two NPCs standing together; the others are said by
/// one NPC alone. Lives at Resources/Rumors/RumorBook.
/// </summary>
[CreateAssetMenu(fileName = "RumorBook", menuName = "SRPG/Dialogue/Rumor Book")]
public class RumorBook : ScriptableObject
{
    [Tooltip("Children of a scene root with one of these names are the NPCs that spread rumors.")]
    public List<string> npcRoots = new List<string> { "NPC`S" };
    [Tooltip("NPCs (by object name) under those roots that never get a rumor bubble.")]
    public List<string> silentNpcs = new List<string>();
    [Tooltip("Two NPCs at most this far apart (metres) talk to each other: one of them gets a conversation for both.")]
    public float pairDistance = 4.5f;
    [Tooltip("Seconds each bubble line stays (plus a little per letter).")]
    public float lineSeconds = 2.2f;

    public List<RumorSet> sets = new List<RumorSet>();
}

[Serializable]
public class RumorSet
{
    [Tooltip("Just a name, for you (e.g. 'After the murder').")]
    public string id;
    [Tooltip("On while this is met (empty quest = always).")]
    public QuestCondition when = new QuestCondition();
    [Tooltip("ON = a story step: when on, every set above it is dropped. OFF = extra rumors (a side quest) added to the current step.")]
    public bool exclusive = true;
    [Tooltip("NPCs that already have their own ambient talk set in the scene keep it while this set is the current step (the start of the game).")]
    public bool keepAuthored = false;
    public List<Rumor> rumors = new List<Rumor>();
}

[Serializable]
public class Rumor
{
    public List<RumorLine> lines = new List<RumorLine>();
    public bool IsConversation { get { foreach (var l in lines) if (l.speaker == 1) return true; return false; } }
}

[Serializable]
public class RumorLine
{
    [Tooltip("0 = the first NPC, 1 = the one standing with them (conversations only).")]
    [Range(0, 1)] public int speaker;
    public LocalizedText text;
}
