// Lets other builders (Jernborough v2's Railwaymen's Lane) raise the same kitbashed half-timber houses as the Workers
// District: stone ground floor, timber storeys, gable roofs, the same tints. Nothing here changes Kirkestrand.
using System.Collections.Generic;
using UnityEngine;

public static partial class WorkersDistrictBuilder
{
    /// <summary>One house: front = the middle of its facade (world XZ), face = the way the facade looks (world yaw),
    /// w / d in 3 m kit modules (6 or 9...), door = module index of the door on the facade (-1 = none).
    /// Floor level is taken from the terrain colliders under it (frontFloor: from the street in front).</summary>
    public static int KitHouse(Transform root, string name, Vector2 front, float face, int w, int d, int floors, int door, int seed, Terrain terrain, bool frontFloor = true, float setback = 0f)
    {
        if (_mats == null) _mats = new Dictionary<Material, Material>();
        return BuildUnit(root, new Unit(name, front.x, front.y, face, w, d, floors, door, seed) { frontFloor = frontFloor, setback = setback }, terrain);
    }

    /// <summary>One loose kit module (DemonicVillage), dressed like the houses (tinted, no colliders).</summary>
    public static GameObject KitModule(Transform parent, string module, Vector3 localPos, float rotY, Vector3 scale)
    {
        if (_mats == null) _mats = new Dictionary<Material, Material>();
        return Piece(parent, module, localPos, rotY, scale);
    }

    public static void KitReset() { _mods = null; _mats = new Dictionary<Material, Material>(); _litGlass = null; }
}
