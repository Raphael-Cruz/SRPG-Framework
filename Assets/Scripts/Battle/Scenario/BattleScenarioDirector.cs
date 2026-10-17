using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Listens to battle events and plays chained actions (dialogue, banners,
// music, UnityEvents, delays) while the turn flow and player input are paused.
//
// Setup: put it on one object in the battle scene, assign the PhaseBannerUI,
// then add entries to "Events" in the inspector.
//
// Runs before other scripts' Start so it can pause the battle before
// BattleManager.StartBattle() is called.
[DefaultExecutionOrder(-100)]
public class BattleScenarioDirector : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PhaseBannerUI phaseBanner;

    [Header("Phase Banners (used by 'Use Current Phase')")]
    [SerializeField] private LocalizedText playerPhaseText = new LocalizedText("PLAYER PHASE", "FASE DO JOGADOR");
    [SerializeField] private LocalizedText allyPhaseText = new LocalizedText("ALLY PHASE", "FASE ALIADA");
    [SerializeField] private LocalizedText enemyPhaseText = new LocalizedText("ENEMY PHASE", "FASE INIMIGA");
    [SerializeField] private Color playerPhaseColor = new Color(0.15f, 0.35f, 0.85f);
    [SerializeField] private Color allyPhaseColor = new Color(0.15f, 0.65f, 0.3f);
    [SerializeField] private Color enemyPhaseColor = new Color(0.8f, 0.15f, 0.15f);

    [Header("Events")]
    [SerializeField] private List<ScenarioEvent> events = new List<ScenarioEvent>();

    private struct QueuedEvent
    {
        public ScenarioEvent scenarioEvent;
        public ScenarioPhase phaseAtTrigger;
    }

    private readonly Queue<QueuedEvent> queue = new Queue<QueuedEvent>();
    private bool processing;
    private ScenarioPhase lastPhase = ScenarioPhase.Any;
    private bool subscribed;

    public bool IsPlaying => processing || queue.Count > 0;

    // ------------------------------------------------------------------
    // Wiring
    // ------------------------------------------------------------------

    private void Start()
    {
        Subscribe();

        Debug.Log($"[BattleScenarioDirector] Ready. Events: {events.Count}, " +
                  $"BattleManager: {(BattleManager.Instance != null ? "ok" : "MISSING")}, " +
                  $"TurnManager: {(TurnManager.Instance != null ? "ok" : "MISSING")}, " +
                  $"Banner: {(phaseBanner != null ? "ok" : "not assigned")}", this);

        // Battle already running before we subscribed (Director enabled too late).
        if (BattleManager.Instance != null && BattleManager.Instance.State == BattleState.Fighting)
        {
            Debug.LogWarning("[BattleScenarioDirector] The battle had already started before the Director's Start; " +
                             "firing OnBattleStart events now.", this);
            HandleBattleStateChanged(BattleState.Fighting);
        }
    }

    private void OnDestroy()
    {
        Unsubscribe();

        if (InputManager.Instance != null)
            InputManager.Instance.GameplayBlocked = false;
    }

    private void Subscribe()
    {
        if (subscribed) return;
        subscribed = true;

        if (BattleManager.Instance != null)
            BattleManager.Instance.OnBattleStateChanged += HandleBattleStateChanged;

        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnRoundStarted += HandleRoundStarted;
            TurnManager.Instance.OnUnitTurnStarted += HandleUnitTurnStarted;
        }
    }

    private void Unsubscribe()
    {
        if (!subscribed) return;
        subscribed = false;

        if (BattleManager.Instance != null)
            BattleManager.Instance.OnBattleStateChanged -= HandleBattleStateChanged;

        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnRoundStarted -= HandleRoundStarted;
            TurnManager.Instance.OnUnitTurnStarted -= HandleUnitTurnStarted;
        }
    }

    // ------------------------------------------------------------------
    // Triggers
    // ------------------------------------------------------------------

    private void HandleBattleStateChanged(BattleState state)
    {
        if (state != BattleState.Fighting) return;

        foreach (ScenarioEvent e in events)
        {
            if (e.trigger == ScenarioTriggerType.OnBattleStart)
                Fire(e);
        }
    }

    private void HandleRoundStarted(int round)
    {
        foreach (ScenarioEvent e in events)
        {
            if (e.trigger == ScenarioTriggerType.OnRoundStart && e.round == round)
                Fire(e);
        }
    }

    private void HandleUnitTurnStarted(Unit unit)
    {
        ScenarioPhase phase = PhaseOf(unit);
        if (phase == lastPhase) return;
        lastPhase = phase;

        foreach (ScenarioEvent e in events)
        {
            if (e.trigger != ScenarioTriggerType.OnPhaseChange) continue;
            if (e.phase != ScenarioPhase.Any && e.phase != phase) continue;

            Fire(e, phase);
        }
    }

    private void Update()
    {
        if (BattleManager.Instance == null || BattleManager.Instance.State != BattleState.Fighting)
            return;

        foreach (ScenarioEvent e in events)
        {
            if (e.trigger == ScenarioTriggerType.OnUnitHealthBelow)
                CheckHealth(e);
            else if (e.trigger == ScenarioTriggerType.OnUnitDeath)
                CheckDeath(e);
        }
    }

    private void CheckHealth(ScenarioEvent e)
    {
        Unit unit = Resolve(e);
        if (unit == null || !unit.IsAlive || unit.Data == null) return;

        float percent = 100f * unit.CurrentHP / Mathf.Max(1, unit.Data.MaxHP);

        if (percent < e.healthPercent)
        {
            if (e.armed)
            {
                e.armed = false;
                Fire(e);
            }
        }
        else
        {
            e.armed = true; // healed back up: can trigger again if not one-shot
        }
    }

    private void CheckDeath(ScenarioEvent e)
    {
        Unit unit = Resolve(e);

        if (unit != null && unit.IsAlive)
        {
            e.seenAlive = true;
            return;
        }

        // Dead (HP 0) or already destroyed after its death animation.
        if (e.seenAlive)
        {
            e.seenAlive = false;
            Fire(e);
        }
    }

    // Finds the live unit matching the event's UnitData and remembers it,
    // so we can still detect it after it gets destroyed.
    private Unit Resolve(ScenarioEvent e)
    {
        if (e.targetUnit == null) return null;
        if (e.resolvedUnit != null) return e.resolvedUnit;
        if (InitiativeOrderSystem.Instance == null) return null;

        foreach (Unit u in InitiativeOrderSystem.Instance.AllUnits)
        {
            if (u != null && u.Data == e.targetUnit)
            {
                e.resolvedUnit = u;
                return u;
            }
        }
        return null;
    }

    // ------------------------------------------------------------------
    // Manual triggering (code or UnityEvent)
    // ------------------------------------------------------------------

    public void TriggerEvent(string eventName)
    {
        foreach (ScenarioEvent e in events)
        {
            if (e.trigger == ScenarioTriggerType.Manual && e.eventName == eventName)
                Fire(e);
        }
    }

    // ------------------------------------------------------------------
    // Queue
    // ------------------------------------------------------------------

    private void Fire(ScenarioEvent e, ScenarioPhase phase = ScenarioPhase.Any)
    {
        if (e.actions == null || e.actions.Count == 0)
        {
            Debug.LogWarning($"[BattleScenarioDirector] Event '{e.eventName}' ({e.trigger}) matched but has no actions.", this);
            return;
        }
        if (e.oneShot && e.executed) return;
        e.executed = true;

        Debug.Log($"[BattleScenarioDirector] Firing '{e.eventName}' ({e.trigger}), {e.actions.Count} action(s).", this);

        // Pause NOW, synchronously, so the turn flow stops before it moves on.
        TurnManager.Instance?.PushPause();
        SetInputBlocked(true);

        queue.Enqueue(new QueuedEvent { scenarioEvent = e, phaseAtTrigger = phase });

        if (!processing)
            StartCoroutine(ProcessQueue());
    }

    private IEnumerator ProcessQueue()
    {
        processing = true;

        while (queue.Count > 0)
        {
            QueuedEvent item = queue.Dequeue();

            try
            {
                // Don't start in the middle of a combat cutscene.
                while (CombatPresentationController.Instance != null &&
                       CombatPresentationController.Instance.IsInCombatView)
                    yield return null;

                foreach (ScenarioAction action in item.scenarioEvent.actions)
                    yield return RunAction(action, item.phaseAtTrigger);
            }
            finally
            {
                TurnManager.Instance?.PopPause();
            }
        }

        processing = false;
        SetInputBlocked(false);
    }

    private void SetInputBlocked(bool blocked)
    {
        if (InputManager.Instance != null)
            InputManager.Instance.GameplayBlocked = blocked;
    }

    // ------------------------------------------------------------------
    // Actions
    // ------------------------------------------------------------------

    private IEnumerator RunAction(ScenarioAction action, ScenarioPhase phase)
    {
        switch (action.type)
        {
            case ScenarioActionType.PlayDialogue:
                yield return RunDialogue(action);
                break;

            case ScenarioActionType.ShowPhaseBanner:
                yield return RunBanner(action, phase);
                break;

            case ScenarioActionType.PlayBGM:
                if (action.music != null && MusicManager.instance != null)
                    MusicManager.instance.PlayTrack(action.music);
                break;

            case ScenarioActionType.TriggerUnityEvent:
                action.unityEvent?.Invoke();
                break;

            case ScenarioActionType.Delay:
                yield return new WaitForSeconds(Mathf.Max(0f, action.delaySeconds));
                break;

            case ScenarioActionType.FocusCamera:
                yield return RunFocusCamera(action);
                break;
        }
    }

    private IEnumerator RunFocusCamera(ScenarioAction action)
    {
        if (CameraController.Instance == null || action.cameraTarget == null ||
            InitiativeOrderSystem.Instance == null)
        {
            Debug.LogWarning("[BattleScenarioDirector] FocusCamera skipped: missing CameraController or target UnitData.", this);
            yield break;
        }

        Unit target = null;
        foreach (Unit u in InitiativeOrderSystem.Instance.AllUnits)
        {
            if (u != null && u.IsAlive && u.Data == action.cameraTarget)
            {
                target = u;
                break;
            }
        }

        if (target == null)
        {
            Debug.LogWarning($"[BattleScenarioDirector] FocusCamera skipped: no living unit found for '{action.cameraTarget.name}'.", this);
            yield break;
        }

        CameraController.Instance.FocusOnUnit(target, action.cameraInstant);

        // Let the coroutine start, then wait for the transition to end.
        yield return null;
        while (CameraController.Instance != null && CameraController.Instance.IsFocusing)
            yield return null;
    }

    private IEnumerator RunDialogue(ScenarioAction action)
    {
        if (DialogueManager.Instance == null || action.dialogue == null ||
            action.dialogue.firstTimeLines == null || action.dialogue.firstTimeLines.Count == 0)
        {
            Debug.LogWarning("[BattleScenarioDirector] PlayDialogue skipped: missing DialogueManager or sequence is empty.");
            yield break;
        }

        bool finished = false;
        DialogueManager.Instance.StartInteractiveDialogue(action.dialogue.firstTimeLines, () => finished = true);

        while (!finished)
            yield return null;
    }

    private IEnumerator RunBanner(ScenarioAction action, ScenarioPhase phase)
    {
        if (phaseBanner == null)
        {
            Debug.LogWarning("[BattleScenarioDirector] ShowPhaseBanner skipped: no PhaseBannerUI assigned.");
            yield break;
        }

        string text = action.bannerText.Current;
        Color color = action.bannerColor;

        if (action.useCurrentPhase)
        {
            switch (phase)
            {
                case ScenarioPhase.Player: text = playerPhaseText.Current; color = playerPhaseColor; break;
                case ScenarioPhase.Ally:   text = allyPhaseText.Current;   color = allyPhaseColor;   break;
                case ScenarioPhase.Enemy:  text = enemyPhaseText.Current;  color = enemyPhaseColor;  break;
            }
        }

        yield return phaseBanner.ShowBannerRoutine(text, color, action.bannerDuration);
    }

    private static ScenarioPhase PhaseOf(Unit unit)
    {
        switch (unit.Team)
        {
            case UnitTeam.Player: return ScenarioPhase.Player;
            case UnitTeam.Ally:   return ScenarioPhase.Ally;
            default:              return ScenarioPhase.Enemy;
        }
    }
}
