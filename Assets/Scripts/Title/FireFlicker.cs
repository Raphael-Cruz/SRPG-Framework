using UnityEngine;

namespace Title
{
    /// <summary>Makes a Light flicker like a fire (smooth noise on intensity and a little on range/colour).</summary>
    [RequireComponent(typeof(Light))]
    public class FireFlicker : MonoBehaviour
    {
        public float baseIntensity = 3f;
        [Range(0f, 1f)] public float amount = 0.35f;
        public float speed = 7f;
        float _seed;
        Light _l;
        float _baseRange;

        void Awake() { _l = GetComponent<Light>(); _seed = Random.value * 100f; _baseRange = _l.range; }

        void Update()
        {
            float t = Time.time * speed + _seed;
            float n = Mathf.PerlinNoise(t, _seed) * 0.7f + Mathf.PerlinNoise(t * 2.7f, _seed + 5f) * 0.3f;   // 0..1
            _l.intensity = baseIntensity * (1f - amount + amount * 2f * n);
            _l.range = _baseRange * (0.95f + 0.1f * n);
        }
    }
}
