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
// Choosing an item raises OnItemChosen. Items have no battle effect data yet (heal
// amount, buff...), so nothing is consumed until something handles that event.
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

    // (user, item). Hook your item effects here.
    public static event Action<Unit, ItemData> OnItemChosen;

    private Unit unit;
    private ListSelectorNavigator navigator;

    // One entry per row, in the same order as the rows on screen.
    private readonly List<InventoryStack> rowStacks = new List<InventoryStack>();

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

    public void Open(Unit forUnit)
    {
        Instance = this;
        unit = forUnit;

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
        rowStacks.Clear();

        if (navigator == null)
        {
            navigator = GetComponent<ListSelectorNavigator>();
            if (navigator == null) navigator = gameObject.AddComponent<ListSelectorNavigator>();
        }

        navigator.TopPadding = listTopPadding;
        navigator.Begin(selector != null ? selector.rectTransform : null, container, scrollbar,
                        HandleIndexSelected, HandleIndexConfirmed, listArea);

        BattleInventory inventory = BattleInventory.Find();
        List<InventoryStack> stacks = inventory != null ? inventory.GetUsableItems() : new List<InventoryStack>();
        var rows = new List<RectTransform>();

        foreach (InventoryStack stack in stacks)
        {
            GameObject go = Instantiate(slotPrefab, container);
            go.SetActive(true);

            SlotAutoBind.Fill(go.transform, stack.item.icon, stack.item.displayName, stack.quantity.ToString(), true, false);

            rowStacks.Add(stack);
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
        if (i >= 0 && i < rowStacks.Count) ShowDescription(rowStacks[i].item);
    }

    private void HandleIndexConfirmed(int i)
    {
        if (i < 0 || i >= rowStacks.Count) return;

        ItemData item = rowStacks[i].item;
        ShowDescription(item);

        OnItemChosen?.Invoke(unit, item);
    }

    private void ShowDescription(ItemData item)
    {
        if (descriptionIcon != null)
        {
            descriptionIcon.sprite = item.icon;
            descriptionIcon.enabled = item.icon != null;
        }
        if (descriptionName != null) descriptionName.text = item.displayName;
        if (descriptionText != null) descriptionText.text = item.description;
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
