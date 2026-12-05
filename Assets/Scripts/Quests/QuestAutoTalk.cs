using System.Collections;
using UnityEngine;

/// <summary>
/// An NPC starts talking on his own when the scene appears (e.g. Mads giving the first quest as soon as the
/// player arrives in Kirkestrand). Waits for the loading screen and the fade to go away, then Delay seconds,
/// and only talks while the condition is met (so it does not repeat once the quest has started).
/// Once he has talked, the world remembers it (WorldMemory, saved with the game): loading a save made after it never
/// plays it again.
/// </summary>
public class QuestAutoTalk : MonoBehaviour
{
    [Tooltip("The NPC who talks (his QuestDialogue / dialogue decides what he says).")]
    public NPCDialogueTrigger npc;
    [Tooltip("Talk only while this is met (e.g. A Day of Rest, not started: -1..-1).")]
    public QuestCondition when = new QuestCondition();
    [Tooltip("Seconds after the screen appears.")]
    public float delay = 0.8f;

    bool _done;

    string DoneKey => WorldMemory.KeyOf(this, "talked");

    void OnEnable()
    {
        if (!_done && WorldMemory.Has(DoneKey)) _done = true;   // talked before this save was loaded
        if (!_done) StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        while (!_done)
        {
            // the screen must be visible and nothing else going on
            while (!Ready()) yield return null;
            float t = 0f;
            while (t < delay) { t += Time.deltaTime; if (!Ready()) break; yield return null; }
            if (t < delay) continue;
            if (when.quest != null && !when.Met()) { _done = true; yield break; }
            if (npc != null && npc.isActiveAndEnabled && npc.TalkNow()) { _done = true; WorldMemory.Set(DoneKey); yield break; }
            yield return null;
        }
    }

    static bool Ready()
    {
        if (LoadingScreen.IsShowing || SceneFader.IsCovering) return false;
        if (DialogueManager.Instance == null || DialogueManager.Instance.IsDialogueActive) return false;
        return GameObject.FindWithTag("Player") != null;
    }
}
