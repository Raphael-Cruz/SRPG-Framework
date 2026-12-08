using UnityEngine;

/// <summary>
/// Settings of the Finishing Blow (FinishingBlow): Resources/Battle/FinishingBlowSettings.asset.
/// No asset = the defaults below.
/// </summary>
[CreateAssetMenu(menuName = "SRPG/Finishing Blow Settings", fileName = "FinishingBlowSettings")]
public class FinishingBlowSettings : ScriptableObject
{
    public const string Resource = "Battle/FinishingBlowSettings";

    [Tooltip("Off = enemies never kneel and there is no Execute.")]
    public bool enabled = true;
    [Tooltip("A player's hit that leaves an enemy at or below this fraction of its max HP drops it to its knees.")]
    [Range(0.05f, 0.5f)] public float criticalHpFraction = 0.2f;

    [Header("Kneeling")]
    [Tooltip("Humanoid clip the kneeling enemy plays (Animation/Animations/Injured Idle). Empty = its Animator's kneel state, else the slump below.")]
    public AnimationClip injuredIdle;
    [Tooltip("Metres the kneeling body sinks (when there is no clip and its Animator has no kneel state).")]
    public float kneelSink = 0.22f;
    [Tooltip("Degrees it bends forward.")]
    public float kneelTilt = 14f;

    static FinishingBlowSettings _cached;
    public static FinishingBlowSettings Get()
    {
        if (_cached == null) _cached = Resources.Load<FinishingBlowSettings>(Resource);
        if (_cached == null) _cached = CreateInstance<FinishingBlowSettings>();
        return _cached;
    }
}
