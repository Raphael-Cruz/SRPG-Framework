using UnityEngine;

namespace Ritual
{
    /// <summary>
    /// The person walking down the aisle (the PriestRig, moved by the Timeline) leaves the Timeline path at the end
    /// of the corridor, walks to the "Spot" object, turns to face where the Spot faces and STAYS there, lined up
    /// with the cultists. From that moment on, the Timeline no longer moves him (pulpit approach, relic...).
    ///
    /// Setup: none needed. If the scene has an object named "Spot" and a PriestWalkBob, this component is added
    /// to the walk rig automatically when the scene starts. You can also add it by hand and fill the fields.
    /// Rotate the Spot so its blue arrow points where the person should look when he stops.
    /// </summary>
    [DefaultExecutionOrder(-100)] // after the Timeline wrote the rig, before PriestWalkBob reads it
    public class WalkerToSpot : MonoBehaviour
    {
        [Tooltip("Where the person stops. Empty = the object named 'Spot'.")]
        public Transform spot;

        [Tooltip("He leaves the Timeline path when he gets this close (on the ground) to the Spot.")]
        public float takeoverDistance = 3f;

        [Tooltip("Walking speed to the Spot (m/s). 0 = the same speed he was walking in the Timeline.")]
        public float walkSpeed = 0f;

        [Tooltip("How fast he turns while walking / when he stops (degrees per second).")]
        public float turnSpeed = 120f;

        [Tooltip("ON: when he arrives, he turns to face where the Spot faces (its blue arrow).")]
        public bool faceSpotDirection = true;

        [Tooltip("Optional: the head bob of the walk, kept in step with this walk. Empty = found automatically.")]
        public PriestWalkBob walkBob;

        enum Phase { FollowingTimeline, WalkingToSpot, Arrived }
        Phase _phase = Phase.FollowingTimeline;

        Vector3 _position;          // our own position once we leave the Timeline
        float _yaw;
        float _yawVel;      // smoothing of the turns (ease in and out instead of a constant-speed swing)

        [Tooltip("Seconds a turn takes to settle (higher = softer).")]
        public float turnSmoothTime = 0.7f;
        float _speed;               // measured / used walking speed
        float _currentSpeed;
        Vector3 _lastTimelinePos;
        bool _hasLast;

        public bool HasArrived => _phase == Phase.Arrived;

        // Every scene that loads (the chapel may be loaded from another scene) is checked once.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            AutoAttach();
        }

        static void AutoAttach()
        {
            if (Object.FindAnyObjectByType<WalkerToSpot>() != null) return;

            GameObject spotObject = GameObject.Find("Spot");
            PriestWalkBob bob = Object.FindAnyObjectByType<PriestWalkBob>();
            if (spotObject == null || bob == null || bob.walkRig == null) return;

            WalkerToSpot w = bob.walkRig.gameObject.AddComponent<WalkerToSpot>();
            w.spot = spotObject.transform;
            w.walkBob = bob;
        }

        // What the Timeline track "Head Look" turns, and its rest rotation (to ease back to it later).
        readonly System.Collections.Generic.List<Transform> _headLook = new System.Collections.Generic.List<Transform>();
        readonly System.Collections.Generic.Dictionary<Transform, Quaternion> _headRest = new System.Collections.Generic.Dictionary<Transform, Quaternion>();

        void CaptureHeadLook()
        {
            foreach (Object b in RitualTimelineTools.BindingsOf("Head Look"))
            {
                Transform t = b is Component c ? c.transform : (b is GameObject g ? g.transform : null);
                if (t == null || t == transform || _headRest.ContainsKey(t)) continue;
                _headLook.Add(t);
                _headRest[t] = t.localRotation;
            }
        }

