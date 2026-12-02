using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What each party member CARRIES (not what they wear - that is PartyEquipment). Every character has their own bag
/// of <see cref="Capacity"/> slots: an equipment item takes one slot per piece, a usable item (potion...) stacks up to
/// <see cref="MaxStack"/> in one slot. Items are kept by their NAME in the item database (Assets/Data/items.srpg.json).
/// The gold is shared (PlayerWallet); the War Room chest is PartyStorage.
///
/// Who gets what:
///   - a character who picks something up (a battle chest) -> TryAdd(that character); full = the caller asks
///     (War Room chest / discard);
///   - anything without a picker (shop, battle / quest rewards, starting items) -> Give: the main character first,
///     then whoever has room, and if every bag is full, the War Room chest.
/// </summary>
public static class PartyInventory
{
    [Serializable]
    public class Entry
    {
        public string itemName;
        public int quantity;
        [Tooltip("Whose bag (the character's UnitData asset name, e.g. 'Ivar'). Empty = the main character.")]
        public string owner;
    }

    public const int Capacity = 6;
    public const int MaxStack = 9;

    static readonly List<Entry> _items = new List<Entry>();

    /// <summary>Raised whenever any bag changes.</summary>
    public static event Action Changed;

    /// <summary>Every slot of every bag (each entry = one slot).</summary>
    public static IReadOnlyList<Entry> Items => _items;

    /// <summary>The last Give had to put the item in the War Room chest (every bag was full).</summary>
    public static bool LastGiveWentToChest { get; private set; }

    // ------------------------------------------------------------------ owners

    public static string Key(UnitData u) => u != null ? u.name : "";

    /// <summary>The party members who carry bags, the main character first.</summary>
    public static List<UnitData> Carriers()
    {
        return PartyJoin.Members();
    }

    /// <summary>The bag things go to when nobody in particular picks them up.</summary>
    public static string DefaultOwner
    {
        get { var c = Carriers(); return c.Count > 0 ? Key(c[0]) : "Ivar"; }
    }

    static string Norm(string owner) => string.IsNullOrEmpty(owner) ? DefaultOwner : owner;
    static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    // ------------------------------------------------------------------ reading

    /// <summary>The slots of one character's bag.</summary>
    public static List<Entry> ItemsOf(string owner)
    {
        owner = Norm(owner);
        return _items.FindAll(e => Same(e.owner, owner));
    }
    public static List<Entry> ItemsOf(UnitData u) => ItemsOf(Key(u));

    public static int SlotsUsed(string owner) => ItemsOf(owner).Count;

    public static int Count(string owner, string itemName)
    {
        owner = Norm(owner); int n = 0;
        foreach (var e in _items) if (Same(e.owner, owner) && Same(e.itemName, itemName)) n += e.quantity;
        return n;
    }

    /// <summary>How many of this item the whole party carries.</summary>
    public static int Count(string itemName)
    {
        int n = 0;
        foreach (var e in _items) if (Same(e.itemName, itemName)) n += e.quantity;
        return n;
    }

    /// <summary>Usable items stack (MaxStack per slot); equipment takes one slot per piece.</summary>
    public static bool Stackable(string itemName)
    {
        DbItem it = Lookup(itemName);
        return it == null || !PartyEquipment.TryGetSlot(it, out _);
    }

    /// <summary>How many of this item still fit in the bag.</summary>
    public static int RoomFor(string owner, string itemName)
    {
        owner = Norm(owner);
        int free = Capacity - SlotsUsed(owner);
        if (!Stackable(itemName)) return Mathf.Max(0, free);
        int room = Mathf.Max(0, free) * MaxStack;
        foreach (var e in _items) if (Same(e.owner, owner) && Same(e.itemName, itemName)) room += Mathf.Max(0, MaxStack - e.quantity);
        return room;
    }

    public static bool HasRoom(string owner, string itemName, int amount = 1) => RoomFor(owner, itemName) >= amount;

    // ------------------------------------------------------------------ changing

    /// <summary>Puts the items in this character's bag if they ALL fit (nothing is added otherwise).</summary>
    public static bool TryAdd(string owner, string itemName, int amount = 1)
    {
        if (string.IsNullOrEmpty(itemName) || amount <= 0) return false;
        owner = Norm(owner);
        if (!HasRoom(owner, itemName, amount)) return false;
        Put(owner, itemName, amount);
        Changed?.Invoke();
        return true;
    }

    /// <summary>Puts the items in the bag even past its capacity (an equipment swap that frees nothing).</summary>
    public static void ForceAdd(string owner, string itemName, int amount = 1)
    {
        if (string.IsNullOrEmpty(itemName) || amount <= 0) return;
        Put(Norm(owner), itemName, amount);
        Changed?.Invoke();
    }

    static void Put(string owner, string itemName, int amount)
    {
        string name = Lookup(itemName)?.name ?? itemName;
        if (Stackable(name))
        {
            foreach (var e in _items)
            {
                if (amount <= 0) break;
                if (!Same(e.owner, owner) || !Same(e.itemName, name) || e.quantity >= MaxStack) continue;
                int add = Mathf.Min(amount, MaxStack - e.quantity);
                e.quantity += add; amount -= add;
            }
            while (amount > 0)
            {
                int add = Mathf.Min(amount, MaxStack);
                _items.Add(new Entry { itemName = name, quantity = add, owner = owner });
                amount -= add;
            }
        }
        else
            for (int i = 0; i < amount; i++) _items.Add(new Entry { itemName = name, quantity = 1, owner = owner });
    }

