using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One item of the item database (Assets/Data/items.srpg.json). The field names are the JSON keys.
/// </summary>
[Serializable]
public class DbItem
{
    public string name;
    public string description;
    [Tooltip("Portuguese name (empty = the English name).")]
    public string namePT;
    [Tooltip("Portuguese description (empty = the English one).")]
    public string descriptionPT;
    [Tooltip("The item's name before it was renamed: saves, shops and scenes that still use it find this item.")]
    public string formerName;
    public int price;

    [Tooltip("Material tier 1-5: 1 Scrap & Survival, 2 Military Standard, 3 Advanced Metallurgy, 4 Alchemy & Steam, 5 Abyssal Relic (0 = none).")]
    public int tier;
    [Tooltip("Material it is made of (e.g. Carbon Steel).")]
    public string material;
    public string materialPT;
    [Tooltip("Manufacturing axis: Forge, Alchemical or Biological.")]
    public string axis;
    [Tooltip("The tier family (e.g. Longsword): the forge reforges an item into the same family's next tier. Empty = cannot be reforged.")]
    public string family;

    // ---- a piece the forge worked on: its key is "<base name>|<upgrade id>" (see ItemDatabase.Find / ForgeCatalog)
    [NonSerialized] public DbItem baseItem;          // the database item it was made from (null = a plain database item)
    [NonSerialized] public string upgradeId;         // the workshop upgrade installed (null = none)
    [NonSerialized] string _shownEN, _shownPT;

    /// <summary>The database item this piece was made from (itself for a plain item).</summary>
    public DbItem Base => baseItem ?? this;

    /// <summary>The name in the current language (the key stays <see cref="name"/>).</summary>
    public string DisplayName
    {
        get
        {
            bool pt = LocalizationManager.CurrentLanguage == GameLanguage.Portuguese;
            if (_shownEN != null) return pt && !string.IsNullOrEmpty(_shownPT) ? _shownPT : _shownEN;
            return pt && !string.IsNullOrEmpty(namePT) ? namePT : name;
        }
    }
    /// <summary>The description in the current language.</summary>
    public string DisplayDescription => LocalizationManager.CurrentLanguage == GameLanguage.Portuguese && !string.IsNullOrEmpty(descriptionPT) ? descriptionPT : description;

    /// <summary>Sets the name shown for a forged piece (its key is not readable).</summary>
    public void SetShownName(string en, string pt) { _shownEN = en; _shownPT = pt; }
    [Tooltip("Classes of our game this item is restricted to (empty = any class).")]
    public string[] @class;        // JSON key: "class"

    [Tooltip("Where it is equipped: Weapon, OffHand, Accessory, Head, Armor (accessories fill 2 slots). Empty = cannot be equipped.")]
    public string slot;
    [Tooltip("Name of the icon sprite in a Resources/ItemIcons folder (empty = the item name).")]
    public string icon;

    [Tooltip("Battle use: Heal, RestoreSP, RestoreAP, Damage, Cure. Empty = not usable. Usable items work only in battle.")]
    public string useEffect;
    [Tooltip("How much (HP healed, SP/AP restored, damage dealt).")]
    public int useAmount;
    [Tooltip("Who it can be used on: Self, Ally, Enemy.")]
    public string useTarget;
    [Tooltip("Range in tiles (0 = only the user).")]
    public int useRange = 1;
    [Tooltip("The item is used up (removed from the inventory) when used.")]
    public bool consumable = true;
    [Tooltip("Effect played on the target when used: a prefab path inside a Resources folder (e.g. Effects/HealPotion/HealPotion_Red). Empty = the default of its effect (Heal -> red healing circle).")]
    public string useVfx;

    /// <summary>True when the item can be used in battle.</summary>
    public bool IsUsable => !string.IsNullOrEmpty(useEffect);

    [Tooltip("Weapon damage added to every hit: a value from Min to Max is drawn each time (0 / 0 = none).")]
    public int damageMin;
    public int damageMax;
    [Tooltip("Weapon reach in tiles: min ~ max (0 / 0 = the class's own range). Bows: 2~3 (cannot shoot point-blank).")]
    public int rangeMin;
    public int rangeMax;
    [Tooltip("Needs both hands: no shield (Off Hand) at the same time.")]
    public bool twoHanded;
    [Tooltip("Finesse / shooting weapon (daggers, rapiers, bows, crossbows...): the wielder attacks with the HIGHER of STR and DEX.")]
    public bool finesse;
    [Tooltip("One or two hands: with the Off Hand empty this damage range is used instead (0 / 0 = none).")]
    public int twoHandDamageMin;
    public int twoHandDamageMax;

