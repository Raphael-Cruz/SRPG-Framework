using UnityEngine;

/// <summary>
/// One finishing move (the Execute of the Finishing Blow played as a mini cutscene): a pair of humanoid clips made to
/// be played together - the attacker's and the victim's - and where their key moments fall. Give it to a character in
/// its UnitData (Finishers). FinisherCutscene plays it.
///
/// The two clips are authored each at its own origin (Mixamo pairs): the victim stands 'Distance' metres in front of
/// the attacker's START point, facing it. On the grid a neighbour is one tile away, so the attacker first steps back
/// (Step Clip, an in-place walk backwards) to that point while the camera swings round.
/// Approach TeleportBehind: the clips are authored with the victim facing AWAY from the attacker, 'Distance' metres in
/// front of it; the attacker plays Teleport Clip on its tile, vanishes in a flash and appears behind the victim.
/// Import both clips as Humanoid, Root Transform Rotation / Y / XZ "Bake Into Pose" ON and "Based Upon: Original".
/// </summary>
public enum FinisherApproach
{
    [Tooltip("Face to face: the attacker steps back to the distance (Step Clip).")]
    StepBack,
    [Tooltip("The attacker teleports behind the victim (Teleport Clip + flash); the victim faces away.")]
    TeleportBehind,
}

[CreateAssetMenu(menuName = "SRPG/Finisher", fileName = "Finisher")]
public class FinisherData : ScriptableObject
{
    [Header("Clips (humanoid, played together)")]
    public AnimationClip attackerClip;
    [Tooltip("Optional: a second attacker clip that follows the first (a combo). From 'Clip 2 At' (seconds into the first) " +
             "it blends into this one, starting 'Clip 2 From' seconds into it; the body carries on from where the first left it. " +
             "The moments below after Clip 2 At are on the joined timeline: Clip 2 At + (seconds into clip 2 - Clip 2 From).")]
    public AnimationClip attackerClip2;
    public float clip2At = 1.2f, clip2From = 1.1f;
    [Tooltip("Seconds of the blend from the first clip into the second.")]
    public float clip2Blend = 0.2f;
    [Tooltip("Empty = the victim keeps its own animations: it stands, and dies its normal death at the killing blow.")]
    public AnimationClip victimClip;
    [Tooltip("No victim clip: at the killing blow the victim plays its Impact (hit reaction), and its death this many seconds later (0 = it dies at once).")]
    public float victimImpactSeconds = 0.35f;
    [Tooltip("In-place walk backwards for the step back before the move (root motion NOT baked). Empty = the attacker slides.")]
    public AnimationClip stepClip;
    [Tooltip("Metres the step clip covers per second (its root speed).")]
    public float stepSpeed = 1.07f;
    [Tooltip("After the move the attacker walks back home with the Step Clip (backwards, facing the victim) instead of gliding.")]
    public bool returnWalk = false;
    [Tooltip("Optional: after the move the attacker jumps back home with this in-place jump (played once) instead of " +
             "gliding; it moves across the ground only while in the air (Takeoff → Land, seconds into the clip).")]
    public AnimationClip returnJumpClip;
    public float returnJumpTakeoff = 0.48f;
    public float returnJumpLand = 1.12f;
    [Tooltip("Seconds into the jump clip where it eases back into the unit's own idle.")]
    public float returnJumpEnd = 1.6f;

    [Tooltip("The attacker eases from the end of its clip into this idle (e.g. its battle idle) and holds it until it goes home. Empty = it holds the clip's last pose.")]
    public AnimationClip endIdleClip;
    [Tooltip("Seconds of the blend into the idle; it starts this long before the clip ends.")]
    public float endIdleBlend = 0.4f;

    [Header("Approach")]
    [Tooltip("Farthest the attacker may stand from the victim (tiles) for this finisher: 1 = next to it (melee); an archer can execute from its bow range.")]
    [Min(1)] public int maxTiles = 1;
    [Tooltip("The attacker stands farther than Distance: it walks IN to its start with this clip (forward walk) instead of the Step Clip.")]
    public AnimationClip walkInClip;
    public float walkInSpeed = 1.05f;
    public FinisherApproach approach = FinisherApproach.StepBack;
    [Tooltip("TeleportBehind: played on the attacker's tile before it vanishes (in place). Empty = it just vanishes.")]
    public AnimationClip teleportClip;
    [Tooltip("Seconds after the camera has reached its shot before the teleport starts.")]
    public float teleportDelay = 0.1f;
    [Tooltip("Seconds into the Teleport Clip when the attacker vanishes (the flash).")]
    public float teleportVanishTime = 0.45f;
    [Tooltip("Seconds the attacker stays unseen before it appears behind the victim.")]
    public float teleportGap = 0.2f;
    [Tooltip("Effect where the attacker vanishes (at its feet; looping effects are stopped after Vanish Effect Seconds).")]
    public GameObject vanishEffect;
    public float vanishEffectSeconds = 0.8f;
    [Tooltip("Flash where the attacker appears.")]
    public GameObject teleportFlash;
    [Range(0.1f, 2f)] public float teleportFlashScale = 0.65f;
    public AudioClip teleportSound;

