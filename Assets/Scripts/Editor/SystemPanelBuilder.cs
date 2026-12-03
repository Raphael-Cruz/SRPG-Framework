using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using InGameMenu.UI;

/// <summary>
/// Tools > SRPG > UI > Build System Panel (with the city scene open): makes the in-game menu's SYSTEM tab.
/// The three frames are copies of the INVENTORY tab's (Squad / Character / Inventory panels: same art, same places),
/// so the tabs look alike; inside them the categories, the options and the description (SystemPanelUI).
/// Saved as the prefab Resources/UI/Menu/SystemPanel and placed in the menu; the SYSTEM tab shows it and is usable.
/// An existing System panel is never replaced.
/// </summary>
public static class SystemPanelBuilder
{
    const string PrefabPath = "Assets/Resources/UI/Menu/SystemPanel.prefab";
    static TMP_FontAsset _font;
    static Sprite _rowOn, _rowOff, _glow, _pinOn, _pinOff, _divider;
    static readonly Color Cream = new Color(0.95f, 0.89f, 0.75f);
    static readonly Color Dim = new Color(0.70f, 0.66f, 0.58f);
    static readonly Color Gold = new Color(0.80f, 0.60f, 0.33f);

    [MenuItem("Tools/SRPG/UI/Build System Panel")]
    public static void Build()
    {
        var ctl = Object.FindAnyObjectByType<InGameMenuController>(FindObjectsInactive.Include);
        if (ctl == null || ctl.menuRoot == null) { Debug.LogWarning("[SystemPanel] Open the scene with the in-game menu (Kirkestrand)."); return; }
        Transform menu = ctl.menuRoot.transform;
        if (menu.GetComponentInChildren<SystemPanelUI>(true) != null) { Debug.Log("[SystemPanel] The menu already has a System panel (kept)."); Wire(ctl); return; }
        Transform inv = menu.Find("Inventory");
        Transform row = inv != null ? FindChild(inv, "PanelRow") : null;
        Transform squad = row != null ? row.Find("SquadPanel") : null, chr = row != null ? row.Find("CharacterPanel") : null, bag = row != null ? row.Find("InventoryPanel") : null;
        if (squad == null || chr == null || bag == null) { Debug.LogWarning("[SystemPanel] The Inventory tab's three panels were not found."); return; }
        Load();

        // the root: placed like the Inventory tab's
        var root = new GameObject("System", typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(menu, false);
        var ir = (RectTransform)inv;
        root.anchorMin = ir.anchorMin; root.anchorMax = ir.anchorMax; root.pivot = ir.pivot; root.anchoredPosition = ir.anchoredPosition; root.sizeDelta = ir.sizeDelta;
        root.SetSiblingIndex(inv.GetSiblingIndex() + 1);
        var ui = root.gameObject.AddComponent<SystemPanelUI>();
        ui.rowActive = _rowOn; ui.rowIdle = _rowOff; ui.checkOn = _pinOn; ui.checkOff = _pinOff;

        RectTransform left = Area("Left", root, squad), mid = Area("Middle", root, chr), right = Area("Right", root, bag);

        // ---- left: categories
        var cats = R("Categories", left); Box(cats, 16f, 100f, 16f, 40f);
        var cv = cats.gameObject.AddComponent<VerticalLayoutGroup>(); cv.spacing = 6f; cv.padding = new RectOffset(48, 48, 0, 6);
        cv.childControlWidth = true; cv.childControlHeight = false; cv.childForceExpandWidth = true; cv.childForceExpandHeight = false;
        var ct = R("CategoryTemplate", cats); ct.sizeDelta = new Vector2(0f, 64f);
        var cimg = ct.gameObject.AddComponent<Image>(); cimg.sprite = _rowOff; if (_rowOff == null) cimg.color = new Color(1f, 1f, 1f, 0.07f);
        ct.gameObject.AddComponent<Button>().targetGraphic = cimg;
        Fixed(ct.gameObject, 64f);
        RowGlow(ct, 14f);
        var cl = T("Label", ct, 28f, Dim, FontStyles.Bold | FontStyles.SmallCaps); Fill(cl.rectTransform, 26f, 6f); cl.text = "GAMEPLAY";
        var gap = R("Gap", ct); gap.anchorMin = new Vector2(0.1f, 1f); gap.anchorMax = new Vector2(0.9f, 1f); gap.pivot = new Vector2(0.5f, 0f); gap.anchoredPosition = new Vector2(0f, 1f); gap.sizeDelta = new Vector2(0f, 10f);
        var gi = gap.gameObject.AddComponent<Image>(); gi.sprite = _divider; gi.raycastTarget = false; if (_divider == null) gi.color = new Color(Gold.r, Gold.g, Gold.b, 0.6f);
        gap.gameObject.SetActive(false);

        // ---- middle: the options (scrolling)
        var list = R("Options", mid); Box(list, 18f, 120f, 18f, 30f);
        var sr = list.gameObject.AddComponent<ScrollRect>(); sr.horizontal = false; sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 30f;
        var vp = R("Viewport", list); Fill(vp, 0f, 0f); vp.gameObject.AddComponent<RectMask2D>();
        var vimg = vp.gameObject.AddComponent<Image>(); vimg.color = new Color(0f, 0f, 0f, 0.001f);
        var content = R("Content", vp); content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f); content.pivot = new Vector2(0.5f, 1f); content.offsetMin = content.offsetMax = Vector2.zero;
        var ov = content.gameObject.AddComponent<VerticalLayoutGroup>(); ov.spacing = 6f; ov.padding = new RectOffset(10, 10, 8, 8);
        ov.childControlWidth = true; ov.childControlHeight = false; ov.childForceExpandWidth = true; ov.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        sr.viewport = vp; sr.content = content;

        var ht = R("HeaderTemplate", content); ht.sizeDelta = new Vector2(0f, 46f); Fixed(ht.gameObject, 46f);
        var hl = T("Label", ht, 24f, Gold, FontStyles.Bold | FontStyles.SmallCaps); Fill(hl.rectTransform, 8f, 4f); hl.alignment = TextAlignmentOptions.BottomLeft; hl.text = "VOLUME";
        var hd = R("Divider", ht); hd.anchorMin = new Vector2(0f, 0f); hd.anchorMax = new Vector2(1f, 0f); hd.pivot = new Vector2(0.5f, 0f); hd.sizeDelta = new Vector2(0f, 6f);
        var hdi = hd.gameObject.AddComponent<Image>(); hdi.sprite = _divider; hdi.raycastTarget = false; if (_divider == null) hdi.color = new Color(Gold.r, Gold.g, Gold.b, 0.5f);

        var ot = R("OptionTemplate", content); ot.sizeDelta = new Vector2(0f, 62f); Fixed(ot.gameObject, 62f);
        var oimg = ot.gameObject.AddComponent<Image>(); oimg.color = new Color(1f, 1f, 1f, 0f);
        ot.gameObject.AddComponent<Button>().targetGraphic = oimg;
        RowGlow(ot, 10f);
        var ol = T("Label", ot, 26f, Dim, FontStyles.Normal); ol.rectTransform.anchorMin = new Vector2(0f, 0f); ol.rectTransform.anchorMax = new Vector2(0.52f, 1f); ol.rectTransform.offsetMin = new Vector2(16f, 4f); ol.rectTransform.offsetMax = new Vector2(-6f, -4f); ol.alignment = TextAlignmentOptions.MidlineLeft; ol.text = "Master Volume";
        var val = R("Value", ot); val.anchorMin = new Vector2(0.52f, 0f); val.anchorMax = new Vector2(1f, 1f); val.offsetMin = new Vector2(0f, 6f); val.offsetMax = new Vector2(-10f, -6f);
        Arrow("Less", val, 0f, 0.12f, "◄");
        Arrow("More", val, 0.88f, 1f, "►");
        var bar = R("Bar", val); bar.anchorMin = new Vector2(0.14f, 0.38f); bar.anchorMax = new Vector2(0.62f, 0.62f); bar.offsetMin = bar.offsetMax = Vector2.zero;
        var bi = bar.gameObject.AddComponent<Image>(); bi.color = new Color(0f, 0f, 0f, 0.55f); bi.raycastTarget = false;
        var bo = bar.gameObject.AddComponent<Outline>(); bo.effectColor = new Color(Gold.r, Gold.g, Gold.b, 0.55f); bo.effectDistance = new Vector2(1f, -1f);
        var fill = R("Fill", bar); fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(0.6f, 1f); fill.offsetMin = new Vector2(2f, 2f); fill.offsetMax = new Vector2(-2f, -2f);
        var fi = fill.gameObject.AddComponent<Image>(); fi.color = new Color(0.86f, 0.64f, 0.30f, 1f); fi.raycastTarget = false;
        var chk = R("Check", val); chk.anchorMin = new Vector2(0.14f, 0.5f); chk.anchorMax = new Vector2(0.14f, 0.5f); chk.pivot = new Vector2(0f, 0.5f); chk.sizeDelta = new Vector2(40f, 40f);
        var ki = chk.gameObject.AddComponent<Image>(); ki.sprite = _pinOff; ki.preserveAspect = true; ki.raycastTarget = false;
        var ks = T("State", chk, 24f, Dim, FontStyles.Italic); ks.rectTransform.anchorMin = new Vector2(1f, 0f); ks.rectTransform.anchorMax = new Vector2(1f, 1f); ks.rectTransform.pivot = new Vector2(0f, 0.5f); ks.rectTransform.anchoredPosition = new Vector2(12f, 0f); ks.rectTransform.sizeDelta = new Vector2(140f, 0f); ks.alignment = TextAlignmentOptions.MidlineLeft; ks.text = "On";
        var ch = T("Choice", val, 24f, Cream, FontStyles.Normal); ch.rectTransform.anchorMin = new Vector2(0.64f, 0f); ch.rectTransform.anchorMax = new Vector2(0.86f, 1f); ch.rectTransform.offsetMin = ch.rectTransform.offsetMax = Vector2.zero; ch.text = "80%";

        // ---- right: what the selected thing does, and the keys
        var desc = T("Description", right, 26f, Cream, FontStyles.Italic); Box(desc.rectTransform, 22f, 130f, 22f, 160f);
        desc.textWrappingMode = TextWrappingModes.Normal; desc.alignment = TextAlignmentOptions.TopLeft; desc.text = "Adjust the overall volume of the game.";
        var hint = T("Hint", right, 19f, Dim, FontStyles.Normal); hint.rectTransform.anchorMin = new Vector2(0f, 0f); hint.rectTransform.anchorMax = new Vector2(1f, 0f); hint.rectTransform.pivot = new Vector2(0.5f, 0f);
        hint.rectTransform.anchoredPosition = new Vector2(0f, 30f); hint.rectTransform.sizeDelta = new Vector2(-40f, 110f); hint.textWrappingMode = TextWrappingModes.Normal; hint.text = "[W/S] Choose   [A/D] Change   [E] Select   [Q] Back";

        root.gameObject.SetActive(false);
        if (!AssetDatabase.IsValidFolder("Assets/Resources/UI/Menu")) AssetDatabase.CreateFolder("Assets/Resources/UI", "Menu");
        PrefabUtility.SaveAsPrefabAssetAndConnect(root.gameObject, PrefabPath, InteractionMode.AutomatedAction);
        Wire(ctl);
        Debug.Log("[SystemPanel] Built " + PrefabPath + " and placed it in the menu.", root);
    }

