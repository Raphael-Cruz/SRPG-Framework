using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Where an item is worn. The item database's "slot" field holds one of these names.</summary>
/// Items with slot "Accessory" go in Accessory or Accessory2 (the free one first).
public enum EquipSlot { Weapon, OffHand, Accessory, Head, Armor, Accessory2 }

/// <summary>
/// What every playable character is wearing. A character starts with the items listed in its UnitData
/// ("Starting Equipment"); equipping takes the item out of the party inventory and puts the old one back.
/// The bonuses of the worn items (bonusDefense, bonusAttack...) are added to the character's stats by UnitData,
/// so they count in the menu AND in battle. Lives for the play session (not saved to disk yet).
/// </summary>
public static class PartyEquipment
{
    static readonly Dictionary<UnitData, Dictionary<EquipSlot, string>> _worn = new Dictionary<UnitData, Dictionary<EquipSlot, string>>();

    /// <summary>Raised when a character's equipment changes.</summary>
    public static event Action<UnitData> Changed;

    public static bool TryGetSlot(DbItem item, out EquipSlot slot)
    {
        slot = EquipSlot.Weapon;
        return item != null && !string.IsNullOrEmpty(item.slot) && Enum.TryParse(item.slot, true, out slot) && slot != EquipSlot.Accessory2;
    }

    public static DbItem Get(UnitData unit, EquipSlot slot)
    {
        if (unit == null) return null;
        return View(unit).TryGetValue(slot, out string n) ? ItemDatabase.Find(Db(unit), n) : null;
    }

    // ---- preview ("what if"): stats are computed as if the change was made, nothing really moves

    static UnitData _previewUnit;
    static Dictionary<EquipSlot, string> _previewWorn;

    /// <summary>While a preview is on, the character's stats are read as if this item was worn.</summary>
    public static void PreviewEquip(UnitData unit, string itemName)
    {
        EndPreview();
        DbItem item = unit != null ? ItemDatabase.Find(Db(unit), itemName) : null;
        if (!TryGetSlot(item, out _)) return;
        var copy = new Dictionary<EquipSlot, string>(Of(unit));
        Put(unit, copy, item);
        _previewUnit = unit; _previewWorn = copy;
    }

    /// <summary>While a preview is on, the character's stats are read as if this slot was empty.</summary>
    public static void PreviewUnequip(UnitData unit, EquipSlot slot)
    {
        EndPreview();
        if (unit == null) return;
        var copy = new Dictionary<EquipSlot, string>(Of(unit));
        copy.Remove(slot);
        _previewUnit = unit; _previewWorn = copy;
    }

    public static void EndPreview() { _previewUnit = null; _previewWorn = null; }

    // ---- save

    [Serializable] public class SavedSlot { public string unit; public string slot; public string item; }

    /// <summary>Everything worn, for a saved game (characters never touched keep their starting equipment).</summary>
    public static List<SavedSlot> Export()
    {
        var list = new List<SavedSlot>();
        foreach (var kv in _worn)
        {
            if (kv.Key == null) continue;
            list.Add(new SavedSlot { unit = kv.Key.name, slot = "", item = "" });   // marks "this character was set up"
            foreach (var s in kv.Value) list.Add(new SavedSlot { unit = kv.Key.name, slot = s.Key.ToString(), item = s.Value });
        }
        return list;
    }

    /// <summary>A saved game's equipment (find = the character by asset name).</summary>
    public static void Import(List<SavedSlot> saved, Func<string, UnitData> find)
    {
        _worn.Clear(); EndPreview();
        if (saved == null) return;
        foreach (var s in saved)
        {
            UnitData u = find(s.unit);
            if (u == null) continue;
            if (!_worn.TryGetValue(u, out var worn)) _worn[u] = worn = new Dictionary<EquipSlot, string>();
            if (!string.IsNullOrEmpty(s.slot) && Enum.TryParse(s.slot, out EquipSlot slot)) worn[slot] = ItemDatabase.Find(Db(u), s.item)?.name ?? s.item;
        }
        foreach (var u in _worn.Keys) Changed?.Invoke(u);
    }

    /// <summary>What the item would take off if equipped now (the item already in its slot, or the shield / two-handed weapon).</summary>
    public static List<DbItem> WouldRemove(UnitData unit, string itemName)
    {
        var list = new List<DbItem>();
        DbItem item = unit != null ? ItemDatabase.Find(Db(unit), itemName) : null;
        if (!TryGetSlot(item, out _)) return list;
        var copy = new Dictionary<EquipSlot, string>(Of(unit));
        foreach (string n in Put(unit, copy, item)) { DbItem d = ItemDatabase.Find(Db(unit), n); if (d != null) list.Add(d); }
        return list;
    }

    // puts the item in its slot of 'worn'; returns the names of the items that come off
    static List<string> Put(UnitData unit, Dictionary<EquipSlot, string> worn, DbItem item)
    {
        var off = new List<string>();
        TryGetSlot(item, out EquipSlot slot);
        // two accessory slots: the item goes in the free one (if both are taken it replaces the first)
        if (slot == EquipSlot.Accessory && worn.ContainsKey(EquipSlot.Accessory) && !worn.ContainsKey(EquipSlot.Accessory2))
            slot = EquipSlot.Accessory2;
        if (worn.TryGetValue(slot, out string old)) off.Add(old);
        worn[slot] = item.name;
        // a two-handed weapon and a shield do not go together
        if (slot == EquipSlot.Weapon && item.twoHanded && worn.TryGetValue(EquipSlot.OffHand, out string shield))
        { worn.Remove(EquipSlot.OffHand); off.Add(shield); }
        if (slot == EquipSlot.OffHand && worn.TryGetValue(EquipSlot.Weapon, out string weapon))
        {
            DbItem w = ItemDatabase.Find(Db(unit), weapon);
            if (w != null && w.twoHanded) { worn.Remove(EquipSlot.Weapon); off.Add(weapon); }
        }
        return off;
    }

