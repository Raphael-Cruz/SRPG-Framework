using UnityEngine;

/// <summary>
/// Height rules of the battle grid (a tile's height = the ground under its center, GridManager raycast):
///   - WALKING: a unit steps to a neighbour tile only if the height difference is at most MaxStep (a stair step, a
///     slope); a cliff can't be climbed or jumped down - go round, or take the stairs.
///   - CLIFF TILES: a tile standing on terrain steeper than CliffSlope (the face of a cliff) is blocked (GridManager
///     marks it when it builds the grid).
///   - MELEE: an adjacent target more than MaxMeleeHeight above / below can't be hit in close quarters (nor counter,
///     nor opportunity attacks): from the foot of a cliff a sword does not reach the top.
///   - RANGED (bows, crossbows, ranged skills: max range 2+): from higher ground the reach grows +1 per
///     MetersPerRangeStep above the target (up to +MaxRangeBonus); shooting up at a target MetersPerRangeStep or more
///     above loses 1. The minimum range never changes.
/// </summary>
public static class Elevation
{
    public const float MaxStep = 1.2f;
    public const float CliffSlope = 50f;   // degrees: terrain steeper than this under a tile = a cliff face
    public const float MaxMeleeHeight = 1.5f;
    public const float MetersPerRangeStep = 2f;
    public const int MaxRangeBonus = 2;

    public static float Height(GridTile t) => t != null ? t.WorldPosition.y : 0f;

    /// <summary>Can a unit walk from one neighbouring tile to the other (height only)?</summary>
    public static bool CanStep(GridTile from, GridTile to) =>
        from != null && to != null && Mathf.Abs(Height(to) - Height(from)) <= MaxStep;

    /// <summary>Extra reach (+/-) of a ranged attack from 'from' at 'to'. 0 for melee weapons (max range 1).</summary>
    public static int RangeBonus(GridTile from, GridTile to, int baseMax)
    {
        if (baseMax <= 1 || from == null || to == null) return 0;
        float dh = Height(from) - Height(to);
        if (dh >= MetersPerRangeStep) return Mathf.Min(MaxRangeBonus, Mathf.FloorToInt(dh / MetersPerRangeStep));
        if (dh <= -MetersPerRangeStep) return -1;
        return 0;
    }

    public static int Distance(GridTile a, GridTile b) => Mathf.Abs(a.X - b.X) + Mathf.Abs(a.Y - b.Y);

    /// <summary>Close quarters (distance 1) across a height difference too big to swing at.</summary>
    public static bool MeleeBlocked(GridTile a, GridTile b) =>
        a != null && b != null && Distance(a, b) <= 1 && Mathf.Abs(Height(a) - Height(b)) > MaxMeleeHeight;

    /// <summary>Is 'to' inside an attack's reach (min..max, in tiles) from 'from', with the height rules?</summary>
    public static bool InReach(GridTile from, GridTile to, int min, int max)
    {
        if (from == null || to == null) return false;
        int d = Distance(from, to);
        if (d < min || d > Mathf.Max(min, max + RangeBonus(from, to, max))) return false;
        return !MeleeBlocked(from, to);
    }

    /// <summary>How far a reach search must look around (max + the best possible bonus).</summary>
    public static int SearchRadius(int max) => max + (max > 1 ? MaxRangeBonus : 0);
}
