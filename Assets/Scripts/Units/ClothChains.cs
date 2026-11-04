using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Our own light cloth: the robe/cape/hood hangs from chains of bones ("Skirt_00_0", "Skirt_00_1", ... "Skirt_15_3"),
/// and this component moves those bones every frame (Verlet particles):
///   - each chain hangs from its parent (the hips for a skirt) and keeps the length of its segments;
///   - it springs back towards the shape it was modelled in (stiffness), with gravity, inertia and damping;
///   - neighbouring chains stay close to each other, so the cloth never splits open between them;
///   - the legs push it (capsules built from the leg bones), so the knees and shins stay INSIDE the robe.
/// Put it on the character (any object above the skeleton). It finds the chains by the bone name prefix.
/// Runs after the Animator and after HelperBoneDriver.
/// </summary>
[DefaultExecutionOrder(110)]
public class ClothChains : MonoBehaviour
{
    [Tooltip("Bones whose name starts with this are simulated. Names must end with _<chain>_<segment>, e.g. Skirt_03_2.")]
    public string bonePrefix = "Skirt_";

    [Header("Motion")]
    [Tooltip("Pull back to the modelled shape: at the waist and at the hem.")]
    public float stiffnessTop = 0.35f, stiffnessBottom = 0.08f;
    [Range(0f, 1f)] public float damping = 0.15f;
    public Vector3 gravity = new Vector3(0f, -9.81f, 0f);
    [Tooltip("How far (in segment lengths) a joint may move away from its modelled place.")]
    public float maxDeviation = 1.2f;
    [Range(1, 8)] public int iterations = 4;

    [Header("Cloth between chains")]
    [Tooltip("Neighbouring chains may stretch apart to this much of their modelled distance...")]
    public float maxSpread = 1.25f;
    [Tooltip("...and come together down to this much.")]
    public float minSpread = 0.5f;

    [Header("Legs push the cloth")]
    public bool legColliders = true;
    [Tooltip("Thigh / shin thickness, as a fraction of the bone length.")]
    public float thighRadius = 0.33f, shinRadius = 0.24f;
    [Tooltip("Extra room between the leg and the chain, as a fraction of the thigh length.")]
    public float collisionMargin = 0.08f;
    [Tooltip("Also test the whole segment between two joints against the legs (the knee cannot slip between joints).")]
    public bool segmentCollision = true;
    [Tooltip("Real leg thickness (fraction of the bone length): a segment is never allowed closer than this.")]
    public float realThigh = 0.27f, realShin = 0.21f;

    class Chain
    {
        public Transform[] bones;      // root..last
        public Transform tip;          // end of the last bone
        public Quaternion[] restLocal;
        public float[] lengths;        // segment lengths (world, measured at start)
        public Vector3[] pos, prev;    // particles: joint 0..n (0 = root, pinned)
    }
    struct Capsule { public Transform a, b; public float ratio, real; public bool thigh; }

    readonly List<Chain> _chains = new List<Chain>();
    readonly List<Capsule> _caps = new List<Capsule>();
    float[,] _ringRest;                 // [chain, joint] distance to the next chain
    float[][,] _segRest;                // [chain][segment, capsule] distance of the segment to the leg in the modelled pose
    Vector3 _lastRoot; bool _ready;

    void Awake()
    {
        var byChain = new SortedDictionary<int, SortedDictionary<int, Transform>>();
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (!t.name.StartsWith(bonePrefix) || t.name.EndsWith("_end")) continue;
            string[] parts = t.name.Substring(bonePrefix.Length).Split('_');
            if (parts.Length < 2 || !int.TryParse(parts[0], out int c) || !int.TryParse(parts[1], out int j)) continue;
            if (!byChain.TryGetValue(c, out var segs)) byChain[c] = segs = new SortedDictionary<int, Transform>();
            segs[j] = t;
        }
        foreach (var kv in byChain)
        {
            var ch = new Chain { bones = new List<Transform>(kv.Value.Values).ToArray() };
            Transform last = ch.bones[ch.bones.Length - 1];
            ch.tip = last.childCount > 0 ? last.GetChild(0) : null;
            int n = ch.bones.Length;
            ch.restLocal = new Quaternion[n];
            for (int i = 0; i < n; i++) ch.restLocal[i] = ch.bones[i].localRotation;
            ch.pos = new Vector3[n + 1]; ch.prev = new Vector3[n + 1]; ch.lengths = new float[n];
            _chains.Add(ch);
        }
        if (_chains.Count == 0) { Debug.LogWarning("[ClothChains] No '" + bonePrefix + "' bones under " + name + ".", this); enabled = false; return; }

