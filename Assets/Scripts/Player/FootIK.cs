using UnityEngine;

/// <summary>
/// Puts the player's feet on the real ground: on stairs each foot lands on its step (instead of floating over
/// the invisible ramp the body slides on), and on slopes and curbs the lower foot reaches down. The animation is
/// kept as it is; each foot is only moved up or down by how much the ground under it differs from the ground
/// under the body, and the hips go down when one foot has to reach lower.
///
/// Needs a Humanoid avatar and "IK Pass" on the Animator's base layer. PlayerController adds it by itself.
/// Ignores: triggers, the player himself, and stair ramps (StairsRamp) - the feet look for the steps under them.
/// </summary>
[RequireComponent(typeof(Animator))]
public class FootIK : MonoBehaviour
{
    [Tooltip("How far up / down from the body's feet level the ground is looked for (m).")]
    public float searchUp = 0.6f;
    public float searchDown = 0.6f;
    [Tooltip("The most a foot is moved up or down (m).")]
    public float maxAdjust = 0.45f;
    [Tooltip("How fast feet and hips follow the ground (higher = snappier).")]
    public float smoothing = 14f;
    [Tooltip("How much the feet tilt with the ground (0 = not at all, 1 = fully).")]
    [Range(0f, 1f)] public float tiltWithGround = 0.6f;
    [Tooltip("Steepest surface a foot stands on (degrees). Step fronts and walls are ignored.")]
    public float maxSurfaceAngle = 50f;

    Animator _anim;
    PlayerController _player;
    float _leftOffset, _rightOffset, _hips;
    float _weight;
    readonly RaycastHit[] _hits = new RaycastHit[12];

    void Awake()
    {
        _anim = GetComponent<Animator>();
        _player = GetComponent<PlayerController>();
    }

    void OnAnimatorIK(int layerIndex)
    {
        if (layerIndex != 0 || _anim == null || !_anim.isHuman) return;
        float dt = Time.deltaTime;
        float k = 1f - Mathf.Exp(-smoothing * dt);

        // only while standing on something (not jumping / falling)
        bool active = _player == null || !_player.enabled || _player.IsGrounded();
        _weight = Mathf.MoveTowards(_weight, active ? 1f : 0f, dt * 5f);

        float baseY = transform.position.y;
        Vector3 leftFoot = _anim.GetIKPosition(AvatarIKGoal.LeftFoot);
        Vector3 rightFoot = _anim.GetIKPosition(AvatarIKGoal.RightFoot);
        bool leftHit = GroundUnder(leftFoot, baseY, out float leftTarget, out Vector3 leftNormal);
        bool rightHit = GroundUnder(rightFoot, baseY, out float rightTarget, out Vector3 rightNormal);
        if (!leftHit) leftTarget = 0f;
        if (!rightHit) rightTarget = 0f;

        _leftOffset = Mathf.Lerp(_leftOffset, leftTarget * _weight, k);
        _rightOffset = Mathf.Lerp(_rightOffset, rightTarget * _weight, k);
        // the hips follow the lower foot, so the leg can reach it (a little up too, when both feet stand higher)
        float hipsTarget = Mathf.Clamp(Mathf.Min(_leftOffset, _rightOffset), -maxAdjust, 0.15f);
        _hips = Mathf.Lerp(_hips, hipsTarget, k);
        _anim.bodyPosition += Vector3.up * _hips;

        PlaceFoot(AvatarIKGoal.LeftFoot, leftFoot, _leftOffset, leftHit ? leftNormal : Vector3.up);
        PlaceFoot(AvatarIKGoal.RightFoot, rightFoot, _rightOffset, rightHit ? rightNormal : Vector3.up);
    }

    void PlaceFoot(AvatarIKGoal goal, Vector3 animated, float offset, Vector3 normal)
    {
        _anim.SetIKPositionWeight(goal, _weight);
        _anim.SetIKPosition(goal, animated + Vector3.up * offset);
        Quaternion tilt = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, normal), tiltWithGround);
        _anim.SetIKRotationWeight(goal, _weight * tiltWithGround);
        _anim.SetIKRotation(goal, tilt * _anim.GetIKRotation(goal));
    }

    // the height of the ground under a foot, compared with the ground under the body
    bool GroundUnder(Vector3 foot, float baseY, out float offset, out Vector3 normal)
    {
        offset = 0f; normal = Vector3.up;
        Vector3 origin = new Vector3(foot.x, baseY + searchUp, foot.z);
        int n = Physics.RaycastNonAlloc(origin, Vector3.down, _hits, searchUp + searchDown, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        bool found = false;
        for (int i = 0; i < n; i++)
        {
            RaycastHit h = _hits[i];
            if (h.distance >= best || h.collider.transform.IsChildOf(transform)) continue;
            if (h.collider.GetComponent<StairsRamp>() != null) continue;           // the ramp is for the body
            if (Vector3.Angle(h.normal, Vector3.up) > maxSurfaceAngle) continue;
            best = h.distance; normal = h.normal; found = true;
            offset = Mathf.Clamp(h.point.y - baseY, -maxAdjust, maxAdjust);
        }
        return found;
    }
}
