using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What the blacksmith's forge can do: reforge a piece into its family's next tier (Pig-Iron Longsword -> Carbon Steel
/// Longsword), and fit ONE workshop upgrade on it (Serrated Edge, Lead Counterweight...). The catalog is the asset
/// Resources/Forge/ForgeCatalog - edit costs, materials and upgrades there. Which forge works up to which tier and knows
/// which upgrades is set on its ShopData (Forge section).
///
/// A piece with an upgrade lives in the bags / equipment under the key "&lt;item name&gt;|&lt;upgrade id&gt;"
/// (e.g. "Carbon Steel Longsword|serrated"): ItemDatabase.Find makes the upgraded item from the base one (MakeUpgraded),
/// so saves, bags and equipment keep working with plain names.
/// </summary>
[CreateAssetMenu(fileName = "ForgeCatalog", menuName = "SRPG/Forge/Forge Catalog")]
public class ForgeCatalog : ScriptableObject
{
    [Serializable]
    public class TierStep
    {
        [Tooltip("The tier the piece is reforged INTO.")] public int tier = 2;
        public LocalizedText name = new LocalizedText("Military Standard", "Padrão Militar");
        [Tooltip("Gold for a weapon or a body armor (head / shield pieces pay Small Piece Factor of it).")] public int gold = 120;
        [Tooltip("How many of the new material's item (Material Items list).")] public int materialQty = 2;
        [Tooltip("How many of the axis' fuel / supply (Forge: Coal, Biological: Tanning Oil...).")] public int supplyQty = 1;
    }

    [Serializable]
    public class MaterialItem
    {
        [Tooltip("The material of the tier the piece becomes (the item's 'material', e.g. Carbon Steel).")] public string material;
        [ItemSearch] public string itemName;
    }

    [Serializable]
    public class Ingredient
    {
        [ItemSearch] public string itemName;
        public int qty = 1;
    }

    [Serializable]
    public class WorkshopUpgrade
    {
        [Tooltip("Short key saved in the item's key (lowercase, no spaces).")] public string id;
        public LocalizedText name = new LocalizedText("", "");
        [Tooltip("One line about what it does (the numbers are listed automatically).")]
        public LocalizedText flavor = new LocalizedText("", "");
        [Tooltip("Weapon or Armor.")] public string slot = "Weapon";
        [Tooltip("Weapons: damage types it fits (Slashing, Piercing, Bludgeoning). Empty = any.")] public List<string> damageTypes = new List<string>();
        [Tooltip("Weapons: families it ALSO fits whatever their damage type (e.g. Halberd).")] public List<string> alsoFamilies = new List<string>();
        [Tooltip("Armor: armor types it fits (Light, Medium, Heavy). Empty = any.")] public List<string> armorTypes = new List<string>();
        public int gold = 100;
        public List<Ingredient> ingredients = new List<Ingredient>();

        [Header("What it changes on the piece")]
        public int damageMin;
        public int damageMax;
        public int hitBonus;
        public int bonusCrit;
        public int bonusAttack;
        public int bonusDefense;
        public int bonusResistance;
        public int bonusEvasion;
        public int bonusInitiative;
        public int bonusMovement;
        public int bonusHP;
    }

    [Header("Reforge (tier up)")]
    public List<TierStep> tiers = new List<TierStep>();
    public List<MaterialItem> materialItems = new List<MaterialItem>();
    [ItemSearch] public string forgeSupply = "Coal";
    [ItemSearch] public string alchemicalSupply = "Coal";
    [ItemSearch] public string biologicalSupply = "Tanning Oil";
    [Tooltip("Head and shield pieces pay this part of the gold and materials (rounded up, at least 1).")]
    [Range(0.1f, 1f)] public float smallPieceFactor = 0.5f;

    [Header("Favor of the Forge (the blacksmith's quest reward, formerly his writ)")]
    [ItemSearch] public string writItem = "Favor of the Forge";
    [Tooltip("The writ pays a WEAPON's whole reforge up to this tier.")] public int writMaxTier = 2;

    [Header("Workshop upgrades (one per piece)")]
    public List<WorkshopUpgrade> upgrades = new List<WorkshopUpgrade>();

    // ------------------------------------------------------------------ access

    static ForgeCatalog _inst;
    public static ForgeCatalog Instance { get { if (_inst == null) _inst = Resources.Load<ForgeCatalog>("Forge/ForgeCatalog"); return _inst; } }

    public TierStep Step(int tier) => tiers.Find(t => t != null && t.tier == tier);
    public WorkshopUpgrade Upgrade(string id) => string.IsNullOrEmpty(id) ? null : upgrades.Find(u => u != null && string.Equals(u.id, id, StringComparison.OrdinalIgnoreCase));

    public string MaterialItemFor(string material)
    {
        var m = materialItems.Find(x => x != null && string.Equals(x.material, material, StringComparison.OrdinalIgnoreCase));
        return m != null ? m.itemName : null;
    }

    public string SupplyFor(string axis) => axis == "Biological" ? biologicalSupply : axis == "Alchemical" ? alchemicalSupply : forgeSupply;

    /// <summary>The upgrade can be fitted on this piece (slot and type match).</summary>
    public static bool Fits(WorkshopUpgrade u, DbItem item)
    {
        if (u == null || item == null) return false;
        DbItem b = item.Base;
        if (!string.Equals(b.slot, u.slot, StringComparison.OrdinalIgnoreCase)) return false;
        if (u.slot == "Weapon")
        {
            if (u.alsoFamilies.Exists(f => string.Equals(f, b.family, StringComparison.OrdinalIgnoreCase))) return true;
            return u.damageTypes.Count == 0 || u.damageTypes.Exists(t => string.Equals(t, b.damageType, StringComparison.OrdinalIgnoreCase));
        }
        return u.armorTypes.Count == 0 || u.armorTypes.Exists(t => string.Equals(t, b.armorType, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The item key of a base item with an upgrade ("name|id"; no upgrade = the plain name).</summary>
    public static string KeyOf(DbItem baseItem, string upgradeId) => string.IsNullOrEmpty(upgradeId) ? baseItem.name : baseItem.name + "|" + upgradeId;

    /// <summary>Makes the item "base + upgrade" (called by ItemDatabase.Find for a "name|id" key).</summary>
    public static DbItem MakeUpgraded(DbItem b, string upgradeId)
    {
        ForgeCatalog cat = Instance;
        WorkshopUpgrade u = cat != null ? cat.Upgrade(upgradeId) : null;
        if (u == null) { Debug.LogWarning("[Forge] Unknown workshop upgrade '" + upgradeId + "' (item " + b.name + ")."); return null; }
        DbItem i = JsonUtility.FromJson<DbItem>(JsonUtility.ToJson(b));
        i.baseItem = b; i.upgradeId = u.id;
        i.name = KeyOf(b, u.id);
        if (string.IsNullOrEmpty(i.icon)) i.icon = b.name;
        if (b.damageMax > 0) { i.damageMin = Mathf.Max(0, i.damageMin + u.damageMin); i.damageMax = Mathf.Max(i.damageMin, i.damageMax + u.damageMax); }
        if (b.twoHandDamageMax > 0) { i.twoHandDamageMin = Mathf.Max(0, i.twoHandDamageMin + u.damageMin); i.twoHandDamageMax = Mathf.Max(i.twoHandDamageMin, i.twoHandDamageMax + u.damageMax); }
        i.hitBonus += u.hitBonus; i.bonusCrit += u.bonusCrit; i.bonusAttack += u.bonusAttack;
        i.bonusDefense += u.bonusDefense; i.bonusResistance += u.bonusResistance; i.bonusEvasion += u.bonusEvasion;
        i.bonusInitiative += u.bonusInitiative; i.bonusMovement += u.bonusMovement; i.bonusHP += u.bonusHP;
        string bEN = string.IsNullOrEmpty(b.name) ? "" : b.name, bPT = string.IsNullOrEmpty(b.namePT) ? bEN : b.namePT;
        i.SetShownName(bEN + " (" + u.name.en + ")", bPT + " (" + (string.IsNullOrEmpty(u.name.pt) ? u.name.en : u.name.pt) + ")");
        i.description = (b.description ?? "") + "\n" + u.name.en + ": " + Summary(u, false);
        i.descriptionPT = (string.IsNullOrEmpty(b.descriptionPT) ? b.description : b.descriptionPT) + "\n" + (string.IsNullOrEmpty(u.name.pt) ? u.name.en : u.name.pt) + ": " + Summary(u, true);
        return i;
    }

    /// <summary>"Crit +10%, Hit -5%" - what the upgrade changes.</summary>
    public static string Summary(WorkshopUpgrade u, bool pt)
    {
        var parts = new List<string>();
        void Add(int v, string en, string ptw, string unit = "") { if (v != 0) parts.Add((pt ? ptw : en) + " " + (v > 0 ? "+" : "") + v + unit); }
        if (u.damageMin != 0 || u.damageMax != 0) parts.Add((pt ? "Dano " : "Damage ") + (u.damageMin >= 0 ? "+" : "") + u.damageMin + "~" + (u.damageMax >= 0 ? "+" : "") + u.damageMax);
        Add(u.hitBonus, "Hit", "Acerto", "%"); Add(u.bonusCrit, "Crit", "Crítico", "%"); Add(u.bonusAttack, "Attack", "Ataque");
        Add(u.bonusDefense, "Defense", "Defesa"); Add(u.bonusResistance, "Resistance", "Resistência"); Add(u.bonusEvasion, "Evasion", "Esquiva", "%");
        Add(u.bonusInitiative, "Initiative", "Iniciativa"); Add(u.bonusMovement, "Movement", "Movimento"); Add(u.bonusHP, "HP", "PV");
        return string.Join(", ", parts);
    }
}
