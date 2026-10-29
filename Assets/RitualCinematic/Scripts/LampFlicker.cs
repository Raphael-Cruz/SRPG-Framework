using UnityEngine;

namespace Ritual
{
    /// <summary>
    /// Flickering street lamp. "level" is the Timeline-animated master (0 = dead, 1 = full);
    /// the noise rides on top so the lamp stays alive without needing hundreds of keys.
    /// </summary>
    [ExecuteAlways]
    public class LampFlicker : MonoBehaviour
    {
        public Light target;
        public float baseIntensity = 10f;
        [Range(0f, 1f)] public float level = 1f;
        [Range(0f, 1f)] public float flicker = 0.25f;
        public float speed = 9f;
        public float seed;

        void LateUpdate()
        {
            if (target == null) return;
            float t = Application.isPlaying ? Time.time : 0f;
            float n = Mathf.PerlinNoise(seed, t * speed);
            float drop = n < 0.18f ? 0.25f : 1f;                      // occasional hard dips
            target.intensity = baseIntensity * level * (1f - flicker + flicker * n) * drop;
            target.enabled = target.intensity > 0.001f;
        }
    }
}
