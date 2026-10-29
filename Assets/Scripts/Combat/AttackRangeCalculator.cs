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

        for (int dx = -maxRange; dx <= maxRange; dx++)
        {
            for (int dy = -maxRange; dy <= maxRange; dy++)
            {
                int dist = Mathf.Abs(dx) + Mathf.Abs(dy);
                if (dist >= minRange && dist <= maxRange)
                {
                    GridTile tile = GridManager.Instance != null ? GridManager.Instance.GetTile(startX + dx, startY + dy) : null;
                    if (tile != null)
                    {
                        tiles.Add(tile);
                    }
                }
            }
        }

        return tiles;
    }
}