using UnityEngine;

// An invisible guide wall: the player can't go through it and SLIDES smoothly along it, which pushes the
// player toward the right path (like walls that funnel you down a street).
//
// Setup: create an empty object, add this script (it adds a BoxCollider, set as trigger) and shape the box as a
// thin wall: long on one side, thin on the other (e.g. size X = 6, Z = 0.3). Rotate the object on Y to make any
// angle; use several walls, with their ends touching or overlapping, for corners and curves.
// Only the footprint on the ground matters (X and Z); the height of the box is ignored.
//
// How it slides: when the player gets closer to the wall than its own radius, only the part of the position that
// is going INTO the wall is removed. The part along the wall is untouched, so walking at an angle into the wall
// turns into a smooth glide along it, with no sticking and no bounce.
[RequireComponent(typeof(BoxCollider))]
public class SlideWall : MonoBehaviour
{
    [Tooltip("Raio do personagem. 0 = usa o raio do CapsuleCollider dele.")]
    [SerializeField] private float playerRadius = 0f;

    [Tooltip("Folga extra entre o personagem e a parede.")]
    [SerializeField] private float skin = 0.02f;

    private BoxCollider box;
    private PlayerController player;
    private Rigidbody body;
    private float radius;

    // Which side of the wall the player is on (-1 / +1 along the wall's thin axis); the player can't swap it.
    private float side;

    private void Reset()
    {
        BoxCollider c = GetComponent<BoxCollider>();
        if (c != null) { c.isTrigger = true; c.size = new Vector3(6f, 3f, 0.3f); }
    }

    private void Awake()
    {
        box = GetComponent<BoxCollider>();
    }

    private void FixedUpdate()
    {
        if (player == null)
        {
            player = FindObjectOfType<PlayerController>();
            if (player == null) return;

            body = player.GetRigidBody;

            CapsuleCollider capsule = player.GetComponent<CapsuleCollider>();
            float scale = Mathf.Max(player.transform.lossyScale.x, player.transform.lossyScale.z);
            radius = playerRadius > 0f ? playerRadius : (capsule != null ? capsule.radius * scale : 0.35f);
        }

        if (body == null || box == null) return;

        Vector3 world = body.position;
        Vector3 local = transform.InverseTransformPoint(world) - box.center;

        // Work in the wall's own space, in world units on each axis (so scaling doesn't distort the radius).
        Vector3 s = transform.lossyScale;
        float sx = Mathf.Max(0.0001f, Mathf.Abs(s.x)), sz = Mathf.Max(0.0001f, Mathf.Abs(s.z));
        float qx = local.x * sx, qz = local.z * sz;
        float hx = box.size.x * 0.5f * sx, hz = box.size.z * 0.5f * sz;

        // The thin axis is the one with the smaller size.
        bool thinIsZ = hz <= hx;
        float thin = thinIsZ ? qz : qx;
        float hThin = thinIsZ ? hz : hx;

        float cx = Mathf.Clamp(qx, -hx, hx);
        float cz = Mathf.Clamp(qz, -hz, hz);

        float dx = qx - cx, dz = qz - cz;
        float distance = Mathf.Sqrt(dx * dx + dz * dz);

        float needed = radius + skin;
        float newX = qx, newZ = qz;
        Vector3 normalLocal = Vector3.zero;

        if (distance > 0.0001f)
        {
            // Outside the wall's rectangle: remember the side, and push out only if too close.
            if (Mathf.Abs(thin) > hThin) side = Mathf.Sign(thin);

            if (distance >= needed) return;

            normalLocal = new Vector3(dx, 0f, dz) / distance;
            newX = cx + normalLocal.x * needed;
            newZ = cz + normalLocal.z * needed;
        }
        else
        {
            // Inside the wall (it was too fast, or the wall appeared on top of the player): go back to the
            // side it came from.
            float dir = side != 0f ? side : (thin >= 0f ? 1f : -1f);

            if (thinIsZ) { newZ = dir * (hThin + needed); normalLocal = new Vector3(0f, 0f, dir); }
            else         { newX = dir * (hThin + needed); normalLocal = new Vector3(dir, 0f, 0f); }
        }

        // Back to world space.
        Vector3 corrected = transform.TransformPoint(new Vector3(newX / sx, local.y, newZ / sz) + box.center);
        corrected.y = world.y; // never touch the height
        body.position = corrected;

        // Keep the speed ALONG the wall, cancel only the part going into it.
        Vector3 normalWorld = transform.TransformDirection(new Vector3(normalLocal.x / sx, 0f, normalLocal.z / sz)).normalized;
        Vector3 velocity = body.linearVelocity;
        float into = Vector3.Dot(velocity, normalWorld);
        if (into < 0f) body.linearVelocity = velocity - normalWorld * into;
    }

    // Orange wall in the Scene view, with a line showing its direction.
    private void OnDrawGizmos()
    {
        BoxCollider b = GetComponent<BoxCollider>();
        if (b == null) return;

        Gizmos.color = new Color(1f, 0.55f, 0.1f, 0.95f);
        Matrix4x4 old = Gizmos.matrix;
        Gizmos.matrix = transform.localToWorldMatrix;

        Vector3 size = b.size;
        Gizmos.DrawWireCube(b.center, size);

        // Flat footprint (the height is ignored by the wall).
        Gizmos.color = new Color(1f, 0.55f, 0.1f, 0.25f);
        Gizmos.DrawCube(b.center + Vector3.down * (size.y * 0.5f - 0.02f), new Vector3(size.x, 0.04f, size.z));

        Gizmos.matrix = old;
    }
}
