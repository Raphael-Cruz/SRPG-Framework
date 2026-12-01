using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// An NPC who sells what he has heard (the errand boy): after one of his OFFER talks (QuestDialogue entries listed in
/// 'Offer Talks') he asks for a few coins. Paid: he tells the first rumor Ivar does not know yet (its talk, then its
/// optional cutscene) and Ivar remembers it (IvarMemory). Not paid / not enough money: he says so, and offers again the
/// next time the player talks to him. New rumors are added to the list as the campaign goes on (each can wait for a
/// quest condition).
/// Put it next to the NPC's QuestDialogue. Order the QuestDialogue entries: "nothing new" (flag memory:&lt;id&gt; set),
/// "offer again" (flag 'Met Flag' set), first meeting (flag 'Met Flag' not set).
/// </summary>
public class RumorSeller : MonoBehaviour
{
    [System.Serializable]
    public class Rumor
    {
        public MemoryEntry memory;
        [Min(0)] public int price = 20;
        [Tooltip("What he tells once paid.")]
        public DialogueSequence tell;
        [Tooltip("Optional: what he saw, shown as a cutscene after his talk.")]
        public RumorCutscene cutscene;
        [Tooltip("Optional: lines after the cutscene (e.g. 'That's all I saw').")]
        public DialogueSequence after;
        [Tooltip("Sold only while this is met (empty quest = always).")]
        public QuestCondition availableWhen = new QuestCondition();
    }

    [Tooltip("The talks after which he asks to be paid (his first meeting, his 'still interested?').")]
    public List<DialogueSequence> offerTalks = new List<DialogueSequence>();
    [Tooltip("Remembered once the player has met him (his first-meeting talk stops).")]
    public string metFlag = "errand_boy:met";
    public List<Rumor> rumors = new List<Rumor>();

    [Header("His answers")]
    public DialogueSequence declined;
    public DialogueSequence noMoney;

    static readonly LocalizedText TAsk = new LocalizedText("Pay {0} gold for what he heard?", "Pagar {0} de ouro pelo que ele ouviu?");
    static readonly LocalizedText TYes = new LocalizedText("Pay", "Pagar");
    static readonly LocalizedText TNo = new LocalizedText("Not now", "Agora não");

    QuestDialogue _qd;
    bool _busy;

    void Awake()
    {
        _qd = GetComponent<QuestDialogue>();
        if (_qd == null) _qd = GetComponentInParent<QuestDialogue>();
        if (_qd != null) _qd.Ended += OnTalkEnded;
    }

    void OnDestroy() { if (_qd != null) _qd.Ended -= OnTalkEnded; }

    /// <summary>The rumor he would sell now (null = nothing new).</summary>
    public Rumor Next()
    {
        foreach (Rumor r in rumors)
            if (r != null && r.memory != null && !IvarMemory.Knows(r.memory) && (r.availableWhen == null || r.availableWhen.Met())) return r;
        return null;
    }

    void OnTalkEnded(QuestDialogue.Entry e)
    {
        if (_busy || e == null || !offerTalks.Contains(e.dialogue)) return;
        if (!string.IsNullOrEmpty(metFlag)) WorldMemory.Set(metFlag);
        Rumor r = Next();
        if (r == null) return;
        StartCoroutine(Offer(r));
    }

    IEnumerator Offer(Rumor r)
    {
        _busy = true;
        yield return null;                                     // the talk's box closes first
        bool? answer = null;
        ConfirmPopupUI.Ask(string.Format(TAsk.Current, r.price), yes => answer = yes, TYes.Current, TNo.Current);
        while (answer == null) yield return null;

        if (answer == false) { yield return Say(declined); _busy = false; yield break; }
        if (!PlayerWallet.TrySpend(r.price)) { yield return Say(noMoney); _busy = false; yield break; }

        UiSounds.Confirm();
        yield return Say(r.tell);
        if (r.cutscene != null) yield return r.cutscene.Play();
        yield return Say(r.after);
        IvarMemory.Learn(r.memory);
        _busy = false;
    }

    static IEnumerator Say(DialogueSequence s)
    {
        if (s == null || s.firstTimeLines == null || s.firstTimeLines.Count == 0 || DialogueManager.Instance == null) yield break;
        bool done = false;
        DialogueManager.Instance.StartInteractiveDialogue(s.firstTimeLines, () => done = true);
        while (!done) yield return null;
        yield return new WaitForSeconds(0.2f);
    }
}
