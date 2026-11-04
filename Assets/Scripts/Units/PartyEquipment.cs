using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Where an item is worn. The item database's "slot" field holds one of these names.</summary>
public enum EquipSlot { Weapon, OffHand, Accessory, Head, Armor, Gloves, Boots }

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
        return item != null && !string.IsNullOrEmpty(item.slot) && Enum.TryParse(item.slot, true, out slot);
    }

    public static DbItem Get(UnitData unit, EquipSlot slot)
    {
        if (unit == null) return null;
        return Of(unit).TryGetValue(slot, out string n) ? ItemDatabase.Find(Db(unit), n) : null;
    }

    /// <summary>Wears an item that is in the party inventory. The item that was in that slot goes back to the inventory.</summary>
    public static bool Equip(UnitData unit, string itemName)
    {
        if (unit == null) return false;
        DbItem item = ItemDatabase.Find(Db(unit), itemName);
        if (!TryGetSlot(item, out EquipSlot slot)) return false;
        if (!PartyInventory.Remove(item.name)) return false;
        var worn = Of(unit);
        if (worn.TryGetValue(slot, out string old)) PartyInventory.Add(old);
        worn[slot] = item.name;
        Changed?.Invoke(unit);
        return true;
    }

    /// <summary>Takes the item off (it goes back to the party inventory).</summary>
    public static bool Unequip(UnitData unit, EquipSlot slot)
    {
        if (unit == null) return false;
        var worn = Of(unit);
        if (!worn.TryGetValue(slot, out string old)) return false;
        worn.Remove(slot);
        PartyInventory.Add(old);
        Changed?.Invoke(unit);
        return true;
    }

    /// <summary>Sum of one bonus over everything the character wears (e.g. i => i.bonusDefense).</summary>
    public static int Bonus(UnitData unit, Func<DbItem, int> pick)
    {
        if (unit == null || Db(unit) == null) return 0;
        int sum = 0;
        foreach (string n in Of(unit).Values)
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
                if (TryGetSlot(it, out EquipSlot s)) worn[s] = it.name;
                else if (!string.IsNullOrEmpty(n)) Debug.LogWarning("[Equipment] '" + n + "' (starting equipment of " + unit.name + ") is not an equippable item of the database.", unit);
            }
        return worn;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _worn.Clear(); Changed = null; }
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
