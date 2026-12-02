using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using InGameMenu.UI;

/// <summary>
/// Tools > SRPG > UI > Build Menu Item Parts: makes the prefabs of the in-game menu's inventory
///   Resources/UI/Menu/ItemDetails     - the description field (ItemDetailsUI) placed in the inventory frame;
///   Resources/UI/Menu/ItemActionMenu  - the Equip / Trade / Store / Cancel menu (ItemActionPopup).
/// An existing prefab is never overwritten (rename / move it first).
/// </summary>
public static class MenuItemPartsBuilder
{
    const string Folder = "Assets/Resources/UI/Menu";
    static TMP_FontAsset _font;
    static readonly Color Gold = new Color(0.86f, 0.66f, 0.38f);
    static readonly Color Cream = new Color(0.94f, 0.88f, 0.74f);
    static readonly Color Dim = new Color(0.66f, 0.62f, 0.56f);

    [MenuItem("Tools/SRPG/UI/Build Menu Item Parts")]
    public static void Build()
    {
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Resources/UI", "Menu");
        foreach (var f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>()) if (f.name.StartsWith("EBGaramond")) { _font = f; break; }
        if (AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/ItemDetails.prefab") == null) Details();
        if (AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/ItemActionMenu.prefab") == null) Actions();
    }

    static void Details()
    {
        Sprite divider = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/UI/Codex/divider.png");
        var root = R("ItemDetails", null); root.sizeDelta = new Vector2(322f, 530f);
        root.gameObject.AddComponent<ItemDetailsUI>();
        var bg = root.gameObject.AddComponent<Image>(); bg.color = new Color(0f, 0f, 0f, 0.35f); bg.raycastTarget = false;

        var div = R("Divider", root); Top(div, 0f, 322f, 16f);
        var dimg = div.gameObject.AddComponent<Image>(); dimg.raycastTarget = false; if (divider != null) dimg.sprite = divider; else dimg.color = new Color(0.62f, 0.46f, 0.22f, 0.7f);

        var icon = R("Icon", root); icon.anchorMin = icon.anchorMax = new Vector2(0f, 1f); icon.pivot = new Vector2(0f, 1f); icon.anchoredPosition = new Vector2(10f, -24f); icon.sizeDelta = new Vector2(70f, 70f);
        var iimg = icon.gameObject.AddComponent<Image>(); iimg.preserveAspect = true; iimg.raycastTarget = false;

        var name = T("Name", root, 24f, Cream, FontStyles.Bold, true); TopLeft(name.rectTransform, 90f, -22f, 222f, 46f); name.alignment = TextAlignmentOptions.BottomLeft; name.text = "Carbon Steel Longsword";
        var type = T("Type", root, 17f, Gold, FontStyles.Italic, true); TopLeft(type.rectTransform, 90f, -70f, 222f, 40f); type.alignment = TextAlignmentOptions.TopLeft; type.text = "Weapon  ·  Tier 2 - Carbon Steel";
        var stats = T("Stats", root, 18f, Cream, FontStyles.Normal, true); TopLeft(stats.rectTransform, 10f, -118f, 302f, 130f); stats.alignment = TextAlignmentOptions.TopLeft; stats.text = "Damage 2~10<pos=52%>Hit +5%\nCrit +5%<pos=52%>Defense +1";
        var desc = T("Description", root, 18f, Dim, FontStyles.Italic, true); TopLeft(desc.rectTransform, 10f, -254f, 302f, 210f); desc.alignment = TextAlignmentOptions.TopLeft; desc.text = "Reliable military-grade work from the city forges.";
        var msg = T("Message", root, 18f, new Color(0.62f, 0.86f, 0.50f), FontStyles.Bold, true); TopLeft(msg.rectTransform, 10f, -470f, 302f, 50f); msg.text = "";
        var hint = T("Hint", root, 19f, Dim, FontStyles.Italic, true); TopLeft(hint.rectTransform, 16f, -40f, 290f, 120f); hint.text = "Move the selector over an item to see it."; hint.gameObject.SetActive(false);

        PrefabUtility.SaveAsPrefabAsset(root.gameObject, Folder + "/ItemDetails.prefab");
        Object.DestroyImmediate(root.gameObject);
    }

    static void Actions()
    {
        var chest = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/Codex/StorageChest.prefab");
        var chestUI = chest != null ? chest.GetComponent<StorageChestUI>() : null;
        var root = R("ItemActionMenu", null); root.sizeDelta = new Vector2(100f, 100f);
        var art = root.gameObject.AddComponent<ItemActionMenuArt>();
        art.rowActive = chestUI != null ? chestUI.rowActive : null; art.rowIdle = chestUI != null ? chestUI.rowIdle : null;

        var panel = R("Panel", root); panel.pivot = new Vector2(0f, 1f); panel.sizeDelta = new Vector2(300f, 0f);
        var pimg = panel.gameObject.AddComponent<Image>(); pimg.color = new Color(0.07f, 0.055f, 0.045f, 0.97f);
        var ol = panel.gameObject.AddComponent<Outline>(); ol.effectColor = new Color(0.62f, 0.46f, 0.22f, 0.9f); ol.effectDistance = new Vector2(2f, -2f);
        var v = panel.gameObject.AddComponent<VerticalLayoutGroup>(); v.padding = new RectOffset(12, 12, 10, 14); v.spacing = 6f;
        v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
        panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var title = T("Title", panel, 22f, Gold, FontStyles.Bold | FontStyles.SmallCaps, true); title.text = "Carbon Steel Longsword";
        title.gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;
        var note = T("Note", panel, 17f, new Color(0.95f, 0.76f, 0.31f), FontStyles.Italic, true); note.text = "Takes off Pig-Iron Dagger";
        note.gameObject.AddComponent<LayoutElement>().minHeight = 24f;

        var opt = R("Option", panel); opt.sizeDelta = new Vector2(276f, 62f);
        var oimg = opt.gameObject.AddComponent<Image>(); oimg.sprite = art.rowIdle; if (art.rowIdle == null) oimg.color = new Color(1f, 1f, 1f, 0.07f);
        opt.gameObject.AddComponent<Button>().targetGraphic = oimg;
        var le = opt.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = 62f; le.minHeight = 62f;
        var glow = R("Glow", opt); glow.anchorMin = Vector2.zero; glow.anchorMax = Vector2.one; glow.offsetMin = new Vector2(-6f, -6f); glow.offsetMax = new Vector2(6f, 6f);
        var gimg = glow.gameObject.AddComponent<Image>(); gimg.sprite = SquadListItemUI.SharedGlowSprite; gimg.type = Image.Type.Sliced; gimg.color = new Color32(0xE8, 0xB8, 0x5A, 0x90); gimg.raycastTarget = false;
        glow.gameObject.SetActive(false);
        var label = T("Label", opt, 24f, Cream, FontStyles.Bold | FontStyles.SmallCaps, false); TopLeft(label.rectTransform, 22f, -6f, 240f, 32f); label.alignment = TextAlignmentOptions.Left; label.text = "Equip";
        var hint = T("Hint", opt, 15f, Dim, FontStyles.Italic, false); TopLeft(hint.rectTransform, 22f, -36f, 240f, 22f); hint.alignment = TextAlignmentOptions.Left; hint.text = "Wear it now";

        PrefabUtility.SaveAsPrefabAsset(root.gameObject, Folder + "/ItemActionMenu.prefab");
        Object.DestroyImmediate(root.gameObject);
    }

    // ------------------------------------------------------------------ parts

    static RectTransform R(string name, Transform parent) { var go = new GameObject(name, typeof(RectTransform)); if (parent != null) go.transform.SetParent(parent, false); return (RectTransform)go.transform; }
    static void Top(RectTransform r, float y, float w, float h) { r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f); r.pivot = new Vector2(0.5f, 1f); r.anchoredPosition = new Vector2(0f, y); r.sizeDelta = new Vector2(w, h); }
    static void TopLeft(RectTransform r, float x, float y, float w, float h) { r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0f, 1f); r.anchoredPosition = new Vector2(x, y); r.sizeDelta = new Vector2(w, h); }

    static TextMeshProUGUI T(string name, Transform parent, float fs, Color c, FontStyles st, bool wrap)
    {
        var r = R(name, parent);
        var t = r.gameObject.AddComponent<TextMeshProUGUI>();
        if (_font != null) t.font = _font;
        t.fontSize = fs; t.enableAutoSizing = true; t.fontSizeMax = fs; t.fontSizeMin = Mathf.Max(10f, fs * 0.6f);
        t.color = c; t.fontStyle = st; t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false;
        t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Ellipsis;
        return t;
    }
}
