using UnityEngine;

/// <summary>
/// "Seeing stars": the children named Star* circle round in a flat ellipse, each one turned to the camera, twinkling
/// and spinning. Put on the root of the Dazed prefab (Resources/Effects/Dazed); FinishingBlowKneel places it over the
/// head. Tune the orbit here; the stars' look (sprite, colour, size) on the children.
/// </summary>
public class DazedEffect : MonoBehaviour
{
    public float radius = 0.26f;
    [Tooltip("Depth of the ellipse compared with its width.")]
    public float flatten = 0.45f;
    [Tooltip("Degrees per second round the head.")]
    public float orbitSpeed = 160f;
    public float bobHeight = 0.04f, bobSpeed = 3f;
    [Tooltip("Degrees per second each star spins on itself.")]
    public float spinSpeed = 180f;
    [Range(0f, 1f)] public float twinkle = 0.35f;
    [Tooltip("Seconds to pop in.")]
    public float popIn = 0.25f;

    Transform[] _stars;
    Vector3[] _scales;
    SpriteRenderer[] _sprites;
    float _born;

    void Awake()
    {
        var list = new System.Collections.Generic.List<Transform>();
        foreach (Transform c in transform) if (c.name.StartsWith("Star")) list.Add(c);
        _stars = list.ToArray();
        _scales = new Vector3[_stars.Length];
        _sprites = new SpriteRenderer[_stars.Length];
        for (int i = 0; i < _stars.Length; i++) { _scales[i] = _stars[i].localScale; _sprites[i] = _stars[i].GetComponent<SpriteRenderer>(); }
        _born = Time.time;
    }

    void LateUpdate()
    {
        Camera cam = Camera.main;
        float t = Time.time;
        float pop = popIn > 0f ? Mathf.Clamp01((t - _born) / popIn) : 1f;
        pop = 1f - (1f - pop) * (1f - pop);
        int n = _stars.Length;
        for (int i = 0; i < n; i++)
        {
            Transform s = _stars[i];
            if (s == null) continue;
            float a = (t * orbitSpeed + i * 360f / n) * Mathf.Deg2Rad;
            s.localPosition = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(t * bobSpeed + i * 1.7f) * bobHeight, Mathf.Sin(a) * radius * flatten);
            if (cam != null) s.rotation = Quaternion.LookRotation(s.position - cam.transform.position, cam.transform.up) * Quaternion.Euler(0f, 0f, t * spinSpeed + i * 40f);
            float tw = 1f - twinkle * (0.5f + 0.5f * Mathf.Sin(t * 6f + i * 2.1f));
            s.localScale = _scales[i] * pop * Mathf.Lerp(1f, tw, 0.6f);
            if (_sprites[i] != null) { Color c = _sprites[i].color; c.a = tw; _sprites[i].color = c; }
        }
    }
}