        System.Collections.IEnumerator EaseHeadBack(Transform head)
        {
            Quaternion from = head.localRotation, to = _headRest[head];
            for (float t = 0f; t < 0.8f; t += Time.deltaTime)
            {
                head.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, t / 0.8f));
                yield return null;
            }
            head.localRotation = to;
        }

        void Start()
        {
            CaptureHeadLook();
            if (spot == null)
            {
                GameObject s = GameObject.Find("Spot");
                if (s != null) spot = s.transform;
            }

            if (walkBob == null)
            {
                foreach (PriestWalkBob b in FindObjectsByType<PriestWalkBob>(FindObjectsSortMode.None))
                    if (b.walkRig == transform) { walkBob = b; break; }
            }

            if (spot == null) Debug.LogWarning("[WalkerToSpot] No 'Spot' found: the walker will follow the Timeline as before.", this);
        }

        void LateUpdate()
        {
            if (spot == null) return;

            switch (_phase)
            {
                case Phase.FollowingTimeline: Follow(); break;
                case Phase.WalkingToSpot: WalkToSpot(); break;
                case Phase.Arrived: Hold(); break;
            }
        }

        // Timeline still in charge: measure his speed and wait until he gets near the Spot.
        void Follow()
        {
            Vector3 p = transform.position;

            if (_hasLast && Time.deltaTime > 0f)
            {
                Vector3 step = p - _lastTimelinePos; step.y = 0f;
                float v = step.magnitude / Time.deltaTime;
                if (v > 0.05f && v < 5f) _speed = Mathf.Lerp(_speed <= 0f ? v : _speed, v, 0.2f);
            }
            _lastTimelinePos = p;
            _hasLast = true;

            if (FlatDistance(p, spot.position) > takeoverDistance) return;

            // Take over from here.
            _position = p;
            _yaw = transform.eulerAngles.y;
            if (walkSpeed > 0f) _speed = walkSpeed;
            if (_speed <= 0.05f) _speed = 0.75f;
            _currentSpeed = _speed;
            _phase = Phase.WalkingToSpot;
            Debug.Log("[WalkerToSpot] Leaving the Timeline path, walking to the Spot.", this);
        }

        void WalkToSpot()
        {
            Vector3 target = spot.position;
            target.y = _position.y; // keep his own height (eye level of the rig)

            Vector3 to = target - _position; to.y = 0f;
            float distance = to.magnitude;

            // Ease out over the last 0.8 m so he doesn't stop dead.
            float wanted = _speed * Mathf.Clamp01(distance / 0.8f);
            _currentSpeed = Mathf.MoveTowards(_currentSpeed, Mathf.Max(wanted, 0.15f), _speed * 2f * Time.deltaTime);

            float stepLength = _currentSpeed * Time.deltaTime;
            if (distance <= stepLength || distance < 0.02f)
            {
                _position = target;
                _currentSpeed = 0f;
                _phase = Phase.Arrived;
                OnArrived();
            }
            else
            {
                _position += to / distance * stepLength;

                // Turn toward where he is walking.
                float walkYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                _yaw = Mathf.SmoothDampAngle(_yaw, walkYaw, ref _yawVel, turnSmoothTime, turnSpeed);
            }

            Apply(_currentSpeed / Mathf.Max(_speed, 0.01f));
        }

        // Lined up: the Timeline footsteps stop and the cultists stand up again.
        void OnArrived()
        {
            Debug.Log("[WalkerToSpot] Lined up at the Spot: footsteps off, cultists stand up, the bishop can start.", this);
            RitualEventRouter.FootstepsMuted = true;
            RitualTimelineTools.MuteTrack("Footsteps");

            // The Timeline head look (the glance at the assassin, the relic...) plays until now; from here the view
            // follows the bishop, so the head look stops and the head eases back to neutral.
            RitualTimelineTools.MuteTrack("Head Look");
            foreach (Transform head in _headLook)
                if (head != null) StartCoroutine(EaseHeadBack(head));
            BowWhenPassing.StandUpAll();
        }

        [Header("Looking at someone (after lining up)")]
        [Tooltip("How fast the first-person view turns to follow (higher = closer).")]
        public float followSpeed = 4f;
        Transform _follow;
        float _followHeight;
        Vector3 _lookPoint, _lookVel;
        bool _hasLookPoint;
        Vector3 _eyeOffset;
        bool _hasEyeOffset;

        // The first-person view follows this target (the bishop walking to the table), aiming "height" above it.
        public void FollowWith(Transform target, float height = 0f)
        {
            _follow = target; _followHeight = height; _hasLookPoint = false; _hasLookRot = false;

        }

        // The rig rotation this script applied last frame (our own state, independent of the Timeline).
        Quaternion _lastRot = Quaternion.identity, _lookRot;
        bool _hasLookRot;

        // Standing in the Spot, lined up with the cultists. The Timeline no longer moves him.
        void Hold()
        {
            if (_follow != null)
            {
                // Where the eyes are, measured once from the rig (the camera itself bobs, which would feed back).
                if (!_hasEyeOffset)
                {
                    Camera cam = GetComponentInChildren<Camera>();
                    _eyeOffset = cam != null ? cam.transform.position - transform.position : Vector3.zero;
                    _hasEyeOffset = true;
                }
                Vector3 eye = _position + _eyeOffset;

                // A smoothed point on the bishop (not his bobbing head bone): the view glides instead of shaking.
                Vector3 raw = _follow.position + Vector3.up * _followHeight;
                if (!_hasLookPoint) { _lookPoint = raw; _lookVel = Vector3.zero; _hasLookPoint = true; }
                _lookPoint = Vector3.SmoothDamp(_lookPoint, raw, ref _lookVel, 0.35f);

                Vector3 dir = _lookPoint - eye;
                if (dir.sqrMagnitude > 0.0001f)
                {
                    Quaternion want = Quaternion.LookRotation(dir.normalized, Vector3.up);
                    // Smooth from OUR rotation of the previous frame. (transform.rotation was just overwritten by the
                    // Timeline's 'Priest Walk' track; smoothing from it made the view jump back and forth = shaking.)
                    if (!_hasLookRot) { _lookRot = _lastRot; _hasLookRot = true; }
                    _lookRot = Quaternion.Slerp(_lookRot, want, 1f - Mathf.Exp(-followSpeed * Time.deltaTime));
                    transform.position = _position;
                    transform.rotation = _lookRot;
                    _lastRot = _lookRot;
                    _yaw = transform.eulerAngles.y;
                    if (walkBob != null) { walkBob.speed01 = 0f; walkBob.settle = 0f; }
                    return;
                }
            }

            if (faceSpotDirection)
                _yaw = Mathf.SmoothDampAngle(_yaw, spot.eulerAngles.y, ref _yawVel, turnSmoothTime, turnSpeed);

            Apply(0f);
        }

        void Apply(float speed01)
        {
            transform.position = _position;

            Vector3 e = transform.eulerAngles;      // keep any tilt the rig has, replace only the heading
            transform.rotation = Quaternion.Euler(e.x, _yaw, e.z);
            _lastRot = transform.rotation;

            if (walkBob != null)
            {
                walkBob.speed01 = Mathf.Clamp01(speed01);
                walkBob.settle = 0f;
            }
        }

        static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f; b.y = 0f;
            return Vector3.Distance(a, b);
        }

        void OnDrawGizmosSelected()
        {
            Transform s = spot;
            if (s == null) { GameObject g = GameObject.Find("Spot"); if (g != null) s = g.transform; }
            if (s == null) return;

            Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.9f);
            Gizmos.DrawWireSphere(s.position, takeoverDistance);
            Gizmos.DrawRay(s.position, s.forward * 1f);
        }
    }
}