    // the SYSTEM tab shows the panel and can be chosen
    static void Wire(InGameMenuController ctl)
    {
        var sys = ctl.menuRoot.GetComponentInChildren<SystemPanelUI>(true);
        var mgr = ctl.manager != null ? ctl.manager : ctl.menuRoot.GetComponentInChildren<InGameMenuManager>(true);
        if (mgr != null)
        {
            int i = mgr.FindTab("SYSTEM");
            if (i >= 0) { mgr.tabs[i].panelRoot = sys.gameObject; EditorUtility.SetDirty(mgr); }
        }
        if (!ctl.usableTabs.Exists(t => string.Equals(t, "SYSTEM", System.StringComparison.OrdinalIgnoreCase))) ctl.usableTabs.Add("SYSTEM");
        ctl.systemPanel = sys;
        EditorUtility.SetDirty(ctl);
        EditorSceneManager.MarkSceneDirty(ctl.gameObject.scene);
    }

    // ------------------------------------------------------------------ parts

    static void Load()
    {
        foreach (var f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>()) if (f.name.StartsWith("EBGaramond")) { _font = f; break; }
        var chest = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/Codex/StorageChest.prefab");
        var chestUI = chest != null ? chest.GetComponent<StorageChestUI>() : null;
        _rowOn = chestUI != null ? chestUI.rowActive : null; _rowOff = chestUI != null ? chestUI.rowIdle : null;
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath("Assets/Art/ShopUI/Slot_Glow.png")) if (o is Sprite s) _glow = s;
        _pinOn = Spr("Assets/Resources/UI/Codex/objetive_pin_full.png"); _pinOff = Spr("Assets/Resources/UI/Codex/objetive_pin_empty.png");
        _divider = Spr("Assets/Resources/UI/Codex/divider.png");
    }

    static Sprite Spr(string path) { foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path)) if (o is Sprite s) return s; return null; }

    static Transform FindChild(Transform t, string startsWith)
    {
        foreach (Transform c in t.GetComponentsInChildren<Transform>(true)) if (c.name.Trim().StartsWith(startsWith)) return c;
        return null;
    }

    // an area of the System panel with the frames of one of the Inventory tab's panels (copied in place); its rect is
    // that panel's dark overlay (the inside of the frame); the panel's header text becomes the area's Title
    static RectTransform Area(string name, RectTransform root, Transform src)
    {
        var area = R(name, root);
        Transform overlay = null, frame = null, header = null;
        foreach (Transform c in src)
        {
            string n = c.name.Trim();
            if (n.StartsWith("BackgroundDarkOverlay") && overlay == null) overlay = c;
            else if (n.StartsWith("Panel_Frame")) frame = c;
            else if (n.StartsWith("Header")) header = c;
        }
        // the area covers the overlay
        if (overlay != null) MatchWorld(area, (RectTransform)overlay, root);
        foreach (Transform piece in new[] { overlay, frame, header })
        {
            if (piece == null) continue;
            GameObject copy = Object.Instantiate(piece.gameObject);
            copy.name = piece.name.Trim();
            copy.transform.SetParent(area, false);
            CopyWorld((RectTransform)copy.transform, (RectTransform)piece, area);
            if (piece == frame) for (int i = copy.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(copy.transform.GetChild(i).gameObject);   // only the frame art
            copy.transform.SetAsFirstSibling();
            if (piece == header)
            {
                var t = copy.GetComponentInChildren<TMP_Text>(true);
                if (t != null) { t.name = "Title"; t.transform.SetParent(area, true); t.text = name.ToUpperInvariant(); TextFit.Auto(t, 0.5f); }
            }
        }
        // the frames under the content (order: overlay, frame, header art, then the rest)
        if (overlay != null) area.Find(overlay.name.Trim())?.SetAsFirstSibling();
        return area;
    }

    // places 'r' (child of 'space') exactly over 'src' in the world
    static void MatchWorld(RectTransform r, RectTransform src, RectTransform space)
    {
        var c = new Vector3[4]; src.GetWorldCorners(c);
        Vector2 a = space.InverseTransformPoint(c[0]), b = space.InverseTransformPoint(c[2]);
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.pivot = new Vector2(0.5f, 0.5f);
        Vector2 centreOffset = space.rect.center;
        r.anchoredPosition = (a + b) * 0.5f - centreOffset; r.sizeDelta = b - a;
    }

    static void CopyWorld(RectTransform r, RectTransform src, RectTransform space)
    {
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.pivot = src.pivot;
        r.position = src.position; r.rotation = src.rotation;
        r.sizeDelta = src.rect.size;
        Vector3 sl = src.lossyScale, pl = space.lossyScale;
        r.localScale = new Vector3(sl.x / pl.x, sl.y / pl.y, 1f);
    }

    static RectTransform R(string name, Transform parent) { var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false); return (RectTransform)go.transform; }
    static void Fill(RectTransform r, float x, float y) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(x, y); r.offsetMax = new Vector2(-x, -y); }
    static void Box(RectTransform r, float left, float top, float right, float bottom) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(left, bottom); r.offsetMax = new Vector2(-right, -top); }
    static void Fixed(GameObject go, float h) { var le = go.AddComponent<LayoutElement>(); le.preferredHeight = h; le.minHeight = h; }

    static void RowGlow(RectTransform row, float pad)
    {
        var g = R("Glow", row); g.anchorMin = Vector2.zero; g.anchorMax = Vector2.one; g.offsetMin = new Vector2(-pad, -pad); g.offsetMax = new Vector2(pad, pad);
        var i = g.gameObject.AddComponent<Image>(); i.sprite = _glow; i.type = Image.Type.Sliced; i.color = new Color(1f, 0.82f, 0.45f, 1f); i.raycastTarget = false;
        g.gameObject.AddComponent<UIGlowPulse>();
        g.gameObject.SetActive(false);
    }

    static void Arrow(string name, RectTransform parent, float x0, float x1, string glyph)
    {
        var a = R(name, parent); a.anchorMin = new Vector2(x0, 0f); a.anchorMax = new Vector2(x1, 1f); a.offsetMin = a.offsetMax = Vector2.zero;
        var img = a.gameObject.AddComponent<Image>(); img.color = new Color(1f, 1f, 1f, 0.001f);
        a.gameObject.AddComponent<Button>().targetGraphic = img;
        var t = T("Glyph", a, 22f, Gold, FontStyles.Normal); Fill(t.rectTransform, 0f, 0f); t.text = glyph;
    }

    static TextMeshProUGUI T(string name, Transform parent, float fs, Color c, FontStyles st)
    {
        var r = R(name, parent);
        var t = r.gameObject.AddComponent<TextMeshProUGUI>();
        if (_font != null) t.font = _font;
        t.fontSize = fs; t.enableAutoSizing = true; t.fontSizeMax = fs; t.fontSizeMin = Mathf.Max(12f, fs * 0.55f);
        t.color = c; t.fontStyle = st; t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Ellipsis;
        return t;
    }
}
