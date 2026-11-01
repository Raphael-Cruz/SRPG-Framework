using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tools > Shop > Create Shop UI. Builds the whole shop window in the open scene (under the first Canvas, or a new
/// "ShopCanvas"), laid out like the mock-up image, with every ShopUI field already connected, plus the slot prefab
/// Assets/Prefabs/UI/ShopSlot.prefab. Nothing existing is changed or deleted; if a "ShopWindow" already exists it is
/// only renamed "ShopWindow (OLD)" and switched off.
///
/// Pictures: it looks in Assets/Art/ShopUI for sprites whose name contains "shop"/"frame" (the frame), "buy", "cancel",
/// "coin" (and "_Glow" versions of the buttons); whatever it does not find is left as a plain placeholder for you to
/// drop your sprite into. You can swap the slot prefab for the one of your skill window in the ShopUI Inspector.
/// </summary>
public static class ShopUIBuilder
{
    // The mock-up image is 1145 x 1372 px; positions below are in those pixels.
    const float W = 1145f, H = 1372f;
    const float HeaderHeight = 50f, SlotHeight = 76f, SelectorMargin = 8f, ListPad = 10f;
    // the three list columns (fractions of the row width); the headers and the slot use the SAME ones, so each column is centered under its title
    static readonly float[] ColStart = { 0f, 0.26f, 0.66f }, ColEnd = { 0.26f, 0.66f, 1f };
    static readonly Color Gold = new Color(0.93f, 0.80f, 0.50f, 1f);

    [MenuItem("Tools/Shop/Create Shop UI")]
    static void Create()
    {
        Canvas canvas = Object.FindObjectOfType<Canvas>();
        if (canvas == null)
        {
            var cg = new GameObject("ShopCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas = cg.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = cg.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            Undo.RegisterCreatedObjectUndo(cg, "Shop UI");
        }
        foreach (Transform t in canvas.transform)
        {
            bool old = t.name == "ShopWindow" || t.GetComponentInChildren<ShopUI>(true) != null;
            if (old && !t.name.EndsWith("(OLD)")) { t.gameObject.SetActive(false); t.name += " (OLD)"; }
        }

        Sprite frameSprite = FindSprite(true, "shop", "frame"), buy = FindSprite(false, "buy"), cancel = FindSprite(false, "cancel"), coin = FindSprite(false, "coin");
        Sprite buyGlow = FindSprite(false, "buy", "_glow"), cancelGlow = FindSprite(false, "cancel", "_glow");
        Sprite button = FindSprite(false, "button"), buttonGlow = FindSprite(false, "button", "_glow");
        if (buy == null) buy = button;
        if (cancel == null) cancel = button;
        if (buyGlow == null) buyGlow = buttonGlow;
        if (cancelGlow == null) cancelGlow = buttonGlow;
        Sprite selectorSprite = FindSprite(false, "selector"), slotBg = FindSprite(false, "itembackground");

        // ---- window root (shows the whole frame, keeps the picture's proportions)
        var root = NewRect("ShopWindow", canvas.transform);
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Shop UI");
        root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
        root.sizeDelta = new Vector2(760f, 760f * H / W);
        root.anchoredPosition = Vector2.zero;
        var ui = root.gameObject.AddComponent<ShopUI>();

        var frame = NewImage("Frame", root, frameSprite, frameSprite != null ? Color.white : new Color(0.08f, 0.06f, 0.05f, 0.95f));
        Stretch(frame.rectTransform); frame.preserveAspect = true; frame.raycastTarget = false;

        // ---- header
        var moneyCoin = NewImage("CoinIcon", root, coin, coin != null ? Color.white : Gold);
        Place(moneyCoin.rectTransform, 862, 285, 918, 342); moneyCoin.preserveAspect = true; moneyCoin.raycastTarget = false;
        var money = NewText("CurrentPlayersMoney", root, "0", 40, TextAlignmentOptions.Center);
        Place(money.rectTransform, 930, 280, 1050, 345);

        // ---- left rectangle: the list
        var listArea = NewRect("ListArea", root);
        Place(listArea, 90, 425, 638, 1222);
        listArea.gameObject.AddComponent<RectMask2D>();
        var container = NewRect("Container", listArea);
        container.anchorMin = new Vector2(0, 1); container.anchorMax = new Vector2(1, 1); container.pivot = new Vector2(0.5f, 1);
        container.offsetMin = new Vector2(0, 0); container.offsetMax = new Vector2(0, 0);   // the 50 top padding of the container leaves room for the column titles
        var layout = container.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 2f * SelectorMargin;   // so the selectors of two rows do not overlap
        layout.padding = new RectOffset((int)ListPad, (int)ListPad, (int)HeaderHeight, 10)   /* top 50 */;
        layout.childControlWidth = true; layout.childControlHeight = false;
        layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
        var fitter = container.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        // column titles: Item | Cost | Stock. The header row is as wide as the slots (list minus its side padding) and uses
        // the same column fractions, so every title is centered over its column.
        var headerRow = NewRect("HeaderRow", listArea);
        headerRow.anchorMin = new Vector2(0, 1); headerRow.anchorMax = new Vector2(1, 1); headerRow.pivot = new Vector2(0.5f, 1);
        headerRow.offsetMin = new Vector2(ListPad, -HeaderHeight); headerRow.offsetMax = new Vector2(-ListPad, 0);
        var hItem = NewText("HeaderItem", headerRow, "Item", 30, TextAlignmentOptions.Center);
        var hCost = NewText("HeaderCost", headerRow, "Cost", 30, TextAlignmentOptions.Center);
        var hStock = NewText("HeaderStock", headerRow, "Stock", 30, TextAlignmentOptions.Center);
        Column(hItem.rectTransform, 0); Column(hCost.rectTransform, 1); Column(hStock.rectTransform, 2);
        var selector = NewImage("Selector", listArea, selectorSprite, selectorSprite != null ? Color.white : new Color(1f, 0.72f, 0.2f, 0.20f));
        selector.raycastTarget = false;
        selector.rectTransform.anchorMin = new Vector2(0, 0.5f); selector.rectTransform.anchorMax = new Vector2(1, 0.5f);
        selector.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        selector.rectTransform.sizeDelta = new Vector2(0, SlotHeight + 2f * SelectorMargin);   // full list width, taller than the slot: the slot sits inside it
        selector.rectTransform.anchoredPosition = Vector2.zero;

        // ---- right rectangle: the selected item
        var bg = NewImage("Background", root, null, new Color(0f, 0f, 0f, 0.0f)); bg.raycastTarget = false;
        Place(bg.rectTransform, 680, 405, 1060, 1095);
        var iconBg = NewImage("ItemIconBackground", root, slotBg, slotBg != null ? Color.white : new Color(0f, 0f, 0f, 0.35f)); iconBg.raycastTarget = false;
        Place(iconBg.rectTransform, 678, 405, 1062, 705);
        var itemIcon = NewImage("ItemIcon", root, null, Color.white); itemIcon.preserveAspect = true; itemIcon.raycastTarget = false;
        Place(itemIcon.rectTransform, 720, 432, 1020, 700);
        var itemName = NewText("ItemName", root, "", 38, TextAlignmentOptions.Center);
        Place(itemName.rectTransform, 700, 722, 1040, 790);
        var itemDesc = NewText("ItemDescription", root, "", 28, TextAlignmentOptions.TopLeft);
        Place(itemDesc.rectTransform, 705, 808, 1035, 950);
        itemDesc.enableAutoSizing = true; itemDesc.fontSizeMin = 14; itemDesc.fontSizeMax = 28;
        var priceTmp = NewText("PriceTMP", root, "Price:", 34, TextAlignmentOptions.MidlineRight);
        Place(priceTmp.rectTransform, 740, 972, 862, 1034);
        var priceCoin = NewImage("CoinIconPrice", root, coin, coin != null ? Color.white : Gold);
        Place(priceCoin.rectTransform, 872, 975, 920, 1032); priceCoin.preserveAspect = true; priceCoin.raycastTarget = false;
        var priceValue = NewText("PriceValue", root, "", 34, TextAlignmentOptions.MidlineLeft);
        Place(priceValue.rectTransform, 930, 972, 1040, 1034);
        var message = NewText("MessageText", root, "", 26, TextAlignmentOptions.Center);
        Place(message.rectTransform, 700, 1040, 1040, 1095);
        message.color = new Color(0.9f, 0.45f, 0.35f);

        // ---- buttons (normal sprite + glow sprite through MenuButtonVisual)
        var buyBtn = MakeButton("BuyButton", root, buy, buyGlow, 683, 1118, 872, 1220, "Buy", out TMP_Text buyLabel);
        var cancelBtn = MakeButton("CancelButton", root, cancel, cancelGlow, 892, 1125, 1060, 1215, "Cancel", out TMP_Text cancelLabel);

        // ---- slot prefab
        GameObject slot = MakeSlotPrefab(coin);

        // ---- connect the ShopUI fields
        var so = new SerializedObject(ui);
        so.FindProperty("window").objectReferenceValue = root.gameObject;
        so.FindProperty("container").objectReferenceValue = container;
        so.FindProperty("slotPrefab").objectReferenceValue = slot;
        so.FindProperty("selector").objectReferenceValue = selector;
        so.FindProperty("listArea").objectReferenceValue = listArea;
        so.FindProperty("headerItem").objectReferenceValue = hItem;
        so.FindProperty("headerCost").objectReferenceValue = hCost;
        so.FindProperty("headerStock").objectReferenceValue = hStock;
        so.FindProperty("currentPlayersMoney").objectReferenceValue = money;
        so.FindProperty("itemIcon").objectReferenceValue = itemIcon;
        so.FindProperty("itemName").objectReferenceValue = itemName;
        so.FindProperty("itemDescription").objectReferenceValue = itemDesc;
        so.FindProperty("priceTMP").objectReferenceValue = priceTmp;
        so.FindProperty("coinIcon").objectReferenceValue = priceCoin;
        so.FindProperty("priceValue").objectReferenceValue = priceValue;
        so.FindProperty("messageText").objectReferenceValue = message;
        so.FindProperty("buyButton").objectReferenceValue = buyBtn;
        so.FindProperty("cancelButton").objectReferenceValue = cancelBtn;
        so.FindProperty("buyLabel").objectReferenceValue = buyLabel;
        so.FindProperty("cancelLabel").objectReferenceValue = cancelLabel;
        so.ApplyModifiedProperties();

        root.gameObject.SetActive(false);   // starts closed; ShopUI.Open shows it
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Selection.activeGameObject = root.gameObject;
        Debug.Log("[Shop] Shop UI created under '" + canvas.name + "'. Drop your sprites into Frame, CoinIcon(s) and the buttons, " +
                  "then Create > Shop > Shop Data, and open it with ShopUI.Open(...) or a ShopOpener. Save the scene.", root);
    }

    // ------------------------------------------------------------------ pieces

    static Button MakeButton(string name, RectTransform parent, Sprite normal, Sprite glow, float x0, float y0, float x1, float y1,
                             string label, out TMP_Text labelText)
    {
        var img = NewImage(name, parent, normal, normal != null ? Color.white : new Color(0.25f, 0.17f, 0.08f, 0.9f));
        Place(img.rectTransform, x0, y0, x1, y1);
        var btn = img.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;   // the glow sprite does the highlighting
        var visual = img.gameObject.AddComponent<MenuButtonVisual>();
        var so = new SerializedObject(visual);
        so.FindProperty("normalSprite").objectReferenceValue = normal;
        so.FindProperty("highlightedSprite").objectReferenceValue = glow;
        so.ApplyModifiedProperties();
        labelText = NewText("Label", img.rectTransform, label, 36, TextAlignmentOptions.Center);
        Stretch(labelText.rectTransform);
        labelText.raycastTarget = false;
        return btn;
    }

    // Slot: icon | coin + price | stock. No item name here (it is shown on the right side of the shop).
    static GameObject MakeSlotPrefab(Sprite coin)
    {
        const string path = "Assets/Prefabs/UI/ShopSlot_IconOnly.prefab";   // older slot prefabs are left alone
        if (File.Exists(path)) return AssetDatabase.LoadAssetAtPath<GameObject>(path);   // never overwritten

        var go = new GameObject("ShopSlot", typeof(RectTransform), typeof(EmptyGraphic), typeof(LayoutElement));   // no background: an invisible hit area
        go.GetComponent<LayoutElement>().preferredHeight = SlotHeight;
        var rt = (RectTransform)go.transform;

        // column 1: the icon fills the whole height of the slot (the selector is taller than the slot)
        var iconCol = NewRect("IconColumn", rt); Column(iconCol, 0);
        var icon = NewImage("Icon", iconCol, null, Color.white); icon.preserveAspect = true; icon.raycastTarget = false;
        icon.rectTransform.anchorMin = Vector2.zero; icon.rectTransform.anchorMax = Vector2.one;
        icon.rectTransform.offsetMin = Vector2.zero; icon.rectTransform.offsetMax = Vector2.zero;

        // column 2: coin + price, centered as a group
        var costCol = NewRect("CostColumn", rt); Column(costCol, 1);
        var group = costCol.gameObject.AddComponent<HorizontalLayoutGroup>();
        group.childAlignment = TextAnchor.MiddleCenter; group.spacing = 8;
        group.childControlWidth = true; group.childControlHeight = true;
        group.childForceExpandWidth = false; group.childForceExpandHeight = false;
        var coinImg = NewImage("Coin", costCol, coin, coin != null ? Color.white : Gold); coinImg.preserveAspect = true; coinImg.raycastTarget = false;
        var coinLe = coinImg.gameObject.AddComponent<LayoutElement>(); coinLe.preferredWidth = 30; coinLe.preferredHeight = 30;
        var price = NewText("PriceValue", costCol, "0", 28, TextAlignmentOptions.Center);
        price.enableAutoSizing = false;
        var priceFit = price.gameObject.AddComponent<LayoutElement>(); priceFit.flexibleWidth = 0;

        // column 3: stock
        var stock = NewText("StockTMP", rt, "-", 28, TextAlignmentOptions.Center);
        Column(stock.rectTransform, 2);

        Directory.CreateDirectory("Assets/Prefabs/UI");
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab;
    }

    // Stretches a rect over one list column of its parent (the slot): full height, the column's share of the width.
    static void Column(RectTransform r, int col)
    {
        r.anchorMin = new Vector2(ColStart[col], 0); r.anchorMax = new Vector2(ColEnd[col], 1);
        r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
    }

    // ------------------------------------------------------------------ helpers

    static Sprite FindSprite(bool preferLarge, params string[] mustContain)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Art/ShopUI")) return null;
        Sprite best = null; float bestArea = -1f;
        foreach (string guid in AssetDatabase.FindAssets("t:Sprite", new[] { "Assets/Art/ShopUI" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            string n = Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
            bool ok = true;
            foreach (string key in mustContain) if (!n.Contains(key)) ok = false;
            if (mustContain.Length == 1 && n.EndsWith("_glow")) ok = false;       // the plain version, not the glow one
            if (mustContain.Length == 2 && mustContain[0] == "shop" && mustContain[1] == "frame") ok = n.Contains("shop") || n.Contains("frame");
            if (!ok) continue;
            var s = AssetDatabase.LoadAssetAtPath<Sprite>(p);
            if (s == null) continue;
            float area = s.rect.width * s.rect.height;
            if (best == null || (preferLarge ? area > bestArea : area < bestArea || bestArea < 0)) { best = s; bestArea = area; }
        }
        return best;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = sprite; img.color = color;
        return img;
    }

    static TextMeshProUGUI NewText(string name, Transform parent, string text, float size, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.text = text; t.fontSize = size; t.alignment = align; t.color = Gold;
        t.enableAutoSizing = true; t.fontSizeMax = size; t.fontSizeMin = Mathf.Max(10f, size * 0.4f);
        t.raycastTarget = false;
        return t;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
    }

    // Puts a child at a rectangle given in pixels of the mock-up image (origin top-left).
    static void Place(RectTransform rt, float x0, float y0, float x1, float y1)
    {
        rt.anchorMin = new Vector2(x0 / W, 1f - y1 / H);
        rt.anchorMax = new Vector2(x1 / W, 1f - y0 / H);
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
    }
}
