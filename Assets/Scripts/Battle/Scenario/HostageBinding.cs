using System.Collections;
using UnityEngine;

/// <summary>
/// The post and rope a hostage is tied to (prefab/model Art/3D assets/Props/HostagePost).
/// While the hostage (HostageRescue / SpawnPoint 'Captive') is captive it sits against the post in its Animator's
/// 'Captive State'; the moment it is freed the rope drops to the ground and it stands up (back to Idle).
/// Put it on the HostagePost object in the battle scene; with 'Align To Hostage' on it moves itself behind the
/// hostage when the battle starts, so the spawn point can change without touching it.
/// </summary>
public class HostageBinding : MonoBehaviour
{
    [Tooltip("The hostage (its UnitData, same as on the SpawnPoint / HostageRescue).")]
    public UnitData hostage;
    [Tooltip("The rope object (child 'Rope' of the model). It drops when the hostage is freed.")]
    public Transform rope;
    [Tooltip("Animator state played while tied (sitting against the post).")]
    public string captiveState = "Captive";
    [Tooltip("State it goes back to once freed.")]
    public string freedState = "Idle";
    [Tooltip("Seconds of the blend from sitting to standing.")]
    public float standUpBlend = 0.6f;

    [Header("Sitting spot (while tied)")]
    [Tooltip("World offset (metres) of where the hostage sits, from its tile spot - to keep its legs and hands out of nearby props. " +
             "Once freed it stands up right there (clear of the post) and its next move starts from there.")]
    public Vector3 captiveShift = Vector3.zero;
    [Tooltip("ON = while tied it faces 'Captive Yaw' (world degrees) instead of its spawn direction.")]
    public bool overrideYaw = false;
    public float captiveYaw = 0f;

    [Header("Placement")]
    [Tooltip("ON = at the start of the battle the post moves behind the hostage (keeps working if the spawn point moves).")]
    public bool alignToHostage = true;
    [Tooltip("Where the post stands, in the hostage's own frame (metres): z negative = behind it.")]
    public Vector3 offsetFromHostage = new Vector3(0f, -0.02f, -0.48f);
    [Tooltip("Extra turn of the post around Y after aligning (degrees).")]
    public float extraYaw = 0f;

    [Header("Rope drop")]
    [Tooltip("Seconds the rope takes to slide down the post.")]
    public float ropeDropTime = 0.45f;

    Unit _unit;
    Animator _anim;
    bool _freed;
    Quaternion _tileRot;

    IEnumerator Start()
    {
        while (_unit == null)
        {
            if (UnitManager.Instance != null)
                foreach (Unit u in UnitManager.Instance.Units)
                    if (u != null && u.Data == hostage) { _unit = u; break; }
            if (_unit == null) yield return null;
        }
        yield return null;   // let the spawner snap it onto its tile first
        _anim = _unit.GetComponentInChildren<Animator>();
        _tileRot = _unit.transform.rotation;
        if (_unit.IsCaptive)
            _unit.transform.SetPositionAndRotation(_unit.transform.position + captiveShift,
                overrideYaw ? Quaternion.Euler(0f, captiveYaw, 0f) : _tileRot);
        if (alignToHostage) Align();
        if (!_unit.IsCaptive) { Drop(instant: true); yield break; }
        PlayCaptive(0f);
    }

    void Align()
    {
        Quaternion rot = Quaternion.Euler(0f, _unit.transform.eulerAngles.y, 0f);
        // the model's front (the side the rope loops toward) is its -Z, so it turns to face away from the hostage
        transform.SetPositionAndRotation(_unit.transform.position + rot * offsetFromHostage, rot * Quaternion.Euler(0f, 180f + extraYaw, 0f));
    }

    void PlayCaptive(float blend)
    {
        if (_anim == null || string.IsNullOrEmpty(captiveState)) return;
        int hash = Animator.StringToHash(captiveState);
        if (!_anim.HasState(0, hash)) { Debug.LogWarning($"[HostageBinding] '{_anim.name}' has no '{captiveState}' state.", this); return; }
        if (blend > 0f) _anim.CrossFadeInFixedTime(hash, blend, 0); else _anim.Play(hash, 0, 0f);
    }

    void Update()
    {
        if (_unit == null || _freed) return;
        if (!_unit.IsCaptive || !_unit.IsAlive) { Drop(instant: false); return; }

        // keep the pose: anything that kicked the animator out of it (turn flags, a stray trigger) is undone
        if (_anim != null && !_anim.IsInTransition(0) && !_anim.GetCurrentAnimatorStateInfo(0).IsName(captiveState))
            PlayCaptive(0.1f);
    }

    /// <summary>The hostage is gone (never freed, and nowhere to be found after the battle): only the ropes stay,
    /// lying at the foot of the post.</summary>
    public void Vanish()
    {
        if (_vanished) return;
        _vanished = true;
        bool ropeDown = _freed;
        _freed = true;
        if (rope != null && !ropeDown) StartCoroutine(DropRope(true));
        if (_unit != null) _unit.gameObject.SetActive(false);
    }

    bool _vanished;

    void Drop(bool instant)
    {
        _freed = true;
        if (!instant && _unit != null && _unit.IsAlive && _anim != null && _anim.HasState(0, Animator.StringToHash(freedState)))
            _anim.CrossFadeInFixedTime(freedState, standUpBlend, 0);
        if (!instant && _unit != null) StartCoroutine(TurnBack());
        if (rope != null) StartCoroutine(DropRope(instant));
    }

    // stands up where it sat (going back to the tile centre would put it inside the post) and turns back to its
    // spawn direction
    IEnumerator TurnBack()
    {
        Quaternion r0 = _unit.transform.rotation;
        for (float t = 0f; t < 1f; )
        {
            t += Time.deltaTime / Mathf.Max(0.05f, standUpBlend);
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            _unit.transform.rotation = Quaternion.Slerp(r0, _tileRot, k);
            yield return null;
        }
    }

    IEnumerator DropRope(bool instant)
    {
        // slides down the post and settles on the ground as loose coils (the rope's pivot is the post foot,
        // so squashing its height lays the loops on the ground)
        Vector3 from = rope.localPosition, to = from + Vector3.up * 0.01f;
        Vector3 s0 = rope.localScale, s1 = Vector3.Scale(s0, new Vector3(1.1f, 0.12f, 1.1f));
        float t = instant ? 1f : 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.05f, ropeDropTime);
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t)) * Mathf.Clamp01(t);
            rope.localPosition = Vector3.Lerp(from, to, k);
            rope.localScale = Vector3.Lerp(s0, s1, k);
            yield return null;
        }
        rope.localPosition = to; rope.localScale = s1;
    }
}
