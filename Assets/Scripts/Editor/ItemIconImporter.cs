using UnityEditor;

/// <summary>Every picture placed in Assets/Resources/ItemIcons is imported as a UI Sprite (needed by ItemIcons.Get).</summary>
public class ItemIconImporter : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.Replace('\\', '/').StartsWith("Assets/Resources/ItemIcons/")) return;
        var ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.alphaIsTransparency = true;
        ti.mipmapEnabled = false;
    }
}
