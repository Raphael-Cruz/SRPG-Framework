using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The party's Bag of KEY ITEMS (see KeyItemData): quest items and collectibles that are never used or equipped.
/// Separate from the characters' bags (PartyInventory) - no capacity, nothing here can be used, sold or worn.
/// Quests / NPCs read Has / Count and take things with Remove; pickups call Add. Saved by SaveSystem.
/// The definitions are the KeyItemData assets in Resources/KeyItems, found by id.
/// </summary>
public static class KeyItemBag
{
    [Serializable]
    public class Entry
    {
        public string id;
        public int quantity = 1;
    }

    static readonly List<Entry> _items = new List<Entry>();
    static Dictionary<string, KeyItemData> _catalog;

    /// <summary>Raised whenever the Bag changes (the BAG tab refreshes).</summary>
    public static event Action Changed;

    /// <summary>Everything in the Bag, in the order it was found.</summary>
    public static IReadOnlyList<Entry> Items => _items;

    // ------------------------------------------------------------------ definitions

    /// <summary>The key item with this id (Resources/KeyItems), or null.</summary>
    public static KeyItemData Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        if (_catalog == null)
        {
            _catalog = new Dictionary<string, KeyItemData>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyItemData k in Resources.LoadAll<KeyItemData>("KeyItems"))
                if (k != null && !string.IsNullOrEmpty(k.id) && !_catalog.ContainsKey(k.id)) _catalog.Add(k.id, k);
        }
        _catalog.TryGetValue(id, out KeyItemData d);
        return d;
    }

    // ------------------------------------------------------------------ reading

    public static int Count(string id)
    {
        foreach (var e in _items) if (Same(e.id, id)) return e.quantity;
        return 0;
    }

    public static bool Has(string id, int amount = 1) => Count(id) >= amount;

    // ------------------------------------------------------------------ changing

    /// <summary>Puts a key item in the Bag (a non-stackable one already there is not added again). True if added.</summary>
    public static bool Add(string id, int amount = 1)
    {
        if (string.IsNullOrEmpty(id) || amount <= 0) return false;
        KeyItemData d = Find(id);
        Entry e = _items.Find(x => Same(x.id, id));
        if (e != null)
        {
            if (d != null && !d.stackable) return false;
            e.quantity += amount;
        }
        else _items.Add(new Entry { id = d != null ? d.id : id, quantity = d != null && !d.stackable ? 1 : amount });
        Changed?.Invoke();
        return true;
    }

    /// <summary>Takes a key item out (delivered to a quest / given to an NPC). False, changing nothing, if not enough.</summary>
    public static bool Remove(string id, int amount = 1)
    {
        Entry e = _items.Find(x => Same(x.id, id));
        if (e == null || amount <= 0 || e.quantity < amount) return false;
        e.quantity -= amount;
        if (e.quantity <= 0) _items.Remove(e);
        Changed?.Invoke();
        return true;
    }

    // ------------------------------------------------------------------ saving

    public static List<Entry> Snapshot()
    {
        var list = new List<Entry>();
        foreach (var e in _items) list.Add(new Entry { id = e.id, quantity = e.quantity });
        return list;
    }

    public static void ReplaceAll(IEnumerable<Entry> entries)
    {
        _items.Clear();
        if (entries != null)
            foreach (var e in entries)
                if (e != null && !string.IsNullOrEmpty(e.id) && e.quantity > 0) _items.Add(new Entry { id = e.id, quantity = e.quantity });
        Changed?.Invoke();
    }

    static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Init() { _items.Clear(); _catalog = null; Changed = null; }
}
