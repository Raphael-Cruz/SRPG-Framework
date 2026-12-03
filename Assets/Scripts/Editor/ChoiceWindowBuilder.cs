using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using InGameMenu.UI;

/// <summary>
/// Tools > SRPG > UI > Build Choice Windows: the same choice window (Art/InGameMenu/confirmation_frame + the gold-lit
/// option rows, only buttons inside) for every "pick one" box:
///   Resources/UI/Menu/ItemActionMenu   - the inventory's Equip / Trade / Store / Cancel (ItemActionPopup);
///   Resources/UI/Common/ConfirmPopup   - yes / no questions, e.g. "Sleep until tomorrow?" (ConfirmPopupUI);
///   Resources/UI/Forge/ForgeUI > Services - the blacksmith's Buy / Forge / Leave (ForgeUI).
/// A prefab it replaces is kept beside it as "... (old).prefab". Texts auto-size inside the buttons (EN and PT).
/// </summary>
public static class ChoiceWindowBuilder
{
    const string FramePath = "Assets/Art/InGameMenu/confirmation_frame.png";
    const float Width = 380f, RowH = 72f;
    static TMP_FontAsset _font;
    static Sprite _frame, _rowOn, _rowOff, _glow;
    static readonly Color Cream = new Color(0.95f, 0.89f, 0.75f);
    static readonly Color Dim = new Color(0.72f, 0.66f, 0.56f);

    [MenuItem("Tools/SRPG/UI/Build Choice Windows")]
    public static void BuildAll()
    {
        PrepareFrame();
        Load();
        BuildItemActions();
        BuildConfirm();
        BuildForgeServices();
        AssetDatabase.SaveAssets();
    }

    // the frame picture: one sprite cut to the drawn frame (the picture has wide empty margins), 9-sliced so the
    // window can be as tall as its buttons need
    public static void PrepareFrame()
    {
        var ti = AssetImporter.GetAtPath(FramePath) as TextureImporter;
        if (ti == null) { Debug.LogWarning("[ChoiceWindow] Missing " + FramePath); return; }
        if (ti.textureType != TextureImporterType.Sprite || ti.spriteImportMode != SpriteImportMode.Multiple)
        {
            ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Multiple;
            ti.mipmapEnabled = false; ti.alphaIsTransparency = true;
            ti.SaveAndReimport();
        }
        var fac = new UnityEditor.U2D.Sprites.SpriteDataProviderFactories(); fac.Init();
        var dp = fac.GetSpriteEditorDataProviderFromObject(ti); dp.InitSpriteEditorDataProvider();
        var rects = dp.GetSpriteRects();
        var want = new Rect(325f, 70f, 580f, 756f);                // the drawn frame (bottom-left origin)
        var border = new Vector4(48f, 70f, 48f, 82f);              // left, bottom, right, top: the corners and the top ornament
        if (rects.Length == 1 && rects[0].rect == want && rects[0].border == border) return;
        var r = rects.Length > 0 ? rects[0] : new UnityEditor.SpriteRect { spriteID = GUID.Generate() };
        r.name = "confirmation_frame"; r.rect = want; r.border = border; r.alignment = SpriteAlignment.Center; r.pivot = new Vector2(0.5f, 0.5f);
        dp.SetSpriteRects(new[] { r });
        dp.Apply();
        ti.SaveAndReimport();
    }

