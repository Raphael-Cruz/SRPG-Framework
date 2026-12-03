using System.Text;
using UnityEngine;

/// <summary>
/// A part of a scene made by an editor builder (e.g. Tools > SRPG > Jernborough > Build Scene). The builder rebuilds
/// a part only while nobody has touched it: tick Locked to keep your version for good. A part where anything was
/// moved, rotated, scaled, added, removed, renamed or switched on/off since the last build is skipped by itself too
/// (the builder says so in the Console). To let the builder remake a part, delete it (or untick Locked and Reset Hash).
/// </summary>
[DisallowMultipleComponent]
public class GeneratedSection : MonoBehaviour
{
    [Tooltip("ON: the builder never rebuilds this part (your edits are safe).")]
    public bool locked;

    [Tooltip("Fingerprint of the part as the builder left it (used to notice your edits).")]
    [HideInInspector] public string builtHash = "";

    /// <summary>Something in this part was changed by hand since the builder made it.</summary>
    public bool EditedSinceBuild => !string.IsNullOrEmpty(builtHash) && Hash() != builtHash;

    public void Stamp() => builtHash = Hash();

    [ContextMenu("Reset Hash (let the builder rebuild it)")]
    void ResetHash() => builtHash = "";

    /// <summary>Fingerprint of the hierarchy: names, on/off, and every transform (rounded to the centimetre / tenth of a degree).</summary>
    public string Hash()
    {
        var sb = new StringBuilder(4096);
        Walk(transform, sb);
        return Hash128.Compute(sb.ToString()).ToString();
    }

    static void Walk(Transform t, StringBuilder sb)
    {
        Vector3 p = t.localPosition, r = t.localEulerAngles, s = t.localScale;
        sb.Append(t.name).Append(t.gameObject.activeSelf ? '+' : '-')
          .Append(Mathf.RoundToInt(p.x * 100)).Append(',').Append(Mathf.RoundToInt(p.y * 100)).Append(',').Append(Mathf.RoundToInt(p.z * 100)).Append('|')
          .Append(Mathf.RoundToInt(r.x * 10) % 3600).Append(',').Append(Mathf.RoundToInt(r.y * 10) % 3600).Append(',').Append(Mathf.RoundToInt(r.z * 10) % 3600).Append('|')
          .Append(Mathf.RoundToInt(s.x * 100)).Append(',').Append(Mathf.RoundToInt(s.y * 100)).Append(',').Append(Mathf.RoundToInt(s.z * 100))
          .Append('[').Append(t.childCount).Append(']');
        for (int i = 0; i < t.childCount; i++) Walk(t.GetChild(i), sb);
    }
}
