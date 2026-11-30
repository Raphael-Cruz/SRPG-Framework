using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The turn of a HEALER ally run by the AI (AIPersonalityProfile.Healer, e.g. Einer in BattleMap2).
///  1. Someone hurt in reach (moving first if needed)? Heal the one who needs it most - low HP% counts more, a
///     friend close to falling counts a lot, tiles enemies can reach next turn count against it.
///  2. Nobody to heal: stay behind the most exposed friend, inside healing reach of it, out of the enemies' reach.
/// After this the turn controller may still use a free action (a staff blow on an enemy already next to it).
/// </summary>
public static class HealerBrain
{
    public static IEnumerator TakeTurn(Unit unit, BattlefieldSnapshot snap, MovementRangeCalculator mover,
                                       Dictionary<GridTile, int> threat, AIPersonalityProfile profile)
    {
        if (unit == null || unit.CurrentTile == null) yield break;

        AbilityData heal = BestHeal(unit);
        var (costs, cameFrom) = mover.CalculateRange(unit);
        var tiles = new List<GridTile>();
        foreach (var kv in costs)
            if (kv.Key == unit.CurrentTile || kv.Key.Occupant == null) tiles.Add(kv.Key);

        float threatW = profile != null ? profile.ThreatWeight : 10f;
        float healBelow = profile != null ? profile.HealBelowPercent / 100f : 0.85f;

        // ---- 1. heal
        if (heal != null)
        {
            int amount = SupportSkills.HealAmount(unit, heal);
            GridTile bestTile = null; Unit bestTarget = null; float best = float.NegativeInfinity;

            var friends = new List<Unit>(snap.Allies) { unit };
            foreach (Unit f in friends)
            {
                if (f == null || !f.IsAlive || f.IsCaptive || f.Data == null || f.CurrentTile == null) continue;
                int max = f.Data.MaxHP, missing = max - f.CurrentHP;
                float pct = (float)f.CurrentHP / Mathf.Max(1, max);
                if (missing <= 0 || (pct > healBelow && missing < amount)) continue;   // a scratch: not worth the turn

                float urgency = 1f + 2f * (1f - pct) + (pct < 0.35f ? 1.5f : 0f) + (f.Data.IsMainCharacter ? 0.5f : 0f);
                float value = Mathf.Min(amount, missing) * urgency * 10f;

                foreach (GridTile t in tiles)
                {
                    GridTile targetTile = f == unit ? t : f.CurrentTile;
                    if (!SupportSkills.InRange(unit, t, targetTile, heal)) continue;
                    threat.TryGetValue(t, out int danger);
                    float s = value - danger * threatW - costs[t] * 0.5f;
                    if (s > best) { best = s; bestTile = t; bestTarget = f; }
                }
            }

            if (bestTarget != null)
            {
                Debug.Log($"[HealerBrain] {unit.name}: heals {bestTarget.name} ({bestTarget.CurrentHP}/{bestTarget.Data.MaxHP}) from ({bestTile.X},{bestTile.Y})");
                if (bestTile != unit.CurrentTile) yield return Move(unit, bestTile, cameFrom);
                yield return SupportSkills.Run(unit, bestTarget, heal, null);
                yield break;
            }
        }

        // ---- 2. nobody to heal: stand behind the most exposed friend
        Unit anchor = MostExposed(snap);
        if (anchor == null || anchor.CurrentTile == null) yield break;
        int reach = heal != null ? SupportSkills.MaxRange(unit, heal) : 2;

        GridTile spot = unit.CurrentTile; float spotScore = float.NegativeInfinity;
        foreach (GridTile t in tiles)
        {
            threat.TryGetValue(t, out int danger);
            int dAnchor = Steps(t, anchor.CurrentTile);
            int dEnemy = NearestEnemy(t, snap);
            float s = -danger * threatW * 1.5f
                      - Mathf.Max(0, dAnchor - reach) * 6f          // keep the friend inside healing reach
                      - (dEnemy <= 1 ? 25f : 0f)                    // never stand next to an enemy
                      + Mathf.Min(dEnemy, 6) * 1f                   // a bit further back is better
                      - costs[t] * 0.2f;
            if (s > spotScore) { spotScore = s; spot = t; }
        }
        if (spot != unit.CurrentTile)
        {
            Debug.Log($"[HealerBrain] {unit.name}: nobody to heal, moves behind {anchor.name} to ({spot.X},{spot.Y})");
            yield return Move(unit, spot, cameFrom);
        }
    }

    static AbilityData BestHeal(Unit unit)
    {
        AbilityData best = null;
        if (unit.Data == null) return null;
        foreach (AbilityData a in unit.Data.GetAbilities())
            if (SupportSkills.IsHeal(a) && unit.CanUseSkill(a, out _) && (best == null || a.HealMultiplier > best.HealMultiplier))
                best = a;
        return best;
    }

    // the friend closest to the enemies (the front line); the weakest one breaks ties
    static Unit MostExposed(BattlefieldSnapshot snap)
    {
        Unit best = null; float bestScore = float.PositiveInfinity;
        foreach (Unit f in snap.Allies)
        {
            if (f == null || !f.IsAlive || f.IsCaptive || f.CurrentTile == null || f.Data == null) continue;
            float s = NearestEnemy(f.CurrentTile, snap) + (float)f.CurrentHP / Mathf.Max(1, f.Data.MaxHP);
            if (s < bestScore) { bestScore = s; best = f; }
        }
        return best;
    }

    static int NearestEnemy(GridTile t, BattlefieldSnapshot snap)
    {
        int best = 99;
        foreach (Unit e in snap.Enemies)
            if (e != null && e.IsAlive && e.CurrentTile != null) best = Mathf.Min(best, Steps(t, e.CurrentTile));
        return best;
    }

    static int Steps(GridTile a, GridTile b) => Mathf.Abs(a.X - b.X) + Mathf.Abs(a.Y - b.Y);

    static IEnumerator Move(Unit unit, GridTile dest, Dictionary<GridTile, GridTile> cameFrom)
    {
        var path = new List<GridTile>();
        for (GridTile c = dest; c != null; c = cameFrom.TryGetValue(c, out GridTile prev) ? prev : null) path.Add(c);
        path.Reverse();
        if (path.Count > 0 && path[0] == unit.CurrentTile) path.RemoveAt(0);
        if (path.Count == 0) yield break;
        bool done = false;
        unit.MoveAlongPath(path, () => done = true);
        while (!done) yield return null;
        yield return new WaitForSeconds(0.2f);
    }
}
