using UnityEngine;

/// <summary>The pulsing marker over a clue while Gunnar's Instinct is held (a camera-facing quad, drawn over walls).
/// Gold = not examined yet, pale blue = already in the notebook.</summary>
public class InstinctMarker : MonoBehaviour
{
    public Color fresh = new Color(1f, 0.78f, 0.35f, 1f);
    public Color known = new Color(0.55f, 0.75f, 1f, 0.55f);
    public float size = 0.42f, pulse = 0.18f, speed = 3.2f;
    public Light glow;

    Renderer _r;
    MaterialPropertyBlock _mpb;
    float _k;
    bool _known;

    void Awake() { _r = GetComponentInChildren<Renderer>(); _mpb = new MaterialPropertyBlock(); Set(0f, false); }

    public void Set(float k, bool known) { _k = k; _known = known; if (_r != null) _r.enabled = k > 0.01f; if (glow != null) glow.enabled = k > 0.01f; }

    void LateUpdate()
    {
        if (_r == null || _k <= 0.01f) return;
        Camera cam = Camera.main;
        if (cam != null) transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position, cam.transform.up);
        float s = size * (1f + pulse * Mathf.Sin(Time.unscaledTime * speed));
        if (cam != null) s *= Mathf.Clamp(Vector3.Distance(cam.transform.position, transform.position) / 6f, 0.7f, 2.2f);
        transform.localScale = Vector3.one * s / Mathf.Max(0.0001f, transform.parent != null ? transform.parent.lossyScale.x : 1f);
        Color c = _known ? known : fresh;
        c.a *= _k;
        _mpb.SetColor("_BaseColor", c);
        _r.SetPropertyBlock(_mpb);
        if (glow != null) { glow.color = c; glow.intensity = 1.6f * _k; }
    }
}
