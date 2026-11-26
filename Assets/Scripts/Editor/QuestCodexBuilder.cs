using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tools > SRPG > UI > Build Quest Codex: makes the prefab Resources/UI/Codex/QuestCodex from the art in
/// Resources/UI/Codex (codex_frame, button_active / button_desactived, activeQuest, date_placeholder, divider,
/// objetive_pin_full / _empty). The layout follows the codex mock (1376 x 768) one to one, shown 1.25x bigger.
/// The art is set up as 9-sliced sprites first (only the import settings change). An existing prefab is kept:
/// delete it to get it made again.
/// </summary>
public static class QuestCodexBuilder
{
    const string Dir = "Assets/Resources/UI/Codex";
    const string PrefabPath = Dir + "/QuestCodex.prefab";

    static readonly Color Cream = new Color(0.94f, 0.88f, 0.74f, 1f);
    static readonly Color Body = new Color(0.86f, 0.81f, 0.71f, 1f);
    static readonly Color Gold = new Color(0.86f, 0.66f, 0.38f, 1f);
    static readonly Color Muted = new Color(0.76f, 0.72f, 0.64f, 1f);

    static TMP_FontAsset _serif;

    [MenuItem("Tools/SRPG/UI/Build Quest Codex")]
    public static void Build() => Build(false);

    public static void Build(bool replace)
    {
        if (File.Exists(PrefabPath) && !replace) { Debug.Log("[QuestCodexBuilder] " + PrefabPath + " exists (delete it to rebuild)."); return; }
        PrepareArt();
        _serif = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Fonts/EBGaramond-VariableFont_wght SDF.asset");
        if (_serif == null) _serif = TMP_Settings.defaultFontAsset;

        GameObject root = BuildHierarchy();
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log("[QuestCodexBuilder] " + PrefabPath + " built.");
    }

    // ------------------------------------------------------------------ art import

    static void PrepareArt()
    {
        Sprite("button_active", new Vector4(105, 62, 105, 62));
        Sprite("button_desactived", new Vector4(105, 60, 105, 60));
        Sprite("activeQuest", new Vector4(195, 0, 195, 0));   // only the ends are kept, the height scales
        Sprite("codex_frame", Vector4.zero);
        Sprite("date_placeholder", Vector4.zero);
        Sprite("divider", Vector4.zero);
        Sprite("objetive_pin_full", Vector4.zero);
        Sprite("objetive_pin_empty", Vector4.zero);
    }

