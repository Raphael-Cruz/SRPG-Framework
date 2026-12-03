using UnityEngine;
using UnityEngine.UI;

/// <summary>Makes a glow image (e.g. the shop's gold selector) breathe: its alpha goes up and down.</summary>
[RequireComponent(typeof(Graphic))]
public class UIGlowPulse : MonoBehaviour
{
    [Range(0f, 1f)] public float minAlpha = 0.55f;
    [Range(0f, 1f)] public float maxAlpha = 1f;
    [Tooltip("Breaths per second.")] public float speed = 1.4f;

    Graphic _g;

    void Awake() { _g = GetComponent<Graphic>(); }

    void Update()
    {
        if (_g == null) return;
        float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * speed * Mathf.PI * 2f);
        Color c = _g.color; c.a = Mathf.Lerp(minAlpha, maxAlpha, k); _g.color = c;
    }
}