    static void Load()
    {
        foreach (var f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>()) if (f.name.StartsWith("EBGaramond")) { _font = f; break; }
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(FramePath)) if (o is Sprite s) _frame = s;
        var chest = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/Codex/StorageChest.prefab");
        var chestUI = chest != null ? chest.GetComponent<StorageChestUI>() : null;
        _rowOn = chestUI != null ? chestUI.rowActive : null; _rowOff = chestUI != null ? chestUI.rowIdle : null;
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath("Assets/Art/ShopUI/Slot_Glow.png")) if (o is Sprite s) _glow = s;
    }

    static bool KeepOld(string path)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) return true;
        string old = path.Replace(".prefab", " (old).prefab");
        if (AssetDatabase.LoadAssetAtPath<GameObject>(old) != null) { Debug.LogWarning("[ChoiceWindow] " + old + " already exists - " + path + " was not rebuilt."); return false; }
        string err = AssetDatabase.MoveAsset(path, old);
        if (!string.IsNullOrEmpty(err)) { Debug.LogWarning("[ChoiceWindow] " + err); return false; }
        return true;
    }

    // ------------------------------------------------------------------ the parts

    // the framed panel: buttons stacked, the frame grows with them
    static RectTransform Panel(Transform parent, float width)
    {
        var p = R("Panel", parent); p.sizeDelta = new Vector2(width, 0f);
        var img = p.gameObject.AddComponent<Image>(); img.sprite = _frame; img.type = Image.Type.Sliced; img.raycastTarget = true;
        if (_frame == null) img.color = new Color(0.12f, 0.04f, 0.04f, 0.97f);
        var v = p.gameObject.AddComponent<VerticalLayoutGroup>(); v.padding = new RectOffset(40, 40, 62, 50); v.spacing = 14f;
        v.childAlignment = TextAnchor.UpperCenter;
        v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
        p.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        return p;
    }

    static RectTransform Option(string name, Transform parent, string label)
    {
        var o = R(name, parent);
        var img = o.gameObject.AddComponent<Image>(); img.sprite = _rowOff; if (_rowOff == null) img.color = new Color(1f, 1f, 1f, 0.08f);
        o.gameObject.AddComponent<Button>().targetGraphic = img;
        var le = o.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = RowH; le.minHeight = RowH;
        var g = R("Glow", o); g.anchorMin = Vector2.zero; g.anchorMax = Vector2.one; g.offsetMin = new Vector2(-14f, -14f); g.offsetMax = new Vector2(14f, 14f);
        var gi = g.gameObject.AddComponent<Image>(); gi.sprite = _glow; gi.type = Image.Type.Sliced; gi.color = new Color(1f, 0.82f, 0.45f, 1f); gi.raycastTarget = false;
        g.gameObject.AddComponent<UIGlowPulse>();
        g.gameObject.SetActive(false);
        var t = T("Label", o, 30f, Cream, FontStyles.Bold | FontStyles.SmallCaps);
        var tr = t.rectTransform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = new Vector2(38f, 8f); tr.offsetMax = new Vector2(-38f, -8f);
        t.text = label;
        return o;
    }

    // ------------------------------------------------------------------ inventory: Equip / Trade / Store / Cancel

    static void BuildItemActions()
    {
        string path = "Assets/Resources/UI/Menu/ItemActionMenu.prefab";
        var cur = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (cur != null && cur.transform.Find("Panel/Title") == null) { Debug.Log("[ChoiceWindow] " + path + " is already the framed one (kept)."); return; }
        if (!KeepOld(path)) return;
        var root = R("ItemActionMenu", null); root.sizeDelta = new Vector2(100f, 100f);
        var art = root.gameObject.AddComponent<ItemActionMenuArt>(); art.rowActive = _rowOn; art.rowIdle = _rowOff; art.textOn = Cream; art.textOff = Dim;
        var panel = Panel(root, Width); panel.pivot = new Vector2(0f, 1f);
        Option("Option", panel, "Equip");
        PrefabUtility.SaveAsPrefabAsset(root.gameObject, path);
        Object.DestroyImmediate(root.gameObject);
        Debug.Log("[ChoiceWindow] Built " + path);
    }

    // ------------------------------------------------------------------ yes / no questions

    static void BuildConfirm()
    {
        string path = "Assets/Resources/UI/Common/ConfirmPopup.prefab";
        var cur = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (cur != null && cur.transform.Find("Panel/Yes/Glow") != null) { Debug.Log("[ChoiceWindow] " + path + " is already the framed one (kept)."); return; }
        if (!KeepOld(path)) return;
        var root = R("ConfirmPopup", null);
        var canvas = root.gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 30800;
        var scaler = root.gameObject.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
        root.gameObject.AddComponent<GraphicRaycaster>();
        root.gameObject.AddComponent<CanvasGroup>();
        var ui = root.gameObject.AddComponent<ConfirmPopupUI>();
        ui.selectedSprite = _rowOn; ui.idleSprite = _rowOff; ui.labelSelected = new Color(1f, 0.92f, 0.70f); ui.labelIdle = Dim;
        var dim = R("Dim", root); dim.anchorMin = Vector2.zero; dim.anchorMax = Vector2.one; dim.offsetMin = dim.offsetMax = Vector2.zero;
        var di = dim.gameObject.AddComponent<Image>(); di.color = new Color(0f, 0f, 0f, 0.45f);
        var panel = Panel(root, 460f);
        var q = T("Question", panel, 30f, Cream, FontStyles.Normal); q.textWrappingMode = TextWrappingModes.Normal; q.text = "Sleep until tomorrow?";
        var qle = q.gameObject.AddComponent<LayoutElement>(); qle.minHeight = 50f; qle.preferredHeight = 90f;
        Option("Yes", panel, "Yes");
        Option("No", panel, "No");
        PrefabUtility.SaveAsPrefabAsset(root.gameObject, path);
        Object.DestroyImmediate(root.gameObject);
        Debug.Log("[ChoiceWindow] Built " + path);
    }

    // ------------------------------------------------------------------ the blacksmith: Buy / Forge / Leave

    static void BuildForgeServices()
    {
        string path = "Assets/Resources/UI/Forge/ForgeUI.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) return;
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var old = root.transform.Find("Services");
            if (old != null && old.GetComponent<VerticalLayoutGroup>() != null) { Debug.Log("[ChoiceWindow] Forge services already framed (kept)."); return; }
            int index = old != null ? old.GetSiblingIndex() : 1;
            if (old != null) Object.DestroyImmediate(old.gameObject);     // the generated box of ForgeUIBuilder / ShopWindowsBuilder
            var panel = Panel(root.transform, Width); panel.name = "Services";
            panel.SetSiblingIndex(index);
            Option("Buy", panel, "Buy"); Option("Forge", panel, "Forge"); Option("Leave", panel, "Leave");
            // (ForgeUI keeps rowActive empty: the forge rows light up with their Glow child, not by swapping sprites)
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Debug.Log("[ChoiceWindow] Forge services rebuilt in " + path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // ------------------------------------------------------------------ helpers

    static RectTransform R(string name, Transform parent) { var go = new GameObject(name, typeof(RectTransform)); if (parent != null) go.transform.SetParent(parent, false); return (RectTransform)go.transform; }

    static TextMeshProUGUI T(string name, Transform parent, float fs, Color c, FontStyles st)
    {
        var r = R(name, parent);
        var t = r.gameObject.AddComponent<TextMeshProUGUI>();
        if (_font != null) t.font = _font;
        t.fontSize = fs; t.enableAutoSizing = true; t.fontSizeMax = fs; t.fontSizeMin = Mathf.Max(14f, fs * 0.55f);
        t.color = c; t.fontStyle = st; t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Ellipsis;
        return t;
    }
}
