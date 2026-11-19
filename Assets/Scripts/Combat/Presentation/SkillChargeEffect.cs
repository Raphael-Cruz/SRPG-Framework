using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Where on the body an effect sits.</summary>
public enum BodyPoint { Root, Hips, Chest, Head, RightHand, LeftHand, RightFoot, LeftFoot }

/// <summary>
/// A "charge and release" effect on the skill's user (e.g. Hovl's 'Charge slash'). Driven by
/// SkillPresentation > Caster - charge effect:
///  - the effect is the presentation's Charge Prefab, spawned on a chosen bone (it follows it), or - when no prefab
///    is set - a child object of the user's prefab found by name (kept OFF);
///  - it starts at a frame of the animation; its CHARGE part (whatever emits before the effect's release time) plays
///    at normal speed and repeats, so it stays full however long the charge lasts;
///  - when the projectile leaves (the clip's FireArrow) its RELEASE part fires (e.g. a slash wave), pointing where
///    the projectile goes; then the effect goes away.
/// </summary>
public class SkillChargeEffect : MonoBehaviour
{
    GameObject _fx;
    GameObject _holder;                    // the scale-cancelling parent of a spawned effect
    bool _spawned;                         // made from the prefab (destroyed at the end) or the unit's own child (switched off)
    readonly List<ParticleSystem> _charge = new List<ParticleSystem>();
    readonly List<ParticleSystem> _release = new List<ParticleSystem>();
    Animator _anim;
    Transform _aim;
    int _fromFrame;
    float _releaseAt;                      // the effect's own second of its release (Hovl 'Charge slash': 0.5)
    bool _hasFireEvent, _started, _released;
    float _startedAt;

    public static Transform Bone(Unit user, BodyPoint point)
    {
        if (user == null) return null;
        Animator a = user.GetComponentInChildren<Animator>();
        if (point == BodyPoint.Root || a == null || !a.isHuman) return user.transform;
        HumanBodyBones b = point switch
        {
            BodyPoint.Hips => HumanBodyBones.Hips,
            BodyPoint.Chest => HumanBodyBones.Chest,
            BodyPoint.Head => HumanBodyBones.Head,
            BodyPoint.RightHand => HumanBodyBones.RightHand,
            BodyPoint.LeftHand => HumanBodyBones.LeftHand,
            BodyPoint.RightFoot => HumanBodyBones.RightFoot,
            _ => HumanBodyBones.LeftFoot
        };
        Transform t = a.GetBoneTransform(b);
        return t != null ? t : user.transform;
    }

    /// <summary>Arms the effect for the animation now starting (null = the skill has no charge effect).</summary>
    public static SkillChargeEffect Begin(Unit user, SkillPresentation p, Transform aim)
    {
        if (user == null || p == null) return null;
        if (p.chargePrefab == null && string.IsNullOrEmpty(p.chargeObjectName)) return null;

        var c = user.GetComponent<SkillChargeEffect>();
        if (c == null) c = user.gameObject.AddComponent<SkillChargeEffect>();
        c.Cleanup();

        if (p.chargePrefab != null)
        {
            // spawned on the chosen bone, following it; its size in the world is the prefab's (x Charge Scale)
            // a holder on the bone cancels the bone's scale (rigs are often scaled x100+); the effect keeps its OWN
            // scale under it, because many particle systems use Local scaling (they ignore their parents' scale)
            Transform bone = Bone(user, p.chargeBone);
            var holder = new GameObject(p.chargePrefab.name + " (charge)").transform;
            holder.SetParent(bone, false);
            Vector3 ls = bone.lossyScale;
            holder.localScale = new Vector3(1f / Mathf.Max(1e-5f, ls.x), 1f / Mathf.Max(1e-5f, ls.y), 1f / Mathf.Max(1e-5f, ls.z));
            holder.position = bone.position + user.transform.rotation * p.chargeOffset;   // offset in metres: right, up, forward

            GameObject fx = Instantiate(p.chargePrefab, holder);
            fx.SetActive(false);
            fx.transform.localPosition = Vector3.zero;
            fx.transform.localScale = p.chargePrefab.transform.localScale * p.chargeScale;
            c._fx = fx; c._spawned = true; c._holder = holder.gameObject;
        }
        else
        {
            Transform fx = FindChild(user.transform, p.chargeObjectName);
            if (fx == null) { Debug.LogWarning("[SkillCharge] '" + p.chargeObjectName + "' not found on " + user.name, user); return null; }
            fx.gameObject.SetActive(false);
            c._fx = fx.gameObject; c._spawned = false;
        }

        c._anim = user.GetComponentInChildren<Animator>();
        c._aim = aim;
        c._fromFrame = p.chargeFromFrame;
        c._releaseAt = Mathf.Max(0.01f, p.chargeReleaseTime);
        c._started = c._released = false;
        c.Classify();
        c.enabled = true;

        // archers: the release is their FireArrow event (the moment the projectile leaves)
        ArrowAnimationAttackEvent archer = user.GetComponentInChildren<ArrowAnimationAttackEvent>(true);
        c._hasFireEvent = archer != null;
        if (archer != null) { archer.Fired -= c.Release; archer.Fired += c.Release; }
        return c;
    }

