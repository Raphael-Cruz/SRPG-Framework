using System.Collections.Generic;
using UnityEngine;

public class AttackRangeCalculator : MonoBehaviour
{
    private readonly List<GridTile> currentRange = new List<GridTile>();

    public IReadOnlyList<GridTile> CurrentRange => currentRange;


    // minOverride/maxOverride: use the range of a SKILL instead of the unit's weapon range.
    public void ShowAttackRange(Unit unit, int minOverride = -1, int maxOverride = -1)
    {
        ClearAttackRange();

        List<GridTile> tiles = CalculateRange(unit, minOverride, maxOverride);
        currentRange.AddRange(tiles);

        foreach (GridTile tile in currentRange)
        {
            tile.SetAttackRange(true);
        }
    }


    public void ClearAttackRange()
    {
        foreach (GridTile tile in currentRange)
        {
            tile.SetAttackRange(false);
        }

        currentRange.Clear();
    }


    public bool IsInAttackRange(GridTile target)
    {
        return currentRange.Contains(target);
    }


    // Pure calculation, no visual side effects.
    // Safe to call for AI evaluation without touching tile state.
    public List<GridTile> CalculateRange(Unit unit, int minOverride = -1, int maxOverride = -1)
    {
        List<GridTile> tiles = new List<GridTile>();

        if (unit == null || unit.EffectiveTile == null)
            return tiles;

        GridTile start = unit.EffectiveTile;

        int minRange = unit.Data != null ? unit.Data.MinAttackRange : 1;
        int maxRange = unit.Data != null ? unit.Data.MaxAttackRange : 1;

        if (maxOverride > 0)
        {
            maxRange = maxOverride;
            minRange = Mathf.Max(1, minOverride);
        }

        int startX = start.X;
        int startY = start.Y;

        // height counts: ranged reach grows from high ground, melee can't swing up / down a cliff (Elevation)
        int radius = Elevation.SearchRadius(maxRange);
        for (int dx = -radius; dx <= radius; dx++)
        {
            for (int dy = -radius; dy <= radius; dy++)
            {
                GridTile tile = GridManager.Instance != null ? GridManager.Instance.GetTile(startX + dx, startY + dy) : null;
                if (tile != null && Elevation.InReach(start, tile, minRange, maxRange))
                {
                    tiles.Add(tile);
                }
            }
        }

        return tiles;
    }
}