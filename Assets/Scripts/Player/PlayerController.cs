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
    [Tooltip("Top speed where the district says 'walk only' (indoors): the walk animation's pace.")]
    public float walkOnlySpeed = 1.4f;   // = the Walking threshold (0.30 x runSpeed): pure walk, no run blend
    [Tooltip("How fast he gets to full speed (m/s per second). 14 = about a third of a second, like a person.")]
    public float acceleration = 14f;
    [Tooltip("How fast he stops (m/s per second). High = stops on the spot.")]
    public float deceleration = 32f;
    [Tooltip("How fast the WALKING direction turns (degrees per second): he runs in a curve instead of snapping sideways.")]
    public float moveTurnSpeed = 600f;
    [Tooltip("Top speed the BODY turns to face the walking direction (degrees per second).")]
    public float turnSpeed = 720f;
    [Tooltip("Seconds the body takes to settle into a new facing (eased in and out, no snap). Higher = softer turns.")]
    public float turnSmoothTime = 0.11f;
    [Tooltip("Seconds the WALKING direction takes to follow the stick (eased). Higher = wider, smoother curves.")]
    public float moveTurnSmoothTime = 0.09f;
    [Tooltip("Speed on stairs, compared with the normal speed (a person slows down on steps).")]
    [Range(0.4f, 1f)] public float stairsSpeedFactor = 0.75f;

    [Header("Animation")]
    [Tooltip("The body speed at which the run animation's feet match the ground, played at normal speed.")]
    public float animationRunSpeed = 4.6f;
    [Tooltip("The body speed at which the walk animation's feet match the ground (the blend walk -> run starts here).")]
    public float animationWalkSpeed = 1.5f;
    [Tooltip("Smoothing of the animation speed (seconds), only while slowing down: the walk/run blend follows the body softly. Speeding up is followed at once, so the feet move from the first step.")]
    public float animationDamping = 0.06f;

    [Header("Quick taps")]
    [Tooltip("From standing, a key / stick held shorter than this (seconds) only turns him on the spot - he does not set off. Stops the body sliding in the idle pose on a quick tap. 0 = off.")]
    public float tapTurnTime = 0.1f;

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
    [Tooltip("A step's top must be at least this deep (m) to be stepped onto: fence rails, wall copings, crate edges and thin stones never count as steps.")]
    public float minStepDepth = 0.3f;

    [Header("Height guard")]
    [Tooltip("He never goes up except by walking up walkable ground, a step or stairs: a collider that pushes him up (a fence, a slanted rock) is undone. No jumping, no climbing.")]
    public bool lockHeight = true;

    [Header("Edges")]
    [Tooltip("He never walks off a drop deeper than this (m): quay edges, the canal, roofs. He slides along the edge instead. Stairs and slopes are fine.")]
    public float maxDrop = 1.1f;
    [Tooltip("If he still falls (a hole in the ground), after this many metres he is put back on the last firm ground.")]
    public float fallRescueDepth = 5f;

    [Header("Walls")]
    [Tooltip("Running into a wall head-on he stops (idle) instead of running on the spot. Below this angle (degrees between the way he runs and the wall) he slides along it instead.")]
    [Range(10f, 80f)] public float wallStopAngle = 50f;
    [Tooltip("Gap kept to walls (m).")]
    public float wallSkin = 0.04f;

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

    // height guard
    Vector3 _lastPos;
    bool _hasLastPos;
    float _climbBudget;           // height a step-up may still add (set when a real step is found)
    string _wallHitName;
    float _actualSpeed;           // how fast the body really moved (m/s): the feet follow this, not the input
    float _yawVelocity;           // body turn easing
    float _heldBackFor;
    float _inputHeldFor;          // how long the movement input has been held (quick taps only turn him)
    bool _tapGate;                // still inside a quick tap from standing: turn, don't move
    Vector3 _safePos;             // last firm ground he stood on (fall rescue)
    bool _hasSafePos;
    float _safeTimer;
    public bool AtEdge { get; private set; }
    public bool BlockedByWall { get; private set; }
    /// <summary>Debug: what the wall check saw last.</summary>
    public string WallDebug { get; private set; }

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
    public bool IsSprinting() => _sprint && IsMoving() && !WalkOnly;

    /// <summary>The district the player is in lets him only walk (tavern and other interiors).</summary>
    public static bool WalkOnly => ExplorationDistrict.Current != null && ExplorationDistrict.Current.walkOnly;

    float TopSpeed() => WalkOnly ? walkOnlySpeed : (_sprint ? sprintSpeed : runSpeed);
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
        _input = Vector2.zero; _velocity = Vector3.zero; _speed = 0f; _hasLastPos = false; _actualSpeed = 0f; _hasSafePos = false;
        _inputHeldFor = 0f; _tapGate = false;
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
        // the feet follow what the body really does: pushed against something he idles, never runs on the spot
        float speed = _velocity.magnitude;
        // held back by something for a moment (not just setting off): the feet follow the real speed
        if (speed > 0.8f && _actualSpeed < speed * 0.5f) _heldBackFor += Time.deltaTime; else _heldBackFor = 0f;
        if (_heldBackFor > 0.25f) speed = Mathf.Max(_actualSpeed, 0f);
        float normalized = speed / Mathf.Max(0.01f, runSpeed);
        // speeding up: followed at once (the walk starts with the body, no slide in the idle pose); slowing down:
        // smoothed (soft run/walk blend); straight to 0 when he stops, so the idle starts at once
        if (speed < 0.05f) _anim.SetFloat(SpeedHash, 0f);
        else if (normalized >= _anim.GetFloat(SpeedHash)) _anim.SetFloat(SpeedHash, normalized);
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
        if (_body.isKinematic) { _hasLastPos = false; _hasSafePos = false; return; }
        float dt = Time.fixedDeltaTime;
        GuardHeight(dt);
        CheckGround();
        FallRescue(dt);

        // where the input points, relative to the camera
        Vector3 want = Vector3.zero;
        SideScrollRoom side = SideScrollRoom.Active;
        if (side != null)
        {
            // side-scrolling room: only left / right along the room, and a turn is instant (no curve off the line)
            if (Mathf.Abs(_input.x) > 0.1f)
            {
                want = side.Axis * Mathf.Sign(_input.x) * Mathf.Clamp01(Mathf.Abs(_input.x)) * TopSpeed();
                if (Vector3.Dot(_moveDir, want) <= 0f) { _moveDir = want.normalized; _speed *= 0.3f; }
                float along = side.Along(_body.position);
                if ((along <= side.walkMinX && _input.x < 0f) || (along >= side.walkMaxX && _input.x > 0f)) want = Vector3.zero;
            }
        }
        else if (IsMoving())
        {
            Vector3 forward = playerCamera != null ? playerCamera.forward : Vector3.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
            forward = ApplyDirectionHold(forward, _input);
            Vector3 right = new Vector3(forward.z, 0f, -forward.x);
            want = (forward * _input.y + right * _input.x);
            float amount = Mathf.Clamp01(want.magnitude);
            if (want.sqrMagnitude > 0.0001f) want = want.normalized * amount * TopSpeed();
        }
        else ApplyDirectionHold(_lastForward, Vector2.zero);

        // a quick tap from standing only turns him on the spot: the body would otherwise slide a few cm in the idle
        // pose before the walk animation can start. Held a little longer, he sets off as usual.
        if (want.sqrMagnitude > 0.0001f)
        {
            if (_inputHeldFor == 0f) _tapGate = tapTurnTime > 0f && _speed < 0.05f;
            _inputHeldFor += dt;
            if (_tapGate && _inputHeldFor < tapTurnTime)
            {
                _lastDirection = new Vector3(want.x, 0f, want.z).normalized;
                _moveDir = _lastDirection;
                want = Vector3.zero;
            }
            else _tapGate = false;
        }
        else { _inputHeldFor = 0f; _tapGate = false; }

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
                // a sharp turn eases off the speed a little while he comes round (no sudden brake)
                if (angle > 120f) wantSpeed *= Mathf.Lerp(1f, 0.55f, (angle - 120f) / 60f);
                // eased: big changes turn fast at first and settle softly; never slower than moveTurnSpeed * 0.3
                float step = Mathf.Max(angle * (1f - Mathf.Exp(-dt / Mathf.Max(0.01f, moveTurnSmoothTime))), moveTurnSpeed * 0.3f * dt);
                _moveDir = Vector3.RotateTowards(_moveDir, wantDir, Mathf.Min(step, moveTurnSpeed * dt) * Mathf.Deg2Rad, 0f).normalized;
            }
        }
        float rate = wantSpeed > _speed ? acceleration : deceleration;
        _speed = Mathf.MoveTowards(_speed, wantSpeed, rate * dt);
        _velocity = _moveDir * _speed;

        // walls: head-on he stops, at an angle he slides along; a real step in front is climbed instead
        BlockedByWall = false;
        AtEdge = false;
        bool stepping = false;
        if (_velocity.sqrMagnitude > 0.0001f && _grounded && maxDrop > 0f)
        {
            // a drop ahead: turn along the edge (the closest direction that still has ground), or stop
            Vector3 dir0 = _velocity.normalized;
            float look = _speed * dt;
            if (DropAhead(dir0, look))
            {
                AtEdge = true;
                Vector3 bestDir = Vector3.zero; float bestCos = 0.2f;
                foreach (float a in new[] { 20f, -20f, 40f, -40f })   // head-on (more than 40 deg off) = stop, like a wall
                {
                    Vector3 d = Quaternion.Euler(0f, a, 0f) * dir0;
                    float cos = Mathf.Cos(a * Mathf.Deg2Rad);
                    if (cos > bestCos && !DropAhead(d, look)) { bestCos = cos; bestDir = d; }
                }
                if (bestDir != Vector3.zero) { _velocity = bestDir * (_speed * bestCos); }
                else { _velocity = Vector3.zero; _speed = 0f; }
            }
        }
        if (_velocity.sqrMagnitude > 0.0001f && _grounded)
        {
            Vector3 dir = _velocity.normalized;
            if (StepAhead(dir, out float rise)) { stepping = true; _climbBudget = Mathf.Max(_climbBudget, rise + 0.05f); }
            else if (WallAhead(dir, _speed * dt + 0.25f, out Vector3 wallNormal, out float wallDist)
                     && wallDist - wallSkin < _speed * dt + 0.01f)
            {
                Vector3 slide = _velocity - wallNormal * Vector3.Dot(_velocity, wallNormal);
                float angleToWall = 90f - Vector3.Angle(-dir, wallNormal);    // 90 = head-on, 0 = grazing
#if UNITY_EDITOR
                WallDebug = $"dir {dir:F2} n {wallNormal:F2} angle {angleToWall:F0} slide {slide.magnitude:F2} {_wallHitName}";
#endif
                if (angleToWall >= wallStopAngle || slide.magnitude < 0.3f)
                {
                    BlockedByWall = true;
                    _velocity = Vector3.zero;
                    _speed = 0f;
                }
                else
                {
                    _velocity = slide;
                    _speed = slide.magnitude;
                    _moveDir = slide.normalized;
                }
            }
        }

        // face the walking direction (against a wall: keep facing the way he wanted to go)
        if (_tapGate) { }                       // quick tap: already facing the way it pointed
        else if (_speed > 0.05f) _lastDirection = _moveDir;
        else if (BlockedByWall && want.sqrMagnitude > 0.0001f) _lastDirection = want.normalized;
        if (_lastDirection.sqrMagnitude > 0.0001f)
        {
            // eased turn (SmoothDamp): starts and ends softly, so the body never snaps between angles
            float current = _body.rotation.eulerAngles.y;
            float targetYaw = Mathf.Atan2(_lastDirection.x, _lastDirection.z) * Mathf.Rad2Deg;
            float yaw = Mathf.SmoothDampAngle(current, targetYaw, ref _yawVelocity, Mathf.Max(0.01f, turnSmoothTime), turnSpeed, dt);
            _body.MoveRotation(Quaternion.Euler(0f, yaw, 0f));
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
                // a low step / curb in front: climb onto it instead of stopping against it
                if (stepping && StepAhead(_velocity.normalized, out float rise)) v.y = Mathf.Max(v.y, Mathf.Clamp(rise * 12f, 1.5f, 4f));
            }
            else v = Vector3.zero;
        }
        else
        {
            v.x = _velocity.x; v.z = _velocity.z;
        }
        if (side != null)
        {
            // held on the walk line: nothing sideways, and any drift is pulled back
            Vector3 a = side.Axis; Vector3 n = new Vector3(-a.z, 0f, a.x);
            v -= n * Vector3.Dot(v, n);
            v += n * Mathf.Clamp(-side.Offset(_body.position) * 10f, -3f, 3f);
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
        if (rise <= 0.02f || rise > stepHeight) return false;
        // the top must be deep enough to put a foot on: a fence rail or a wall coping is not a step
        Vector3 deeper = above + dir * minStepDepth;
        if (!Physics.Raycast(deeper, Vector3.down, out RaycastHit far, stepHeight + 0.1f, ~0, QueryTriggerInteraction.Ignore)) return false;
        if (far.collider.transform.IsChildOf(transform) || IsFeetOnly(far.collider) || Vector3.Angle(far.normal, Vector3.up) > maxSlope) return false;
        if (Mathf.Abs(far.point.y - top.point.y) > 0.12f) return false;
        // and there must be room for the body above it
        float r = radius * 0.9f, h = _capsule.height * transform.lossyScale.y;
        Vector3 b = new Vector3(top.point.x, top.point.y + r + 0.05f, top.point.z), t = b + Vector3.up * Mathf.Max(0f, h - 2f * r - 0.05f);
        foreach (var c in Physics.OverlapCapsule(b, t, r, ~0, QueryTriggerInteraction.Ignore))
            if (!c.transform.IsChildOf(transform) && !IsFeetOnly(c)) return false;
        return true;
    }

    // something he can't walk onto in the way of the body (feet to head)
    bool WallAhead(Vector3 dir, float distance, out Vector3 normal, out float hitDistance)
    {
        normal = Vector3.zero; hitDistance = float.MaxValue;
        float sxz = Mathf.Max(transform.lossyScale.x, transform.lossyScale.z), sy = transform.lossyScale.y;
        float r = _capsule.radius * sxz * 0.95f;
        float h = _capsule.height * sy;
        Vector3 c = _body.position + _body.rotation * Vector3.Scale(_capsule.center, transform.lossyScale);
        // the bottom sphere sits a little above the ground so the floor itself is not a wall
        Vector3 p1 = new Vector3(c.x, _body.position.y + r + 0.08f, c.z);
        Vector3 p2 = new Vector3(c.x, c.y + h * 0.5f - r, c.z);
        if (p2.y < p1.y) p2 = p1;
        float best = float.MaxValue;
        foreach (var hit in Physics.CapsuleCastAll(p1, p2, r, dir, distance, ~0, QueryTriggerInteraction.Ignore))
        {
            var col = hit.collider;
            if (col.transform.IsChildOf(transform) || IsFeetOnly(col) || col.isTrigger) continue;
            Vector3 n = hit.normal;
            if (hit.distance <= 0f)
            {
                // already touching: which way does it push us out?
                if (!Physics.ComputePenetration(_capsule, _body.position, _body.rotation, col, col.transform.position, col.transform.rotation, out Vector3 outDir, out float _)) continue;
                n = outDir;
            }
            if (Vector3.Angle(n, Vector3.up) <= maxSlope) continue;      // walkable: a ramp, not a wall
            n.y = 0f;
            if (n.sqrMagnitude < 0.0001f) continue;
            n.Normalize();
            if (Vector3.Dot(n, dir) > -0.05f) continue;                // behind or beside: not in the way
            if (hit.distance < best) { best = hit.distance; normal = n; _wallHitName = col.name + "@" + hit.distance.ToString("F2"); }
        }
        hitDistance = best;
        return best < float.MaxValue;
    }

    // he never rises unless walkable ground, a real step or stairs take him up: any other lift (a collider
    // pushing him up, landing on a fence) is undone at once. Going down is always free.
    // is there no ground within Max Drop just ahead of the feet in this direction?
    bool DropAhead(Vector3 dir, float extra)
    {
        float radius = _capsule.radius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.z);
        Vector3 probe = _body.position + dir * (radius + 0.25f + extra) + Vector3.up * (stepHeight + 0.1f);
        // the highest thing under the probe decides: water (or nothing) = a drop
        float top = float.MinValue; bool water = false;
        foreach (var hit in Physics.RaycastAll(probe, Vector3.down, stepHeight + 0.1f + maxDrop, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.transform.IsChildOf(transform) || hit.point.y <= top) continue;
            bool isWater = hit.collider.GetComponent<WaterSurface>() != null;
            if (!isWater && IsFeetOnly(hit.collider) && hit.collider.GetComponent<StairsRamp>() == null) continue;
            top = hit.point.y; water = isWater;
        }
        return top == float.MinValue || water;
    }

    // remember firm ground; a real fall (a hole) puts him back there
    void FallRescue(float dt)
    {
        if (_grounded && !AtEdge && Vector3.Angle(_groundNormal, Vector3.up) < 30f)
        {
            _safeTimer += dt;
            if (_safeTimer > 0.3f) { _safePos = _body.position; _hasSafePos = true; _safeTimer = 0f; }
        }
        else _safeTimer = 0f;
        // only a local fall: the firm ground must be near (a teleport to another place never pulls him back)
        Vector3 off = _body.position - _safePos; off.y = 0f;
        if (_hasSafePos && off.magnitude > 25f) _hasSafePos = false;
        if (!_grounded && _hasSafePos && _body.position.y < _safePos.y - fallRescueDepth)
        {
            _body.linearVelocity = Vector3.zero;
            _body.position = _safePos + Vector3.up * 0.05f;
            transform.position = _body.position;
            _velocity = Vector3.zero; _speed = 0f; _hasLastPos = false;
            _hasSafePos = false;     // one rescue per fall: he must stand on ground again before the next
            if (_camScript != null) _camScript.SnapFor(0.2f);
        }
    }

    void GuardHeight(float dt)
    {
        Vector3 pos = _body.position;
        if (!_hasLastPos) { _lastPos = pos; _hasLastPos = true; return; }
        Vector3 flat = pos - _lastPos; float rise = flat.y; flat.y = 0f;
        // teleports (doors, cutscenes, spawn) reset the guard
        if (flat.magnitude > 2f || Mathf.Abs(rise) > 1.5f)
        {
            // a teleport (door, cutscene, district): forget the old firm ground, it may be in another place
            if (flat.magnitude > 2f || rise > 1.5f) { _hasSafePos = false; _safeTimer = 0f; }
            _lastPos = pos; _climbBudget = 0f; return;
        }
        _actualSpeed = Mathf.Lerp(_actualSpeed, flat.magnitude / Mathf.Max(0.0001f, dt), 0.2f);
        if (!lockHeight) { _lastPos = pos; return; }
        float allowed = flat.magnitude * Mathf.Tan(maxSlope * Mathf.Deg2Rad) + 0.02f + _climbBudget;
        if (rise > allowed)
        {
            pos.y = _lastPos.y + allowed;
            _body.position = pos;
            var v = _body.linearVelocity; if (v.y > 0f) { v.y = 0f; _body.linearVelocity = v; }
            rise = allowed;
        }
        _climbBudget = Mathf.Max(0f, _climbBudget - Mathf.Max(0f, rise));
        _climbBudget = Mathf.MoveTowards(_climbBudget, 0f, dt * 0.5f);
        _lastPos = pos;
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
