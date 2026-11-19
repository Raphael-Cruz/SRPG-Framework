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

/// <summary>Where on a unit an effect appears.</summary>
public enum VfxAnchor
{
    Feet,      // on the ground under the unit
    Body,      // the middle of the unit's body
    Head       // the top of the unit
}

/// <summary>
/// SKILL PRESENTATION - how a skill (or a unit's normal attack) LOOKS and SOUNDS, never what it does.
/// The rules (damage, range, area, statuses, terrain left behind) stay in AbilityData; this asset is only the show:
///   1. Caster  - the animation the user plays, an effect + sound when it starts;
///   2. Moving  - melee only: run to the enemy, come back (ranged units never move);
///   3. Impact  - the hit feel (ImpactProfile: recoil, flash, shake) + an effect and sound where the blow lands.
/// Later parts (projectile, area markers / rain of arrows, camera) plug in here as new sections.
///
/// Assign it in AbilityData > Presentation (a skill) or UnitData > Standard Attack (the unit's normal attack).
/// </summary>
[CreateAssetMenu(fileName = "NewSkillPresentation", menuName = "SRPG/Combat/Skill Presentation")]
public class SkillPresentation : ScriptableObject
{
    // ------------------------------------------------------------------ 1. caster
    [Header("1. Caster - animation")]
    [Tooltip("Animator Trigger that starts the skill's animation.")]
    public string attackTrigger = "Attack";

    [Tooltip("Value written to the Animator int 'AttackId' before the trigger (0 = standard attack, 1, 2... = skills). " +
             "Ignored if the controller has no AttackId parameter. In the Animator, EVERY attack transition needs BOTH " +
             "conditions: the trigger (e.g. Attack) AND 'AttackId Equals n' (the standard attack: Equals 0) - with only " +
             "one of them the standard attack plays first and the skill repeats.")]
    public int attackId = 0;

    [Header("1. Caster - effect when the skill starts (optional)")]
    [Tooltip("Particle / effect prefab played on the user when the animation starts (e.g. a glow on the bow).")]
    public GameObject castVfx;
    public VfxAnchor castVfxAnchor = VfxAnchor.Body;
    [Min(0.01f)] public float castVfxScale = 1f;
    public AudioClip castSound;
    [Range(0f, 1f)] public float castSoundVolume = 1f;

    [Header("1. Caster - aim at the projectile's angle (optional, humanoids)")]
    [Tooltip("Bend the spine (Spine 1/2/3) up or down so the upper body points where the projectile goes, from this " +
             "frame of the animation (-1 = off). E.g. Death from Above: from frame 20 she aims into the sky.")]
    public int aimPitchFromFrame = -1;
    [Tooltip("Frame after which the bend eases back out (after the release).")]
    public int aimPitchUntilFrame = 96;
    [Tooltip("Frames to ease in / out.")]
    [Min(1)] public int aimPitchBlendFrames = 6;
    [Tooltip("Degrees added to the computed angle (+ = higher).")]
    public float aimPitchExtraDegrees = 0f;

    [Header("1. Caster - charge effect on the user (optional)")]
    [Tooltip("The charge-and-release effect (e.g. a URP 'Charge slash'). It is spawned on 'Charge Bone' and follows it. " +
             "Its charge part repeats until the projectile leaves (FireArrow), then its release part fires pointing where " +
             "the projectile goes. Empty = use 'Charge Object Name' (a child of the user's prefab) instead.")]
    public GameObject chargePrefab;
    [Tooltip("The body part the effect sits on (Root = the unit's feet).")]
    public BodyPoint chargeBone = BodyPoint.RightHand;
    [Tooltip("Offset from that bone in metres, in the character's space (x right, y up, z forward).")]
    public Vector3 chargeOffset = Vector3.zero;
    [Tooltip("Size in the world (1 = the prefab's own size, whatever the bone's scale).")]
    [Min(0.01f)] public float chargeScale = 1f;
    [Tooltip("Without a Charge Prefab: name of a child object of the user's prefab (kept OFF), e.g. 'Charge slash blue'.")]
    public string chargeObjectName = "";
    [Tooltip("Frame of the animation where the charge starts.")]
    public int chargeFromFrame = 60;
    [Tooltip("Second of the effect's OWN timeline where its release happens (Hovl 'Charge slash': 0.5). Parts that emit " +
             "before it are the charge (they repeat); parts that emit at it are the release.")]
    [Min(0.01f)] public float chargeReleaseTime = 0.5f;

