using UnityEngine;

/// <summary>
/// One finishing move (the Execute of the Finishing Blow played as a mini cutscene): a pair of humanoid clips made to
/// be played together - the attacker's and the victim's - and where their key moments fall. Give it to a character in
/// its UnitData (Finishers). FinisherCutscene plays it.
///
/// The two clips are authored each at its own origin (Mixamo pairs): the victim stands 'Distance' metres in front of
/// the attacker's START point, facing it. On the grid a neighbour is one tile away, so the attacker first steps back
/// (Step Clip, an in-place walk backwards) to that point while the camera swings round.
/// Import both clips as Humanoid, Root Transform Rotation / Y / XZ "Bake Into Pose" ON and "Based Upon: Original".
/// </summary>
[CreateAssetMenu(menuName = "SRPG/Finisher", fileName = "Finisher")]
public class FinisherData : ScriptableObject
{
    [Header("Clips (humanoid, played together)")]
    public AnimationClip attackerClip;
    public AnimationClip victimClip;
    [Tooltip("In-place walk backwards for the step back before the move (root motion NOT baked). Empty = the attacker slides.")]
    public AnimationClip stepClip;
    [Tooltip("Metres the step clip covers per second (its root speed).")]
    public float stepSpeed = 1.07f;

    [Header("Spacing (from the analysis of the two clips)")]
    [Tooltip("Metres from the attacker's start point to the victim (both facing each other).")]
    public float distance = 2.35f;

    [Header("Moments (seconds into the clips)")]
    [Tooltip("The first blow lands (the kick): impact sound, shake, hit-stop.")]
    public float contactTime = 1.33f;
    [Tooltip("The killing blow (the dagger across the throat): the damage, the blood, the slow motion.")]
    public float killTime = 2.78f;
    [Tooltip("The body hits the ground.")]
    public float downTime = 3.18f;
    [Tooltip("Seconds after the end of the clips before the camera goes back.")]
    public float holdAfter = 0.35f;

    [Header("Blood")]
    public GameObject bloodPrefab;
    [Tooltip("Where the blood comes out of the victim.")]
    public HumanBodyBones bloodBone = HumanBodyBones.Neck;
    [Tooltip("Up from that bone (m), towards the cut.")]
    public float bloodUp = 0.04f;

    [Header("Sound")]
    public AudioClip whooshSound;
    public AudioClip contactSound;
    public AudioClip killSound;
    public AudioClip downSound;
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
    [Tooltip("How far the shot pushes in at the killing blow (m).")]
    public float killPushIn = 0.55f;

    [Header("Timing")]
    [Range(0.05f, 1f)] public float killSlowMo = 0.3f;
    [Tooltip("Real seconds the slow motion lasts.")]
    public float killSlowSeconds = 0.55f;
    [Tooltip("Real seconds of the freeze on the first blow.")]
    public float contactHitStop = 0.07f;
}
