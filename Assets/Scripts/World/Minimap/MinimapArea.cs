using UnityEngine;

/// <summary>
/// Optional, in a district scene: the box (seen from above) that its minimap shows. Without one, the baker frames
/// the scene's buildings by itself. Re-bake after moving it (Tools > Minimap > Bake District Maps).
/// </summary>
public class MinimapArea : MonoBehaviour
{
    [Tooltip("Width (X) and depth (Z) in metres, centred on this object. The map is square: the bigger one wins.")]
    public Vector2 size = new Vector2(200f, 200f);

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.8f);
        Gizmos.DrawWireCube(transform.position, new Vector3(size.x, 1f, size.y));
    }
}
