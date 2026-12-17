using UnityEngine;

/// <summary>
/// Marks a water mesh (river, canal, pond) as "not ground": the player treats it like a drop and turns along
/// the bank instead of walking in (PlayerController.DropAhead). It gets a MeshCollider that nothing collides with
/// (Exclude Layers = everything), so physics ignores it; only rays see it (the edge check, the camera).
/// Put it on the object with the water's MeshFilter.
/// </summary>
[RequireComponent(typeof(MeshFilter))]
public class WaterSurface : MonoBehaviour
{
    void Awake()
    {
        var mf = GetComponent<MeshFilter>();
        var mc = GetComponent<MeshCollider>();
        if (mc == null) mc = gameObject.AddComponent<MeshCollider>();
        if (mc.sharedMesh == null) mc.sharedMesh = mf.sharedMesh;
        mc.convex = false;
        mc.isTrigger = false;
        mc.excludeLayers = ~0;      // no body collides with it; raycasts still hit it
    }
}
