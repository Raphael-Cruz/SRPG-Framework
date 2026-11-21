using UnityEngine;

/// <summary>What a battle does with a playable character that falls (BattleManager.playerDefeat).
/// The values match the old bool "playersOnlyWithdraw" (false = 0, true = 1), so saved scenes keep their choice.</summary>
public enum PlayerDefeatRule
{
    FollowDifficulty = 0,
    AlwaysKnockOut = 1,
    AlwaysDie = 2
}

public enum DifficultyLevel
{
    /// <summary>Gentle: a defeated playable character only withdraws (fades out), no death animation, no blood.</summary>
    Rookie,
    /// <summary>Full: playable characters die like everyone else.</summary>
    Veteran
}

/// <summary>
/// The game's difficulty, kept in the player's preferences. Rookie by default.
/// (The menu to choose it comes later; set it with GameDifficulty.Current.)
/// </summary>
public static class GameDifficulty
{
    const string Key = "GameDifficulty";

    public static DifficultyLevel Current
    {
        get => (DifficultyLevel)PlayerPrefs.GetInt(Key, (int)DifficultyLevel.Rookie);
        set { PlayerPrefs.SetInt(Key, (int)value); PlayerPrefs.Save(); }
    }

    /// <summary>True when a defeated unit only withdraws - knocked out, no death animation, no blood:
    /// a playable character on Rookie, unless the battle says otherwise (BattleManager.playerDefeat).</summary>
    public static bool DefeatIsWithdraw(Unit unit)
    {
        if (unit == null || unit.Team != UnitTeam.Player) return false;
        var bm = BattleManager.Instance;
        PlayerDefeatRule rule = bm != null ? bm.playerDefeat : PlayerDefeatRule.FollowDifficulty;
        if (rule == PlayerDefeatRule.AlwaysKnockOut) return true;
        if (rule == PlayerDefeatRule.AlwaysDie) return false;
        return Current == DifficultyLevel.Rookie;
    }
}
