using UnityEngine;

/// <summary>
/// Background life for a place: an NPC that walks a short route, over and over. Purely visual (no gameplay, no NavMesh).
///   - Patrol: walks the points in order and back, waiting at both ends (guards, inspectors).
///   - Carry: kneels, lifts the box at the first point, carries it to the last, puts it down, stands up, walks back;
///     the box is fetched from the first point again while nobody can see it.
///   - The hands really hold the box / the cart's handles (arm IK over the animation), whoever the character is.
///   - Push: the points go in pairs. He lifts the handles at point 1, pushes the cart to point 2 and lets go of it; while
///     nobody can see him he moves on with the cart to point 3, pushes it to point 4, lets go, and starts again at point 1.
///   - The feet stand on the ground: no sinking, floating or sliding, and the steps keep up with the walking speed (Leg).
/// He stops while the player stands in his way. The Animator needs the JB_WorkerRoutine controller (states by name).
/// </summary>
public class WorkerRoutine : MonoBehaviour
{
    public enum Job { Patrol, Carry, Push }
    public Job job = Job.Patrol;
    [Tooltip("The route, in order (world objects; their height is followed too).")]
    public Transform[] points;
    [Tooltip("The box (Carry) or the cart (Push). Not a child of the NPC.")]
    public Transform load;
    [Tooltip("Load position relative to the hips (Carry) or to the NPC (Push): x right, y up, z forward, in metres.")]
    public Vector3 loadOffset;
    [Tooltip("Turn of the load relative to the NPC.")]
    public float loadYaw;
    [Tooltip("Where the hands hold the load, in the NPC's space when he stands at his place behind it (x = half the distance between the hands). Zero = the sides of the box.")]
    public Vector3 grip;
    [Tooltip("Push: how far the cart is tipped back on its wheels (degrees), so the handles come up to the hands.")]
    public float loadPitch;
    [Tooltip("Push: the same angle when he lets go and the handles lie on the ground.")]
    public float restPitch = -8f;
    [Tooltip("Push: the wheels' axle, from the cart's own position (x right, y up, z forward of the NPC).")]
    public Vector3 loadAxle;
    public float walkSpeed = 1.25f, loadSpeed = 0.9f;
    public float turnSpeed = 200f;
    [Tooltip("Seconds waited at the ends of the route.")]
    public Vector2 wait = new Vector2(3f, 7f);
    [Tooltip("Patrol: he kneels at every stop and looks at the ground (track inspector).")]
    public bool kneelAtStops;
    [Tooltip("He stops when the player is this close in front of him.")]
    public float playerDistance = 1.3f;

    [Tooltip("Carry: how far in front of the box he kneels, from the box's near side.")]
    public float kneelGap = 0.36f;
    [Tooltip("Carry: how far his belly sticks out. The box never comes closer than this, whatever Load Offset says.")]
    public float belly = 0.29f;

    const float LiftTime = 2.1f, Grab = 0.3f;
    const float GripLow = 0.62f, GripCarry = 0.3f;   // where the hands hold the box, from its bottom (part of its height): on the ground / carried
    // how fast the planted foot moves back in the walks at normal play speed (m/s, measured on the workers)
    const float WalkStride = 0.78f, CarryStride = 0.82f, CartStride = 0.75f;

    const float HandleSlope = 13.3f, Reach = 0.28f;   // the cart's handles: how steep they are while it stands; how much further forward he grabs them then

