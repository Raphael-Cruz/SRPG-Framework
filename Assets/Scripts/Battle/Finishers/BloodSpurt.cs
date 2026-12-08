using UnityEngine;

/// <summary>
/// The blood of a finishing blow: the particle systems of this prefab (Resources/Effects/Finisher/BloodSpurt) stick to a
/// bone of the victim (the throat) and spray along a direction while the body falls. The particles themselves are in
/// world space, so they arc and drop on their own. Removes itself when everything has played.
/// </summary>
public class BloodSpurt : MonoBehaviour
{
    [Tooltip("Seconds it keeps following the bone.")]
    public float followSeconds = 1.2f;
    public float lifeSeconds = 3.5f;

    Transform _bone;
    Vector3 _localOffset, _dirLocal;
    float _born;

    public static BloodSpurt Spawn(GameObject prefab, Transform bone, Vector3 worldOffset, Vector3 worldDir, float amount = 1f)
    {
        if (prefab == null || bone == null) return null;
        var go = Instantiate(prefab, bone.position + worldOffset, Quaternion.LookRotation(worldDir.normalized));
        var b = go.GetComponent<BloodSpurt>() ?? go.AddComponent<BloodSpurt>();
        b._bone = bone;
        b._localOffset = bone.InverseTransformVector(worldOffset);
        b._dirLocal = bone.InverseTransformDirection(worldDir.normalized);
        b._born = Time.time;
        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>())
        {
            if (!Mathf.Approximately(amount, 1f)) Scale(ps, amount);
            ps.Play(false);
        }
        return b;
    }

    // less (or more) blood: fewer particles, same look
    static void Scale(ParticleSystem ps, float k)
    {
        var em = ps.emission;
        em.rateOverTimeMultiplier *= k;
        em.rateOverDistanceMultiplier *= k;
        var bursts = new ParticleSystem.Burst[em.burstCount];
        em.GetBursts(bursts);
        for (int i = 0; i < bursts.Length; i++)
        {
            var c = bursts[i].count;
            c.constantMin *= k; c.constantMax *= k; c.constant *= k;
            bursts[i].count = c;
        }
        em.SetBursts(bursts);
    }

    float _splatSize, _splatReach, _splatAt = -1f;
    GameObject _near;

    /// <summary>Leaves a stain on the ground where the spray lands, 'delay' seconds after the blow.</summary>
    public void SplatOnGround(float size, float reach, float delay, GameObject near)
    {
        if (size <= 0f) return;
        _splatSize = size; _splatReach = reach; _splatAt = Time.time + Mathf.Max(0f, delay); _near = near;
    }

    void LateUpdate()
    {
        if (_splatAt >= 0f && Time.time >= _splatAt)
        {
            _splatAt = -1f;
            Vector3 sd = transform.forward; sd.y = 0f;
            if (sd.sqrMagnitude < 0.0001f) sd = Vector3.forward;
            sd.Normalize();
            Vector3 at = transform.position + sd * _splatReach;
            DeathAftermath.Splat(at, sd, new Vector2(_splatSize * 0.75f, _splatSize * 1.2f), 0.5f, _near);
        }
        if (Time.time - _born > lifeSeconds) { Destroy(gameObject); return; }
        if (_bone == null || Time.time - _born > followSeconds) return;
        transform.position = _bone.position + _bone.TransformVector(_localOffset);
        Vector3 d = _bone.TransformDirection(_dirLocal);
        if (d.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(d);
    }
}
