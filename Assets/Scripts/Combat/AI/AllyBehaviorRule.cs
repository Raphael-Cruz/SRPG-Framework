using System;
using UnityEngine;

public enum BehaviorCondition
{
    Always,
    RoundAtMost,                  // round <= Value
    RoundAtLeast,                 // round >= Value
    MainCharacterHpBelowPercent,  // main character HP% < Value
    SelfHpBelowPercent,           // this unit's HP% < Value
    EnemyWithinTiles,             // any enemy within Value tiles of this unit
    EnemyLeaderDefeated           // no living enemy leader remains
}

public enum BehaviorAction
{
    Wait,             // skip the turn
    UseProfile,       // use another AI personality
    ChaseEnemyLeader  // go after the enemy leader (optionally using Profile)
}

// One "if <condition> then <action>" line. Add them in the UnitData inspector
// (UnitData > Behavior Rules). Rules are checked top to bottom: the first one
// that matches wins; if none match, the unit uses its normal AI Profile.
[Serializable]
public class AllyBehaviorRule
{
    [Tooltip("Only a label for you in the inspector.")]
    public string Label;

    public BehaviorCondition Condition = BehaviorCondition.Always;

    [Tooltip("Number used by the condition: round, HP %, or tiles.")]
    public float Value = 5f;

    public BehaviorAction Action = BehaviorAction.Wait;

    [Tooltip("Personality for UseProfile (and optional for ChaseEnemyLeader). Empty = keep the unit's normal profile.")]
    public AIPersonalityProfile Profile;

    public bool IsMet(Unit self)
    {
        switch (Condition)
        {
            case BehaviorCondition.Always:
                return true;

            case BehaviorCondition.RoundAtMost:
                return TurnManager.Instance != null && TurnManager.Instance.RoundNumber <= Value;

            case BehaviorCondition.RoundAtLeast:
                return TurnManager.Instance != null && TurnManager.Instance.RoundNumber >= Value;

            case BehaviorCondition.SelfHpBelowPercent:
                return HpPercent(self) < Value;

            case BehaviorCondition.MainCharacterHpBelowPercent:
            {
                Unit main = FindMainCharacter();
                return main != null && HpPercent(main) < Value;
            }

            case BehaviorCondition.EnemyWithinTiles:
                return NearestHostileDistance(self) <= Value;

            case BehaviorCondition.EnemyLeaderDefeated:
                return FindEnemyLeader(self) == null;
        }

        return false;
    }

    public static float HpPercent(Unit unit)
    {
        if (unit == null || unit.Data == null) return 100f;
        return 100f * unit.CurrentHP / Mathf.Max(1, unit.Data.MaxHP);
    }

    public static Unit FindMainCharacter()
    {
        if (InitiativeOrderSystem.Instance == null) return null;

        foreach (Unit u in InitiativeOrderSystem.Instance.AllUnits)
        {
            if (u != null && u.IsAlive && u.IsPlayerControlled && u.IsMainCharacter)
                return u;
        }
        return null;
    }

    public static Unit FindEnemyLeader(Unit self)
    {
        if (InitiativeOrderSystem.Instance == null) return null;

        foreach (Unit u in InitiativeOrderSystem.Instance.AllUnits)
        {
            if (u != null && u.IsAlive && self.IsHostileTo(u) && u.Data != null && u.Data.IsLeader)
                return u;
        }
        return null;
    }

    private static int NearestHostileDistance(Unit self)
    {
        int best = int.MaxValue;
        if (InitiativeOrderSystem.Instance == null || self.CurrentTile == null) return best;

        foreach (Unit u in InitiativeOrderSystem.Instance.AllUnits)
        {
            if (u == null || !u.IsAlive || !self.IsHostileTo(u) || u.CurrentTile == null) continue;

            int d = Mathf.Abs(u.CurrentTile.X - self.CurrentTile.X)
                  + Mathf.Abs(u.CurrentTile.Y - self.CurrentTile.Y);
            if (d < best) best = d;
        }
        return best;
    }
}
