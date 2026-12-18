using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools/SRPG/UI/Slice Terrain Icons: cuts Resources/UI/TerrainIcons/Terrain Icon Sprite Sheet into 32 sprites named
/// after TerrainKind (Plains ... Snag, and the compass = Unknown). The terrain info panel itself is not touched.
/// </summary>
public static class TerrainBannerBuilder
{
    const string SheetAsset = "Assets/Resources/UI/TerrainIcons/Terrain Icon Sprite Sheet.png";

    // name, x, y (from the bottom), size - measured on the sheet (1672 x 941)
    static readonly (string name, int x, int y, int s)[] Cells =
    {
        ("Plains", 16, 716, 206), ("Road", 218, 714, 209), ("Forest", 423, 714, 209), ("DenseForest", 628, 714, 209),
        ("Mountain", 835, 713, 208), ("Hill", 1039, 714, 209), ("Desert", 1245, 713, 208), ("Sand", 1450, 716, 205),
        ("River", 16, 504, 206), ("ShallowWater", 221, 504, 203), ("DeepWater", 423, 502, 209), ("Swamp", 628, 502, 209),
        ("Bridge", 834, 502, 209), ("Fort", 1040, 502, 208), ("Castle", 1247, 504, 203), ("Throne", 1449, 502, 207),
        ("Village", 16, 293, 206), ("Ruins", 221, 294, 203), ("Pillar", 423, 292, 209), ("Cliff", 628, 292, 209),
        ("Lava", 834, 291, 209), ("Snow", 1041, 292, 207), ("Ice", 1244, 290, 209), ("Indoor", 1449, 291, 208),
        ("Stairs", 14, 75, 208), ("Wall", 220, 76, 207), ("Door", 423, 75, 209), ("HealingTile", 628, 75, 209),
        ("Ballista", 835, 75, 208), ("BreakableWall", 1039, 75, 209), ("Snag", 1244, 74, 209), ("Unknown", 1448, 74, 210),
    };


    // ====================================================================== 1. slice

    [MenuItem("Tools/SRPG/UI/Slice Terrain Icons")]
    public static void SliceIcons()
    {
        var imp = (TextureImporter)AssetImporter.GetAtPath(SheetAsset);
        if (imp == null) { Debug.LogError("[TerrainBanner] Sheet not found: " + SheetAsset); return; }
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Multiple;
        imp.alphaIsTransparency = true;
        imp.mipmapEnabled = false;
        imp.maxTextureSize = 2048;
        imp.textureCompression = TextureImporterCompression.CompressedHQ;
        var metas = new SpriteMetaData[Cells.Length];
        for (int i = 0; i < Cells.Length; i++)
        {
            var c = Cells[i];
            metas[i] = new SpriteMetaData { name = c.name, rect = new Rect(c.x, c.y, c.s, c.s), alignment = (int)SpriteAlignment.Center, pivot = new Vector2(0.5f, 0.5f) };
        }
#pragma warning disable 618
        imp.spritesheet = metas;
#pragma warning restore 618
        imp.SaveAndReimport();
        Debug.Log("[TerrainBanner] " + Cells.Length + " terrain icons sliced.");
    }
}
