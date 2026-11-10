using UnityEngine;

namespace ForestIntro
{
    /// <summary>
    /// Puts a Humanoid character's feet on the real terrain: each foot keeps the height the animation gives it,
    /// but measured from the ground under that foot (not from a flat floor), and turns to the slope. The hips
    /// drop when one foot is lower, so the leg on the downhill side still reaches the ground.
    /// Needs "IK Pass" on the Animator Controller's layer (Tools > Cutscenes > Forest Intro - Fix Intro Animation Imports turns it on).
    /// Added by ForestIntroDirector at runtime; can also be added by hand next to an Animator.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class TerrainFootIK : MonoBehaviour
    {
        [Range(0f, 1f)] public float weight = 1f;
        [Tooltip("Ankle height above the sole, so the sole (not the ankle) touches the ground.")]
        public float ankleHeight = 0.09f;
        [Tooltip("How far the hips may drop to let a foot reach a lower ground.")]
        public float maxHipDrop = 0.35f;
        [Tooltip("Steepest slope the foot turns to (degrees).")]
        public float maxFootAngle = 35f;
        public float smoothing = 12f;

        Animator _anim;
        float _hipOffset;
        float _leftY, _rightY;
        bool _init;

        void Awake() { _anim = GetComponent<Animator>(); }

        void OnAnimatorIK(int layer)
        {
            if (_anim == null || !_anim.isHuman || weight <= 0f) return;
            float rootY = transform.position.y;

            Vector3 lPos = _anim.GetIKPosition(AvatarIKGoal.LeftFoot);
            Vector3 rPos = _anim.GetIKPosition(AvatarIKGoal.RightFoot);
            bool lOk = Ground(lPos, out float lG, out Vector3 lN);
            bool rOk = Ground(rPos, out float rG, out Vector3 rN);
            if (!lOk && !rOk) return;
            if (!lOk) { lG = rootY; lN = Vector3.up; }
            if (!rOk) { rG = rootY; rN = Vector3.up; }

            // the animation's foot lift above its flat floor, re-applied above the real ground
            float lLift = Mathf.Max(0f, lPos.y - rootY - ankleHeight);
            float rLift = Mathf.Max(0f, rPos.y - rootY - ankleHeight);
            float lTarget = lG + ankleHeight + lLift;
            float rTarget = rG + ankleHeight + rLift;

            float dt = Time.deltaTime;
            float k = 1f - Mathf.Exp(-smoothing * dt);
            if (!_init) { _leftY = lTarget; _rightY = rTarget; _init = true; }
            _leftY = Mathf.Lerp(_leftY, lTarget, k);
            _rightY = Mathf.Lerp(_rightY, rTarget, k);

            // hips go down to the lower foot (never up: the director already stands the character on the ground)
            float drop = Mathf.Clamp(Mathf.Min(lG, rG) - rootY, -maxHipDrop, 0f);
            _hipOffset = Mathf.Lerp(_hipOffset, drop, k);
            _anim.bodyPosition += Vector3.up * (_hipOffset * weight);

            Place(AvatarIKGoal.LeftFoot, lPos, _leftY, lN);
            Place(AvatarIKGoal.RightFoot, rPos, _rightY, rN);
        }

        void Place(AvatarIKGoal goal, Vector3 animPos, float y, Vector3 normal)
        {
            Vector3 n = Vector3.RotateTowards(Vector3.up, normal, maxFootAngle * Mathf.Deg2Rad, 0f);
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, n) * _anim.GetIKRotation(goal);
            _anim.SetIKPositionWeight(goal, weight);
            _anim.SetIKRotationWeight(goal, weight);
            _anim.SetIKPosition(goal, new Vector3(animPos.x, y, animPos.z));
            _anim.SetIKRotation(goal, rot);
        }

        /// <summary>Ground height and normal under a point: the terrain that covers it (characters and props are ignored).</summary>
        static bool Ground(Vector3 p, out float height, out Vector3 normal)
        {
            foreach (var t in Terrain.activeTerrains)
            {
                if (t == null || t.terrainData == null) continue;
                Vector3 o = t.transform.position, size = t.terrainData.size;
                float u = (p.x - o.x) / size.x, v = (p.z - o.z) / size.z;
                if (u < 0f || u > 1f || v < 0f || v > 1f) continue;
                height = t.SampleHeight(p) + o.y;
                normal = t.terrainData.GetInterpolatedNormal(u, v);
                return true;
            }
            height = p.y; normal = Vector3.up;
            return false;
        }
    }
}
