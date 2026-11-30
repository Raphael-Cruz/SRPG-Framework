using UnityEngine;

[CreateAssetMenu(
    fileName = "AIPersonalityProfile",
    menuName = "AI/Personality Profile")]
public class AIPersonalityProfile : ScriptableObject
{
    [Header("Attack Scoring")]
    public float DamageWeight = 1f;
    public float KillBonus = 50f;

    [Header("Move Scoring")]
    [Tooltip("Multiplier applied when scoring a move that only sets up " +
             "a future attack rather than landing one this turn.")]
    public float MoveOpportunityDiscount = 0.5f;

    [Header("Safety Scoring")]
    [Tooltip("Penalty per enemy that could reach and attack a tile. " +
             "Higher values make the AI prioritize retreating over " +
             "repositioning for offense.")]
    public float ThreatWeight = 10f;

    [Header("Aggression")]
    [Tooltip("Flat score for any attack. Keep high so attacking beats " +
             "repositioning; lower it for cowards who prefer not to fight.")]
    public float AttackPriority = 1000f;

    [Tooltip("Flat score for a move that opens an attack next to a target.")]
    public float OpportunityMoveBonus = 500f;

    [Tooltip("Score per tile of closeness when pursuing a target " +
             "without being able to attack yet.")]
    public float PursuitWeight = 2f;

    [Tooltip("Only pursues hostile units within this many tiles. Beyond it " +
             "the unit stays put or drifts randomly (dumb/short-sighted). 0 = sees everything.")]
    public int AggroRange = 0;

    [Header("Target Selection")]
    [Tooltip("Bonus per 1% of HP the target is missing. " +
             "0 = ignores wounds, high = focus-fires the weakest.")]
    public float WoundedTargetBonus = 0f;

    [Tooltip("Flat bonus for attacking the main character (assassin/commander behaviour).")]
    public float MainCharacterBonus = 0f;

    [Header("Self Preservation")]
    [Tooltip("Below this HP% the unit gets cautious (0 = never retreats).")]
    [Range(0f, 100f)]
    public float RetreatHpPercent = 0f;

    [Tooltip("ThreatWeight multiplier applied while below the retreat HP%.")]
    public float RetreatThreatMultiplier = 3f;

    [Header("Spreading (anti single-file line)")]
    [Tooltip("Extra 'perceived distance' (in tiles) a target gets for each friendly " +
             "unit already crowding it. Makes the group spread across different " +
             "targets instead of all chasing the same one. 0 = everyone chases the nearest.")]
    public float CrowdingWeight = 2f;

    [Tooltip("A target counts as crowded by friendly units within this many tiles of it.")]
    public int CrowdingRadius = 2;

    [Tooltip("Score penalty per friendly unit adjacent to a tile when just advancing. " +
             "Keeps units from stacking up in a conga line.")]
    public float SpacingWeight = 4f;

    [Header("Teamwork")]
    [Tooltip("Score per tile of closeness to the nearest friendly unit " +
             "when moving. Makes trained troops keep formation.")]
    public float CohesionWeight = 0f;

    [Header("Support (healers)")]
    [Tooltip("ON = a healer: heals hurt friends first (HealerBrain), stays behind the front line, only hits an " +
             "enemy that is already next to it.")]
    public bool Healer = false;

    [Tooltip("A friend above this HP% is only healed if the heal would not be wasted (missing HP >= the heal).")]
    [Range(0f, 100f)]
    public float HealBelowPercent = 85f;

    [Header("Mistakes (lower = smarter)")]
    [Tooltip("Random noise (in score points) added to each action's score.")]
    public float ScoreNoise = 0f;

    [Tooltip("Chance (0-1) to ignore scoring and pick any action at random.")]
    [Range(0f, 1f)]
    public float MistakeChance = 0f;
}