using UnityEngine;

/// <summary>
/// Switches for the EXPERIMENTAL battle rules (2026-12-08), so each one can be tried and turned off without code:
/// Resources/Battle/BattleExperiments.asset. No asset = every experiment uses the defaults below.
///   Fog of Intent  - a battle map with a BattleFog component (or 'Force Fog' here): the enemy order is shuffled every
///                    round, their cards in the turn roulette are hidden until they act, hovering them shows no range.
///   Morale         - the enemy leader falls: the rest lose heart (accuracy and defence down); half of their side down:
///                    they waver (accuracy down).
///   Crit Cut-In    - a critical hit by a unit with a 'Crit Portrait': the page tears, a comic panel with that portrait
///                    and "CRITICAL!" ("CRÍTICO!") slam in, then the blow lands.
/// </summary>
[CreateAssetMenu(menuName = "SRPG/Battle Experiments", fileName = "BattleExperiments")]
public class BattleExperiments : ScriptableObject
{
    [Header("Fog of Intent")]
    public bool fogOfIntent = true;
    [Tooltip("Treat every battle as foggy (for testing).")]
    public bool forceFog = false;

    [Header("Morale")]
    public bool morale = true;
    [Tooltip("Leader falls: accuracy down (points) and defence down (points) for this many turns.")]
    public int leaderAccDown = 20, leaderDefDown = 3, leaderTurns = 3;
    [Tooltip("Half of their side down: accuracy down for this many turns.")]
    public int waverAccDown = 10, waverTurns = 2;

    [Header("Crit Cut-In (comic panel)")]
    public bool critCutIn = true;
    [Tooltip("Seconds the panel stays fully open.")]
    public float cutInHold = 0.85f;

    static BattleExperiments _cached;
    public static BattleExperiments Get()
    {
        if (_cached == null) _cached = Resources.Load<BattleExperiments>("Battle/BattleExperiments");
        if (_cached == null) _cached = CreateInstance<BattleExperiments>();
        return _cached;
    }
}
