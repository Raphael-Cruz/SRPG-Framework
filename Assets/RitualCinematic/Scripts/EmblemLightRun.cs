using UnityEngine;
using UnityEngine.UI;

namespace Ritual
{
    /// <summary>
    /// Runs a golden light around the outline of the emblem: one light leaves the bottom of every outline and goes
    /// clockwise through a full turn. It starts once the emblem is fully visible and fades together with it.
    /// </summary>
    [RequireComponent(typeof(RawImage))]
    public class EmblemLightRun : MonoBehaviour
    {
        [Tooltip("The emblem's CanvasGroup; the light waits until it is fully visible.")]
        public CanvasGroup emblem;
        [Tooltip("Seconds the single light takes to travel the whole emblem.")]
        public float lapSeconds = 4f;
        [Tooltip("The light starts when the emblem's alpha reaches this value.")]
        [Range(0f, 1f)] public float startAlpha = 0.5f;
        [Tooltip("Seconds to wait after that.")]
        public float delay = 0.2f;
        [Range(0.02f, 0.4f)] public float tailLength = 0.14f;
        public float intensity = 3.0f;
        public Color color = new Color(1f, 0.78f, 0.36f, 1f);
        [Tooltip("Flare where the light closes the loop (0 = none).")] public float flashAtTop = 0f;

        RawImage _img; Material _mat;
        float _since = -1f, _t; bool _done; int _frames;
        static readonly int Head = Shader.PropertyToID("_Head"), Tail = Shader.PropertyToID("_Tail"), Inten = Shader.PropertyToID("_Intensity"), Col = Shader.PropertyToID("_Color"), Flash = Shader.PropertyToID("_Flash");

        void Awake()
        {
            _img = GetComponent<RawImage>();
            _mat = new Material(_img.material); _img.material = _mat;       // own copy, so edits never touch the asset
            _mat.SetFloat(Head, -1f);
        }

        void OnDestroy() { if (_mat != null) Destroy(_mat); }

        void Update()
        {
            if (_done || emblem == null) return;
            _frames++;
            if (_since < 0f)
            {
                if (emblem.alpha >= startAlpha) _since = 0f;                  // visible enough: begin counting
                else return;
            }
            _since += LogoIntroSequence.SafeDelta(_frames);
            _t = Mathf.Max(0f, _since - delay) / Mathf.Max(0.1f, lapSeconds);
            float eased = _t < 1f ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_t)) * 0.35f + Mathf.Clamp01(_t) * 0.65f : 1f + (_t - 1f);   // gentle start, steady run
            float head = eased * (1f + tailLength * 2f) - 0.02f;
            _mat.SetFloat(Head, head);
            _mat.SetFloat(Tail, tailLength);
            _mat.SetFloat(Inten, intensity);
            _mat.SetColor(Col, color);
            float meet = Mathf.Clamp01((_t - 0.96f) * 6f) * (1f - Mathf.Clamp01((_t - 1.1f) * 3f));
            _mat.SetFloat(Flash, meet * flashAtTop);
            if (_t > 1.5f) { _mat.SetFloat(Head, -1f); _mat.SetFloat(Flash, 0f); _done = true; }
        }
    }
}
