using UnityEngine;

/// <summary>What kind of key item it is (the Bag tab's categories).</summary>
public enum KeyItemKind
{
    [Tooltip("Asked for by a quest (e.g. the blacksmith's coal).")] Quest,
    [Tooltip("Found in the world: given to NPCs for information, kept, collected.")] Collectible
}

/// <summary>
/// A KEY ITEM: something the party keeps in the Bag (the in-game menu's BAG tab) that is never used, worn or used in
/// battle - quest items to deliver, things to give to NPCs in exchange for information, collectibles.
/// Key items do not take room in the characters' bags (PartyInventory); they live in KeyItemBag.
/// Make one with Create > SRPG > Key Item and put it in a Resources/KeyItems folder (found by its id).
/// </summary>
[CreateAssetMenu(menuName = "SRPG/Key Item", fileName = "KeyItem")]
public class KeyItemData : ScriptableObject
{
    [Tooltip("The key other things use to find it (pickups, quests, NPC trades). Never change it once used in a save.")]
    public string id;
    public LocalizedText displayName;
    public LocalizedText description;
    [Tooltip("Picture in the Bag and in the pickup banner.")]
    public Sprite icon;
    [Tooltip("Picture shown in Portuguese (empty = the same icon).")]
    public Sprite iconPortuguese;
    public KeyItemKind kind = KeyItemKind.Collectible;
    [Tooltip("Can the party carry more than one?")]
    public bool stackable;

    public string Name => displayName.Current;
    public string Description => description.Current;
    public Sprite Icon => LocalizationManager.CurrentLanguage == GameLanguage.Portuguese && iconPortuguese != null ? iconPortuguese : icon;
}