    enum Step { Wait, Go, Crouch, Lift, PutDown, Rise, Back }
    Step _step;
    Animator _an;
    Transform _player, _hips, _spine;
    readonly Arm[] _arms = { new Arm(), new Arm() };
    readonly Leg[] _legs = { new Leg(), new Leg() };
    float _sink;            // how far the body is moved up (+) or down so the feet touch the ground
    Vector3 _mid;           // bottom centre of the box, in the load's own space (the mesh may stand off its pivot)
    Vector3 _start;         // where he kneels for the box
    Renderer _skin;
    float _half = 0.25f, _tall = 0.5f;    // the box, from its mesh
    float _stand = 0.9f, _low = 0.5f, _up;    // hip height standing / kneeling; how far up the box is (0-1)
    Vector3 _down; Quaternion _downRot;    // where the box stands / will stand
    int _to, _dir = 1;
    float _timer, _nextFind;
    float _tip, _fall;      // Push: how far the handles are up (0 on the ground, 1 at the hands); how fast they drop
    bool _ready = true;     // Push: he stands at the start of a run
    bool _held;
    string _state = "";
    static readonly System.Collections.Generic.List<WorkerRoutine> All = new System.Collections.Generic.List<WorkerRoutine>();
    Vector3 _home; Quaternion _homeRot;   // where the box starts

    void Awake()
    {
        _an = GetComponentInChildren<Animator>();
        if (_an != null && _an.isHuman)
        {
            _hips = _an.GetBoneTransform(HumanBodyBones.Hips); _spine = _an.GetBoneTransform(HumanBodyBones.Spine);
            if (_hips != null) _stand = _hips.position.y - transform.position.y;
            _arms[0].Find(_an, true); _arms[1].Find(_an, false);
            _legs[0].Find(_an, true, transform); _legs[1].Find(_an, false, transform);
        }
        _skin = GetComponentInChildren<SkinnedMeshRenderer>();
        if (load == null) return;
        _home = load.position; _homeRot = _downRot = load.rotation;
        if (job == Job.Push && points != null && points.Length > 1 && points[0] != null && points[1] != null) StartRun(0);
        if (job != Job.Carry) return;
        Renderer box = load.GetComponentInChildren<Renderer>();
        if (box != null) { Vector3 b = box.localBounds.size, k = box.transform.lossyScale; _half = Mathf.Abs(b.x * k.x) * 0.5f; _tall = Mathf.Abs(b.y * k.y); }
        if (box != null) _mid = Quaternion.Inverse(load.rotation) * (box.bounds.center + Vector3.down * (_tall * 0.5f) - load.position);
        _down = HomeBox;
        if (points == null || points.Length < 2 || points[0] == null) return;
        // the first point says from which side he comes; he kneels at arm's length of the box
        Vector3 side = points[0].position - _down; side.y = 0f;
        _start = _down + side.normalized * (_half + kneelGap); _start.y = points[0].position.y;
        Vector3 off = transform.position - points[0].position; off.y = 0f;
        if (off.magnitude < 0.8f) transform.position = _start;
    }

    Vector3 HomeBox => _home + _homeRot * _mid;
    Vector3 Point(int i) => i == 0 && job == Job.Carry ? _start : points[i].position;
    void PlaceBox(Vector3 bottom, Quaternion turn) { load.SetPositionAndRotation(bottom - turn * _mid, turn); }

    void OnEnable()
    {
        _state = "";   // the Animator restarts when its district comes back on
        if (points == null || points.Length < 2) { enabled = false; return; }
        if (!All.Contains(this)) All.Add(this);
        if (job == Job.Push) { if (_to == 0) _to = 1; if (_step == Step.Wait) _timer = Random.Range(0.5f, wait.x); }
        else { _step = _held ? Step.Go : Step.Wait; _timer = Random.Range(0.5f, wait.y); if (_to == 0) _to = 1; }
    }

    void OnDisable() { All.Remove(this); }

    void Update() { Tick(Time.deltaTime); }
    void LateUpdate() { Pose(Time.deltaTime); }
    static float _dt;   // this frame's time (the two methods can also be driven step by step from an editor test)

    void Tick(float dt)
    {
        _dt = dt;
        if (job == Job.Carry) UpdateCarry();
        else if (job == Job.Push) UpdatePush();
        else UpdatePatrol();
    }

