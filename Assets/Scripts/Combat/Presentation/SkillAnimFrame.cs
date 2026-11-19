using UnityEngine;

/// <summary>
/// The frame of the SKILL's animation an Animator is at. Right after the trigger the Animator is still blending out
/// of Idle: reading the "current" clip then gives Idle's frame (long, looping), which made frame-based effects start
/// at once whatever frame was set. This reads the clip being blended INTO, and ignores looping clips (Idle, walk).
/// </summary>
public static class SkillAnimFrame
{
    /// <summary>False while the skill's (non-looping) clip is not playing yet.</summary>
    public static bool TryGet(Animator anim, out float frame, out AnimationClip clip)
    {
        frame = 0f; clip = null;
        if (anim == null) return false;

        bool next = anim.IsInTransition(0);
        AnimatorClipInfo[] clips = next ? anim.GetNextAnimatorClipInfo(0) : anim.GetCurrentAnimatorClipInfo(0);
        if (clips.Length == 0 || clips[0].clip == null) return false;
        clip = clips[0].clip;
        if (clip.isLooping) { clip = null; return false; }           // Idle / walking: not the skill yet (or anymore)

        AnimatorStateInfo st = next ? anim.GetNextAnimatorStateInfo(0) : anim.GetCurrentAnimatorStateInfo(0);
        frame = Mathf.Clamp01(st.normalizedTime) * clip.length * clip.frameRate;
        return true;
    }
}