    // ------------------------------------------------------------------ 2. moving
    [Header("2. Approach (melee units only)")]
    public ApproachMode approach = ApproachMode.None;

    [Tooltip("Distance to stop from the enemy.")]
    public float stopDistance = 1.2f;

    [Tooltip("Running speed, world units per second.")]
    public float runSpeed = 6f;

    [Header("2. Spacing before the attack (grid, melee)")]
    [Tooltip("Distance from the enemy (centre to centre, metres) the user steps to BEFORE the animation starts, for " +
             "clips that lunge forward on their own (e.g. Gunnar's Sneak Attack steps ~1 m): closer than this, it walks " +
             "BACK (WalkingBack animation, facing the enemy); after the attack it steps back onto its tile. " +
             "Neighbouring tiles are 1.4 m apart. 0 = off (attacks from where it stands).")]
    [Min(0f)] public float strikeDistance = 0f;

    [Tooltip("Speed of the step back before the attack, metres per second.")]
    [Min(0.1f)] public float strikeStepBackSpeed = 1.2f;

    [Tooltip("Speed of the step back onto the tile after the attack (move animation), metres per second.")]
    [Min(0.1f)] public float strikeReturnSpeed = 2.5f;

    [Header("2. Return (after the attack)")]
    public ReturnMode returnMode = ReturnMode.WalkBack;

    [Tooltip("Walking-back speed, world units per second.")]
    public float walkBackSpeed = 2.5f;

    // ------------------------------------------------------------------ 3. impact
    [Header("3. Impact - hit feel")]
    [Tooltip("Recoil, flash, screen shake of this attack. Empty = the unit's Impact Profile / the default one.")]
    public ImpactProfile impactProfile;

    [Header("3. Impact - effect where the blow lands (optional)")]
    [Tooltip("Particle / effect prefab played on the target at EACH hit (e.g. an explosion when the arrow strikes).")]
    public GameObject hitVfx;
    public VfxAnchor hitVfxAnchor = VfxAnchor.Body;
    [Min(0.01f)] public float hitVfxScale = 1f;
    [Tooltip("Also play the hit effect when the attack misses (e.g. the arrow exploding on the ground).")]
    public bool hitVfxOnMiss = false;

    [Header("3. Impact - sound (optional)")]
    [Tooltip("Played together at each hit, INSTEAD of the unit's own hit sounds. Empty = the unit's / damage type's sounds.")]
    public AudioClip[] hitSounds;
    [Range(0f, 1f)] public float hitSoundVolume = 1f;

    // ------------------------------------------------------------------ 4. projectile
    [Header("4. Projectile (optional)")]
    [Tooltip("What flies to the target (a flame arrow, a fireball...). Archers shoot it INSTEAD of their normal arrow, " +
             "at their FireArrow event; other units launch it after 'Launch Delay'. The hit lands when it arrives; on a " +
             "miss it flies past the target. Empty = no projectile (archers keep their own arrow).")]
    public GameObject projectile;
    [Tooltip("The projectile model's axis that points out of its tip / front.")]
    public Vector3 projectileTipAxis = Vector3.forward;
    [Min(0.01f)] public float projectileScale = 1f;
    [Tooltip("Flight speed, world units per second.")]
    [Min(1f)] public float projectileSpeed = 20f;
    [Tooltip("Height of the curve as a fraction of the distance (0 = straight, 0.15 = a lob).")]
    [Range(0f, 1f)] public float projectileArc = 0.05f;
    [Tooltip("Units WITHOUT a FireArrow event: seconds after the animation starts when the projectile leaves.")]
    [Min(0f)] public float projectileLaunchDelay = 0.4f;
    [Tooltip("Units WITHOUT a FireArrow event: where on the user it leaves from.")]
    public VfxAnchor projectileLaunchAnchor = VfxAnchor.Body;

