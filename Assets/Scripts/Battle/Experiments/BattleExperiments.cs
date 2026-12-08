using UnityEngine;

/// <summary>
/// Switches for the EXPERIMENTAL battle rules (2026-12-08), so each one can be tried and turned off without code:
/// Resources/Battle/BattleExperiments.asset. No asset = every experiment uses the defaults below.
///   Fog of Intent  - a battle map with a BattleFog component (or 'Force Fog' here): the enemy order is shuffled every
///                    round, their cards in the turn roulette are hidden until they act, hovering them shows no range.
///   Finishing Blow - a player's hit leaves an enemy at critical HP: it kneels, and the attacker gets one bonus action
///                    that can only be the Execute (a sure, lethal strike on a kneeling enemy).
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

    [Header("Finishing Blow")]
    public bool finishingBlow = true;
    [Range(0.05f, 0.5f)] public float criticalHpFraction = 0.2f;
    [Tooltip("Metres the kneeling body sinks (when its Animator has no kneel state).")]
    public float kneelSink = 0.22f;
    [Tooltip("Degrees it bends forward.")]
    public float kneelTilt = 14f;
    [Tooltip("Humanoid clip the kneeling enemy plays (Animation/Animations/Injured Idle). Empty = its Animator's kneel state, else the slump above.")]
    public AnimationClip injuredIdle;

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
