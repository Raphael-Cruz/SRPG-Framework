using System.Collections.Generic;
using System.IO;
using System.Linq;
using InGameMenu.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Gunnar's journal, the in-game menu's JOURNAL tab (menu SRPG/Journal/...). Run in this order:
///  1. Import Art: Resources/UI/DiaryMenu as sprites.
///  2. Evidence Content: picture, short sentence and key details of each evidence (only the fields still empty).
///  3. Build Panel: Resources/UI/Menu/JournalPanel (asks before replacing it: it is yours to edit).
///  4. Add Tab To Menu: the panel and its button in the open scene's in-game menu (Kirkestrand), not added twice.
///  5. Build Shortcut: Resources/UI/Investigation/JournalShortcut, the small journal in the corner of the screen.
/// Test As Gunnar (while in Play): Gunnar takes over in Jernborough at once, from wherever the test is.
/// The book is laid out in the pixels of Diarybackground.png (1672 x 941).
/// </summary>
public static class JournalBuilder
{
    const string Art = "Assets/Resources/UI/DiaryMenu/";
    const string PanelPath = "Assets/Resources/UI/Menu/JournalPanel.prefab";
    const float BW = 1672f, BH = 941f;

    static readonly Color Ink = new Color(0.17f, 0.11f, 0.07f, 1f), InkSoft = new Color(0.27f, 0.18f, 0.11f, 1f);
    static readonly Color Bone = new Color(0.86f, 0.77f, 0.62f, 1f), Bronze = new Color(0.72f, 0.55f, 0.35f, 1f), Gold = new Color(0.93f, 0.76f, 0.46f, 1f);

    static TMP_FontAsset Font => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Fonts/EBGaramond-VariableFont_wght SDF.asset");
    static Sprite S(string n) => AssetDatabase.LoadAssetAtPath<Sprite>(Art + n + ".png");

    // ------------------------------------------------------------------ 1. art

    [MenuItem("SRPG/Journal/1. Import Art")]
    static void ArtMenu() { Debug.Log("[Journal] " + ImportArt()); }

    public static string ImportArt()
    {
        int n = 0;
        foreach (string f in Directory.GetFiles(Art, "*.png", SearchOption.AllDirectories))
        {
            string p = f.Replace('\\', '/');
            var ti = AssetImporter.GetAtPath(p) as TextureImporter;
            if (ti == null || (ti.textureType == TextureImporterType.Sprite && ti.spriteImportMode == SpriteImportMode.Single)) continue;
            ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true; ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Clamp;   // mipmaps: thumbnails stay clean
            if (Path.GetFileName(p).StartsWith("interpretation")) ti.spriteBorder = Vector4.one * (p.Contains("Glow") ? 60f : 40f);
            ti.maxTextureSize = 2048; ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport(); n++;
        }
        return n + " textures imported as sprites";
    }

    // ------------------------------------------------------------------ 2. content

    static LocalizedText L(string en, string pt) => new LocalizedText(en, pt);
    static ClueData.Detail D(string en, string pt, string ven, string vpt) => new ClueData.Detail { label = L(en, pt), value = L(ven, vpt) };

    [MenuItem("SRPG/Journal/2. Evidence Content (empty fields only)")]
    static void ContentMenu() { Debug.Log("[Journal] " + Content()); }

