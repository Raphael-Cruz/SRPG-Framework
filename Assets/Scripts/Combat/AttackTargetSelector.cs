using System.Collections.Generic;
using UnityEngine;

public class AttackTargetSelector : MonoBehaviour
{
    private readonly List<Unit> validTargets = new();

    private Unit currentTarget;

    public IReadOnlyList<Unit> ValidTargets => validTargets;

    public Unit CurrentTarget => currentTarget;

    /// <summary>ON = the targets are FRIENDS (a healing skill): allies of the caster, never a captive.</summary>
    public bool AlliesMode { get; set; }


    public void BuildTargetList(
        Unit attacker,
        IReadOnlyList<GridTile> attackTiles)
    {
        validTargets.Clear();

        currentTarget = null;


        foreach(GridTile tile in attackTiles)
        {
            if(tile == null)
                continue;


            Unit target = tile.Occupant;


            if(target == null)
                continue;


            // only real foes: not friends, and not a captive (a hostage is nobody's target until freed);
            // a healing skill: only friends
            if(AlliesMode ? (!target.IsAlive || target.IsCaptive || !attacker.IsAlliedWith(target)) : !attacker.IsHostileTo(target))
                continue;


            if (!AlliesMode && FinishingBlow.BlocksTarget(attacker, target)) continue;   // Execute: kneeling enemies only

            validTargets.Add(target);
        }


        // nearest first (grid distance, then real distance): the first target is the closest enemy in range
        if (attacker != null && attacker.CurrentTile != null)
        {
            GridTile from = attacker.CurrentTile;
            Vector3 at = attacker.transform.position;
            validTargets.Sort((a, b) =>
            {
                int da = a.CurrentTile != null ? Mathf.Abs(a.CurrentTile.X - from.X) + Mathf.Abs(a.CurrentTile.Y - from.Y) : int.MaxValue;
                int db = b.CurrentTile != null ? Mathf.Abs(b.CurrentTile.X - from.X) + Mathf.Abs(b.CurrentTile.Y - from.Y) : int.MaxValue;
                if (da != db) return da.CompareTo(db);
                return (a.transform.position - at).sqrMagnitude.CompareTo((b.transform.position - at).sqrMagnitude);
            });
        }

        if(validTargets.Count > 0)
        {
            currentTarget = validTargets[0];
        }
    }


    public void SetTarget(Unit target)
    {
        if(!validTargets.Contains(target))
            return;


        currentTarget = target;
    }


    public bool IsValidTarget(Unit target)
    {
        return validTargets.Contains(target);
    }


    public void Clear()
    {
        validTargets.Clear();
        currentTarget = null;
    }

}