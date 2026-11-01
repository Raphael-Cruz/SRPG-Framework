using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Marks a string field as "an item name of the item database": the Inspector shows a Search button.</summary>
public class ItemSearchAttribute : PropertyAttribute { }

[Serializable]
public class ShopEntry
{
    [Tooltip("The item, by its name in the item database. Use the Search button.")]
    [ItemSearch] public string itemName;
    [Tooltip("Price in this shop. -1 = the price of the item database.")]
    public int priceOverride = -1;
    [Tooltip("How many can be bought. -1 = unlimited.")] public int stock = -1;
    [Tooltip("Optional picture of the item (the database has none).")] public Sprite icon;
}

/// <summary>
/// One shop: its title and what it sells. Make one asset per shop (Create > Shop > Shop Data), then in
/// "Entries" press Search on each line to pick the item from the item database. Open it with
/// ShopUI.Open(shopData) (or a ShopOpener component).
/// </summary>
[CreateAssetMenu(fileName = "New Shop", menuName = "Shop/Shop Data")]
public class ShopData : ScriptableObject
{
    public LocalizedText title = new LocalizedText("Shop", "Loja");

    [Tooltip("The item database (Assets/Data/items.srpg.json). Filled in automatically.")]
    public TextAsset itemDatabase;

    [Tooltip("Picture shown for entries that have no Icon of their own (the item database has no pictures).")]
    public Sprite defaultIcon;

    public List<ShopEntry> entries = new List<ShopEntry>();

#if UNITY_EDITOR
    const string DefaultDatabase = "Assets/Data/items.srpg.json";

    void Reset() { FillDatabase(); }
    void OnValidate() { FillDatabase(); }

    void FillDatabase()
    {
        if (itemDatabase == null) itemDatabase = UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>(DefaultDatabase);
    }
#endif
}
