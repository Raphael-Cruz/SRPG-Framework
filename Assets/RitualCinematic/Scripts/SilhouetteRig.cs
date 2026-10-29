using UnityEngine;
using UnityEngine.Rendering;

namespace Ritual
{
    /// <summary>
    /// Procedural humanoid made of primitives, posed entirely from a handful of Timeline-animated floats.
    /// Characters face local +Z. Limbs hang along local -Y, so a NEGATIVE X rotation swings a limb forward.
    /// "visible" switches the whole body between rendered (1) and shadow-only (0): the killer is never seen,
    /// only the shadow he casts.
    /// </summary>
    [ExecuteAlways]
    public class SilhouetteRig : MonoBehaviour
    {
        [Header("Joints (assigned by the builder)")]
        public Transform hips, torso, head;
        public Transform shoulderL, shoulderR, elbowL, elbowR;
        public Transform hipL, hipR, kneeL, kneeR;

        [Header("Animated")]
        public float phase;                       // run-cycle phase in radians; drive it from distance travelled
        [Range(0f, 1f)] public float run;         // 0 = standing, 1 = full sprint
        [Range(0f, 1f)] public float reach;       // left arm reaches forward (grabbing)
        [Range(0f, 1f)] public float raise;       // right arm raised overhead (holding the blade)
        [Range(0f, 1f)] public float thrust;      // right arm strikes down/forward
        [Range(0f, 1f)] public float stagger;     // hit reaction: arch back, arms out
        [Range(0f, 1f)] public float fall;        // collapse onto the back
        [Range(0f, 1f)] public float visible = 1f;
        [Range(0f, 1f)] public float drag;        // right arm hangs low and still, dragging a weapon behind (overrides the arm swing)

        [Header("Tuning")]
        public float hipHeight = 0.95f;
        public float strideDegrees = 48f;
        public float armSwingDegrees = 42f;

        Renderer[] _rs;
        int _lastVisible = -1;

        static Quaternion X(float deg) { return Quaternion.Euler(deg, 0f, 0f); }

        void LateUpdate()
        {
            if (hips == null) return;
            Pose();
            ApplyVisibility();
        }

        void Pose()
        {
            float s = Mathf.Sin(phase), c = Mathf.Cos(phase);
            float sR = -s, cR = -c;                      // right side is half a cycle behind

            // legs
            float thighL = -s * strideDegrees * run, thighR = -sR * strideDegrees * run;
            float bendL = (Mathf.Max(0f, -c) * 85f + 6f) * run, bendR = (Mathf.Max(0f, -cR) * 85f + 6f) * run;
            hipL.localRotation = X(thighL); hipR.localRotation = X(thighR);
            kneeL.localRotation = X(bendL + fall * 25f); kneeR.localRotation = X(bendR + fall * 35f);

            // arms swing against the legs
            float armL = s * armSwingDegrees * run, armR = sR * armSwingDegrees * run;
            float elbL = -70f * run, elbR = -70f * run;

            // left arm reaches out to grab
            armL = Mathf.Lerp(armL, -80f, reach); elbL = Mathf.Lerp(elbL, -25f, reach);
            // right arm: raise overhead, then thrust forward/down
            armR = Mathf.Lerp(armR, -170f, raise); elbR = Mathf.Lerp(elbR, -8f, raise);
            armR = Mathf.Lerp(armR, -35f, thrust); elbR = Mathf.Lerp(elbR, -4f, thrust);

            // weapon dragging: the right arm stays low, a touch behind the hip
            armR = Mathf.Lerp(armR, 7f, drag); elbR = Mathf.Lerp(elbR, -10f, drag);

            // fall: arms flop
            armL += fall * -25f; armR += fall * -30f;

            shoulderL.localRotation = X(armL) * Quaternion.Euler(0f, 0f, stagger * 38f);
            shoulderR.localRotation = X(armR) * Quaternion.Euler(0f, 0f, -stagger * 38f);
            elbowL.localRotation = X(elbL); elbowR.localRotation = X(elbR);

            // torso / head
            torso.localRotation = X(12f * run - 28f * stagger - 6f * raise + 8f * thrust);
            head.localRotation = X(-4f * run + 14f * stagger - 10f * fall);

            // hips: bob while running, drop and pitch back when falling
            float bob = Mathf.Abs(s) * 0.055f * run;
            hips.localPosition = new Vector3(0f, Mathf.Lerp(hipHeight + bob, 0.17f, fall), -0.35f * fall);
            hips.localRotation = X(-88f * fall);
        }

        void ApplyVisibility()
        {
            int v = visible > 0.5f ? 1 : 0;
            if (v == _lastVisible) return;
            if (_rs == null || _rs.Length == 0) _rs = GetComponentsInChildren<Renderer>(true);
            foreach (var r in _rs)
                if (r != null) r.shadowCastingMode = v == 1 ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
            _lastVisible = v;
        }

        void OnEnable() { _lastVisible = -1; _rs = null; }
    }
}
