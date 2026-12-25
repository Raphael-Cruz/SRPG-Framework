using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A witness who answers questions. The player picks a SUBJECT; its first question is asked at once, then its
/// follow-ups can be asked in any order. The first answer already puts the subject's entry in the journal.
/// The greeting is the DialogueSequence of the QuestDialogue entry that holds this interview.
/// </summary>
[CreateAssetMenu(menuName = "SRPG/Investigation/Interview", fileName = "Interview - ")]
public class InterviewData : ScriptableObject
{
    [Serializable]
    public class Question
    {
        [Tooltip("What the player reads in the list.")]
        public LocalizedText label = new LocalizedText("", "");
        public List<DialogueLine> lines = new List<DialogueLine>();
    }

    [Serializable]
    public class Subject
    {
        public string id;
        public Question first = new Question();
        public List<Question> followUps = new List<Question>();
        [Tooltip("Goes to the journal with the first answer.")]
        public ClueData clue;
    }

    public string id;
    public LocalizedText witness = new LocalizedText("", "");
    public List<Subject> subjects = new List<Subject>();

    /// <summary>q = 0 for the first question, 1, 2... for the follow-ups.</summary>
    public string Key(Subject s, int q) => "asked:" + id + ":" + s.id + ":" + q;
    public bool Asked(Subject s, int q) => WorldMemory.Has(Key(s, q));
    public bool Finished(Subject s)
    {
        for (int i = 0; i <= s.followUps.Count; i++) if (!Asked(s, i)) return false;
        return true;
    }
}
