using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The party's inventory (all characters share it). Items are kept by their NAME in the item database
/// (Assets/Data/items.srpg.json), with a quantity. Everything bought in a shop lands here automatically.
/// It lives for the whole play session (it is not saved to disk yet).
/// </summary>
public static class PartyInventory
{
    [Serializable]
    public class Entry { public string itemName; public int quantity; }

    static readonly List<Entry> _items = new List<Entry>();

    /// <summary>Raised whenever the contents change.</summary>
    public static event Action Changed;

    public static IReadOnlyList<Entry> Items => _items;

    public static void Add(string itemName, int amount = 1)
    {
        if (string.IsNullOrEmpty(itemName) || amount <= 0) return;
        Entry e = _items.Find(x => string.Equals(x.itemName, itemName, StringComparison.OrdinalIgnoreCase));
        if (e == null) _items.Add(e = new Entry { itemName = itemName, quantity = 0 });
        e.quantity += amount;
        Changed?.Invoke();
    }

    public static bool Remove(string itemName, int amount = 1)
    {
        Entry e = _items.Find(x => string.Equals(x.itemName, itemName, StringComparison.OrdinalIgnoreCase));
        if (e == null || e.quantity < amount) return false;
        e.quantity -= amount;
        if (e.quantity <= 0) _items.Remove(e);
        Changed?.Invoke();
        return true;
    }

    /// <summary>Replaces the whole inventory (quick-resume, battle retreat).</summary>
    public static void ReplaceAll(IEnumerable<Entry> entries)
    {
        _items.Clear();
        if (entries != null)
            foreach (var e in entries)
                if (e != null && !string.IsNullOrEmpty(e.itemName) && e.quantity > 0)
                    _items.Add(new Entry { itemName = e.itemName, quantity = e.quantity });
        Changed?.Invoke();
    }

    public static int Count(string itemName)
    {
        Entry e = _items.Find(x => string.Equals(x.itemName, itemName, StringComparison.OrdinalIgnoreCase));
        return e != null ? e.quantity : 0;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Init()
    {
        _items.Clear();
        Changed = null;
        ShopUI.OnItemBought -= OnBought;
        ShopUI.OnItemBought += OnBought;          // every purchase goes into the party inventory
    }

    static void OnBought(DbItem item, int price) { if (item != null) Add(item.name, 1); }
}
