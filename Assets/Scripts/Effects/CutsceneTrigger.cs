using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Splines;
using UnityEngine.UI;

/// <summary>
/// The dead-NPC cutscene. Put it on the object "cutscene" (the one with the Collider; the Collider is made a Trigger).
/// When the player walks into the trigger:
///   1. the player loses all control (his behaviours, and the exploration camera script, are switched off);
///   2. the screen fades to black;
///   3. the player is placed at knot 0 of the spline and the screen fades in;
///   4. the music of your choice starts;
///   5. the player walks along the spline from knot 0 to knot 1 (walkEndKnot), the camera behind him (third person);
///   6. from knot 1 he slows down and stops, the camera keeps flying along the spline, passes through him as if it
///      were his eyes (first person), goes on to the end of the spline and finishes with a close-up on the dead NPC.
/// The control is NOT given back at the end (use onFinished or call ReleaseControl() for the next step).
/// Spline and dead NPC are found automatically when the fields are empty.
/// </summary>
public class CutsceneTrigger : MonoBehaviour
{
    [Header("Objects (empty = found automatically)")]
    [Tooltip("The spline the player walks and the camera flies along.")]
    public SplineContainer spline;
    [Tooltip("The dead NPC for the final close-up. Empty = the object named Dead_Npc_Dead.")]
    public Transform deadNpc;

    [Header("Music")]
    [Tooltip("The music that starts when the screen fades back in.")]
    public AudioClip music;
    [Range(0f, 1f)] public float musicVolume = 0.8f;
    [Tooltip("Where in the track the music starts, in seconds (e.g. 75 = 1:15).")]
    public float musicStartSeconds = 0f;

    [Header("Fades")]
    public float fadeOutSeconds = 1f;
    public float blackHoldSeconds = 0.4f;
    public float fadeInSeconds = 1.2f;
    [Tooltip("The player starts walking this long BEFORE the screen starts to come back from black.")]
    public float walkLeadSeconds = 0.7f;

    [Header("Walk (knot 0 -> walkEndKnot, third person)")]
    public int walkEndKnot = 1;
    [Tooltip("Walking speed of the player (m/s).")] public float walkSpeed = 1.6f;
    [Tooltip("Value of the Animator's Speed while he walks (0.15 = walk, 1 = run in the default controller).")]
    public float walkAnimSpeed = 0.3f;
    [Tooltip("Animator state played while he walks (crossfaded by name if the bool parameter below does not exist).")]
    public string slowWalkState = "Slow_Walking";
    [Tooltip("Animator Bool parameter that goes to true while he walks in the cutscene and back to false when he stops. Make the transition Any State -> Slow_Walking with the condition SlowWalk = true.")]
    public string slowWalkParameter = "SlowWalk";
    [Tooltip("Animator state he goes to when the slow walk ends.")]
    public string idleState = "Breathing Idle";
    public float thirdPersonDistance = 3.2f;
    public float thirdPersonHeight = 1.7f;
    [Tooltip("The camera looks at this height above the player's feet.")] public float lookHeight = 1.4f;

    [Header("Fly (after the walk end knot, first person)")]
    [Tooltip("Speed of the camera along the spline (m/s).")] public float flySpeed = 1.8f;
    [Tooltip("Height of the eyes above the ground.")] public float eyeHeight = 1.6f;
    [Tooltip("How far from the end of the spline the camera starts turning toward the dead NPC.")]
    public float turnToNpcDistance = 8f;

    [Header("Close-up on the dead NPC")]
    public float closeUpDistance = 1.3f;
    public float closeUpSeconds = 3.5f;
    public float closeUpFov = 35f;

    [Header("The end (back to the game)")]
    [Tooltip("The object where the player stands when he gets his control back. Empty = the object named AfterCutScene.")]
    public Transform afterCutScene;
    [Tooltip("Seconds to wait on the close-up before the quick fade to black.")] public float endHoldSeconds = 5f;
    public float endFadeOutSeconds = 0.35f;
    public float endFadeInSeconds = 0.8f;
    [Tooltip("The music that was playing before the cutscene comes back.")] public bool restoreMusic = true;
    [Tooltip("ON: the cutscene plays only once - remembered in the save file (WorldMemory), so loading a save made after it " +
             "does not play it again; OFF: it can be triggered again.")] public bool playOnlyOnce = true;

