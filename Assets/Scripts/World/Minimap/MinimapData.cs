using UnityEngine;

/// <summary>
/// The minimap of one district: a picture of it seen from above and the piece of the world (X/Z) it covers.
/// Made by Tools > Minimap > Bake District Maps (Editor/MinimapBaker); one per district scene, in
/// Resources/UI/Minimap/Maps, named like the scene. A district without one shows no minimap (interiors).
/// </summary>
[CreateAssetMenu(menuName = "SRPG/Minimap Data", fileName = "MinimapData")]
public class MinimapData : ScriptableObject
{
    [Tooltip("The district scene this map belongs to.")]
    public string sceneName;
    public Texture2D picture;
    [Tooltip("World X/Z of the picture's bottom-left corner (south-west).")]
    public Vector2 worldMin;
    [Tooltip("World metres covered by the picture (X and Z, the same: the picture is square).")]
    public float worldSize = 100f;

    [System.Serializable]
    public class Patch
    {
        [Tooltip("The map whose picture is shown over this one in the area (e.g. Kirkestrand's, where this picture is blurred).")]
        public MinimapData from;
        [Tooltip("World X/Z of the area's south-west corner.")]
        public Vector2 worldMin;
        [Tooltip("World width (X) and depth (Z) of the area, in metres.")]
        public Vector2 worldSize = new Vector2(20f, 20f);
        [Tooltip("Soft edge of the area, in metres.")]
        public float feather = 6f;
    }

    [Tooltip("Areas of this picture where another district's picture is better (where the two districts meet): " +
             "that picture is shown over this one there, with a soft edge. Around this picture, the neighbouring " +
             "districts' maps are always shown underneath by themselves.")]
    public System.Collections.Generic.List<Patch> patches = new System.Collections.Generic.List<Patch>();

    public Rect WorldRect => new Rect(worldMin.x, worldMin.y, worldSize, worldSize);

    /// <summary>A world position as 0..1 on the picture (x = east, y = north).</summary>
    public Vector2 ToUV(Vector3 world) => new Vector2((world.x - worldMin.x) / worldSize, (world.z - worldMin.y) / worldSize);

    public static MinimapData For(string scene) => string.IsNullOrEmpty(scene) ? null : Resources.Load<MinimapData>("UI/Minimap/Maps/" + scene);
}
