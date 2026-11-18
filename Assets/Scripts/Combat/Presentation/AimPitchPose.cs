using UnityEngine;

/// <summary>
/// Bends a humanoid's spine (Spine, Chest, UpperChest = Spine / Spine1 / Spine2 on Mixamo rigs) up or down so the
/// upper body aims at a point - e.g. an archer shooting into the sky for a rain of arrows. Runs AFTER the animation
/// (LateUpdate), only during a frame window of the clip playing, blending in and out. Added at runtime by the skill
/// (SkillPresentation > Caster > Aim at the projectile's angle).
/// </summary>
public class AimPitchPose : MonoBehaviour
{
    Animator _anim;
    Transform[] _bones;
    static readonly float[] Share = { 0.25f, 0.35f, 0.40f };   // how much of the bend each spine bone takes

    Transform _aim;
    int _from, _until, _blend;
    float _extra;
    bool _on;

    /// <summary>Start aiming at 'aim' between these frames of the clip now playing (blend = frames to ease in / out).
    /// extraDegrees adds to the computed angle (+ = higher).</summary>
    public static AimPitchPose Begin(Animator animator, Transform aim, int fromFrame, int untilFrame, int blendFrames, float extraDegrees)
    {
        if (animator == null || !animator.isHuman || aim == null) return null;
        var p = animator.GetComponent<AimPitchPose>();
        if (p == null) p = animator.gameObject.AddComponent<AimPitchPose>();
        p._anim = animator;
        p._bones = new[]
        {
            animator.GetBoneTransform(HumanBodyBones.Spine),
            animator.GetBoneTransform(HumanBodyBones.Chest),
            animator.GetBoneTransform(HumanBodyBones.UpperChest)
        };
        p._aim = aim; p._from = fromFrame; p._until = Mathf.Max(fromFrame + 1, untilFrame);
        p._blend = Mathf.Max(1, blendFrames); p._extra = extraDegrees; p._on = true;
        p.enabled = true;
        return p;
    }

    public void Stop() { _on = false; enabled = false; }

    void LateUpdate()
    {
        if (!_on || _anim == null || _aim == null) return;

        // the frame of the clip now playing
        AnimatorClipInfo[] clips = _anim.GetCurrentAnimatorClipInfo(0);
        if (clips.Length == 0 || clips[0].clip == null) return;
        AnimatorStateInfo st = _anim.GetCurrentAnimatorStateInfo(0);
        AnimationClip clip = clips[0].clip;
        float frame = Mathf.Clamp01(st.normalizedTime) * clip.length * clip.frameRate;

        // weight: 0 before 'from', eases in over 'blend' frames, holds, eases out after 'until'
        float w = Mathf.Clamp01((frame - _from) / _blend) * (1f - Mathf.Clamp01((frame - _until) / _blend));
        if (_anim.IsInTransition(0) && st.normalizedTime < 0.05f) w = 0f;
        if (w <= 0.0001f) return;
        w = Mathf.SmoothStep(0f, 1f, w);

        // the angle from the chest to the aim point (the projectile's angle), around the body's right axis
        Transform chest = _bones[1] != null ? _bones[1] : transform;
        Vector3 to = _aim.position - chest.position;
        Vector3 flat = new Vector3(to.x, 0f, to.z);
        float pitch = Mathf.Clamp(Mathf.Atan2(to.y, Mathf.Max(0.01f, flat.magnitude)) * Mathf.Rad2Deg + _extra, -60f, 70f);
        Unit owner = GetComponentInParent<Unit>();
        Vector3 right = owner != null ? owner.transform.right : transform.right;   // the character's own right side

        for (int i = 0; i < _bones.Length; i++)
        {
            if (_bones[i] == null) continue;
            // negative angle around 'right' tilts the forward axis up (Unity is left-handed)
            _bones[i].rotation = Quaternion.AngleAxis(-pitch * Share[i] * w, right) * _bones[i].rotation;
        }
    }
}
