using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The blacksmith's work, apart from any window: which pieces the party can bring, what a reforge / a workshop upgrade
/// costs, whether it can be done, and doing it (pays, then swaps the piece's key in the bag or on the character).
/// No randomness: a paid job always works. Costs come from ForgeCatalog and the blacksmith's ShopData (Forge section).
/// </summary>
public static class BlacksmithService
{
    static readonly LocalizedText TNoFamily = new LocalizedText("This piece cannot be reforged.", "Esta peça não pode ser reforjada.");
    static readonly LocalizedText TTopTier = new LocalizedText("This piece is already at the highest tier.", "Esta peça já está no tier mais alto.");
    static readonly LocalizedText TForgeCap = new LocalizedText("This blacksmith does not have the means to work beyond Tier {0}.", "Este ferreiro não tem estrutura para trabalhar além do Tier {0}.");
    static readonly LocalizedText TNoMoney = new LocalizedText("Not enough gold.", "Ouro insuficiente.");
    static readonly LocalizedText TNoMaterials = new LocalizedText("Missing materials.", "Faltam materiais.");
    static readonly LocalizedText TNoFit = new LocalizedText("This upgrade does not fit this piece.", "Esta melhoria não serve nesta peça.");
    static readonly LocalizedText TSame = new LocalizedText("This upgrade is already fitted.", "Esta melhoria já está instalada.");
    static readonly LocalizedText TUnknown = new LocalizedText("This blacksmith does not know this upgrade.", "Este ferreiro não conhece esta melhoria.");

    public static readonly EquipSlot[] Slots = { EquipSlot.Weapon, EquipSlot.OffHand, EquipSlot.Head, EquipSlot.Armor };

    /// <summary>One piece the party has: worn by a character, or in a character's bag.</summary>
    public class Piece
    {
        public UnitData owner;
        public bool worn;
        public EquipSlot slot;
        public string key;
        public DbItem item;
    }

    public class Cost
    {
        public int gold;
        public readonly List<KeyValuePair<string, int>> items = new List<KeyValuePair<string, int>>();
        public bool usesWrit;
        public void Add(string item, int qty)
        {
            if (string.IsNullOrEmpty(item) || qty <= 0) return;
            int i = items.FindIndex(p => p.Key == item);
            if (i >= 0) items[i] = new KeyValuePair<string, int>(item, items[i].Value + qty); else items.Add(new KeyValuePair<string, int>(item, qty));
        }
    }

    static TextAsset Db(ShopData shop) => shop != null && shop.itemDatabase != null ? shop.itemDatabase : ItemDatabase.Fallback;

    // ------------------------------------------------------------------ the pieces

    /// <summary>Every weapon / armor / head / shield of the party: worn first, then in the bags.</summary>
    public static List<Piece> Pieces(ShopData shop)
    {
        var list = new List<Piece>();
        TextAsset db = Db(shop);
        foreach (UnitData u in PartyInventory.Carriers())
        {
            if (u == null) continue;
            foreach (EquipSlot s in Slots)
            {
                DbItem it = PartyEquipment.Get(u, s);
                if (it != null) list.Add(new Piece { owner = u, worn = true, slot = s, key = it.name, item = it });
            }
        }
        foreach (UnitData u in PartyInventory.Carriers())
        {
            if (u == null) continue;
            foreach (PartyInventory.Entry e in PartyInventory.ItemsOf(u))
            {
                DbItem it = ItemDatabase.Find(db, e.itemName);
                if (it == null || !PartyEquipment.TryGetSlot(it, out EquipSlot s) || Array.IndexOf(Slots, s) < 0) continue;
                for (int n = 0; n < Mathf.Max(1, e.quantity); n++)
                    list.Add(new Piece { owner = u, worn = false, slot = s, key = it.name, item = it });
            }
        }
        return list;
    }

    // ------------------------------------------------------------------ having / paying

    public static int Have(string itemName) => PartyInventory.Count(PartyInventory.CurrentName(itemName)) + PartyStorage.Count(PartyInventory.CurrentName(itemName));

    public static bool CanPay(Cost c)
    {
        if (c == null) return false;
        if (!PlayerWallet.CanAfford(c.gold)) return false;
        foreach (var p in c.items) if (Have(p.Key) < p.Value) return false;
        return true;
    }

    static void Pay(Cost c)
    {
        if (c.gold > 0) PlayerWallet.TrySpend(c.gold);
        foreach (var p in c.items)
        {
            string n = PartyInventory.CurrentName(p.Key);
            int left = p.Value;
            int inBags = Mathf.Min(left, PartyInventory.Count(n));
            if (inBags > 0) { PartyInventory.Remove(n, inBags); left -= inBags; }
            if (left > 0) PartyStorage.Remove(n, left);   // the War Room chest pays the rest
        }
    }

    static void Replace(Piece p, string newKey)
    {
        if (p.worn) PartyEquipment.ReplaceWorn(p.owner, p.slot, newKey);
        else
        {
            string bag = PartyInventory.Key(p.owner);
            PartyInventory.Remove(bag, p.key);
            PartyInventory.ForceAdd(bag, newKey);
        }
        p.key = newKey;
        p.item = ItemDatabase.Find(ItemDatabase.Fallback, newKey);
    }

    static int Scaled(int v, Piece p, ShopData shop, bool gold)
    {
        float k = (p.slot == EquipSlot.Head || p.slot == EquipSlot.OffHand) && ForgeCatalog.Instance != null ? ForgeCatalog.Instance.smallPieceFactor : 1f;
        if (gold && shop != null) k *= Mathf.Max(0f, shop.forgePriceModifier);
        return v <= 0 ? 0 : Mathf.Max(1, Mathf.CeilToInt(v * k));
    }

