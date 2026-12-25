using UnityEngine;

/// <summary>
/// Slows a particle effect down without editing its systems by hand - e.g. a fire breath that should burn like a
/// campfire. Put it on the effect's root: every ParticleSystem under it follows.
///   - Pace: how fast the particles leave (start speed). Lower = lazier flames.
///   - Lifetime: how long each particle lives (longer keeps slow flames tall).
///   - Amount: how many particles are emitted.
///   - Animation: the systems' own playback speed (flipbooks, noise, everything) - lower = calmer.
/// The systems' original values are remembered the first time, so the sliders can always go back to 1 = untouched.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class ParticlePace : MonoBehaviour
{
    [Tooltip("How fast the particles leave (start speed). 1 = original.")]
    [Range(0.05f, 1f)] public float pace = 0.3f;
    [Tooltip("How long each particle lives. 1 = original.")]
    [Range(0.25f, 4f)] public float lifetime = 1.6f;
    [Tooltip("How many particles are emitted. 1 = original.")]
    [Range(0f, 2f)] public float amount = 0.7f;
    [Tooltip("The systems' own playback speed (flipbook, noise, fade). 1 = original.")]
    [Range(0.1f, 1f)] public float animation = 0.75f;

    [System.Serializable]
    struct Original
    {
        public ParticleSystem ps;
        public ParticleSystem.MinMaxCurve speed, life, rate;
        public float sim;
    }
    [SerializeField, HideInInspector] Original[] _orig;

    void OnEnable() { Capture(); Apply(); }
    void OnValidate() { Capture(); Apply(); }

    // the untouched values, once (and for systems added later)
    void Capture()
    {
        var all = GetComponentsInChildren<ParticleSystem>(true);
        var list = new System.Collections.Generic.List<Original>();
        if (_orig != null) foreach (Original o in _orig) if (o.ps != null) list.Add(o);
        foreach (ParticleSystem ps in all)
        {
            bool known = false;
            foreach (Original o in list) if (o.ps == ps) { known = true; break; }
            if (known) continue;
            var m = ps.main;
            list.Add(new Original { ps = ps, speed = m.startSpeed, life = m.startLifetime, rate = ps.emission.rateOverTime, sim = m.simulationSpeed });
        }
        _orig = list.ToArray();
    }

    /// <summary>Applies the sliders (call after changing them from code).</summary>
    public void Apply()
    {
        if (_orig == null) return;
        foreach (Original o in _orig)
        {
            if (o.ps == null) continue;
            var m = o.ps.main;
            m.startSpeed = Scale(o.speed, pace);
            m.startLifetime = Scale(o.life, lifetime);
            m.simulationSpeed = o.sim * animation;
            var e = o.ps.emission;
            e.rateOverTime = Scale(o.rate, amount);
        }
    }

    static ParticleSystem.MinMaxCurve Scale(ParticleSystem.MinMaxCurve c, float k)
    {
        switch (c.mode)
        {
            case ParticleSystemCurveMode.Constant: return new ParticleSystem.MinMaxCurve(c.constant * k);
            case ParticleSystemCurveMode.TwoConstants: return new ParticleSystem.MinMaxCurve(c.constantMin * k, c.constantMax * k);
            default: c.curveMultiplier *= k; return c;
        }
    }
}
