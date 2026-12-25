using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Makes an object glow and pulse, to point out important items and objects in a scene. Put it on the object (or a
/// parent: every mesh under it glows). Works in the Editor too, so you see it while placing it.
///   - A glow drawn over the object (bright edges + soft fill, additive), breathing between Min and 1.
///   - Optional: a point light at the object's centre that pulses with it.
/// It does not touch the object's own materials. Switch it off by unticking it (or call SetOn(false) from code,
/// e.g. when the item is picked up).
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class PulsingLight : MonoBehaviour
{
    [ColorUsage(false, true)] public Color color = new Color(1f, 0.78f, 0.35f);
    [Tooltip("How bright the glow is at the top of the pulse.")]
    [Min(0f)] public float intensity = 1.5f;
    [Tooltip("Pulses per second.")]
    [Min(0.01f)] public float speed = 0.8f;
    [Tooltip("The glow at the bottom of the pulse (0 = goes out, 1 = no pulse).")]
    [Range(0f, 1f)] public float min = 0.25f;
    [Tooltip("How much of the surface glows besides the edges.")]
    [Range(0f, 1f)] public float fill = 0.18f;
    [Tooltip("Sharper (high) or wider (low) glowing edges.")]
    [Range(0.5f, 8f)] public float rimPower = 2.2f;

    [Header("Light")]
    [Tooltip("Also a point light that pulses with the glow.")]
    public bool addLight = true;
    [Min(0f)] public float lightRange = 3f;
    [Min(0f)] public float lightIntensity = 4f;

    static readonly int PColor = Shader.PropertyToID("_GlowColor"), PIntensity = Shader.PropertyToID("_Intensity"),
                        PRim = Shader.PropertyToID("_RimPower"), PFill = Shader.PropertyToID("_Fill"), PPulse = Shader.PropertyToID("_Pulse");
    static Material _template;

    readonly List<Renderer> _renderers = new List<Renderer>();
    readonly List<Material> _skinGlows = new List<Material>();
    MaterialPropertyBlock _mpb;
    Material _glow;
    Light _light;
    float _phase;

    /// <summary>The glow (and its light) on or off - e.g. off when the item is taken.</summary>
    public void SetOn(bool on) { enabled = on; }

    static Material Template()
    {
        // a material asset in Resources keeps the shader in the build
        if (_template == null) _template = Resources.Load<Material>("Effects/PulseGlow");
        return _template;
    }

    void OnEnable()
    {
        _mpb ??= new MaterialPropertyBlock();
        if (Template() == null) { Debug.LogWarning("[PulsingLight] Resources/Effects/PulseGlow material missing."); return; }
        _glow = new Material(Template()) { hideFlags = HideFlags.DontSave };
        _phase = Random.value * 10f;
        _renderers.Clear();
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (r is MeshRenderer || r is SkinnedMeshRenderer) _renderers.Add(r);
        }
        // skinned meshes can't be drawn again by hand: the glow is added to their materials while on (runtime only)
        if (Application.isPlaying)
            foreach (Renderer r in _renderers)
            {
                if (!(r is SkinnedMeshRenderer)) continue;
                var mats = new List<Material>(r.sharedMaterials) { _glow };
                r.sharedMaterials = mats.ToArray();
                _skinGlows.Add(_glow);
            }
        if (addLight) MakeLight();
        RenderPipelineManager.beginCameraRendering += Draw;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.update += EditorTick;
#endif
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= Draw;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.update -= EditorTick;
#endif
        if (Application.isPlaying)
            foreach (Renderer r in _renderers)
            {
                if (!(r is SkinnedMeshRenderer) || r == null) continue;
                var mats = new List<Material>(r.sharedMaterials);
                mats.RemoveAll(m => m == _glow);
                r.sharedMaterials = mats.ToArray();
            }
        _skinGlows.Clear();
        if (_light != null) { if (Application.isPlaying) Destroy(_light.gameObject); else DestroyImmediate(_light.gameObject); }
        _light = null;
        if (_glow != null) { if (Application.isPlaying) Destroy(_glow); else DestroyImmediate(_glow); }
        _glow = null;
    }

    void OnValidate()
    {
        if (!isActiveAndEnabled) return;
        bool hasLight = _light != null;
        if (hasLight != addLight)
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.delayCall += () => { if (this != null && isActiveAndEnabled) { OnDisable(); OnEnable(); } };
#endif
        }
    }

    void MakeLight()
    {
        var go = new GameObject("Pulsing Light (auto)") { hideFlags = HideFlags.DontSave | HideFlags.NotEditable };
        go.transform.SetParent(transform, false);
        go.transform.position = Centre();
        _light = go.AddComponent<Light>();
        _light.type = LightType.Point;
        _light.shadows = LightShadows.None;
        _light.renderMode = LightRenderMode.ForcePixel;
    }

    Vector3 Centre()
    {
        bool any = false; Bounds b = default;
        foreach (Renderer r in _renderers) { if (r == null) continue; if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
        return any ? b.center : transform.position;
    }

    float Pulse()
    {
        float t = Application.isPlaying ? Time.time : (float)(System.DateTime.Now.TimeOfDay.TotalSeconds % 3600.0);
        float s = 0.5f + 0.5f * Mathf.Sin((t * speed + _phase) * Mathf.PI * 2f);
        return Mathf.Lerp(min, 1f, s * s * (3f - 2f * s));   // eased: lingers at the top and bottom
    }

    void Apply()
    {
        float p = Pulse();
        _glow.SetColor(PColor, color);
        _glow.SetFloat(PIntensity, intensity);
        _glow.SetFloat(PRim, rimPower);
        _glow.SetFloat(PFill, fill);
        _glow.SetFloat(PPulse, p);
        if (_light != null)
        {
            _light.color = color;
            _light.range = lightRange;
            _light.intensity = lightIntensity * p;
        }
    }

#if UNITY_EDITOR
    // keeps the Scene view breathing while not playing
    void EditorTick() { if (!Application.isPlaying && this != null && isActiveAndEnabled) UnityEditor.SceneView.RepaintAll(); }
#endif

    // the glow pass for ordinary meshes, every sub-mesh, drawn again for each camera
    void Draw(ScriptableRenderContext ctx, Camera cam)
    {
        if (_glow == null) return;
        Apply();
        var rp = new RenderParams(_glow) { camera = cam, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, layer = gameObject.layer };
        foreach (Renderer r in _renderers)
        {
            if (!(r is MeshRenderer) || r == null || !r.enabled || !r.gameObject.activeInHierarchy || !r.isVisible) continue;   // isVisible: only the LOD level shown
            var mf = r.GetComponent<MeshFilter>();
            Mesh m = mf != null ? mf.sharedMesh : null;
            if (m == null) continue;
            var mr = (MeshRenderer)r;
            if (mr.isPartOfStaticBatch)
            {
                // static batching: the shared mesh is the scene's combined mesh; only this object's part of it is drawn
                Matrix4x4 B = Matrix4x4.identity;   // the combined mesh is in world space
                int first = mr.subMeshStartIndex, count = mr.sharedMaterials.Length;
                for (int s = first; s < first + count && s < m.subMeshCount; s++) Graphics.RenderMesh(rp, m, s, B);
                continue;
            }
            Matrix4x4 M = r.localToWorldMatrix;
            for (int s = 0; s < m.subMeshCount; s++) Graphics.RenderMesh(rp, m, s, M);
        }
    }
}
