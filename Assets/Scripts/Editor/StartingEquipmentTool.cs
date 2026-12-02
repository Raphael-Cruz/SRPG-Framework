using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// One-click balance pass for the start of the game:
///  1. reloads every class's level table from ClassesProgression.json (STR was lowered by 5, now that weapons add damage);
///     classes that are not in the JSON (e.g. Trickster) get STR -5 once (a marker file stops it from happening twice);
///  2. gives every character and enemy its starting equipment (and a class/level to the enemies, that had none).
/// Safe to run again: it sets the same values each time. Old values are written to the Console.
/// </summary>
public static class StartingEquipmentTool
{
    const string ClassFolder = "Assets/Data/Units/Character Class";
    const string JsonPath = "Assets/Data/Units/ClassesProgression.json";
    // Hidden (dot) file: Unity does not import it, git keeps it.
    const string StrMarker = "Assets/Data/Units/.str-minus5-applied";

    struct Setup
    {
        public string asset;          // UnitData path
        public string className;      // null = keep the current class
        public int level;             // 0 = keep the current level
        public string[] items;
        public Setup(string asset, string className, int level, params string[] items)
        { this.asset = asset; this.className = className; this.level = level; this.items = items; }
    }

    static readonly Setup[] Units =
    {
        new Setup("Assets/Data/Units/PlayerCharacters/Ivar.asset",   null, 0, "Pig-Iron Shortsword", "Riveted Wood Shield", "Rawhide Jerkin", "Rawhide Cap"),
        new Setup("Assets/Data/Units/PlayerCharacters/Ingrid.asset", null, 0, "Riveted Wood Shortbow", "Waxed Canvas Gambeson", "Traveler's Cloak"),
        new Setup("Assets/Data/Units/PlayerCharacters/Gunnar.asset", null, 0, "Pig-Iron Dagger", "Waxed Canvas Gambeson", "Waxed Canvas Hood"),
        // Mads: a level-10 ally for the first battles only, so he is strong on purpose.
        new Setup("Assets/Data/Units/PlayerCharacters/Mads.asset",   null, 0, "Woodcutter's Axe", "Pig-Iron Chain Shirt", "Pig-Iron Helm"),
        new Setup("Assets/Data/Units/Enemies/Knight-Mace/Knight_Mace1.asset", "Mercenary", 1, "Pig-Iron Mace", "Pig-Iron Chain Shirt"),
        new Setup("Assets/Data/Units/Enemies/Knight-Mace/Knight_Mace2.asset", "Mercenary", 1, "Pig-Iron Mace", "Pig-Iron Chain Shirt"),
        new Setup("Assets/Data/Units/Enemies/Knight-Mace-Shield/Knight_Mace-n-Shield.asset", "Mercenary", 1, "Pig-Iron Mace", "Pig-Iron Chain Shirt", "Riveted Wood Shield"),
    };

    [MenuItem("Tools/Items/Give Starting Equipment + Balance")]
    public static void Run()
    {
        if (!EditorUtility.DisplayDialog("Starting equipment + balance",
            "Reloads every class's stats from ClassesProgression.json (STR -5), lowers the STR of classes that are not in the JSON once, " +
            "and sets the starting equipment of Ivar, Ingrid, Gunnar, Mads and the Knight enemies (enemies become Mercenary level 1).\n\n" +
            "The old values are written to the Console.", "Apply", "Cancel"))
            return;

        ReloadClasses();
        GiveEquipment();
        AssetDatabase.SaveAssets();
        Debug.Log("[Balance] Done.");
    }

    static void ReloadClasses()
    {
        var inJson = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        var db = JsonUtility.FromJson<ClassProgressionDatabaseJson>(File.ReadAllText(JsonPath));
        if (db?.classes != null) foreach (var c in db.classes) inJson.Add(c.className);

        bool markerExists = File.Exists(StrMarker);
        var notInJson = new List<string>();

        foreach (string guid in AssetDatabase.FindAssets("t:CharacterClassData", new[] { ClassFolder }))
        {
            var cls = AssetDatabase.LoadAssetAtPath<CharacterClassData>(AssetDatabase.GUIDToAssetPath(guid));
            if (cls == null) continue;
            string key = !string.IsNullOrEmpty(cls.ClassName) ? cls.ClassName : cls.name;

            if (inJson.Contains(key))
            {
                cls.LoadProgressionFromJson();          // only replaces the level table
                EditorUtility.SetDirty(cls);
                continue;
            }

            notInJson.Add(key);
            if (markerExists || cls.LevelProgression == null) continue;
            for (int i = 0; i < cls.LevelProgression.Count; i++)
            {
                ClassLevelStats s = cls.LevelProgression[i];
                Debug.Log($"[Balance] {key} level {s.Level}: STR {s.Strength} -> {Mathf.Max(1, s.Strength - 5)} (HP {s.HP}, DEX {s.Dexterity}, DEF {s.Defense})", cls);
                s.Strength = Mathf.Max(1, s.Strength - 5);
                cls.LevelProgression[i] = s;
            }
            EditorUtility.SetDirty(cls);
        }

        if (!markerExists)
            File.WriteAllText(StrMarker, "STR -5 applied to classes not in ClassesProgression.json: " + string.Join(", ", notInJson));
        else if (notInJson.Count > 0)
            Debug.Log("[Balance] STR -5 was already applied before to: " + string.Join(", ", notInJson));
    }

    static void GiveEquipment()
    {
        var itemDb = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/items.srpg.json");
        ItemDatabase.Invalidate();
        foreach (Setup s in Units)
        {
            var unit = AssetDatabase.LoadAssetAtPath<UnitData>(s.asset);
            if (unit == null) { Debug.LogWarning("[Balance] Not found: " + s.asset); continue; }

            string old = unit.StartingEquipment == null ? "" : string.Join(", ", unit.StartingEquipment);
            Debug.Log($"[Balance] {unit.name}: was class {(unit.CharacterClass ? unit.CharacterClass.name : "none")} lvl {unit.Level}, " +
                      $"bonus STR {unit.BonusSTR} DEF {unit.BonusDEF} HP {unit.BonusHP}, equipment [{old}]", unit);

            if (!string.IsNullOrEmpty(s.className))
            {
                var cls = AssetDatabase.LoadAssetAtPath<CharacterClassData>($"{ClassFolder}/{s.className}.asset");
                if (cls != null) unit.CharacterClass = cls;
                else Debug.LogWarning("[Balance] Class not found: " + s.className);
            }
            if (s.level > 0) unit.Level = s.level;

            if (unit.ItemDatabaseFile == null) unit.ItemDatabaseFile = itemDb;   // enemies may never have had it filled
            unit.StartingEquipment = new List<string>(s.items);
            foreach (string item in s.items)
                if (ItemDatabase.Find(unit.ItemDatabaseFile, item) == null)
                    Debug.LogWarning($"[Balance] '{item}' is not in the item database ({unit.name}).", unit);

            EditorUtility.SetDirty(unit);
            Debug.Log($"[Balance] {unit.name}: now class {(unit.CharacterClass ? unit.CharacterClass.name : "none")} lvl {unit.Level}, equipment [{string.Join(", ", s.items)}]", unit);
        }
    }
}
