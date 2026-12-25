using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Drizzle that follows the camera: put it on a ParticleSystem (box shape, world simulation) in a district scene.
/// Every frame the emitter sits above the main camera, so the rain is always around the player without filling the
/// whole valley with particles. Optional splash system (child) follows on the ground. Off when the district is away
/// (the scene's root is switched off with it).
/// Dry places: every <see cref="RainBlocker"/> near the rain is fed to the particle Triggers module (Inside/Enter = Kill)
/// of the rain and of the splashes, so it does not rain or splash under the roofs that have one.
/// </summary>
[RequireComponent(typeof(ParticleSystem))]
public class RainAroundCamera : MonoBehaviour
{
    [Tooltip("Height of the emitter above the camera.")]
    public float above = 9f;
    [Tooltip("How far ahead of the camera (along its view) the box is centred.")]
    public float ahead = 6f;
    [Tooltip("Optional ground splashes: kept at the player's feet height.")]
    public ParticleSystem splashes;
    [Tooltip("Rain blockers further than this from the emitter are left out of the particle triggers (cheaper).")]
    public float blockerRange = 130f;

    Camera _cam;
    ParticleSystem _ps;
    int _seenVersion = -1;
    float _nextCheck;
    Vector3 _checkedAt;
    readonly List<Collider> _near = new List<Collider>();
    readonly List<Collider> _applied = new List<Collider>();

    void LateUpdate()
    {
        if (_cam == null || !_cam.isActiveAndEnabled) _cam = Camera.main;
        if (_cam == null) return;
        Vector3 fw = _cam.transform.forward; fw.y = 0f;
        if (fw.sqrMagnitude > 0.001f) fw.Normalize();
        Vector3 c = _cam.transform.position + fw * ahead;
        transform.position = c + Vector3.up * above;
        if (splashes != null)
        {
            GameObject p = GameObject.FindWithTag("Player");
            float y = p != null ? p.transform.position.y + 0.05f : c.y - 2f;
            splashes.transform.position = new Vector3(c.x, y, c.z);
        }
        UpdateBlockers();
    }

    // which dry volumes are near: re-checked when one is added/removed, or every second after moving 20 m
    void UpdateBlockers()
    {
        bool changed = RainBlocker.Version != _seenVersion;
        if (!changed && (Time.unscaledTime < _nextCheck || (transform.position - _checkedAt).sqrMagnitude < 20f * 20f)) return;
        _seenVersion = RainBlocker.Version; _nextCheck = Time.unscaledTime + 1f; _checkedAt = transform.position;

        _near.Clear();
        float r2 = blockerRange * blockerRange;
        var all = RainBlocker.All;
        for (int i = 0; i < all.Count; i++)
        {
            Collider col = all[i] != null ? all[i].Collider : null;
            if (col == null || !col.enabled) continue;
            Vector3 d = col.bounds.ClosestPoint(transform.position) - transform.position; d.y = 0f;
            if (d.sqrMagnitude <= r2) _near.Add(col);
        }
        if (!changed && SameAsApplied()) return;
        _applied.Clear(); _applied.AddRange(_near);
        if (_ps == null) _ps = GetComponent<ParticleSystem>();
        Apply(_ps);
        if (splashes != null) Apply(splashes);
    }

    bool SameAsApplied()
    {
        if (_near.Count != _applied.Count) return false;
        for (int i = 0; i < _near.Count; i++) if (_near[i] != _applied[i]) return false;
        return true;
    }

    void Apply(ParticleSystem ps)
    {
        var t = ps.trigger;
        while (t.colliderCount > 0) t.RemoveCollider(0);
        for (int i = 0; i < _applied.Count; i++) t.AddCollider(_applied[i]);
        t.enabled = _applied.Count > 0;
        t.inside = ParticleSystemOverlapAction.Kill;
        t.enter = ParticleSystemOverlapAction.Kill;
        t.exit = ParticleSystemOverlapAction.Ignore;
        t.outside = ParticleSystemOverlapAction.Ignore;
        t.radiusScale = 1f;
    }
}
