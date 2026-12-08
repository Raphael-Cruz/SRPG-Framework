using System.Collections;
using UnityEngine;

/// <summary>
/// A bed where the party ends the day (the War Room's bed). The player presses the action button in its area,
/// confirms "Rest until tomorrow?", the screen goes black, the day passes (GameCalendar.EndDay: quests out of
/// time fail, things planned "N days later" happen), "DAY N" shows, and the player wakes up at Wake Up Point.
/// Setup: put it on the bed (or an object around it) with a trigger collider sized to where the player can use it.
/// </summary>
[RequireComponent(typeof(Collider))]
public class RestBed : MonoBehaviour
{
    [Tooltip("Where the player stands when the new day starts (empty = he stays where he was).")]
    public Transform wakeUpPoint;
    [Tooltip("Seconds the 'DAY N' card stays on the black screen.")]
    public float dayCardSeconds = 1.6f;
    [Tooltip("Shows a '!' over the bed while the player can use it (only when there is no Prompt).")]
    public bool showIndicator = true;
    [Tooltip("Optional floating label ('[E] REST'); used instead of the '!'.")]
    public InteractPrompt prompt;

    static readonly LocalizedText Question = new LocalizedText("Rest until tomorrow?", "Descansar até amanhã?");
    static readonly LocalizedText YesText = new LocalizedText("Rest", "Descansar");
    static readonly LocalizedText NoText = new LocalizedText("Not now", "Agora não");
    static readonly LocalizedText TNoRest = new LocalizedText("NO TIME TO REST", "SEM TEMPO PARA DESCANSAR");
    static readonly LocalizedText TNoRestText = new LocalizedText("{0} cannot wait. Deploy from the War Room first.", "{0} não pode esperar. Parta do War Room primeiro.");

    /// <summary>A MAIN quest the party can be deployed on right now: the day cannot be skipped until it is resolved
    /// (side quests have their own deadlines - skipping them is the player's choice).</summary>
    public static QuestData MainQuestWaiting()
    {
        foreach (QuestData q in QuestLog.All())
            if (q != null && q.kind == QuestKind.Main && q.CanDeploy) return q;
        return null;
    }

    static readonly LocalizedText TWaiting = new LocalizedText("Someone is waiting for you. ({0})", "Alguém está esperando por você. ({0})");

    static readonly LocalizedText TPressing = new LocalizedText("{0} needs you today. Days cannot pass until you deal with it.", "{0} precisa de você hoje. Os dias não podem passar até você resolver isso.");
    static readonly LocalizedText TNoTrip = new LocalizedText("NO TIME FOR THIS", "SEM TEMPO PARA ISSO");

    /// <summary>A MAIN quest whose stage has run its 'Rest Lock After Days' (e.g. A Day Off: Mads is waiting after
    /// two days): no more resting until that stage ends.</summary>
    public static QuestData MainQuestExpecting()
    {
        foreach (QuestData q in QuestLog.All())
        {
            if (q == null || q.kind != QuestKind.Main || !QuestLog.IsActive(q)) continue;
            QuestStage st = q.StageAt(QuestLog.StageOf(q));
            if (st != null && st.restLockAfterDays > 0 && QuestLog.DaysInStage(q) >= st.restLockAfterDays) return q;
        }
        return InterludeExpecting();
    }

    /// <summary>No main quest running, and the interlude of the one completed last has run its 'Interlude Rest Lock
    /// After Days' (A Day of Rest: two days later Mads waits to start The Mountain Raiders): no more resting.</summary>
    public static QuestData InterludeExpecting()
    {
        QuestData q = QuestLog.InterludeOf();
        if (q == null || q.interludeRestLockAfterDays <= 0) return null;
        return QuestLog.DaysInStage(q) >= q.interludeRestLockAfterDays ? q : null;
    }

    /// <summary>
    /// The MAIN quest that keeps the days from passing right now - by the bed AND by any deployed side quest (a trip
    /// takes days too) - and why; null = days may pass. A running main quest's stage is "today's business" (talk to
    /// the mayor, go to the pass...): no day passes until it moves on. The only stages where time may pass are the
    /// ones with 'Rest Lock After Days' (A Day Off), and only until that many days. A quest the demo locks (DemoLock)
    /// stops blocking once it waits at its locked departure: the player cannot go on with it.
    /// </summary>
    public static QuestData DayBlocker(out string why)
    {
        why = null;
        foreach (QuestData q in QuestLog.All())
        {
            if (q == null || q.kind != QuestKind.Main || !QuestLog.IsActive(q) || (DemoLock.Locks(q) && q.CanDeploy)) continue;   // the demo stops it at its departure: never stuck
            QuestStage st = q.StageAt(QuestLog.StageOf(q));
            if (st == null) continue;
            if (st.restLockAfterDays > 0)
            {
                if (QuestLog.DaysInStage(q) < st.restLockAfterDays) continue;   // a stage where days may pass (A Day Off)
                why = !string.IsNullOrEmpty(st.restLockText.en) ? st.restLockText.Current : string.Format(TWaiting.Current, q.title.Current);
                return q;
            }
            why = q.CanDeploy ? string.Format(TNoRestText.Current, q.title.Current) : string.Format(TPressing.Current, q.title.Current);
            return q;
        }
        // between main quests (the interlude): days pass only until someone waits for the party
        QuestData waiting = InterludeExpecting();
        if (waiting != null)
        {
            why = !string.IsNullOrEmpty(waiting.interludeRestLockText.en) ? waiting.interludeRestLockText.Current
                : string.Format(TWaiting.Current, QuestLog.InterludeTitle(waiting));
            return waiting;
        }
        return null;
    }

