using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Events;
using UnityEngine.Playables;
using UnityEngine.Splines;
using UnityEngine.UI;

namespace Ritual
{
    /// <summary>
    /// The bishop's part of the ritual:
    ///  1. waits until the first-person walker has lined up with the cultists (WalkerToSpot),
    ///  2. walks along the spline, following its drawn shape, and stops at its end, behind the table,
    ///     facing the table; footsteps sound on every step; the first-person camera follows him,
    ///  3. after a few seconds plays the Praise animation once,
    ///  4. 5 seconds after the praise ends the screen fades to black and the scene stops.
    ///
    /// Setup: put this on the bishop (the object with the Animator, Humanoid) and drag the Walk clip
    /// (Bishop_Rigged@Walk), the Praise clip and the two footstep sounds. Spline and table are found by
    /// themselves (the nearest Spline in the scene, the object named SM_TableCloth01) if left empty.
    /// The animations are played directly by this script: the Animator Controller is not used.
    /// </summary>
    public class BishopProcession : MonoBehaviour
    {
        [Header("Animations (Humanoid)")]
        public AnimationClip walkClip;
        public AnimationClip praiseClip;

        [Header("Path")]
        [Tooltip("The path to follow. Empty = the Spline in the scene closest to the bishop.")]
        public SplineContainer path;
        [Tooltip("He stops facing this object. Empty = the object named SM_TableCloth01.")]
        public Transform table;
        [Tooltip("Walking speed (m/s). 0 = matches the walk animation for the bishop's size (no foot sliding).")]
        public float walkSpeed = 0f;
        [Tooltip("Degrees per second when turning.")]
        public float turnSpeed = 90f;

        [Header("Timing")]
        [Tooltip("Seconds after the walker lines up before the bishop starts walking.")]
        public float startDelay = 0.5f;
        [Tooltip("Seconds standing behind the table before the Praise.")]
        public float delayBeforePraise = 2.5f;
        [Tooltip("Seconds after the Praise ends before the fade.")]
        public float delayBeforeFade = 1.7f;
        public float fadeDuration = 2f;

        [Header("Captions")]
        [Tooltip("Show a caption (\"Cardinal: Per Luminus...\", \"Cultists: Per Sanguinem...\") while each audio plays.")]
        public bool showCaptions = true;
        public string cardinalLine = "Per Luminus...";
        public string cultistsLine = "Per Sanguinem...";

        [Header("Praise audio")]
        [Tooltip("Plays when the Praise reaches its apex; the bishop HOLDS the apex pose for the whole length of this audio. " +
                 "Empty in the Editor = OST/Intro/Per Luminus.")]
        public AudioClip praiseHoldAudio;
        [Tooltip("Plays after the bishop has released the pose and waited 'Delay Before After Audio'. " +
                 "Empty in the Editor = OST/Intro/Per Sanguinem.")]
        public AudioClip afterPraiseAudio;
        [Range(0f, 1f)] public float praiseAudioVolume = 1f;   // 1 = the loudest an AudioSource can be; the music is lowered instead
        [Tooltip("Seconds between releasing the pose and the second audio.")]
        public float delayBeforeAfterAudio = 1f;

        [Header("Footsteps")]
        public AudioClip[] footstepClips;
        [Range(0f, 1f)] public float footstepVolume = 0.8f;
        [Tooltip("Moments of the walk cycle (0..1) when a foot touches the floor.")]
        public float[] footContacts = { 0.30f, 0.78f };

        [Header("End")]
        [Tooltip("In the Editor, leave Play Mode when the fade is done.")]
        public bool stopPlayModeInEditor = true;
        public UnityEvent onFinished;

        // The walk animation covers 0.42 m per second for each metre of height (measured in Blender).
        const float WalkSpeedPerMetre = 0.42f;

        Animator _animator;
        PlayableGraph _graph;
        AnimationMixerPlayable _mixer;
        AnimationClipPlayable _walk, _praise;
        AudioSource _audio;
        WalkerToSpot _walker;
        readonly List<Vector3> _points = new List<Vector3>();
        int _nextStep;

        public bool IsWalking { get; private set; }