    void UpdatePatrol()
    {
        if (_step == Step.Wait)
        {
            Play(kneelAtStops ? "Kneel" : "Idle");   // ends kneeling and stays there
            if ((_timer -= _dt) <= 0f) { _step = kneelAtStops ? Step.Lift : Step.Go; _timer = 0f; }
            return;
        }
        if (_step == Step.Lift) { Play("StandUp"); if ((_timer += _dt) >= LiftTime) _step = Step.Go; return; }
        if (Blocked()) { Play("Idle"); return; }
        Play("Walk");
        if (!Move(walkSpeed)) return;
        if (kneelAtStops) { _step = Step.Wait; _timer = LiftTime + Random.Range(wait.x, wait.y); }
        if (_to == points.Length - 1 || _to == 0) { _dir = _to == 0 ? 1 : -1; _step = Step.Wait; if (!kneelAtStops) _timer = Random.Range(wait.x, wait.y); }
        _to += _dir;
    }

    void UpdateCarry()
    {
        switch (_step)
        {
            case Step.Wait:
                Vector3 away = _start - transform.position; away.y = 0f;
                if (away.magnitude > 0.1f)   // not at his place yet
                {
                    if (Blocked()) { Play("Idle"); return; }
                    Play("Walk"); int was = _to; _to = 0; Move(walkSpeed); _to = was;
                    return;
                }
                Play("Idle");
                if ((_timer -= _dt) > 0f) return;
                if (load != null && (load.position - _home).sqrMagnitude > 0.01f)
                {   // the next box: only swapped while nobody can see either place
                    if (Seen(_home) || Seen(load.position)) { _timer = 1f; return; }
                    load.SetPositionAndRotation(_home, _homeRot);
                }
                if (!Face(HomeBox)) return;
                _step = Step.Crouch; _timer = 0f; Play("PutDown");
                _down = HomeBox; _downRot = _homeRot;
                break;
            case Step.Crouch:
                if ((_timer += _dt) >= LiftTime) { _step = Step.Lift; _timer = 0f; Play("Lift"); }
                break;
            case Step.Lift:
                _timer += _dt;
                if (_timer >= Grab) _held = true;
                if (_timer >= LiftTime) { _step = Step.Go; _to = 1; }
                break;
            case Step.Go:
                if (Blocked()) { Play("CarryIdle"); return; }
                Play("CarryWalk");
                if (!Move(loadSpeed)) return;
                if (_to < points.Length - 1) _to++;
                else
                {
                    _step = Step.PutDown; _timer = 0f; Play("PutDown");
                    Vector3 reach = HomeBox - _start;
                    _down = transform.position + transform.forward * new Vector2(reach.x, reach.z).magnitude;
                    _down.y = points[points.Length - 1].position.y + reach.y;
                    _downRot = Quaternion.Euler(0f, transform.eulerAngles.y + loadYaw, 0f);
                }
                break;
            case Step.PutDown:
                _timer += _dt;
                if (_held && _timer >= LiftTime - Grab) { _held = false; if (load != null) PlaceBox(_down, _downRot); }
                if (_timer >= LiftTime) { _step = Step.Rise; _timer = 0f; Play("StandUp"); }
                break;
            case Step.Rise:
                if ((_timer += _dt) >= LiftTime) { _step = Step.Back; _to = points.Length - 2; }
                break;
            case Step.Back:
                if (Blocked()) { Play("Idle"); return; }
                Play("Walk");
                if (!Move(walkSpeed)) return;
                if (_to > 0) _to--;
                else { _step = Step.Wait; _to = 1; _timer = Random.Range(wait.x, wait.y); }
                break;
        }
    }

    // ------------------------------------------------------------------ the cart

