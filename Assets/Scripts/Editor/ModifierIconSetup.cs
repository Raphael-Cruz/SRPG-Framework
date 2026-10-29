using System;
using UnityEditor;
using UnityEngine;

// SRPG > Setup Modifier Icons
//  1. imports the PNGs of Assets/Art/UI/Icons/ModifierIcons as Sprites,
//  2. creates (or completes) Assets/Resources/GameIconLibrary.asset with the modifier and attribute icons,
//  3. creates (or completes) Assets/Resources/StatusIconLibrary.asset with the status icons.
// Existing entries are never replaced: only the missing ones are filled.
public static class ModifierIconSetup
{
    private const string Folder = "Assets/Art/UI/Icons/ModifierIcons";
    private const string ResourcesFolder = "Assets/Resources";

    [MenuItem("SRPG/Setup Modifier Icons")]
    public static void Run()
    {
        ImportAsSprites();
        AssetDatabase.Refresh();

        if (!AssetDatabase.IsValidFolder(ResourcesFolder))
            AssetDatabase.CreateFolder("Assets", "Resources");

        FillGameLibrary();
        FillStatusLibrary();

        AssetDatabase.SaveAssets();
        Debug.Log("[ModifierIconSetup] Done. Libraries are in Assets/Resources.");
    }

    private static void ImportAsSprites()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) continue;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
        }
    }

    private static Sprite Icon(string name)
    {
        return AssetDatabase.LoadAssetAtPath<Sprite>($"{Folder}/{name}.png");
    }

    private static T LoadOrCreate<T>(string path) where T : ScriptableObject
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null) return asset;

        asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    private static void FillGameLibrary()
    {
        GameIconLibrary lib = LoadOrCreate<GameIconLibrary>($"{ResourcesFolder}/GameIconLibrary.asset");

        foreach (CombatModifierType type in Enum.GetValues(typeof(CombatModifierType)))
        {
            string file = "Mod_" + type;
            Sprite sprite = Icon(file);
            if (sprite == null) continue;

            if (lib.modifiers.Exists(e => e != null && e.type == type && e.icon != null)) continue;
            lib.modifiers.RemoveAll(e => e != null && e.type == type);
            lib.modifiers.Add(new GameIconLibrary.ModifierEntry { type = type, icon = sprite });
        }

        foreach (string attr in new[] { "HP", "STR", "DEX", "DEF", "RES", "MOV", "CRIT", "RANGE", "AP", "SP" })
        {
            Sprite sprite = Icon("Attr_" + attr);
            if (sprite == null) continue;

            if (lib.attributes.Exists(e => e != null && e.attribute == attr && e.icon != null)) continue;
            lib.attributes.RemoveAll(e => e != null && e.attribute == attr);
            lib.attributes.Add(new GameIconLibrary.AttributeEntry { attribute = attr, icon = sprite });
        }

        EditorUtility.SetDirty(lib);
    }

    private static void FillStatusLibrary()
    {
        StatusIconLibrary lib = LoadOrCreate<StatusIconLibrary>($"{ResourcesFolder}/StatusIconLibrary.asset");

        // Status effect -> icon file.
        (StatusEffectType type, string file)[] map =
        {
            (StatusEffectType.Bleed, "Status_Bleed"),
            (StatusEffectType.Burn, "Status_Burn"),
            (StatusEffectType.Poison, "Status_Poisoned"),
            (StatusEffectType.Stun, "Status_Stun"),
            (StatusEffectType.Root, "Status_Paralysis"),
            (StatusEffectType.Taunt, "Status_Taunt"),
            (StatusEffectType.BuffDEF, "Status_DefUp"),
            (StatusEffectType.BuffRES, "Status_BuffRES"),
            (StatusEffectType.BuffDamage, "Mod_Damage"),
            (StatusEffectType.BuffCrit, "Mod_CriticalChance"),
            (StatusEffectType.DefDown, "Status_DefDown"),
            (StatusEffectType.MovDown, "Status_MovDown"),
            (StatusEffectType.AccDown, "Mod_Accuracy"),
        };

        foreach ((StatusEffectType type, string file) in map)
        {
            Sprite sprite = Icon(file);
            if (sprite == null) continue;

            if (lib.icons.Exists(e => e != null && e.type == type && e.icon != null)) continue;
            lib.icons.RemoveAll(e => e != null && e.type == type);
            lib.icons.Add(new StatusIconLibrary.Entry { type = type, icon = sprite });
        }

        EditorUtility.SetDirty(lib);
    }
}