    [Header("Spacing (from the analysis of the two clips)")]
    [Tooltip("Metres from the attacker's start point to the victim (both facing each other).")]
    public float distance = 2.35f;
    [Tooltip("Where the action is centred for the camera: 0 = attacker's start point, 1 = the victim.")]
    [Range(0f, 1.5f)] public float centreAt = 0.62f;
    [Tooltip("The victim stands this far (m) to the attacker's right of its line (negative = left): a move that passes by it.")]
    public float sideOffset = 0f;
    [Tooltip("The killing blow pushes the victim back this far (m) along the attacker's line (its own death then plays from there).")]
    public float victimKnockback = 0f;
    [Tooltip("Seconds the killing blow's push takes (a long flight for a big knockback).")]
    public float victimKnockbackSeconds = 0.35f;
    [Tooltip("The victim flies back in an arc this high (m) above the straight line to where it lands (0 = it slides).")]
    public float victimFlyHeight = 0f;

    [Tooltip("A jump too high for the victims: the attacker is lowered by this much (m) at the top of its jump, easing in " +
             "and out between Air From and Air To (seconds into its clip; the feet are off the ground then).")]
    public float airDrop = 0f;
    public float airFrom = 0.6f, airTo = 1.5f;

    [Header("Moments (seconds into the clips)")]
    [Tooltip("The first blow lands (the kick): impact sound, shake, hit-stop. Negative = a single blow (no first blow).")]
    public float contactTime = 1.33f;
    [Tooltip("The first blow (Contact Time) pushes the victim back this far (m); a victim with no clip of its own also reels (its Impact).")]
    public float contactKnockback = 0f;
    [Tooltip("Blood on the first blow (Blood prefab below; 1 = the prefab as it is, 0 = none).")]
    [Range(0f, 2f)] public float contactBlood = 0f;
    [Tooltip("Optional (no Victim Clip): from the first blow on the victim plays this humanoid clip (e.g. a standing death), " +
             "starting this many seconds into it, and keeps its last pose when it is over.")]
    public AnimationClip contactVictimClip;
    public float contactVictimFrom = 0f;
    [Tooltip("The first blow throws the victim up this high (m, the top of its arc; 0 = it stays on the ground) ...")]
    public float contactLift = 0f;
    [Tooltip("... reached this many clip seconds after the blow; then it falls back the same way (the killing blow catches it in the air).")]
    public float contactLiftPeak = 0.6f;
    [Tooltip("Hit effect on the first blow (empty = none), this high above the victim's feet.")]
    public GameObject contactEffect;
    public float contactEffectHeight = 1.5f;
    [Range(0.1f, 3f)] public float contactEffectScale = 1f;
    [Tooltip("Camera exposure flash on the first blow (stops, 0 = none).")]
    [Range(0f, 4f)] public float contactExposure = 0f;
    [Tooltip("The killing blow (the dagger across the throat): the damage, the blood, the slow motion.")]
    public float killTime = 2.78f;
    [Tooltip("The body hits the ground.")]
    public float downTime = 3.18f;
    [Tooltip("Seconds after the end of the clips before the camera goes back.")]
    public float holdAfter = 0.35f;

    [Header("Hit effect on the killing blow (empty = none)")]
    public GameObject hitEffect;
    [Range(0.1f, 3f)] public float hitEffectScale = 1f;
    [Tooltip("Height (m) on the victim where the effect plays.")]
    public float hitEffectHeight = 1.1f;