    static Dictionary<EquipSlot, string> View(UnitData unit) => unit == _previewUnit && _previewWorn != null ? _previewWorn : Of(unit);

    /// <summary>The character's class allows this piece (weapon families, shields). Other slots: always.</summary>
    public static bool CanEquip(UnitData unit, DbItem item)
    {
        if (unit == null || item == null || !TryGetSlot(item, out EquipSlot slot)) return false;
        CharacterClassData cls = unit.CharacterClass;
        if (cls == null) return true;
        if (slot == EquipSlot.OffHand) return cls.canUseShields;
        if (slot != EquipSlot.Weapon || cls.weaponFamilies == null || cls.weaponFamilies.Count == 0) return true;
        DbItem b = item.Base;
        string fam = !string.IsNullOrEmpty(b.family) ? b.family : b.name;
        return cls.weaponFamilies.Exists(f => !string.IsNullOrEmpty(f) && (string.Equals(f, fam, StringComparison.OrdinalIgnoreCase) || string.Equals(f, b.name, StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>Wears an item from the character's own bag. The item that was in that slot goes back to the bag.</summary>
    public static bool Equip(UnitData unit, string itemName)
    {
        if (unit == null) return false;
        DbItem item = ItemDatabase.Find(Db(unit), itemName);
        if (!TryGetSlot(item, out EquipSlot slot)) return false;
        if (!CanEquip(unit, item)) return false;                            // not for this class
        EndPreview();
        string bag = PartyInventory.Key(unit);
        if (!PartyInventory.Remove(bag, item.name)) return false;
        foreach (string off in Put(unit, Of(unit), item)) PartyInventory.ForceAdd(bag, off);   // what comes off goes back to their bag
        Changed?.Invoke(unit);
        return true;
    }

    /// <summary>Swaps the item worn in a slot for another key (the forge reforged / upgraded it). No bag is touched.</summary>
    public static void ReplaceWorn(UnitData unit, EquipSlot slot, string newItem)
    {
        if (unit == null || string.IsNullOrEmpty(newItem)) return;
        EndPreview();
        Of(unit)[slot] = newItem;
        Changed?.Invoke(unit);
    }

    /// <summary>Takes the item off (it goes back to the character's bag; false if the bag is full).</summary>
    public static bool Unequip(UnitData unit, EquipSlot slot)
    {
        if (unit == null) return false;
        EndPreview();
        var worn = Of(unit);
        if (!worn.TryGetValue(slot, out string old)) return false;
        if (!PartyInventory.HasRoom(PartyInventory.Key(unit), old)) return false;   // their bag is full
        worn.Remove(slot);
        PartyInventory.TryAdd(PartyInventory.Key(unit), old);
        Changed?.Invoke(unit);
        return true;
    }

    /// <summary>Sum of one bonus over everything the character wears (e.g. i => i.bonusDefense).</summary>
    public static int Bonus(UnitData unit, Func<DbItem, int> pick)
    {
        if (unit == null || Db(unit) == null) return 0;
        int sum = 0;
        foreach (string n in View(unit).Values)
        {
            DbItem it = ItemDatabase.Find(Db(unit), n);
            if (it != null) sum += pick(it);
        }
        return sum;
    }

    static TextAsset Db(UnitData unit) => unit.ItemDatabaseFile != null ? unit.ItemDatabaseFile : ItemDatabase.Fallback;

    static Dictionary<EquipSlot, string> Of(UnitData unit)
    {
        if (_worn.TryGetValue(unit, out var worn)) return worn;
        worn = new Dictionary<EquipSlot, string>();
        _worn[unit] = worn;
        if (unit.StartingEquipment != null)
            foreach (string n in unit.StartingEquipment)
            {
                DbItem it = ItemDatabase.Find(Db(unit), n);
                if (TryGetSlot(it, out EquipSlot s))
                {
                    if (s == EquipSlot.Accessory && worn.ContainsKey(EquipSlot.Accessory)) s = EquipSlot.Accessory2;
                    worn[s] = it.name;
                }
                else if (!string.IsNullOrEmpty(n)) Debug.LogWarning("[Equipment] '" + n + "' (starting equipment of " + unit.name + ") is not an equippable item of the database.", unit);
            }
        return worn;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _worn.Clear(); Changed = null; EndPreview(); }
}

/// <summary>Icons of database items: a sprite named like the item's "icon" field (or its name) in a Resources/ItemIcons folder.</summary>
public static class ItemIcons
{
    static readonly Dictionary<string, Sprite> _cache = new Dictionary<string, Sprite>();

    public static Sprite Get(DbItem item, Sprite fallback = null)
    {
        if (item == null) return null;
        string key = string.IsNullOrEmpty(item.icon) ? item.name : item.icon;
        if (!_cache.TryGetValue(key, out Sprite s)) { s = Resources.Load<Sprite>("ItemIcons/" + key); _cache[key] = s; }
        return s != null ? s : fallback;
    }
}
