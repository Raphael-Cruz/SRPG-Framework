using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The shop window, dynamic: ShopUI.Open(shopData) fills it with that shop's items. Same list behaviour as the
/// Skill/Item windows (ListSelectorNavigator: up/down, mouse hover/click, selector, scroll).
///   left rectangle  : one slot per item (icon, name, price)
///   right rectangle : ItemIcon, ItemName, ItemDescription, then the price line (label, coin, value)
///   top right       : CoinIcon + CurrentPlayersMoney (read from PlayerWallet)
///   Buy / Cancel    : buttons (with MenuButtonVisual for the glow); confirm on a row also buys, cancel closes
/// The slot prefab needs no script (SlotAutoBind.Fill writes into it: Icon, ...Name, ...Value/Cost).
/// Build the whole hierarchy with Tools > Shop > Create Shop UI.
/// </summary>
public class ShopUI : MonoBehaviour
{
    public static ShopUI Instance { get; private set; }

    [Header("Window")]
    [SerializeField] private GameObject window;
    [SerializeField] private Transform container;
    [SerializeField] private GameObject slotPrefab;
    [SerializeField] private Image selector;
    [SerializeField] private Scrollbar scrollbar;
    [SerializeField] private RectTransform listArea;
    [Tooltip("-1 = leave the Container's own Top padding alone (set it on its Vertical Layout Group). 0 or more = force this value when the window opens.")]
    [SerializeField] private int listTopPaddingOverride = -1;

