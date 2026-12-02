using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The party's chest in the War Room: items kept at the base instead of being carried. Moving an item between the
/// party's inventory (PartyInventory, what they carry) and the chest is done in the chest window (StorageChestUI).
/// Items are kept by their name in the item database, with a quantity. Saved with the game (SaveSystem).
/// </summary>
public static class PartyStorage
{
    static readonly List<PartyInventory.Entry> _items = new List<PartyInventory.Entry>();

    public static event Action Changed;

    public static IReadOnlyList<PartyInventory.Entry> Items => _items;

    public static int Count(string itemName)
    {
        var e = _items.Find(x => string.Equals(x.itemName, itemName, StringComparison.OrdinalIgnoreCase));
        return e != null ? e.quantity : 0;
    }

    public static void Add(string itemName, int amount = 1)
    {
        if (string.IsNullOrEmpty(itemName) || amount <= 0) return;
        var e = _items.Find(x => string.Equals(x.itemName, itemName, StringComparison.OrdinalIgnoreCase));
        if (e == null) _items.Add(e = new PartyInventory.Entry { itemName = itemName, quantity = 0 });
        e.quantity += amount;
        Changed?.Invoke();
    }

    public static bool Remove(string itemName, int amount = 1)
    {
        var e = _items.Find(x => string.Equals(x.itemName, itemName, StringComparison.OrdinalIgnoreCase));
        if (e == null || e.quantity < amount) return false;
        e.quantity -= amount;
        if (e.quantity <= 0) _items.Remove(e);
        Changed?.Invoke();
        return true;
    }

    /// <summary>A character's bag -> chest. Returns how many were moved.</summary>
    public static int Deposit(string owner, string itemName, int amount)
    {
        amount = Mathf.Min(amount, PartyInventory.Count(owner, itemName));
        if (amount <= 0 || !PartyInventory.Remove(owner, itemName, amount)) return 0;
        Add(itemName, amount);
        return amount;
    }

    /// <summary>Chest -> a character's bag (as many as fit). Returns how many were moved.</summary>
    public static int Withdraw(string owner, string itemName, int amount)
    {
        amount = Mathf.Min(amount, Count(itemName), PartyInventory.RoomFor(owner, itemName));
        if (amount <= 0 || !Remove(itemName, amount)) return 0;
        PartyInventory.TryAdd(owner, itemName, amount);
        return amount;
    }

    /// <summary>A saved game's chest.</summary>
    public static void ReplaceAll(IEnumerable<PartyInventory.Entry> entries)
    {
        _items.Clear();
        if (entries != null)
            foreach (var e in entries)
                if (e != null && !string.IsNullOrEmpty(e.itemName) && e.quantity > 0)
                    _items.Add(new PartyInventory.Entry { itemName = PartyInventory.CurrentName(e.itemName), quantity = e.quantity });
        Changed?.Invoke();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _items.Clear(); Changed = null; }
}
