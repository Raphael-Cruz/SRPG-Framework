using System.IO;
using System.Linq;
using InGameMenu.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Sets up the KEY ITEMS feature (menu SRPG/Key Items/...):
///  - Build GamePower Items: icons cut from the magazine sheets (Assets/Art/KeyItems/Icons) and the 9 KeyItemData assets
///    (Resources/KeyItems/GamePower), English + Portuguese.
///  - Build Pickup Banner: Resources/UI/KeyItems/ItemPickupBanner, the screen-centred "Acquired <item>" band (the
///    action prompt's plate, the quest messages' font), with the pickup sound (OST/Sounds/item-pick-up).
///  - Build Bag Panel: Resources/UI/Menu/BagPanel, made from the SYSTEM panel prefab (same frames, 3 columns).
///  - Add Bag Tab To Menu: puts the panel and a BAG tab button in the open scene's in-game menu (Kirkestrand).
///  - Make Covers Collectable: adds KeyItemPickup to the GamePower covers already in the open scenes.
/// Every step can be run again: assets are updated in place, the tab is not added twice.
/// </summary>
public static class KeyItemsBuilder
{
    /// <summary>Key item id of each GamePower cover (sheet cell 0..8).</summary>
    public static readonly string[] GamePowerIds =
    {
        "gamepower_chrono_trigger", "gamepower_front_mission", "gamepower_final_fantasy_vi",
        "gamepower_final_fantasy_vii", "gamepower_final_fantasy_tactics", "gamepower_mega_man_x",
        "gamepower_castlevania_sotn", "gamepower_xenogears", "gamepower_metal_gear_solid",
    };

    static readonly string[] NamesEN =
    {
        "GamePro — Chrono Trigger", "GameFan — Front Mission", "EGM — Final Fantasy VI",
        "GamePro — Final Fantasy VII", "EGM — Final Fantasy Tactics", "Nintendo Power — Mega Man X",
        "GameFan — Castlevania: Symphony of the Night", "EGM — Xenogears", "GamePro — Metal Gear Solid",
    };
    // the Brazilian covers on the Portuguese sheet
    static readonly string[] NamesPT =
    {
        "GamePower — Chrono Trigger", "Super GamePower — Front Mission", "Ação Games — Final Fantasy VI",
        "Gamers — Final Fantasy VII", "Super GamePower — Final Fantasy Tactics", "GamePower — Mega Man X",
        "Ação Games — Castlevania: Symphony of the Night", "Gamers — Xenogears", "Super GamePower — Metal Gear Solid",
    };
    static readonly string[] DescEN =
    {
        "A weathered guide praising an era before the sky cracked. Reading its pages stirs a faint longing for timelines that never burned.",
        "Thick paper smelling of machine oil and ash. Depicts heavy war-frames marching across ruined trenches with cold, methodical precision.",
        "Faded pages bound in ink and soot, speaking of magitek engines and forgotten espers. A relic from when steel and spirit first collided.",
        "Glossy ink dulled by time, showing a lone mercenary standing before towering industrial reactors. Whispers of a city choked by its own power.",
        "Tattered sheets detailing ancient banners, jobs, and tactical formations. A reminder that every square of ground is paid for in blood.",
        "A bright, defiant relic found amid gray ruins. Promises hidden armor capsules and the grit to push through unforgiving stages.",
        "Cold paper carrying the scent of old stone and night air. Hints at a castle turned upside down and dark arts sleeping beneath the keep.",
        "Dense columns of text and towering silhouettes of ancient machines. Reads like a prophecy written in rivets, faith, and forgotten gears.",
        "Creased and stained at the corners, focused on silence, shadows, and covert survival. Teaches that staying unseen is sometimes the sharpest blade.",
    };
    static readonly string[] DescPT =
    {
        "Um guia desgastado que exalta uma era anterior à rachadura do céu. Ler suas páginas desperta uma leve saudade de linhas do tempo que nunca arderam.",
        "Papel grosso com cheiro de óleo de máquina e cinzas. Mostra pesadas armaduras de guerra marchando por trincheiras em ruínas, com precisão fria e metódica.",
        "Páginas desbotadas, presas por tinta e fuligem, que falam de motores magitek e espers esquecidos. Uma relíquia de quando o aço e o espírito colidiram pela primeira vez.",
        "Tinta brilhante apagada pelo tempo, mostrando um mercenário solitário diante de reatores industriais gigantescos. Sussurros de uma cidade sufocada pelo próprio poder.",
        "Folhas esfarrapadas que detalham estandartes antigos, classes e formações táticas. Um lembrete de que cada palmo de chão é pago com sangue.",
        "Uma relíquia vibrante e desafiadora encontrada entre ruínas cinzentas. Promete cápsulas de armadura escondidas e a garra para vencer fases implacáveis.",
        "Papel frio com cheiro de pedra antiga e ar noturno. Insinua um castelo virado de cabeça para baixo e artes sombrias adormecidas sob a fortaleza.",
        "Colunas densas de texto e silhuetas imponentes de máquinas antigas. Lê-se como uma profecia escrita em rebites, fé e engrenagens esquecidas.",
        "Amassada e manchada nos cantos, dedicada ao silêncio, às sombras e à sobrevivência furtiva. Ensina que passar despercebido às vezes é a lâmina mais afiada.",
    };

