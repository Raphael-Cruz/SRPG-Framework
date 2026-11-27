using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tools > SRPG > UI > Build Save Diary: makes Resources/UI/Codex/SaveDiary from the QUEST CODEX prefab as it is
/// now (same frame, header, day medal, hint and CLOSE - with your edits), replacing the quest parts with two tabs
/// (SAVE / LOAD) and the 12 save slots. An existing diary prefab is kept (delete it to make it again).
/// </summary>
public static class SaveDiaryBuilder
{
    const string Codex = "Assets/Resources/UI/Codex/QuestCodex.prefab";
    const string PrefabPath = "Assets/Resources/UI/Codex/SaveDiary.prefab";

    [MenuItem("Tools/SRPG/UI/Build Save Diary")]
    public static void Build() => Build(false);

    public static void Build(bool replace)
    {
        if (File.Exists(PrefabPath) && !replace) { Debug.Log("[SaveDiaryBuilder] " + PrefabPath + " exists (delete it to rebuild)."); return; }
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(Codex);
        if (src == null) { Debug.LogError("[SaveDiaryBuilder] The quest codex prefab is missing."); return; }

        GameObject root = Object.Instantiate(src);
        root.name = "SaveDiary";
        var codex = root.GetComponent<QuestCodexUI>();
        Sprite active = codex.rowActive, idle = codex.rowIdle;
        Object.DestroyImmediate(codex);
        var ui = root.AddComponent<SaveDiaryUI>();
        ui.slotActive = active; ui.slotIdle = idle;

        Transform panel = root.transform.Find("Panel");
        foreach (string n in new[] { "List", "Divider", "Detail", "Empty", "Deploy" })
        { var t = panel.Find(n); if (t != null) Object.DestroyImmediate(t.gameObject); }

        // two tabs: SAVE / LOAD
        Transform tabs = panel.Find("Tabs");
        foreach (string n in new[] { "Main", "Side", "Done" }) { var t = tabs.Find(n); if (t != null) Object.DestroyImmediate(t.gameObject); }
        var save = (RectTransform)tabs.Find("All"); save.name = "Save";
        save.anchoredPosition = new Vector2(24f, save.anchoredPosition.y); save.sizeDelta = new Vector2(150f, save.sizeDelta.y);
        save.GetComponentInChildren<TMP_Text>().text = "SALVAR";
        var load = (RectTransform)Object.Instantiate(save.gameObject, tabs).transform; load.name = "Load";
        load.anchoredPosition = new Vector2(184f, save.anchoredPosition.y); load.sizeDelta = new Vector2(176f, save.sizeDelta.y);
        load.GetComponentInChildren<TMP_Text>().text = "CARREGAR";
        var arrowR = (RectTransform)tabs.Find("ArrowRight"); if (arrowR != null) arrowR.anchoredPosition = new Vector2(364f, arrowR.anchoredPosition.y);

        TMP_FontAsset font = panel.Find("Header").GetComponent<TMP_Text>().font;
        var header = panel.Find("Header").GetComponent<TMP_Text>(); header.text = "DIÁRIO";

        // the 12 slots, two columns
        var slots = new GameObject("Slots", typeof(RectTransform)).GetComponent<RectTransform>();
        slots.SetParent(panel, false);
        Box(slots, 180, 190, 1010, 458);
        for (int i = 0; i < SaveSystem.SlotCount; i++)
        {
            int col = i % 2, row = i / 2;
            var s = new GameObject("Slot" + (i + 1).ToString("00"), typeof(RectTransform)).GetComponent<RectTransform>();
            s.SetParent(slots, false);
            Box(s, col * 513, row * 76, 497, 72);
            var img = s.gameObject.AddComponent<Image>(); img.sprite = idle; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 3.4f;
            var b = s.gameObject.AddComponent<Button>(); b.targetGraphic = img; b.transition = Selectable.Transition.None;
            var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
            var num = Text("Number", s, font, 26f, new Color(0.86f, 0.66f, 0.38f), FontStyles.Bold, TextAlignmentOptions.Center);
            Box(num.rectTransform, 30, 10, 54, 52); num.text = (i + 1).ToString("00");
            var title = Text("Title", s, font, 22f, new Color(0.94f, 0.88f, 0.74f), FontStyles.Bold, TextAlignmentOptions.BottomLeft);
            Box(title.rectTransform, 92, 8, 250, 30); title.text = "Os Saqueadores da Montanha";
            var date = Text("Date", s, font, 14f, new Color(0.70f, 0.67f, 0.60f), FontStyles.Normal, TextAlignmentOptions.BottomRight);
            Box(date.rectTransform, 340, 10, 120, 26); date.text = "25/11/2026  21:40";
            var info = Text("Info", s, font, 15f, new Color(0.78f, 0.74f, 0.66f), FontStyles.Normal, TextAlignmentOptions.TopLeft);
            Box(info.rectTransform, 92, 38, 370, 24); info.text = "DIA 3  ·  Ivar Nv 4  ·  02:15";
            var empty = Text("Empty", s, font, 20f, new Color(0.55f, 0.53f, 0.48f), FontStyles.Italic, TextAlignmentOptions.Center);
            Box(empty.rectTransform, 92, 8, 370, 56); empty.text = "- Vazio -";
            empty.gameObject.SetActive(false);
        }

        var hint = panel.Find("Hint")?.GetComponent<TMP_Text>();
        if (hint != null) hint.text = "[WASD] Escolher   [Z/C] Salvar / Carregar   [X] Apagar   [Q] Voltar";

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log("[SaveDiaryBuilder] " + PrefabPath + " built.");
    }