    static void Sprite(string name, Vector4 border)
    {
        string path = Dir + "/" + name + ".png";
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) { Debug.LogWarning("[QuestCodexBuilder] missing " + path); return; }
        bool change = imp.textureType != TextureImporterType.Sprite || imp.spriteBorder != border || imp.mipmapEnabled || imp.spriteImportMode != SpriteImportMode.Single;
        if (!change) return;
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.alphaIsTransparency = true;
        imp.mipmapEnabled = false;
        imp.spriteBorder = border;
        imp.SaveAndReimport();
    }

    static Sprite Art(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(Dir + "/" + name + ".png");

    // ------------------------------------------------------------------ the window

    static GameObject BuildHierarchy()
    {
        var root = new GameObject("QuestCodex", typeof(RectTransform));
        var canvas = root.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 30500;
        var scaler = root.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
        root.AddComponent<GraphicRaycaster>();
        root.AddComponent<CanvasGroup>();   // visible in the prefab (to edit it); the script hides it when the game starts
        var ui = root.AddComponent<QuestCodexUI>();
        ui.rowActive = Art("button_active");
        ui.rowIdle = Art("button_desactived");
        ui.pinOpen = Art("objetive_pin_full");
        ui.pinDone = Art("objetive_pin_empty");
        ui.goldIcon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/ShopUI/CoinIcon.png");
        var rt = (RectTransform)root.transform;

        var dim = Rect("Dim", rt); dim.anchorMin = Vector2.zero; dim.anchorMax = Vector2.one; dim.offsetMin = dim.offsetMax = Vector2.zero;
        dim.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);

        // the panel uses the mock's own pixels (1376 x 768), scaled up as a whole
        var panel = Rect("Panel", rt); panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
        panel.sizeDelta = new Vector2(1376f, 768f); panel.localScale = Vector3.one * 1.25f;
        var frame = panel.gameObject.AddComponent<Image>(); frame.sprite = Art("codex_frame"); frame.raycastTarget = true;

        // inside the frame's header band (y 96..152), clear of the left corner
        var header = Text("Header", panel, 40f, Cream, FontStyles.Bold, TextAlignmentOptions.Left);
        Box(header.rectTransform, 214, 101, 316, 48); header.text = "PLANEJAMENTO"; header.characterSpacing = 1f; header.fontSizeMin = 26f;
        header.enableVertexGradient = true;
        header.colorGradient = new VertexGradient(new Color(1f, 0.92f, 0.70f), new Color(1f, 0.92f, 0.70f), new Color(0.80f, 0.60f, 0.32f), new Color(0.80f, 0.60f, 0.32f));
        header.color = Color.white;

        // tabs
        var tabs = Rect("Tabs", panel); Box(tabs, 536, 100, 536, 48);
        Tab(tabs, "All", "TODAS", 16, 96);
        Tab(tabs, "Main", "PRINCIPAL", 115, 118);
        Tab(tabs, "Side", "SECUNDÁRIAS", 236, 140);
        Tab(tabs, "Done", "ENCERRADAS", 379, 134);
        var al = Text("ArrowLeft", tabs, 26f, Gold, FontStyles.Bold, TextAlignmentOptions.Center); Box(al.rectTransform, 0, 6, 20, 36); al.text = "‹";
        var ar = Text("ArrowRight", tabs, 26f, Gold, FontStyles.Bold, TextAlignmentOptions.Center); Box(ar.rectTransform, 516, 6, 20, 36); ar.text = "›";

        // the day medallion: the text stays inside the plain middle of the medal
        var badge = Rect("DayBadge", panel); Box(badge, 1076, 57, 128, 134);
        var bImg = badge.gameObject.AddComponent<Image>(); bImg.sprite = Art("date_placeholder"); bImg.preserveAspect = true; bImg.raycastTarget = false;
        var day = Text("Day", badge, 26f, Cream, FontStyles.Bold, TextAlignmentOptions.Center);
        day.rectTransform.anchorMin = new Vector2(0.25f, 0.36f); day.rectTransform.anchorMax = new Vector2(0.75f, 0.64f); day.rectTransform.offsetMin = day.rectTransform.offsetMax = Vector2.zero;
        day.textWrappingMode = TextWrappingModes.NoWrap; day.fontSizeMin = 12f;
        day.text = "DIA 1"; day.outlineWidth = 0.18f; day.outlineColor = new Color32(40, 28, 12, 255);

        // the quest list (left): it scrolls when there are more quests than fit
        var list = Rect("List", panel); Box(list, 176, 192, 486, 460);
        list.gameObject.AddComponent<RectMask2D>();
        list.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0f);   // catches the mouse wheel
        var content = Rect("Content", list); content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f); content.pivot = new Vector2(0.5f, 1f);
        content.offsetMin = content.offsetMax = Vector2.zero;
        var vl = content.gameObject.AddComponent<VerticalLayoutGroup>(); vl.spacing = -4f; vl.padding = new RectOffset(0, 0, 4, 4); vl.childControlWidth = true; vl.childControlHeight = false; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var sr = list.gameObject.AddComponent<ScrollRect>(); sr.content = content; sr.viewport = list; sr.horizontal = false; sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 30f; sr.inertia = false;
        var row = Rect("RowTemplate", content); row.sizeDelta = new Vector2(486f, 96f);
        var rowImg = row.gameObject.AddComponent<Image>(); rowImg.sprite = Art("button_desactived"); rowImg.type = Image.Type.Sliced; rowImg.pixelsPerUnitMultiplier = 2.7f;
        var rowBtn = row.gameObject.AddComponent<Button>(); rowBtn.targetGraphic = rowImg; rowBtn.transition = Selectable.Transition.None;
        var nav = rowBtn.navigation; nav.mode = Navigation.Mode.None; rowBtn.navigation = nav;
        var diamond = Rect("Diamond", row); diamond.anchorMin = diamond.anchorMax = diamond.pivot = new Vector2(0f, 0.5f); diamond.sizeDelta = new Vector2(34f, 24f); diamond.anchoredPosition = new Vector2(52f, 4f);
        var dImg = diamond.gameObject.AddComponent<Image>(); dImg.sprite = Art("objetive_pin_full"); dImg.preserveAspect = true; dImg.raycastTarget = false;
        var rTitle = Text("Title", row, 26f, Cream, FontStyles.Bold, TextAlignmentOptions.Center);
        rTitle.rectTransform.anchorMin = Vector2.zero; rTitle.rectTransform.anchorMax = Vector2.one; rTitle.rectTransform.offsetMin = new Vector2(60f, 0f); rTitle.rectTransform.offsetMax = new Vector2(-60f, 0f);
        rTitle.textWrappingMode = TextWrappingModes.NoWrap; rTitle.text = "Um Dia de Descanso";
        var rState = Text("State", row, 18f, Gold, FontStyles.Normal, TextAlignmentOptions.TopLeft);
        rState.rectTransform.anchorMin = new Vector2(0f, 0f); rState.rectTransform.anchorMax = new Vector2(1f, 0.52f); rState.rectTransform.offsetMin = new Vector2(92f, 14f); rState.rectTransform.offsetMax = new Vector2(-60f, 0f);
        rState.text = "Em andamento";

        var empty = Text("Empty", panel, 24f, Muted, FontStyles.Italic, TextAlignmentOptions.Center); Box(empty.rectTransform, 180, 380, 1010, 60); empty.text = "Nenhuma missão aqui ainda.";

        // the divider between the two columns
        // the divider between the two columns (drawn, see MakeLines) - its diamond shows where the list is scrolled
        var div = Rect("Divider", panel); Box(div, 676, 188, 24, 470);
        var divImg = div.gameObject.AddComponent<Image>(); divImg.sprite = Line(true); divImg.raycastTarget = false;
        Diamond(div, "Top", new Vector2(0.5f, 1f), 30f);
        Diamond(div, "Bottom", new Vector2(0.5f, 0f), 30f);
        var handle = Diamond(div, "Handle", new Vector2(0.5f, 0.5f), 52f); handle.GetComponent<Image>().sprite = Art("objetive_pin_full");

        // the chosen quest (right)
        var detail = Rect("Detail", panel); Box(detail, 722, 195, 466, 470);
        var dTitle = Text("Title", detail, 34f, Cream, FontStyles.Bold, TextAlignmentOptions.TopLeft); Box(dTitle.rectTransform, 8, 6, 456, 46); dTitle.text = "Um Dia de Descanso";
        var ribbon = Rect("StatusRibbon", detail); Box(ribbon, 0, 46, 340, 64);
        var ribImg = ribbon.gameObject.AddComponent<Image>(); ribImg.sprite = Art("activeQuest"); ribImg.type = Image.Type.Sliced; ribImg.pixelsPerUnitMultiplier = 4.6f; ribImg.raycastTarget = false;
        var status = Text("Status", ribbon, 18f, Cream, FontStyles.Normal, TextAlignmentOptions.Center);
        status.rectTransform.anchorMin = Vector2.zero; status.rectTransform.anchorMax = Vector2.one; status.rectTransform.offsetMin = new Vector2(30f, 2f); status.rectTransform.offsetMax = new Vector2(-30f, -2f);
        status.textWrappingMode = TextWrappingModes.NoWrap; status.text = "Missão principal · Em andamento";
        // the ribbon grows with its text
        var fit = ribbon.gameObject.AddComponent<HorizontalLayoutGroup>(); fit.padding = new RectOffset(42, 42, 0, 0); fit.childControlWidth = true; fit.childControlHeight = true; fit.childForceExpandWidth = false;
        var csf = ribbon.gameObject.AddComponent<ContentSizeFitter>(); csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        status.enableAutoSizing = false;

        var desc = Text("Description", detail, 20f, Body, FontStyles.Normal, TextAlignmentOptions.TopLeft); Box(desc.rectTransform, 8, 102, 456, 72); desc.text = "Mads deu dois dias de folga ao grupo. Avise os outros.";

        var sep = Rect("Separator", detail); Box(sep, 12, 178, 444, 20);
        var sepImg = sep.gameObject.AddComponent<Image>(); sepImg.sprite = Line(false); sepImg.raycastTarget = false;
        Diamond(sep, "Center", new Vector2(0.5f, 0.5f), 40f);

        var oh = Text("ObjectivesHeader", detail, 19f, Gold, FontStyles.Bold, TextAlignmentOptions.TopLeft); Box(oh.rectTransform, 8, 220, 456, 26); oh.characterSpacing = 2f; oh.text = "OBJETIVOS";
        var objs = Rect("Objectives", detail); Box(objs, 8, 250, 456, 100);
        var ovl = objs.gameObject.AddComponent<VerticalLayoutGroup>(); ovl.spacing = 2f; ovl.childControlWidth = true; ovl.childControlHeight = false; ovl.childForceExpandWidth = true; ovl.childForceExpandHeight = false;
        var obj = Rect("ObjectiveTemplate", objs); obj.sizeDelta = new Vector2(456f, 30f);
        var pin = Rect("Pin", obj); pin.anchorMin = pin.anchorMax = pin.pivot = new Vector2(0f, 0.5f); pin.sizeDelta = new Vector2(30f, 22f); pin.anchoredPosition = new Vector2(-6f, 0f);
        var pinImg = pin.gameObject.AddComponent<Image>(); pinImg.sprite = Art("objetive_pin_full"); pinImg.preserveAspect = true; pinImg.raycastTarget = false;
        var ot = Text("Text", obj, 19f, Body, FontStyles.Normal, TextAlignmentOptions.Left);
        ot.rectTransform.anchorMin = Vector2.zero; ot.rectTransform.anchorMax = Vector2.one; ot.rectTransform.offsetMin = new Vector2(26f, 0f); ot.rectTransform.offsetMax = Vector2.zero;
        ot.textWrappingMode = TextWrappingModes.NoWrap; ot.text = "Encontre Ingrid perto do ferreiro.";

        var rline = Rect("RewardsLine", detail); Box(rline, 8, 354, 450, 1);
        var rlImg = rline.gameObject.AddComponent<Image>(); rlImg.color = new Color(Gold.r, Gold.g, Gold.b, 0.25f); rlImg.raycastTarget = false;
        var rh = Text("RewardsHeader", detail, 19f, Gold, FontStyles.Bold, TextAlignmentOptions.TopLeft); Box(rh.rectTransform, 8, 366, 456, 26); rh.characterSpacing = 2f; rh.text = "RECOMPENSAS";
        var rewards = Rect("Rewards", detail); Box(rewards, 8, 398, 456, 62);
        var rhl = rewards.gameObject.AddComponent<HorizontalLayoutGroup>(); rhl.spacing = 10f; rhl.childControlWidth = false; rhl.childControlHeight = false; rhl.childForceExpandWidth = false; rhl.childForceExpandHeight = false;
        var slot = Rect("RewardTemplate", rewards); slot.sizeDelta = new Vector2(58f, 58f);
        var sImg = slot.gameObject.AddComponent<Image>(); sImg.color = new Color(0.07f, 0.065f, 0.06f, 1f); sImg.raycastTarget = false;
        var so = slot.gameObject.AddComponent<UnityEngine.UI.Outline>(); so.effectColor = new Color(0.55f, 0.47f, 0.33f, 0.9f); so.effectDistance = new Vector2(2f, -2f);
        var icon = Rect("Icon", slot); icon.anchorMin = Vector2.zero; icon.anchorMax = Vector2.one; icon.offsetMin = new Vector2(6f, 6f); icon.offsetMax = new Vector2(-6f, -6f);
        var iImg = icon.gameObject.AddComponent<Image>(); iImg.preserveAspect = true; iImg.raycastTarget = false;
        var amount = Text("Amount", slot, 15f, Cream, FontStyles.Bold, TextAlignmentOptions.BottomRight);
        amount.rectTransform.anchorMin = Vector2.zero; amount.rectTransform.anchorMax = Vector2.one; amount.rectTransform.offsetMin = new Vector2(2f, 1f); amount.rectTransform.offsetMax = new Vector2(-3f, 0f);
        amount.outlineWidth = 0.25f; amount.outlineColor = new Color32(0, 0, 0, 255); amount.text = "";

        // inside the frame, between the bottom corners (clear of their ornaments)
        var hint = Text("Hint", panel, 17f, Muted, FontStyles.Normal, TextAlignmentOptions.Left); Box(hint.rectTransform, 300, 656, 520, 28); hint.text = "[W/S] Escolher   [Z/C] Abas   [Q] Voltar";

        var close = Rect("Close", panel); Box(close, 940, 640, 250, 62);
        var cImg = close.gameObject.AddComponent<Image>(); cImg.sprite = Art("button_desactived"); cImg.type = Image.Type.Sliced; cImg.pixelsPerUnitMultiplier = 3.4f;
        var cBtn = close.gameObject.AddComponent<Button>(); cBtn.targetGraphic = cImg;
        var colors = cBtn.colors; colors.highlightedColor = new Color(1.2f, 1.1f, 0.9f); colors.pressedColor = new Color(0.8f, 0.75f, 0.65f); cBtn.colors = colors;
        var cnav = cBtn.navigation; cnav.mode = Navigation.Mode.None; cBtn.navigation = cnav;
        var cl = Text("Label", close, 22f, Cream, FontStyles.Bold, TextAlignmentOptions.Center);
        cl.rectTransform.anchorMin = Vector2.zero; cl.rectTransform.anchorMax = Vector2.one; cl.rectTransform.offsetMin = cl.rectTransform.offsetMax = Vector2.zero; cl.characterSpacing = 3f; cl.text = "FECHAR";

        // DEPLOY (only shown by the War Room): the same button
        var deploy = Object.Instantiate(close.gameObject, panel); deploy.name = "Deploy";
        Box((RectTransform)deploy.transform, 940, 640, 250, 62);
        Box(close, 568, 662, 250, 62);
        deploy.GetComponentInChildren<TextMeshProUGUI>().text = "PARTIR";
        return root;
    }

    static void Tab(RectTransform parent, string name, string text, float x, float w)
    {
        var t = Rect(name, parent); Box(t, x, 3, w, 42);
        var img = t.gameObject.AddComponent<Image>(); img.sprite = Art("button_desactived"); img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 5f;
        var b = t.gameObject.AddComponent<Button>(); b.targetGraphic = img; b.transition = Selectable.Transition.None;
        var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
        var l = Text("Label", t, 18f, Muted, FontStyles.Bold, TextAlignmentOptions.Center);
        l.rectTransform.anchorMin = Vector2.zero; l.rectTransform.anchorMax = Vector2.one; l.rectTransform.offsetMin = new Vector2(16f, 2f); l.rectTransform.offsetMax = new Vector2(-16f, -2f);
        l.characterSpacing = 1f; l.textWrappingMode = TextWrappingModes.NoWrap; l.text = text;
    }

    // ------------------------------------------------------------------ drawn art: a thin gold line that fades out at its ends

    const string GenDir = "Assets/Art/UI/Codex";

    static Sprite Line(bool vertical)
    {
        string path = GenDir + (vertical ? "/codex_line_v.png" : "/codex_line_h.png");
        if (!File.Exists(path))
        {
            Directory.CreateDirectory(GenDir);
            int along = 512, across = 24;
            var tex = vertical ? new Texture2D(across, along, TextureFormat.RGBA32, false) : new Texture2D(along, across, TextureFormat.RGBA32, false);
            var gold = new Color(0.86f, 0.68f, 0.40f);
            for (int a = 0; a < along; a++)
                for (int c = 0; c < across; c++)
                {
                    float t = a / (float)(along - 1);
                    float ends = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(t, 1f - t) / 0.12f));   // fades out at both ends
                    float d = Mathf.Abs(c - (across - 1) * 0.5f);
                    float core = Mathf.Clamp01(1.6f - d);                                                  // ~2 px bright line
                    float glow = Mathf.Exp(-d * d / 18f) * 0.35f;                                          // soft glow around it
                    float alpha = Mathf.Clamp01(core + glow) * ends;
                    Color col = Color.Lerp(gold * 0.8f, new Color(1f, 0.88f, 0.62f), core);
                    col.a = alpha;
                    if (vertical) tex.SetPixel(c, a, col); else tex.SetPixel(a, c, col);
                }
            File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite; imp.alphaIsTransparency = true; imp.mipmapEnabled = false; imp.wrapMode = TextureWrapMode.Clamp;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static RectTransform Diamond(RectTransform parent, string name, Vector2 anchor, float size)
    {
        var d = Rect(name, parent); d.anchorMin = d.anchorMax = anchor; d.pivot = new Vector2(0.5f, 0.5f);
        d.sizeDelta = new Vector2(size * 1.46f, size); d.anchoredPosition = Vector2.zero;
        var img = d.gameObject.AddComponent<Image>(); img.sprite = Art(name == "Top" || name == "Bottom" ? "objetive_pin_empty" : "objetive_pin_full");   // the pin art has wide transparent margins img.preserveAspect = true; img.raycastTarget = false;
        return d;
    }

    // ------------------------------------------------------------------ helpers

    static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    // a box in the parent's pixels, measured from its top-left corner (as in the mock)
    static void Box(RectTransform r, float x, float y, float w, float h)
    {
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
        r.sizeDelta = new Vector2(w, h); r.anchoredPosition = new Vector2(x, -y);
    }

    static TextMeshProUGUI Text(string name, Transform parent, float size, Color color, FontStyles style, TextAlignmentOptions align)
    {
        var t = Rect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        t.font = _serif;
        t.fontSize = size; t.color = color; t.fontStyle = style; t.alignment = align;
        t.textWrappingMode = TextWrappingModes.Normal; t.raycastTarget = false;
        t.enableAutoSizing = true; t.fontSizeMax = size; t.fontSizeMin = Mathf.Max(10f, size * 0.6f);
        t.overflowMode = TextOverflowModes.Ellipsis;
        return t;
    }
}
