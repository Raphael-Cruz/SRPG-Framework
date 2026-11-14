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

    public void StartBattle()
    {
        roundNumber = 0;
        currentIndex = -1;
        anyTurnStarted = false;
        BattleVoices.OnBattleStarted();

        StartNewRound();
    }

    private void StartNewRound()
    {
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

    private void StartUnitTurn(Unit unit)
    {
        if (anyTurnStarted) UiSounds.TurnPass();   // the turn passes to the next unit
        anyTurnStarted = true;

        unit.ResetTurn();
        unit.SetActiveTurn(true);

        OnUnitTurnStarted?.Invoke(unit);
        BattleVoices.OnTurnStarted(unit, roundNumber);   // round 1: the unit's battle-start line
        Debug.Log("TurnManager -> StartUnitTurn");

        RunWhenResumed(() =>
        {
            if (unit.IsPlayerControlled)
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

        OnUnitTurnEnded?.Invoke(unit);

        AdvanceTurn();
    }

    public void Halt()
    {
        if (CurrentUnit != null)
        {
            CurrentUnit.SetActiveTurn(false);
        }
    }

}