    // ------------------------------------------------------------------ the open book

    const string BookPath = "Assets/Resources/UI/Codex/book.png";

    /// <summary>
    /// Puts the 12 slots on the open book (book.png) inside the existing diary prefab: the book in the frame, six slots
    /// on each page, each slot with its number, a picture (SaveDiaryUI.slotPicture), the title, the date and the info line.
    /// Everything else in the prefab (frame, header, tabs, day medal, hint, CLOSE) is left as it is.
    /// </summary>
    [MenuItem("Tools/SRPG/UI/Save Diary - Book Layout")]
    public static void BookLayout()
    {
        var imp = (TextureImporter)AssetImporter.GetAtPath(BookPath);
        if (imp == null) { Debug.LogError("[SaveDiaryBuilder] " + BookPath + " is missing."); return; }
        if (imp.textureType != TextureImporterType.Sprite)
        {
            imp.textureType = TextureImporterType.Sprite; imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true; imp.mipmapEnabled = false; imp.maxTextureSize = 2048;
            imp.SaveAndReimport();
        }
        Sprite book = AssetDatabase.LoadAssetAtPath<Sprite>(BookPath);

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            Transform panel = root.transform.Find("Panel");

            // the book, behind the slots: it fills the frame (the hint and CLOSE sit on its bottom edge)
            Transform bt = panel.Find("Book");
            var bookRect = bt != null ? (RectTransform)bt : new GameObject("Book", typeof(RectTransform)).GetComponent<RectTransform>();
            bookRect.SetParent(panel, false);
            Box(bookRect, 158, 160, 1060, 500);
            foreach (string front in new[] { "Hint", "Close" }) { var f = panel.Find(front); if (f != null) f.SetAsLastSibling(); }   // drawn over the book's edge
            var bookImg = bookRect.GetComponent<Image>();
            if (bookImg == null) bookImg = bookRect.gameObject.AddComponent<Image>();
            bookImg.sprite = book; bookImg.raycastTarget = false; bookImg.color = Color.white;
            Transform slotsT = panel.Find("Slots");
            if (bookRect.GetSiblingIndex() > slotsT.GetSiblingIndex()) bookRect.SetSiblingIndex(slotsT.GetSiblingIndex());   // behind the slots

            // the filled slot's frame (slot_save with the black outside made clear): 9-sliced so the picture on the
            // left and the sketch on the right keep their shape and only the paper in the middle stretches
            var ui = root.GetComponent<SaveDiaryUI>();
            ui.filledHeight = 118f; ui.emptyHeight = 46f; ui.rowGap = 6f; ui.plateMultiplier = 5f;
            var filledImp = (TextureImporter)AssetImporter.GetAtPath(FilledPath);
            if (filledImp != null)
            {
                filledImp.textureType = TextureImporterType.Sprite; filledImp.spriteImportMode = SpriteImportMode.Single;
                filledImp.alphaIsTransparency = true; filledImp.mipmapEnabled = false; filledImp.maxTextureSize = 2048;
                filledImp.spriteBorder = new Vector4(490, 40, 622, 40);   // left, bottom, right, top
                filledImp.SaveAndReimport();
                ui.slotFilled = AssetDatabase.LoadAssetAtPath<Sprite>(FilledPath);
            }

            // six slots on each page; their heights are set while the diary is open (a filled slot is taller)
            var slots = (RectTransform)slotsT;
            Box(slots, 273, 214, 843, 380);
            for (int i = 0; i < SaveSystem.SlotCount; i++)
            {
                var s = (RectTransform)slots.Find("Slot" + (i + 1).ToString("00"));
                if (s == null) continue;
                Box(s, (i % 2) * 448, (i / 2) * 70, 395, 60);
                var img = s.GetComponent<Image>(); if (img != null) img.pixelsPerUnitMultiplier = 3.4f;

                // the number's badge (a filled slot): a dark square on the frame's corner
                var badge = (RectTransform)s.Find("Badge");
                if (badge == null)
                {
                    badge = new GameObject("Badge", typeof(RectTransform)).GetComponent<RectTransform>(); badge.SetParent(s, false);
                    var bi = badge.gameObject.AddComponent<Image>(); bi.color = new Color(0.10f, 0.08f, 0.06f, 0.95f); bi.raycastTarget = false;
                    var ol = badge.gameObject.AddComponent<Outline>(); ol.effectColor = new Color(0.86f, 0.70f, 0.38f, 0.9f); ol.effectDistance = new Vector2(1.5f, -1.5f);
                }
                Stretch(badge, 0.012f, 0.70f, 0.10f, 0.97f);
                // the save's own picture, over the frame's picture window (empty until SaveDiaryUI.slotPicture is set)
                var pic = (RectTransform)s.Find("Picture");
                if (pic == null)
                {
                    pic = new GameObject("Picture", typeof(RectTransform)).GetComponent<RectTransform>(); pic.SetParent(s, false);
                    pic.gameObject.AddComponent<Image>();
                    var art = new GameObject("Art", typeof(RectTransform)).GetComponent<RectTransform>(); art.SetParent(pic, false);
                    var ai = art.gameObject.AddComponent<Image>(); ai.preserveAspect = true; ai.raycastTarget = false; ai.enabled = false;
                }
                var pi = pic.GetComponent<Image>(); pi.color = Color.clear; pi.raycastTarget = false;
                Stretch(pic, 0.047f, 0.113f, 0.262f, 0.851f);
                var artR = (RectTransform)pic.Find("Art"); artR.anchorMin = Vector2.zero; artR.anchorMax = Vector2.one; artR.offsetMin = artR.offsetMax = Vector2.zero;
                pic.SetSiblingIndex(0); badge.SetSiblingIndex(1);

                Place(s, "Number", 0.03f, 0f, 0.14f, 1f, 22f, FontStyles.Bold, TextAlignmentOptions.Center);   // (a filled slot: on the badge)
                Place(s, "Title", 0.29f, 0.50f, 0.66f, 0.90f, 30f, FontStyles.Italic | FontStyles.Bold, TextAlignmentOptions.BottomLeft);
                Place(s, "Date", 0.62f, 0.70f, 0.965f, 0.90f, 14f, FontStyles.Normal, TextAlignmentOptions.TopRight);
                Place(s, "Info", 0.29f, 0.20f, 0.80f, 0.48f, 16f, FontStyles.Normal, TextAlignmentOptions.TopLeft);
                Place(s, "Empty", 0.15f, 0f, 0.85f, 1f, 18f, FontStyles.Italic, TextAlignmentOptions.Center);
            }
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        Debug.Log("[SaveDiaryBuilder] The diary's slots are on the open book.");
    }