    [Header("Test")]
    [Tooltip("TEST MODE: the cutscene plays EVERY time the player walks into the collider (leave it and come back in). " +
             "Nothing is remembered in the save, and the quest never hides this object while it is on. Switch it OFF " +
             "before a build.")]
    public bool testMode = false;

    [Header("Events")]
    public UnityEvent onFinished;

    PlayerController _player;
    Camera _cam;
    ThirdPersonOrbitCamBasic _camScript;
    bool _started;
    Vector3[] _pts; float[] _cum; float _total;
    CanvasGroup _fade;
    Renderer[] _playerRenderers;
    float _camFov; AudioClip _prevClip; float _prevTime;
    readonly System.Collections.Generic.List<Behaviour> _locked = new System.Collections.Generic.List<Behaviour>();

    void Awake()
    {
        var col = GetComponent<Collider>();
        if (col == null) Debug.LogWarning("[Cutscene] The object has no Collider: nothing can trigger the cutscene.", this);
        else if (!col.isTrigger) { col.isTrigger = true; Debug.Log("[Cutscene] The Collider was made a Trigger.", this); }
    }

    // the world remembers that it was seen (saved with the game)
    public string SeenKey => WorldMemory.KeyOf(this, "seen");

    void OnTriggerEnter(Collider other)
    {
        if (_started) return;
        if (!testMode && playOnlyOnce && WorldMemory.Has(SeenKey)) return;   // seen before this save was loaded
        var b = other.GetComponentInParent<PlayerController>();
        if (b == null) return;
        _started = true;
        _pending = true;
        _player = b;
        StartCoroutine(StartWhenSure());
    }

    // The player can land inside the trigger the moment a district comes back (a door, a loaded save), before the
    // quest objects of that frame are sorted out (QuestPresence switches this cutscene off once the quest is past it,
    // in LateUpdate). Wait until the end of the frame: if it was switched off meanwhile, this coroutine just dies.
    IEnumerator StartWhenSure()
    {
        yield return new WaitForEndOfFrame();
        _pending = false;
        if (!isActiveAndEnabled) { _started = false; yield break; }
        if (playOnlyOnce && !testMode) WorldMemory.Set(SeenKey);
        yield return Run();
    }

    // switched off before it could start: it may start again when it comes back
    bool _pending;
    void OnDisable() { if (_pending) { _pending = false; _started = false; } }

    // ------------------------------------------------------------------ the cutscene