    // he and the cart stand at the first point of a run, facing the second
    void StartRun(int from)
    {
        Vector3 ahead = points[from + 1].position - points[from].position; ahead.y = 0f;
        transform.position = points[from].position;
        if (ahead.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(ahead);
        _to = from + 1; _ready = true;
    }

    void UpdatePush()
    {
        switch (_step)
        {
            case Step.Wait:
                Play("Idle");
                if ((_timer -= _dt) > 0f) return;
                if (!_ready)
                {   // the next run: he only changes place while nobody can see him or the cart, here or there
                    int from = _to + 2 < points.Length ? _to + 1 : 0;
                    Vector3 there = points[from].position, ahead = (points[from + 1].position - there).normalized * (loadOffset.z + loadAxle.z);
                    if (Seen(transform.position) || Seen(load.position) || Seen(there) || Seen(there + ahead) || PlayerNear(there) || PlayerNear(there + ahead)) { _timer = 0.5f; return; }
                    StartRun(from); _timer = 0.5f;
                    return;
                }
                if (Blocked()) return;
                _step = Step.Crouch; _timer = 0f; Play("PutDown");
                break;
            case Step.Crouch:
                if ((_timer += _dt) >= LiftTime) { _step = Step.Lift; _timer = 0f; Play("Lift"); }
                break;
            case Step.Lift:
                if ((_timer += _dt) >= Grab) _held = true;
                if (_timer >= LiftTime) { _step = Step.Go; _ready = false; }
                break;
            case Step.Go:
                if (Blocked()) { Play("CartIdle"); return; }
                Play("CartWalk");
                if (Move(loadSpeed)) { _step = Step.PutDown; _timer = 0f; Play("PutDown"); }
                break;
            case Step.PutDown:
                if ((_timer += _dt) >= LiftTime - Grab) _held = false;
                if (_timer >= LiftTime) { _step = Step.Rise; _timer = 0f; Play("StandUp"); }
                break;
            default:
                if ((_timer += _dt) >= LiftTime) { _step = Step.Wait; _timer = Random.Range(wait.x, wait.y); }
                break;
        }
    }

    bool PlayerNear(Vector3 at)
    {
        FindPlayer();
        return _player != null && (_player.position - at).sqrMagnitude < 9f;
    }

    // true when the current point is reached
    bool Move(float speed)
    {
        Vector3 goal = Point(_to), d = goal - transform.position;
        Vector3 flat = new Vector3(d.x, 0f, d.z);
        if (flat.magnitude < 0.08f) return true;
        Quaternion want = Quaternion.LookRotation(flat);
        float off = Quaternion.Angle(transform.rotation, want);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, want, turnSpeed * _dt);
        // turning on the spot first; the cart takes its corners while moving
        float pace = job == Job.Push ? 1f : Mathf.InverseLerp(70f, 10f, off);
        // the steps follow the speed, or the feet slide
        if (_an != null) _an.speed = Mathf.Max(0.45f, pace) * speed / (_state == "Walk" ? WalkStride : _state == "CartWalk" ? CartStride : CarryStride);
        float step = Mathf.Min(speed * pace * _dt, flat.magnitude);
        Vector3 move = job == Job.Push ? transform.forward * step : flat.normalized * step;
        float y = Mathf.MoveTowards(transform.position.y, goal.y, Mathf.Abs(d.y) * step / Mathf.Max(0.01f, flat.magnitude));
        transform.position = new Vector3(transform.position.x + move.x, y, transform.position.z + move.z);
        return false;
    }

