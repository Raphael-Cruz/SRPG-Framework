using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > Items > Item Editor. Edit the whole item database (Assets/Data/items.srpg.json) without touching the file:
///   - left: search + filters, the list of items;
///   - right: every field of the selected item (name, description, price, classes, slot, bonuses, battle use, icon).
/// Changes are kept in the window and written with Save (also when you pick another item or close the window).
/// A renamed item keeps its icon, and the shops (ShopData) / starting equipment (UnitData) that used the old name follow.
/// Drag a picture onto the icon box: it is copied to Assets/Resources/ItemIcons with the item's name, as a Sprite.
/// New / Duplicate / Delete (asks first). Before the first save of each session the file is copied to
/// Library/ItemDatabaseBackups.
/// </summary>
public class ItemIconsWindow : EditorWindow
{
    const string DatabasePath = "Assets/Data/items.srpg.json";
    const string IconFolder = "Assets/Resources/ItemIcons";

    [System.Serializable] class DbItemFileEditor { public DbItem[] item; }

    List<DbItem> _items;
    int _selected = -1;
    string _selectedOriginalName;      // to detect a rename on save
    bool _dirty, _backedUp;

    string _query = "";
    int _slotFilter;                   // 0 all, 1 equippable, 2 usable, 3+ one slot
    bool _onlyMissing;
    Vector2 _listScroll, _detailScroll;

    static readonly string[] Filters = { "All items", "Equippable", "Usable (battle)", "Weapon", "OffHand", "Accessory", "Head", "Armor" };
    static readonly string[] SlotOptions = { "(not equippable)", "Weapon", "OffHand", "Accessory", "Head", "Armor" };
    static readonly string[] UseOptions = { "(not usable)", "Heal", "RestoreSP", "RestoreAP", "Damage", "Cure" };
    static readonly string[] TargetOptions = { "Self", "Ally", "Enemy" };
    static readonly string[] DamageTypeOptions = { "(wearer's natural type)", "Slashing", "Piercing", "Bludgeoning" };
    static readonly string[] ArmorTypeOptions = { "(not armor / cloth)", "Light", "Medium", "Heavy" };

    [MenuItem("Tools/Items/Item Editor")]
    static void Open() { GetWindow<ItemIconsWindow>("Item Editor"); }

    void OnEnable() { Load(); }
    void OnDisable() { if (_dirty) Save(); }

    // ------------------------------------------------------------------ file

    void Load()
    {
        _items = null; _selected = -1; _dirty = false;
        if (!File.Exists(DatabasePath)) return;
        var file = JsonUtility.FromJson<DbItemFileEditor>(File.ReadAllText(DatabasePath));
        _items = file != null && file.item != null ? new List<DbItem>(file.item) : new List<DbItem>();
    }

    void Save()
    {
        if (_items == null) return;
        if (_selected >= 0 && _selected < _items.Count && _selectedOriginalName != null && _items[_selected].name != _selectedOriginalName)
        {
            UpdateReferences(_selectedOriginalName, _items[_selected].name);
            _selectedOriginalName = _items[_selected].name;
        }
        if (!_backedUp)
        {
            Directory.CreateDirectory("Library/ItemDatabaseBackups");
            File.Copy(DatabasePath, "Library/ItemDatabaseBackups/items.srpg." + System.DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".json", true);
            _backedUp = true;
        }
        File.WriteAllText(DatabasePath, JsonUtility.ToJson(new DbItemFileEditor { item = _items.ToArray() }, true));
        AssetDatabase.ImportAsset(DatabasePath);
        ItemDatabase.Invalidate();
        _dirty = false;
    }

    void Select(int i)
    {
        if (_dirty) Save();
        _selected = i;
        _selectedOriginalName = i >= 0 && i < _items.Count ? _items[i].name : null;
        GUI.FocusControl(null);
    }

    // ------------------------------------------------------------------ GUI

