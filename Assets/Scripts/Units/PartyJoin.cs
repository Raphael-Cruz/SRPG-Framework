using UnityEngine;

/// <summary>
/// Characters who join the party later (UnitData.joinsLater), e.g. Mads after the intro battle.
/// Join(): the character's level becomes the highest level in the party (EXP 0), once; remembered in WorldMemory
/// ("party_joined:&lt;asset name&gt;"), so it is saved with the game.
/// Who counts as the party: the playable characters (GameDatabase.Party) whose battle prefab is on the Player side -
/// a guest such as Mads_Intro (an Ally in the intro) does not count.
/// </summary>
public static class PartyJoin
{
    static string Key(UnitData d) => "party_joined:" + d.name;

    public static bool Joined(UnitData d) => d != null && (!d.joinsLater || WorldMemory.Has(Key(d)));

    /// <summary>In the party now: on the Player side and, if it joins later, already joined.</summary>
    public static bool InParty(UnitData d) => d != null && IsPlayerSide(d) && Joined(d);

    public static bool IsPlayerSide(UnitData d)
    {
        var u = d != null && d.Prefab != null ? d.Prefab.GetComponent<Unit>() : null;
        return u == null || u.Team == UnitTeam.Player;
    }

    /// <summary>The highest level among the party members (1 if none).</summary>
    public static int HighestLevel(UnitData except = null)
    {
        int best = 1;
        foreach (UnitData u in GameDatabase.Party)
            if (u != null && u != except && InParty(u)) best = Mathf.Max(best, u.Level);
        return best;
    }

    public static void Join(UnitData d)
    {
        if (d == null || WorldMemory.Has(Key(d))) return;
        int level = HighestLevel(d);
        UnitProgress.Set(d, level, 0);
        WorldMemory.Set(Key(d));
        Debug.Log($"[PartyJoin] {d.UnitName} joined the party at level {level}.");
    }
}
