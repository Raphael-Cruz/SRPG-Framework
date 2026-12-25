using System.Collections;
using UnityEngine;

/// <summary>
/// An NPC speaks up by himself as soon as a quest condition becomes true while the player is around (e.g. right
/// after the Supervisor's talk moves the quest on, Mads hands the investigation to Gunnar). Waits until no other
/// talk, fade or menu is on, then Delay seconds. Once only (WorldMemory), and only while the optional flag is NOT set.
/// </summary>
public class QuestChainTalk : MonoBehaviour
{
    public NPCDialogueTrigger npc;
    public QuestCondition when = new QuestCondition();
    [Tooltip("Optional: never once this World Memory flag is set (e.g. the flag the talk itself sets).")]
    public string unlessFlag = "";
    public float delay = 0.6f;

    string DoneKey => WorldMemory.KeyOf(this, "chained");
    bool _running;

    void OnEnable() { QuestLog.Changed += OnQuest; WorldMemory.Changed += Check; Check(); }
    void OnDisable() { QuestLog.Changed -= OnQuest; WorldMemory.Changed -= Check; _running = false; }
    void OnQuest(QuestData _) => Check();

    void Check()
    {
        if (_running || !isActiveAndEnabled || WorldMemory.Has(DoneKey)) return;
        if (!when.Met() || (!string.IsNullOrEmpty(unlessFlag) && WorldMemory.Has(unlessFlag))) return;
        StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        _running = true;
        while (true)
        {
            while (!Ready()) yield return null;
            float t = 0f;
            while (t < delay) { t += Time.deltaTime; if (!Ready()) break; yield return null; }
            if (t < delay) continue;
            if (!when.Met() || WorldMemory.Has(DoneKey)) break;
            if (npc != null && npc.isActiveAndEnabled && npc.TalkNow()) { WorldMemory.Set(DoneKey); break; }
            yield return null;
        }
        _running = false;
    }

    static bool Ready()
    {
        if (LoadingScreen.IsShowing || SceneFader.IsCovering || UIFocus.AnyOpen) return false;
        if (DialogueManager.Instance == null || DialogueManager.Instance.IsDialogueActive || DialogueManager.JustEnded) return false;
        return true;
    }
}
