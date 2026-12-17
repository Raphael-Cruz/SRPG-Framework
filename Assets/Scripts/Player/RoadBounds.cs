using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Limits where the player can walk in the exploration map (the "road"): the player keeps its depth movement
// (W/S) but can never leave the road.
//
// A road can have ANY shape: create one object per piece (each with this script and its BoxCollider) and let
// the pieces overlap. The walkable area is the UNION of all of them, e.g. two boxes make an L, three make a T,
// a long box plus a wide box make a plaza at the end of a street.
//
// Setup (per piece): create an empty object, add this script (it adds a BoxCollider, set as trigger) and size
// the box. Only the box's footprint on the ground matters (X and Z); its height is ignored. Rotation and scale
// are respected, so a piece can run diagonally. Walking into an edge just stops the player there (sliding
// along the edge still works).
//
// DIRECTION (for the camera): each piece can say which way its road runs straight (the yellow arrow in the
// Scene view). Camera zones with "Align With Road" turn their camera square to it (side-on or along it,
// whichever is closest to the zone's own yaw), so pressing a direction walks straight along the road.
// The player's movement itself is never changed. Auto = the length of the box (only on pieces clearly longer
// than wide); Custom = the Yaw typed here; None = no direction (squares, wide areas).
[RequireComponent(typeof(BoxCollider))]
public class RoadBounds : MonoBehaviour
{
    [Tooltip("Margem (em unidades) para dentro da borda: o centro do personagem nao chega ate a borda.")]
    [SerializeField] private float edgePadding = 0.3f;

    public enum DirectionMode { Auto, Custom, None }
    [Header("Direcao do caminho (para a camera)")]
    [Tooltip("Auto: o comprimento da caixa (so em pecas bem mais longas que largas). Custom: o Yaw abaixo. None: sem direcao (pracas, areas largas).")]
    [SerializeField] private DirectionMode direction = DirectionMode.Auto;
    [Tooltip("Custom: a direcao reta do caminho, em graus (seta amarela na Scene).")]
    [SerializeField] private float yaw = 0f;

    private static readonly List<RoadBounds> Pieces = new List<RoadBounds>();
    private static RoadBounds _directionPiece;

    private BoxCollider box;
    private PlayerController player;
    private Rigidbody body;

    private void Reset()
    {
        BoxCollider c = GetComponent<BoxCollider>();
        if (c != null) c.isTrigger = true;
    }

    private void Awake()
    {
        box = GetComponent<BoxCollider>();
    }

    private void OnEnable()
    {
        if (!Pieces.Contains(this)) Pieces.Add(this);
    }

    private void OnDisable()
    {
        Pieces.Remove(this);
    }

    // One piece drives the whole road, so the player is only corrected once per physics step.
    private void FixedUpdate()
    {
        if (Pieces.Count == 0 || Pieces[0] != this) return;

        if (player == null)
        {
            player = FindObjectOfType<PlayerController>();
            if (player == null) return;
            body = player.GetRigidBody;
        }

        if (body == null) return;

        Vector3 position = body.position;

        // Inside any piece: nothing to do. Otherwise go to the closest point of the closest piece.
        Vector3 best = position;
        float bestSqr = float.MaxValue;

        // only the road of the district the player is in: another district's pieces (the War Room's, kept loaded
        // and partly active while away) never pull him over there
        Scene here = ExplorationDistrict.Current != null ? ExplorationDistrict.Current.gameObject.scene : default;
        foreach (RoadBounds piece in Pieces)
        {
            if (piece == null) continue;
            if (here.IsValid() && piece.gameObject.scene != here) continue;

            Vector3 nearest = piece.NearestInside(position);
            float sqr = (nearest - position).sqrMagnitude;

            if (sqr < 0.000001f) return; // already walkable

            if (sqr < bestSqr) { bestSqr = sqr; best = nearest; }
        }

        if (bestSqr == float.MaxValue) return;

        Vector3 push = position - best; // from the walkable point toward where the player is: "outward"
        body.position = best;

        push.y = 0f;
        if (push.sqrMagnitude > 0f)
        {
            Vector3 outward = push.normalized;
            Vector3 velocity = body.linearVelocity;
            float against = Vector3.Dot(velocity, outward);
            if (against > 0f) body.linearVelocity = velocity - outward * against;
        }
    }

    /// <summary>The direction (yaw, degrees) of the road piece the position is on; with overlapping pieces, the one
    /// the position is deepest inside. False = no piece with a direction there.</summary>
    public static bool DirectionAt(Vector3 position, out float roadYaw)
    {
        roadYaw = 0f;
        // stay with the piece he is on until he leaves it (no back-and-forth where pieces overlap)
        if (_directionPiece != null && _directionPiece.isActiveAndEnabled && _directionPiece.Depth(position) >= 0f && _directionPiece.TryDirection(out roadYaw)) return true;
        _directionPiece = null;
        float bestDepth = float.MinValue;
        foreach (RoadBounds piece in Pieces)
        {
            if (piece == null || !piece.TryDirection(out float y)) continue;
            float depth = piece.Depth(position);
            if (depth < 0f || depth <= bestDepth) continue;
            bestDepth = depth; roadYaw = y; _directionPiece = piece;
        }
        return bestDepth > float.MinValue;
    }

