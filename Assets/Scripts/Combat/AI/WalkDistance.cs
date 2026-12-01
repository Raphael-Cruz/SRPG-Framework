using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// How many movement points a unit needs to WALK from a tile to another one - around rocks and walls, up the stairs
/// instead of through the cliff (the same rules as MovementRangeCalculator, without the MOV limit). The AI uses it to
/// pick whom to chase and where to step, instead of the straight-line (Manhattan) distance that made enemies stare at
/// the rocks under a hero standing on top of the stairs.
///
/// One distance map per target tile (every tile -> points to reach the target), kept for the current frame only.
/// Other units are ignored (they move); a tile that cannot reach the target returns Unreachable.
/// </summary>
public static class WalkDistance
{
    public const int Unreachable = 9999;

    static readonly Dictionary<GridTile, Dictionary<GridTile, int>> _maps = new Dictionary<GridTile, Dictionary<GridTile, int>>();
    static int _frame = -1;
    static readonly IMovementCostProvider Costs = new DefaultMovementCostProvider();

    /// <summary>Points needed to walk from 'from' to (next to / onto) 'target'. Unreachable if there is no way.</summary>
    public static int Between(GridTile from, GridTile target)
    {
        if (from == null || target == null) return Unreachable;
        if (from == target) return 0;
        return MapTo(target).TryGetValue(from, out int d) ? d : Unreachable;
    }

    /// <summary>Walking distance, or the straight distance pushed far back when the target can't be reached at all
    /// (so a reachable target always wins, and an unreachable one still gives some direction).</summary>
    public static int ForAI(GridTile from, GridTile target)
    {
        int d = Between(from, target);
        if (d < Unreachable) return d;
        return Elevation.Distance(from, target) + 60;
    }

    static Dictionary<GridTile, int> MapTo(GridTile target)
    {
        if (_frame != Time.frameCount) { _maps.Clear(); _frame = Time.frameCount; }
        if (_maps.TryGetValue(target, out var map)) return map;

        map = new Dictionary<GridTile, int>();
        _maps[target] = map;
        GridManager grid = GridManager.Instance;
        if (grid == null) return map;

        // Dijkstra outward from the target: entering 'current' from 'neighbor' is the move the walker makes
        var frontier = new List<(GridTile tile, int cost)> { (target, 0) };
        map[target] = 0;
        var done = new HashSet<GridTile>();
        while (frontier.Count > 0)
        {
            int best = 0;
            for (int i = 1; i < frontier.Count; i++) if (frontier[i].cost < frontier[best].cost) best = i;
            (GridTile current, int dist) = frontier[best];
            frontier[best] = frontier[frontier.Count - 1];
            frontier.RemoveAt(frontier.Count - 1);
            if (!done.Add(current)) continue;

            foreach (GridTile neighbor in grid.GetNeighbors(current))
            {
                if (neighbor == null || done.Contains(neighbor) || neighbor.IsBlocked) continue;
                if (current != target && current.IsBlocked) continue;
                if (!Elevation.CanStep(neighbor, current)) continue;
                if (current.X != neighbor.X && current.Y != neighbor.Y)
                {
                    GridTile sideA = grid.GetTile(neighbor.X, current.Y);
                    GridTile sideB = grid.GetTile(current.X, neighbor.Y);
                    if ((sideA != null && sideA.IsBlocked) || (sideB != null && sideB.IsBlocked)) continue;
                }
                int step = Costs.GetCost(null, neighbor, current);
                if (step <= 0) continue;
                int nd = dist + step;
                if (map.TryGetValue(neighbor, out int known) && known <= nd) continue;
                map[neighbor] = nd;
                frontier.Add((neighbor, nd));
            }
        }
        return map;
    }
}
