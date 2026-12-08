using System;
using System.Collections.Generic;
using UnityEngine;

public class TurnManager : MonoBehaviour
{
    public static TurnManager Instance { get; private set; }

    [SerializeField] private InitiativeOrderSystem initiativeOrder;
    [SerializeField] private SelectionManager selectionManager;

[SerializeField] private AITurnController aiTurnController;

    private List<Unit> turnOrder = new();
    private int currentIndex = -1;
    private int roundNumber;
    private bool anyTurnStarted;   // the very first turn of the battle gets no "turn passes" sound

    public Unit CurrentUnit =>
        (currentIndex >= 0 && currentIndex < turnOrder.Count)
            ? turnOrder[currentIndex]
            : null;

    public IReadOnlyList<Unit> TurnOrder => turnOrder;

    public int RoundNumber => roundNumber;

    // --- Pause gate -------------------------------------------------------
    // Scenario scripts (dialogue, banners) call PushPause() while they play.
    // The turn flow stops right after the "started" events fire and resumes
    // when every pause has been popped. Reference counted so overlapping
    // scenarios don't resume each other early.
    private int pauseCount;
    private Action pendingResume;

    public bool IsPaused => pauseCount > 0;

    public void PushPause()
    {
        pauseCount++;
    }

    public void PopPause()
    {
        pauseCount = Mathf.Max(0, pauseCount - 1);

        if (pauseCount == 0 && pendingResume != null)
        {
            Action resume = pendingResume;
            pendingResume = null;
            resume();
        }
    }

    // --- Death hold ------------------------------------------------------
    // A unit's death (its animation and the blood) is shown BEFORE the turn moves on: while any death holds,
    // AdvanceTurn waits (no turn / phase change, no phase banner or dialogue), and runs once the last one ends.
    private int deathHolds;
    private bool advancePending;

    public bool DeathInProgress => deathHolds > 0;
    /// <summary>How many deaths (or things shown after one) the turn is waiting for.</summary>
    public int DeathHolds => deathHolds;

    public void HoldForDeath() { deathHolds++; }

    public void ReleaseDeath()
    {
        if (deathHolds == 0) return;
        deathHolds--;
        if (deathHolds == 0 && advancePending)
        {
            advancePending = false;
            AdvanceTurn();
        }
    }

    private void RunWhenResumed(Action next)
    {
        if (IsPaused)
            pendingResume = next;
        else
            next();
    }
    // ----------------------------------------------------------------------

    public event Action<int> OnRoundStarted;
    public event Action<Unit> OnUnitTurnStarted;
    public event Action<Unit> OnUnitTurnEnded;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    /// <summary>The battle is over (won / lost): no turn, round or phase starts any more.</summary>
    public bool Halted { get; private set; }

    public void StartBattle()
    {
        Halted = false;
        roundNumber = 0;
        currentIndex = -1;
        anyTurnStarted = false;
        BattleVoices.OnBattleStarted();

        StartNewRound();
    }

    private void StartNewRound()
    {
        if (Halted) return;
        skippingPlayerPhase = false;   // End Turn only skips the rest of the CURRENT player phase
        turnOrder = initiativeOrder.GenerateOrder();

        if (turnOrder.Count == 0)
        {
            Debug.LogWarning(
                "TurnManager: no units available to build a turn order from."
            );
            return;
        }

        roundNumber++;
        currentIndex = -1;

        // a new round: everyone who had finished last round looks ready again
        foreach (Unit u in turnOrder)
            if (u != null) u.ClearExhaustedLook();

        OnRoundStarted?.Invoke(roundNumber);

        RunWhenResumed(AdvanceTurn);
    }

    public void AdvanceTurn()
    {
        if (Halted) return;                                     // the battle ended: nobody else plays
        if (deathHolds > 0) { advancePending = true; return; }   // a death is being shown: the turn waits for it

        currentIndex++;

        while (currentIndex < turnOrder.Count &&
               !turnOrder[currentIndex].IsAlive)
        {
            currentIndex++;
        }

        if (currentIndex >= turnOrder.Count)
        {
            StartNewRound();
            return;
        }

        StartUnitTurn(CurrentUnit);
    }