        // ------------------------------------------------------------------ zero setup
        // If the scene has the bishop (an object named "Bishop_Rigged") and no BishopProcession, one is added to it.
        const string BishopName = "Bishop_Rigged";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            if (FindAnyObjectByType<BishopProcession>() != null) return;
            GameObject bishop = GameObject.Find(BishopName);
            if (bishop == null) return;
            bishop.AddComponent<BishopProcession>();
            Debug.Log("[BishopProcession] Added to '" + BishopName + "' automatically.", bishop);
        }

        // In the Editor, clips and sounds left empty are loaded from the project (a build needs them assigned).
        void LoadMissingAssets()
        {
#if UNITY_EDITOR
            const string church = "Assets/Art/3D assets/3D Models/NPCS/Church/";
            if (walkClip == null) walkClip = FirstClip(church + "Bishop_Rigged@Walk.fbx");
            if (praiseClip == null) praiseClip = FirstClip(church + "Praise.fbx");
            if (praiseHoldAudio == null) praiseHoldAudio = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/OST/Intro/Per Luminus.mp3");
            if (afterPraiseAudio == null) afterPraiseAudio = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/OST/Intro/Per Sanguinem.mp3");
            if (footstepClips == null || footstepClips.Length == 0)
                footstepClips = new[]
                {
                    UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/RitualCinematic/Audios2/footstep_A.wav"),
                    UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/RitualCinematic/Audios2/footstep_B.wav")
                };
#endif
        }

#if UNITY_EDITOR
        static AnimationClip FirstClip(string path)
        {
            foreach (Object o in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path))
                if (o is AnimationClip c && !c.name.StartsWith("__preview__")) return c;
            return null;
        }
