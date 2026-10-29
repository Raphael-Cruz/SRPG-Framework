using UnityEngine;

// Marks an object as a STAIRCASE ramp: while the player stands on it, he is glued to its surface, going up and
// down like on a smooth slope, with no bouncing, no falling step by step and no physics hops.
//
// How to set up a staircase:
//  1. Keep the stairs' visual model, but REMOVE or disable the collider of its steps (a stair collider is what
//     makes the player hop and "fall" step by step).
//  2. Add a simple SLOPE collider over the stairs, from the bottom step edge to the top step edge. The easiest
//     way: an empty child object with a BoxCollider, rotated on X (or Z) to the slope angle, thin (e.g. height
//     0.1). A MeshCollider shaped like a ramp also works.
//  3. Add this script to that slope object. Nothing else is needed: the player gets the glue automatically.
//
// The glue only acts on objects with this script, so the player still falls normally off cliffs and ledges.
// The slope collider can be as steep as the stairs; it only has to be solid, not tall.
public class StairsRamp : MonoBehaviour
{
    private void Awake()
    {
        // Zero setup: make sure the player has the glue.
        BasicBehaviour player = FindObjectOfType<BasicBehaviour>();
        if (player != null && player.GetComponent<StairsGlue>() == null)
            player.gameObject.AddComponent<StairsGlue>();
    }
}