    // ------------------------------------------------------------------ reforge (tier up)

    /// <summary>The family's next-tier item (null = none: no family, or already T5).</summary>
    public static DbItem NextTier(DbItem item, ShopData shop)
    {
        if (item == null) return null;
        DbItem b = item.Base;
        if (string.IsNullOrEmpty(b.family)) return null;
        foreach (DbItem i in ItemDatabase.All(Db(shop)))
            if (i != null && i.tier == b.tier + 1 && string.Equals(i.family, b.family, StringComparison.OrdinalIgnoreCase) && i.slot == b.slot) return i;
        return null;
    }

    /// <summary>The key the piece gets when reforged (its upgrade stays on).</summary>
    public static string ReforgedKey(Piece p, ShopData shop)
    {
        DbItem next = NextTier(p.item, shop);
        return next != null ? ForgeCatalog.KeyOf(next, p.item.upgradeId) : null;
    }

    public static Cost ReforgeCost(Piece p, ShopData shop)
    {
        ForgeCatalog cat = ForgeCatalog.Instance;
        DbItem next = NextTier(p.item, shop);
        if (cat == null || next == null) return null;
        var c = new Cost();
        if (p.slot == EquipSlot.Weapon && next.tier <= cat.writMaxTier && !string.IsNullOrEmpty(cat.writItem) && Have(cat.writItem) > 0)
        {
            c.usesWrit = true; c.Add(cat.writItem, 1);   // the blacksmith keeps his word
            return c;
        }
        ForgeCatalog.TierStep step = cat.Step(next.tier);
        if (step == null) return null;
        c.gold = Scaled(step.gold, p, shop, true);
        c.Add(cat.MaterialItemFor(next.material), Scaled(step.materialQty, p, shop, false));
        c.Add(cat.SupplyFor(next.Base.axis), Scaled(step.supplyQty, p, shop, false));
        return c;
    }

    /// <summary>Why the piece cannot be reforged here (null = it can, if the party can pay).</summary>
    public static string ReforgeBlock(Piece p, ShopData shop)
    {
        if (p == null || p.item == null || string.IsNullOrEmpty(p.item.Base.family)) return TNoFamily.Current;
        DbItem next = NextTier(p.item, shop);
        if (next == null) return TTopTier.Current;
        int cap = shop != null ? shop.forgeMaxTier : 1;
        if (next.tier > cap) return string.Format(TForgeCap.Current, cap);
        if (ForgeCatalog.Instance == null || ReforgeCost(p, shop) == null) return TNoFamily.Current;
        return null;
    }

    public static string PayBlock(Cost c)
    {
        if (c == null) return TNoFamily.Current;
        if (!PlayerWallet.CanAfford(c.gold)) return TNoMoney.Current;
        foreach (var p in c.items) if (Have(p.Key) < p.Value) return TNoMaterials.Current;
        return null;
    }

    public static bool Reforge(Piece p, ShopData shop)
    {
        if (ReforgeBlock(p, shop) != null) return false;
        Cost c = ReforgeCost(p, shop);
        if (!CanPay(c)) return false;
        string key = ReforgedKey(p, shop);
        Pay(c);
        Replace(p, key);
        Debug.Log("[Forge] Reforged into " + key + (c.usesWrit ? " (blacksmith's writ)" : " for " + c.gold + " gold"));
        return true;
    }

    // ------------------------------------------------------------------ workshop upgrades

    /// <summary>The upgrades this blacksmith knows that fit the piece.</summary>
    public static List<ForgeCatalog.WorkshopUpgrade> UpgradesFor(Piece p, ShopData shop)
    {
        var list = new List<ForgeCatalog.WorkshopUpgrade>();
        ForgeCatalog cat = ForgeCatalog.Instance;
        if (cat == null || shop == null || p == null) return list;
        foreach (string id in shop.forgeUpgrades)
        {
            var u = cat.Upgrade(id);
            if (u != null && ForgeCatalog.Fits(u, p.item)) list.Add(u);
        }
        return list;
    }

    public static Cost UpgradeCost(ForgeCatalog.WorkshopUpgrade u, Piece p, ShopData shop)
    {
        var c = new Cost { gold = Scaled(u.gold, p, shop, true) };
        foreach (var i in u.ingredients) if (i != null) c.Add(i.itemName, i.qty);
        return c;
    }

    public static string UpgradeBlock(ForgeCatalog.WorkshopUpgrade u, Piece p, ShopData shop)
    {
        if (u == null || p == null) return TNoFit.Current;
        if (shop == null || !shop.forgeUpgrades.Exists(id => string.Equals(id, u.id, StringComparison.OrdinalIgnoreCase))) return TUnknown.Current;
        if (!ForgeCatalog.Fits(u, p.item)) return TNoFit.Current;
        if (string.Equals(p.item.upgradeId, u.id, StringComparison.OrdinalIgnoreCase)) return TSame.Current;
        return null;
    }

    /// <summary>The piece as it would be with this upgrade (the old upgrade, if any, is replaced).</summary>
    public static string UpgradedKey(ForgeCatalog.WorkshopUpgrade u, Piece p) => ForgeCatalog.KeyOf(p.item.Base, u.id);

    public static bool InstallUpgrade(ForgeCatalog.WorkshopUpgrade u, Piece p, ShopData shop)
    {
        if (UpgradeBlock(u, p, shop) != null) return false;
        Cost c = UpgradeCost(u, p, shop);
        if (!CanPay(c)) return false;
        Pay(c);
        Replace(p, UpgradedKey(u, p));
        Debug.Log("[Forge] Fitted " + u.id + " -> " + p.key);
        return true;
    }
}
