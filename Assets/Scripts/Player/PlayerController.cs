using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The player's movement in the exploration scenes: simple and precise. Walks where the stick / keys point
/// (relative to the camera), stops the moment the input is released, turns quickly, and sprints while the
/// sprint button is held (Shift, L3 or RT). The body is moved by physics, not by the animation (no root motion),
/// so he never slides on after a stop; the run animation is played at the speed of the body so the feet match.
///
/// Works with: RoadBounds, SlideWall, StairsRamp (stairs), camera zones (the walking direction is kept
/// across camera cuts while the key is held), dialogues and windows (UIFocus switches this component off).
/// Animator parameters used: Speed (1 = run), MoveAnimSpeed (play speed of the run), Grounded, H, V.
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public class PlayerController : MonoBehaviour
{
    [Tooltip("The exploration camera (its forward decides what 'up' on the stick means).")]
    public Transform playerCamera;

    [Header("Speed (m/s)")]
    public float runSpeed = 4.6f;
    public float sprintSpeed = 6.8f;
    [Tooltip("How fast he gets to full speed (m/s per second). 14 = about a third of a second, like a person.")]
    public float acceleration = 14f;
    [Tooltip("How fast he stops (m/s per second). High = stops on the spot.")]
    public float deceleration = 32f;
    [Tooltip("How fast the WALKING direction turns (degrees per second): he runs in a curve instead of snapping sideways.")]
    public float moveTurnSpeed = 600f;
    [Tooltip("How fast the BODY turns to face the walking direction (degrees per second).")]
    public float turnSpeed = 720f;
    [Tooltip("Speed on stairs, compared with the normal speed (a person slows down on steps).")]
    [Range(0.4f, 1f)] public float stairsSpeedFactor = 0.75f;

    [Header("Animation")]
    [Tooltip("The body speed at which the run animation's feet match the ground, played at normal speed.")]
    public float animationRunSpeed = 4.6f;
    [Tooltip("The body speed at which the walk animation's feet match the ground (the blend walk -> run starts here).")]
    public float animationWalkSpeed = 1.5f;
    [Tooltip("Smoothing of the animation speed (seconds): the walk/run blend follows the body softly.")]
    public float animationDamping = 0.06f;

    [Header("Camera cuts")]
    [Tooltip("When the camera cuts to a new view while a key is held, keep walking the same way until the key is released or turned.")]
    public bool keepDirectionOnCameraChange = true;
    [Tooltip("How much (degrees) the input must turn for the new camera to take over without releasing the key.")]
    public float releaseAngle = 40f;

    [Header("Ground")]
    [Tooltip("Steepest slope he walks up (degrees).")]
    public float maxSlope = 50f;
    [Tooltip("Highest step / curb / bump he walks onto without stopping (m).")]
    public float stepHeight = 0.35f;

    static readonly int SpeedHash = Animator.StringToHash("Speed");
    static readonly int AnimSpeedHash = Animator.StringToHash("MoveAnimSpeed");
    static readonly int GroundedHash = Animator.StringToHash("Grounded");
    static readonly int HHash = Animator.StringToHash("H");
    static readonly int VHash = Animator.StringToHash("V");

    Rigidbody _body;
    Animator _anim;
    CapsuleCollider _capsule;
    ThirdPersonOrbitCamBasic _camScript;
    bool _hasAnimSpeed;

    Vector2 _input;
    bool _sprint;
    Vector3 _velocity;            // horizontal velocity we drive
    Vector3 _moveDir;             // where the body is going (turns towards the input at Move Turn Speed)
    float _speed;                 // how fast (m/s)
    Vector3 _lastDirection;
    bool _grounded = true;
    bool _onStairs;
    Vector3 _groundNormal = Vector3.up;
    float _lastGroundedTime;

    // walking direction kept across camera cuts
    int _lastViewId = -1;
    Vector3 _lastForward = Vector3.forward;
    bool _directionFrozen;
    Vector3 _frozenForward;
    Vector2 _frozenInput;

    public Rigidbody GetRigidBody => _body;
    public Animator GetAnim => _anim;
    public ThirdPersonOrbitCamBasic GetCamScript => _camScript;
    public float GetH => _input.x;
    public float GetV => _input.y;
    public bool IsMoving() => _input.sqrMagnitude > 0.0001f;
    public bool IsSprinting() => _sprint && IsMoving();
    public bool IsGrounded() => _grounded;
    /// <summary>The current horizontal speed (m/s).</summary>
    public float Speed => _velocity.magnitude;
    public Vector3 GetLastDirection() => _lastDirection;

    /// <summary>Faces this direction now (used when talking to an NPC, at doors, after a cutscene...).</summary>
    public void SetLastDirection(Vector3 direction)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return;
        _lastDirection = direction.normalized;
    }

    void Awake()
    {
        _body = GetComponent<Rigidbody>();
        _anim = GetComponent<Animator>();
        _capsule = GetComponent<CapsuleCollider>();
        if (playerCamera != null) _camScript = playerCamera.GetComponent<ThirdPersonOrbitCamBasic>();
        if (_anim != null)
        {
            _anim.applyRootMotion = false;      // the body is moved here, not by the animation
            foreach (var p in _anim.parameters) if (p.nameHash == AnimSpeedHash) _hasAnimSpeed = true;
        }
        _body.useGravity = true;
        _body.constraints = RigidbodyConstraints.FreezeRotation;
        _body.interpolation = RigidbodyInterpolation.Interpolate;
        // no friction: friction made him stick to walls and slopes; speed and stopping are handled here
        var mat = new PhysicsMaterial("PlayerNoFriction") { dynamicFriction = 0f, staticFriction = 0f, frictionCombine = PhysicsMaterialCombine.Minimum, bounciness = 0f, bounceCombine = PhysicsMaterialCombine.Minimum };
        _capsule.sharedMaterial = mat;
        _lastDirection = transform.forward;
        _moveDir = transform.forward;
        // feet that step on the real ground (stairs, curbs, slopes)
        if (_anim != null && _anim.isHuman && GetComponent<FootIK>() == null) gameObject.AddComponent<FootIK>();
    }

    void OnDisable()
    {
        // switched off by a window / dialogue / cutscene: stand still
        _input = Vector2.zero; _velocity = Vector3.zero; _speed = 0f;
        if (_body != null && !_body.isKinematic) _body.linearVelocity = new Vector3(0f, Mathf.Min(0f, _body.linearVelocity.y), 0f);
        if (_anim != null) { _anim.SetFloat(SpeedHash, 0f); _anim.SetFloat(HHash, 0f); _anim.SetFloat(VHash, 0f); }
    }

    void Update()
    {
        Vector2 move = InputManager.Instance != null ? InputManager.Instance.MoveInput : Vector2.zero;
        if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive) move = Vector2.zero;
        _input = Vector2.ClampMagnitude(move, 1f);
        _sprint = (Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed)
               || (Gamepad.current != null && (Gamepad.current.leftStickButton.isPressed || Gamepad.current.rightTrigger.isPressed));

        if (_anim == null) return;
        float speed = _velocity.magnitude;
        float normalized = speed / Mathf.Max(0.01f, runSpeed);
        // smoothed while moving (soft walk/run blend); straight to 0 when he stops, so the idle starts at once
        if (speed < 0.05f) _anim.SetFloat(SpeedHash, 0f);
        else _anim.SetFloat(SpeedHash, normalized, animationDamping, Time.deltaTime);
        if (_hasAnimSpeed)
        {
            // the walk/run blend matches the feet in between; below the walk and above the run the play speed does
            float play = 1f;
            if (speed >= animationRunSpeed) play = Mathf.Min(1.5f, speed / Mathf.Max(0.01f, animationRunSpeed));
            else if (speed > 0.05f && speed < animationWalkSpeed) play = Mathf.Clamp(speed / Mathf.Max(0.01f, animationWalkSpeed), 0.5f, 1f);
            _anim.SetFloat(AnimSpeedHash, play);
        }
        _anim.SetFloat(HHash, _input.x);
        _anim.SetFloat(VHash, _input.y);
        // a short grace so a bump in the ground does not count as falling
        _anim.SetBool(GroundedHash, _grounded || Time.time - _lastGroundedTime < 0.3f);
    }

    void FixedUpdate()
    {
        if (_body.isKinematic) return;
        float dt = Time.fixedDeltaTime;
        CheckGround();

        // where the input points, relative to the camera
        Vector3 want = Vector3.zero;
        if (IsMoving())
        {
            Vector3 forward = playerCamera != null ? playerCamera.forward : Vector3.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
            forward = ApplyDirectionHold(forward, _input);
            Vector3 right = new Vector3(forward.z, 0f, -forward.x);
            want = (forward * _input.y + right * _input.x);
            float amount = Mathf.Clamp01(want.magnitude);
            if (want.sqrMagnitude > 0.0001f) want = want.normalized * amount * (_sprint ? sprintSpeed : runSpeed);
        }
        else ApplyDirectionHold(_lastForward, Vector2.zero);

        // the direction turns in a curve (no sideways snap); from standing he just sets off the new way
        float wantSpeed = want.magnitude;
        if (_onStairs) wantSpeed *= stairsSpeedFactor;
        if (wantSpeed > 0.0001f)
        {
            Vector3 wantDir = want / want.magnitude;
            if (_speed < 0.6f || _moveDir.sqrMagnitude < 0.0001f) _moveDir = wantDir;
            else
            {
                float angle = Vector3.Angle(_moveDir, wantDir);
                // a sharp turn slows him down first, like a person turning on the spot
                if (angle > 100f) wantSpeed *= 0.35f;
                _moveDir = Vector3.RotateTowards(_moveDir, wantDir, moveTurnSpeed * Mathf.Deg2Rad * dt, 0f).normalized;
            }
        }
        float rate = wantSpeed > _speed ? acceleration : deceleration;
        _speed = Mathf.MoveTowards(_speed, wantSpeed, rate * dt);
        _velocity = _moveDir * _speed;

        // face the walking direction
        if (_speed > 0.05f) _lastDirection = _moveDir;
        if (_lastDirection.sqrMagnitude > 0.0001f)
        {
            Quaternion target = Quaternion.LookRotation(_lastDirection);
            _body.MoveRotation(Quaternion.RotateTowards(_body.rotation, target, turnSpeed * dt));
        }

        // move: on the ground along its slope (no take-off at slope ends), in the air keep falling
        // (on the ground there is no gravity: with no friction he would slide down slopes while standing)
        Vector3 v = _body.linearVelocity;
        _body.useGravity = !_grounded;
        if (_grounded)
        {
            if (_velocity.sqrMagnitude > 0.0001f)
            {
                Vector3 along = Vector3.ProjectOnPlane(_velocity, _groundNormal).normalized * _velocity.magnitude;
                v = along - _groundNormal * 0.6f;    // pressed to the ground over small bumps
                // a low step / curb / bump in front: climb onto it instead of stopping against it
                if (StepAhead(_velocity.normalized, out float rise)) v.y = Mathf.Max(v.y, Mathf.Clamp(rise * 12f, 1.5f, 4f));
            }
            else v = Vector3.zero;
        }
        else
        {
            v.x = _velocity.x; v.z = _velocity.z;
        }
        _body.linearVelocity = v;
    }

    // something too steep right in front of the feet, with walkable ground at most Step Height above them
    bool StepAhead(Vector3 dir, out float rise)
    {
        rise = 0f;
        float radius = _capsule.radius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.z);
        Vector3 feet = _body.position;
        if (!Physics.Raycast(feet + Vector3.up * 0.06f, dir, out RaycastHit wall, radius + 0.2f, ~0, QueryTriggerInteraction.Ignore)) return false;
        if (wall.collider.transform.IsChildOf(transform) || IsFeetOnly(wall.collider) || Vector3.Angle(wall.normal, Vector3.up) <= maxSlope) return false;
        Vector3 above = feet + dir * (radius + 0.25f) + Vector3.up * (stepHeight + 0.05f);
        if (!Physics.Raycast(above, Vector3.down, out RaycastHit top, stepHeight + 0.1f, ~0, QueryTriggerInteraction.Ignore)) return false;
        if (top.collider.transform.IsChildOf(transform) || IsFeetOnly(top.collider) || Vector3.Angle(top.normal, Vector3.up) > maxSlope) return false;
        rise = top.point.y - feet.y;
        return rise > 0.02f && rise <= stepHeight;
    }

    void CheckGround()
    {
        float scale = transform.lossyScale.y;
        float radius = _capsule.radius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.z) * 0.9f;
        Vector3 origin = _body.position + Vector3.up * (radius + 0.25f);
        _grounded = false; _groundNormal = Vector3.up; _onStairs = false;
        float best = float.MaxValue;
        // the NEAREST walkable surface below (e.g. a stairs ramp over the terrain), not just any
        foreach (RaycastHit hit in Physics.SphereCastAll(origin, radius, Vector3.down, 0.45f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.transform.IsChildOf(transform) || hit.distance <= 0f || hit.distance >= best) continue;
            if (IsFeetOnly(hit.collider)) continue;
            if (Vector3.Angle(hit.normal, Vector3.up) > maxSlope) continue;
            best = hit.distance;
            _grounded = true;
            _groundNormal = hit.normal;
            _onStairs = hit.collider.GetComponent<StairsRamp>() != null;
        }
        if (_grounded) _lastGroundedTime = Time.time;
    }

    /// <summary>A surface only the feet use (the real steps of a staircase): the body does not touch it.</summary>
    public bool IsFeetOnly(Collider c) => (c.excludeLayers.value & (1 << gameObject.layer)) != 0;

    // after a camera cut while a key is held, keep the previous walking direction until it is released or turned
    Vector3 ApplyDirectionHold(Vector3 forward, Vector2 input)
    {
        if (keepDirectionOnCameraChange && _camScript != null)
        {
            if (_lastViewId < 0) _lastViewId = _camScript.ViewChangeId;
            if (_camScript.ViewChangeId != _lastViewId)
            {
                _lastViewId = _camScript.ViewChangeId;
                if (input.magnitude > 0.2f) { _directionFrozen = true; _frozenForward = _lastForward; _frozenInput = input; }
            }
        }
        if (_directionFrozen && (input.magnitude < 0.2f || Vector2.Angle(input, _frozenInput) > releaseAngle)) _directionFrozen = false;
        if (!_directionFrozen) _lastForward = forward;
        return _directionFrozen ? _frozenForward : forward;
    }
}