    [Header("Weapon trail (empty = none)")]
    [Tooltip("A swing trail (e.g. CFXR4 Sword Trail 360 Spiral) that plays with the attacker's swing and follows its hips.")]
    public GameObject trailEffect;
    [Tooltip("Seconds into the attacker's clip when the trail starts.")]
    public float trailTime = 0.5f;
    [Tooltip("Rotation of the trail relative to the attacker's facing. The CFXR 360 trails are vertical and sweep clockwise "
           + "from the top: X 90 lays one flat sweeping clockwise seen from above (Y = where it starts, degrees from the "
           + "front); Y -90 stands it in the forward plane sweeping over the top to the front (Z = where it starts).")]
    public Vector3 trailRotation = new Vector3(-90f, 0f, 0f);
    [Tooltip("Tilts the trail round the attacker's facing (degrees, + = its right side up): a flat sweep seen from the side is only a line.")]
    public float trailTilt = 0f;
    [Tooltip("Height (m) above the attacker's feet.")]
    public float trailHeight = 1f;
    [Range(0.1f, 4f)] public float trailScale = 1.6f;
    [Tooltip("Playback speed of the trail (1 = as made).")]
    [Range(0.2f, 3f)] public float trailSpeed = 1f;
    [Tooltip("Seconds after it starts when the trail fades out (the swing's arc is over), 0 = it plays to the end. "
           + "The CFXR 360 trails draw a whole circle: a shorter swing cuts it here.")]
    public float trailCut = 0f;

    [Header("Stab arrow (an archer's finisher)")]
    [Tooltip("An arrow from the attacker's quiver (its ArrowAnimationAttackEvent template) shows in its right fist at Stab Arrow Time, " +
             "pointed at the victim; at the kill it is driven into the victim (Stab Arrow Bone) and left there.")]
    public bool stabArrow = false;
    public float stabArrowTime = 0.9f;
    [Tooltip("Where the fist holds the shaft: 0 = at the tail, 1 = at the head.")]
    [Range(0f, 1f)] public float stabArrowGrip = 0.35f;
    public HumanBodyBones stabArrowBone = HumanBodyBones.Chest;
    [Tooltip("Metres the head goes in past the bone (negative = it stops short of it).")]
    public float stabArrowDepth = 0.04f;
    [Tooltip("The arrow is never steeper than this many degrees below the horizon (a jab, not a hammer blow).")]
    [Range(0f, 90f)] public float stabArrowMaxPitch = 90f;
    [Tooltip("Shot instead of a stab: the arrow lies on the string (tail at the right fist, pointing at the bow hand) and at " +
             "Stab Arrow Release Time it flies off, reaching the victim at Kill Time.")]
    public bool stabArrowNocked = false;
    public float stabArrowReleaseTime = 2f;
    [Tooltip("Up to this many seconds before Release Time the string lets go as soon as the middle of the bow is at the " +
             "target's height (the arrow leaves the bow on the line to the target). Release Time is the latest moment.")]
    public float stabArrowReleaseWindow = 0f;
    [Tooltip("How close (m) the middle of the bow must be to the target's height.")]
    public float stabArrowLineTolerance = 0.04f;
    [Tooltip("Played when the string lets go (empty = none).")]
    public AudioClip stabArrowReleaseSound;

    [Header("Blood (empty prefab = no blood)")]
    public GameObject bloodPrefab;
    [Tooltip("Where the blood comes out of the victim.")]
    public HumanBodyBones bloodBone = HumanBodyBones.Neck;
    [Tooltip("Up from that bone (m), towards the cut.")]
    public float bloodUp = 0.04f;
    [Tooltip("How much blood: 1 = the prefab as it is, 0.3 = a little.")]
    [Range(0.05f, 2f)] public float bloodAmount = 1f;
    [Tooltip("Size (m) of the stain the spray leaves on the ground (0 = none).")]
    [Range(0f, 2f)] public float bloodGroundSize = 0.9f;
    [Tooltip("How far (m, along the ground) from the wound the spray lands.")]
    public float bloodGroundReach = 0.7f;
    [Tooltip("Seconds after the blow before the stain appears (the drops' fall).")]
    public float bloodGroundDelay = 0.35f;

    [Header("Sound")]
    public AudioClip whooshSound;
    public AudioClip contactSound;
    [Tooltip("Seconds BEFORE the first blow that its sound starts (the silence at the head of the sound).")]
    [Range(0f, 1f)] public float contactSoundLead = 0f;
    public AudioClip killSound;
    [Tooltip("Seconds BEFORE the kill moment that the kill sound plays (to match the wind-up of the blow).")]
    [Range(0f, 1f)] public float killSoundLead = 0f;
    public AudioClip downSound;
    [Tooltip("Victims with no clip of their own: the down sound starts this many seconds before the knees reach the ground " +
             "(the silence at the head of the sound), so what you hear begins as the body kneels. Down Time is then only a fallback.")]
    [Range(0f, 0.5f)] public float downSoundLead = 0.09f;
    [Range(0f, 1.5f)] public float volume = 1f;

