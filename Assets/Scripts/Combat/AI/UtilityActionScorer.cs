using UnityEngine;

public class UtilityActionScorer : IAIActionScorer
{
    private readonly AIPersonalityProfile profile;

    // Optional unit the AI is hunting (e.g. the enemy leader). Attacks on it
    // and moves toward it get a large bonus.
    private readonly Unit focusTarget;
    private const float FocusAttackBonus = 600f;
    private const float FocusPursuitWeight = 10f;

    public UtilityActionScorer(AIPersonalityProfile profile, Unit focusTarget = null)
    {
        this.profile = profile;
        this.focusTarget = focusTarget;
    }

    public float Score(IAIAction action, AIActionOutcome outcome)
    {
        if (outcome.Has("IsWait"))
        {
            return ScoreWait(action, outcome);
        }

        if (outcome.CombatPrediction != null)
        {
            return ScoreCombat(action, outcome);
        }

        if (outcome.Has("OpensAttack"))
        {
            return ScoreMove(action, outcome);
        }

        return 0f;
    }

    // ThreatWeight, raised when the unit is badly hurt.
    private float EffectiveThreatWeight(Unit actor)
    {
        if (actor == null || actor.Data == null || profile.RetreatHpPercent <= 0f)
            return profile.ThreatWeight;

        float hpPercent = 100f * actor.CurrentHP / Mathf.Max(1, actor.Data.MaxHP);
        return hpPercent < profile.RetreatHpPercent
            ? profile.ThreatWeight * profile.RetreatThreatMultiplier
            : profile.ThreatWeight;
    }

    private float ScoreCombat(IAIAction action, AIActionOutcome outcome)
    {
        CombatPrediction prediction = outcome.CombatPrediction;

        if (!prediction.CanExecute)
        {
            return 0f;
        }

        float expectedDamage =
            prediction.MaxDamage * (prediction.HitChance / 100f);

        float score = (expectedDamage * profile.DamageWeight) + profile.AttackPriority;

        if (outcome.TryGet("WillKill", out bool willKill) && willKill)
        {
            score += profile.KillBonus;
        }

        if (action is AttackAction attack && attack.Target != null && attack.Target.Data != null)
        {
            Unit target = attack.Target;
            float missingPercent =
                100f - (100f * target.CurrentHP / Mathf.Max(1, target.Data.MaxHP));
            score += missingPercent * profile.WoundedTargetBonus;

            if (target.IsMainCharacter)
            {
                score += profile.MainCharacterBonus;
            }

            if (focusTarget != null && target == focusTarget)
            {
                score += FocusAttackBonus;
            }
        }

        return score;
    }

    // Distance in tiles to the closest living friendly unit from a tile.
    private static bool TryGetNearestAllyDistance(Unit actor, GridTile tile, out int distance)
    {
        distance = int.MaxValue;
        if (UnitManager.Instance == null || tile == null) return false;

        foreach (Unit other in UnitManager.Instance.Units)
        {
            if (other == null || other == actor || !other.IsAlive || other.CurrentTile == null)
                continue;
            if (!actor.IsAlliedWith(other))
                continue;

            int d = Mathf.Abs(other.CurrentTile.X - tile.X) + Mathf.Abs(other.CurrentTile.Y - tile.Y);
            if (d < distance) distance = d;
        }

        return distance != int.MaxValue;
    }

    private float ScoreMove(IAIAction action, AIActionOutcome outcome)
    {
        outcome.TryGet("OpensAttack", out bool opensAttack);
        outcome.TryGet("ThreatAtDestination", out int threat);

        float score = 0f;

        if (opensAttack)
        {
            outcome.TryGet("BestReachableDamage", out int damage);
            outcome.TryGet("BestReachableHitChance", out float hitChance);

            float expectedDamage = damage * (hitChance / 100f);

            score += expectedDamage
                * profile.DamageWeight
                * profile.MoveOpportunityDiscount;
                
            score += profile.OpportunityMoveBonus;
        }
        else
        {
            if (outcome.TryGet("DistanceToEnemy", out int distance)
                && (profile.AggroRange <= 0 || distance <= profile.AggroRange))
            {
                score += (100f - distance) * profile.PursuitWeight;
            }
        }

        if (profile.CohesionWeight > 0f
            && outcome.TryGet("Destination", out GridTile destination)
            && TryGetNearestAllyDistance(action.Actor, destination, out int allyDistance))
        {
            score += (100f - allyDistance) * profile.CohesionWeight;
        }

        if (focusTarget != null
            && focusTarget.CurrentTile != null
            && outcome.TryGet("Destination", out GridTile focusDestination))
        {
            int d = Mathf.Abs(focusTarget.CurrentTile.X - focusDestination.X)
                  + Mathf.Abs(focusTarget.CurrentTile.Y - focusDestination.Y);
            score += (100f - d) * FocusPursuitWeight;
        }

        score -= threat * EffectiveThreatWeight(action.Actor);

        return score;
    }

    private float ScoreWait(IAIAction action, AIActionOutcome outcome)
    {
        outcome.TryGet("ThreatAtCurrentTile", out int threat);

        return -threat * EffectiveThreatWeight(action.Actor);
    }
}