    bool Face(Vector3 p)
    {
        Vector3 d = p - transform.position; d.y = 0f;
        if (d.sqrMagnitude < 0.01f) return true;
        Quaternion want = Quaternion.LookRotation(d);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, want, turnSpeed * _dt);
        return Quaternion.Angle(transform.rotation, want) < 2f;
    }

    void FindPlayer()
    {
        if ((_player != null && _player.gameObject.activeInHierarchy) || Time.time < _nextFind) return;
        _nextFind = Time.time + 1f;
        GameObject p = GameObject.FindWithTag("Player");
        _player = p != null ? p.transform : null;
    }

    // in the camera's view (with a margin) and not far off
    static bool Seen(Vector3 at)
    {
        Camera cam = Camera.main;
        if (cam == null) return false;
        Vector3 v = cam.WorldToViewportPoint(at);
        return v.z > -2f && v.z < 28f && v.x > -0.1f && v.x < 1.1f && v.y > -0.1f && v.y < 1.1f;
    }

    bool Blocked()
    {
        float reach = playerDistance + (job == Job.Push ? Mathf.Abs(loadOffset.z) + 0.8f : 0f);
        // two workers meeting: the first in the list goes on, the other waits
        foreach (WorkerRoutine w in All)
        {
            if (w == this) break;
            if (InWay(w.transform.position, reach + 0.4f)) return true;
        }
        FindPlayer();
        return _player != null && InWay(_player.position, reach);
    }

    bool InWay(Vector3 at, float reach)
    {
        Vector3 d = at - transform.position;
        if (Mathf.Abs(d.y) > 2f) return false;
        d.y = 0f;
        return d.magnitude < reach && Vector3.Dot(transform.forward, d) > -0.1f && Vector3.Angle(transform.forward, d) < 65f;
    }

    // ------------------------------------------------------------------ the load and the hands

    void Pose(float dt)
    {
        _dt = dt;
        if (dt <= 0f) return;   // paused: the Animator does not refresh the pose
        PlantFeet();
        if (load == null) return;
        Quaternion yaw = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        if (job == Job.Push)
        {
            // the handles go up and down with his body; let go, they drop the rest of the way
            float height = _hips != null ? _hips.position.y - transform.position.y : _stand;
            if (_step == Step.Crouch || (_step == Step.Lift && !_held)) _low = Lowest(height);
            float risen = Mathf.InverseLerp(_low + 0.04f, Mathf.Max(_low + 0.2f, _stand * 0.97f), height);
            if (!_held) { _fall += _dt * 6f; _tip = Mathf.Max(0f, _tip - _fall * _dt); }
            else
            {
                _fall = 0f;
                float to = _step == Step.Lift ? risen : _step == Step.PutDown ? Mathf.Min(risen, 1f - Mathf.InverseLerp(LiftTime * 0.2f, LiftTime - Grab - 0.1f, _timer)) : 1f;
                _tip = Mathf.MoveTowards(_tip, to, _dt * 2.5f);
            }
            float angle = Mathf.Lerp(restPitch, loadPitch, _tip);
            Quaternion tip = Quaternion.Euler(angle, 0f, 0f);
            load.SetPositionAndRotation(transform.position + yaw * (loadOffset + loadAxle - tip * loadAxle), yaw * tip * Quaternion.Euler(0f, loadYaw, 0f));
            float hold = _step == Step.Wait ? 0f : _step == Step.Crouch ? Mathf.InverseLerp(0.45f, 0.95f, _timer / LiftTime) : _step == Step.Rise ? 1f - Mathf.InverseLerp(0f, 0.3f, _timer / LiftTime) : 1f;
            if (grip == Vector3.zero || hold <= 0f) return;
            // the hands follow the handles, which turn about the axle
            Vector3 along = Quaternion.Euler(loadPitch - restPitch - HandleSlope, 0f, 0f) * Vector3.forward;   // down on the ground he takes them further forward, where they are higher
            Vector3 axle = loadOffset + loadAxle, g = axle + Quaternion.Euler(angle - loadPitch, 0f, 0f) * (new Vector3(0f, grip.y, grip.z) + along * (Reach * (1f - _tip)) - axle);
            Vector3 mid = transform.position + yaw * g, apart = yaw * Vector3.right * grip.x;
            Hold(mid - apart, mid + apart, yaw * new Vector3(0f, -1f, 0.65f), Mathf.SmoothStep(0f, 1f, hold), true);
            return;
        }
        if (job != Job.Carry || _hips == null) return;

        // the box goes from the ground to the belly along with the body, and the hands never leave it
        float hip = _hips.position.y - transform.position.y;
        if (_step == Step.Crouch || (_step == Step.Lift && !_held)) { _low = Lowest(hip); _up = 0f; }
        float body = Mathf.InverseLerp(_low + 0.04f, Mathf.Max(_low + 0.2f, _stand * 0.97f), hip);
        float want = _step == Step.Lift ? body : _step == Step.PutDown ? Mathf.Min(body, 1f - Mathf.InverseLerp(LiftTime * 0.3f, LiftTime - Grab - 0.1f, _timer)) : 1f;
        _up = Mathf.MoveTowards(_up, want, _dt * 2.5f);
        float up = _up;
        if (_held)
        {
            Vector3 front = loadOffset; front.z = Mathf.Max(front.z, belly + _half);
            // carried: at the height of the animation's own hands, moving with them
            float palms = (_arms[0].Wrist.y + _arms[1].Wrist.y) * 0.5f;
            Vector3 carried = new Vector3(transform.position.x, palms - _tall * GripCarry, transform.position.z) + yaw * new Vector3(front.x, 0f, front.z);
            Vector3 at = Vector3.Lerp(_down, carried, up);
            at += yaw * Vector3.forward * (Mathf.Sin(up * Mathf.PI) * 0.17f);   // round the knees, clear of the face
            PlaceBox(at, Quaternion.Slerp(_downRot, yaw * Quaternion.Euler(0f, loadYaw, 0f), up));
        }
        float hands = _step == Step.Crouch ? Mathf.InverseLerp(0.45f, 0.95f, _timer / LiftTime) : _step == Step.Rise ? 1f - Mathf.InverseLerp(0f, 0.35f, _timer / LiftTime) : _step == Step.Wait || _step == Step.Back ? 0f : 1f;
        if (hands <= 0f) return;
        Vector3 c = load.position + load.rotation * _mid + Vector3.up * (_tall * Mathf.Lerp(GripLow, GripCarry, _up)) - yaw * Vector3.forward * (_half * 0.4f), side = yaw * Vector3.right * (_half + 0.05f + (1f - _up) * 0.03f);
        Hold(c - side, c + side, yaw * new Vector3(0f, -0.25f, 1f), Mathf.SmoothStep(0f, 1f, hands), false, _held ? _up : 0f);
    }

    // off screen the Animator stands still, so his real height is not known: then the usual one is taken
    float Lowest(float hip) => Culled ? _stand * 0.5f : Mathf.Min(hip, _stand * 0.62f);

    bool Culled => _skin != null && !_skin.isVisible && _an.cullingMode != AnimatorCullingMode.AlwaysAnimate;   // the pose is not refreshed

    /// <summary>The body goes up or down until the lower foot touches the ground; what is left is done by bending the legs.</summary>
    void PlantFeet()
    {
        if (!_legs[0].ok || !_legs[1].ok || _hips == null || Culled) return;
        float ground = transform.position.y;
        float feet = Mathf.Min(_legs[0].Low(), _legs[1].Low()), knees = Mathf.Min(_legs[0].Knee, _legs[1].Knee) - 0.08f;
        float want = Mathf.Clamp(ground - Mathf.Min(feet, knees), -0.12f, _hips.position.y - ground < _stand * 0.75f ? 0.17f : 0.05f);   // low down he crouches on his toes: these characters are too stout to sit on the heel
        _sink = Mathf.MoveTowards(_sink, want, _dt * 0.5f);
        _hips.position += Vector3.up * _sink;
        _legs[0].Plant(ground, _sink); _legs[1].Plant(ground, _sink);
    }

    /// <summary>Both hands to these points. Over = the hands lie on top of a handle, otherwise flat against the sides.</summary>
    void Hold(Vector3 left, Vector3 right, Vector3 fingers, float weight, bool over, float own = 0f)
    {
        if (!_arms[0].ok || !_arms[1].ok || Culled) return;
        fingers.Normalize();
        Vector3 x = transform.right;
        left -= fingers * _arms[0].palm; right -= fingers * _arms[1].palm;
        // too far for the arms: the back bends towards it
        for (int i = 0; i < (over ? 7 : 3) && _spine != null; i++)
        {
            float miss = Mathf.Max(_arms[0].Missing(left), _arms[1].Missing(right));
            if (miss <= 0f) break;
            _spine.rotation = Quaternion.AngleAxis(Mathf.Min(9f, miss * 110f) * weight, x) * _spine.rotation;
        }
        _arms[0].Reach(left, fingers, over ? -transform.forward * 0.8f + Vector3.down : x, -x * (over ? 0.5f : 1.1f) - transform.forward * 0.35f + Vector3.down, weight, own);
        _arms[1].Reach(right, fingers, over ? -transform.forward * 0.8f + Vector3.down : -x, x * (over ? 0.5f : 1.1f) - transform.forward * 0.35f + Vector3.down, weight, own);
    }

    class Arm
    {
        public bool ok; public float palm = 0.08f;
        Transform _a, _b, _c;
        float _l1, _l2;
        Quaternion _toHand;   // from (forward = fingers, up = out of the back of the hand) to the bone's own axes

        public void Find(Animator an, bool left)
        {
            _a = an.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            _b = an.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            _c = an.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            Transform f = an.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
            if (f == null) f = an.GetBoneTransform(left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
            Transform t = an.GetBoneTransform(left ? HumanBodyBones.LeftThumbIntermediate : HumanBodyBones.RightThumbIntermediate);
            if (_a == null || _b == null || _c == null) return;
            _l1 = Vector3.Distance(_a.position, _b.position); _l2 = Vector3.Distance(_b.position, _c.position);
            Vector3 finger = f != null ? f.position - _c.position : _c.position - _b.position;
            if (f != null) palm = Mathf.Clamp(finger.magnitude, 0.05f, 0.12f);
            // the thumb tells which side the palm is on
            Vector3 thumb = t != null ? t.position - _c.position : an.transform.forward;
            Vector3 back = left ? Vector3.Cross(finger, thumb) : Vector3.Cross(thumb, finger);
            if (back.sqrMagnitude < 1e-8f) back = Vector3.up;
            _toHand = Quaternion.Inverse(Quaternion.LookRotation(finger, back)) * _c.rotation;
            ok = true;
        }

        public Vector3 Wrist => _c.position;

        public float Missing(Vector3 p) => Vector3.Distance(_a.position, p) - (_l1 + _l2) * 0.96f;

        public void Reach(Vector3 p, Vector3 fingers, Vector3 palmTo, Vector3 elbow, float w, float own)
        {
            // own: how much of the animation's elbow and hand is kept (1 = only the position is corrected)
            Quaternion was = _c.rotation, hand = Quaternion.Slerp(Quaternion.LookRotation(fingers, -palmTo) * _toHand, was, own);
            p = Vector3.Lerp(_c.position, p, w);
            Vector3 d = p - _a.position;
            float len = Mathf.Clamp(d.magnitude, Mathf.Abs(_l1 - _l2) + 0.02f, (_l1 + _l2) * 0.995f);
            d.Normalize();
            // where the elbow goes: the animation's own, drawn towards a natural place
            Vector3 pole = Vector3.Lerp((_b.position - _a.position).normalized, elbow.normalized, w * (1f - own));
            pole = Vector3.ProjectOnPlane(pole, d);
            if (pole.sqrMagnitude < 1e-5f) pole = Vector3.ProjectOnPlane(Vector3.down, d);
            pole.Normalize();
            float cos = Mathf.Clamp((_l1 * _l1 + len * len - _l2 * _l2) / (2f * _l1 * len), -1f, 1f), sin = Mathf.Sqrt(1f - cos * cos);
            Vector3 mid = _a.position + d * (cos * _l1) + pole * (sin * _l1), end = _a.position + d * len;
            _a.rotation = Quaternion.FromToRotation(_b.position - _a.position, mid - _a.position) * _a.rotation;
            _b.rotation = Quaternion.FromToRotation(_c.position - _b.position, end - _b.position) * _b.rotation;
            _c.rotation = Quaternion.Slerp(was, hand, w);
        }
    }

    /// <summary>One leg: knows where its sole is, keeps it out of the ground and holds it still while it stands.</summary>
    class Leg
    {
        public bool ok;
        Transform _a, _b, _c, _t;
        float _l1, _l2;
        Vector3 _heel, _ball, _tip;   // the sole: in the foot's space (tip: in the toes')
        Vector3 _last, _off;          // where the animation had the foot; how far it is held away from there
        bool _down;

        public void Find(Animator an, bool left, Transform root)
        {
            _a = an.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
            _b = an.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
            _c = an.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
            _t = an.GetBoneTransform(left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
            if (_a == null || _b == null || _c == null || _t == null) return;
            _l1 = Vector3.Distance(_a.position, _b.position); _l2 = Vector3.Distance(_b.position, _c.position);
            // the character stands flat before the first frame of animation
            Vector3 f = _t.position - _c.position; f.y = 0f; f.Normalize();
            float y = root.position.y;
            Vector3 On(Vector3 p) { p.y = y; return p; }
            _heel = _c.InverseTransformPoint(On(_c.position) - f * 0.07f);
            _ball = _c.InverseTransformPoint(On(_t.position));
            _tip = _t.InverseTransformPoint(On(_t.position) + f * 0.09f);
            _last = _c.position;
            ok = true;
        }

        public float Low() => Mathf.Min(_c.TransformPoint(_heel).y, Mathf.Min(_c.TransformPoint(_ball).y, _t.TransformPoint(_tip).y));

        public float Knee => _b.position.y;

        public void Plant(float ground, float sink)
        {
            float low = Low() - ground;
            Vector3 now = _c.position, moved = now - _last; moved.y = 0f; _last = now;
            // it stands while it is low and hardly moves over the ground; a foot swinging forward is low too, but fast
            _down = low < (_down ? 0.04f : 0.02f) && moved.magnitude < (_down ? 0.75f : 0.4f) * _dt;
            if (_down) { _off -= moved; if (_off.magnitude > 0.16f) _off *= 0.16f / _off.magnitude; }
            else _off = Vector3.MoveTowards(_off, Vector3.zero, _dt * 0.9f);
            // the body raised for the knee: the foot keeps the height it had
            Vector3 p = now + _off + Vector3.up * (sink > 0f ? Mathf.Max(0f, low - sink) - low : Mathf.Max(0f, -low));
            if ((p - now).sqrMagnitude < 1e-8f) return;
            Quaternion foot = _c.rotation;
            Vector3 d = p - _a.position;
            float len = Mathf.Clamp(d.magnitude, Mathf.Abs(_l1 - _l2) + 0.02f, (_l1 + _l2) * 0.998f);
            d.Normalize();
            Vector3 pole = Vector3.ProjectOnPlane(_b.position - (_a.position + _c.position) * 0.5f, d);
            if (pole.sqrMagnitude < 1e-5f) pole = Vector3.ProjectOnPlane(foot * (_ball - _heel), d);
            pole.Normalize();
            float cos = Mathf.Clamp((_l1 * _l1 + len * len - _l2 * _l2) / (2f * _l1 * len), -1f, 1f), sin = Mathf.Sqrt(1f - cos * cos);
            Vector3 knee = _a.position + d * (cos * _l1) + pole * (sin * _l1), end = _a.position + d * len;
            _a.rotation = Quaternion.FromToRotation(_b.position - _a.position, knee - _a.position) * _a.rotation;
            _b.rotation = Quaternion.FromToRotation(_c.position - _b.position, end - _b.position) * _b.rotation;
            _c.rotation = foot;
        }
    }

    void Play(string state)
    {
        if (_an != null && state != "Walk" && state != "CarryWalk" && state != "CartWalk") _an.speed = 1f;
        if (_an == null || _state == state) return;
        bool first = _state == "";
        _state = state;
        float start = state == "PutDown" ? LiftTime : state == "Kneel" ? 1.65f : 0f;   // these two play backwards
        if (first) { if (start > 0f || state == "Lift" || state == "StandUp") _an.PlayInFixedTime(state, 0, start); else _an.Play(state, 0, Random.value); }
        else _an.CrossFadeInFixedTime(state, 0.25f, 0, start);
    }

    void OnDrawGizmosSelected()
    {
        if (points == null) return;
        Gizmos.color = Color.cyan;
        for (int i = 0; i + 1 < points.Length; i += job == Job.Push ? 2 : 1) if (points[i] != null && points[i + 1] != null) Gizmos.DrawLine(points[i].position + Vector3.up * 0.1f, points[i + 1].position + Vector3.up * 0.1f);
    }
}