    static Transform FindChild(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (string.Equals(t.name, name, System.StringComparison.OrdinalIgnoreCase)) return t;
        return null;
    }

    // charge part = emits before the release time; release part = only emits at / after it
    void Classify()
    {
        _charge.Clear(); _release.Clear();
        foreach (ParticleSystem ps in _fx.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.EmissionModule e = ps.emission;
            bool early = e.rateOverTime.constantMax > 0f || e.rateOverDistance.constantMax > 0f || e.burstCount == 0;
            for (int i = 0; i < e.burstCount && !early; i++)
                if (e.GetBurst(i).time < _releaseAt - 0.001f) early = true;
            (early ? _charge : _release).Add(ps);

            ParticleSystem.MainModule m = ps.main;      // nothing starts by itself: this script plays each part
            m.playOnAwake = false;
            m.simulationSpeed = 1f;
        }
    }

    // the frame of the skill's clip (-1 while it is not playing yet: still blending out of Idle)
    float CurrentFrame()
    {
        return SkillAnimFrame.TryGet(_anim, out float frame, out _) ? frame : -1f;
    }

    void Update()
    {
        if (_fx == null) { enabled = false; return; }

        float now = CurrentFrame();
        if (!_started && now >= 0f && now >= _fromFrame)
        {
            _started = true;
            _startedAt = Time.time;
            foreach (ParticleSystem ps in _charge)
            {
                // the charge repeats every 'release time' seconds, at normal speed, until the release
                ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                ParticleSystem.MainModule m = ps.main;
                m.duration = _releaseAt;
                m.loop = true;
            }
            foreach (ParticleSystem ps in _release)
            {
                ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                ParticleSystem.MainModule m = ps.main;
                m.loop = false;
            }
            Aim();
            _fx.SetActive(true);
            foreach (ParticleSystem ps in _charge) ps.Play(false);
        }

        if (_started && !_released)
        {
            Aim();                                  // keeps pointing where the projectile will go
            // no FireArrow event: release after one charge cycle
            if (!_hasFireEvent && Time.time - _startedAt >= _releaseAt) Release();
        }
    }

    void Aim()
    {
        if (_aim == null || _fx == null) return;
        Vector3 dir = _aim.position - _fx.transform.position;
        if (dir.sqrMagnitude > 0.0001f) _fx.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
    }

    /// <summary>The projectile left: the charge stops (its particles fade), the release part fires along the projectile.</summary>
    public void Release()
    {
        if (!_started || _released || _fx == null) return;
        _released = true;
        Aim();
        foreach (ParticleSystem ps in _charge) ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        foreach (ParticleSystem ps in _release)
        {
            // jump to just before its release moment, so it fires now
            ps.Simulate(Mathf.Max(0f, _releaseAt - 0.005f), false, true, false);
            ps.Play(false);
        }
        StartCoroutine(OffLater());
    }

    IEnumerator OffLater()
    {
        yield return new WaitForSeconds(1.2f);
        Cleanup();
        Stop();
    }

    void Cleanup()
    {
        if (_fx == null) return;
        if (_spawned) Destroy(_holder != null ? _holder : _fx); else _fx.SetActive(false);
        _fx = null; _holder = null;
    }

    public void Stop()
    {
        ArrowAnimationAttackEvent archer = GetComponentInChildren<ArrowAnimationAttackEvent>(true);
        if (archer != null) archer.Fired -= Release;
        enabled = false;
    }
}