    public static string Content()
    {
        int n = 0; string missing = "";
        void E(string id, string en, string pt, params ClueData.Detail[] details)
        {
            var c = AssetDatabase.LoadAssetAtPath<ClueData>("Assets/Resources/Investigation/Clues/Clue - " + id + ".asset");
            if (c == null) { missing += id + " "; return; }
            if (string.IsNullOrEmpty(c.shortText.en)) c.shortText = L(en, pt);
            if (c.keyDetails.Count == 0) c.keyDetails = new List<ClueData.Detail>(details);
            // placeholder pictures (the final ones come from the user); a picture chosen by hand stays
            if (c.icon == null || c.icon.name == "ph_" + id) c.icon = S(c.category == ClueData.Category.Evidence ? "Photos/ph_evidence" : "Photos/ph_witness");
            EditorUtility.SetDirty(c); n++;
        }
        E("missing_supplies", "Food, medicine and lamp oil are gone. Pricier goods were left.", "Levaram comida, remédio e óleo. Coisa mais cara ficou para trás.",
            D("Taken", "Levaram", "Food, medicine and lamp oil", "Comida, remédios e óleo de lamparina"), D("Left behind", "Deixaram", "Valuable goods", "Mercadorias de valor"));
        E("untouched_cargo", "Weapons and machine parts were within reach. Nobody took them.", "Armas e peças estavam à mão. Ninguém levou.",
            D("Left behind", "Deixaram", "Weapons, iron fittings and parts", "Armas, ferragens e peças"), D("Within reach", "Ao alcance", "Yes", "Sim"));
        E("controlled_access", "Locked after the last shift, but plenty of people have keys.", "Trancado depois do último turno, mas muita gente tem a chave.",
            D("Keys", "Chaves", "Several employees and the station office", "Vários funcionários e o escritório da estação"), D("Locked", "Trancado", "After the last shift", "Depois do último turno"));
        E("unobserved_intrusion", "Found open in the morning. Nobody saw the break-in.", "Amanheceu aberto. Ninguém viu a invasão.",
            D("Witnesses", "Testemunhas", "None", "Nenhuma"), D("Loading schedule", "Horário de carga", "Known to every railway worker", "Todo funcionário conhecia"));
        E("delayed_response", "The guards answered the alarm at different times.", "Os guardas atenderam ao alarme em momentos diferentes.",
            D("Alarm", "Alarme", "Answered late", "Atendido com atraso"), D("Raiders", "Invasores", "Already leaving", "Já estavam de saída"));
        E("unverified_positions", "Voss can't say whether the eastern exit was really guarded.", "Voss não garante que a saída leste estava mesmo vigiada.",
            D("Post", "Posto", "Eastern exit", "Saída leste"), D("Guards", "Guardas", "Assigned, not confirmed", "Escalados, sem confirmação"));
        E("familiar_movement", "They crossed the yard without hesitating and dodged the guards.", "Cruzaram o pátio sem hesitar e desviaram dos guardas.",
            D("Way out", "Caminho", "Across the rail yard", "Pelo meio do pátio"), D("Fighting", "Confronto", "Avoided", "Evitado"));
        E("security_routine", "The roster is written down, and changes go through the office.", "A escala fica por escrito, e toda troca passa pelo escritório.",
            D("Roster", "Escala", "Written", "Por escrito"), D("Changes", "Trocas", "Through the station office", "Pelo escritório da estação"));
        E("damaged_machinery", "The loading crane was put out of action. Hardly an accident.", "O guindaste foi inutilizado. Acidente, dificilmente.",
            D("Damaged", "Danificado", "Crane and smaller mechanisms", "Guindaste e mecanismos menores"), D("Accident", "Acidente", "The foreman doubts it", "O mestre duvida"));
        E("crane_inspection", "Mayinar worked on the crane that day. No fault was reported.", "Mayinar cuidou do guindaste naquele dia. Ninguém relatou defeito.",
            D("Assigned", "Responsável", "Mayinar", "Mayinar"), D("Faults reported", "Defeitos relatados", "None", "Nenhum"));
        E("workshop_access", "Many people have keys, and nobody knows who locked up.", "Muita gente tem a chave, e ninguém sabe quem trancou.",
            D("Keys", "Chaves", "Several employees and the station office", "Vários funcionários e o escritório da estação"), D("Locked by", "Quem trancou", "Unknown", "Não se sabe"));
        E("selective_interference", "One small part stops the crane, if you know which one.", "Uma peça pequena para o guindaste. É só saber qual.",
            D("Target", "Alvo", "One small part", "Uma única peça pequena"), D("Takes", "Exige", "Some mechanical knowledge", "Algum conhecimento de mecânica"));
        E("unidentified_passersby", "Liv saw people in the street, but not their faces.", "Liv viu gente passando na rua, mas não viu os rostos.",
            D("Seen", "Visto", "People going down the street", "Gente passando na rua"), D("Faces", "Rostos", "Not seen", "Não deu para ver"));

        // ---- physical evidence
        E("empty_shelves", "A few sections were emptied. The rest was barely touched.", "Algumas seções foram esvaziadas. No resto, quase não mexeram.",
            D("Emptied", "Esvaziadas", "Only certain sections", "Só algumas seções"), D("Rest of the stock", "Resto do estoque", "Barely disturbed", "Quase intacto"));
        E("untouched_crates", "Weapons, fittings and parts, still sealed.", "Armas, ferragens e peças, ainda lacradas.",
            D("Contents", "Conteúdo", "Weapons, iron fittings and parts", "Armas, ferragens e peças"), D("Seals", "Lacres", "Unbroken", "Inteiros"));
        E("cut_padlock", "Cut clean through. The door itself wasn't forced.", "Cortado de uma vez só. A porta não foi arrombada.",
            D("Cut", "Corte", "Clean, in one go", "Limpo, de uma vez"), D("Door", "Porta", "No signs of force", "Sem marcas de arrombamento"));
        E("duty_roster", "Who stood where that night. Two men at the eastern exit.", "Quem estava em cada posto. Dois homens na saída leste.",
            D("Eastern exit", "Saída leste", "Two men assigned", "Dois homens escalados"), D("Shows", "Mostra", "Every post of the night", "Todos os postos da noite"));
        E("alarm_bell", "It works, but it can't be heard all over the station.", "Funciona, mas não dá para ouvir em toda a estação.",
            D("Condition", "Estado", "Working, not tampered with", "Funciona, ninguém mexeu"), D("Reach", "Alcance", "Only part of the station", "Só parte da estação"));
        E("incident_log", "It has the alarm, but not when each guard left his post.", "Registra o alarme, mas não quando cada guarda saiu.",
            D("Recorded", "Registrado", "The alarm and the response", "O alarme e a resposta"), D("Missing", "Falta", "When each guard left his post", "A hora em que cada guarda saiu"));
        E("disabled_crane", "The frame is intact. Someone tampered with the lock.", "A estrutura está inteira. Mexeram na trava.",
            D("Frame", "Estrutura", "Intact", "Inteira"), D("Locking mechanism", "Mecanismo de trava", "Tampered with", "Alguém mexeu"));
        E("displaced_components", "Parts taken out and set aside. It looks deliberate.", "Peças tiradas e deixadas de lado. Parece proposital.",
            D("Parts", "Peças", "Removed or moved", "Retiradas ou trocadas de lugar"), D("When", "Quando", "Impossible to tell", "Não dá para saber"));
        E("maintenance_record", "The crane's last inspection: Mayinar. No faults noted.", "Última inspeção do guindaste: Mayinar. Nenhum defeito anotado.",
            D("Last inspection", "Última inspeção", "Mayinar", "Mayinar"), D("Faults noted", "Defeitos anotados", "None", "Nenhum"));
        E("livs_window", "Only part of the street can be seen from here.", "Daqui só se vê uma parte da rua.",
            D("View", "Vista", "Part of the street", "Uma parte da rua"), D("Faces", "Rostos", "Too far and too dark", "Longe e escuro demais"));
        E("street_lamp", "It lights a small stretch. The rest stays dark.", "Ilumina só um trecho. O resto fica no breu.",
            D("Lit", "Iluminado", "One stretch of the street", "Um trecho da rua"), D("The rest", "O resto", "Almost completely dark", "Quase no breu"));
        AssetDatabase.SaveAssets();
        return n + " entries" + (missing == "" ? "" : ", missing: " + missing);
    }

