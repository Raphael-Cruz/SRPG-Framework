using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Drives the shoulder helper bones of a character's clothes. A helper bone ("Helper_LeftShoulder") sits on the upper
/// arm's joint, under the collarbone, and turns HALF as much as the upper arm. The cloth around the shoulder is skinned
/// to it, so raising the arm bends the shoulder smoothly instead of tearing it.
/// The animations do not move the helpers: this component does it every frame, after the Animator.
/// Put it on the character (any object above the skeleton). It finds every "Helper_*Shoulder" bone by itself.
/// </summary>
[DefaultExecutionOrder(100)]
public class HelperBoneDriver : MonoBehaviour
{
    [Tooltip("How much of the upper arm's turn the helper follows (0.5 = half, 1 = all). 0.8-1 looked best on Einer.")]
    [Range(0f, 1f)] public float follow = 0.9f;

    class Pair { public Transform helper, source; public Quaternion rest; }
    readonly List<Pair> _pairs = new List<Pair>();

    void Awake()
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (!t.name.StartsWith("Helper_") || !t.name.EndsWith("Shoulder")) continue;
            string side = t.name.Substring("Helper_".Length, t.name.Length - "Helper_".Length - "Shoulder".Length);   // Left / Right
            Transform source = FindSibling(t, side + "Arm");
            if (source == null) { Debug.LogWarning("[HelperBoneDriver] No upper-arm bone next to " + t.name + ".", this); continue; }
            // the helper is never animated, so its current rotation IS the rest rotation (the same as the arm's rest)
            _pairs.Add(new Pair { helper = t, source = source, rest = t.localRotation });
        }
        if (_pairs.Count == 0) Debug.LogWarning("[HelperBoneDriver] No Helper_*Shoulder bones under " + name + ".", this);
    }

    void LateUpdate()
    {
        foreach (Pair p in _pairs)
        {
            Quaternion turn = Quaternion.Inverse(p.rest) * p.source.localRotation;      // the arm's turn away from its rest
            p.helper.localRotation = p.rest * Quaternion.Slerp(Quaternion.identity, turn, follow);
            p.helper.localPosition = p.source.localPosition;
        }
    }

    // the upper-arm bone has the same parent (the collarbone) and its name ends with "LeftArm" / "RightArm"
    static Transform FindSibling(Transform helper, string endsWith)
    {
        Transform parent = helper.parent;
        if (parent == null) return null;
        foreach (Transform c in parent)
            if (c != helper && c.name.EndsWith(endsWith) && !c.name.EndsWith("ForeArm")) return c;
        return null;
    }
}
