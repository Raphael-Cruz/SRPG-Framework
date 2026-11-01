using System;
using UnityEngine;

/// <summary>
/// The player's money. A stand-in until the real save/economy system exists: everything that needs the money
/// (the shop's CurrentPlayersMoney, buying) reads and writes it here, so that system only has to replace this class
/// (or fill it through Set / Add) and nothing else changes.
/// </summary>
public static class PlayerWallet
{
    public static int Money { get; private set; }
    public static bool Initialized { get; private set; }

    /// <summary>Raised with the new amount whenever the money changes.</summary>
    public static event Action<int> OnChanged;

    /// <summary>Sets the starting money once (does nothing if something already set it).</summary>
    public static void EnsureInitialized(int startingMoney)
    {
        if (Initialized) return;
        Set(startingMoney);
    }

    public static void Set(int amount)
    {
        Money = Mathf.Max(0, amount);
        Initialized = true;
        OnChanged?.Invoke(Money);
    }

    public static void Add(int amount) { Set(Money + amount); }

    public static bool CanAfford(int price) { return Money >= price; }

    /// <summary>Takes the money if there is enough; returns false (and changes nothing) if not.</summary>
    public static bool TrySpend(int price)
    {
        if (price < 0 || Money < price) return false;
        Set(Money - price);
        return true;
    }
}