    [Header("Header")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text currentPlayersMoney;

    [Header("List column titles (above the first slot)")]
    [SerializeField] private TMP_Text headerItem;
    [SerializeField] private TMP_Text headerCost;
    [SerializeField] private TMP_Text headerStock;

    [Header("Selected item (right rectangle)")]
    [SerializeField] private Image itemIcon;
    [SerializeField] private TMP_Text itemName;
    [SerializeField] private TMP_Text itemDescription;
    [SerializeField] private TMP_Text priceTMP;          // the word "Price:"
    [SerializeField] private Image coinIcon;
    [SerializeField] private TMP_Text priceValue;
    [Tooltip("Optional line for messages (not enough money, sold out).")]
    [SerializeField] private TMP_Text messageText;

    [Header("Buttons")]
    [SerializeField] private Button buyButton;
    [SerializeField] private Button cancelButton;
    [SerializeField] private TMP_Text buyLabel;
    [SerializeField] private TMP_Text cancelLabel;

    [Header("Options")]
    [Tooltip("Turns the player's movement off while the shop is open (PlayerController).")]
    [SerializeField] private bool lockPlayerWhileOpen = true;
    [Tooltip("Only for the window made by Tools > Shop > Create Shop UI: resizes it to the proportions of its Frame picture. Leave OFF for a window you laid out yourself.")]
    [SerializeField] private bool autoFitWindow = false;
    [Tooltip("TEST ONLY: starting money used when nothing has set the player's money yet (0 = none).")]
    [SerializeField] private int testMoney = 2350;
    public UnityEvent onOpened;
    public UnityEvent onClosed;

    /// <summary>Raised after a purchase: (item of the item database, price paid). Hook the real inventory here.</summary>
    public static event Action<DbItem, int> OnItemBought;

    static readonly LocalizedText ItemWord = new LocalizedText("Item", "Item");
    static readonly LocalizedText CostWord = new LocalizedText("Cost", "Custo");
    static readonly LocalizedText StockWord = new LocalizedText("Stock", "Estoque");
    static readonly LocalizedText PriceWord = new LocalizedText("Price", "Preço");
    static readonly LocalizedText BuyWord = new LocalizedText("Buy", "Comprar");
    static readonly LocalizedText CancelWord = new LocalizedText("Cancel", "Cancelar");
    static readonly LocalizedText NoItems = new LocalizedText("Nothing for sale.", "Nada à venda.");
    static readonly LocalizedText NotEnough = new LocalizedText("Not enough money.", "Dinheiro insuficiente.");
    static readonly LocalizedText SoldOut = new LocalizedText("Sold out.", "Esgotado.");
    static readonly LocalizedText Bought = new LocalizedText("Purchased!", "Comprado!");
    static readonly LocalizedText SentToChest = new LocalizedText("Bought! Every bag is full: sent to the War Room chest.", "Comprado! Todas as bolsas estão cheias: enviado ao baú do War Room.");
    static readonly CultureInfo Dots = CultureInfo.GetCultureInfo("pt-BR");   // 2350 -> "2.350"

    class Row { public Sprite icon; public ShopEntry entry; public DbItem item; public int price; public int stockLeft; public RectTransform view; }

    ShopData _shop;
    bool _opening;
    ListSelectorNavigator _navigator;
    readonly List<Row> _rows = new List<Row>();
    int _index = -1;
    bool _onButtons;          // E on an item moved the focus to Buy / Cancel
    int _button;              // 0 = Buy, 1 = Cancel
    int _openFrame = -1;
    readonly List<Behaviour> _locked = new List<Behaviour>();

    public bool IsOpen => window != null && window.activeSelf;

    public static ShopUI Find()
    {
        if (Instance != null) return Instance;
        foreach (ShopUI u in FindObjectsOfType<ShopUI>(true))
            if (!u.transform.root.name.EndsWith("(OLD)") && !u.name.EndsWith("(OLD)") && !IsUnderOld(u.transform)) return u;
        return null;
    }

    static bool IsUnderOld(Transform t)
    {
        for (; t != null; t = t.parent) if (t.name.EndsWith("(OLD)")) return true;
        return false;
    }

    void Awake()
    {
        Instance = this;
        if (window == null) window = gameObject;
        if (!_opening) window.SetActive(false);   // the window starts closed; only Open() shows it
        if (buyButton != null) buyButton.onClick.AddListener(Buy);
        if (cancelButton != null) cancelButton.onClick.AddListener(Close);
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    // ------------------------------------------------------------------ open / close

    /// <summary>Opens the shop - a blacksmith whose forge is open first asks Buy / Forge / Leave (ForgeUI).</summary>
    public void Open(ShopData shop)
    {
        if (shop != null && shop.ForgeOpen && ForgeUI.OfferServices(this, shop)) return;
        OpenStore(shop);
    }

    /// <summary>Opens the list of items for sale.</summary>
    public void OpenStore(ShopData shop)
    {
        Instance = this;
        if (shop == null) { Debug.LogWarning("[ShopUI] Open called without a ShopData.", this); return; }
        if (window == null || container == null || slotPrefab == null)
        {
            Debug.LogError("[ShopUI] Assign Window, Container and Slot Prefab in the Inspector.", this);
            return;
        }
        _shop = shop;
        ItemDatabase.Invalidate();             // always the current prices / names of the item database
        if (shop.itemDatabase != null && ItemDatabase.Fallback == null) ItemDatabase.Fallback = shop.itemDatabase;
        if (testMoney > 0) PlayerWallet.EnsureInitialized(testMoney);

        _opening = true;
        window.SetActive(true);   // (the first activation runs Awake: _opening keeps it from closing again)
        _opening = false;
        var rt = window.transform as RectTransform;
        if (autoFitWindow && rt != null && rt.anchorMin == rt.anchorMax && (rt.rect.width < 200f || rt.rect.height < 200f))
        {
            // the window root lost its size (a bare 100 x 100 rect): give it the size the Shop UI is laid out for
            rt.sizeDelta = new Vector2(760f, 1016f);
            rt.anchoredPosition = Vector2.zero;
        }
        // Every part is placed as a fraction of the window, so the window must have the same proportions as the
        // frame picture, with the picture filling it (otherwise lists and icons land outside their boxes).
        Transform frameT = window.transform.Find("Frame");
        Image frameImg = frameT != null ? frameT.GetComponent<Image>() : null;
        if (autoFitWindow && rt != null && rt.anchorMin == rt.anchorMax && frameImg != null && frameImg.sprite != null)
        {
            Rect sr = frameImg.sprite.rect;
            frameImg.preserveAspect = false;
            rt.sizeDelta = new Vector2(rt.rect.height * sr.width / sr.height, rt.rect.height);
        }
        Canvas cv = window.GetComponentInParent<Canvas>();
        Debug.Log("[ShopUI] Window opened. Canvas: " + (cv != null ? cv.rootCanvas.name + " (" + cv.rootCanvas.renderMode + ", enabled " + cv.rootCanvas.enabled + ")" : "NONE")
                  + " | size " + (rt != null ? rt.rect.size.ToString() : "?") + " | scale " + window.transform.lossyScale
                  + " | rows " + (shop.entries != null ? shop.entries.Count : 0), this);
        PlayerWallet.OnChanged -= OnMoneyChanged;
        PlayerWallet.OnChanged += OnMoneyChanged;
        if (InputManager.Instance != null) { InputManager.Instance.CancelPressed -= OnCancel; InputManager.Instance.CancelPressed += OnCancel; }
        _openFrame = Time.frameCount;
        _onButtons = false;
        UIFocus.Push(this);          // the rest of the game stops reacting (NPCs, doors, walking)

        if (titleText != null) titleText.text = shop.title.Current;
        if (priceTMP != null) priceTMP.text = PriceWord.Current;
        if (headerItem != null) headerItem.text = ItemWord.Current;
        if (headerCost != null) headerCost.text = CostWord.Current;
        if (headerStock != null) headerStock.text = StockWord.Current;
        if (buyLabel != null) buyLabel.text = BuyWord.Current;
        if (cancelLabel != null) cancelLabel.text = CancelWord.Current;
        SlotAutoBind.ShrinkToFit(itemName, true);
        SlotAutoBind.ShrinkToFit(itemDescription, false);
        UpdateMoney();
        Populate();
        onOpened.Invoke();
    }

    public void Close()
    {
        if (!IsOpen) return;
        PlayerWallet.OnChanged -= OnMoneyChanged;
        if (InputManager.Instance != null) InputManager.Instance.CancelPressed -= OnCancel;
        LeaveButtons();
        if (_navigator != null) _navigator.End();
        if (window != null) window.SetActive(false);
        UIFocus.Pop(this);
        _shop = null;
        onClosed.Invoke();
    }

    void LockPlayer(bool on)
    {
        if (on)
        {
            _locked.Clear();
            var player = FindObjectOfType<PlayerController>();
            if (player == null) return;
            _locked.Add(player);
            foreach (var b in _locked) b.enabled = false;
        }
        else
        {
            foreach (var b in _locked) if (b != null) b.enabled = true;
            _locked.Clear();
        }
    }

    // ------------------------------------------------------------------ list

    void Populate()
    {
        SlotAutoBind.ClearContainer(container, slotPrefab, itemIcon, itemName, itemDescription);
        _rows.Clear();
        _index = -1;

        if (_navigator == null)
        {
            _navigator = GetComponent<ListSelectorNavigator>();
            if (_navigator == null) _navigator = gameObject.AddComponent<ListSelectorNavigator>();
        }
        _navigator.TopPadding = listTopPaddingOverride;
        _navigator.Begin(selector != null ? selector.rectTransform : null, container, scrollbar,
                         HandleSelected, HandleConfirmed, listArea);

        var views = new List<RectTransform>();
        foreach (ShopEntry e in _shop.entries)
        {
            if (e == null || string.IsNullOrEmpty(e.itemName)) continue;
            if (e.availableAfterQuest != null && !QuestLog.IsCompleted(e.availableAfterQuest)) continue;
            DbItem item = ItemDatabase.Find(_shop.itemDatabase, e.itemName);
            if (item == null) { Debug.LogWarning("[ShopUI] '" + e.itemName + "' is not in the item database (shop " + _shop.name + ").", this); continue; }
            GameObject go = Instantiate(slotPrefab, container);
            go.SetActive(true);
            var row = new Row
            {
                entry = e, item = item, icon = e.icon != null ? e.icon : ItemIcons.Get(item, _shop.defaultIcon), stockLeft = e.stock, view = (RectTransform)go.transform,
                price = e.priceOverride >= 0 ? e.priceOverride : item.price
            };
            _rows.Add(row);
            views.Add(row.view);
        }
        SlotAutoBind.HideEverythingExcept(container, views, itemIcon, itemName, itemDescription);
        RefreshRows();

        ClearDetails();
        if (_rows.Count == 0 && itemDescription != null) itemDescription.text = NoItems.Current;
        _navigator.SetItems(views);   // the cursor starts on the first item
    }

    void RefreshRows()
    {
        foreach (Row r in _rows)
        {
            bool available = r.stockLeft != 0;
            bool afford = PlayerWallet.CanAfford(r.price);
            SlotAutoBind.Fill(r.view, r.icon, r.item.DisplayName, Format(r.price),
                              available && afford, !afford || !available);
            TMP_Text stockText = FindStockText(r.view);   // optional "Stock" text of the slot
            if (stockText != null) stockText.text = r.stockLeft < 0 ? "∞" : r.stockLeft.ToString();
        }
        UpdateBuyButton();
    }

    // the slot's text named "StockTMP" (kept out of SlotAutoBind's name/value guessing on purpose)
    static TMP_Text FindStockText(Transform row)
    {
        foreach (TMP_Text t in row.GetComponentsInChildren<TMP_Text>(true))
            if (t.name.StartsWith("Stock")) return t;
        return null;
    }

    void HandleSelected(int i)
    {
        _index = i;
        if (i < 0 || i >= _rows.Count) { ClearDetails(); return; }
        ShowDetails(_rows[i]);
    }

    // Enter / a click on a row only selects it: buying happens ONLY through the Buy button (E on it, or a click)
    void HandleConfirmed(int i)
    {
        HandleSelected(i);
    }

    // ------------------------------------------------------------------ keyboard: list -> Buy / Cancel

    void Update()
    {
        if (!IsOpen || Time.frameCount == _openFrame) return;      // the E that opened the shop does not count
        Keyboard kb = Keyboard.current;
        bool e = GameInput.InteractDown;

        if (!_onButtons)
        {
            if (e && _index >= 0 && _index < _rows.Count) EnterButtons();
            return;
        }
        bool sw = GameInput.NavStep != Vector2Int.zero;
        if (sw) FocusButton(_button == 0 ? 1 : 0);
        if (e)
        {
            if (_button == 0) Buy();
            LeaveButtons();                    // after buying (or cancelling) the selector goes back to the item list
        }
    }

    void EnterButtons()
    {
        _onButtons = true;
        if (_navigator != null) _navigator.enabled = false;              // the list stops moving; the selector stays on the item
        FocusButton(buyButton != null && buyButton.interactable ? 0 : 1);
    }

    void LeaveButtons()
    {
        if (!_onButtons) return;
        _onButtons = false;
        SetButtonFocus(buyButton, false); SetButtonFocus(cancelButton, false);
        if (_navigator != null) _navigator.enabled = true;
    }

    void FocusButton(int which)
    {
        _button = which;
        SetButtonFocus(buyButton, which == 0);
        SetButtonFocus(cancelButton, which == 1);
    }

    static void SetButtonFocus(Button b, bool on)
    {
        if (b == null) return;
        var v = b.GetComponent<MenuButtonVisual>();
        if (v != null) v.SetFocused(on);
    }

    // cancel key: from the buttons back to the list; from the list it closes the shop
    void OnCancel()
    {
        if (_onButtons) LeaveButtons();
        else Close();
    }

    // ------------------------------------------------------------------ details

    void ShowDetails(Row r)
    {
        DbItem item = r.item;
        if (itemIcon != null) { itemIcon.sprite = r.icon; itemIcon.enabled = r.icon != null; }
        if (itemName != null) itemName.text = item.DisplayName;
        if (itemDescription != null) itemDescription.text = item.DisplayDescription;
        if (priceValue != null) priceValue.text = Format(r.price);
        if (coinIcon != null) coinIcon.enabled = true;
        if (priceTMP != null) priceTMP.enabled = true;
        SetMessage("");
        UpdateBuyButton();
    }

    void ClearDetails()
    {
        if (itemIcon != null) itemIcon.enabled = false;
        if (itemName != null) itemName.text = "";
        if (itemDescription != null) itemDescription.text = "";
        if (priceValue != null) priceValue.text = "";
        if (coinIcon != null) coinIcon.enabled = false;
        if (priceTMP != null) priceTMP.enabled = false;
        SetMessage("");
        UpdateBuyButton();
    }

    void SetMessage(string text) { if (messageText != null) messageText.text = text; }

    void UpdateBuyButton()
    {
        if (buyButton == null) return;
        bool ok = _index >= 0 && _index < _rows.Count && _rows[_index].stockLeft != 0 && PlayerWallet.CanAfford(_rows[_index].price);
        buyButton.interactable = ok;
    }

    // ------------------------------------------------------------------ money / buying

    void OnMoneyChanged(int amount) { UpdateMoney(); if (IsOpen) RefreshRows(); }

    void UpdateMoney()
    {
        if (currentPlayersMoney != null) currentPlayersMoney.text = Format(PlayerWallet.Money);
    }

    public void Buy()
    {
        if (_index < 0 || _index >= _rows.Count) return;
        Row r = _rows[_index];
        if (r.stockLeft == 0) { SetMessage(SoldOut.Current); return; }
        if (!PlayerWallet.TrySpend(r.price)) { SetMessage(NotEnough.Current); return; }

        if (r.stockLeft > 0) r.stockLeft--;
        OnItemBought?.Invoke(r.item, r.price);   // PartyInventory: the main character's bag, else whoever has room
        SetMessage(PartyInventory.LastGiveWentToChest ? SentToChest.Current : Bought.Current);
        // the money change already refreshed the rows; refresh once more for the stock
        RefreshRows();
    }

    static string Format(int value) { return value.ToString("N0", Dots); }
}
