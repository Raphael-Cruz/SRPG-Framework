using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Fades a unit out (its meshes go see-through to invisible) and back in again, putting its own materials back after.
/// Used by FinisherCutscene: every other unit in the shot vanishes while the finishing move plays.
/// Same fade materials as the death fade (Resources/Effects/Death/FadeLit, FadeSimpleLit).
/// </summary>
public class UnitGhost : MonoBehaviour
{
    static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    static readonly int MainTex = Shader.PropertyToID("_MainTex");
    static readonly int Color_ = Shader.PropertyToID("_Color");
    static Material _fadeLit, _fadeSimple;

    class Slot { public Renderer r; public Material[] original; public ShadowCastingMode shadows; public bool enabled; }

    readonly List<Slot> _slots = new List<Slot>();
    readonly List<Material> _fading = new List<Material>();
    readonly List<Color> _colors = new List<Color>();
    readonly List<Renderer> _others = new List<Renderer>();   // rings, sprites, particles: just switched off
    float _alpha = 1f, _target = 1f, _speed = 4f;
    bool _swapped;

    public static UnitGhost FadeOut(Unit u, float seconds)
    {
        if (u == null) return null;
        var g = u.GetComponent<UnitGhost>() ?? u.gameObject.AddComponent<UnitGhost>();
        g.Swap();
        g._target = 0f; g._speed = 1f / Mathf.Max(0.01f, seconds);
        g.enabled = true;
        return g;
    }

    /// <summary>Straight to this see-through (0 = gone) now, no fade.</summary>
    public void Snap(float alpha)
    {
        _alpha = _target = Mathf.Clamp01(alpha);
        enabled = true;
        Update();
    }

    public void FadeIn(float seconds)
    {
        _target = 1f; _speed = 1f / Mathf.Max(0.01f, seconds);
        enabled = true;
    }

    void Swap()
    {
        if (_swapped) return;
        _swapped = true;
        if (_fadeLit == null) _fadeLit = Resources.Load<Material>("Effects/Death/FadeLit");
        if (_fadeSimple == null) _fadeSimple = Resources.Load<Material>("Effects/Death/FadeSimpleLit");
        foreach (var r in GetComponentsInChildren<Renderer>())
        {
            if (!(r is SkinnedMeshRenderer || r is MeshRenderer))
            {
                if (r.enabled) { _others.Add(r); r.enabled = false; }
                continue;
            }
            var src = r.sharedMaterials;
            var dst = new Material[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                var m = src[i];
                if (m == null) continue;
                var template = m.shader != null && m.shader.name.Contains("Simple Lit") ? _fadeSimple : _fadeLit;
                if (template == null) { dst[i] = m; continue; }
                var f = new Material(template) { name = m.name + " (ghost)" };
                Texture tex = m.HasProperty(BaseMap) ? m.GetTexture(BaseMap) : m.HasProperty(MainTex) ? m.GetTexture(MainTex) : null;
                Color col = m.HasProperty(BaseColor) ? m.GetColor(BaseColor) : m.HasProperty(Color_) ? m.GetColor(Color_) : Color.white;
                if (tex != null) f.SetTexture(BaseMap, tex);
                if (m.HasProperty(BaseMap)) { f.SetTextureScale(BaseMap, m.GetTextureScale(BaseMap)); f.SetTextureOffset(BaseMap, m.GetTextureOffset(BaseMap)); }
                f.SetColor(BaseColor, col);
                dst[i] = f; _fading.Add(f); _colors.Add(col);
            }
            _slots.Add(new Slot { r = r, original = src, shadows = r.shadowCastingMode, enabled = r.enabled });
            r.sharedMaterials = dst;
        }
    }

    void Restore()
    {
        foreach (var s in _slots)
            if (s.r != null) { s.r.sharedMaterials = s.original; s.r.shadowCastingMode = s.shadows; s.r.enabled = s.enabled; }
        foreach (var r in _others) if (r != null) r.enabled = true;
        foreach (var f in _fading) if (f != null) Destroy(f);
        _slots.Clear(); _fading.Clear(); _colors.Clear(); _others.Clear();
        _swapped = false;
    }

    void Update()
    {
        _alpha = Mathf.MoveTowards(_alpha, _target, Time.unscaledDeltaTime * _speed);
        float a = Mathf.SmoothStep(0f, 1f, _alpha);
        for (int i = 0; i < _fading.Count; i++) { var c = _colors[i]; c.a *= a; _fading[i].SetColor(BaseColor, c); }
        foreach (var s in _slots) if (s.r != null) { s.r.shadowCastingMode = a < 0.5f ? ShadowCastingMode.Off : s.shadows; s.r.enabled = a > 0.001f && s.enabled; }
        if (Mathf.Approximately(_alpha, _target))
        {
            if (_target >= 1f) { Restore(); Destroy(this); }
            else enabled = false;
        }
    }

    void OnDestroy() { if (_swapped) Restore(); }
}
