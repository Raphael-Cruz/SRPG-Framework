using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace ForestIntro
{
    /// <summary>
    /// Lays a character down dead: freezes it on the last frame of its death animation, tilts it to the slope and
    /// spreads a pool of blood under it (the same flat-quad blood as the Industrial District dead NPC).
    /// </summary>
    public static class DeadBody
    {
        /// <summary>Freezes 'root' on the last frame of 'clip' (or of the first death-like clip of its controller).</summary>
        public static bool Pose(Transform root, AnimationClip clip)
        {
            if (root == null) return false;
            var anim = root.GetComponentInChildren<Animator>(true);
            if (anim == null) return false;
            foreach (var ik in root.GetComponentsInChildren<TerrainFootIK>(true)) ik.enabled = false;
            if (clip == null) clip = FindDeathClip(anim);
            if (clip == null) { Debug.LogWarning("[ForestIntro] No death animation found for '" + root.name + "' (put one in its Death Clip)."); return false; }

            anim.applyRootMotion = false;
            anim.enabled = true;
            var graph = PlayableGraph.Create(root.name + "_DeathPose");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "Death", anim);
            var play = AnimationClipPlayable.Create(graph, clip);
            play.SetApplyFootIK(false);
            play.SetTime(Mathf.Max(0f, clip.length - 0.01f));
            play.SetSpeed(0);
            output.SetSourcePlayable(play);
            graph.Evaluate(0f);
            anim.enabled = false;          // a disabled Animator keeps the bones where the death pose left them
            graph.Destroy();
            return true;
        }

        /// <summary>The controller's clip named like a death (Death, death, Dying, Die, Dead...), matching the rig type.</summary>
        public static AnimationClip FindDeathClip(Animator anim)
        {
            var rac = anim.runtimeAnimatorController;
            if (rac == null) return null;
            AnimationClip best = null; int bestScore = 0;
            foreach (var c in rac.animationClips)
            {
                if (c == null) continue;
                string n = c.name.ToLowerInvariant();
                int score = n.Contains("death") ? 3 : n.Contains("dying") ? 3 : n.Contains("dead") ? 2 : n.Contains("die") ? 1 : 0;
                if (score == 0) continue;
                if (c.isHumanMotion == anim.isHuman) score += 2;      // a Generic clip on a Humanoid (or the reverse) plays twisted
                if (score > bestScore) { best = c; bestScore = score; }
            }
            return best;
        }

        /// <summary>Where the body lies: the hips of a Humanoid, else the middle of its meshes.</summary>
        public static Vector3 Center(Transform root)
        {
            var anim = root.GetComponentInChildren<Animator>(true);
            if (anim != null && anim.isHuman)
            {
                var hips = anim.GetBoneTransform(HumanBodyBones.Hips);
                var chest = anim.GetBoneTransform(HumanBodyBones.Chest);
                if (hips != null && chest != null) return (hips.position + chest.position) * 0.5f;
                if (hips != null) return hips.position;
            }
            var rs = root.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return root.position;
            Bounds b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b.center;
        }

        /// <summary>Tilts the body to the slope under it (it lies on the ground, not level in the air).</summary>
        public static void LieOnGround(Transform root)
        {
            if (!GroundAt(root.position, out float h, out Vector3 n)) return;
            Vector3 n2 = Vector3.RotateTowards(Vector3.up, n, 30f * Mathf.Deg2Rad, 0f);
            root.rotation = Quaternion.FromToRotation(Vector3.up, n2) * root.rotation;
            root.position = new Vector3(root.position.x, h, root.position.z);
        }

        /// <summary>A blood pool on the ground under the body (and a few splashes), growing over 'growSeconds'.</summary>
        public static GameObject Blood(Transform body, Material pool, Material splatter, float size, float growSeconds, int seed)
        {
            if (pool == null) return null;
            var rnd = new System.Random(seed);
            Vector3 c = Center(body);
            var group = new GameObject(body.name + "_Blood");
            group.transform.SetParent(body.parent, true);
            var grow = group.AddComponent<BloodGrow>();
            grow.seconds = growSeconds;

            float s = size * (0.85f + 0.3f * (float)rnd.NextDouble());
            grow.Add(Quad(group.transform, "BloodPool", c, s, (float)rnd.NextDouble() * 360f, pool), s);
            if (splatter != null)
                for (int i = 0; i < 2; i++)
                {
                    float a = (float)rnd.NextDouble() * Mathf.PI * 2f, d = s * (0.35f + 0.25f * (float)rnd.NextDouble());
                    Vector3 p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * d;
                    float ss = s * (0.35f + 0.2f * (float)rnd.NextDouble());
                    grow.Add(Quad(group.transform, "BloodSplatter", p, ss, (float)rnd.NextDouble() * 360f, splatter), ss);
                }
            return group;
        }

        static Transform Quad(Transform parent, string name, Vector3 at, float size, float spin, Material mat)
        {
            GroundAt(at, out float h, out Vector3 n);
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            Object.Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(parent, false);
            // a quad's visible side faces -Z: tip it 90 degrees so that side looks up, then lean it to the slope
            Quaternion onGround = Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(90f, spin, 0f);
            q.transform.SetPositionAndRotation(new Vector3(at.x, h, at.z) + n * 0.02f, onGround);
            q.transform.localScale = new Vector3(size, size, 1f);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = true;
            return q.transform;
        }

        public static bool GroundAt(Vector3 p, out float height, out Vector3 normal)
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

    /// <summary>Grows the blood quads from small to full size (the pool spreading).</summary>
    public class BloodGrow : MonoBehaviour
    {
        public float seconds = 6f;
        readonly System.Collections.Generic.List<(Transform t, float size)> _items = new System.Collections.Generic.List<(Transform, float)>();
        float _t;

        public void Add(Transform t, float size) { _items.Add((t, size)); Apply(); }

        void Update()
        {
            _t += Time.deltaTime;
            Apply();
            if (_t >= seconds) enabled = false;
        }

        void Apply()
        {
            float k = seconds <= 0f ? 1f : Mathf.SmoothStep(0.35f, 1f, Mathf.Clamp01(_t / seconds));
            foreach (var it in _items) if (it.t != null) it.t.localScale = new Vector3(it.size * k, it.size * k, 1f);
        }
    }
}