    IEnumerator Run()
    {
        if (!Prepare()) { _started = false; yield break; }
        Debug.Log("[Cutscene] Started.", this);

        LockPlayer();
        StartMusic();   // the music starts together with the fade to black
        yield return Fade(0f, 1f, fadeOutSeconds);
        yield return new WaitForSeconds(blackHoldSeconds);

        // Place the player at knot 0 and the camera behind him, while the screen is black.
        float h0 = GroundOffset();
        float playerDist = 0f;
        PlacePlayer(playerDist, h0, instant: true);
        Vector3 camPos = ThirdPersonTarget(playerDist, h0), camVel = Vector3.zero;
        Quaternion camRot = Quaternion.LookRotation(PlayerPos(playerDist, h0) + Vector3.up * lookHeight - camPos);
        _cam.transform.SetPositionAndRotation(camPos, camRot);

        // The walk starts under the black: he is already moving when the picture comes back.
        bool fadeStarted = false; float walkTime = 0f;

        // ---- walk: knot 0 -> knot walkEndKnot, third person
        SetSlowWalk(true);
        float walkEnd = DistanceOfKnot(walkEndKnot);
        float speed = 0f;
        while (playerDist < walkEnd)
        {
            walkTime += Time.deltaTime;
            if (!fadeStarted && walkTime >= walkLeadSeconds) { fadeStarted = true; StartCoroutine(Fade(1f, 0f, fadeInSeconds)); }
            speed = Mathf.MoveTowards(speed, walkSpeed, walkSpeed * Time.deltaTime);   // eases into the walk
            playerDist = Mathf.Min(walkEnd, playerDist + speed * Time.deltaTime);
            PlacePlayer(playerDist, h0, false);
            SetAnimSpeed(0f);   // the walk is the Slow_Walking state; the Speed blend (walk/run) must stay out of it

            Vector3 target = ThirdPersonTarget(playerDist, h0);
            camPos = Vector3.SmoothDamp(camPos, target, ref camVel, 0.25f);
            Vector3 look = PlayerPos(playerDist, h0) + Vector3.up * lookHeight;
            camRot = Quaternion.Slerp(camRot, Quaternion.LookRotation(look - camPos), 1f - Mathf.Exp(-8f * Time.deltaTime));
            _cam.transform.SetPositionAndRotation(camPos, camRot);
            yield return null;
        }

        if (!fadeStarted) yield return Fade(1f, 0f, fadeInSeconds);   // (a very short walk: still fade in)
        // ---- fly: the player slows to a stop, the camera goes on and passes through him
        bool slowEnded = false;   // the slow walk goes on until the camera has passed him
        float camDist = Mathf.Max(0f, playerDist - thirdPersonDistance), camDist0 = camDist;
        float camSpeed = walkSpeed;
        while (camDist < _total)
        {
            camSpeed = Mathf.MoveTowards(camSpeed, flySpeed, 1.5f * Time.deltaTime);
            camDist = Mathf.Min(_total, camDist + camSpeed * Time.deltaTime);

            // the player: slows down and stops
            speed = Mathf.Lerp(speed, 0f, 1f - Mathf.Exp(-1.1f * Time.deltaTime));
            if (speed > 0.02f) { playerDist = Mathf.Min(_total, playerDist + speed * Time.deltaTime); PlacePlayer(playerDist, h0, false); }

            // he is still in the slow walk, getting slower (the animation slows with him) until the camera passes him
            if (!slowEnded)
            {
                var an = _player.GetAnim;
                if (an != null) an.speed = Mathf.Clamp(speed / Mathf.Max(0.01f, walkSpeed), 0.25f, 1f);
                if (camDist > playerDist + 1.3f) { slowEnded = true; if (an != null) an.speed = 1f; SetSlowWalk(false); SetAnimSpeed(0f); }
            }

            // the camera: from "behind and above" to the player's eyes, by the time it reaches him
            float toPlayer = Mathf.Max(0.5f, playerDist - camDist0 + 0.5f);
            float blend = Mathf.SmoothStep(0f, 1f, (camDist - camDist0) / toPlayer);
            float height = Mathf.Lerp(thirdPersonHeight, eyeHeight, blend);
            Vector3 target = Pos(camDist) + Vector3.up * (height - h0);
            camPos = Vector3.SmoothDamp(camPos, target, ref camVel, 0.3f);

            Vector3 ahead = Pos(camDist + 3f) + Vector3.up * (eyeHeight - h0);
            float toNpc = deadNpc != null
                ? Mathf.SmoothStep(0f, 1f, 1f - Mathf.Clamp01((_total - camDist) / Mathf.Max(0.1f, turnToNpcDistance))) : 0f;
            if (toNpc > 0f) ahead = Vector3.Lerp(ahead, NpcFocus(), toNpc);
            Quaternion want = Quaternion.LookRotation((ahead - camPos).normalized);
            camRot = Quaternion.Slerp(camRot, want, 1f - Mathf.Exp(-5f * Time.deltaTime));
            _cam.transform.SetPositionAndRotation(camPos, camRot);

            // the camera goes through his body: hide him while it is that close
            SetPlayerVisible(Mathf.Abs(camDist - playerDist) > 0.8f || blend < 0.5f);
            yield return null;
        }
        SetPlayerVisible(true);
        if (!slowEnded) { var an2 = _player.GetAnim; if (an2 != null) an2.speed = 1f; SetSlowWalk(false); }
        SetAnimSpeed(0f);

        // ---- close-up on the dead NPC
        if (deadNpc != null)
        {
            Vector3 focus = NpcFocus();
            Vector3 fromNpc = _cam.transform.position - focus; fromNpc.y = 0f;
            if (fromNpc.sqrMagnitude < 0.01f) fromNpc = -deadNpc.forward;
            Vector3 endPos = focus + fromNpc.normalized * closeUpDistance + Vector3.up * 0.05f;
            Quaternion endRot = Quaternion.LookRotation(focus - endPos);
            Vector3 p0 = _cam.transform.position; Quaternion r0 = _cam.transform.rotation; float f0 = _cam.fieldOfView;
            for (float t = 0f; t < closeUpSeconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / closeUpSeconds);
                _cam.transform.SetPositionAndRotation(Vector3.Lerp(p0, endPos, k), Quaternion.Slerp(r0, endRot, k));
                _cam.fieldOfView = Mathf.Lerp(f0, closeUpFov, k);
                yield return null;
            }
            _cam.transform.SetPositionAndRotation(endPos, endRot);
            _cam.fieldOfView = closeUpFov;
        }
        Debug.Log("[Cutscene] Close-up reached; waiting " + endHoldSeconds + " s, then back to the game.", this);

