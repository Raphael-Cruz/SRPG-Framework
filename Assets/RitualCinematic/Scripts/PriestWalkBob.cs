using UnityEngine;

namespace Ritual
{
    /// <summary>
    /// Procedural first-person head bob. Fully deterministic: phase comes from distance walked
    /// (rig position vs. origin) and amplitude from the timeline-animated speed01, so scrubbing
    /// and footstep signals stay in sync. Inertia on stopping is baked into the speed01 curve.
    /// </summary>
    [ExecuteAlways]
    public class PriestWalkBob : MonoBehaviour
    {
        [Header("References (assign or replace freely)")]
        public Transform walkRig;       // moved by Timeline
        public Transform walkOrigin;    // distance is measured from here
        public Transform bobTarget;     // child that receives the offset (camera/hands parent)

        [Header("Timeline-animated")]
        [Range(0f, 1f)] public float speed01;   // 0 = standing, 1 = full walking pace
        [Range(0f, 1f)] public float settle;    // brief forward-dip on stopping (animate with a small bump)

        [Header("Tuning")]
        public float stepLength = 0.8f;         // metres per footstep; footstep signals use the same value
        public float verticalAmp = 0.035f;
        public float lateralAmp = 0.018f;
        public float rollDegrees = 0.45f;
        public float pitchDegrees = 0.35f;
        public float settleDegrees = 1.1f;
        public float breathAmp = 0.004f;

        void LateUpdate()
        {
            if (bobTarget == null) return;
            float d = (walkRig != null && walkOrigin != null)
                ? Vector3.Distance(Flat(walkRig.position), Flat(walkOrigin.position)) : 0f;
            float phase = d / Mathf.Max(0.01f, stepLength) * Mathf.PI;
            float c = Mathf.Cos(phase);
            float s = speed01;

            float t = Application.isPlaying ? Time.time : 0f;
            float breath = Mathf.Sin(t * 1.3f) * breathAmp;

            float y = verticalAmp * s * (0.5f - Mathf.Abs(c)) + breath;
            float x = lateralAmp * s * c;
            bobTarget.localPosition = new Vector3(x, y, 0f);
            bobTarget.localRotation = Quaternion.Euler(
                pitchDegrees * s * (Mathf.Abs(c) - 0.5f) + settleDegrees * settle,
                0f,
                -rollDegrees * s * c);
        }

        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
    }
}