    // tells the player why the bed / the Rest button does nothing
    static bool RestLocked()
    {
        if (DayBlocker(out string why) == null) return false;
        UiSounds.Cancel();
        QuestLog.Notify(TNoRest.Current, why);
        return true;
    }

    /// <summary>A deployed side quest takes days away: it cannot leave while a main quest needs the party. Shows why
    /// (a one-button popup) and returns true. Trips of 0 days and main quests themselves are never stopped.</summary>
    public static bool TripLocked(QuestData trip)
    {
        if (trip == null || trip.kind == QuestKind.Main || trip.daysAway <= 0) return false;
        if (DayBlocker(out string why) == null) return false;
        UiSounds.Cancel();
        ConfirmPopupUI.Tell(TNoTrip.Current + "\n" + why);
        return true;
    }

    bool _inside, _busy;
    InteractionIndicator _indicator;

    void Reset() { GetComponent<Collider>().isTrigger = true; }

    void Start()
    {
        if (!showIndicator || prompt != null) return;
        _indicator = GetComponent<InteractionIndicator>();
        if (_indicator == null) _indicator = gameObject.AddComponent<InteractionIndicator>();
    }

    void OnTriggerEnter(Collider other) { if (IsPlayer(other)) _inside = true; }
    void OnTriggerExit(Collider other) { if (IsPlayer(other)) _inside = false; }
    static bool IsPlayer(Collider c) => c.CompareTag("Player") && c.GetComponentInParent<PlayerController>() != null;

    bool Talking => DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive;

    void Update()
    {
        bool usable = _inside && !_busy && !UIFocus.AnyOpen && !Talking;
        if (_indicator != null) _indicator.SetVisible(usable);
        if (prompt != null) { prompt.SetHidden(_busy || UIFocus.AnyOpen || Talking || SceneFader.IsCovering); prompt.SetActive(usable); }
        if (!usable || UIFocus.Blocked || !InteractPrompt.PressedFor(prompt)) return;
        AskToSleep();
    }

    void OnDisable() { _inside = false; }

    /// <summary>"Rest until tomorrow?" - and sleeps on yes (also used by the War Room HUD's Rest button).</summary>
    public void AskToSleep()
    {
        if (_busy || ConfirmPopupUI.IsOpen) return;
        if (RestLocked()) return;                               // a main quest is waiting for the party
        ConfirmPopupUI.Ask(Question.Current, yes => { if (yes) Sleep(); }, YesText.Current, NoText.Current);
    }

    /// <summary>Ends the day right away (also callable from a UnityEvent / another script).</summary>
    public void Sleep()
    {
        if (_busy) return;
        if (RestLocked()) return;
        _busy = true;
        SceneFader.Run(SleepRoutine());   // the fader lives across scenes, the night is never cut in half
    }

    IEnumerator SleepRoutine()
    {
        UIFocus.Push(this);
        yield return SceneFader.Fade(1f, 0.9f, Color.black);
        GameCalendar.EndDay();
        if (wakeUpPoint != null) MovePlayer(wakeUpPoint);
        yield return new WaitForSecondsRealtime(0.3f);
        yield return DayCardUI.Show(GameCalendar.Label(GameCalendar.Day), dayCardSeconds);
        yield return new WaitForSecondsRealtime(0.2f);
        yield return SceneFader.Fade(0f, 0.9f, Color.clear);
        UIFocus.Pop(this);
        _busy = false;
        SaveSystem.AutoSaveSoon();   // every night overwrites the AUTO slot (12) - never the player's own slots
    }

    /// <summary>The bed of the district the player is in now (e.g. the War Room's), or null.</summary>
    public static RestBed InCurrentDistrict()
    {
        foreach (RestBed b in FindObjectsByType<RestBed>(FindObjectsSortMode.None))
            if (b.isActiveAndEnabled && (ExplorationDistrict.Current == null || b.gameObject.scene == ExplorationDistrict.Current.gameObject.scene)) return b;
        return null;
    }

    /// <summary>
    /// Back from a trip (a deployed quest): the player wakes up by this bed. Called while the screen is still black
    /// (the battle's LOADING screen): it stays black, the player is moved to the Wake Up Point, and once the loading
    /// screen is gone the day's card shows and the room fades in.
    /// </summary>
    public void WakeUpAfterTrip() => SceneFader.Run(WakeRoutine());

    IEnumerator WakeRoutine()
    {
        _busy = true;
        UIFocus.Push(this);
        yield return SceneFader.Fade(1f, 0f, Color.black);
        if (wakeUpPoint != null) MovePlayer(wakeUpPoint);
        for (float t = 0f; t < 30f && LoadingScreen.IsShowing; t += Time.unscaledDeltaTime) yield return null;
        yield return new WaitForSecondsRealtime(0.4f);
        yield return DayCardUI.Show(GameCalendar.Label(GameCalendar.Day), dayCardSeconds);
        yield return new WaitForSecondsRealtime(0.2f);
        yield return SceneFader.Fade(0f, 1.1f, Color.clear);
        UIFocus.Pop(this);
        _busy = false;
    }

    static void MovePlayer(Transform to)
    {
        GameObject p = GameObject.FindWithTag("Player");
        if (p == null) return;
        var rb = p.GetComponent<Rigidbody>();
        if (rb != null) { rb.position = to.position; rb.linearVelocity = Vector3.zero; }
        p.transform.SetPositionAndRotation(to.position, Quaternion.Euler(0f, to.eulerAngles.y, 0f));
        var bb = p.GetComponent<PlayerController>();
        if (bb != null) bb.SetLastDirection(to.forward);
    }
}
