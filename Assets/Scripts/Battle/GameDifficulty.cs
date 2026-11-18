using UnityEngine;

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

    /// <summary>True when a defeated unit of this team only fades out (no death animation, no blood):
    /// playable characters on Rookie, or in a battle that says so (BattleManager.playersOnlyWithdraw).</summary>
    public static bool DefeatIsWithdraw(Unit unit)
    {
        if (unit == null || unit.Team != UnitTeam.Player) return false;
        if (Current == DifficultyLevel.Rookie) return true;
        var bm = BattleManager.Instance;
        return bm != null && bm.playersOnlyWithdraw;
    }
}