    /// <summary>Takes items out of one character's bag (fails, changing nothing, if there are not enough).</summary>
    public static bool Remove(string owner, string itemName, int amount = 1)
    {
        owner = Norm(owner);
        if (amount <= 0 || Count(owner, itemName) < amount) return false;
        for (int i = _items.Count - 1; i >= 0 && amount > 0; i--)       // the last (smallest) stacks first
        {
            Entry e = _items[i];
            if (!Same(e.owner, owner) || !Same(e.itemName, itemName)) continue;
            int take = Mathf.Min(amount, e.quantity);
            e.quantity -= take; amount -= take;
            if (e.quantity <= 0) _items.RemoveAt(i);
        }
        Changed?.Invoke();
        return true;
    }

    /// <summary>Takes items from whoever carries them (the main character first).</summary>
    public static bool Remove(string itemName, int amount = 1)
    {
        if (Count(itemName) < amount) return false;
        foreach (UnitData u in Carriers())
        {
            int have = Count(Key(u), itemName);
            if (have <= 0) continue;
            int take = Mathf.Min(have, amount);
            Remove(Key(u), itemName, take); amount -= take;
            if (amount <= 0) return true;
        }
        // a bag whose owner is not in the party any more
        for (int i = _items.Count - 1; i >= 0 && amount > 0; i--)
            if (Same(_items[i].itemName, itemName)) { int take = Mathf.Min(amount, _items[i].quantity); _items[i].quantity -= take; amount -= take; if (_items[i].quantity <= 0) _items.RemoveAt(i); }
        Changed?.Invoke();
        return true;
    }

    /// <summary>Old name of Give (shop, rewards...): the item goes to whoever has room.</summary>
    public static void Add(string itemName, int amount = 1) => Give(itemName, amount);

    /// <summary>
    /// Delivers items nobody in particular picked up: the preferred character (else the main character) first, then
    /// whoever has room, and what does not fit goes to the War Room chest (LastGiveWentToChest).
    /// Returns the bag that got (the first of) them, or null if everything went to the chest.
    /// </summary>
    public static string Give(string itemName, int amount = 1, string preferred = null)
    {
        LastGiveWentToChest = false;
        if (string.IsNullOrEmpty(itemName) || amount <= 0) return null;
        var order = new List<string>();
        if (!string.IsNullOrEmpty(preferred)) order.Add(preferred);
        foreach (UnitData u in Carriers()) if (!order.Exists(o => Same(o, Key(u)))) order.Add(Key(u));
        if (order.Count == 0) order.Add(DefaultOwner);

        string first = null;
        foreach (string o in order)
        {
            int fit = Mathf.Min(amount, RoomFor(o, itemName));
            if (fit <= 0) continue;
            Put(o, itemName, fit); amount -= fit;
            if (first == null) first = o;
            if (amount <= 0) break;
        }
        if (amount > 0) { PartyStorage.Add(itemName, amount); LastGiveWentToChest = true; }
        Changed?.Invoke();
        return first;
    }

    // ------------------------------------------------------------------ saving

    /// <summary>A copy of every bag (saves, the battle-start snapshot).</summary>
    public static List<Entry> Snapshot()
    {
        var list = new List<Entry>();
        foreach (var e in _items) list.Add(new Entry { itemName = e.itemName, quantity = e.quantity, owner = e.owner });
        return list;
    }

    /// <summary>Replaces every bag (load, quick-resume, retreat). Entries without an owner (saves made before the
    /// bags existed) are handed out like a Give.</summary>
    public static void ReplaceAll(IEnumerable<Entry> entries)
    {
        _items.Clear();
        var loose = new List<Entry>();
        if (entries != null)
            foreach (var e in entries)
            {
                if (e == null || string.IsNullOrEmpty(e.itemName) || e.quantity <= 0) continue;
                if (string.IsNullOrEmpty(e.owner)) loose.Add(e);
                else _items.Add(new Entry { itemName = CurrentName(e.itemName), quantity = e.quantity, owner = e.owner });
            }
        foreach (var e in loose) Give(e.itemName, e.quantity);
        Changed?.Invoke();
    }

    // ------------------------------------------------------------------ item database

    /// <summary>The item's current database name (an old name of a renamed item becomes the new one).</summary>
    public static string CurrentName(string itemName) => Lookup(itemName)?.name ?? itemName;

    static DbItem Lookup(string itemName)
    {
        if (string.IsNullOrEmpty(itemName)) return null;
        TextAsset db = ItemDatabase.Fallback;
        if (db == null) foreach (UnitData u in GameDatabase.Party) if (u != null && u.ItemDatabaseFile != null) { db = u.ItemDatabaseFile; break; }
        return db != null ? ItemDatabase.Find(db, itemName) : null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Init()
    {
        _items.Clear();
        Changed = null;
        LastGiveWentToChest = false;
        ShopUI.OnItemBought -= OnBought;
        ShopUI.OnItemBought += OnBought;          // a purchase goes to the main character's bag (or whoever has room)
    }

    static void OnBought(DbItem item, int price) { if (item != null) Give(item.name, 1); }
}
