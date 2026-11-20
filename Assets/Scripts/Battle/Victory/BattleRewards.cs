using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>An item an enemy may drop when it falls (UnitData > Drops).</summary>
[Serializable]
public class ItemDrop
{
    [ItemSearch] public string itemName;
    [Range(0, 100)] public int chance = 100;
}

/// <summary>
/// What the party takes home from the battle: the battle's gold and items (BattleManager > Rewards), the enemies'
/// drops (rolled when they fall) and anything picked up (Add). Shown on the victory screen, given to the party
/// (PlayerWallet / PartyInventory) when the player continues.
/// </summary>
public static class BattleRewards
{
    public static int Gold { get; private set; }
    static readonly List<string> _items = new List<string>();
    public static IReadOnlyList<string> Items => _items;

    public static void Reset(int gold, IEnumerable<string> items)
    {
        Gold = Mathf.Max(0, gold);
        _items.Clear();
        if (items != null) foreach (string i in items) if (!string.IsNullOrEmpty(i)) _items.Add(i);
    }

    public static void AddGold(int amount) { Gold += Mathf.Max(0, amount); }
    public static void AddItem(string itemName) { if (!string.IsNullOrEmpty(itemName)) _items.Add(itemName); }

    /// <summary>An enemy fell: roll its drops.</summary>
    public static void RollDrops(Unit enemy)
    {
        if (enemy == null || enemy.Data == null || enemy.Data.Drops == null) return;
        foreach (ItemDrop d in enemy.Data.Drops)
            if (d != null && !string.IsNullOrEmpty(d.itemName) && UnityEngine.Random.Range(0, 100) < d.chance)
                _items.Add(d.itemName);
    }

    /// <summary>The player continues: the gold goes to the wallet, the items to the inventory.</summary>
    public static void GiveToParty()
    {
        if (Gold > 0) PlayerWallet.Add(Gold);
        foreach (string i in _items) PartyInventory.Add(i, 1);
        Gold = 0; _items.Clear();
    }
}