    const string IconDir = "Assets/Art/KeyItems/Icons";
    const string ItemDir = "Assets/Resources/KeyItems/GamePower";
    const string BannerPath = "Assets/Resources/UI/KeyItems/ItemPickupBanner.prefab";
    const string BagPath = "Assets/Resources/UI/Menu/BagPanel.prefab";
    const string SystemPath = "Assets/Resources/UI/Menu/SystemPanel.prefab";
    const string PromptPath = "Assets/Resources/UI/WarRoom/InteractPrompt.prefab";
    const string SoundPath = "Assets/OST/Sounds/item-pick-up.mp3";

    [MenuItem("SRPG/Key Items/Build Everything")]
    public static void BuildAllMenu() { Debug.Log("[KeyItems] " + BuildAll()); }
    [MenuItem("SRPG/Key Items/Build GamePower Items")]
    public static void ItemsMenu() { Debug.Log("[KeyItems] " + BuildGamePowerItems()); }
    [MenuItem("SRPG/Key Items/Build Pickup Banner")]
    public static void BannerMenu() { Debug.Log("[KeyItems] " + BuildBanner()); }
    [MenuItem("SRPG/Key Items/Build Bag Panel")]
    public static void BagMenu() { Debug.Log("[KeyItems] " + BuildBagPanel()); }
    [MenuItem("SRPG/Key Items/Add Bag Tab To Menu")]
    public static void TabMenu() { Debug.Log("[KeyItems] " + AddBagTab()); }
    [MenuItem("SRPG/Key Items/Make Covers Collectable")]
    public static void CoversMenu() { Debug.Log("[KeyItems] " + MakeCoversCollectable()); }

    public static string BuildAll()
    {
        return BuildGamePowerItems() + " | " + BuildKeyPrompt(false) + " | " + BuildBanner() + " | " + BuildBagPanel() + " | " + AddBagTab() + " | " + MakeCoversCollectable();
    }

    // ------------------------------------------------------------------ items + icons

    public static string BuildGamePowerItems()
    {
        Folder(IconDir); Folder(ItemDir);
        var en = Crop("Assets/Resources/UI/General/gamepower-ingles.jpeg", GamePowerPosters.ColEN, GamePowerPosters.RowEN, "GamePower_EN_");
        var pt = Crop("Assets/Resources/UI/General/gamepower-portugues.jpeg", GamePowerPosters.ColPT, GamePowerPosters.RowPT, "GamePower_PT_");
        if (en == null || pt == null) return "sheets missing";
        for (int i = 0; i < 9; i++)
        {
            string p = ItemDir + "/KI_" + GamePowerIds[i] + ".asset";
            var d = AssetDatabase.LoadAssetAtPath<KeyItemData>(p);
            bool isNew = d == null;
            if (isNew) d = ScriptableObject.CreateInstance<KeyItemData>();
            d.id = GamePowerIds[i];
            d.displayName = new LocalizedText(NamesEN[i], NamesPT[i]);
            d.description = new LocalizedText(DescEN[i], DescPT[i]);
            d.icon = en[i]; d.iconPortuguese = pt[i];
            d.kind = KeyItemKind.Collectible; d.stackable = false;
            if (isNew) AssetDatabase.CreateAsset(d, p); else EditorUtility.SetDirty(d);
        }
        AssetDatabase.SaveAssets();
        return "9 GamePower key items";
    }