    [Tooltip("Weapons: Slashing, Piercing or Bludgeoning (empty = the wearer's natural type).")]
    public string damageType;
    [Tooltip("Armor: Light, Medium or Heavy (empty = not armor).")]
    public string armorType;
    [Tooltip("Hit chance bonus in % while equipped (negative for clumsy weapons).")]
    public int hitBonus;

    public int bonusHP;
    public int bonusSP;
    public int bonusAP;
    public int bonusAttack;
    public int bonusMagic;
    [Tooltip("Staves: HP added to every healing skill of the one who holds it (like a Fire Emblem staff's Might).")]
    public int healPower;
    [Tooltip("Staves: tiles added to the reach of the holder's magic skills (healing included).")]
    public int spellRange;
    public int bonusDexterity;
    public int bonusDefense;
    public int bonusResistance;
    public int bonusMovement;
    public int bonusInitiative;
    public int bonusEvasion;
    public int bonusCrit;
}

[Serializable]
class DbItemFile { public DbItem[] item; }

/// <summary>
/// Reads the item database (the JSON TextAsset) once and finds items by name. The shops keep only the item NAME
/// and look the rest (description, price, bonuses) up here, so changing the JSON changes every shop.
/// </summary>
public static class ItemDatabase
{
    static TextAsset _source;

    /// <summary>Database used when a caller has none of its own (set by the shop / the menu when they start).</summary>
    public static TextAsset Fallback;
    static DbItem[] _items = new DbItem[0];
    static Dictionary<string, DbItem> _byName = new Dictionary<string, DbItem>();

    public static IReadOnlyList<DbItem> All(TextAsset source) { Load(source); return _items; }

    public static DbItem Find(TextAsset source, string itemName)
    {
        if (string.IsNullOrEmpty(itemName)) return null;
        Load(source);
        string key = itemName.Trim().ToLowerInvariant();
        if (_byName.TryGetValue(key, out DbItem item)) return item;
        // a piece the forge worked on: "<base name>|<upgrade id>" - made once from the base item and remembered
        int bar = itemName.IndexOf('|');
        if (bar > 0)
        {
            DbItem b = Find(source, itemName.Substring(0, bar));
            item = b != null ? ForgeCatalog.MakeUpgraded(b, itemName.Substring(bar + 1).Trim()) : null;
            if (item != null) _byName[key] = item;
        }
        return item;
    }

    static void Load(TextAsset source)
    {
        if (source == null) { _source = null; _items = new DbItem[0]; _byName.Clear(); return; }
        if (source == _source) return;   // already read (the editor reloads it when the file changes: see Reload)
        Read(source);
    }

    /// <summary>Forces a new read next time (the editor calls this when the JSON file was changed).</summary>
    public static void Invalidate() { _source = null; }

    static void Read(TextAsset source)
    {
        _source = source;
        _byName.Clear();
        try
        {
            string text = source.text;
#if UNITY_EDITOR
            // in the editor read the file itself: it is always the latest version (e.g. right after the Item Icons window saved it)
            string path = UnityEditor.AssetDatabase.GetAssetPath(source);
            if (!string.IsNullOrEmpty(path) && System.IO.File.Exists(path)) text = System.IO.File.ReadAllText(path);
#endif
            var file = JsonUtility.FromJson<DbItemFile>(text);
            _items = file != null && file.item != null ? file.item : new DbItem[0];
        }
        catch (Exception e)
        {
            Debug.LogError("[ItemDatabase] Could not read " + source.name + ": " + e.Message);
            _items = new DbItem[0];
        }
        foreach (DbItem i in _items)
        {
            if (i == null || string.IsNullOrEmpty(i.name)) continue;
            string key = i.name.Trim().ToLowerInvariant();
            if (!_byName.ContainsKey(key)) _byName.Add(key, i);   // on a repeated name the first one wins
        }
        // renamed items are still found by their old name (saves, scenes, shops made before the rename)
        foreach (DbItem i in _items)
        {
            if (i == null || string.IsNullOrEmpty(i.formerName)) continue;
            string key = i.formerName.Trim().ToLowerInvariant();
            if (!_byName.ContainsKey(key)) _byName.Add(key, i);
        }
    }
}
