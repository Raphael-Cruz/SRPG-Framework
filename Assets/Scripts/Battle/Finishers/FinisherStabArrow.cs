using UnityEngine;

/// <summary>
/// An archer's finisher (FinisherData.stabArrow): an arrow held in the attacker's right fist like a dagger, its head
/// pointed at the victim's body every frame; Stick() drives it in and leaves it there (parented to that bone, so it
/// rides along with the death). The model is a copy of the attacker's ArrowAnimationAttackEvent template.
/// Added at runtime by FinisherCutscene; nothing to set up.
/// </summary>
public class FinisherStabArrow : MonoBehaviour
{
    Animator _hand;
    Transform _aim;
    Vector3 _tipLocal;          // axis out of the head, in the arrow's own space
    float _ahead, _behind;      // world metres from the pivot to the head / to the tail
    float _grip, _maxPitch = 90f;
    Vector3 _fwd;               // the attacker's line: the head always goes in from the attacker's side
    float _born;
    Vector3 _scale;
    bool _stuck;
    bool _flying;
    Vector3 _relHead;           // where the head was when the string let go

    public bool Stuck => _stuck;
    public bool Flying => _flying;
    /// <summary>On the string (a bow shot): tail at the right fist, pointing at the bow hand.</summary>
    public bool Nocked { get; set; }

    public static FinisherStabArrow Spawn(Animator attacker, Transform aim, float grip, float maxPitch, Vector3 forward)
    {
        if (attacker == null || aim == null) return null;
        var ev = attacker.GetComponentInParent<Unit>() != null
            ? attacker.GetComponentInParent<Unit>().GetComponentInChildren<ArrowAnimationAttackEvent>(true)
            : attacker.GetComponentInChildren<ArrowAnimationAttackEvent>(true);
        GameObject template = ev != null ? ev.ArrowTemplate : null;
        if (template == null) return null;

        GameObject go = Instantiate(template);
        go.name = "FinisherArrow";
        go.transform.localScale = template.transform.lossyScale;
        go.SetActive(true);
        var s = go.AddComponent<FinisherStabArrow>();
        s._hand = attacker; s._aim = aim; s._grip = grip; s._maxPitch = maxPitch; forward.y = 0f; s._fwd = forward.sqrMagnitude > 0.0001f ? forward.normalized : attacker.transform.forward; s._born = Time.time; s._scale = go.transform.localScale;
        s._tipLocal = ev.ArrowTipAxis(go.transform);
        s.Measure();
        go.transform.localScale = s._scale * 0.01f;
        return s;
    }

