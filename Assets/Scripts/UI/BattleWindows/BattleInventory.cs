using System;
using System.Collections.Generic;
using InGameMenu.Data;
using UnityEngine;

// The items the party can use during a battle (what the Item window lists).
// Put one in the battle scene and fill the list. It is a stand-in for the real
// inventory: when the party inventory exists, make this read from it.
public class BattleInventory : MonoBehaviour
{
    public static BattleInventory Instance { get; private set; }

    [Tooltip("Items available in battle, with their quantity.")]
    public List<InventoryStack> items = new List<InventoryStack>();

    // Raised when an item is spent.
    public event Action<ItemData> OnItemConsumed;

    private void Awake()
    {
        Instance = this;
    }

    public static BattleInventory Find()
    {
        if (Instance != null) return Instance;
        return FindObjectOfType<BattleInventory>(true);
    }

    // Consumables with quantity > 0 (the only ones usable in battle).
    public List<InventoryStack> GetUsableItems()
    {
        var result = new List<InventoryStack>();
        foreach (InventoryStack stack in items)
        {
            if (stack != null && stack.item != null && stack.quantity > 0 &&
                stack.item.category == ItemCategory.Consumable)
                result.Add(stack);
        }
        return result;
    }

    public bool Consume(ItemData item, int amount = 1)
    {
        foreach (InventoryStack stack in items)
        {
            if (stack != null && stack.item == item && stack.quantity >= amount)
            {
                stack.quantity -= amount;
                OnItemConsumed?.Invoke(item);
                return true;
            }
        }
        return false;
    }
}
