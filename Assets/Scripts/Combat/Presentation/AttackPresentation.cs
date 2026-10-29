using UnityEngine;

public enum ApproachMode
{
    None,   // the attacker stays where it is
    Run     // runs to the enemy before the attack (needs the IsRunning / IsWalking Animator bool)
}

public enum ReturnMode
{
    WalkBack,  // walks back to its spot (Animator bool IsWalkingBack; glides if missing)
    Instant,   // snaps back once the attack is over
    Stay       // stays where it ended
}

// "How an attack looks from the attacker's side" on the combat stage: which
// animation plays, whether the attacker runs to the enemy first, and how it
// comes back. The damage feel (recoil, flash, shake, sound) lives in the
// ImpactProfile this asset points to.
//
// Assign it in UnitData > Standard Attack (the unit's normal attack) or in
// AbilityData > Presentation (a skill). RANGED units never approach, whatever
// is set here: they attack from where they stand.
[CreateAssetMenu(fileName = "NewAttackPresentation", menuName = "SRPG/Combat/Attack Presentation")]
public class AttackPresentation : ScriptableObject
{
    [Header("Animation")]
    [Tooltip("Animator Trigger that starts this attack.")]
    public string attackTrigger = "Attack";

    [Tooltip("Value written to the Animator int 'AttackId' before the trigger (0 = standard attack, 1, 2... = skills). " +
             "Ignored if the controller has no AttackId parameter.")]
    public int attackId = 0;

    [Header("Approach (melee units only)")]
    public ApproachMode approach = ApproachMode.None;

    [Tooltip("Distance to stop from the enemy.")]
    public float stopDistance = 1.2f;

    [Tooltip("Running speed, world units per second.")]
    public float runSpeed = 6f;

    [Header("Return (after the attack)")]
    public ReturnMode returnMode = ReturnMode.WalkBack;

    [Tooltip("Walking-back speed, world units per second.")]
    public float walkBackSpeed = 2.5f;

    [Header("Hit feel")]
    [Tooltip("Recoil, flash, screen shake and sound of this attack. Empty = the unit's Impact Profile / the default one.")]
    public ImpactProfile impactProfile;
}