    void Measure()
    {
        float min = 0f, max = 0f; bool has = false;
        Matrix4x4 toRoot = transform.worldToLocalMatrix;
        foreach (MeshFilter mf in GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            Matrix4x4 m = toRoot * mf.transform.localToWorldMatrix;
            Bounds b = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                float d = Vector3.Dot(m.MultiplyPoint3x4(c), _tipLocal);
                if (!has) { min = max = d; has = true; } else { min = Mathf.Min(min, d); max = Mathf.Max(max, d); }
            }
        }
        float k = transform.TransformVector(_tipLocal).magnitude;   // own space → world metres
        _ahead = Mathf.Max(0f, max) * k; _behind = Mathf.Max(0f, -min) * k;
    }

    Vector3 Fist()
    {
        Transform h = _hand.GetBoneTransform(HumanBodyBones.RightHand);
        Transform m = _hand.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
        if (h == null) return _hand.transform.position;
        return m != null ? Vector3.Lerp(h.position, m.position, 0.6f) : h.position;
    }

    Vector3 BowGrip()
    {
        Transform h = _hand.GetBoneTransform(HumanBodyBones.LeftHand);
        Transform m = _hand.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
        if (h == null) return Fist() + _fwd;
        return m != null ? Vector3.Lerp(h.position, m.position, 0.5f) : h.position;
    }

    /// <summary>No steeper than Max Pitch below the horizon (a punch, not a hammer blow).</summary>
    Vector3 Flatten(Vector3 dir)
    {
        Vector3 h = new Vector3(dir.x, 0f, dir.z);
        if (h.sqrMagnitude < 0.0001f || _maxPitch >= 89f) return dir;
        float pitch = Mathf.Atan2(-dir.y, h.magnitude) * Mathf.Rad2Deg;
        if (pitch <= _maxPitch) return dir;
        float r = _maxPitch * Mathf.Deg2Rad;
        return (h.normalized * Mathf.Cos(r) + Vector3.down * Mathf.Sin(r)).normalized;
    }

    /// <summary>From the fist to the target, but always pointing away from the attacker: a fist that has already
    /// passed the target must not drive the arrow in from behind.</summary>
    Vector3 Aim(Vector3 fist)
    {
        Vector3 d = _aim.position - fist;
        Vector3 h = new Vector3(d.x, 0f, d.z);
        float ahead = Vector3.Dot(h, _fwd);
        if (ahead < 0.2f) h += _fwd * (0.2f - ahead);
        d = h + Vector3.up * d.y;
        return d.sqrMagnitude > 0.0001f ? Flatten(d.normalized) : _fwd;
    }

    void Pose(Vector3 fist, Vector3 dir)
    {
        float along = -_behind + _grip * (_ahead + _behind);       // the grip point, measured from the pivot
        transform.SetPositionAndRotation(fist - dir * along, Quaternion.FromToRotation(_tipLocal, dir));
    }

    void LateUpdate()
    {
        if (_stuck || _flying || _hand == null || _aim == null) return;
        float g = Mathf.Clamp01((Time.time - _born) / 0.08f);       // pops out of the fist
        transform.localScale = _scale * Mathf.Max(0.01f, g);
        Vector3 fist = Fist();
        Vector3 dir = Aim(fist);
        if (Nocked)
        {
            Vector3 d = BowGrip() - fist;
            if (d.sqrMagnitude > 0.0001f) dir = d.normalized;
        }
        Pose(fist, dir);
    }

    /// <summary>The middle of the bow at the target's height (within 'tolerance' m): the arrow would leave the bow
    /// on the line to the target.</summary>
    public bool BowOnTargetLine(float tolerance)
    {
        if (_hand == null || _aim == null) return false;
        return Mathf.Abs(BowGrip().y - _aim.position.y) <= tolerance;
    }

    /// <summary>The string lets go: from here on Fly() moves it.</summary>
    public void Release()
    {
        if (_stuck || _flying) return;
        transform.localScale = _scale;
        _relHead = transform.position + transform.TransformDirection(_tipLocal).normalized * _ahead;
        _flying = true;
    }

    /// <summary>In flight: u 0 = left the bow, 1 = at the target bone.</summary>
    public void Fly(float u)
    {
        if (!_flying || _stuck || _aim == null) return;
        Vector3 dir = _aim.position - _relHead;
        if (dir.sqrMagnitude < 0.0001f) return;
        dir.Normalize();
        Vector3 head = Vector3.Lerp(_relHead, _aim.position, Mathf.Clamp01(u));
        transform.SetPositionAndRotation(head - dir * _ahead, Quaternion.FromToRotation(_tipLocal, dir));
    }

    /// <summary>The blow: the head goes into the body ('depth' past the bone) along the line from the fist,
    /// and the arrow stays there.</summary>
    public void Stick(float depth)
    {
        if (_stuck || _aim == null) return;
        transform.localScale = _scale;
        Vector3 fist = _hand != null ? Fist() : transform.position;
        Vector3 dir = Aim(fist);
        if (_flying && (_aim.position - _relHead).sqrMagnitude > 0.0001f) dir = (_aim.position - _relHead).normalized;
        Vector3 head = _aim.position + dir * depth;
        transform.SetPositionAndRotation(head - dir * _ahead, Quaternion.FromToRotation(_tipLocal, dir));
        transform.SetParent(_aim, true);
        _stuck = true;
    }
}