    // ------------------------------------------------------------------ 5. area
    [Header("5. Area skills - when it strikes")]
    [Tooltip("Archers: the strike starts when they release (FireArrow event). Others: seconds after the animation starts.")]
    [Min(0f)] public float areaStrikeDelay = 0.8f;

    [Header("5. Area skills - marker on the ground (optional)")]
    [Tooltip("Effect placed at the centre of the area for the strike (e.g. a glowing circle). Scaled to the area's size.")]
    public GameObject areaMarkerVfx;
    [Tooltip("Marker size per tile of radius (1 = one tile wider per radius step).")]
    [Min(0.01f)] public float areaMarkerScale = 1f;

    [Header("5. Area skills - rain (optional)")]
    [Tooltip("What falls on the area (arrows, rocks, fireballs). Empty = no rain, only the marker / hit effects.")]
    public GameObject areaRainProjectile;
    [Tooltip("How many fall over the whole area.")]
    [Min(1)] public int areaRainCount = 12;
    [Tooltip("Seconds over which they fall (spread out).")]
    [Min(0f)] public float areaRainDuration = 0.8f;
    [Tooltip("Height they fall from.")]
    [Min(1f)] public float areaRainHeight = 9f;
    [Min(1f)] public float areaRainSpeed = 22f;
    [Min(0.01f)] public float areaRainScale = 1f;
    [Tooltip("How many of them strike the targets inside (at least one per target). Each target rolls its hit ONCE, " +
             "however many arrows fall on it; the rest fall on the ground.")]
    [Min(1)] public int areaRainOnTargets = 2;
    [Tooltip("They come down leaning from the user's side (0 = straight down, 0.5 = quite slanted).")]
    [Range(0f, 1f)] public float areaRainLean = 0.35f;
    [Tooltip("Random spread of each one's speed and height (0.15 = +-15%), so the rain is not in step.")]
    [Range(0f, 0.5f)] public float areaRainJitter = 0.15f;
    [Tooltip("Seconds they stay stuck in the ground / in the bodies (0 = they vanish on landing).")]
    [Min(0f)] public float areaRainStickSeconds = 8f;
    [Tooltip("How deep the tip goes in (metres).")]
    [Min(0f)] public float areaRainEmbed = 0.3f;
    [Tooltip("Effect played where each one lands on the ground (not on units: they get the Impact effect).")]
    public GameObject areaRainLandVfx;
    [Min(0.01f)] public float areaRainLandVfxScale = 1f;

    // ------------------------------------------------------------------ helpers

    /// <summary>A point on a unit for an effect.</summary>
    public static Vector3 AnchorPoint(Transform unit, VfxAnchor anchor)
    {
        if (unit == null) return Vector3.zero;
        Vector3 feet = unit.position;
        if (anchor == VfxAnchor.Feet) return feet;

        // the unit's height from its meshes (bodies lie down, scale differs between models)
        bool any = false; Bounds b = default;
        foreach (Renderer r in unit.GetComponentsInChildren<Renderer>())
        {
            if (!(r is SkinnedMeshRenderer || r is MeshRenderer) || !r.enabled) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        float top = any ? b.max.y : feet.y + 1.8f;
        float h = Mathf.Max(0.5f, top - feet.y);
        return feet + Vector3.up * (anchor == VfxAnchor.Head ? h : h * 0.55f);
    }

    /// <summary>Plays an effect prefab once at a point and removes it when its particles are done (max 8 s).</summary>
    public static GameObject PlayVfx(GameObject prefab, Vector3 at, Quaternion rotation, float scale = 1f)
    {
        if (prefab == null) return null;
        GameObject fx = Object.Instantiate(prefab, at, rotation);
        fx.transform.localScale = prefab.transform.localScale * scale;

        float life = 0.5f;
        foreach (ParticleSystem ps in fx.GetComponentsInChildren<ParticleSystem>())
        {
            ParticleSystem.MainModule main = ps.main;
            main.loop = false;                                        // one-shot, whatever the prefab says
            life = Mathf.Max(life, main.duration + main.startLifetime.constantMax + main.startDelay.constantMax);
            ps.Play(true);
        }
        Object.Destroy(fx, Mathf.Min(life + 0.2f, 8f));
        return fx;
    }
}
