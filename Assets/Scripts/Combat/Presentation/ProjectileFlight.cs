using System;
using UnityEngine;

/// <summary>
/// Flies a projectile (arrow, fireball...) from where it is to a target, on an optional arc, its tip always along the
/// flight. On a HIT it stops on the target's body and calls onArrive. On a MISS it passes beside the target, calls
/// onArrive as it goes by (the swoosh), keeps flying and falls away. Lives on the projectile itself, so it keeps
/// flying even if the shooter is gone.
/// </summary>
public class ProjectileFlight : MonoBehaviour
{
    Vector3 _from, _to, _tipLocal;
    float _arc, _speed, _t, _duration, _missExtra;
    Transform _target;
    bool _miss, _arrived;
    Action _onArrive;
    float _stickSeconds;          // > 0: stays stuck where it arrives (ground / body) for this long
    Transform _stickParent;       // what it stays stuck in (moves with it), null = the world

    /// <summary>The projectile arrives with its TIP at the target point (not its pivot), 'embed' metres in.
    /// Arrows have their pivot at the tail: without this the whole shaft would end up inside the target.</summary>
    public ProjectileFlight ArriveWithTip(float embed)
    {
        float reach = TipReach();
        Vector3 dir = _to - _from;
        if (reach > 0.01f && dir.sqrMagnitude > 0.0001f)
        {
            _to -= dir.normalized * Mathf.Max(0f, reach - embed);
            _duration = Mathf.Max(0.05f, Vector3.Distance(_from, _to) / _speed);
        }
        return this;
    }

    /// <summary>On arrival it stays stuck there (in the ground, or in 'parent' - e.g. a body bone) for 'seconds'.</summary>
    public ProjectileFlight StickOnArrival(float seconds, Transform parent = null)
    {
        _stickSeconds = Mathf.Max(0f, seconds);
        _stickParent = parent;
        return this;
    }

    // how far the tip is from the pivot, in world units (from the meshes, along the tip axis)
    float TipReach()
    {
        float best = 0f;
        foreach (MeshFilter mf in GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 local = transform.InverseTransformPoint(mf.transform.TransformPoint(c));
                best = Mathf.Max(best, Vector3.Dot(local, _tipLocal));
            }
        }
        return transform.TransformVector(_tipLocal * best).magnitude;
    }

    /// <summary>Starts the flight. tipLocal = the model's axis that points out of the tip (Vector3.forward for most prefabs).
    /// arc = height of the curve as a fraction of the distance (0 = straight).</summary>
    public static ProjectileFlight Launch(GameObject projectile, Transform target, float speed, float arc, bool miss,
                                          Vector3 tipLocal, Action onArrive)
    {
        if (projectile == null) { onArrive?.Invoke(); return null; }
        var f = projectile.GetComponent<ProjectileFlight>();
        if (f == null) f = projectile.AddComponent<ProjectileFlight>();
        f.Begin(target, speed, arc, miss, tipLocal, onArrive);
        return f;
    }

    /// <summary>Flies to a point (e.g. the ground of an area skill) and calls onArrive there.</summary>
    public static ProjectileFlight LaunchToPoint(GameObject projectile, Vector3 point, float speed, float arc,
                                                 Vector3 tipLocal, Action onArrive)
    {
        var f = Launch(projectile, null, speed, arc, false, tipLocal, onArrive);
        if (f != null) f.SetEnd(point);
        return f;
    }

    void SetEnd(Vector3 point)
    {
        _to = point;
        _duration = Mathf.Max(0.05f, Vector3.Distance(_from, _to) / _speed);
    }

    void Begin(Transform target, float speed, float arc, bool miss, Vector3 tipLocal, Action onArrive)
    {
        _target = target; _speed = Mathf.Max(1f, speed); _arc = Mathf.Max(0f, arc); _miss = miss;
        _tipLocal = tipLocal.sqrMagnitude > 0.0001f ? tipLocal.normalized : Vector3.forward;
        _onArrive = onArrive; _t = 0f; _arrived = false;
        _from = transform.position;

        Vector3 aim = target != null ? BodyCenter(target) : _from + transform.rotation * _tipLocal * 10f;
        if (miss && target != null)
        {
            // beside the target (left or right of the line of fire, a little high) and on past it
            Vector3 line = aim - _from; line.y = 0f;
            Vector3 side = Vector3.Cross(Vector3.up, line.sqrMagnitude > 0.001f ? line.normalized : Vector3.forward);
            aim += side * (UnityEngine.Random.value < 0.5f ? -1f : 1f) * UnityEngine.Random.Range(0.7f, 1.0f)
                 + Vector3.up * UnityEngine.Random.Range(0.1f, 0.4f);
        }
        _to = aim;
        _duration = Mathf.Max(0.05f, Vector3.Distance(_from, _to) / _speed);
        _missExtra = 0.6f;                      // a miss keeps going 60% further, dropping
        enabled = true;
    }

    Vector3 PointAt(float k)
    {
        Vector3 p = Vector3.Lerp(_from, _to, k);
        float d = Vector3.Distance(_from, _to);
        p.y += _arc * d * 4f * k * (1f - k);                 // parabola: 0 at both ends, top in the middle
        if (k > 1f) p.y -= (k - 1f) * (k - 1f) * d * 1.5f;   // past the target (a miss): it falls away
        return p;
    }

    void Update()
    {
        _t += Time.deltaTime;
        float k = _t / _duration;
        float end = _miss ? 1f + _missExtra : 1f;

        Vector3 before = transform.position;
        Vector3 now = PointAt(Mathf.Min(k, end));
        transform.position = now;
        Vector3 vel = now - before;
        if (vel.sqrMagnitude > 0.000001f)
            transform.rotation = Quaternion.FromToRotation(_tipLocal, vel.normalized);

        if (!_arrived && k >= 1f)
        {
            _arrived = true;
            _onArrive?.Invoke();            // hit: on the body / miss: as it passes the target
            if (!_miss)
            {
                if (_stickSeconds > 0f)
                {
                    // it stays where it struck (tip in the ground / in the body), then goes
                    if (_stickParent != null) transform.SetParent(_stickParent, true);
                    enabled = false;
                    Destroy(gameObject, _stickSeconds);
                    return;
                }
                Destroy(gameObject); return;
            }
        }
        if (k >= end) Destroy(gameObject);
    }

    /// <summary>The middle of a unit's body (its meshes), else 1 m above its feet.</summary>
    public static Vector3 BodyCenter(Transform target)
    {
        bool any = false; Bounds b = default;
        foreach (Renderer r in target.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer || !r.enabled) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        return any ? b.center : target.position + Vector3.up;
    }
}
