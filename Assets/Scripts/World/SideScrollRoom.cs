using UnityEngine;

/// <summary>
/// A side-scrolling room (the Item Shop): while this component is enabled the player walks only left/right along
/// the room's axis (its own X), held on the walk line (its own position), and the camera point slides along the
/// same axis to follow him, clamped to the room's ends.
/// The PlayerController asks <see cref="Active"/> every physics step.
/// </summary>
public class SideScrollRoom : MonoBehaviour
{
    static SideScrollRoom _enabled;
    ExplorationDistrict _district;

    /// <summary>The side room the player is in now: enabled, and its scene's district is the current one
    /// (its scene stays loaded while the player walks the city).</summary>
    public static SideScrollRoom Active
    {
        get
        {
            if (_enabled == null) return null;
            if (_enabled._district == null) _enabled._district = ExplorationDistrict.Of(_enabled.gameObject.scene);
            if (_enabled._district != null && ExplorationDistrict.Current != _enabled._district) return null;
            return _enabled;
        }
    }

    [Tooltip("The camera zone's fixed point: it slides along the room's X to follow the player.")]
    public Transform cameraPoint;
    [Tooltip("The room's inside half width (metres, wall to centre): the camera slides only so far that its view stops at the walls, whatever the screen's shape.")]
    public float roomHalfWidth = 9f;
    [Tooltip("The player may walk this far left / right of the walk line's centre (metres).")]
    public float walkMinX = -6f, walkMaxX = 6f;
    [Tooltip("How quickly the camera catches up with the player (higher = tighter).")]
    public float follow = 5f;

    Vector3 _camLocal;      // the camera point's start, in this room's space
    bool _hasCam;
    Transform _player;

    /// <summary>The walking axis (the room's X, flat).</summary>
    public Vector3 Axis { get { Vector3 a = transform.right; a.y = 0f; return a.sqrMagnitude > 0.0001f ? a.normalized : Vector3.right; } }

    /// <summary>The distance off the walk line (sideways, flat) of a world position.</summary>
    public float Offset(Vector3 world)
    {
        Vector3 a = Axis; Vector3 n = new Vector3(-a.z, 0f, a.x);
        return Vector3.Dot(world - transform.position, n);
    }

    /// <summary>The position along the walk line of a world position (0 = centre).</summary>
    public float Along(Vector3 world) => Vector3.Dot(world - transform.position, Axis);

    void OnEnable()
    {
        _enabled = this;
        if (cameraPoint != null && !_hasCam) { _camLocal = transform.InverseTransformPoint(cameraPoint.position); _hasCam = true; }
    }

    void OnDisable()
    {
        if (_enabled == this) _enabled = null;
    }

    void LateUpdate()
    {
        if (cameraPoint == null || !_hasCam || Active != this) return;
        if (_player == null)
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc == null) return;
            _player = pc.transform;
        }
        // how wide the view is at the walk line, for this screen
        Camera cam = Camera.main;
        float dist = Mathf.Abs(_camLocal.z);
        float half = 3f;
        if (cam != null) half = dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * cam.aspect;
        float range = Mathf.Max(0f, roomHalfWidth - half);
        float x = Mathf.Clamp(Along(_player.position), -range, range);
        Vector3 local = _camLocal; local.x = x;
        Vector3 target = transform.TransformPoint(local);
        // just arrived (far away): jump there, otherwise glide
        if ((cameraPoint.position - target).sqrMagnitude > 25f) cameraPoint.position = target;
        else cameraPoint.position = Vector3.Lerp(cameraPoint.position, target, 1f - Mathf.Exp(-follow * Time.deltaTime));
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(transform.position + Axis * walkMinX, transform.position + Axis * walkMaxX);
    }
}
