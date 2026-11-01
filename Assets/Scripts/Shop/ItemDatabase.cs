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
    public int price;
    [Tooltip("Classes of our game this item is restricted to (empty = any class).")]
    public string[] @class;        // JSON key: "class"

    public int bonusHP;
    public int bonusSP;
    public int bonusAP;
    public int bonusAttack;
    public int bonusMagic;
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
    static DbItem[] _items = new DbItem[0];
    static Dictionary<string, DbItem> _byName = new Dictionary<string, DbItem>();

    public static IReadOnlyList<DbItem> All(TextAsset source) { Load(source); return _items; }

    public static DbItem Find(TextAsset source, string itemName)
    {
        if (string.IsNullOrEmpty(itemName)) return null;
        Load(source);
        _byName.TryGetValue(itemName.Trim().ToLowerInvariant(), out DbItem item);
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
            var file = JsonUtility.FromJson<DbItemFile>(source.text);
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
    }
}