    // cuts the 9 covers out of a sheet into sprites (the sheet itself is not changed)
    static Sprite[] Crop(string sheet, int[,] cols, int[,] rows, string prefix)
    {
        if (!File.Exists(sheet)) return null;
        var src = new Texture2D(2, 2); src.LoadImage(File.ReadAllBytes(sheet));
        var outp = new Sprite[9];
        for (int i = 0; i < 9; i++)
        {
            int c = i % 3, r = i / 3, inset = 3;
            int x0 = cols[c, 0] + inset, x1 = cols[c, 1] - inset, y0 = rows[r, 0] + inset, y1 = rows[r, 1] - inset;
            int w = x1 - x0, h = y1 - y0;
            var px = src.GetPixels(x0, src.height - y1, w, h);       // texture rows start at the bottom
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false); t.SetPixels(px); t.Apply();
            string path = IconDir + "/" + prefix + (i + 1) + ".png";
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti.textureType != TextureImporterType.Sprite || ti.mipmapEnabled)
            {
                ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single; ti.mipmapEnabled = false;
                ti.alphaIsTransparency = false; ti.maxTextureSize = 512; ti.SaveAndReimport();
            }
            outp[i] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        Object.DestroyImmediate(src);
        return outp;
    }

    // ------------------------------------------------------------------ pickup banner

    public static string BuildBanner()
    {
        Folder("Assets/Resources/UI/KeyItems"); Folder("Assets/Art/KeyItems");
        // the look of the game's other messages (QuestToast) and the action prompt's plate
        var toast = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/Quests/QuestToast.prefab");
        var prompt = AssetDatabase.LoadAssetAtPath<GameObject>(PromptPath);
        TMP_Text style = toast != null ? toast.transform.Find("Panel/Text")?.GetComponent<TMP_Text>() : null;
        Sprite plate = prompt != null ? prompt.transform.Find("Canvas/Plate")?.GetComponent<Image>()?.sprite : null;
        Sprite arrow = ArrowSprite();
        Color gold = new Color(0.86f, 0.70f, 0.38f, 1f), textCol = new Color(0.93f, 0.88f, 0.78f, 1f);

        var root = new GameObject("ItemPickupBanner", typeof(RectTransform));
        try
        {
            var canvas = root.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 30600;
            var scaler = root.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight = 1f;   // ultrawide: by height
            var group = root.AddComponent<CanvasGroup>(); group.blocksRaycasts = false; group.interactable = false; group.alpha = 0f;
            var b = root.AddComponent<ItemPickupBanner>();
            b.sound = AssetDatabase.LoadAssetAtPath<AudioClip>(SoundPath);

            // the band: centred, a little above the middle
            var band = Ui("Band", root.transform); band.anchorMin = band.anchorMax = new Vector2(0.5f, 0.5f); band.sizeDelta = new Vector2(1240f, 124f); band.anchoredPosition = new Vector2(0f, 190f);
            var shade = band.gameObject.AddComponent<Image>(); shade.color = new Color(0.05f, 0.04f, 0.04f, 0.88f); shade.raycastTarget = false;
            if (plate != null) { var pl = Ui("Plate", band); Stretch(pl); var pi = pl.gameObject.AddComponent<Image>(); pi.sprite = plate; pi.color = new Color(1f, 1f, 1f, 0.9f); pi.raycastTarget = false; }
            foreach (var (n, y) in new[] { ("TopLine", 1f), ("BottomLine", 0f) })
            {
                var l = Ui(n, band); l.anchorMin = new Vector2(0.03f, y); l.anchorMax = new Vector2(0.97f, y); l.pivot = new Vector2(0.5f, 0.5f); l.sizeDelta = new Vector2(0f, 3f); l.anchoredPosition = new Vector2(0f, y > 0.5f ? -6f : 6f);
                var li = l.gameObject.AddComponent<Image>(); li.color = new Color(gold.r, gold.g, gold.b, 0.85f); li.raycastTarget = false;
            }
            // icon + text side by side, centred together
            var content = Ui("Content", band); content.anchorMin = content.anchorMax = new Vector2(0.5f, 0.5f); content.anchoredPosition = Vector2.zero;
            var h = content.gameObject.AddComponent<HorizontalLayoutGroup>(); h.spacing = 26f; h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false;
            var fit = content.gameObject.AddComponent<ContentSizeFitter>(); fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var icon = Ui("Icon", content); var ii = icon.gameObject.AddComponent<Image>(); ii.preserveAspect = true; ii.raycastTarget = false;
            var le = icon.gameObject.AddComponent<LayoutElement>(); le.preferredWidth = 78f; le.preferredHeight = 102f;
            var text = Ui("Text", content); var tt = text.gameObject.AddComponent<TextMeshProUGUI>();
            if (style != null) { tt.font = style.font; tt.fontSharedMaterial = style.fontSharedMaterial; }
            tt.fontSize = 46f; tt.enableAutoSizing = false; tt.color = textCol; tt.alignment = TextAlignmentOptions.Midline; tt.textWrappingMode = TextWrappingModes.NoWrap; tt.raycastTarget = false;
            tt.text = "Acquired <color=#F2C766>Item</color>";
            var tle = text.gameObject.AddComponent<LayoutElement>(); tle.preferredHeight = 80f;
            // the "press to go on" arrow
            var ar = Ui("Arrow", band); ar.anchorMin = ar.anchorMax = new Vector2(0.5f, 0f); ar.sizeDelta = new Vector2(34f, 22f); ar.anchoredPosition = new Vector2(0f, -4f);
            var ai = ar.gameObject.AddComponent<Image>(); ai.sprite = arrow; ai.color = gold; ai.raycastTarget = false;
            PrefabUtility.SaveAsPrefabAsset(root, BannerPath);
        }
        finally { Object.DestroyImmediate(root); }
        return "banner";
    }

    static RectTransform Ui(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false); go.layer = 5;
        return (RectTransform)go.transform;
    }

    // a small down-pointing triangle
    static Sprite ArrowSprite()
    {
        const string path = "Assets/Art/KeyItems/UI_ArrowDown.png";
        if (!File.Exists(path))
        {
            int w = 64, hgt = 40; var t = new Texture2D(w, hgt, TextureFormat.RGBA32, false);
            for (int y = 0; y < hgt; y++)
                for (int x = 0; x < w; x++)
                {
                    float half = (y + 0.5f) / hgt * (w * 0.5f);              // y = 0 is the bottom tip
                    float d = half - Mathf.Abs(x + 0.5f - w * 0.5f);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(d)));
                }
            t.Apply(); File.WriteAllBytes(path, t.EncodeToPNG()); Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path); ti.textureType = TextureImporterType.Sprite; ti.alphaIsTransparency = true; ti.mipmapEnabled = false; ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    const string KeyPromptPath = "Assets/Resources/UI/KeyItems/KeyItemPrompt.prefab";

    [MenuItem("SRPG/Key Items/Build Take Prompt")]
    public static void KeyPromptMenu() { Debug.Log("[KeyItems] " + BuildKeyPrompt(false)); }

    /// <summary>The TAKE / PEGAR prompt (KeyItemPromptUI): the action prompt's plate, button and label on a screen
    /// canvas. Never replaces a prompt prefab that already exists (it is the user's to edit) unless rebuild is true.</summary>
    public static string BuildKeyPrompt(bool rebuild)
    {
        if (File.Exists(KeyPromptPath) && !rebuild) return "take prompt already there (kept)";
        Folder("Assets/Resources/UI/KeyItems");
        var src = PrefabUtility.LoadPrefabContents(PromptPath);
        var root = new GameObject("KeyItemPrompt", typeof(RectTransform));
        try
        {
            root.layer = 5;
            var canvas = root.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 30400;
            var scaler = root.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight = 1f;
            var group = root.AddComponent<CanvasGroup>(); group.blocksRaycasts = false; group.interactable = false; group.alpha = 1f;   // visible in the prefab editor
            var ui = root.AddComponent<KeyItemPromptUI>();
            var ip = src.GetComponent<InteractPrompt>();
            if (ip != null) { ui.keyBadge = ip.keyBadge; ui.xboxAction = ip.xboxAction; ui.psAction = ip.psAction; ui.keyboardKey = ip.keyboardKey; }

            var box = Ui("Prompt", root.transform);
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 0.5f); box.pivot = new Vector2(0.5f, 0f);
            box.sizeDelta = new Vector2(640f, 140f); box.localScale = new Vector3(0.5f, 0.5f, 1f); box.anchoredPosition = Vector2.zero;
            Transform from = src.transform.Find("Canvas");
            foreach (Transform c in from.Cast<Transform>().ToArray())
            {
                c.SetParent(box, false); c.gameObject.layer = 5;
                foreach (Transform g in c.GetComponentsInChildren<Transform>(true)) g.gameObject.layer = 5;
            }
            var btn = box.Find("DPad"); if (btn != null) btn.name = "Button";
            var glow = box.Find("DPadGlow");
            if (glow != null) { glow.name = "Glow"; var gi = glow.GetComponent<Image>(); var c = gi.color; c.a = 0.6f; gi.color = c; }
            foreach (var im in root.GetComponentsInChildren<Graphic>(true)) im.raycastTarget = false;
            var label = box.Find("Label")?.GetComponent<TMP_Text>(); if (label != null) label.text = "TAKE";
            PrefabUtility.SaveAsPrefabAsset(root, KeyPromptPath);
        }
        finally { Object.DestroyImmediate(root); PrefabUtility.UnloadPrefabContents(src); }
        return "take prompt";
    }

    // ------------------------------------------------------------------ bag panel

    public static string BuildBagPanel()
    {
        if (!File.Exists(BagPath) && !AssetDatabase.CopyAsset(SystemPath, BagPath)) return "could not copy the system panel";
        var root = PrefabUtility.LoadPrefabContents(BagPath);
        try
        {
            root.name = "BagPanel";
            var sys = root.GetComponent<SystemPanelUI>();
            var bag = root.GetComponent<BagPanelUI>() ?? root.AddComponent<BagPanelUI>();
            if (sys != null) { bag.rowActive = sys.rowActive; bag.rowIdle = sys.rowIdle; bag.textOn = sys.textOn; bag.textOff = sys.textOff; Object.DestroyImmediate(sys); }

            // categories: drop rows other than the template (the system panel has none saved, but be safe)
            Transform cats = root.transform.Find("Left/Categories");
            foreach (Transform c in cats.Cast<Transform>().ToArray()) if (c.name != "CategoryTemplate") Object.DestroyImmediate(c.gameObject);
            Transform catGlow = cats.Find("CategoryTemplate/Glow");

            // middle: the option list becomes a grid of icons
            Transform mid = root.transform.Find("Middle");
            var opts = mid.Find("Options"); if (opts != null) Object.DestroyImmediate(opts.gameObject);
            Transform items = mid.Find("Items");
            if (items == null)
            {
                var go = new GameObject("Items", typeof(RectTransform), typeof(ScrollRect));
                items = go.transform; items.SetParent(mid, false);
                var vp = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D)).transform; vp.SetParent(items, false);
                var content = new GameObject("Content", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter)).transform; content.SetParent(vp, false);
                var sr = go.GetComponent<ScrollRect>(); sr.viewport = (RectTransform)vp; sr.content = (RectTransform)content; sr.horizontal = false; sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 30f;
            }
            var ir = (RectTransform)items; ir.anchorMin = ir.anchorMax = new Vector2(0.5f, 0.5f); ir.pivot = new Vector2(0.5f, 0.5f); ir.anchoredPosition = new Vector2(0f, -45f); ir.sizeDelta = new Vector2(720f, 679f);
            var vpr = (RectTransform)items.Find("Viewport"); Stretch(vpr);
            var cr = (RectTransform)vpr.Find("Content"); cr.anchorMin = new Vector2(0f, 1f); cr.anchorMax = new Vector2(1f, 1f); cr.pivot = new Vector2(0.5f, 1f); cr.anchoredPosition = Vector2.zero; cr.sizeDelta = Vector2.zero;
            var grid = cr.GetComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(150f, 190f); grid.spacing = new Vector2(18f, 18f); grid.padding = new RectOffset(16, 16, 16, 16);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount; grid.constraintCount = bag.columns; grid.childAlignment = TextAnchor.UpperCenter;
            var fit = cr.GetComponent<ContentSizeFitter>(); fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize; fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

            // one cell: slot frame (the inventory's), the glow of the menu rows, the icon, a count
            Transform cell = cr.Find("CellTemplate");
            if (cell == null)
            {
                cell = new GameObject("CellTemplate", typeof(RectTransform), typeof(Image), typeof(Button)).transform; cell.SetParent(cr, false);
                if (catGlow != null) { var g = Object.Instantiate(catGlow.gameObject, cell); g.name = "Glow"; var gr = (RectTransform)g.transform; Stretch(gr); gr.offsetMin = new Vector2(-14f, -14f); gr.offsetMax = new Vector2(14f, 14f); g.SetActive(false); }
                var ic = new GameObject("Icon", typeof(RectTransform), typeof(Image)).transform; ic.SetParent(cell, false);
                var icr = (RectTransform)ic; Stretch(icr); icr.offsetMin = new Vector2(14f, 14f); icr.offsetMax = new Vector2(-14f, -14f);
                ic.GetComponent<Image>().preserveAspect = true; ic.GetComponent<Image>().raycastTarget = false;
                var desc0 = root.transform.Find("Right/Description").GetComponent<TMP_Text>();
                var cnt = Object.Instantiate(desc0.gameObject, cell); cnt.name = "Count";
                var cntr = (RectTransform)cnt.transform; cntr.anchorMin = cntr.anchorMax = new Vector2(1f, 0f); cntr.pivot = new Vector2(1f, 0f); cntr.anchoredPosition = new Vector2(-8f, 6f); cntr.sizeDelta = new Vector2(60f, 30f);
                var ct = cnt.GetComponent<TMP_Text>(); ct.text = "x2"; ct.alignment = TextAlignmentOptions.BottomRight; ct.enableAutoSizing = false; ct.fontSize = 22; ct.raycastTarget = false;
            }
            var slot = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/MenuItemSlotBackground.prefab");
            var slotImg = slot != null ? slot.GetComponentInChildren<Image>(true) : null;
            var cellImg = cell.GetComponent<Image>();
            if (slotImg != null && slotImg.sprite != null) { cellImg.sprite = slotImg.sprite; cellImg.type = slotImg.type; cellImg.color = slotImg.color; }
            else cellImg.color = new Color(0f, 0f, 0f, 0.45f);
            cell.gameObject.SetActive(false);

            // "nothing here yet"
            Transform empty = mid.Find("Empty");
            if (empty == null)
            {
                var desc0 = root.transform.Find("Right/Description").GetComponent<TMP_Text>();
                empty = Object.Instantiate(desc0.gameObject, mid).transform; empty.name = "Empty";
            }
            var er = (RectTransform)empty; er.anchorMin = er.anchorMax = new Vector2(0.5f, 0.5f); er.pivot = new Vector2(0.5f, 0.5f); er.anchoredPosition = new Vector2(0f, 0f); er.sizeDelta = new Vector2(600f, 80f);
            var et = empty.GetComponent<TMP_Text>(); et.alignment = TextAlignmentOptions.Center; et.text = "Nothing here yet."; et.fontStyle = FontStyles.Italic;

            // right: big picture, name, kind, description (the system panel's Description and Hint stay)
            Transform right = root.transform.Find("Right");
            var descT = right.Find("Description").GetComponent<TMP_Text>();
            Transform big = right.Find("Icon");
            if (big == null) { big = new GameObject("Icon", typeof(RectTransform), typeof(Image)).transform; big.SetParent(right, false); }
            TopRect((RectTransform)big, -100f, new Vector2(220f, 270f));
            big.GetComponent<Image>().preserveAspect = true; big.GetComponent<Image>().raycastTarget = false;
            TMP_Text name = Text(right, "Name", descT); TopRect(name.rectTransform, -385f, new Vector2(335f, 64f));
            name.alignment = TextAlignmentOptions.Top; name.enableAutoSizing = true; name.fontSizeMax = 28; name.fontSizeMin = 16; name.fontStyle = FontStyles.Bold; name.text = "Item name";
            TMP_Text kind = Text(right, "Kind", descT); TopRect(kind.rectTransform, -452f, new Vector2(335f, 32f));
            kind.alignment = TextAlignmentOptions.Top; kind.enableAutoSizing = false; kind.fontSize = 20; kind.fontStyle = FontStyles.Italic; kind.text = "Collectible";
            TopRect(descT.rectTransform, -494f, new Vector2(335f, 200f));
            descT.alignment = TextAlignmentOptions.TopLeft; descT.enableAutoSizing = true; descT.fontSizeMax = 22; descT.fontSizeMin = 14;
            Transform hint = right.Find("Hint");
            if (hint != null) { var hr = (RectTransform)hint; hr.anchorMin = hr.anchorMax = new Vector2(0.5f, 0f); hr.pivot = new Vector2(0.5f, 0f); hr.anchoredPosition = new Vector2(0f, 24f); hr.sizeDelta = new Vector2(339f, 70f); }

            PrefabUtility.SaveAsPrefabAsset(root, BagPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        return "bag panel";
    }

    static TMP_Text Text(Transform parent, string name, TMP_Text style)
    {
        Transform t = parent.Find(name);
        if (t == null) { t = Object.Instantiate(style.gameObject, parent).transform; t.name = name; }
        return t.GetComponent<TMP_Text>();
    }

    static void TopRect(RectTransform r, float y, Vector2 size)
    {
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f); r.pivot = new Vector2(0.5f, 1f);
        r.anchoredPosition = new Vector2(0f, y); r.sizeDelta = size;
    }

    static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; r.pivot = new Vector2(0.5f, 0.5f); }

    // ------------------------------------------------------------------ the menu (scene)

    public static string AddBagTab()
    {
        var manager = Object.FindObjectsByType<InGameMenuManager>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
        if (manager == null) return "no in-game menu in the open scenes (open Kirkestrand)";
        var ctrl = Object.FindObjectsByType<InGameMenuController>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
        int sys = manager.FindTab("SYSTEM");
        if (sys < 0 || manager.tabs[sys].panelRoot == null || manager.tabs[sys].tabButton == null) return "the menu has no SYSTEM tab to copy";
        string log = "";
        int bagIdx = manager.FindTab("BAG");
        if (bagIdx < 0)
        {
            var sysTab = manager.tabs[sys];
            Undo.RecordObject(manager, "Bag Tab");
            // the panel: the prefab, where the SYSTEM panel is
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BagPath);
            var panel = (GameObject)PrefabUtility.InstantiatePrefab(prefab, sysTab.panelRoot.transform.parent);
            Undo.RegisterCreatedObjectUndo(panel, "Bag Tab");
            var pr = (RectTransform)panel.transform; var sr = (RectTransform)sysTab.panelRoot.transform;
            pr.anchorMin = sr.anchorMin; pr.anchorMax = sr.anchorMax; pr.pivot = sr.pivot; pr.anchoredPosition = sr.anchoredPosition; pr.sizeDelta = sr.sizeDelta; pr.localScale = sr.localScale;
            panel.transform.SetSiblingIndex(sysTab.panelRoot.transform.GetSiblingIndex());
            panel.name = "Bag"; panel.SetActive(false);
            // the button: a copy of SYSTEM's, right after INVENTORY
            var btn = Object.Instantiate(sysTab.tabButton.gameObject, sysTab.tabButton.transform.parent);
            Undo.RegisterCreatedObjectUndo(btn, "Bag Tab");
            btn.name = "Button (Bag)";
            var b = btn.GetComponent<Button>(); b.onClick = new Button.ButtonClickedEvent();
            int inv = manager.FindTab("INVENTORY");
            int at = inv >= 0 && manager.tabs[inv].tabButton != null ? manager.tabs[inv].tabButton.transform.GetSiblingIndex() + 1 : sysTab.tabButton.transform.GetSiblingIndex();
            btn.transform.SetSiblingIndex(at);
            var label = btn.GetComponentInChildren<TMP_Text>(true); if (label != null) label.text = "BAG";
            Image hl = null;
            if (sysTab.tabHighlight != null) { var path = RelPath(sysTab.tabHighlight.transform, sysTab.tabButton.transform); var h = path != null ? btn.transform.Find(path) : null; if (h != null) hl = h.GetComponent<Image>(); }
            var tab = new InGameMenuManager.MenuTab { tabName = "BAG", tabButton = b, panelRoot = panel, tabHighlight = hl };
            manager.tabs.Insert(inv >= 0 ? inv + 1 : sys, tab);
            EditorUtility.SetDirty(manager);
            log += "tab added";
        }
        else log += "tab already there";
        // five tabs + the gold must fit where four did: tighter spacing, slimmer buttons
        var bagBtn = manager.tabs[manager.FindTab("BAG")].tabButton;
        var hl2 = bagBtn != null ? bagBtn.transform.parent.GetComponent<HorizontalLayoutGroup>() : null;
        if (hl2 != null)
        {
            Undo.RecordObject(hl2, "Bag Tab"); hl2.spacing = 10f;
            foreach (Transform c in hl2.transform)
            {
                if (!c.name.StartsWith("Button")) continue;
                var r = (RectTransform)c; Undo.RecordObject(r, "Bag Tab");
                r.sizeDelta = new Vector2(150f, r.sizeDelta.y);
                var t = c.GetComponentInChildren<TMP_Text>(true);
                if (t != null) { Undo.RecordObject(t, "Bag Tab"); t.enableAutoSizing = true; t.fontSizeMax = Mathf.Max(t.fontSizeMax, t.fontSize); t.fontSizeMin = 14f; }
            }
            log += ", tab bar fitted";
        }
        if (ctrl != null && !ctrl.usableTabs.Exists(n => string.Equals(n, "BAG", System.StringComparison.OrdinalIgnoreCase)))
        {
            Undo.RecordObject(ctrl, "Bag Tab");
            ctrl.usableTabs.Add("BAG"); EditorUtility.SetDirty(ctrl); log += ", usable";
        }
        EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
        return log + " (scene " + manager.gameObject.scene.name + " - save it to keep)";
    }

    static string RelPath(Transform t, Transform root)
    {
        string p = "";
        for (Transform x = t; x != null; x = x.parent) { if (x == root) return p; p = p == "" ? x.name : x.name + "/" + p; }
        return null;
    }

    // ------------------------------------------------------------------ the covers in the world

    public static string MakeCoversCollectable()
    {
        int n = 0;
        foreach (var lp in Object.FindObjectsByType<LocalizedPoster>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!lp.name.StartsWith("GamePower Cover ")) continue;
            string num = lp.name.Substring("GamePower Cover ".Length).Split(' ')[0];
            if (!int.TryParse(num, out int cell) || cell < 1 || cell > 9) continue;
            var pick = lp.GetComponent<KeyItemPickup>();
            if (pick == null) { pick = Undo.AddComponent<KeyItemPickup>(lp.gameObject); n++; }
            pick.itemId = GamePowerIds[cell - 1];
            pick.promptOut = 0.3f; pick.promptUp = 0.45f;
            EditorUtility.SetDirty(pick);
            EditorSceneManager.MarkSceneDirty(lp.gameObject.scene);
        }
        return n + " covers made collectable";
    }

    static void Folder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        Folder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