    const string FilledPath = "Assets/Resources/UI/WarRoom/slot_save_clear.png";

    static void Stretch(RectTransform r, float x0, float y0, float x1, float y1)
    {
        r.anchorMin = new Vector2(x0, y0); r.anchorMax = new Vector2(x1, y1); r.pivot = new Vector2(0.5f, 0.5f);
        r.offsetMin = r.offsetMax = Vector2.zero;
    }

    /// <summary>A slot's text, placed by fractions of the slot (x0, y0 = bottom-left; x1, y1 = top-right), so it follows the slot's height.</summary>
    static void Place(RectTransform slot, string part, float x0, float y0, float x1, float y1, float size, FontStyles style, TextAlignmentOptions align)
    {
        var t = slot.Find(part)?.GetComponent<TMP_Text>();
        if (t == null) return;
        Stretch(t.rectTransform, x0, y0, x1, y1);
        t.fontStyle = style; t.alignment = align;
        t.enableAutoSizing = true; t.fontSizeMax = size; t.fontSizeMin = Mathf.Min(8f, size); t.fontSize = size;
        t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Ellipsis;
    }

    static void Box(RectTransform r, float x, float y, float w, float h)
    {
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
        r.sizeDelta = new Vector2(w, h); r.anchoredPosition = new Vector2(x, -y);
    }

    static TextMeshProUGUI Text(string name, Transform parent, TMP_FontAsset font, float size, Color color, FontStyles style, TextAlignmentOptions align)
    {
        var t = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        t.transform.SetParent(parent, false);
        if (font != null) t.font = font;
        t.fontSize = size; t.color = color; t.fontStyle = style; t.alignment = align;
        t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Ellipsis; t.raycastTarget = false;
        t.enableAutoSizing = true; t.fontSizeMax = size; t.fontSizeMin = Mathf.Max(9f, size * 0.55f);
        return t;
    }
}
