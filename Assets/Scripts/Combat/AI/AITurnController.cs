using System.Collections.Generic;
using UnityEngine;

public class AITurnController : MonoBehaviour
{
    [SerializeField] private UnitManager unitManager;
    [SerializeField] private AIPersonalityProfile defaultProfile;

    private AIPerception perception;
    private AttackRangeCalculator rangeCalculator;
    private AttackTargetSelector targetSelector;
    private MovementRangeCalculator movementCalculator;
    private ThreatMapCalculator threatMapCalculator;
    private CombatSimulator simulator;

    private void Awake()
    {
        perception = new AIPerception(unitManager);

        rangeCalculator = gameObject.AddComponent<AttackRangeCalculator>();
        targetSelector = gameObject.AddComponent<AttackTargetSelector>();
        movementCalculator = gameObject.AddComponent<MovementRangeCalculator>();

        threatMapCalculator =
            new ThreatMapCalculator(rangeCalculator, movementCalculator);

        simulator = CombatSimulatorFactory.CreateStandard();
    }

    private void Start()
{
    if (unitManager != null)
    {
        unitManager.OnUnitMoved += HandleThreatChangingEvent;
        unitManager.OnUnitDied += HandleThreatChangingEvent;
    }
}

private void OnDisable()
{
    if (unitManager != null)
    {
        unitManager.OnUnitMoved -= HandleThreatChangingEvent;
        unitManager.OnUnitDied -= HandleThreatChangingEvent;
    }
}

private void HandleThreatChangingEvent(Unit unit)
{
    threatMapCalculator.Invalidate();
}

    public void RunTurn(Unit unit)
    {
        StartCoroutine(RunTurnRoutine(unit));
    }

    private static AllyBehaviorRule FindActiveRule(Unit unit)
    {
        if (unit.Data == null || unit.Data.BehaviorRules == null)
            return null;

        foreach (AllyBehaviorRule rule in unit.Data.BehaviorRules)
        {
            if (rule != null && rule.IsMet(unit))
                return rule;
        }
        return null;
    }

    private System.Collections.IEnumerator RunTurnRoutine(Unit unit)
    {
        // Wait 1 second before doing anything (allows Idle1 to play)
        yield return new WaitForSeconds(1.0f);

        while (TurnManager.Instance != null && TurnManager.Instance.IsPaused)
            yield return null;

        BattlefieldSnapshot snapshot = perception.Observe(unit);

        if (snapshot.Enemies.Count == 0)
        {
            Debug.Log($"{unit.name}: no enemies observed, ending turn.");
            TurnManager.Instance.EndTurn(unit);
            yield break;
        }

        AIActionGenerator generator =
            new AIActionGenerator(
                rangeCalculator,
                targetSelector,
                movementCalculator,
                simulator,
                threatMapCalculator
            );

        // Each unit can carry its own AI personality via UnitData.AIProfile.
        AIPersonalityProfile profile =
            (unit.Data != null && unit.Data.AIProfile != null)
                ? unit.Data.AIProfile
                : defaultProfile;

        // Behavior rules (UnitData > Behavior Rules): first matching rule wins.
        Unit focusTarget = null;
        AllyBehaviorRule activeRule = FindActiveRule(unit);
        if (activeRule != null)
        {
            Debug.Log($"{unit.name} behavior rule: {activeRule.Label} ({activeRule.Condition} -> {activeRule.Action})");

            if (activeRule.Action == BehaviorAction.Wait)
            {
                yield return new WaitForSeconds(0.1f);
                TurnManager.Instance.EndTurn(unit);
                yield break;
            }

            if (activeRule.Profile != null)
                profile = activeRule.Profile;

            if (activeRule.Action == BehaviorAction.ChaseEnemyLeader)
                focusTarget = AllyBehaviorRule.FindEnemyLeader(unit);
        }

        Debug.Log($"{unit.name} AI profile: {(profile != null ? profile.name : "NULL")}");

        IAIActionScorer scorer = new UtilityActionScorer(profile, focusTarget);

        // Pass 1: choose the best action available
        List<IAIAction> initialActions =
            generator.GenerateActions(unit, snapshot.Enemies);
        yield return StartCoroutine(ExecuteBest(initialActions, scorer, unit, profile));

        // Pass 2: follow-up actions if still can act
        if (unit.CanAct)
        {
            List<IAIAction> followUpActions =
                generator.GenerateAttackActionsWithWait(unit, snapshot.Enemies);
            yield return StartCoroutine(ExecuteBest(followUpActions, scorer, unit, profile));
        }

        // Add a tiny delay before ending turn so animations can start
        yield return new WaitForSeconds(0.1f);
        TurnManager.Instance.EndTurn(unit);
    }

    private System.Collections.IEnumerator ExecuteBest(
        List<IAIAction> actions,
        IAIActionScorer scorer,
        Unit unit,
        AIPersonalityProfile profile)
    {
        // Scenario cutscenes/dialogue can pause the turn flow mid-turn.
        while (TurnManager.Instance != null && TurnManager.Instance.IsPaused)
            yield return null;

        IAIAction bestAction = null;
        float bestScore = float.NegativeInfinity;

        // "Dumb" personalities sometimes ignore their own scoring.
        if (profile != null && actions.Count > 0
            && Random.value < profile.MistakeChance)
        {
            bestAction = actions[Random.Range(0, actions.Count)];
            bestScore = float.NaN;
            actions = new List<IAIAction>();
        }

        foreach (IAIAction action in actions)
        {
            AIActionOutcome outcome = action.Predict();
            float score = scorer.Score(action, outcome);

            if (profile != null && profile.ScoreNoise > 0f)
            {
                score += Random.Range(-profile.ScoreNoise, profile.ScoreNoise);
            }

            if (score > bestScore)
            {
                bestScore = score;
                bestAction = action;
            }
        }

        if (bestAction != null)
        {
            Debug.Log($"{unit.name} chose an action, score {bestScore}");
            bool actionComplete = false;
            bestAction.Execute(() => actionComplete = true);
            
            // Wait until the action's callback is invoked
            yield return new WaitUntil(() => actionComplete);
        }
    }
}