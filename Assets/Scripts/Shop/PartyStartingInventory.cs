using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The items the party owns when the game starts (put into PartyInventory before the first scene loads).
/// Asset: Resources/Party/StartingInventory - add or change items there (item names as in the item database).
/// A quick-resume replaces the inventory with the saved one, so this only matters for a fresh start.
/// </summary>
[CreateAssetMenu(menuName = "SRPG/Party/Starting Inventory", fileName = "StartingInventory")]
public class PartyStartingInventory : ScriptableObject
{
    [Tooltip("Item name (exactly as in the item database) and how many.")]
    public List<PartyInventory.Entry> items = new List<PartyInventory.Entry>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void GiveStartingItems()
    {
        var asset = Resources.Load<PartyStartingInventory>("Party/StartingInventory");
        if (asset == null) return;
        foreach (var e in asset.items)
            if (e != null && !string.IsNullOrEmpty(e.itemName) && e.quantity > 0) PartyInventory.Give(e.itemName, e.quantity, e.owner);   // owner empty = the main character
    }
}
