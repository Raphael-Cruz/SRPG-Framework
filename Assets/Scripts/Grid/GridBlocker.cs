using UnityEngine;

/// <summary>
/// A box you place in a battle map to decide tiles by hand: every tile whose centre is inside it is BLOCKED
/// (or, with Make Walkable, forced FREE). It wins over the automatic rules of the GridManager (rocks, walls,
/// steep terrain), for the spots where those get it wrong. Shown as a red / green box in the Scene view.
/// </summary>
public class GridBlocker : MonoBehaviour
{
    [Tooltip("The box size in metres (local to this object: it moves, turns and scales with it).")]
    public Vector3 size = new Vector3(1.4f, 4f, 1.4f);

    [Tooltip("Off: the tiles inside are blocked. On: the tiles inside are walkable, whatever the automatic rules say.")]
    public bool makeWalkable;

    // the box drawn by the gizmo: size in this object's local space
    public bool Contains(Vector3 worldPoint)
    {
        Vector3 p = transform.InverseTransformPoint(worldPoint);
        return Mathf.Abs(p.x) <= size.x * 0.5f && Mathf.Abs(p.y) <= size.y * 0.5f && Mathf.Abs(p.z) <= size.z * 0.5f;
    }

    void OnDrawGizmos()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Color c = makeWalkable ? new Color(0.2f, 1f, 0.3f) : new Color(1f, 0.2f, 0.2f);
        Gizmos.color = new Color(c.r, c.g, c.b, 0.15f);
        Gizmos.DrawCube(Vector3.zero, size);
        Gizmos.color = c;
        Gizmos.DrawWireCube(Vector3.zero, size);
    }
}
