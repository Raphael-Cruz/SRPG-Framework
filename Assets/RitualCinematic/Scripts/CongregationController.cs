using UnityEngine;

namespace Ritual
{
    /// <summary>
    /// Drives every worshipper from three Timeline-animated values, so all react in the same
    /// short window:  idle (subtle sway), attention (heads follow the priest), bow (heads lower).
    /// Replace the placeholder bodies by assigning real head/body transforms.
    /// </summary>
    [ExecuteAlways]
    public class CongregationController : MonoBehaviour
    {
        public Transform[] heads;
        public Transform[] bodies;      // optional, same length as heads
        public Transform lookTarget;    // the priest rig

        [Range(0f, 1f)] public float idle = 1f;
        [Range(0f, 1f)] public float attention;
        [Range(0f, 1f)] public float bow;

        [Header("Tuning")]
        public float bowPitch = 42f;
        public float maxYaw = 35f;
        public float idleSwayDegrees = 1.4f;
        [Tooltip("Fraction of the bow curve over which individual worshippers are staggered (precision window).")]
        [Range(0f, 0.3f)] public float staggerWindow = 0.12f;

        [SerializeField, HideInInspector] Quaternion[] _headRest;
        [SerializeField, HideInInspector] float[] _seed;

        [ContextMenu("Capture Rest Pose")]
        public void Capture()
        {
            _headRest = new Quaternion[heads.Length];
            _seed = new float[heads.Length];
            var rnd = new System.Random(1234);
            for (int i = 0; i < heads.Length; i++) { _headRest[i] = heads[i].localRotation; _seed[i] = (float)rnd.NextDouble(); }
        }

        void LateUpdate()
        {
            if (_headRest == null || _headRest.Length != heads.Length) return;
            float t = Application.isPlaying ? Time.time : 0f;
            for (int i = 0; i < heads.Length; i++)
            {
                var h = heads[i]; if (h == null) continue;
                float s = _seed[i];
                float local = Mathf.Clamp01((bow - s * staggerWindow) / (1f - staggerWindow));
                local = local * local * (3f - 2f * local);

                float yaw = 0f;
                if (lookTarget != null && attention > 0f)
                {
                    Vector3 to = h.parent != null ? h.parent.InverseTransformPoint(lookTarget.position) : lookTarget.position;
                    yaw = Mathf.Clamp(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -maxYaw, maxYaw) * attention;
                }
                float sway = Mathf.Sin(t * (0.5f + s * 0.4f) + s * 20f) * idleSwayDegrees * idle;
                float nod = Mathf.Sin(t * 0.7f + s * 11f) * 0.6f * idle;
                h.localRotation = _headRest[i] * Quaternion.Euler(local * bowPitch + nod, yaw + sway, 0f);

                if (bodies != null && i < bodies.Length && bodies[i] != null)
                {
                    float br = Mathf.Sin(t * 1.1f + s * 9f) * 0.01f * idle;
                    bodies[i].localRotation = Quaternion.Euler(local * 8f + br * 40f, 0f, 0f);
                }
            }
        }
    }
}
