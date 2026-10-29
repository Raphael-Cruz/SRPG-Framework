using UnityEngine;

namespace Ritual
{
    public enum RelicState { Inactive, SubtleEmission, ActiveGlow, FinalPulse }

    /// <summary>
    /// Independent relic control. The three floats can be animated by Timeline;
    /// SetState() gives the same four looks for scripts/events.
    /// </summary>
    [ExecuteAlways]
    public class RelicController : MonoBehaviour
    {
        public Renderer[] renderers;
        public Light glowLight;
        [ColorUsage(false, true)] public Color emissionColor = new Color(1f, 0.12f, 0.06f);

        [Header("Animated (0..1)")]
        [Range(0f, 1f)] public float subtle;   // faint always-on emission
        [Range(0f, 1f)] public float glow;     // active glow
        [Range(0f, 1f)] public float pulse;    // final pulse envelope

        [Header("Intensities")]
        public float subtleIntensity = 0.6f;
        public float glowIntensity = 4f;
        public float pulseIntensity = 9f;
        public float maxLightIntensity = 6f;

        MaterialPropertyBlock _mpb;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        public void SetState(RelicState s)
        {
            subtle = s == RelicState.Inactive ? 0f : 1f;
            glow = (s == RelicState.ActiveGlow || s == RelicState.FinalPulse) ? 1f : 0f;
            pulse = s == RelicState.FinalPulse ? 1f : 0f;
        }
        public void SetActiveState(bool on) { gameObject.SetActive(on); }

        void LateUpdate()
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            float e = subtle * subtleIntensity + glow * glowIntensity + pulse * pulseIntensity;
            Color c = emissionColor * e;
            if (renderers != null)
                foreach (var r in renderers)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(_mpb);
                    _mpb.SetColor(EmissionId, c);
                    r.SetPropertyBlock(_mpb);
                }
            if (glowLight != null)
            {
                float k = Mathf.Clamp01(subtle * 0.1f + glow * 0.6f + pulse * 0.4f);
                glowLight.color = emissionColor;
                glowLight.intensity = k * maxLightIntensity;
                glowLight.enabled = k > 0.001f;
            }
        }
    }
}