    /// <summary>Trailer / testing tool: the AI also plays the player's units (the battle plays by itself). Off in the game.</summary>
    public static bool TrailerAutoPlay;

    private void StartUnitTurn(Unit unit)
    {
        if (Halted) return;
        // End Turn (battle menu): the player's remaining units of this phase pass without acting
        if (skippingPlayerPhase)
        {
            if (unit.IsPlayerControlled)
            {
                unit.FinishTurn();
                OnUnitTurnEnded?.Invoke(unit);
                AdvanceTurn();
                return;
            }
            skippingPlayerPhase = false;
        }

        if (anyTurnStarted) UiSounds.TurnPass();   // the turn passes to the next unit
        anyTurnStarted = true;

        unit.ResetTurn();
        unit.SetActiveTurn(true);
        BattleFog.Reveal(unit);
        FinishingBlow.OnTurnStarted(unit);

        OnUnitTurnStarted?.Invoke(unit);
        BattleVoices.OnTurnStarted(unit, roundNumber);   // round 1: the unit's battle-start line
        Debug.Log("TurnManager -> StartUnitTurn");

        RunWhenResumed(() =>
        {
            if (unit.IsPlayerControlled && !TrailerAutoPlay)
            {
                // selectionManager.SelectUnit(unit);
            }
            else
            {
                RunAITurn(unit);
            }
        });
    }


        private void RunAITurn(Unit unit)
{
    aiTurnController.RunTurn(unit);
}

    public void EndTurn(Unit unit)
    {
        if (unit == null || unit != CurrentUnit)
            return;

        if (selectionManager.SelectedUnit == unit)
        {
            selectionManager.DeselectCurrentUnit();
        }

        unit.FinishTurn();

        unit.SetActiveTurn(false);
        FinishingBlow.OnTurnEnded(unit);

        OnUnitTurnEnded?.Invoke(unit);

        AdvanceTurn();
    }

    // ------------------------------------------------------------------ battle menu: End Turn

    private bool skippingPlayerPhase;

    /// <summary>The player ends the turn: the current player unit and the player's units right after it in the order
    /// (the rest of this Player phase) pass without acting; the turn goes to the next Enemy / Ally unit.</summary>
    public void EndPlayerPhase()
    {
        Unit cur = CurrentUnit;
        if (cur == null || !cur.IsPlayerControlled || IsPaused) return;
        skippingPlayerPhase = true;
        EndTurn(cur);
    }

    // ------------------------------------------------------------------ quick-save

    /// <summary>The order of this round and whose turn it is (for the quick-save).</summary>
    public void GetSaveState(out List<Unit> order, out int index, out int round)
    {
        order = new List<Unit>(turnOrder); index = currentIndex; round = roundNumber;
    }

    /// <summary>Quick-resume: continues a saved battle at the saved round, order and unit (instead of StartBattle).
    /// afterTurnStart runs right after that unit's turn started (to put back what it had already done).</summary>
    public void ResumeBattle(List<Unit> order, int index, int round, Action afterTurnStart)
    {
        turnOrder = order;
        roundNumber = round;
        currentIndex = index - 1;
        anyTurnStarted = true;
        skippingPlayerPhase = false;
        OnRoundStarted?.Invoke(roundNumber);
        RunWhenResumed(() =>
        {
            currentIndex++;
            while (currentIndex < turnOrder.Count && (turnOrder[currentIndex] == null || !turnOrder[currentIndex].IsAlive)) currentIndex++;
            if (currentIndex >= turnOrder.Count) { StartNewRound(); return; }
            StartUnitTurn(CurrentUnit);
            afterTurnStart?.Invoke();
        });
    }

    // The battle ended (BattleManager.EndBattle): the flow stops for good - the turn that a last death was holding
    // does not move on to the next unit (no selector, no movement tiles, no AI turn under the victory scene).
    public void Halt()
    {
        Halted = true;
        advancePending = false;
        pendingResume = null;
        if (CurrentUnit != null)
        {
            CurrentUnit.SetActiveTurn(false);
            if (selectionManager != null && selectionManager.SelectedUnit == CurrentUnit) selectionManager.DeselectCurrentUnit();
        }
    }

}