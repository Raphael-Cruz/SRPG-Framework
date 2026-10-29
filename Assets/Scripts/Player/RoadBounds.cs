using System.Collections.Generic;
using UnityEngine;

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
[RequireComponent(typeof(BoxCollider))]
public class RoadBounds : MonoBehaviour
{
    [Tooltip("Margem (em unidades) para dentro da borda: o centro do personagem nao chega ate a borda.")]
    [SerializeField] private float edgePadding = 0.3f;

    private static readonly List<RoadBounds> Pieces = new List<RoadBounds>();

    private BoxCollider box;
    private BasicBehaviour player;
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
            player = FindObjectOfType<BasicBehaviour>();
            if (player == null) return;
            body = player.GetRigidBody;
        }

        if (body == null) return;

        Vector3 position = body.position;

        // Inside any piece: nothing to do. Otherwise go to the closest point of the closest piece.
        Vector3 best = position;
        float bestSqr = float.MaxValue;

        foreach (RoadBounds piece in Pieces)
        {
            if (piece == null) continue;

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
    }
}
