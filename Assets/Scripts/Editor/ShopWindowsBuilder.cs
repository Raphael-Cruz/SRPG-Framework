using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tools > SRPG > UI > Build Shop And Forge Windows: the BUY window and the FORGE (upgrade) window on the gothic frame
/// art of Assets/Art/ShopUI (Frame.png / Upgrade_Frame.png, slot.png, Button / Button_Glow, Slot_Glow, CoinIcon).
///   Resources/UI/Shop/ShopWindow.prefab (+ ShopSlot.prefab) - ShopUI; placed in the open scenes in place of the old
///       window (the old one is switched off and renamed "(OLD)", never deleted);
///   Resources/UI/Forge/ForgeUI.prefab - ForgeUI (an older ForgeUI.prefab is kept as "ForgeUI (old).prefab").
/// Every part sits at a fraction of the frame picture (1376 x 768 art), so the window can be resized freely.
/// Texts auto-size to their boxes (English and Portuguese both fit).
/// </summary>
public static class ShopWindowsBuilder
{
    const string Art = "Assets/Art/ShopUI/";
    const string ShopFolder = "Assets/Resources/UI/Shop";
    const string ForgeFolder = "Assets/Resources/UI/Forge";
    const float FW = 1376f, FH = 768f;                 // frame art size
    static readonly Vector2 WindowSize = new Vector2(1720f, 960f);
    static TMP_FontAsset _font;
    static Sprite _frame, _upgFrame, _slot, _btn, _btnGlow, _slotGlow, _coin, _itemBg;
    static readonly Color Gold = new Color(0.93f, 0.78f, 0.47f);
    static readonly Color Cream = new Color(0.95f, 0.89f, 0.75f);
    static readonly Color Dim = new Color(0.70f, 0.65f, 0.57f);

    [MenuItem("Tools/SRPG/UI/Build Shop And Forge Windows")]
    public static void BuildAll()
    {
        PrepareArt();
        Load();
        BuildShop();
        BuildForge();
        PlaceShopInOpenScenes();
    }

    // ------------------------------------------------------------------ art import (sprites; 9-slice borders for the buttons and the glow)

    public static void PrepareArt()
    {
        Sprite(Art + "Frame.png", Vector4.zero);
        Sprite(Art + "Upgrade_Frame.png", Vector4.zero);
        Sprite(Art + "slot.png", Vector4.zero);
        Sprite(Art + "Slot_Glow.png", new Vector4(30, 30, 30, 30));
        Sprite(Art + "Button.png", new Vector4(44, 34, 44, 34));
        Sprite(Art + "Button_Glow.png", new Vector4(44, 34, 44, 34));
    }