    // ------------------------------------------------------------------ 3. panel

    [MenuItem("SRPG/Journal/3. Build Panel")]
    static void PanelMenu()
    {
        if (File.Exists(PanelPath) && !EditorUtility.DisplayDialog("Journal", "JournalPanel.prefab already exists. Replace it? Your changes to it are lost.", "Replace", "Cancel")) return;
        Debug.Log("[Journal] " + BuildPanel(true));
    }

    // a rect placed by its centre in the book's pixels (y down, as in the picture)
    static RectTransform At(Transform parent, string name, float cx, float cy, float w, float h)
    {
        var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(cx, -cy); rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    static RectTransform Full(Transform parent, string name)
    {
        var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rt.SetParent(parent, false); rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        return rt;
    }

    static Image Img(RectTransform rt, Sprite s, Color c, bool ray = false)
    {
        var i = rt.gameObject.AddComponent<Image>(); i.sprite = s; i.color = c; i.raycastTarget = ray;
        return i;
    }

    static TMP_Text Txt(Transform parent, string name, float left, float cy, float w, float h, float size, Color c, TextAlignmentOptions al, FontStyles st = FontStyles.Normal, float min = 12f)
    {
        var rt = At(parent, name, left + w * 0.5f, cy, w, h);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.font = Font; t.fontSize = size; t.color = c; t.alignment = al; t.fontStyle = st; t.text = name; t.raycastTarget = false;
        t.enableAutoSizing = true; t.fontSizeMax = size; t.fontSizeMin = min;
        t.textWrappingMode = h > size * 1.9f ? TextWrappingModes.Normal : TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Ellipsis;
        return t;
    }

    // a window that shows a picture covering it (cut at the edges)
    static Image Window(RectTransform mask)
    {
        mask.gameObject.AddComponent<RectMask2D>();
        var p = Full(mask, "Picture"); var i = Img(p, null, Color.white);
        var f = p.gameObject.AddComponent<AspectRatioFitter>(); f.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; f.aspectRatio = 2.26f;
        return i;
    }

    static void Btn(RectTransform rt, Graphic g)
    {
        var b = rt.gameObject.AddComponent<Button>(); b.targetGraphic = g;
        var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
    }

    public static string BuildPanel(bool overwrite)
    {
        if (File.Exists(PanelPath) && !overwrite) return "panel already there";
        if (S("Diarybackground") == null || S("markerSelected") == null) return "import the art first";
        var root = new GameObject("JournalPanel", typeof(RectTransform));
        try
        {
            ((RectTransform)root.transform).sizeDelta = new Vector2(1601f, 687f);
            var ui = root.AddComponent<JournalPanelUI>();
            ui.markerIdle = S("leftPageMarkers"); ui.markerOn = S("markerSelected"); ui.noPicture = S("Photos/ph_witness"); ui.turnSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/OST/Sounds/turnpage.mp3");
            ui.placeIcons = new[] { S("Icons/ic_warehouse"), S("Icons/ic_shield"), S("Icons/ic_gear"), S("Icons/ic_houses") };

            var book = (RectTransform)new GameObject("Book", typeof(RectTransform)).transform;
            book.SetParent(root.transform, false); book.sizeDelta = new Vector2(BW, BH); book.anchoredPosition = new Vector2(-15f, 24f); book.localScale = Vector3.one * 0.97f;

            // the big picture lies behind the book: its window is a hole in the page
            var hole = At(book, "RightPhoto", 1306f, 364.5f, 532f, 240f);
            Img(Full(hole, "Back"), null, new Color(0.055f, 0.043f, 0.035f, 1f));       // no picture: a dark page
            Window(hole);
            Img(Full(book, "Background"), S("Diarybackground"), Color.white);
            var ab = Full(book, "AnalysisBackground"); Img(ab, S("Diarybackground-Evidence"), Color.white); ab.gameObject.SetActive(false);

            // ---- markers on the left cover
            var marks = Full(book, "Markers");
            Mark(marks, "Witnesses", 222f, "Icons/ic_people", true); Mark(marks, "Evidence", 303f, "Icons/ic_cube", false); Mark(marks, "Context", 384f, "Icons/ic_quill", false); Mark(marks, "Analysis", 465f, "Icons/ic_scales", false);

            // ---- left page
            var left = Full(book, "LeftPage");
            Txt(left, "Title", 452f, 179f, 490f, 44f, 37f, Ink, TextAlignmentOptions.Left);
            Txt(left, "Subtitle", 452f, 211f, 490f, 28f, 20f, InkSoft, TextAlignmentOptions.Left, FontStyles.Italic);
            Img(At(left, "Rule", 657f, 237f, 580f, 22f), S("Icons/ic_rule"), new Color(Ink.r, Ink.g, Ink.b, 0.75f));
            Txt(left, "Empty", 400f, 480f, 514f, 120f, 27f, InkSoft, TextAlignmentOptions.Center, FontStyles.Italic);
            var slots = Full(left, "Slots");
            for (int i = 0; i < 3; i++) SlotAt(slots, "Slot " + (i + 1), 657f, 332f + i * 167f);
            var pages = Full(left, "Pages");
            var pv = At(pages, "Prev", 608f, 788f, 36f, 36f); pv.localScale = new Vector3(-1f, 1f, 1f); Btn(pv, Img(pv, S("Icons/ic_arrow"), Ink, true));
            var nx = At(pages, "Next", 746f, 788f, 36f, 36f); Btn(nx, Img(nx, S("Icons/ic_arrow"), Ink, true));
            Txt(pages, "Page", 632f, 788f, 90f, 34f, 25f, Ink, TextAlignmentOptions.Center);

            // ---- right page
            var right = Full(book, "RightPage");
            Txt(right, "Title", 1056f, 197f, 500f, 40f, 31f, Bone, TextAlignmentOptions.Center);
            Img(At(right, "Ornament", 1306f, 230f, 490f, 34f), S("Icons/ic_ornament"), Bronze);
            Txt(right, "Text", 1060f, 551f, 492f, 108f, 22f, Bone, TextAlignmentOptions.TopLeft);
            Img(At(right, "LineLeft", 1130f, 631f, 150f, 16f), S("Icons/ic_rule"), Bronze); Img(At(right, "LineRight", 1482f, 631f, 150f, 16f), S("Icons/ic_rule"), Bronze);
            Txt(right, "DetailsTitle", 1212f, 631f, 188f, 26f, 18f, Bronze, TextAlignmentOptions.Center);
            for (int i = 0; i < 3; i++)
            {
                var t = Txt(right, "Detail " + (i + 1), 1092f, 662f + i * 28f, 460f, 27f, 19f, Bone, TextAlignmentOptions.Left);
                t.characterSpacing = -1.5f;
                Img(At(t.transform, "Star", -20f, 13.5f, 17f, 17f), S("Icons/ic_star"), Bronze);
            }
            Img(At(right, "Rule", 1306f, 746f, 500f, 18f), S("Icons/ic_rule"), new Color(Bronze.r, Bronze.g, Bronze.b, 0.7f));
            var vb = At(right, "ViewButton", 1311f, 785f, 254f, 74f); Btn(vb, Img(vb, S("evidenceButton"), Color.white, true));
            Img(At(vb, "Icon", 53f, 36f, 24f, 24f), S("Icons/ic_lens"), Gold);
            Txt(vb, "Label", 72f, 36f, 130f, 26f, 17f, Gold, TextAlignmentOptions.Center);


            var sheet = At(book, "PageTurn", 1300f, 484f, 604f, 694f); Group(sheet); Img(Full(sheet, "Paper"), S("pageSheet"), Color.white); Img(Full(sheet, "Shade"), null, new Color(0.08f, 0.04f, 0.02f, 0f));
            sheet.pivot = new Vector2(0f, 0.5f); sheet.anchoredPosition -= new Vector2(302f, 0f); sheet.gameObject.SetActive(false);   // it turns round the spine
            Analysis(book);
            Viewer(root.transform);
            PrefabUtility.SaveAsPrefabAsset(root, PanelPath);
        }
        finally { Object.DestroyImmediate(root); }
        return "panel built";
    }

    static void Mark(Transform parent, string name, float y, string icon, bool on)
    {
        var m = At(parent, name, 204f, y, 242f, 74f);
        m.gameObject.AddComponent<CanvasGroup>();
        Btn(m, Img(m, null, new Color(0f, 0f, 0f, 0f), true));
        // the plates' drawing is a little off their centre
        var pl = At(m, "Plate", 118.5f, 40.5f, 261f, 105f); var pi = Img(pl, S(on ? "markerSelected" : "leftPageMarkers"), Color.white); pi.SetNativeSize();
        Color c = on ? new Color(0.98f, 0.88f, 0.62f, 1f) : new Color(0.72f, 0.60f, 0.42f, 1f);
        Img(At(m, "Icon", 50f, 37f, 44f, 44f), S(icon), c);
        Txt(m, "Label", 84f, 37f, 134f, 32f, 20f, c, TextAlignmentOptions.Left);
    }

    static void SlotAt(Transform parent, string name, float cx, float cy)
    {
        var s = At(parent, name, cx, cy, 563f, 150f);                          // the card's drawing, without its empty border
        var hit = Img(s, null, new Color(0f, 0f, 0f, 0f), true); Btn(s, hit);
        Window(At(s, "Mask", 105f, 72f, 190f, 124f));                          // behind the card: its window is a hole
        Img(At(s, "Card", 280f, 75f, 600f, 159f), S("EvidenceSlot"), Color.white);
        Txt(s, "Title", 214f, 30f, 316f, 34f, 26f, Ink, TextAlignmentOptions.Left, FontStyles.Bold).characterSpacing = -5f;
        Txt(s, "Text", 214f, 77f, 326f, 56f, 21f, InkSoft, TextAlignmentOptions.TopLeft);
        Img(At(s, "PlaceIcon", 227f, 124f, 25f, 25f), S("Icons/ic_warehouse"), Ink);
        Txt(s, "Source", 248f, 124f, 290f, 26f, 18f, InkSoft, TextAlignmentOptions.Left);
        var sel = Full(s, "Selected");
        Img(At(sel, "Glow", 281.5f, 75f, 660f, 212f), S("slotSelected"), Color.white);
        Img(At(sel, "Pick", 556f, 75f, 28f, 28f), S("Icons/ic_pick"), new Color(0.12f, 0.08f, 0.05f, 1f));
    }

    static TMP_FontAsset Hand => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(HandPath);
    const string HandPath = "Assets/TextMesh Pro/Fonts/Satisfy-Regular SDF.asset";

    /// <summary>The handwriting font (Satisfy, Apache License 2.0) with the letters of English and Portuguese, fixed atlas.</summary>
    public static string HandFont()
    {
        if (Hand != null) return "font already there";
        var ttf = AssetDatabase.LoadAssetAtPath<Font>("Assets/TextMesh Pro/Fonts/Satisfy-Regular.ttf");
        if (ttf == null) return "no Satisfy-Regular.ttf";
        var fa = TMP_FontAsset.CreateFontAsset(ttf, 72, 8, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
        var sb = new System.Text.StringBuilder(); for (char c = ' '; c <= '~'; c++) sb.Append(c);
        sb.Append("ÀÁÂÃÇÉÊÍÓÔÕÚÜàáâãçéêíóôõúü\u00A0\u2013\u2014\u2018\u2019\u201C\u201D\u2026ªº");
        fa.TryAddCharacters(sb.ToString(), out string missing);
        fa.name = "Satisfy-Regular SDF"; fa.atlasPopulationMode = AtlasPopulationMode.Static;
        fa.fallbackFontAssetTable = new List<TMP_FontAsset> { Font };
        AssetDatabase.CreateAsset(fa, HandPath);
        fa.atlasTexture.name = "Satisfy-Regular Atlas"; AssetDatabase.AddObjectToAsset(fa.atlasTexture, fa);
        fa.material.name = "Satisfy-Regular Material"; AssetDatabase.AddObjectToAsset(fa.material, fa);
        AssetDatabase.SaveAssets(); AssetDatabase.ImportAsset(HandPath);
        return "font made" + (string.IsNullOrEmpty(missing) ? "" : ", missing: " + missing);
    }

    static CanvasGroup Group(RectTransform rt) => rt.gameObject.AddComponent<CanvasGroup>();

    // the ANALYSIS page (AnalysisPageUI): the slots on the left page, Gunnar's notes on the right one
    static void Analysis(Transform book)
    {
        var a = Full(book, "Analysis"); a.gameObject.AddComponent<AnalysisPageUI>();
        Txt(a, "Title", 452f, 179f, 490f, 44f, 37f, Ink, TextAlignmentOptions.Left);
        Txt(a, "Subtitle", 452f, 211f, 490f, 28f, 20f, InkSoft, TextAlignmentOptions.Left, FontStyles.Italic);
        Img(At(a, "Rule", 657f, 237f, 580f, 22f), S("Icons/ic_rule"), new Color(Ink.r, Ink.g, Ink.b, 0.75f));

        // ---- the question and the button, under the slots
        var ask = Full(a, "Ask"); Group(ask);
        Img(At(ask, "LineLeft", 435f, 632f, 150f, 16f), S("Icons/ic_rule"), InkSoft); Img(At(ask, "LineRight", 879f, 632f, 150f, 16f), S("Icons/ic_rule"), InkSoft);
        Txt(ask, "Text", 517f, 631f, 280f, 38f, 28f, Ink, TextAlignmentOptions.Center);
        ButtonAt(a, "Examine", 664f, 703f, "Icons/ic_lens");
        Txt(a, "Status", 390f, 799f, 534f, 30f, 19f, InkSoft, TextAlignmentOptions.Center, FontStyles.Italic);

        // ---- the interpretations (before the slots in the hierarchy: the small cards stay on top)
        var ch = Full(a, "Choice"); Group(ch);
        Txt(ch, "Names", 372f, 446f, 570f, 28f, 19f, InkSoft, TextAlignmentOptions.Center, FontStyles.Italic);
        Txt(ch, "Question", 372f, 480f, 570f, 38f, 27f, Ink, TextAlignmentOptions.Center);
        for (int i = 0; i < 2; i++)
        {
            var o = At(ch, "Option " + (i + 1), i == 0 ? 510f : 804f, 610f, 284f, 218f); Group(o);
            var gl = At(o, "Glow", 142f, 109f, 326f, 260f); var gi = Img(gl, S("interpretationGlow"), Color.white); gi.type = Image.Type.Sliced;
            var card = Img(Full(o, "Card"), S("interpretationCard"), Color.white, true); card.type = Image.Type.Sliced; Btn(o, card);
            Txt(o, "Title", 28f, 49f, 228f, 48f, 22f, Ink, TextAlignmentOptions.Center, FontStyles.Bold).characterSpacing = -4f;
            Img(At(o, "Ornament", 142f, 83f, 220f, 20f), S("Icons/ic_ornament"), InkSoft);
            Txt(o, "Text", 28f, 147f, 228f, 104f, 19f, InkSoft, TextAlignmentOptions.Top);
        }
        ButtonAt(ch, "Confirm", 664f, 757f, "Icons/ic_scales").localScale = Vector3.one * 0.86f;

        // ---- the two slots; their pixels are those of analysisSlot.png (424 x 448)
        var pair = Full(a, "Pair");
        var link = At(pair, "Link", 657f, 425f, 60f, 60f); Group(link);
        Img(At(link, "Glow", 30f, 30f, 92f, 92f), S("spark"), new Color(1f, 0.72f, 0.28f, 0.85f)); Img(At(link, "Line", 30f, 30f, 66f, 5f), null, new Color(0.62f, 0.38f, 0.12f, 1f)); Img(At(link, "Star", 30f, 30f, 46f, 46f), S("Icons/ic_star"), new Color(0.55f, 0.30f, 0.08f, 1f));
        for (int i = 0; i < 2; i++)
        {
            var s = At(pair, "Slot " + (i + 1), i == 0 ? 485f : 809f, 425f, 424f, 448f); s.localScale = Vector3.one * 0.8f;
            var hit = Img(s, null, new Color(0f, 0f, 0f, 0f), true); Btn(s, hit);
            var sh = Full(s, "Shadow"); Group(sh); Img(Full(sh, "Shape"), S("analysisSlotShadow"), Color.white);
            Img(At(sh, "Icon", 224f, 170f, 96f, 96f), S(i == 0 ? "Icons/ic_people" : "Icons/ic_cube"), new Color(0.90f, 0.80f, 0.64f, 0.55f));
            Txt(sh, "Text", 84f, 285f, 280f, 90f, 29f, new Color(0.95f, 0.87f, 0.73f, 0.9f), TextAlignmentOptions.Center, FontStyles.Italic);
            var c = Full(s, "Card"); Group(c);
            Window(At(c, "Mask", 223f, 154f, 294f, 168f));
            Img(Full(c, "Frame"), S("analysisSlot"), Color.white);
            Img(At(c, "KindIcon", 106f, 46f, 34f, 34f), S(i == 0 ? "Icons/ic_people" : "Icons/ic_cube"), Bone);
            Txt(c, "Kind", 142f, 46f, 208f, 30f, 21f, Bone, TextAlignmentOptions.Center);
            Txt(c, "Title", 84f, 260f, 280f, 38f, 28f, Ink, TextAlignmentOptions.Center, FontStyles.Bold).characterSpacing = -5f;
            Img(At(c, "Ornament", 224f, 285f, 260f, 22f), S("Icons/ic_ornament"), InkSoft);
            Txt(c, "Text", 84f, 332f, 280f, 76f, 23f, InkSoft, TextAlignmentOptions.Center);
            Txt(c, "Source", 88f, 387f, 272f, 28f, 19f, Ink, TextAlignmentOptions.Center);
            Img(At(s, "Glow", 212f, 224f, 484f, 508f), S("analysisSlotGlow"), Color.white);
        }

        // ---- Gunnar's notes: a loose sheet on the right page (gunnarNotes.png, 449 x 767)
        var n = At(a, "Notes", 1312f, 520f, 449f, 767f); Group(n); n.localScale = Vector3.one * 0.98f;
        Img(At(n, "Shadow", 243f, 362f, 470f, 740f), S("analysisSlotShadow"), new Color(1f, 1f, 1f, 0.75f));
        Img(Full(n, "Paper"), S("gunnarNotes"), Color.white);
        Txt(n, "Title", 134f, 68f, 262f, 36f, 27f, Ink, TextAlignmentOptions.Left);
        Img(At(n, "Rule", 236f, 98f, 330f, 16f), S("Icons/ic_rule"), InkSoft);
        var t = Txt(n, "Text", 72f, 262f, 330f, 300f, 33f, new Color(0.13f, 0.08f, 0.05f, 1f), TextAlignmentOptions.TopLeft, FontStyles.Normal, 20f);
        t.font = Hand; t.lineSpacing = -14f; t.text = "";
        var tip = At(n, "Tip", 0f, 0f, 54f, 54f); var ti = Img(tip, S("spark"), Color.white);
        var hw = t.gameObject.AddComponent<HandwrittenNote>(); hw.tip = ti; hw.spark = S("spark"); hw.sound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/OST/Sounds/writing.mp3");

        // ---- the list of what can go in a slot (in the place of the notes)
        var l = Full(a, "List"); Group(l);
        Txt(l, "Title", 1052f, 187f, 510f, 40f, 31f, Ink, TextAlignmentOptions.Center);
        Img(At(l, "Ornament", 1307f, 220f, 490f, 34f), S("Icons/ic_ornament"), InkSoft);
        Txt(l, "Empty", 1052f, 480f, 510f, 60f, 26f, InkSoft, TextAlignmentOptions.Center, FontStyles.Italic);
        var rows = Full(l, "Rows");
        for (int i = 0; i < 5; i++)
        {
            var w = At(rows, "Row " + (i + 1), 1307f, 295f + i * 100f, 510f, 90f); var wi = Img(w, null, new Color(0.35f, 0.22f, 0.12f, 0.16f), true); Btn(w, wi);
            Img(At(w, "Edge", 87f, 45f, 150f, 76f), null, new Color(0.16f, 0.10f, 0.06f, 1f)); Window(At(w, "Mask", 87f, 45f, 144f, 70f));
            Txt(w, "Title", 178f, 31f, 320f, 34f, 25f, Ink, TextAlignmentOptions.Left, FontStyles.Bold).characterSpacing = -4f;
            Txt(w, "Source", 178f, 62f, 320f, 28f, 19f, InkSoft, TextAlignmentOptions.Left);
            var sel = At(w, "Selected", 255f, 45f, 566f, 146f); var si = Img(sel, S("interpretationGlow"), Color.white); si.type = Image.Type.Sliced;
        }
        var pv = At(l, "Prev", 1258f, 795f, 32f, 32f); pv.localScale = new Vector3(-1f, 1f, 1f); Btn(pv, Img(pv, S("Icons/ic_arrow"), Ink, true));
        var nx = At(l, "Next", 1356f, 795f, 32f, 32f); Btn(nx, Img(nx, S("Icons/ic_arrow"), Ink, true));
        Txt(l, "Page", 1277f, 795f, 60f, 30f, 22f, Ink, TextAlignmentOptions.Center);
        a.gameObject.SetActive(false);
    }

    // the user's button plate (evidenceButton.png, drawn a little off its centre), one and a half times its size
    static RectTransform ButtonAt(Transform parent, string name, float cx, float cy, string icon)
    {
        var b = At(parent, name, cx, cy, 400f, 117f); Group(b);
        Img(At(b, "Glow", 193f, 58f, 420f, 130f), S("spark"), new Color(1f, 0.70f, 0.25f, 0.6f));
        var p = Img(Full(b, "Plate"), S("evidenceButton"), Color.white, true); Btn(b, p);
        Img(At(b, "Icon", 76f, 57f, 30f, 30f), S(icon), Gold);
        Txt(b, "Label", 98f, 57f, 212f, 32f, 20f, Gold, TextAlignmentOptions.Center);
        return b;
    }

    static void Viewer(Transform root)
    {
        var v = (RectTransform)new GameObject("Viewer", typeof(RectTransform)).transform;
        v.SetParent(root, false); v.anchoredPosition = new Vector2(-15f, 10f); v.sizeDelta = new Vector2(1620f, 760f);
        Btn(v, Img(v, null, new Color(0.02f, 0.015f, 0.01f, 0.93f), true));
        var fr = At(v, "Frame", 810f, 352f, 1186f, 530f); Img(fr, null, new Color(0.50f, 0.37f, 0.22f, 1f));
        Img(At(fr, "Inner", 593f, 265f, 1180f, 524f), null, new Color(0.06f, 0.045f, 0.035f, 1f));
        Window(At(fr, "Mask", 593f, 265f, 1164f, 508f));
        Txt(v, "Title", 210f, 48f, 1200f, 48f, 36f, Bone, TextAlignmentOptions.Center);
        Txt(v, "Thought", 260f, 676f, 1100f, 84f, 27f, new Color(0.78f, 0.72f, 0.62f, 1f), TextAlignmentOptions.Center);
        v.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ 5. shortcut on the screen

    const string ShortcutPath = "Assets/Resources/UI/Investigation/JournalShortcut.prefab";

    [MenuItem("SRPG/Journal/5. Build Shortcut")]
    static void ShortcutMenu()
    {
        if (File.Exists(ShortcutPath) && !EditorUtility.DisplayDialog("Journal", "JournalShortcut.prefab already exists. Replace it? Your changes to it are lost.", "Replace", "Cancel")) return;
        Debug.Log("[Journal] " + BuildShortcut());
    }

    public static string BuildShortcut()
    {
        Sprite G(string n) => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/UI/Glyphs/" + n + ".png");
        if (S("diaryIcon") == null) return "import the art first";
        var go = new GameObject("JournalShortcut", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        try
        {
            var cv = go.GetComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 15;
            var cs = go.GetComponent<CanvasScaler>(); cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; cs.referenceResolution = new Vector2(1920f, 1080f); cs.matchWidthOrHeight = 1f;
            var ui = go.AddComponent<JournalShortcutUI>(); ui.keyboard = G("key_blank"); ui.xbox = G("view"); ui.playStation = G("menu_alt");
            var root = (RectTransform)new GameObject("Root", typeof(RectTransform)).transform; root.SetParent(go.transform, false);
            root.anchorMin = root.anchorMax = new Vector2(1f, 0f); root.sizeDelta = new Vector2(180f, 130f); root.anchoredPosition = new Vector2(-130f, 100f);
            // the pictures carry an empty border of 48 px around the book (608 x 338)
            Img(At(root, "Glow", 90f, 50f, 180f, 100f), S("diaryIconGlow"), new Color(1f, 1f, 1f, 0.4f));
            Img(At(root, "Icon", 90f, 50f, 180f, 100f), S("diaryIcon"), Color.white);
            var b = At(root, "Button", 26f, 78f, 58f, 58f); Img(b, G("key_blank"), Color.white);
            Txt(b, "Key", 14f, 29f, 30f, 30f, 25f, Bone, TextAlignmentOptions.Center, FontStyles.Bold).text = "J";
            var l = Txt(root, "Label", 40f, 103f, 120f, 26f, 19f, Bone, TextAlignmentOptions.Center); l.text = "JOURNAL";
            PrefabUtility.SaveAsPrefabAsset(go, ShortcutPath);
        }
        finally { Object.DestroyImmediate(go); }
        return "shortcut built";
    }

    // ------------------------------------------------------------------ test

    [MenuItem("SRPG/Journal/Test As Gunnar (while in Play)", true)]
    static bool CanTest() => Application.isPlaying;

    [MenuItem("SRPG/Journal/Test As Gunnar (while in Play)")]
    static void TestMenu() { GameManager.Ensure().StartCoroutine(TestAsGunnar()); }

    /// <summary>Brings The Missing Shipment to the investigation (stage 3) and the player to Jernborough. Saves are off until Play stops.</summary>
    public static System.Collections.IEnumerator TestAsGunnar()
    {
        var q = AssetDatabase.LoadAssetAtPath<QuestData>("Assets/Data/Quests/The Missing Shipment.asset");
        if (q == null || ExpeditionTrip.Busy) yield break;
        SaveSystem.Disabled = true;
        if (QuestLog.StageOf(q) < 0) { QuestLog.MakeAvailable(q); QuestLog.Start(q); }
        TestAdvance(q, q.deployFromStage);
        ExplorationDistrict d = ExplorationDistrict.Current;
        if (d == null || !d.gameObject.scene.name.StartsWith("Jernborough"))
        {
            if (!ExpeditionTrip.Go(q)) { Debug.LogWarning("[Journal] could not travel to Jernborough."); yield break; }
            while (ExpeditionTrip.Busy) yield return null;
        }
        TestAdvance(q, 3);
        Debug.Log("[Journal] test: quest at stage " + QuestLog.StageOf(q) + (QuestLog.StageOf(q) == 3 ? ", Gunnar takes over." : " (the investigation is stage 3)."));
    }

    static void TestAdvance(QuestData q, int stage)
    {
        for (int guard = 0; guard < 16 && QuestLog.IsActive(q) && QuestLog.StageOf(q) < stage; guard++)
        {
            int before = QuestLog.StageOf(q); QuestStage st = q.StageAt(before);
            if (st == null) return;
            foreach (QuestObjective o in st.objectives) if (o != null && !string.IsNullOrEmpty(o.id)) QuestLog.Complete(q, o.id);
            if (QuestLog.StageOf(q) == before) return;
        }
    }

    // ------------------------------------------------------------------ 4. the menu (scene)

    [MenuItem("SRPG/Journal/4. Add Tab To Menu")]
    static void TabMenu() { Debug.Log("[Journal] " + AddTab()); }

    public static string AddTab()
    {
        var manager = Object.FindObjectsByType<InGameMenuManager>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
        if (manager == null) return "no in-game menu in the open scenes (open Kirkestrand)";
        var ctrl = Object.FindObjectsByType<InGameMenuController>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
        int bag = manager.FindTab("BAG");
        if (bag < 0 || manager.tabs[bag].panelRoot == null || manager.tabs[bag].tabButton == null) return "the menu has no BAG tab to copy";
        string log = "tab already there";
        if (manager.FindTab("JOURNAL") < 0)
        {
            var bt = manager.tabs[bag];
            Undo.RecordObject(manager, "Journal Tab");
            var panel = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PanelPath), bt.panelRoot.transform.parent);
            Undo.RegisterCreatedObjectUndo(panel, "Journal Tab");
            var pr = (RectTransform)panel.transform; var sr = (RectTransform)bt.panelRoot.transform;
            pr.anchorMin = sr.anchorMin; pr.anchorMax = sr.anchorMax; pr.pivot = sr.pivot; pr.anchoredPosition = sr.anchoredPosition; pr.sizeDelta = sr.sizeDelta; pr.localScale = sr.localScale;
            panel.transform.SetSiblingIndex(bt.panelRoot.transform.GetSiblingIndex() + 1);
            panel.name = "Journal"; panel.SetActive(false);
            var btn = Object.Instantiate(bt.tabButton.gameObject, bt.tabButton.transform.parent);
            Undo.RegisterCreatedObjectUndo(btn, "Journal Tab");
            btn.name = "Button (Journal)";
            btn.transform.SetSiblingIndex(bt.tabButton.transform.GetSiblingIndex() + 1);
            var b = btn.GetComponent<Button>(); b.onClick = new Button.ButtonClickedEvent();
            var label = btn.GetComponentInChildren<TMP_Text>(true); if (label != null) label.text = "JOURNAL";
            Image hl = null;
            if (bt.tabHighlight != null)
            {
                string path = AnimationUtility.CalculateTransformPath(bt.tabHighlight.transform, bt.tabButton.transform);
                Transform h = btn.transform.Find(path); if (h != null) hl = h.GetComponent<Image>();
            }
            btn.SetActive(false);                                              // shown by the menu while the player is Gunnar
            manager.tabs.Insert(bag + 1, new InGameMenuManager.MenuTab { tabName = "JOURNAL", tabButton = b, panelRoot = panel, tabHighlight = hl });
            EditorUtility.SetDirty(manager);
            log = "tab added";
        }
        if (ctrl != null && !ctrl.usableTabs.Exists(n => string.Equals(n, "JOURNAL", System.StringComparison.OrdinalIgnoreCase)))
        {
            Undo.RecordObject(ctrl, "Journal Tab"); ctrl.usableTabs.Add("JOURNAL"); EditorUtility.SetDirty(ctrl); log += ", usable";
        }
        EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
        return log + " (scene " + manager.gameObject.scene.name + ")";
    }
}