        // ---- back to the game: wait, quick fade to black, player at "AfterCutScene" with his control back, fade in
        yield return new WaitForSeconds(endHoldSeconds);
        yield return Fade(0f, 1f, endFadeOutSeconds);
        RestoreGame();
        yield return new WaitForSeconds(0.3f);
        yield return Fade(1f, 0f, endFadeInSeconds);
        Debug.Log("[Cutscene] Finished: the player has his control back.", this);
        onFinished.Invoke();
    }

    static float Exp(float k) { return 1f - Mathf.Exp(-k * Time.deltaTime); }

    // Everything as it was before the cutscene, except that the player now stands at the AfterCutScene object.
    void RestoreGame()
    {
        // the player: placed, standing, visible, no leftover slow walk
        var anim = _player.GetAnim;
        if (anim != null) { anim.speed = 1f; SetSlowWalk(false); anim.SetFloat("Speed", 0f); anim.SetFloat("H", 0f); anim.SetFloat("V", 0f); }

        if (afterCutScene == null) { var g = GameObject.Find("AfterCutScene"); if (g != null) afterCutScene = g.transform; }
        var t = _player.transform;
        if (afterCutScene != null) t.SetPositionAndRotation(afterCutScene.position, afterCutScene.rotation);
        else Debug.LogWarning("[Cutscene] No object named AfterCutScene: the player stays where he is.", this);
        var rb = _player.GetRigidBody;
        if (rb != null)
        {
            rb.position = t.position; rb.rotation = t.rotation;
            rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
        }
        Physics.SyncTransforms();

        // the camera: back to its normal field of view and behind the player (its own script takes over again)
        _cam.fieldOfView = _camFov;
        _cam.transform.SetPositionAndRotation(t.position - t.forward * thirdPersonDistance + Vector3.up * thirdPersonHeight,
            Quaternion.LookRotation(t.forward + Vector3.down * 0.15f));

        // the music before the cutscene comes back
        if (restoreMusic && _prevClip != null && MusicManager.instance != null) MusicManager.instance.PlayTrack(_prevClip, _prevTime);

        ReleaseControl();
    }

    /// <summary>Gives the control back to the player and the exploration camera.</summary>
    public void ReleaseControl()
    {
        foreach (var b in _locked) if (b != null) b.enabled = true;
        _locked.Clear();
        if (_player != null && _player.GetRigidBody != null) _player.GetRigidBody.isKinematic = false;
        SetPlayerVisible(true);
        _started = playOnlyOnce && !testMode;   // ON: it never plays again; OFF (or test mode): it can be triggered again
    }

    // ------------------------------------------------------------------ setup

    bool Prepare()
    {
        if (spline == null) spline = GetComponentInChildren<SplineContainer>();
        if (spline == null)
            foreach (var s in FindObjectsByType<SplineContainer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (s.name.ToLowerInvariant().Contains("cutscene")) { spline = s; break; }
        if (spline == null) { Debug.LogWarning("[Cutscene] No spline found. Fill the 'Spline' field.", this); return false; }

        if (deadNpc == null) { var g = GameObject.Find("Dead_Npc_Dead"); if (g != null) deadNpc = g.transform; }
        if (deadNpc == null) Debug.LogWarning("[Cutscene] Dead_Npc_Dead not found: the cutscene will end without the close-up.", this);

        _cam = _player.playerCamera != null ? _player.playerCamera.GetComponentInChildren<Camera>() : Camera.main;
        if (_cam == null) _cam = Camera.main;
        if (_cam == null) { Debug.LogWarning("[Cutscene] No camera found.", this); return false; }
        _camScript = _cam.GetComponentInParent<ThirdPersonOrbitCamBasic>();
        _camFov = _cam.fieldOfView;
        _playerRenderers = _player.GetComponentsInChildren<Renderer>();

        BuildPath();
        return _total > 0.5f;
    }

    void BuildPath()
    {
        const int N = 600;
        _pts = new Vector3[N + 1]; _cum = new float[N + 1];
        for (int i = 0; i <= N; i++)
        {
            _pts[i] = (Vector3)spline.EvaluatePosition(i / (float)N);
            if (i > 0) _cum[i] = _cum[i - 1] + Vector3.Distance(_pts[i], _pts[i - 1]);
        }
        _total = _cum[N];
    }

    void LockPlayer()
    {
        _locked.Clear();
        _locked.Add(_player);
        if (_camScript != null) _locked.Add(_camScript);
        foreach (var b in _locked) b.enabled = false;

        var rb = _player.GetRigidBody;
        if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; rb.isKinematic = true; }
        var anim = _player.GetAnim;
        if (anim != null)
        {
            // Stop at the very instant of the trigger: no damping, the walk/run animation goes to idle right away.
            anim.SetFloat("H", 0f); anim.SetFloat("V", 0f); anim.SetFloat("Speed", 0f);
            anim.SetBool("Jump", false);
        }
    }

    void StartMusic()
    {
        if (music == null) { Debug.LogWarning("[Cutscene] No music assigned (field 'Music').", this); return; }
        if (MusicManager.Get() != null)
        {
            var src0 = MusicManager.instance.audioSource;
            if (src0 != null) { _prevClip = src0.clip; _prevTime = src0.time; }
            MusicManager.instance.PlayTrack(music, musicStartSeconds);
            return;
        }
        var src = gameObject.AddComponent<AudioSource>();
        src.clip = music; src.time = Mathf.Clamp(musicStartSeconds, 0f, Mathf.Max(0f, music.length - 0.1f)); src.volume = musicVolume; src.loop = true; src.spatialBlend = 0f; src.Play();
    }

    // ------------------------------------------------------------------ path helpers

    Vector3 Pos(float d)
    {
        d = Mathf.Clamp(d, 0f, _total);
        int lo = 0, hi = _cum.Length - 1;
        while (hi - lo > 1) { int mid = (lo + hi) / 2; if (_cum[mid] <= d) lo = mid; else hi = mid; }
        float seg = _cum[hi] - _cum[lo];
        return seg < 1e-5f ? _pts[lo] : Vector3.Lerp(_pts[lo], _pts[hi], (d - _cum[lo]) / seg);
    }

    Vector3 Forward(float d)
    {
        Vector3 f = Pos(d + 0.4f) - Pos(d - 0.4f); f.y = 0f;
        return f.sqrMagnitude < 1e-6f ? transform.forward : f.normalized;
    }

    float DistanceOfKnot(int knot)
    {
        var sp = spline.Spline;
        knot = Mathf.Clamp(knot, 0, sp.Count - 1);
        Vector3 k = spline.transform.TransformPoint((Vector3)sp[knot].Position);
        int best = 0; float bestD = float.MaxValue;
        for (int i = 0; i < _pts.Length; i++)
        {
            float d = (_pts[i] - k).sqrMagnitude;
            if (d < bestD) { bestD = d; best = i; }
        }
        return _cum[best];
    }

    // How high the spline is above the ground at its start (0 = drawn on the ground, ~1.6 = drawn at eye level).
    float GroundOffset()
    {
        Vector3 p = _pts[0];
        var hits = Physics.RaycastAll(p + Vector3.up * 0.3f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue; bool found = false;
        foreach (var h in hits)
        {
            if (h.transform.IsChildOf(_player.transform)) continue;
            if (h.distance < best) { best = h.distance; found = true; }
        }
        return found ? Mathf.Max(0f, best - 0.3f) : 0f;
    }

    Vector3 PlayerPos(float d, float h0) { return Pos(d) + Vector3.down * h0; }

    Vector3 ThirdPersonTarget(float d, float h0)
    {
        return PlayerPos(d, h0) - Forward(d) * thirdPersonDistance + Vector3.up * thirdPersonHeight;
    }

    void PlacePlayer(float d, float h0, bool instant)
    {
        Vector3 pos = PlayerPos(d, h0);
        Quaternion rot = Quaternion.LookRotation(Forward(d));
        var t = _player.transform;
        t.position = pos;
        t.rotation = instant ? rot : Quaternion.Slerp(t.rotation, rot, 1f - Mathf.Exp(-8f * Time.deltaTime));
        var rb = _player.GetRigidBody;
        if (rb != null) { rb.position = t.position; rb.rotation = t.rotation; }
        if (instant) Physics.SyncTransforms();
    }

    static bool HasStateNamed(Animator anim, string name)
    {
        return anim.HasState(0, Animator.StringToHash(name)) || anim.HasState(0, Animator.StringToHash(anim.GetLayerName(0) + "." + name));
    }

    bool HasParam(Animator anim, string name, AnimatorControllerParameterType type)
    {
        if (string.IsNullOrEmpty(name)) return false;
        foreach (var p in anim.parameters) if (p.name == name && p.type == type) return true;
        return false;
    }

    // the idle to go back to: the one named in Idle State, else "Idle", else "Breathing Idle"
    string IdleName(Animator anim)
    {
        foreach (string n in new[] { idleState, "Idle", "Breathing Idle" })
            if (!string.IsNullOrEmpty(n) && HasStateNamed(anim, n)) return n;
        return null;
    }

    // The slow walk of the cutscene: the Bool parameter if the Animator has it, otherwise a crossfade by state name.
    void SetSlowWalk(bool on)
    {
        var anim = _player.GetAnim;
        if (anim == null) return;
        string idle = IdleName(anim);
        if (HasParam(anim, slowWalkParameter, AnimatorControllerParameterType.Bool))
        {
            anim.SetBool(slowWalkParameter, on);
            // Stopping: go straight to the idle by name too, so nothing else (running...) can take over.
            if (!on && idle != null) anim.CrossFadeInFixedTime(idle, 0.25f);
            return;
        }
        if (!on) { if (idle != null) anim.CrossFadeInFixedTime(idle, 0.25f); return; }
        if (on)
        {
            Debug.LogWarning("[Cutscene] The Animator has no Bool parameter '" + slowWalkParameter + "': playing the state '" + slowWalkState + "' by name. "
                + "Add the parameter and put it as the condition of the Any State -> " + slowWalkState + " transition.", this);
            if (HasStateNamed(anim, slowWalkState)) anim.CrossFadeInFixedTime(slowWalkState, 0.25f);
            else Debug.LogWarning("[Cutscene] No state named '" + slowWalkState + "' in the Animator.", this);
        }
    }

    void SetAnimSpeed(float v)
    {
        var anim = _player.GetAnim;
        if (anim != null) anim.SetFloat("Speed", v);
    }

    void SetPlayerVisible(bool on)
    {
        if (_playerRenderers == null) return;
        foreach (var r in _playerRenderers) if (r != null) r.enabled = on;
    }

    Vector3 NpcFocus()
    {
        var anim = deadNpc.GetComponentInChildren<Animator>();
        if (anim != null && anim.isHuman)
        {
            var head = anim.GetBoneTransform(HumanBodyBones.Head);
            if (head != null) return head.position + Vector3.down * 0.15f;
        }
        return deadNpc.position + Vector3.up * 1.3f;
    }

    // ------------------------------------------------------------------ fade

    IEnumerator Fade(float from, float to, float seconds)
    {
        if (_fade == null)
        {
            var go = new GameObject("CutsceneFade", typeof(Canvas), typeof(CanvasGroup));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 32000;
            _fade = go.GetComponent<CanvasGroup>(); _fade.blocksRaycasts = false; _fade.interactable = false;
            var img = new GameObject("Black", typeof(RectTransform)).AddComponent<Image>();
            img.transform.SetParent(go.transform, false);
            img.color = Color.black; img.raycastTarget = false;
            var rt = img.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
        for (float t = 0f; t < seconds; t += Time.deltaTime) { _fade.alpha = Mathf.Lerp(from, to, t / seconds); yield return null; }
        _fade.alpha = to;
    }
}
