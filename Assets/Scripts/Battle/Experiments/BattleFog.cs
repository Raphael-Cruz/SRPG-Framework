using UnityEngine;

/// <summary>
/// Put on a battle map that is covered in fog: turns on Fog of Intent there (see BattleExperiments).
/// Untick it (or the experiment) to play the map normally.
/// </summary>
public class BattleFog : MonoBehaviour
{
    static int _active;

    void OnEnable() { _active++; }
    void OnDisable() { _active = Mathf.Max(0, _active - 1); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _active = 0; _revealed.Clear(); }

    static readonly System.Collections.Generic.HashSet<Unit> _revealed = new System.Collections.Generic.HashSet<Unit>();
    /// <summary>A new round: every enemy is a mystery again (InitiativeOrderSystem.GenerateOrder).</summary>
    public static void NewRound() => _revealed.Clear();
    /// <summary>Its turn has come: from now on this round it shows (TurnManager.StartUnitTurn).</summary>
    public static void Reveal(Unit u) { if (u != null) _revealed.Add(u); }

    /// <summary>Shuffles the enemy phase's order (Fisher-Yates) when Fog of Intent is on.</summary>
    public static void ShuffleIfFoggy(System.Collections.Generic.List<Unit> enemies)
    {
        if (!IntentHidden || enemies == null) return;
        for (int i = enemies.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (enemies[i], enemies[j]) = (enemies[j], enemies[i]);
        }
    }

    /// <summary>Fog of Intent is on in the battle now.</summary>
    public static bool IntentHidden
    {
        get
        {
            var x = BattleExperiments.Get();
            return x.fogOfIntent && BattleManager.Instance != null && (_active > 0 || x.forceFog);
        }
    }

    /// <summary>This unit's intent is hidden (an enemy that has not acted yet this round, in fog).</summary>
    public static bool Hides(Unit u)
    {
        if (u == null || u.Team != UnitTeam.Enemy || !IntentHidden) return false;
        return !_revealed.Contains(u);
    }
}