    /// <summary>This piece's road direction (yaw in degrees), if it has one.</summary>
    public bool TryDirection(out float roadYaw)
    {
        roadYaw = 0f;
        if (direction == DirectionMode.None) return false;
        if (direction == DirectionMode.Custom) { roadYaw = yaw; return true; }
        if (box == null) box = GetComponent<BoxCollider>();
        if (box == null) return false;
        Vector3 s = transform.lossyScale;
        float lx = Mathf.Abs(box.size.x * s.x), lz = Mathf.Abs(box.size.z * s.z);
        // Auto: only real stretches of road (clearly longer than wide, and long), not small connecting pieces
        if (Mathf.Max(lx, lz) < 2.5f * Mathf.Min(lx, lz) || Mathf.Max(lx, lz) < 8f) return false;
        Vector3 axis = lz >= lx ? transform.forward : transform.right;
        axis.y = 0f;
        if (axis.sqrMagnitude < 0.0001f) return false;
        roadYaw = Mathf.Atan2(axis.x, axis.z) * Mathf.Rad2Deg;
        return true;
    }

    // how far inside the piece (m to the nearest side); negative = outside
    private float Depth(Vector3 world)
    {
        if (box == null) box = GetComponent<BoxCollider>();
        if (box == null) return -1f;
        Vector3 s = transform.lossyScale;
        Vector3 local = transform.InverseTransformPoint(world) - box.center;
        float dx = (box.size.x * 0.5f - Mathf.Abs(local.x)) * Mathf.Abs(s.x);
        float dz = (box.size.z * 0.5f - Mathf.Abs(local.z)) * Mathf.Abs(s.z);
        return Mathf.Min(dx, dz);
    }

    [ContextMenu("Direction: use the box's length")]
    private void YawFromLength()
    {
        if (box == null) box = GetComponent<BoxCollider>();
        Vector3 s = transform.lossyScale;
        Vector3 axis = Mathf.Abs(box.size.z * s.z) >= Mathf.Abs(box.size.x * s.x) ? transform.forward : transform.right;
        yaw = Mathf.Atan2(axis.x, axis.z) * Mathf.Rad2Deg;
        direction = DirectionMode.Custom;
    }

    // The point of this piece (padding applied) closest to `world`; the height is kept.
    private Vector3 NearestInside(Vector3 world)
    {
        if (box == null) box = GetComponent<BoxCollider>();
        if (box == null) return world;

        Vector3 local = transform.InverseTransformPoint(world) - box.center;

        Vector3 scale = transform.lossyScale;
        float padX = edgePadding / Mathf.Max(0.0001f, Mathf.Abs(scale.x));
        float padZ = edgePadding / Mathf.Max(0.0001f, Mathf.Abs(scale.z));
        float halfX = Mathf.Max(0f, box.size.x * 0.5f - padX);
        float halfZ = Mathf.Max(0f, box.size.z * 0.5f - padZ);

        local.x = Mathf.Clamp(local.x, -halfX, halfX);
        local.z = Mathf.Clamp(local.z, -halfZ, halfZ);

        Vector3 result = transform.TransformPoint(local + box.center);
        result.y = world.y; // never touch the height (jumps, slopes)
        return result;
    }

    // Green box in the Scene view.
    private void OnDrawGizmos()
    {
        BoxCollider b = GetComponent<BoxCollider>();
        if (b == null) return;

        Gizmos.color = new Color(0.3f, 1f, 0.4f, 0.9f);
        Matrix4x4 old = Gizmos.matrix;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(b.center, b.size);
        Gizmos.matrix = old;

        // the road's direction: a yellow double arrow
        if (TryDirection(out float y))
        {
            Vector3 c = transform.TransformPoint(b.center);
            Vector3 d = Quaternion.Euler(0f, y, 0f) * Vector3.forward;
            float len = Mathf.Min(Mathf.Max(Mathf.Abs(b.size.x * transform.lossyScale.x), Mathf.Abs(b.size.z * transform.lossyScale.z)) * 0.45f, 12f);
            Vector3 side = Vector3.Cross(Vector3.up, d) * 0.6f;
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.95f);
            Gizmos.DrawLine(c - d * len, c + d * len);
            Gizmos.DrawLine(c + d * len, c + d * (len - 1f) + side); Gizmos.DrawLine(c + d * len, c + d * (len - 1f) - side);
            Gizmos.DrawLine(c - d * len, c - d * (len - 1f) + side); Gizmos.DrawLine(c - d * len, c - d * (len - 1f) - side);
        }
    }
}