    [Header("Camera")]
    [Tooltip("Seconds of the curved flight from the battle camera to the side shot.")]
    public float arcSeconds = 1.35f;
    public float returnSeconds = 1.1f;
    [Tooltip("Side shot: metres to the side of the action, height of the camera, height it looks at.")]
    public float shotDistance = 3.4f;
    public float shotHeight = 1.15f;
    public float lookHeight = 0.95f;
    public float shotFov = 38f;
    [Tooltip("Which side the camera films from: 0 = the side the battle camera is on, 1 = the attacker's right, -1 = its left.")]
    [Range(-1, 1)] public int shotSide = 0;
    [Tooltip("How far the shot pushes in at the killing blow (m).")]
    public float killPushIn = 0.55f;
    [Tooltip("Screen flash at the killing blow (alpha = strength).")]
    public Color killFlash = new Color(0.8f, 0.04f, 0.04f, 0.22f);
    [Tooltip("At the killing blow the exposure jumps this many stops (0 = none) and comes back.")]
    [Range(0f, 4f)] public float killExposure = 0f;
    [Tooltip("Seconds the exposure takes to come back.")]
    public float killExposureSeconds = 0.4f;
    [Range(0f, 1f)] public float killVignette = 0.75f;

    [Header("Timing")]
    [Range(0.05f, 1f)] public float killSlowMo = 0.3f;
    [Tooltip("Real seconds the slow motion lasts.")]
    public float killSlowSeconds = 0.55f;
    [Tooltip("Slow motion from the first blow to the kill (1 = none): the moves between the two read.")]
    [Range(0.05f, 1f)] public float contactSlowMo = 1f;
    [Tooltip("Clip seconds before the first blow where the slow motion starts easing in.")]
    public float contactSlowLead = 0.12f;
    [Tooltip("Real seconds of the freeze on the first blow.")]
    public float contactHitStop = 0.07f;
    [Tooltip("Real seconds of the freeze on the killing blow (0 = none).")]
    public float killHitStop = 0f;
    [Tooltip("How hard the screen shakes on the killing blow (m).")]
    public float killShake = 0.035f;

    [Header("Screen crack on the killing blow")]
    [Tooltip("The screen cracks like glass around the victim and the pieces burst away (FinisherShatter).")]
    public bool killShatter = false;
    [Tooltip("Radius of the cracked circle, as a part of the screen height.")]
    [Range(0.05f, 0.6f)] public float shatterRadius = 0.22f;
    [Range(6, 60)] public int shatterShards = 26;
    [Tooltip("Seconds the cracks hold before the pieces burst.")]
    public float shatterCrackSeconds = 0.4f;
    public AudioClip shatterSound;
    [Tooltip("Unlit material template for the pieces (build-safe shader), e.g. Shatter_Opaque.")]
    public Material shatterMaterial;

    [Header("A combo: more blows between the first and the kill")]
    [Tooltip("Each lands at its time (seconds on the move's timeline): sound, effect, push, hit-stop; it can restart the Contact Victim Clip.")]
    public FinisherHit[] extraHits;
    [Tooltip("Contact Victim Clip: its playback speed from the first blow on.")]
    public float contactVictimSpeed = 1f;
    [Tooltip("Contact Victim Clip: its playback speed from the killing blow on (e.g. 3 = it drops to the ground fast).")]
    public float killVictimClipSpeed = 1f;
    [Tooltip("More swing trails (one per swing of a combo), same settings as the Weapon trail above.")]
    public FinisherTrail[] extraTrails;
    [Tooltip("Effect on the ground at the victim's feet on the killing blow (a heavy blow down), empty = none.")]
    public GameObject killGroundEffect;
    [Range(0.1f, 4f)] public float killGroundEffectScale = 1f;
    [Tooltip("Camera shake on the first blow (0 = none, e.g. a spell).")]
    public float contactShake = 0.06f;
    [Tooltip("Optional: on the kill the victim goes from its Contact Victim Clip into this one (e.g. thrown back dead).")]
    public AnimationClip killVictimClip;
    public float killVictimFrom = 0f;
    [Tooltip("How far (m) the camera creeps along the action towards the victim over the move.")]
    public float shotDrift = 0.25f;