    // border = left, bottom, right, top (pixels)
    static void Sprite(string path, Vector4 border)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) { Debug.LogWarning("[ShopWindows] Missing art: " + path); return; }
        bool changed = false;
        if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; changed = true; }
        bool noSlices = ti.spriteImportMode == SpriteImportMode.Multiple && !System.Array.Exists(AssetDatabase.LoadAllAssetsAtPath(path), a => a is UnityEngine.Sprite);
        if (noSlices) { ti.spriteImportMode = SpriteImportMode.Single; changed = true; }   // a replaced picture keeps "Multiple" with no slices
        if (ti.spriteImportMode == SpriteImportMode.Multiple)
        {
            // the slices' borders go through the sprite editor's data (the old 'spritesheet' field does not keep them)
            var fac = new UnityEditor.U2D.Sprites.SpriteDataProviderFactories(); fac.Init();
            var dp = fac.GetSpriteEditorDataProviderFromObject(ti); dp.InitSpriteEditorDataProvider();
            var rects = dp.GetSpriteRects();
            bool diff = false;
            foreach (var r in rects) if (r.border != border) { r.border = border; diff = true; }
            if (diff) { dp.SetSpriteRects(rects); dp.Apply(); changed = true; }
        }
        else
        {
            if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; changed = true; }
            if (ti.spriteBorder != border) { ti.spriteBorder = border; changed = true; }
        }
        if (ti.mipmapEnabled) { ti.mipmapEnabled = false; changed = true; }
        if (ti.alphaIsTransparency == false) { ti.alphaIsTransparency = true; changed = true; }
        if (changed) ti.SaveAndReimport();
    }

    static Sprite S(string file)
    {
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(Art + file)) if (o is Sprite sp) return sp;
        return null;
    }

    static void Load()
    {
        foreach (var f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>()) if (f.name.StartsWith("EBGaramond")) { _font = f; break; }
        _frame = S("Frame.png"); _upgFrame = S("Upgrade_Frame.png"); _slot = S("slot.png"); _btn = S("Button.png"); _btnGlow = S("Button_Glow.png");
        _slotGlow = S("Slot_Glow.png"); _coin = S("CoinIcon.png"); _itemBg = S("ItemBackground.png");
    }

    // ------------------------------------------------------------------ the BUY window

    static void BuildShop()
    {
        if (!AssetDatabase.IsValidFolder(ShopFolder)) AssetDatabase.CreateFolder("Assets/Resources/UI", "Shop");
        string slotPath = ShopFolder + "/ShopSlot.prefab", winPath = ShopFolder + "/ShopWindow.prefab";
        GameObject slotPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(slotPath);
        if (slotPrefab == null) slotPrefab = BuildShopSlot(slotPath);
        if (AssetDatabase.LoadAssetAtPath<GameObject>(winPath) != null) { Debug.Log("[ShopWindows] " + winPath + " exists (kept)."); return; }

        var root = R("ShopWindow", null); root.sizeDelta = WindowSize;
        var ui = root.gameObject.AddComponent<ShopUI>();
        var frame = Img("Frame", root, _frame); Stretch(frame.rectTransform); frame.raycastTarget = true;

        var title = T("Title", root, 46f, Gold, FontStyles.Bold | FontStyles.SmallCaps); P(title.rectTransform, 515, 120, 865, 164); title.text = "Shop";
        var coin = Img("GoldCoin", root, _coin); P(coin.rectTransform, 972, 124, 1020, 160); coin.preserveAspect = true;
        var money = T("CurrentPlayersMoney", root, 36f, Cream, FontStyles.Bold); P(money.rectTransform, 1024, 122, 1134, 162); money.alignment = TextAlignmentOptions.Center; money.text = "950";
        var msg = T("MessageText", root, 28f, new Color(0.95f, 0.55f, 0.42f), FontStyles.Italic); P(msg.rectTransform, 330, 186, 1130, 226); msg.text = "";

        // list
        var listArea = R("ListArea", root); P(listArea, 250, 248, 680, 632);
        listArea.gameObject.AddComponent<RectMask2D>();
        var container = R("Container", listArea);
        container.anchorMin = new Vector2(0, 1); container.anchorMax = new Vector2(1, 1); container.pivot = new Vector2(0.5f, 1); container.offsetMin = container.offsetMax = Vector2.zero;
        var vl = container.gameObject.AddComponent<VerticalLayoutGroup>(); vl.spacing = 8f; vl.padding = new RectOffset(10, 10, 10, 10);
        vl.childControlWidth = true; vl.childControlHeight = false; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
        container.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var sel = Img("Selector", listArea, _slotGlow); sel.type = Image.Type.Sliced; sel.color = new Color(1f, 0.82f, 0.45f, 1f);
        sel.rectTransform.anchorMin = new Vector2(0, 0.5f); sel.rectTransform.anchorMax = new Vector2(1, 0.5f); sel.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        sel.rectTransform.sizeDelta = new Vector2(-12f, SlotHeight() + 34f);   // the glow line hugs the slot's drawn border sel.rectTransform.anchoredPosition = Vector2.zero;
        sel.gameObject.AddComponent<UIGlowPulse>();

        // the selected item (right box)
        var picBg = Img("ItemIconBackground", root, _itemBg); P(picBg.rectTransform, 724, 260, 900, 404);
        var icon = Img("ItemIcon", root, null); P(icon.rectTransform, 740, 272, 884, 392); icon.preserveAspect = true;
        var name = T("ItemName", root, 34f, Gold, FontStyles.Bold); P(name.rectTransform, 914, 264, 1126, 324); name.textWrappingMode = TextWrappingModes.Normal; name.text = "Potion of Healing";
        var desc = T("ItemDescription", root, 26f, Cream, FontStyles.Normal); P(desc.rectTransform, 914, 344, 1126, 504); desc.textWrappingMode = TextWrappingModes.Normal; desc.alignment = TextAlignmentOptions.TopLeft; desc.text = "Restores a moderate amount of health.";
        var priceWord = T("PriceTMP", root, 30f, Gold, FontStyles.Bold | FontStyles.SmallCaps); P(priceWord.rectTransform, 820, 522, 1030, 552); priceWord.characterSpacing = 8f; priceWord.text = "Price";
        var pCoin = Img("CoinIconPrice", root, _coin); P(pCoin.rectTransform, 850, 560, 900, 602); pCoin.preserveAspect = true;
        var pVal = T("PriceValue", root, 44f, Cream, FontStyles.Bold); P(pVal.rectTransform, 906, 556, 1060, 606); pVal.alignment = TextAlignmentOptions.MidlineLeft; pVal.text = "200";

        // buttons on the bottom bar
        var buy = Btn("BuyButton", root, 454, 648, 680, 722, "Buy", out TMP_Text buyLabel);
        var cancel = Btn("CancelButton", root, 724, 648, 950, 722, "Cancel", out TMP_Text cancelLabel);

        var so = new SerializedObject(ui);
        void Set(string f, Object v) { var p = so.FindProperty(f); if (p != null) p.objectReferenceValue = v; else Debug.LogWarning("[ShopWindows] ShopUI has no field " + f); }
        Set("window", root.gameObject); Set("container", container); Set("slotPrefab", slotPrefab); Set("selector", sel); Set("listArea", listArea);
        Set("titleText", title); Set("currentPlayersMoney", money);
        Set("itemIcon", icon); Set("itemName", name); Set("itemDescription", desc); Set("priceTMP", priceWord); Set("coinIcon", pCoin); Set("priceValue", pVal);
        Set("messageText", msg); Set("buyButton", buy); Set("cancelButton", cancel); Set("buyLabel", buyLabel); Set("cancelLabel", cancelLabel);
        var auto = so.FindProperty("autoFitWindow"); if (auto != null) auto.boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo();

        root.gameObject.SetActive(false);
        PrefabUtility.SaveAsPrefabAsset(root.gameObject, winPath);
        Object.DestroyImmediate(root.gameObject);
        Debug.Log("[ShopWindows] Built " + winPath);
    }

    // list width in window units -> the slot keeps the art's proportions
    static float SlotHeight() { float listW = (680f - 250f) / FW * WindowSize.x - 20f; return listW * 99f / 450f; }

    static GameObject BuildShopSlot(string path)
    {
        float h = SlotHeight();
        var root = R("ShopSlot", null); root.sizeDelta = new Vector2(h * 450f / 99f, h);
        var bg = root.gameObject.AddComponent<Image>(); bg.sprite = _slot;
        var le = root.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = h; le.minHeight = h;
        // parts at fractions of the slot art (450 x 99)
        var icon = Img("Icon", root, null); SP(icon.rectTransform, 74, 14, 146, 84); icon.preserveAspect = true;
        var name = T("ItemName", root, 26f, Cream, FontStyles.Normal); SP(name.rectTransform, 160, 14, 322, 84); name.alignment = TextAlignmentOptions.MidlineLeft; name.text = "Potion of Healing";
        var coin = Img("Coin", root, _coin); SP(coin.rectTransform, 328, 26, 356, 58); coin.preserveAspect = true;
        var cost = T("Cost", root, 30f, Cream, FontStyles.Bold); SP(cost.rectTransform, 358, 20, 428, 64); cost.alignment = TextAlignmentOptions.MidlineLeft; cost.text = "200";
        var stock = T("StockTMP", root, 18f, Dim, FontStyles.Italic); SP(stock.rectTransform, 330, 62, 428, 84); stock.alignment = TextAlignmentOptions.MidlineRight; stock.text = "";
        var go = PrefabUtility.SaveAsPrefabAsset(root.gameObject, path);
        Object.DestroyImmediate(root.gameObject);
        return go;
    }

    // the scenes' old shop windows are switched off (renamed "(OLD)") and the new one goes in their place
    public static void PlaceShopInOpenScenes()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ShopFolder + "/ShopWindow.prefab");
        if (prefab == null) return;
        foreach (ShopUI old in Resources.FindObjectsOfTypeAll<ShopUI>())
        {
            if (EditorUtility.IsPersistent(old) || !old.gameObject.scene.IsValid()) continue;
            if (PrefabUtility.GetCorrespondingObjectFromSource(old.gameObject) == prefab) continue;     // already the new one
            if (old.name.EndsWith("(OLD)")) continue;
            Transform parent = old.transform.parent;
            int index = old.transform.GetSiblingIndex();
            old.gameObject.SetActive(false);
            old.name += " (OLD)";
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.transform.SetSiblingIndex(index + 1);
            var rt = (RectTransform)inst.transform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.anchoredPosition = Vector2.zero; rt.sizeDelta = WindowSize;
            inst.SetActive(false);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(inst.scene);
            Debug.Log("[ShopWindows] New shop window placed in " + inst.scene.name + " (old one kept off as '" + old.name + "').", inst);
        }
    }

    // ------------------------------------------------------------------ the FORGE window

    static void BuildForge()
    {
        if (!AssetDatabase.IsValidFolder(ForgeFolder)) AssetDatabase.CreateFolder("Assets/Resources/UI", "Forge");
        string path = ForgeFolder + "/ForgeUI.prefab";
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null)
        {
            if (existing.transform.Find("Forge/Frame") != null) { Debug.Log("[ShopWindows] " + path + " is already the framed forge (kept)."); return; }
            string err = AssetDatabase.MoveAsset(path, ForgeFolder + "/ForgeUI (old).prefab");
            if (!string.IsNullOrEmpty(err)) { Debug.LogWarning("[ShopWindows] Could not keep the old forge prefab: " + err); return; }
        }

        var root = R("ForgeUI", null);
        var canvas = root.gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 30500;
        var scaler = root.gameObject.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
        root.gameObject.AddComponent<GraphicRaycaster>();
        root.gameObject.AddComponent<CanvasGroup>();
        var ui = root.gameObject.AddComponent<ForgeUI>();
        ui.tabActive = _btnGlow; ui.tabIdle = _btn; ui.coinIcon = _coin;
        ui.textOn = Cream; ui.textOff = Dim;

        var dim = R("Dim", root); Stretch(dim); dim.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);

        // ---- services box (Buy / Forge / Leave)
        var svc = R("Services", root); svc.sizeDelta = new Vector2(520f, 400f);
        var svcBg = svc.gameObject.AddComponent<Image>(); svcBg.color = new Color(0.07f, 0.055f, 0.045f, 0.97f);
        var ol = svc.gameObject.AddComponent<Outline>(); ol.effectColor = new Color(0.62f, 0.46f, 0.22f, 0.9f); ol.effectDistance = new Vector2(3f, -3f);
        var st = T("Title", svc, 34f, Gold, FontStyles.Bold | FontStyles.SmallCaps); st.rectTransform.anchoredPosition = new Vector2(0f, 150f); st.rectTransform.sizeDelta = new Vector2(440f, 56f); st.text = "Blacksmith";
        string[] names = { "Buy", "Forge", "Leave" };
        for (int i = 0; i < 3; i++)
        {
            var b = R(names[i], svc); b.anchoredPosition = new Vector2(0f, 50f - i * 96f); b.sizeDelta = new Vector2(340f, 84f);
            var bi = b.gameObject.AddComponent<Image>(); bi.sprite = _btn; bi.type = Image.Type.Sliced;
            b.gameObject.AddComponent<Button>().targetGraphic = bi;
            var g = Img("Glow", b, _slotGlow); g.type = Image.Type.Sliced; g.color = new Color(1f, 0.82f, 0.45f, 1f);
            g.rectTransform.anchorMin = Vector2.zero; g.rectTransform.anchorMax = Vector2.one; g.rectTransform.offsetMin = new Vector2(-20f, -14f); g.rectTransform.offsetMax = new Vector2(20f, 14f);
            g.gameObject.AddComponent<UIGlowPulse>(); g.gameObject.SetActive(false);
            var l = T("Label", b, 32f, Cream, FontStyles.Bold | FontStyles.SmallCaps); Inset(l.rectTransform, 34f, 14f); l.text = names[i];
        }

        // ---- the forge window on Upgrade_Frame
        var forge = R("Forge", root); forge.sizeDelta = WindowSize;
        var fr = Img("Frame", forge, _upgFrame); Stretch(fr.rectTransform); fr.raycastTarget = true;
        var hd = T("Header", forge, 46f, Gold, FontStyles.Bold | FontStyles.SmallCaps); P(hd.rectTransform, 515, 120, 865, 164); hd.text = "Forge";
        var gcoin = Img("GoldCoin", forge, _coin); P(gcoin.rectTransform, 972, 124, 1020, 160); gcoin.preserveAspect = true;
        var gold = T("Gold", forge, 36f, Cream, FontStyles.Bold); P(gold.rectTransform, 1024, 122, 1134, 162); gold.text = "950";
        var hint = T("Hint", forge, 24f, Dim, FontStyles.Normal); P(hint.rectTransform, 300, 770, 1076, 800); hint.text = "[W/S] Choose   [A/D] Tab   [E] Confirm   [Q] Back";

        // left: the party's pieces
        var pieces = R("Pieces", forge); P(pieces, 250, 248, 680, 632);
        var plist = List("List", pieces, 8f);
        var prow = ForgeSlot("RowTemplate", plist);
        var empty = T("Empty", pieces, 26f, Dim, FontStyles.Italic); Inset(empty.rectTransform, 30f, 120f); empty.textWrappingMode = TextWrappingModes.Normal; empty.text = "The party has no equipment to work on.";

        // the tabs (strip under the title) and the work panes (right box)
        var work = R("Work", forge); Stretch(work);
        TabBtn("TabReforge", work, 330, 184, 510, 228, "Reforge");
        TabBtn("TabWorkshop", work, 520, 184, 700, 228, "Workshop");

        var rf = R("Reforge", work); Stretch(rf);
        PieceLine("From", rf, 722, 252, 1130, 306);
        var arrow = T("Arrow", rf, 34f, Gold, FontStyles.Bold); P(arrow.rectTransform, 900, 304, 950, 328); arrow.text = "→"; arrow.rectTransform.localEulerAngles = new Vector3(0f, 0f, -90f);
        PieceLine("To", rf, 722, 326, 1130, 380);
        var note = T("Note", rf, 22f, Gold, FontStyles.Italic); P(note.rectTransform, 726, 382, 1126, 406); note.textWrappingMode = TextWrappingModes.Normal; note.text = "";

        var ws = R("Workshop", work); Stretch(ws);
        var inst = T("Installed", ws, 23f, Gold, FontStyles.Italic); P(inst.rectTransform, 726, 252, 1126, 278); inst.text = "Installed: none";
        var ulist = List("List", ws, 6f);
        P((RectTransform)ulist.parent.parent, 722, 280, 1130, 406);
        var urow = R("RowTemplate", ulist); urow.sizeDelta = new Vector2(0f, 110f);
        var uimg = urow.gameObject.AddComponent<Image>(); uimg.color = new Color(0f, 0f, 0f, 0.35f);
        urow.gameObject.AddComponent<Button>().targetGraphic = uimg;
        var ule = urow.gameObject.AddComponent<LayoutElement>(); ule.preferredHeight = 110f; ule.minHeight = 110f;
        RowGlow(urow, 20f, 20f);
        var un = T("Name", urow, 26f, Cream, FontStyles.Bold); TopLeft(un.rectTransform, 16f, -4f, -16f, 32f); un.alignment = TextAlignmentOptions.MidlineLeft; un.text = "Serrated Edge";
        var ue = T("Effect", urow, 20f, Dim, FontStyles.Normal); TopLeft(ue.rectTransform, 16f, -38f, -16f, 66f); ue.alignment = TextAlignmentOptions.TopLeft; ue.textWrappingMode = TextWrappingModes.Normal; ue.text = "Crit +10%, Hit -5%";
        var wn = T("Note", ws, 22f, Dim, FontStyles.Italic); P(wn.rectTransform, 726, 300, 1126, 400); wn.textWrappingMode = TextWrappingModes.Normal; wn.text = "";
        ws.gameObject.SetActive(false);

        // the preview + cost (right box, lower half) and the buttons
        var pv = R("Preview", forge); Stretch(pv);
        var diff = T("Diff", pv, 25f, Cream, FontStyles.Normal); P(diff.rectTransform, 730, 412, 1126, 522); diff.textWrappingMode = TextWrappingModes.Normal; diff.alignment = TextAlignmentOptions.TopLeft; diff.text = "Damage  1~8  →  2~10\nHit  +0%  →  +5%";
        var costs = R("Costs", pv); P(costs, 730, 528, 1126, 612);
        var cvl = costs.gameObject.AddComponent<VerticalLayoutGroup>(); cvl.spacing = 2f; cvl.childAlignment = TextAnchor.UpperLeft;
        cvl.childControlWidth = true; cvl.childControlHeight = false; cvl.childForceExpandWidth = true; cvl.childForceExpandHeight = false;
        var crow = R("CostTemplate", costs); crow.sizeDelta = new Vector2(0f, 33f);
        var cle = crow.gameObject.AddComponent<LayoutElement>(); cle.preferredHeight = 33f; cle.minHeight = 33f;
        var ci = Img("Icon", crow, null); ci.rectTransform.anchorMin = ci.rectTransform.anchorMax = new Vector2(0f, 0.5f); ci.rectTransform.pivot = new Vector2(0f, 0.5f); ci.rectTransform.sizeDelta = new Vector2(30f, 30f); ci.preserveAspect = true;
        var ct = T("Text", crow, 23f, Cream, FontStyles.Normal); TopLeft(ct.rectTransform, 40f, 0f, 0f, 33f); ct.alignment = TextAlignmentOptions.MidlineLeft; ct.text = "Carbon Steel Ingot  1 / 2";
        var msg = T("Message", pv, 26f, new Color(0.95f, 0.55f, 0.42f), FontStyles.Italic); P(msg.rectTransform, 712, 186, 1130, 226); msg.text = "";
        Btn("Confirm", pv, 454, 648, 680, 722, "Confirm", out _);
        Btn("Back", pv, 724, 648, 950, 722, "Back", out _);

        forge.gameObject.SetActive(false);
        PrefabUtility.SaveAsPrefabAsset(root.gameObject, path);
        Object.DestroyImmediate(root.gameObject);
        Debug.Log("[ShopWindows] Built " + path);
    }

    static RectTransform ForgeSlot(string name, RectTransform content)
    {
        float h = SlotHeight();
        var r = R(name, content); r.sizeDelta = new Vector2(0f, h);
        var img = r.gameObject.AddComponent<Image>(); img.sprite = _slot;
        r.gameObject.AddComponent<Button>().targetGraphic = img;
        var le = r.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = h; le.minHeight = h;
        RowGlow(r, -6f, 16f);
        var icon = Img("Icon", r, null); SP(icon.rectTransform, 74, 14, 146, 84); icon.preserveAspect = true;
        var n = T("Name", r, 25f, Cream, FontStyles.Normal); SP(n.rectTransform, 160, 14, 380, 52); n.alignment = TextAlignmentOptions.BottomLeft; n.text = "Carbon Steel Longsword";
        var o = T("Owner", r, 19f, Dim, FontStyles.Italic); SP(o.rectTransform, 160, 54, 380, 82); o.alignment = TextAlignmentOptions.TopLeft; o.text = "Ivar - equipped";
        var t = T("Tier", r, 26f, Gold, FontStyles.Bold); SP(t.rectTransform, 384, 26, 424, 64); t.text = "T2";
        var u = T("Upgrade", r, 24f, new Color(0.55f, 0.88f, 0.45f), FontStyles.Bold); SP(u.rectTransform, 384, 60, 424, 86); u.text = "+";
        return r;
    }

    // padX / padY: how far the glow rect goes OUT of the row (negative = in); the glow's line sits 22 px inside its rect
    static void RowGlow(RectTransform row, float padX, float padY)
    {
        var g = Img("Glow", row, _slotGlow); g.type = Image.Type.Sliced; g.color = new Color(1f, 0.82f, 0.45f, 1f); g.raycastTarget = false;
        g.rectTransform.anchorMin = Vector2.zero; g.rectTransform.anchorMax = Vector2.one; g.rectTransform.offsetMin = new Vector2(-padX, -padY); g.rectTransform.offsetMax = new Vector2(padX, padY);
        g.gameObject.AddComponent<UIGlowPulse>();
        g.gameObject.SetActive(false);
    }

    static void PieceLine(string name, Transform parent, float x0, float y0, float x1, float y1)
    {
        var p = R(name, parent); P(p, x0, y0, x1, y1);
        var bg = p.gameObject.AddComponent<Image>(); bg.color = new Color(0f, 0f, 0f, 0.3f); bg.raycastTarget = false;
        var i = Img("Icon", p, null); i.rectTransform.anchorMin = new Vector2(0f, 0f); i.rectTransform.anchorMax = new Vector2(0f, 1f); i.rectTransform.pivot = new Vector2(0f, 0.5f);
        i.rectTransform.offsetMin = new Vector2(8f, 6f); i.rectTransform.offsetMax = new Vector2(8f + 58f, -6f); i.preserveAspect = true;
        var n = T("Name", p, 27f, Cream, FontStyles.Bold); n.rectTransform.anchorMin = new Vector2(0f, 0.45f); n.rectTransform.anchorMax = new Vector2(1f, 1f); n.rectTransform.offsetMin = new Vector2(78f, 0f); n.rectTransform.offsetMax = new Vector2(-8f, -2f); n.alignment = TextAlignmentOptions.BottomLeft; n.text = "Pig-Iron Longsword";
        var d = T("Detail", p, 21f, Gold, FontStyles.Italic); d.rectTransform.anchorMin = new Vector2(0f, 0f); d.rectTransform.anchorMax = new Vector2(1f, 0.45f); d.rectTransform.offsetMin = new Vector2(78f, 2f); d.rectTransform.offsetMax = new Vector2(-8f, 0f); d.alignment = TextAlignmentOptions.TopLeft; d.text = "Tier 1 - Pig-Iron";
    }

    static void TabBtn(string name, Transform parent, float x0, float y0, float x1, float y1, string label)
    {
        var b = R(name, parent); P(b, x0, y0, x1, y1);
        var img = b.gameObject.AddComponent<Image>(); img.sprite = _btn; img.type = Image.Type.Sliced;
        b.gameObject.AddComponent<Button>().targetGraphic = img;
        var l = T("Label", b, 26f, Cream, FontStyles.Bold | FontStyles.SmallCaps); Inset(l.rectTransform, 26f, 6f); l.text = label;
    }

    static Button Btn(string name, Transform parent, float x0, float y0, float x1, float y1, string label, out TMP_Text labelText)
    {
        var b = R(name, parent); P(b, x0, y0, x1, y1);
        var img = b.gameObject.AddComponent<Image>(); img.sprite = _btn; img.type = Image.Type.Sliced;
        var btn = b.gameObject.AddComponent<Button>(); btn.targetGraphic = img;
        var vis = b.gameObject.AddComponent<MenuButtonVisual>(); vis.SetSprites(_btn, _btnGlow != null ? _btnGlow : _btn);
        labelText = T("Label", b, 34f, Cream, FontStyles.Bold | FontStyles.SmallCaps); Inset(labelText.rectTransform, 40f, 16f); labelText.text = label;
        return btn;
    }

    static RectTransform List(string name, Transform parent, float spacing)
    {
        var l = R(name, parent); Stretch(l);
        var sr = l.gameObject.AddComponent<ScrollRect>(); sr.horizontal = false; sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 30f;
        var vp = R("Viewport", l); Stretch(vp); vp.gameObject.AddComponent<RectMask2D>();
        var vimg = vp.gameObject.AddComponent<Image>(); vimg.color = new Color(0f, 0f, 0f, 0.001f);
        var c = R("Content", vp); c.anchorMin = new Vector2(0f, 1f); c.anchorMax = new Vector2(1f, 1f); c.pivot = new Vector2(0.5f, 1f); c.offsetMin = c.offsetMax = Vector2.zero;
        var vl = c.gameObject.AddComponent<VerticalLayoutGroup>(); vl.spacing = spacing; vl.padding = new RectOffset(18, 18, 16, 16);
        vl.childControlWidth = true; vl.childControlHeight = false; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
        c.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        sr.viewport = vp; sr.content = c;
        return c;
    }

    // ------------------------------------------------------------------ helpers

    static RectTransform R(string name, Transform parent) { var go = new GameObject(name, typeof(RectTransform)); if (parent != null) go.transform.SetParent(parent, false); return (RectTransform)go.transform; }
    static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
    static void Inset(RectTransform r, float x, float y) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(x, y); r.offsetMax = new Vector2(-x, -y); }
    static void TopLeft(RectTransform r, float left, float top, float right, float h) { r.anchorMin = new Vector2(0f, 1f); r.anchorMax = new Vector2(1f, 1f); r.pivot = new Vector2(0.5f, 1f); r.offsetMin = new Vector2(left, top - h); r.offsetMax = new Vector2(right, top); }

    // a box given in pixels of the frame art (x0, y0 = top-left; y down)
    static void P(RectTransform r, float x0, float y0, float x1, float y1)
    {
        r.anchorMin = new Vector2(x0 / FW, 1f - y1 / FH); r.anchorMax = new Vector2(x1 / FW, 1f - y0 / FH);
        r.offsetMin = r.offsetMax = Vector2.zero;
    }
    // a box given in pixels of the slot art (450 x 99)
    static void SP(RectTransform r, float x0, float y0, float x1, float y1)
    {
        r.anchorMin = new Vector2(x0 / 450f, 1f - y1 / 99f); r.anchorMax = new Vector2(x1 / 450f, 1f - y0 / 99f);
        r.offsetMin = r.offsetMax = Vector2.zero;
    }

    static Image Img(string name, Transform parent, Sprite sp)
    {
        var r = R(name, parent); var i = r.gameObject.AddComponent<Image>(); i.sprite = sp; i.raycastTarget = false;
        if (sp == null) i.color = Color.white;
        return i;
    }

    static TextMeshProUGUI T(string name, Transform parent, float fs, Color c, FontStyles st)
    {
        var r = R(name, parent);
        var t = r.gameObject.AddComponent<TextMeshProUGUI>();
        if (_font != null) t.font = _font;
        t.fontSize = fs; t.enableAutoSizing = true; t.fontSizeMax = fs; t.fontSizeMin = Mathf.Max(12f, fs * 0.5f);
        t.color = c; t.fontStyle = st; t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Ellipsis;
        return t;
    }
}
