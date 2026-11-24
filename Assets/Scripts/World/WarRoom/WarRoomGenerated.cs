using UnityEngine;

/// <summary>
/// Marks the War Room's generated room (Tools > SRPG > War Room > 2. Build Scene makes this object again each time).
/// Turn "Rebuild Room" off once you start editing the room by hand, so the builder never replaces your changes.
/// </summary>
public class WarRoomGenerated : MonoBehaviour
{
    [Tooltip("ON: 'Build Scene' replaces this object with a fresh room. OFF: the builder leaves it alone.")]
    public bool rebuildRoom = true;
}
