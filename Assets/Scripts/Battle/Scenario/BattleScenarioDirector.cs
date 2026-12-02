using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Listens to battle events and plays chained actions (dialogue, banners,
// music, UnityEvents, delays) while the turn flow and player input are paused.
//
// Setup: put it on one object in the battle scene, assign the PhaseSplashUI,
// then add entries to "Events" in the inspector.
//
// Runs before other scripts' Start so it can pause the battle before
// BattleManager.StartBattle() is called.
[DefaultExecutionOrder(-100)]
public class BattleScenarioDirector : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Line + fog + your PlayerPhaseBanner/EnemyPhaseBanner/AllyPhaseBanner Images.")]
    [SerializeField] private PhaseSplashUI phaseSplash;

    [Header("UI Hiding")]
    [Tooltip("Hidden (invisible and unclickable) while ANY scenario event is playing: dialogue, banner, " +
             "camera moves... Drag the gameplay UI roots here (mini preview, action menu, combat preview...). " +
             "Do NOT add the dialogue box, the phase splash, or a parent Canvas that contains them.")]
    [SerializeField] private List<GameObject> hideWhileScenarioPlays = new List<GameObject>();

    [Tooltip("Hidden from the start of the scene until the battle REALLY starts (after the opening " +
             "scenario events finish), and also while scenarios play. Put the Turn Order Roulette here.")]
    [SerializeField] private List<GameObject> hideUntilBattleStarts = new List<GameObject>();

    [Header("Cutscene Lockdown (while any event is playing)")]
    [Tooltip("Hide the move range / attack range / selected tile highlights.")]
    [SerializeField] private bool hideTileHighlights = true;

    [Tooltip("Hide the floating arrow, the tile marker and the path line.")]
    [SerializeField] private bool hideCursors = true;

    [Tooltip("The player cannot move or zoom the camera.")]
    [SerializeField] private bool lockFreeCamera = true;

    [Header("Phases")]
    [Tooltip("ON = ally turns are not a phase of their own in this battle: they never change the phase, so no " +
             "Ally Phase banner, and Player -> ally -> Player does not show the Player Phase banner again. " +
             "Use it while an ally should look like part of the player's side.")]
    [SerializeField] private bool hideAllyPhase = false;

    [Header("Death events")]
    [Tooltip("On Unit Death events: seconds after the unit falls before their actions start, so the death animation " +
             "plays first (the event also waits for the attack in progress to end). The body stays on the field while " +
             "the event plays.")]
    [SerializeField] private float deathEventDelay = 1.6f;

    [Header("Events")]
    [SerializeField] private List<ScenarioEvent> events = new List<ScenarioEvent>();

    private struct QueuedEvent
    {
        public ScenarioEvent scenarioEvent;
        public ScenarioPhase phaseAtTrigger;
        public float firedAt;
    }

    private readonly Queue<QueuedEvent> queue = new Queue<QueuedEvent>();
    private bool processing;
    private ScenarioPhase lastPhase = ScenarioPhase.Any;
    private bool subscribed;

    // ---- UI hiding state ----
    private struct SavedGroup { public float alpha; public bool blocks; public bool interactable; }
    private readonly Dictionary<CanvasGroup, SavedGroup> hiddenGroups = new Dictionary<CanvasGroup, SavedGroup>();
    private bool introDone;
    private bool lastPlaying;
    private bool lastIntroDone;

    public bool IsPlaying => processing || queue.Count > 0;

    // ------------------------------------------------------------------
    // Wiring
    // ------------------------------------------------------------------

    /// <summary>The unit that speaks the first line of the first battle-start dialogue (null if none / not found).</summary>
    public static Unit FindFirstSpeakerUnit()
    {
        var dir = FindAnyObjectByType<BattleScenarioDirector>();
        if (dir == null) return null;
        foreach (ScenarioEvent e in dir.events)
        {
            if (e == null || e.trigger != ScenarioTriggerType.OnBattleStart || e.actions == null) continue;
            foreach (ScenarioAction a in e.actions)
            {
                if (a == null || a.type != ScenarioActionType.PlayDialogue || a.dialogue == null || a.dialogue.firstTimeLines == null) continue;
                foreach (DialogueLine l in a.dialogue.firstTimeLines)
                {
                    if (l == null) continue;
                    Unit u = MatchUnit(l.speakerID) ?? MatchUnit(l.speakerName);
                    return u;   // only the very first line counts
                }
            }
        }
        return null;
    }

    static Unit MatchUnit(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        id = id.Trim();
        Unit loose = null;
        foreach (Unit u in FindObjectsByType<Unit>(FindObjectsSortMode.None))
        {
            if (u == null) continue;
            string n = u.Data != null ? u.Data.UnitName : null, p = u.Data != null ? u.Data.PortraitId : null;
            if (string.Equals(n, id, System.StringComparison.OrdinalIgnoreCase) ||
                string.Equals(p, id, System.StringComparison.OrdinalIgnoreCase)) return u;
            if (loose == null && u.name.IndexOf(id, System.StringComparison.OrdinalIgnoreCase) >= 0) loose = u;
        }
        return loose;
    }

    private void Start()
    {
        // Fresh battle: clear "already ran" flags (matters if domain reload is off).
        foreach (ScenarioEvent e in events)
        {
            e.executed = false;
            if (e.actions == null) continue;
            foreach (ScenarioAction a in e.actions) a.hasRun = false;
        }

        Subscribe();
        RefreshUI();

        Debug.Log($"[BattleScenarioDirector] Ready. Events: {events.Count}, " +
                  $"BattleManager: {(BattleManager.Instance != null ? "ok" : "MISSING")}, " +
                  $"TurnManager: {(TurnManager.Instance != null ? "ok" : "MISSING")}, " +
                  $"PhaseSplash: {(phaseSplash != null ? "ok" : "not assigned")}", this);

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
        RestoreAllUI();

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

        // The battle "really" starts once the opening scenario events are done.
        StartCoroutine(RevealUIAfterIntro());

        foreach (ScenarioEvent e in events)
        {
            if (e.trigger == ScenarioTriggerType.OnBattleStart)
                Fire(e);
        }
    }

    private IEnumerator RevealUIAfterIntro()
    {
        // Let this frame finish so OnBattleStart and round-1 events get queued first.
        yield return null;

        while (IsPlaying)
            yield return null;

        introDone = true;
        RefreshUI();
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
        if (hideAllyPhase && unit != null && unit.Team == UnitTeam.Ally) return;   // stays in the current phase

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
        if (IsPlaying != lastPlaying || introDone != lastIntroDone)
            RefreshUI();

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

        // ran away alive (Unit.FleeRoutine): not a death
        if ((object)e.resolvedUnit != null && e.resolvedUnit.HasFled) { e.seenAlive = false; return; }

        if (unit != null && unit.IsAlive)
        {
            e.seenAlive = true;
            return;
        }

        // Dead (HP 0) or already destroyed after its death animation.
        if (e.seenAlive)
        {
            e.seenAlive = false;
            if (FallMatches(e)) Fire(e);
        }
    }

    // Knocked out (a playable character who only withdrew: Rookie / a battle where nobody dies) or dead for good
    // (Veteran / Always Die; enemies and allies always die) - from what the battle recorded when it fell.
    private static bool FallMatches(ScenarioEvent e)
    {
        if (e.fall == ScenarioFallType.Any) return true;
        BattleStats.Entry entry = BattleStats.For(e.targetUnit);
        bool knockedOut = entry != null && entry.knockedOut && !entry.died;
        return e.fall == ScenarioFallType.KnockedOut ? knockedOut : !knockedOut;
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

    /// <summary>Quick-save: the indices of the one-shot events that already ran.</summary>
    public List<int> FiredEventIndices()
    {
        var list = new List<int>();
        for (int i = 0; i < events.Count; i++) if (events[i].executed) list.Add(i);
        return list;
    }

    /// <summary>Quick-resume: marks those events as already run (they do not play again).</summary>
    public void MarkEventsFired(List<int> indices)
    {
        if (indices == null) return;
        foreach (int i in indices)
            if (i >= 0 && i < events.Count) { events[i].executed = true; events[i].seenAlive = false; }
    }

    /// <summary>The director in the scene that has a Manual event with this name (null if none).</summary>
    public static BattleScenarioDirector WithEvent(string eventName)
    {
        foreach (var d in FindObjectsByType<BattleScenarioDirector>(FindObjectsSortMode.None))
            foreach (ScenarioEvent e in d.events)
                if (e != null && e.trigger == ScenarioTriggerType.Manual && e.eventName == eventName) return d;
        return null;
    }

    /// <summary>The Manual event with this name (null if none).</summary>
    public ScenarioEvent FindManual(string eventName)
    {
        foreach (ScenarioEvent e in events)
            if (e != null && e.trigger == ScenarioTriggerType.Manual && e.eventName == eventName) return e;
        return null;
    }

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

    /// <summary>Plays an event built in code (e.g. a talk whose speaker depends on who is there - StaffHandover),
    /// with the same pause / lockdown / UI hiding as the inspector's events.</summary>
    public void PlayRuntimeEvent(ScenarioEvent e)
    {
        if (e == null) return;
        e.oneShot = false;
        Fire(e);
    }

    private void Fire(ScenarioEvent e, ScenarioPhase phase = ScenarioPhase.Any)
    {
        if (e.actions == null || e.actions.Count == 0)
        {
            Debug.LogWarning($"[BattleScenarioDirector] Event '{e.eventName}' ({e.trigger}) matched but has no actions.", this);
            return;
        }
        if (e.oneShot && e.executed) return;
        if (e.requiresAlive != null && !IsOnField(e.requiresAlive))
        {
            Debug.Log($"[BattleScenarioDirector] Skipping '{e.eventName}': {e.requiresAlive.name} is not on the field.", this);
            return;
        }
        e.executed = true;

        Debug.Log($"[BattleScenarioDirector] Firing '{e.eventName}' ({e.trigger}), {e.actions.Count} action(s).", this);

        // Pause NOW, synchronously, so the turn flow stops before it moves on.
        TurnManager.Instance?.PushPause();
        SetInputBlocked(true);

        queue.Enqueue(new QueuedEvent { scenarioEvent = e, phaseAtTrigger = phase, firedAt = Time.time });
        RefreshUI(forcePlaying: true);

        if (!processing)
            StartCoroutine(ProcessQueue());
    }

    private static bool IsOnField(UnitData data)
    {
        if (UnitManager.Instance == null) return false;
        foreach (Unit u in UnitManager.Instance.Units)
            if (u != null && u.Data == data && u.IsAlive && !u.HasFled) return true;
        return false;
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

                // A death: let the blow finish and the death animation play before the event (its dialogue) starts.
                if (item.scenarioEvent.trigger == ScenarioTriggerType.OnUnitDeath)
                {
                    float guard = 0f;
                    while (guard < 10f && CombatPresentationController.Instance != null &&
                           CombatPresentationController.Instance.IsShowingAttack)
                    { guard += Time.deltaTime; yield return null; }
                    // the death animation and the blood are shown first (Unit holds the turn meanwhile)
                    guard = 0f;
                    while (guard < 10f && TurnManager.Instance != null && TurnManager.Instance.DeathInProgress)
                    { guard += Time.deltaTime; yield return null; }
                    while (Time.time < item.firedAt + deathEventDelay)
                        yield return null;
                }

                // Actions flagged "Run With Next" start together with the one after
                // them; the event ends once every started action has finished.
                int running = 0;
                foreach (ScenarioAction action in item.scenarioEvent.actions)
                {
                    if (action.runWithNext)
                    {
                        running++;
                        StartCoroutine(RunParallel(action, item.phaseAtTrigger, () => running--));
                    }
                    else
                    {
                        yield return RunAction(action, item.phaseAtTrigger);
                    }
                }

                while (running > 0)
                    yield return null;
            }
            finally
            {
                TurnManager.Instance?.PopPause();
            }
        }

        EndShot();
        // the camera went to someone else for the talk: back to the unit whose turn it is
        if (cameraLookedAway)
        {
            cameraLookedAway = false;
            Unit current = TurnManager.Instance != null ? TurnManager.Instance.CurrentUnit : null;
            if (current != null && current.IsAlive && CameraController.Instance != null)
                CameraController.Instance.FocusOnUnit(current);
        }

        processing = false;
        SetInputBlocked(false);
        RefreshUI();
    }

    private bool cameraLookedAway;

    // ---- a fixed camera shot (CameraShot): a camera of its own over the battle camera, until the next camera action
    private Camera shotCamera, shotHidden;

    private IEnumerator StartShot(ScenarioAction action)
    {
        if (action.cameraPoint == null) yield break;
        Camera main = shotHidden != null ? shotHidden : Camera.main;
        if (shotCamera == null)
        {
            var go = new GameObject("Scenario Camera Shot");
            shotCamera = go.AddComponent<Camera>();
            if (main != null)
            {
                shotCamera.CopyFrom(main);
                var from = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(main);
                var to = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(shotCamera);
                if (from != null && to != null) { to.renderPostProcessing = from.renderPostProcessing; to.antialiasing = from.antialiasing; }
                shotCamera.transform.SetPositionAndRotation(main.transform.position, main.transform.rotation);
                main.enabled = false;
                shotHidden = main;
            }
            shotCamera.targetTexture = null;
            shotCamera.depth = 40f;
        }
        Transform cam = shotCamera.transform;
        Vector3 p0 = cam.position; Quaternion r0 = cam.rotation; float f0 = shotCamera.fieldOfView;
        float blend = Mathf.Max(0f, action.shotBlend);
        for (float t = 0f; t < blend; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / blend);
            cam.SetPositionAndRotation(Vector3.Lerp(p0, action.cameraPoint.position, k), Quaternion.Slerp(r0, action.cameraPoint.rotation, k));
            shotCamera.fieldOfView = Mathf.Lerp(f0, action.shotFieldOfView, k);
            yield return null;
        }
        cam.SetPositionAndRotation(action.cameraPoint.position, action.cameraPoint.rotation);
        shotCamera.fieldOfView = action.shotFieldOfView;
        cameraLookedAway = true;
    }

    private void EndShot()
    {
        if (shotHidden != null) shotHidden.enabled = true;
        shotHidden = null;
        if (shotCamera != null) Destroy(shotCamera.gameObject);
        shotCamera = null;
    }

    // ------------------------------------------------------------------
    // UI hiding
    // ------------------------------------------------------------------

    private void RefreshUI(bool forcePlaying = false)
    {
        bool playing = forcePlaying || IsPlaying;
        lastPlaying = playing;
        lastIntroDone = introDone;

        ApplyLockdown(playing);

        var want = new HashSet<CanvasGroup>();
        CollectGroups(hideWhileScenarioPlays, playing, want);
        CollectGroups(hideUntilBattleStarts, playing || !introDone, want);

        foreach (CanvasGroup g in want)
        {
            if (hiddenGroups.ContainsKey(g)) continue;

            hiddenGroups[g] = new SavedGroup { alpha = g.alpha, blocks = g.blocksRaycasts, interactable = g.interactable };
            g.alpha = 0f;
            g.blocksRaycasts = false;
            g.interactable = false;
        }

        var toRestore = new List<CanvasGroup>();
        foreach (CanvasGroup g in hiddenGroups.Keys)
            if (!want.Contains(g)) toRestore.Add(g);

        foreach (CanvasGroup g in toRestore)
            Restore(g);
    }

    private static void CollectGroups(List<GameObject> objects, bool condition, HashSet<CanvasGroup> into)
    {
        if (!condition || objects == null) return;

        foreach (GameObject go in objects)
        {
            if (go == null) continue;

            CanvasGroup g = go.GetComponent<CanvasGroup>();
            if (g == null) g = go.AddComponent<CanvasGroup>();
            into.Add(g);
        }
    }

    private void Restore(CanvasGroup g)
    {
        if (g != null && hiddenGroups.TryGetValue(g, out SavedGroup saved))
        {
            g.alpha = saved.alpha;
            g.blocksRaycasts = saved.blocks;
            g.interactable = saved.interactable;
        }
        hiddenGroups.Remove(g);
    }

    private void RestoreAllUI()
    {
        foreach (CanvasGroup g in new List<CanvasGroup>(hiddenGroups.Keys))
            Restore(g);

        ApplyLockdown(false);
    }

    // ---- Lockdown: tile highlights, cursors, free camera ----
    private readonly List<GameObject> hiddenCursors = new List<GameObject>();

    private void ApplyLockdown(bool playing)
    {
        if (hideTileHighlights)
            GridTile.HighlightsSuppressed = playing;

        if (lockFreeCamera && CameraController.Instance != null)
            CameraController.Instance.ManualControlLocked = playing;

        if (!hideCursors) return;

        if (playing)
        {
            HideCursor(ArrowController.Instance != null ? ArrowController.Instance.gameObject : null);
            HideCursor(FindObjectOfType<TileMarkerController>(true)?.gameObject);
            HideCursor(FindObjectOfType<PathRenderer>(true)?.gameObject);
        }
        else
        {
            foreach (GameObject go in hiddenCursors)
                if (go != null) go.SetActive(true);
            hiddenCursors.Clear();
        }
    }

    private void HideCursor(GameObject go)
    {
        if (go == null || !go.activeSelf || hiddenCursors.Contains(go)) return;

        go.SetActive(false);
        hiddenCursors.Add(go);
    }

    private void SetInputBlocked(bool blocked)
    {
        if (InputManager.Instance != null)
            InputManager.Instance.GameplayBlocked = blocked;
    }

    // ------------------------------------------------------------------
    // Actions
    // ------------------------------------------------------------------

    private IEnumerator RunParallel(ScenarioAction action, ScenarioPhase phase, System.Action onDone)
    {
        yield return RunAction(action, phase);
        onDone();
    }

    private IEnumerator RunAction(ScenarioAction action, ScenarioPhase phase)
    {
        if (action.runOnce)
        {
            if (action.hasRun) yield break;
            action.hasRun = true;
        }

        switch (action.type)
        {
            case ScenarioActionType.PlayDialogue:
                yield return RunDialogue(action);
                break;

            case ScenarioActionType.ShowPhaseBanner:
                yield return RunBanner(action, phase);
                break;

            case ScenarioActionType.PlayBGM:
                Debug.Log($"[BattleScenarioDirector] PlayBGM -> replaces the soundtrack with '{(action.music != null ? action.music.name : "null")}'. " +
                          "It loops and does NOT return to the previous track. For a one-time sound use PlaySFX.", this);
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
                EndShot();
                yield return RunFocusCamera(action);
                break;

            case ScenarioActionType.FocusPosition:
                EndShot();
                if (action.cameraPoint != null && CameraController.Instance != null)
                {
                    CameraController.Instance.FocusOnPosition(action.cameraPoint.position, action.cameraInstant);
                    cameraLookedAway = true;
                    yield return null;
                    while (CameraController.Instance != null && CameraController.Instance.IsFocusing) yield return null;
                }
                break;

            case ScenarioActionType.CameraShot:
                yield return StartShot(action);
                break;

            case ScenarioActionType.PlaySFX:
                PlaySfx(action);
                break;

            case ScenarioActionType.ShowBattleStart:
                yield return BattleStartBanner.Play(action.battleStartHold);
                break;

            case ScenarioActionType.ShowTip:
                yield return TipsUI.Show(action.tip);
                break;
        }
    }

    private AudioSource sfxSource;

    private void PlaySfx(ScenarioAction action)
    {
        if (action.sfx == null)
        {
            Debug.LogWarning("[BattleScenarioDirector] PlaySFX has no clip assigned.", this);
            return;
        }

        Debug.Log($"[BattleScenarioDirector] PlaySFX '{action.sfx.name}' once " +
                  $"(duck music: {action.duckMusic && MusicManager.instance != null}).", this);

        if (sfxSource == null)
        {
            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f; // 2D, same volume anywhere on the map
        }

        sfxSource.PlayOneShot(action.sfx, action.sfxVolume);

        if (action.duckMusic && MusicManager.instance != null)
            StartCoroutine(DuckWhilePlaying(action.sfx.length, action.duckLevel));
    }

    // Soundtrack goes down, the effect plays once, soundtrack comes back.
    private IEnumerator DuckWhilePlaying(float clipLength, float level)
    {
        MusicManager.instance.DuckStart(level);
        yield return new WaitForSecondsRealtime(clipLength);

        if (MusicManager.instance != null)
            MusicManager.instance.DuckEnd();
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
        // a unit on the field but not in the battle yet (a captive / hostage)
        if (target == null && UnitManager.Instance != null)
            foreach (Unit u in UnitManager.Instance.Units)
                if (u != null && u.IsAlive && u.Data == action.cameraTarget) { target = u; break; }

        if (target == null)
        {
            Debug.LogWarning($"[BattleScenarioDirector] FocusCamera skipped: no living unit found for '{action.cameraTarget.name}'.", this);
            yield break;
        }

        CameraController.Instance.FocusOnUnit(target, action.cameraInstant);
        if (TurnManager.Instance == null || target != TurnManager.Instance.CurrentUnit) cameraLookedAway = true;

        // Let the coroutine start, then wait for the transition to end.
        yield return null;
        while (CameraController.Instance != null && CameraController.Instance.IsFocusing)
            yield return null;
    }

    private IEnumerator RunDialogue(ScenarioAction action)
    {
        // the sequence's First Time Lines in order; a sequence with only Random Repeated Lines (e.g. a death line
        // with a few variants) says ONE of them, drawn at random
        List<DialogueLine> lines = null;
        if (DialogueManager.Instance != null && action.dialogue != null)
        {
            if (action.dialogue.firstTimeLines != null && action.dialogue.firstTimeLines.Count > 0)
                lines = action.dialogue.firstTimeLines;
            else if (action.dialogue.randomRepeatedLines != null && action.dialogue.randomRepeatedLines.Count > 0)
                lines = new List<DialogueLine> { action.dialogue.randomRepeatedLines[UnityEngine.Random.Range(0, action.dialogue.randomRepeatedLines.Count)] };
        }
        if (lines == null)
        {
            Debug.LogWarning("[BattleScenarioDirector] PlayDialogue skipped: missing DialogueManager or sequence is empty.");
            yield break;
        }

        bool finished = false;
        DialogueManager.Instance.StartInteractiveDialogue(lines, () => finished = true);

        while (!finished)
            yield return null;
    }

    private IEnumerator RunBanner(ScenarioAction action, ScenarioPhase phase)
    {
        if (phaseSplash == null)
        {
            Debug.LogWarning("[BattleScenarioDirector] ShowPhaseBanner skipped: no PhaseSplashUI assigned.", this);
            yield break;
        }

        ScenarioPhase shown = action.useCurrentPhase ? phase : action.bannerPhase;
        if (shown == ScenarioPhase.Any) shown = ScenarioPhase.Player;

        yield return phaseSplash.ShowPhaseRoutine(shown, action.bannerDuration);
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