    [Header("The attacker walks off (its clip ends out of the shot)")]
    [Tooltip("When its clip is over it is gone from the shot; it fades in again on its tile at the end.")]
    public bool attackerLeaves = false;
    [Tooltip("Clip 2 loops from here (seconds into it) to its end while it walks off (0 = no loop): it keeps walking until it is out of the shot.")]
    public float clip2LoopFrom = 0f;
    [Tooltip("Seconds of cross-fade at each loop of clip 2 (0 = a straight jump back to Clip 2 Loop From).")]
    public float clip2LoopBlend = 0.2f;
    [Tooltip("Optional: at Clip 2 Loop From, clip 2 cuts to this walk cycle (an in-place loop) on the same step, turned to face where clip 2's body faces, instead of looping clip 2.")]
    public AnimationClip leaveWalkClip;
    [Tooltip("How fast (m/s) the transform carries an in-place walk cycle off (0 for a walk that moves on its own).")]
    public float leaveWalkSpeed = 1.2f;
    [Tooltip("Playback speed of the walk cycle (match its steps to Leave Walk Speed so the feet don't slide).")]
    public float leaveWalkPlaySpeed = 0.87f;

    [Header("A helper: another living party member drops in and finishes it")]
    public bool helperCameo = false;
    [Tooltip("It drops in from above (a hard landing), kills with its own normal attack (melee or arrow), then plays its end clip and fades away.")]
    public AnimationClip helperLandClip, helperEndClip;
    [Tooltip("When it drops in (seconds on the move's timeline).")]
    public float helperTime = 4.2f;
    [Tooltip("Its start point (m) in front of the victim; the landing carries it about a metre further in.")]
    public float helperDistance = 2.45f;
    [Tooltip("Seconds into the landing clip where its feet hit the ground (dust, thud, shake).")]
    public float helperLandImpact = 0.65f;
    public GameObject helperLandEffect;
    [Range(0.1f, 3f)] public float helperLandEffectScale = 0.8f;
    public AudioClip helperLandSound;
    [Tooltip("When it attacks (timeline seconds): its own Animator plays its normal attack; the kill lands on the clip's hit (its arrow's arrival for an archer).")]
    public float helperAttackAt = 6.2f;
    [Tooltip("Seconds after the kill it goes into its end clip; it starts fading after Fade Delay, gone after Fade Seconds.")]
    public float helperEndAfter = 1.1f;
    [Tooltip("A melee helper steps in (or back) during its wind-up so the middle of its weapon at the hit (measured from its attack clip) is this far (m) short of the victim's root.")]
    public float helperStrikeGap = 0.47f;
    public float helperFadeDelay = 0.8f, helperFadeSeconds = 1.8f;
}

[System.Serializable]
public class FinisherHit
{
    [Tooltip("Seconds on the move's timeline when the blow lands.")]
    public float time = 1f;
    [Tooltip("The blow pushes the victim back this far (m, along the attacker's line).")]
    public float knockback = 0f;
    public GameObject effect;
    public float effectHeight = 1.2f;
    [Range(0.1f, 3f)] public float effectScale = 1f;
    public AudioClip sound;
    [Range(0f, 1f)] public float soundLead = 0f;
    [Tooltip("Real seconds of the freeze on the blow (0 = none).")]
    public float hitStop = 0.07f;
    [Tooltip("How hard the screen shakes during the freeze (m).")]
    public float shake = 0.05f;
    [Range(0f, 4f)] public float exposure = 0f;
    [Tooltip("Blood on this blow (Blood prefab of the finisher; 1 = the prefab as it is, 0 = none).")]
    [Range(0f, 2f)] public float blood = 0f;
    [Tooltip("The Contact Victim Clip starts over from Contact Victim From (it is hit again).")]
    public bool restartVictimClip = true;
    [Tooltip("Its playback speed from this blow on.")]
    public float victimClipSpeed = 1f;
}

[System.Serializable]
public class FinisherTrail
{
    public GameObject effect;
    [Tooltip("Seconds on the move's timeline when it starts.")]
    public float time = 1f;
    [Tooltip("As FinisherData.trailRotation: X 90 = flat clockwise seen from above, X -90 = flat anticlockwise; Y -90 = upright in the forward plane.")]
    public Vector3 rotation = new Vector3(90f, 0f, 0f);
    public float tilt = 0f;
    public float height = 1f;
    [Tooltip("Its centre this far (m) ahead of the attacker's hips (e.g. an overhead chop arcs in front of the body).")]
    public float forward = 0f;
    [Range(0.1f, 4f)] public float scale = 1.6f;
    [Range(0.05f, 3f)] public float speed = 1f;
    public float cut = 0f;
}