    void OnGUI()
    {
        if (_items == null) { EditorGUILayout.HelpBox("Item database not found at " + DatabasePath, MessageType.Error); return; }

        // toolbar
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        var old = GUI.backgroundColor;
        if (_dirty) GUI.backgroundColor = new Color(1f, 0.85f, 0.4f);
        if (GUILayout.Button(_dirty ? "Save *" : "Save", EditorStyles.toolbarButton, GUILayout.Width(60))) Save();
        GUI.backgroundColor = old;
        if (GUILayout.Button("New item", EditorStyles.toolbarButton, GUILayout.Width(70))) NewItem(null);
        GUI.enabled = _selected >= 0;
        if (GUILayout.Button("Duplicate", EditorStyles.toolbarButton, GUILayout.Width(70))) NewItem(_items[_selected]);
        GUI.enabled = true;
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("Reload", EditorStyles.toolbarButton, GUILayout.Width(60)))
            if (!_dirty || EditorUtility.DisplayDialog("Item Editor", "Discard the changes that are not saved?", "Reload", "Cancel")) Load();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        DrawList();
        DrawDetail();
        EditorGUILayout.EndHorizontal();
    }

    void DrawList()
    {
        EditorGUILayout.BeginVertical(GUILayout.Width(300));
        if (_query == null) _query = "";
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Search", GUILayout.Width(45));
        _query = EditorGUILayout.TextField(_query);
        if (GUILayout.Button("x", GUILayout.Width(20))) { _query = ""; GUI.FocusControl(null); }
        EditorGUILayout.EndHorizontal();
        _slotFilter = EditorGUILayout.Popup(_slotFilter, Filters);
        _onlyMissing = EditorGUILayout.ToggleLeft("Only items without icon", _onlyMissing);

        List<int> shown = Filtered();
        EditorGUILayout.LabelField(shown.Count + (shown.Count >= 300 ? "+" : "") + " of " + _items.Count + " items", EditorStyles.miniLabel);
        _listScroll = EditorGUILayout.BeginScrollView(_listScroll);
        foreach (int i in shown)
        {
            DbItem it = _items[i];
            string tag = !string.IsNullOrEmpty(it.slot) ? "  [" + it.slot + "]" : it.IsUsable ? "  [use]" : "";
            var style = i == _selected ? EditorStyles.boldLabel : EditorStyles.label;
            EditorGUILayout.BeginHorizontal();
            Sprite ic = CurrentIcon(it);
            GUILayout.Label(ic != null ? AssetPreview.GetAssetPreview(ic) : null, GUILayout.Width(18), GUILayout.Height(18));
            if (GUILayout.Button(it.name + tag, style)) Select(i);
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();
    }

    List<int> Filtered()
    {
        var list = new List<int>();
        string q = _query.Trim().ToLowerInvariant();
        for (int i = 0; i < _items.Count; i++)
        {
            DbItem it = _items[i];
            if (it == null) continue;
            if (q.Length > 0 && !(it.name ?? "").ToLowerInvariant().Contains(q)) continue;
            if (_slotFilter == 1 && string.IsNullOrEmpty(it.slot)) continue;
            if (_slotFilter == 2 && !it.IsUsable) continue;
            if (_slotFilter >= 3 && !string.Equals(it.slot, Filters[_slotFilter], System.StringComparison.OrdinalIgnoreCase)) continue;
            if (_onlyMissing && CurrentIcon(it) != null) continue;
            list.Add(i);
            if (list.Count >= 300) break;
        }
        return list;
    }

    void DrawDetail()
    {
        EditorGUILayout.BeginVertical();
        if (_selected < 0 || _selected >= _items.Count) { EditorGUILayout.HelpBox("Pick an item on the left, or press New item.", MessageType.Info); EditorGUILayout.EndVertical(); return; }
        DbItem it = _items[_selected];
        _detailScroll = EditorGUILayout.BeginScrollView(_detailScroll);
        EditorGUI.BeginChangeCheck();

        // icon + identity
        EditorGUILayout.BeginHorizontal();
        Sprite current = CurrentIcon(it);
        Texture2D shown = current != null ? current.texture : null;
        Object dropped = EditorGUILayout.ObjectField(shown, typeof(Texture2D), false, GUILayout.Width(72), GUILayout.Height(72));
        EditorGUILayout.BeginVertical();
        it.name = EditorGUILayout.DelayedTextField("Name", it.name);
        it.price = Mathf.Max(0, EditorGUILayout.IntField("Price", it.price));
        EditorGUILayout.LabelField("Icon", current != null ? IconKey(it) + ".png" : "none (drag a picture on the box)");
        it.icon = EditorGUILayout.TextField(new GUIContent("Icon file name", "Empty = the item name"), it.icon ?? "");
        EditorGUILayout.EndVertical();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.LabelField("Description");
        it.description = EditorGUILayout.TextArea(it.description ?? "", GUILayout.MinHeight(70));

        string classes = it.@class != null ? string.Join(", ", it.@class) : "";
        string newClasses = EditorGUILayout.TextField(new GUIContent("Classes", "Only these classes can use it, separated by commas. Empty = any class."), classes);
        if (newClasses != classes) it.@class = SplitList(newClasses);

        // equipment
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("Equipment", EditorStyles.boldLabel);
        int slotIdx = System.Array.FindIndex(SlotOptions, o => string.Equals(o, it.slot, System.StringComparison.OrdinalIgnoreCase));
        slotIdx = EditorGUILayout.Popup("Slot", Mathf.Max(0, slotIdx), SlotOptions);
        it.slot = slotIdx <= 0 ? "" : SlotOptions[slotIdx];
        EditorGUILayout.LabelField("Weapon (only for the Weapon slot)", EditorStyles.miniBoldLabel);
        EditorGUILayout.BeginHorizontal();
        it.damageMin = Mathf.Max(0, EditorGUILayout.IntField(new GUIContent("Damage min ~ max", "Added to every hit: a value from min to max is drawn each time"), it.damageMin));
        it.damageMax = Mathf.Max(it.damageMin, EditorGUILayout.IntField(it.damageMax, GUILayout.Width(60)));
        EditorGUILayout.EndHorizontal();
        it.hitBonus = EditorGUILayout.IntField(new GUIContent("Hit %", "Hit chance bonus (negative = clumsy)"), it.hitBonus);
        EditorGUILayout.BeginHorizontal();
        it.rangeMin = Mathf.Max(0, EditorGUILayout.IntField(new GUIContent("Reach min ~ max", "Tiles. 0 / 0 = the class's own range. Bows 2~3: cannot hit point-blank."), it.rangeMin));
        it.rangeMax = Mathf.Max(it.rangeMin, EditorGUILayout.IntField(it.rangeMax, GUILayout.Width(60)));
        EditorGUILayout.EndHorizontal();
        it.twoHanded = EditorGUILayout.Toggle(new GUIContent("Two-handed", "No shield (Off Hand) at the same time"), it.twoHanded);
        it.finesse = EditorGUILayout.Toggle(new GUIContent("Finesse", "Daggers, rapiers, bows, crossbows...: attacks with the higher of STR and DEX"), it.finesse);
        EditorGUILayout.BeginHorizontal();
        it.twoHandDamageMin = Mathf.Max(0, EditorGUILayout.IntField(new GUIContent("Free-hand damage", "One-or-two-hands weapons: this range is used when the Off Hand is empty (0 / 0 = none)"), it.twoHandDamageMin));
        it.twoHandDamageMax = Mathf.Max(it.twoHandDamageMin, EditorGUILayout.IntField(it.twoHandDamageMax, GUILayout.Width(60)));
        EditorGUILayout.EndHorizontal();
        int dtIdx = System.Array.FindIndex(DamageTypeOptions, o => string.Equals(o, it.damageType, System.StringComparison.OrdinalIgnoreCase));
        dtIdx = EditorGUILayout.Popup(new GUIContent("Damage type", "Slashing: +30% vs no/light armor, -30% vs heavy. Piercing: ignores 30% DEF. Bludgeoning: +30% vs heavy, -20% hit vs no/light armor."), Mathf.Max(0, dtIdx), DamageTypeOptions);
        it.damageType = dtIdx <= 0 ? "" : DamageTypeOptions[dtIdx];
        EditorGUILayout.LabelField("Armor (only for the Armor slot)", EditorStyles.miniBoldLabel);
        int atIdx = System.Array.FindIndex(ArmorTypeOptions, o => string.Equals(o, it.armorType, System.StringComparison.OrdinalIgnoreCase));
        atIdx = EditorGUILayout.Popup("Armor type", Mathf.Max(0, atIdx), ArmorTypeOptions);
        it.armorType = atIdx <= 0 ? "" : ArmorTypeOptions[atIdx];
        EditorGUILayout.LabelField("Bonuses while equipped", EditorStyles.miniBoldLabel);
        it.bonusHP = EditorGUILayout.IntField("HP", it.bonusHP);
        it.bonusSP = EditorGUILayout.IntField("SP", it.bonusSP);
        it.bonusAP = EditorGUILayout.IntField("AP", it.bonusAP);
        it.bonusAttack = EditorGUILayout.IntField("Attack (STR)", it.bonusAttack);
        it.bonusMagic = EditorGUILayout.IntField("Magic", it.bonusMagic);
        it.bonusDexterity = EditorGUILayout.IntField("Dexterity", it.bonusDexterity);
        it.bonusDefense = EditorGUILayout.IntField("Defense", it.bonusDefense);
        it.bonusResistance = EditorGUILayout.IntField("Resistance", it.bonusResistance);
        it.bonusMovement = EditorGUILayout.IntField("Movement", it.bonusMovement);
        it.bonusInitiative = EditorGUILayout.IntField("Initiative", it.bonusInitiative);
        it.bonusEvasion = EditorGUILayout.IntField("Evasion %", it.bonusEvasion);
        it.bonusCrit = EditorGUILayout.IntField("Crit %", it.bonusCrit);

        // battle use
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("Use (only in battle)", EditorStyles.boldLabel);
        int useIdx = System.Array.FindIndex(UseOptions, o => string.Equals(o, it.useEffect, System.StringComparison.OrdinalIgnoreCase));
        useIdx = EditorGUILayout.Popup("Effect", Mathf.Max(0, useIdx), UseOptions);
        it.useEffect = useIdx <= 0 ? "" : UseOptions[useIdx];
        GUI.enabled = useIdx > 0;
        it.useAmount = EditorGUILayout.IntField("Amount", it.useAmount);
        int tIdx = System.Array.FindIndex(TargetOptions, o => string.Equals(o, it.useTarget, System.StringComparison.OrdinalIgnoreCase));
        tIdx = EditorGUILayout.Popup("Target", Mathf.Max(0, tIdx), TargetOptions);
        it.useTarget = useIdx > 0 ? TargetOptions[tIdx] : "";
        it.useRange = Mathf.Max(0, EditorGUILayout.IntField(new GUIContent("Range (tiles)", "0 = only the user"), it.useRange));
        it.consumable = EditorGUILayout.Toggle(new GUIContent("Used up", "Removed from the inventory when used"), it.consumable);
        it.useVfx = EditorGUILayout.TextField(new GUIContent("Use VFX", "Effect on the target when used: prefab path in a Resources folder (e.g. Effects/HealPotion/HealPotion_Red). Empty = default (Heal -> red healing circle)"), it.useVfx);
        GUI.enabled = true;

        if (EditorGUI.EndChangeCheck()) _dirty = true;

        // delete
        EditorGUILayout.Space(10);
        var old = GUI.backgroundColor; GUI.backgroundColor = new Color(1f, 0.55f, 0.5f);
        if (GUILayout.Button("Delete this item", GUILayout.Height(24)) &&
            EditorUtility.DisplayDialog("Delete item", "Remove '" + it.name + "' from the item database?\n\nShops and characters that use it will show it as not found.", "Delete", "Cancel"))
        {
            _items.RemoveAt(_selected); _selected = -1; _selectedOriginalName = null;
            Save();
            GUIUtility.ExitGUI();
        }
        GUI.backgroundColor = old;

        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();

        if (dropped is Texture2D tex && tex != shown) SetIcon(it, tex);
    }

    static string[] SplitList(string s)
    {
        var parts = new List<string>();
        foreach (string p in s.Split(',')) if (p.Trim().Length > 0) parts.Add(p.Trim());
        return parts.ToArray();
    }

    void NewItem(DbItem copyOf)
    {
        if (_dirty) Save();
        DbItem it = copyOf != null ? JsonUtility.FromJson<DbItem>(JsonUtility.ToJson(copyOf)) : new DbItem { @class = new string[0], useRange = 1, consumable = true };
        string baseName = copyOf != null ? copyOf.name + " (copy)" : "New Item";
        string n = baseName; int k = 2;
        while (_items.Exists(x => x.name == n)) n = baseName + " " + k++;
        it.name = n; it.icon = copyOf != null ? copyOf.icon : "";
        _items.Insert(0, it);
        Save();
        _query = ""; Select(0);
    }

    // ------------------------------------------------------------------ rename

    // a renamed item: it keeps its icon, and shops / starting equipment that used the old name follow
    void UpdateReferences(string oldName, string newName)
    {
        DbItem it = _items[_selected];
        if (string.IsNullOrEmpty(it.icon) && AssetDatabase.LoadAssetAtPath<Sprite>(IconFolder + "/" + oldName + ".png") != null) it.icon = oldName;
        int changed = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:ShopData"))
        {
            var shop = AssetDatabase.LoadAssetAtPath<ShopData>(AssetDatabase.GUIDToAssetPath(guid));
            if (shop == null) continue;
            bool dirty = false;
            foreach (ShopEntry e in shop.entries) if (e != null && e.itemName == oldName) { e.itemName = newName; dirty = true; changed++; }
            if (dirty) EditorUtility.SetDirty(shop);
        }
        foreach (string guid in AssetDatabase.FindAssets("t:UnitData"))
        {
            var unit = AssetDatabase.LoadAssetAtPath<UnitData>(AssetDatabase.GUIDToAssetPath(guid));
            if (unit == null || unit.StartingEquipment == null) continue;
            bool dirty = false;
            for (int k = 0; k < unit.StartingEquipment.Count; k++)
                if (unit.StartingEquipment[k] == oldName) { unit.StartingEquipment[k] = newName; dirty = true; changed++; }
            if (dirty) EditorUtility.SetDirty(unit);
        }
        if (changed > 0) AssetDatabase.SaveAssets();
        Debug.Log("[Item Editor] '" + oldName + "' renamed to '" + newName + "'" + (changed > 0 ? " (" + changed + " shop / starting-equipment entries updated)" : ""));
    }

    // ------------------------------------------------------------------ icon

    static string IconKey(DbItem it) => string.IsNullOrEmpty(it.icon) ? it.name : it.icon;
    static Sprite CurrentIcon(DbItem it) => AssetDatabase.LoadAssetAtPath<Sprite>(IconFolder + "/" + IconKey(it) + ".png");

    void SetIcon(DbItem it, Texture2D tex)
    {
        string src = AssetDatabase.GetAssetPath(tex);
        if (string.IsNullOrEmpty(src)) return;
        string dest = IconFolder + "/" + CleanFileName(it.name) + ".png";
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder(IconFolder)) AssetDatabase.CreateFolder("Assets/Resources", "ItemIcons");
        if (File.Exists(dest) &&
            !EditorUtility.DisplayDialog("Item Editor", "'" + it.name + "' already has an icon (" + dest + "). Replace it with the new picture?", "Replace", "Keep the old one"))
            return;

        if (Path.GetExtension(src).ToLowerInvariant() == ".png") File.Copy(src, dest, true);   // a copy: the original stays
        else
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(src);
            bool wasReadable = ti != null && ti.isReadable;
            if (ti != null && !wasReadable) { ti.isReadable = true; ti.SaveAndReimport(); }
            File.WriteAllBytes(dest, tex.EncodeToPNG());
            if (ti != null && !wasReadable) { ti.isReadable = false; ti.SaveAndReimport(); }
        }
        AssetDatabase.ImportAsset(dest);
        var imp = (TextureImporter)AssetImporter.GetAtPath(dest);
        if (imp != null)
        {
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.SaveAndReimport();
        }
        string key = Path.GetFileNameWithoutExtension(dest);
        it.icon = key == it.name ? "" : key;
        _dirty = true; Save();
        Debug.Log("[Item Editor] '" + it.name + "' -> " + dest);
        Repaint();
    }

    static string CleanFileName(string n)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) n = n.Replace(c, '_');
        return n.Trim();
    }
}
