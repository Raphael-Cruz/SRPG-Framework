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
//  3. Add this script to that slope object. Nothing else is needed: the player's controller glues to it by itself.
//
// The glue only acts on objects with this script, so the player still falls normally off cliffs and ledges.
// The slope collider can be as steep as the stairs; it only has to be solid, not tall.
//
// FEET: the body slides on the ramp, but the feet step on the real steps (FootIK). For that, the step models
// under this object get a "feet only" collider when the game starts: their (disabled) MeshCollider is switched on
// with Exclude Layers = Everything, so nothing collides with it and only the feet's rays see it. Models with no
// collider get one. Turn "Feet On Steps" off to keep the steps without any collider.
public class StairsRamp : MonoBehaviour
{
    [Tooltip("The feet step on the real steps (the step models under this object get a collider only the feet see).")]
    [SerializeField] private bool feetOnSteps = true;

    private void Awake()
    {
        if (feetOnSteps)
        {
            Collider ramp = GetComponent<Collider>();
            foreach (MeshFilter mf in GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || mf.GetComponent<Renderer>() == null) continue;
                MeshCollider mc = mf.GetComponent<MeshCollider>();
                if (mc == null) { mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; }
                else if (mc == ramp || mc.enabled) continue;      // a collider in use stays as it is
                mc.excludeLayers = ~0;                             // touches nothing: only the feet's rays see it
                mc.enabled = true;
            }
        }
        // The player's PlayerController does the gluing by itself (it knows when it stands on a StairsRamp).
    }
}
