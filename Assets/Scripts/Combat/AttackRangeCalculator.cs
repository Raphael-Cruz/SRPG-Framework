using System.Collections.Generic;
using UnityEngine;

public class AttackRangeCalculator : MonoBehaviour
{
    private readonly List<GridTile> currentRange = new List<GridTile>();

    public IReadOnlyList<GridTile> CurrentRange => currentRange;


    public void ShowAttackRange(Unit unit)
    {
        ClearAttackRange();

        List<GridTile> tiles = CalculateRange(unit);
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
    public List<GridTile> CalculateRange(Unit unit)
    {
        List<GridTile> tiles = new List<GridTile>();

        if (unit == null || unit.EffectiveTile == null)
            return tiles;

        GridTile start = unit.EffectiveTile;

        int minRange = unit.Data != null ? unit.Data.MinAttackRange : 1;
        int maxRange = unit.Data != null ? unit.Data.MaxAttackRange : 1;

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