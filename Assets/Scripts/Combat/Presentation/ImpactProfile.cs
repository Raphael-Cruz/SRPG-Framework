using UnityEngine;

// "How a hit feels": backstep, flash, screen shake and sound, in one asset.
// Create one per weapon/skill style (light, heavy, magic...) and assign it to
// the ATTACKER in UnitData > Impact Profile. Critical hits scale everything
// by Crit Multiplier.
[CreateAssetMenu(fileName = "NewImpactProfile", menuName = "SRPG/Combat/Impact Profile")]
public class ImpactProfile : ScriptableObject
{
    [Header("Attacker Approach - LEGACY: only used when the unit has NO Standard Attack (use SkillPresentation instead)")]
    [Tooltip("Distance to stop from the enemy. 0 = the attacker does NOT move (use for attacks whose animation already steps forward).")]
    public float approachStopDistance = 0f;
    [Tooltip("Running speed toward the enemy, world units per second.")]
    public float runSpeed = 6f;
    [Tooltip("Speed of the walk back to the starting spot, world units per second.")]
    public float walkBackSpeed = 2.5f;

    [Header("Timing")]
    [Tooltip("Seconds AFTER the hit frame (OnHit) before the defender reacts (hit animation, backstep, flash). 0 = at the same instant.")]
    public float defenderReactionDelay = 0f;

    [Header("Multi-hit: which hits are strong enough")]
    [Tooltip("A hit event with intensity BELOW this has no backstep (flash and shake still play).")]
    [Range(0f, 2f)] public float backstepMinIntensity = 0.6f;
    [Tooltip("A hit event with intensity BELOW this does not play the defender's Impact animation.")]
    [Range(0f, 2f)] public float hitAnimMinIntensity = 0.6f;

    [Header("Defender Reaction Animation")]
    [Tooltip("Plays the defender's 'Impact' animation (Animator trigger) at the hit.")]
    public bool playHitAnimation = true;

    [Header("Backstep (defender is pushed away from the attacker)")]
    [Tooltip("How far (world units) the defender slides back.")]
    public float backstepDistance = 0.35f;
    [Tooltip("Seconds to slide back.")]
    public float backstepTime = 0.08f;
    [Tooltip("Seconds to stay pushed back.")]
    public float holdTime = 0.1f;
    [Tooltip("Seconds to return to the original spot.")]
    public float returnTime = 0.2f;

    [Header("Camera Exposure Flash (the whole picture flashes at the hit)")]
    [Tooltip("Exposure stops at the peak (x Crit Multiplier on a crit). 0 = no exposure flash: the defender glows instead (Hit Flash below).")]
    [Range(0f, 3f)] public float exposureFlashStops = 0.9f;
    [Tooltip("Real seconds the exposure takes to come back.")]
    public float exposureFlashSeconds = 0.18f;

    [Header("Hit Flash (defender glows) - only when Exposure Flash Stops is 0")]
    public Color flashColor = new Color(1f, 0.9f, 0.6f);
    public float flashIntensity = 2.5f;
    public float flashDuration = 0.18f;

    [Header("Screen Shake (combat camera)")]
    [Tooltip("Camera offset in world units at the peak of the shake.")]
    public float shakeAmplitude = 0.12f;
    public float shakeDuration = 0.25f;
    [Tooltip("Shakes per second.")]
    public float shakeFrequency = 28f;

    [Header("Critical Hit")]
    [Tooltip("Multiplies backstep distance, flash intensity and shake amplitude on a crit.")]
    public float critMultiplier = 1.6f;

    [Header("Sound (optional)")]
    public AudioClip hitSound;
    [Range(0f, 1f)] public float hitSoundVolume = 1f;
}