        if (legColliders)
            foreach (string side in new[] { "Left", "Right" })
            {
                Transform up = FindBone("mixamorig:" + side + "UpLeg"), knee = FindBone("mixamorig:" + side + "Leg"), foot = FindBone("mixamorig:" + side + "Foot");
                if (up && knee) _caps.Add(new Capsule { a = up, b = knee, ratio = thighRadius, real = realThigh, thigh = true });
                if (knee && foot) _caps.Add(new Capsule { a = knee, b = foot, ratio = shinRadius, real = realShin, thigh = false });
            }
        ResetParticles(true);
    }

    void OnEnable() { _ready = false; }

    Transform FindBone(string n)
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }

    // puts every chain back in its modelled pose (relative to its parent) and reads where the joints are
    void PoseToRest(Chain ch)
    {
        for (int i = 0; i < ch.bones.Length; i++) ch.bones[i].localRotation = ch.restLocal[i];
    }
    Vector3 JointPos(Chain ch, int i)
    {
        if (i < ch.bones.Length) return ch.bones[i].position;
        if (ch.tip) return ch.tip.position;
        Transform b = ch.bones[ch.bones.Length - 1];
        return b.position + (b.position - ch.bones[ch.bones.Length - 2].position);
    }

    void ResetParticles(bool measure)
    {
        foreach (Chain ch in _chains)
        {
            PoseToRest(ch);
            for (int i = 0; i <= ch.bones.Length; i++) ch.pos[i] = ch.prev[i] = JointPos(ch, i);
            if (measure) for (int i = 0; i < ch.bones.Length; i++) ch.lengths[i] = Vector3.Distance(ch.pos[i], ch.pos[i + 1]);
        }
        if (measure)
        {
            int nc = _chains.Count, nj = _chains[0].pos.Length;
            _ringRest = new float[nc, nj];
            for (int c = 0; c < nc; c++)
            for (int j = 0; j < nj; j++)
            {
                Chain a = _chains[c], b = _chains[(c + 1) % nc];
                if (j < a.pos.Length && j < b.pos.Length) _ringRest[c, j] = Vector3.Distance(a.pos[j], b.pos[j]);
            }
        }
        if (measure)
        {
            _segRest = new float[_chains.Count][,];
            for (int c = 0; c < _chains.Count; c++)
            {
                Chain ch = _chains[c];
                _segRest[c] = new float[ch.bones.Length, _caps.Count];
                for (int i = 1; i < ch.pos.Length; i++)
                    for (int k = 0; k < _caps.Count; k++)
                    {
                        ClosestSegSeg(ch.pos[i - 1], ch.pos[i], _caps[k].a.position, _caps[k].b.position, out _, out Vector3 pc, out Vector3 pl);
                        _segRest[c][i - 1, k] = Vector3.Distance(pc, pl);
                    }
            }
        }
        _lastRoot = _chains[0].pos[0];
        _ready = true;
    }

    void LateUpdate()
    {
        if (!_ready) { ResetParticles(false); return; }
        float dt = Mathf.Clamp(Time.deltaTime, 1e-4f, 1f / 20f);

        // targets = the modelled shape on the CURRENT pose of the parent
        int nc = _chains.Count;
        var targets = new Vector3[nc][];
        for (int c = 0; c < nc; c++)
        {
            Chain ch = _chains[c]; PoseToRest(ch);
            targets[c] = new Vector3[ch.pos.Length];
            for (int i = 0; i < ch.pos.Length; i++) targets[c][i] = JointPos(ch, i);
        }
        // teleported (spawn, cutscene cut): start again from the modelled shape
        if ((targets[0][0] - _lastRoot).sqrMagnitude > 1f) { ResetParticles(false); }
        _lastRoot = targets[0][0];

        // integrate
        for (int c = 0; c < nc; c++)
        {
            Chain ch = _chains[c]; int n = ch.pos.Length;
            ch.pos[0] = ch.prev[0] = targets[c][0];
            for (int i = 1; i < n; i++)
            {
                float k = Mathf.Lerp(stiffnessTop, stiffnessBottom, (i - 1f) / Mathf.Max(1, n - 2));
                Vector3 v = (ch.pos[i] - ch.prev[i]) * (1f - damping);
                ch.prev[i] = ch.pos[i];
                ch.pos[i] += v + gravity * dt * dt;
                ch.pos[i] = Vector3.Lerp(ch.pos[i], targets[c][i], 1f - Mathf.Pow(1f - k, dt * 60f));
            }
        }
        // constraints
        for (int it = 0; it < iterations; it++)
        {
            for (int c = 0; c < nc; c++)
            {
                Chain ch = _chains[c]; int n = ch.pos.Length;
                for (int i = 1; i < n; i++)
                {
                    // segment length (the parent joint is not moved: the chain hangs)
                    Vector3 d = ch.pos[i] - ch.pos[i - 1];
                    float len = d.magnitude;
                    if (len > 1e-6f) ch.pos[i] = ch.pos[i - 1] + d * (ch.lengths[i - 1] / len);
                    // stay near the modelled place
                    float maxD = maxDeviation * ch.lengths[Mathf.Min(i - 1, ch.lengths.Length - 1)] * i;
                    Vector3 off = ch.pos[i] - targets[c][i];
                    if (off.magnitude > maxD) ch.pos[i] = targets[c][i] + off.normalized * maxD;
                    // legs last: a leg always wins (the knee never ends up outside the robe)
                    Collide(c, i);
                }
            }
            // neighbouring chains: the cloth between them can stretch or fold only so much
            for (int c = 0; c < nc; c++)
            {
                Chain a = _chains[c], b = _chains[(c + 1) % nc];
                int n = Mathf.Min(a.pos.Length, b.pos.Length);
                for (int j = 1; j < n; j++)
                {
                    float rest = _ringRest[c, j]; if (rest <= 1e-6f) continue;
                    Vector3 d = b.pos[j] - a.pos[j]; float len = d.magnitude; if (len < 1e-6f) continue;
                    float want = Mathf.Clamp(len, rest * minSpread, rest * maxSpread);
                    if (Mathf.Approximately(want, len)) continue;
                    Vector3 corr = d * (0.5f * (len - want) / len);
                    a.pos[j] += corr; b.pos[j] -= corr;
                }
            }
        }
        // a final pass with the legs, after the chains pulled on each other
        for (int c = 0; c < nc; c++)
            for (int i = 1; i < _chains[c].pos.Length; i++) Collide(c, i);

        // turn the bones so each one points at its next particle
        foreach (Chain ch in _chains)
        {
            for (int i = 0; i < ch.bones.Length; i++)
            {
                Transform bone = ch.bones[i];
                Vector3 cur = JointPos(ch, i + 1) - bone.position;
                Vector3 want = ch.pos[i + 1] - bone.position;
                if (cur.sqrMagnitude < 1e-10f || want.sqrMagnitude < 1e-10f) continue;
                bone.rotation = Quaternion.FromToRotation(cur, want) * bone.rotation;
            }
        }
    }

    void Collide(int c, int i)
    {
        Chain ch = _chains[c];
        for (int k = 0; k < _caps.Count; k++)
        {
            Capsule cap = _caps[k];
            PushOut(ref ch.pos[i], cap);
            if (!segmentCollision) continue;
            Vector3 a = cap.a.position, b = cap.b.position;
            float len = Vector3.Distance(a, b); if (len < 1e-6f) continue;
            float r = len * cap.ratio + len * collisionMargin;
            // the thigh hugs the top of the skirt: there a segment only keeps the room it had in the modelled pose
            if (cap.thigh) r = Mathf.Clamp(_segRest[c][i - 1, k] * 0.97f, len * cap.real, r);
            ClosestSegSeg(ch.pos[i - 1], ch.pos[i], a, b, out float s, out Vector3 pc, out Vector3 pl);
            Vector3 d = pc - pl; float dist = d.magnitude;
            if (dist >= r || dist < 1e-6f) continue;
            // only the lower joint moves (the chain hangs from the upper one)
            ch.pos[i] += d / dist * Mathf.Min((r - dist) / Mathf.Max(s, 0.3f), r);
        }
    }

    // closest points between segments p1-q1 and p2-q2 (s = position on the first one, 0..1)
    static void ClosestSegSeg(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2, out float s, out Vector3 c1, out Vector3 c2)
    {
        Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
        float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
        float c = Vector3.Dot(d1, r), b = Vector3.Dot(d1, d2), den = a * e - b * b;
        s = den > 1e-12f ? Mathf.Clamp01((b * f - c * e) / den) : 0f;
        float t = e > 1e-12f ? Mathf.Clamp01((b * s + f) / e) : 0f;
        s = a > 1e-12f ? Mathf.Clamp01((b * t - c) / a) : 0f;
        c1 = p1 + d1 * s; c2 = p2 + d2 * t;
    }

    void PushOut(ref Vector3 p, Capsule cap)
    {
        Vector3 a = cap.a.position, b = cap.b.position, ab = b - a;
        float len = ab.magnitude; if (len < 1e-6f) return;
        float r = len * cap.ratio + len * collisionMargin;
        float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / (len * len));
        Vector3 c = a + ab * t, d = p - c; float dist = d.magnitude;
        if (dist >= r) return;
        p = dist > 1e-6f ? c + d * (r / dist) : c + Vector3.Cross(ab, Vector3.up).normalized * r;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.8f);
        foreach (Chain ch in _chains)
            if (ch.pos != null) for (int i = 0; i + 1 < ch.pos.Length; i++) Gizmos.DrawLine(ch.pos[i], ch.pos[i + 1]);
        Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.5f);
        foreach (Capsule cap in _caps)
            if (cap.a && cap.b) Gizmos.DrawLine(cap.a.position, cap.b.position);
    }
}
