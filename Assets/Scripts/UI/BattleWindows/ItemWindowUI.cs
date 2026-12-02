using System;
using System.Collections.Generic;
using InGameMenu.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The Item window of the battle: the usable items (icon, name, quantity) and a
// description area (icon, name, description). Same setup as SkillWindowUI; the slot
// prefab needs no script (SlotAutoBind.Fill writes into it).
//
// It lists the USABLE items of the party inventory (PartyInventory): the database items whose "useEffect" is set
// (Item Editor). Choosing one calls the callback given to Open (UnitActionController picks the target and uses it).
public class ItemWindowUI : MonoBehaviour
{
    public static ItemWindowUI Instance { get; private set; }

    [Header("Window")]
    [SerializeField] private GameObject window;
    [SerializeField] private Transform container;
    [SerializeField] private GameObject slotPrefab;

    [Header("Selector (your cursor image)")]
    [Tooltip("The image that marks the selected row. It follows the joystick/keyboard (up/down only) and the mouse hover.")]
    [SerializeField] private Image selector;
    [Tooltip("Optional scroll bar for the list.")]
    [SerializeField] private Scrollbar scrollbar;
    [Tooltip("Opcional: RectTransform vazio que cobre SO a area onde a lista aparece (abaixo do titulo, dentro da moldura). A lista e cortada nessa area. Vazio = usa o retangulo do container.")]
    [SerializeField] private RectTransform listArea;
    [Tooltip("Espaco acima da primeira linha da lista (Padding Top).")]
    [SerializeField] private int listTopPadding = 90;

    [Header("Description (icon, name and text of the selected item)")]
    [SerializeField] private Image descriptionIcon;
    [SerializeField] private TMP_Text descriptionName;
    [SerializeField] private TMP_Text descriptionText;

    private static readonly LocalizedText NoItems = new LocalizedText("No items available.", "Nenhum item disponível.");

    [Tooltip("Picture for items without their own icon.")]
    [SerializeField] private Sprite defaultItemIcon;

    private Unit unit;
    private Action<DbItem> onChosen;
    private ListSelectorNavigator navigator;

    // One entry per row, in the same order as the rows on screen.
    private readonly List<DbItem> rowItems = new List<DbItem>();

    public bool IsOpen => window != null && window.activeSelf;

    public static ItemWindowUI Find()
    {
        if (Instance != null) return Instance;
        return FindObjectOfType<ItemWindowUI>(true);
    }

    private void Awake()
    {
        Instance = this;
        if (window == null) window = gameObject;
        if (window != gameObject) window.SetActive(false);
    }

    public void Open(Unit forUnit, Action<DbItem> chosen)
    {
        Instance = this;
        unit = forUnit;
        onChosen = chosen;

        if (window == null || container == null || slotPrefab == null)
        {
            Debug.LogError("[ItemWindowUI] Assign Window, Container and Slot Prefab in the Inspector.", this);
            return;
        }

        window.SetActive(true);
        SlotAutoBind.ShrinkToFit(descriptionName, true);   // name and description shrink to fit their boxes
        SlotAutoBind.ShrinkToFit(descriptionText, false);
        RaiseAboveFrames(descriptionIcon, descriptionName, descriptionText);
        ClearDescription();
        Populate();
    }

    public void Close()
    {
        if (navigator != null) navigator.End();
        if (window != null) window.SetActive(false);
        unit = null;
    }

    private void Populate()
    {
        SlotAutoBind.ClearContainer(container, slotPrefab, descriptionIcon, descriptionName, descriptionText);
        rowItems.Clear();

        if (navigator == null)
        {
            navigator = GetComponent<ListSelectorNavigator>();
            if (navigator == null) navigator = gameObject.AddComponent<ListSelectorNavigator>();
        }

        navigator.TopPadding = listTopPadding;
        navigator.Begin(selector != null ? selector.rectTransform : null, container, scrollbar,
                        HandleIndexSelected, HandleIndexConfirmed, listArea);

        TextAsset db = unit != null && unit.Data != null && unit.Data.ItemDatabaseFile != null ? unit.Data.ItemDatabaseFile : ItemDatabase.Fallback;
        if (db != null && ItemDatabase.Fallback == null) ItemDatabase.Fallback = db;
        var rows = new List<RectTransform>();

        // the acting character's own bag, one row per kind of item (stacks added up)
        string bag = unit != null ? PartyInventory.Key(unit.Data) : PartyInventory.DefaultOwner;
        var seen = new HashSet<string>();
        foreach (PartyInventory.Entry e in PartyInventory.ItemsOf(bag))
        {
            DbItem item = ItemDatabase.Find(db, e.itemName);
            if (item == null || !item.IsUsable || e.quantity <= 0) continue;   // only items that do something in battle
            if (!seen.Add(item.name)) continue;
            int qty = PartyInventory.Count(bag, item.name);

            GameObject go = Instantiate(slotPrefab, container);
            go.SetActive(true);
            SlotAutoBind.Fill(go.transform, ItemIcons.Get(item, defaultItemIcon), item.name, qty.ToString(), true, false);
            rowItems.Add(item);
            rows.Add((RectTransform)go.transform);
        }

        // Nothing but the real rows may stay visible (no empty sample slot, no template).
        SlotAutoBind.HideEverythingExcept(container, rows, descriptionIcon, descriptionName, descriptionText);

        if (rows.Count == 0 && descriptionText != null)
            descriptionText.text = NoItems.Current;

        navigator.SetItems(rows); // the cursor starts on the first item

        Debug.Log($"[ItemWindowUI] Opened with {rows.Count} item(s).");
    }

    private void HandleIndexSelected(int i)
    {
        if (i >= 0 && i < rowItems.Count) ShowDescription(rowItems[i]);
    }

    private void HandleIndexConfirmed(int i)
    {
        if (i < 0 || i >= rowItems.Count) return;

        DbItem item = rowItems[i];
        ShowDescription(item);
        onChosen?.Invoke(item);
    }

    private void ShowDescription(DbItem item)
    {
        Sprite icon = ItemIcons.Get(item, defaultItemIcon);
        if (descriptionIcon != null)
        {
            descriptionIcon.sprite = icon;
            descriptionIcon.enabled = icon != null;
        }
        if (descriptionName != null) descriptionName.text = item.DisplayName;
        if (descriptionText != null) descriptionText.text = item.DisplayDescription;
    }

    // Makes sure the description parts are drawn ABOVE the window's frames/backgrounds, whatever their
    // order in the hierarchy: each gets its own Canvas that sorts one step above its parent canvas.
    private static void RaiseAboveFrames(params Component[] parts)
    {
        foreach (Component part in parts)
        {
            if (part == null) continue;

            Canvas parent = part.transform.parent != null ? part.transform.parent.GetComponentInParent<Canvas>() : null;
            Canvas own = part.GetComponent<Canvas>();
            if (own == null) own = part.gameObject.AddComponent<Canvas>();

            own.overrideSorting = true;
            own.sortingOrder = (parent != null ? parent.sortingOrder : 0) + 5;
        }
    }

    private void ClearDescription()
    {
        if (descriptionIcon != null) descriptionIcon.enabled = false;
        if (descriptionName != null) descriptionName.text = "";
        if (descriptionText != null) descriptionText.text = "";
    }
}
