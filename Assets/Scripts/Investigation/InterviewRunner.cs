using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Runs an InterviewData: the list of subjects, the talk, the follow-ups, and back. Started by a QuestDialogue entry
/// with an Interview once its greeting ends.
/// </summary>
public static class InterviewRunner
{
    static readonly LocalizedText Leave = new LocalizedText("That's all for now.", "Por enquanto é só.");
    static readonly LocalizedText Back = new LocalizedText("Ask about something else.", "Perguntar outra coisa.");
    static readonly LocalizedText Ask = new LocalizedText("What do you want to ask?", "O que você quer perguntar?");

    static InterviewData _data;
    static Transform _body;

    public static bool Running => _data != null;

    public static void Begin(InterviewData data, Transform body)
    {
        if (data == null || data.subjects.Count == 0) { DialogueFacing.Release(); return; }
        _data = data; _body = body;
        Subjects(0);
    }

    static void End()
    {
        _data = null; _body = null;
        DialogueFacing.Release();
    }

    static void Subjects(int select)
    {
        var data = _data;
        if (data == null) return;
        var options = new List<ChoicePanelUI.Option>();
        foreach (var s in data.subjects) options.Add(new ChoicePanelUI.Option(s.first.label.Current, "", data.Finished(s)));
        options.Add(new ChoicePanelUI.Option(Leave.Current));
        bool shown = ChoicePanelUI.Show(data.witness.Current, Ask.Current, options, select, i =>
        {
            if (i < 0 || i >= data.subjects.Count) { End(); return; }
            var s = data.subjects[i];
            Play(s, 0, () => { if (s.followUps.Count > 0) FollowUps(i, 0); else Subjects(i); });
        });
        if (!shown) End();
    }

    static void FollowUps(int subject, int select)
    {
        var data = _data;
        if (data == null) return;
        var s = data.subjects[subject];
        var options = new List<ChoicePanelUI.Option>();
        for (int q = 0; q < s.followUps.Count; q++) options.Add(new ChoicePanelUI.Option(s.followUps[q].label.Current, "", data.Asked(s, q + 1)));
        options.Add(new ChoicePanelUI.Option(Back.Current));
        ChoicePanelUI.Show(data.witness.Current, s.first.label.Current, options, select, i =>
        {
            if (i < 0 || i >= s.followUps.Count) { Subjects(subject); return; }
            // the cursor waits on the next question not asked yet
            Play(s, i + 1, () =>
            {
                int next = s.followUps.Count;
                for (int q = 0; q < s.followUps.Count; q++) if (!data.Asked(s, q + 1)) { next = q; break; }
                FollowUps(subject, next);
            });
        });
    }

    static void Play(InterviewData.Subject s, int q, System.Action then)
    {
        var data = _data;
        var question = q == 0 ? s.first : s.followUps[q - 1];
        System.Action heard = () =>
        {
            WorldMemory.Set(data.Key(s, q));
            if (s.clue != null && CaseLog.Find(s.clue)) ClueCardUI.Announce(s.clue, then);
            else then();
        };
        if (question.lines.Count == 0 || DialogueManager.Instance == null) { heard(); return; }
        DialogueFacing.Initiator = _body;
        DialogueManager.Instance.StartInteractiveDialogue(new List<DialogueLine>(question.lines), heard);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _data = null; _body = null; }
}