#endif

        void Start()
        {
            LoadMissingAssets();
            _animator = GetComponentInChildren<Animator>();
            Debug.Log($"[BishopProcession] Start. Animator: {(_animator != null)}, humanoid: {(_animator != null && _animator.isHuman)}, " +
                      $"walk: {(walkClip != null ? walkClip.name : "MISSING")}, praise: {(praiseClip != null ? praiseClip.name : "MISSING")}.", this);
            if (_animator == null || walkClip == null || praiseClip == null)
            {
                Debug.LogWarning("[BishopProcession] Needs an Animator and the Walk and Praise clips.", this);
                enabled = false;
                return;
            }

            if (table == null) { GameObject t = GameObject.Find("SM_TableCloth01"); if (t != null) table = t.transform; }
            if (path == null) path = NearestSpline();
            _walker = FindAnyObjectByType<WalkerToSpot>();

            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 1f;
            _audio.minDistance = 2f;

            BuildGraph();
            StartCoroutine(Run());
        }

        void OnDestroy()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }

        // ------------------------------------------------------------------ animation

        void BuildGraph()
        {
            _animator.applyRootMotion = false;
            // The bishop's own Animator Controller would play over this sequence: switched off for this run only.
            if (_animator.runtimeAnimatorController != null)
            {
                Debug.Log("[BishopProcession] The bishop's Animator Controller is ignored during the procession.", this);
                _animator.runtimeAnimatorController = null;
            }
            _graph = PlayableGraph.Create("BishopProcession");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);

            var output = AnimationPlayableOutput.Create(_graph, "Bishop", _animator);
            _mixer = AnimationMixerPlayable.Create(_graph, 2);
            output.SetSourcePlayable(_mixer);

            _walk = AnimationClipPlayable.Create(_graph, walkClip);
            _praise = AnimationClipPlayable.Create(_graph, praiseClip);
            _graph.Connect(_walk, 0, _mixer, 0);
            _graph.Connect(_praise, 0, _mixer, 1);

            // Standing still before the walk: the first frame of the Praise (a neutral stance).
            _praise.SetTime(0); _praise.SetSpeed(0);
            _walk.SetSpeed(0);
            _mixer.SetInputWeight(0, 0f); _mixer.SetInputWeight(1, 1f);

            _graph.Play();
        }

        IEnumerator Blend(float toWalk, float seconds)
        {
            float from = _mixer.GetInputWeight(0);
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float w = Mathf.Lerp(from, toWalk, t / seconds);
                _mixer.SetInputWeight(0, w); _mixer.SetInputWeight(1, 1f - w);
                yield return null;
            }
            _mixer.SetInputWeight(0, toWalk); _mixer.SetInputWeight(1, 1f - toWalk);
        }

        // ------------------------------------------------------------------ sequence

        IEnumerator Run()
        {
            // 1) Wait for the walker to line up with the cultists.
            Debug.Log($"[BishopProcession] Waiting for the walker to line up (walker found: {_walker != null}).", this);
            while (_walker != null && !_walker.HasArrived) yield return null;
            if (startDelay > 0f) yield return new WaitForSeconds(startDelay);

            // 2) Walk the path.
            BuildPath();
            Debug.Log($"[BishopProcession] Walking: {_points.Count} path points (spline: {(path != null ? path.name : "none - straight to the table")}).", this);
            float speed = walkSpeed > 0f ? walkSpeed : WalkSpeedPerMetre * BodyHeight();
            // The first-person view follows the bishop at chest/face height (a steady point, not the head bone).
            if (_walker != null) _walker.FollowWith(transform, BodyHeight() * 0.8f);

            _walk.SetTime(0); _walk.SetSpeed(1);
            _nextStep = 0;
            IsWalking = true;
            yield return Blend(1f, 0.3f);

            // Follow the path by distance: aim a little ahead on it (smooth heading), slow down at the end and,
            // over the last stretch, turn gradually toward the table, all in one continuous movement.
            var pts = new List<Vector3> { transform.position };
            foreach (Vector3 p in _points)
                if ((p - pts[pts.Count - 1]).sqrMagnitude > 0.0004f) pts.Add(p);   // drop near-duplicate points
            var cum = new float[pts.Count];
            for (int k = 1; k < pts.Count; k++) cum[k] = cum[k - 1] + Vector3.Distance(pts[k - 1], pts[k]);
            float total = cum[pts.Count - 1];

            float height = BodyHeight();
            float lookAhead = Mathf.Max(0.2f, 0.15f * height);   // short: he stays on the drawn curve
            float endZone = Mathf.Max(0.8f, 0.7f * height);
            float yaw = transform.eulerAngles.y, yawVel = 0f;
            float travelled = 0f, v = speed;

            while (travelled < total - 0.001f)
            {
                float remain = total - travelled;
                float wanted = speed * Mathf.Clamp(remain / endZone, 0.3f, 1f);        // ease out at the end
                v = Mathf.MoveTowards(v, wanted, speed * 1.5f * Time.deltaTime);
                travelled = Mathf.Min(total, travelled + v * Time.deltaTime);

                Vector3 pos = PointAt(pts, cum, travelled);
                pos.y = transform.position.y;
                transform.position = pos;

                Vector3 dir = PointAt(pts, cum, Mathf.Min(total, travelled + lookAhead)) - pos; dir.y = 0f;
                if (dir.sqrMagnitude < 0.0001f) dir = transform.forward;
                if (table != null)
                {
                    Vector3 toTable = table.position - pos; toTable.y = 0f;
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(endZone, 0f, remain));
                    if (toTable.sqrMagnitude > 0.0001f) dir = Vector3.Slerp(dir.normalized, toTable.normalized, k);
                }

                float target = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                yaw = Mathf.SmoothDampAngle(yaw, target, ref yawVel, 0.35f, turnSpeed);
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);

                _walk.SetSpeed(v / Mathf.Max(speed, 0.01f));   // legs match the slower pace: no foot sliding
                Footsteps();
                yield return null;
            }

            IsWalking = false;

            // Finish the turn toward the table while settling into the standing pose (one smooth motion).
            Coroutine settle = StartCoroutine(Blend(0f, 0.6f));
            if (table != null)
            {
                for (float t = 0f; t < 2.5f; t += Time.deltaTime)
                {
                    Vector3 d = table.position - transform.position; d.y = 0f;
                    if (d.sqrMagnitude < 0.0001f) break;
                    float target = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                    if (Mathf.Abs(Mathf.DeltaAngle(yaw, target)) < 0.5f && Mathf.Abs(yawVel) < 2f) break;
                    yaw = Mathf.SmoothDampAngle(yaw, target, ref yawVel, 0.4f, turnSpeed);
                    transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                    yield return null;
                }
            }
            yield return settle;
            _walk.SetSpeed(0);

            // He has stopped: every fire goes out and the relic floods the place with red light.
            if (RitualLightingDirector.Instance != null)
            {
                RitualLightingDirector.Instance.FlamesOut();
                RitualLightingDirector.Instance.RelicRed();
            }
            yield return new WaitForSeconds(delayBeforePraise);

            Debug.Log("[BishopProcession] Praise.", this);
            _praise.SetTime(0); _praise.SetSpeed(1);
            float length = praiseClip.length;

            // Rise into the praise and stop at its APEX (hands at their highest), found from the body itself.
            yield return PlayToApex(length);

            // Hold the apex for the whole first audio (Per Luminus).
            var voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false; voice.spatialBlend = 0f; voice.volume = praiseAudioVolume;
            // The music (OST) is lowered for the whole voice part, so Per Luminus / Per Sanguinem stand out.
            if (IntroAudio.Instance != null) IntroAudio.Instance.SetVoice(true);
            if (praiseHoldAudio != null)
            {
                Debug.Log("[BishopProcession] Holding the praise during '" + praiseHoldAudio.name + "'.", this);
                voice.clip = praiseHoldAudio; voice.Play();
                ShowCaption(CardinalName.Current, cardinalLine, praiseHoldAudio.length);
                yield return new WaitForSeconds(praiseHoldAudio.length);
            }

            // Release the pose (the rest of the clip brings him back down), then hold the last frame.
            _praise.SetSpeed(1);
            while (_praise.GetTime() < length - 0.02f) yield return null;
            _praise.SetTime(length - 0.02f); _praise.SetSpeed(0);

            // Wait, then the second audio (Per Sanguinem), to its end.
            yield return new WaitForSeconds(delayBeforeAfterAudio);
            if (afterPraiseAudio != null)
            {
                Debug.Log("[BishopProcession] Playing '" + afterPraiseAudio.name + "'.", this);
                voice.clip = afterPraiseAudio; voice.Play();
                ShowCaption(CultistsName.Current, cultistsLine, afterPraiseAudio.length);
                yield return new WaitForSeconds(afterPraiseAudio.length);
            }
            // 4) Fade and stop.
            yield return new WaitForSeconds(delayBeforeFade);
            Debug.Log("[BishopProcession] Fade and end.", this);
            yield return Fade();
            Finish();
        }

        // Plays the praise until the hands stop rising (the apex) and freezes there. Without humanoid bones (or if no
        // apex is found) it stops at the middle of the clip.
        IEnumerator PlayToApex(float length)
        {
            Transform hips = _animator.isHuman ? _animator.GetBoneTransform(HumanBodyBones.Hips) : null;
            Transform lh = _animator.isHuman ? _animator.GetBoneTransform(HumanBodyBones.LeftHand) : null;
            Transform rh = _animator.isHuman ? _animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
            float h = BodyHeight();

            if (hips == null || lh == null || rh == null)
            {
                while (_praise.GetTime() < length * 0.5f) yield return null;
                _praise.SetSpeed(0);
                yield break;
            }

            yield return null;                                  // let the first praise frame apply
            float start = (lh.position.y + rh.position.y) * 0.5f - hips.position.y;
            float best = start;

            while (_praise.GetTime() < length - 0.05f)
            {
                yield return null;
                float lift = (lh.position.y + rh.position.y) * 0.5f - hips.position.y;
                if (lift > best) { best = lift; continue; }
                // risen clearly above the start and now coming down: that was the apex
                if (best - start > 0.05f * h && lift < best - 0.005f * h)
                {
                    _praise.SetTime(_praise.GetTime() - Time.deltaTime);   // back to the highest frame
                    _praise.SetSpeed(0);
                    yield break;
                }
            }

            _praise.SetTime(length * 0.5f);
            _praise.SetSpeed(0);
        }

        // ------------------------------------------------------------------ captions

        // Speaker names follow the game language (the Latin lines are the same in both languages).
        static readonly LocalizedText CardinalName = new LocalizedText("Cardinal", "Cardeal");
        static readonly LocalizedText CultistsName = new LocalizedText("Cultists", "Cultistas");

        UnityEngine.UI.Text _caption;

        // "Speaker: line" at the bottom of the screen for 'seconds'. It reuses the look (font, size, position) of the
        // narration subtitles when the scene has them; otherwise it makes a simple caption of its own.
        void ShowCaption(string speaker, string line, float seconds)
        {
            if (!showCaptions) return;
            if (_caption == null) _caption = BuildCaption();
            if (_caption == null) return;
            StartCoroutine(CaptionRoutine(speaker + ": " + line, seconds));
        }

        IEnumerator CaptionRoutine(string text, float seconds)
        {
            _caption.text = text;
            _caption.gameObject.SetActive(true);
            // (not "??": Unity's missing component is a fake null that "??" does not see)
            var cg = _caption.GetComponent<CanvasGroup>();
            if (cg == null) cg = _caption.gameObject.AddComponent<CanvasGroup>();

            for (float t = 0f; t < 0.3f; t += Time.deltaTime) { cg.alpha = t / 0.3f; yield return null; }
            cg.alpha = 1f;
            yield return new WaitForSeconds(Mathf.Max(0.1f, seconds - 0.6f));
            for (float t = 0f; t < 0.3f; t += Time.deltaTime) { cg.alpha = 1f - t / 0.3f; yield return null; }
            _caption.gameObject.SetActive(false);
        }

        UnityEngine.UI.Text BuildCaption()
        {

            var go = new GameObject("BishopCaptionCanvas", typeof(Canvas));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 31000;
            var scaler = go.AddComponent<UnityEngine.UI.CanvasScaler>();          // same size on any resolution
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 1f;
            var label = new GameObject("BishopCaption", typeof(RectTransform)).AddComponent<UnityEngine.UI.Text>();
            label.transform.SetParent(go.transform, false);
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 46; label.resizeTextForBestFit = true; label.resizeTextMaxSize = 46; label.resizeTextMinSize = 20;   // fits its box (shrinks if needed)
            label.alignment = TextAnchor.LowerCenter;
            label.color = Color.white;
            label.raycastTarget = false;
            var shadow = label.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            shadow.effectDistance = new Vector2(2f, -2f);
            var rt = label.rectTransform;
            rt.anchorMin = new Vector2(0.08f, 0.1f); rt.anchorMax = new Vector2(0.92f, 0.3f);
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            label.gameObject.SetActive(false);
            return label;
        }

        void Turn(Vector3 direction)
        {
            Quaternion want = Quaternion.LookRotation(direction.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, turnSpeed * Time.deltaTime);
        }

        void Footsteps()
        {
            if (footstepClips == null || footstepClips.Length == 0 || footContacts == null || footContacts.Length == 0) return;

            float cycle = (float)(_walk.GetTime() / walkClip.length);
            float phase = cycle - Mathf.Floor(cycle);
            int stepIndex = Mathf.FloorToInt(cycle) * footContacts.Length;
            for (int k = 0; k < footContacts.Length; k++)
                if (phase >= footContacts[k]) stepIndex = Mathf.FloorToInt(cycle) * footContacts.Length + k + 1;

            while (_nextStep < stepIndex)
            {
                AudioClip c = footstepClips[_nextStep % footstepClips.Length];
                if (c != null) _audio.PlayOneShot(c, footstepVolume);
                _nextStep++;
            }
        }

        // ------------------------------------------------------------------ path

        // Point at distance d along the polyline.
        static Vector3 PointAt(List<Vector3> pts, float[] cum, float d)
        {
            if (d <= 0f) return pts[0];
            for (int k = 1; k < pts.Count; k++)
                if (cum[k] >= d)
                {
                    float seg = cum[k] - cum[k - 1];
                    return seg > 0f ? Vector3.Lerp(pts[k - 1], pts[k], (d - cum[k - 1]) / seg) : pts[k];
                }
            return pts[pts.Count - 1];
        }

        // Follows the spline as drawn: dense, evenly spaced samples along it, starting at the point nearest to the bishop.
        void BuildPath()
        {
            _points.Clear();
            if (path == null) { StraightToTable(); return; }

            var raw = new List<Vector3>();
            float length = path.CalculateLength();
            int samples = Mathf.Clamp(Mathf.CeilToInt(length / 0.05f), 100, 2000);   // a point every ~5 cm
            for (int s = 0; s <= samples; s++)
            {
                Vector3 p = path.EvaluatePosition(s / (float)samples);
                p.y = transform.position.y;          // he walks on the floor he is standing on
                raw.Add(p);
            }

            // The spline may have been drawn in either direction: walk it from the end nearest to the bishop.
            if ((raw[raw.Count - 1] - transform.position).sqrMagnitude < (raw[0] - transform.position).sqrMagnitude)
            {
                raw.Reverse();
                Debug.Log("[BishopProcession] The spline was drawn toward the bishop: walking it in reverse.", this);
            }

            int start = 0; float best = float.MaxValue;
            for (int s = 0; s < raw.Count; s++)
            {
                float d = (raw[s] - transform.position).sqrMagnitude;
                if (d < best) { best = d; start = s; }
            }


            for (int s = start; s < raw.Count; s++) _points.Add(raw[s]);
        }

        // Fallback when there is no spline: a straight walk to a point just behind the table, on the side away from
        // the congregation (the walker), so he ends up facing them across the table.
        void StraightToTable()
        {
            if (table == null) { Debug.LogWarning("[BishopProcession] No spline and no table: nothing to walk to.", this); return; }

            Vector3 viewer = _walker != null ? _walker.transform.position : transform.position;
            Vector3 away = table.position - viewer; away.y = 0f;
            if (away.sqrMagnitude < 0.0001f) away = table.forward;
            Vector3 end = table.position + away.normalized * Mathf.Max(0.6f, BodyHeight() * 0.45f);
            end.y = transform.position.y;

            Vector3 from = transform.position;
            for (int s = 1; s <= 20; s++) _points.Add(Vector3.Lerp(from, end, s / 20f));
        }

        SplineContainer NearestSpline()
        {
            SplineContainer bestC = null; float best = float.MaxValue;
            foreach (SplineContainer c in FindObjectsByType<SplineContainer>(FindObjectsSortMode.None))
            {
                float d = ((Vector3)c.EvaluatePosition(0f) - transform.position).sqrMagnitude;
                if (d < best) { best = d; bestC = c; }
            }
            if (bestC == null) Debug.LogWarning("[BishopProcession] No Spline found in the scene.", this);
            return bestC;
        }

        // Full height of the bishop in the scene (the model is 1 unit tall at scale 1, mitre included).
        float BodyHeight()
        {
            Bounds b = new Bounds(transform.position, Vector3.zero); bool has = false;
            foreach (Renderer r in GetComponentsInChildren<Renderer>())
            { if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds); }
            return has ? b.size.y : 1f;
        }

        Transform HeadOrSelf()
        {
            Transform head = _animator != null && _animator.isHuman ? _animator.GetBoneTransform(HumanBodyBones.Head) : null;
            return head != null ? head : transform;
        }

        // ------------------------------------------------------------------ end

        IEnumerator Fade()
        {
            var go = new GameObject("RitualEndFade");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            var img = new GameObject("Black").AddComponent<Image>();
            img.transform.SetParent(go.transform, false);
            img.rectTransform.anchorMin = Vector2.zero; img.rectTransform.anchorMax = Vector2.one;
            img.rectTransform.offsetMin = Vector2.zero; img.rectTransform.offsetMax = Vector2.zero;
            img.color = new Color(0, 0, 0, 0);

            for (float t = 0f; t < fadeDuration; t += Time.deltaTime)
            {
                img.color = new Color(0, 0, 0, Mathf.Clamp01(t / fadeDuration));
                yield return null;
            }
            img.color = Color.black;
        }

        void Finish()
        {
            foreach (PlayableDirector d in FindObjectsByType<PlayableDirector>(FindObjectsSortMode.None)) d.Pause();
            onFinished?.Invoke();

#if UNITY_EDITOR
            if (stopPlayModeInEditor) UnityEditor.EditorApplication.isPlaying = false;
#endif
        }
    }
}
