using System;
using UnityEngine;

namespace Ritual
{
    [Serializable]
    public struct LightingState
    {
        public Color tint;            // multiplied into the candle colour
        public float candleMul;       // candle intensity multiplier
        public float ambientMul;      // non-candle light multiplier
        public Color ambientTint;
    }

    /// <summary>
    /// One controller for the whole church. Timeline animates:
    ///   flame        1 = lit, 0 = all candles out (everything simultaneous)
    ///   ritualBlend  0 = STATE A (normal candlelight), 1 = STATE B (crimson ritual)
    /// </summary>
    [ExecuteAlways]
    public class CandleLightingController : MonoBehaviour
    {
        [Header("Targets (assign lists; Capture() stores the base look)")]
        public Light[] candleLights;
        public Light[] ambientLights;
        public ParticleSystem[] flames;

        [Header("States")]
        public LightingState stateA = new LightingState { tint = Color.white, candleMul = 1f, ambientMul = 1f, ambientTint = Color.white };
        public LightingState stateB = new LightingState { tint = new Color(1f, 0.08f, 0.04f), candleMul = 0.55f, ambientMul = 0.35f, ambientTint = new Color(0.8f, 0.2f, 0.2f) };

        [Header("Animated")]
        [Range(0f, 1f)] public float flame = 1f;
        [Range(0f, 1f)] public float ritualBlend;

        [Header("Tuning")]
        [Tooltip("Global brightness knob for the whole church (candles + ambient).")]
        [Range(0f, 2f)] public float masterIntensity = 1f;
        [Range(0f, 1f)] public float blackoutAmbient = 0.02f;
        public float flickerAmount = 0.12f;
        public float flickerSpeed = 3f;

        [SerializeField, HideInInspector] float[] _candleI, _ambI, _flameRate;
        [SerializeField, HideInInspector] Color[] _candleC, _ambC;
        bool _flamesOn = true;

        [ContextMenu("Capture Base Look")]
        public void Capture()
        {
            _candleI = new float[candleLights.Length]; _candleC = new Color[candleLights.Length];
            for (int i = 0; i < candleLights.Length; i++) { _candleI[i] = candleLights[i].intensity; _candleC[i] = candleLights[i].color; }
            _ambI = new float[ambientLights.Length]; _ambC = new Color[ambientLights.Length];
            for (int i = 0; i < ambientLights.Length; i++) { _ambI[i] = ambientLights[i].intensity; _ambC[i] = ambientLights[i].color; }
            _flameRate = new float[flames.Length];
            for (int i = 0; i < flames.Length; i++) _flameRate[i] = flames[i].emission.rateOverTimeMultiplier;
        }

        void LateUpdate()
        {
            if (_candleI == null || _candleI.Length != candleLights.Length) return;
            float b = ritualBlend;
            float candleMul = Mathf.Lerp(stateA.candleMul, stateB.candleMul, b) * masterIntensity;
            Color tint = Color.Lerp(stateA.tint, stateB.tint, b);
            float t = Application.isPlaying ? Time.time : 0f;

            for (int i = 0; i < candleLights.Length; i++)
            {
                var l = candleLights[i]; if (l == null) continue;
                float fl = 1f + flickerAmount * (Mathf.PerlinNoise(i * 7.31f, t * flickerSpeed) - 0.5f) * 2f;
                l.intensity = _candleI[i] * candleMul * flame * fl;
                l.color = _candleC[i] * tint;
                l.enabled = l.intensity > 0.0005f;
            }

            float amb = Mathf.Lerp(stateA.ambientMul, stateB.ambientMul, b) * Mathf.Lerp(blackoutAmbient, 1f, flame) * masterIntensity;
            Color ambTint = Color.Lerp(stateA.ambientTint, stateB.ambientTint, b);
            for (int i = 0; i < ambientLights.Length; i++)
            {
                var l = ambientLights[i]; if (l == null) continue;
                l.intensity = _ambI[i] * amb;
                l.color = _ambC[i] * ambTint;
            }

            bool on = flame > 0.02f;
            for (int i = 0; i < flames.Length; i++)
            {
                var p = flames[i]; if (p == null) continue;
                var em = p.emission; em.rateOverTimeMultiplier = _flameRate[i] * flame;
                if (Application.isPlaying && on != _flamesOn)
                {
                    if (on) p.Play(); else p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }
            _flamesOn = on;
        }
    }
}
