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

    public static BloodSpurt Spawn(GameObject prefab, Transform bone, Vector3 worldOffset, Vector3 worldDir)
    {
        if (prefab == null || bone == null) return null;
        var go = Instantiate(prefab, bone.position + worldOffset, Quaternion.LookRotation(worldDir.normalized));
        var b = go.GetComponent<BloodSpurt>() ?? go.AddComponent<BloodSpurt>();
        b._bone = bone;
        b._localOffset = bone.InverseTransformVector(worldOffset);
        b._dirLocal = bone.InverseTransformDirection(worldDir.normalized);
        b._born = Time.time;
        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>()) ps.Play(false);
        return b;
    }

    void LateUpdate()
    {
        if (Time.time - _born > lifeSeconds) { Destroy(gameObject); return; }
        if (_bone == null || Time.time - _born > followSeconds) return;
        transform.position = _bone.position + _bone.TransformVector(_localOffset);
        Vector3 d = _bone.TransformDirection(_dirLocal);
        if (d.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(d);
    }
}
