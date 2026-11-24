using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Builds the War Room (the party's headquarters in the Workers District): Tools > SRPG > War Room.
///  1. Build UI Prefabs   - Resources/UI/WarRoom: InteractPrompt, WarRoomHUD, WarRoomBoard (+ icons). Existing
///                          prefabs are kept (delete one to get it rebuilt).
///  2. Build Scene        - Assets/Scenes/WarRoom.unity: the room, its lights, the bed, the planning table, the door
///                          out, the camera, the HUD. If the scene exists, only its "Room (generated)" object is made
///                          again (everything else you added stays) - so do not edit INSIDE that object, or turn
///                          "Rebuild Room" off on its WarRoomGenerated marker.
///  3. Connect to Kirkestrand - adds the scene to the Build Settings and to Kirkestrand's CompanionScenes, and
///                          puts the door "Door_To_WarRoom" + the spawn "WarRoomExit" next to the church.
/// The room sits far from the city (800, 0, 800) and is switched off while the player is elsewhere
/// (ExplorationDistrict), like the Industrial District.
/// </summary>
public static class WarRoomBuilder
{
    const string ScenePath = "Assets/Scenes/WarRoom.unity";
    const string SceneName = "WarRoom";
    const string ArtDir = "Assets/Art/WarRoom";
    const string UIDir = "Assets/Resources/UI/WarRoom";
    const string RoomRootName = "Room (generated)";
    public static readonly Vector3 Origin = new Vector3(800f, 0f, 800f);

    // the room (local metres): x -HX..HX (left..right as the camera sees it), z -HZ..HZ (front..back)
    const float HX = 6f, HZ = 5f, H = 4.5f, T = 0.3f;

    // ====================================================================== 1. UI

    [MenuItem("Tools/SRPG/War Room/1. Build UI Prefabs")]
    public static void BuildUI()
    {
        Directory.CreateDirectory(UIDir);
        Directory.CreateDirectory(ArtDir + "/Icons");
        MakeIcons();
        TMP_FontAsset sans = TMP_Settings.defaultFontAsset;
        TMP_FontAsset serif = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Fonts/EBGaramond-VariableFont_wght SDF.asset");
        if (serif == null) serif = sans;

        SavePrefab(UIDir + "/InteractPrompt.prefab", () => BuildPrompt(sans));
        SavePrefab(UIDir + "/WarRoomHUD.prefab", () => BuildHUD(sans, serif));
        SavePrefab(UIDir + "/WarRoomBoard.prefab", () => BuildBoard(sans, serif));
        AssetDatabase.SaveAssets();
        Debug.Log("[WarRoomBuilder] UI prefabs ready in " + UIDir);
    }

    static void SavePrefab(string path, System.Func<GameObject> build)
    {
        if (File.Exists(path)) return;
        GameObject go = build();
        PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
    }

    static readonly Color Gold = new Color(0.86f, 0.70f, 0.38f, 1f);
    static readonly Color Cream = new Color(0.93f, 0.88f, 0.78f, 1f);
    static readonly Color Panel = new Color(0.05f, 0.045f, 0.04f, 0.86f);

    static GameObject BuildPrompt(TMP_FontAsset font)
    {
        var root = new GameObject("InteractPrompt");
        var p = root.AddComponent<InteractPrompt>();
        p.label = new LocalizedText("USE", "USAR");

        var canvasGo = new GameObject("Canvas", typeof(RectTransform));
        canvasGo.transform.SetParent(root.transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 10;
        canvasGo.AddComponent<CanvasGroup>();
        var crt = (RectTransform)canvasGo.transform;
        crt.sizeDelta = new Vector2(560f, 110f);
        crt.localScale = Vector3.one * 0.0021f;

        // the plate with the label, and the key box on its left
        var plate = Rect("Plate", crt); plate.anchorMin = new Vector2(0f, 0.12f); plate.anchorMax = new Vector2(1f, 0.88f); plate.offsetMin = new Vector2(96f, 0f); plate.offsetMax = Vector2.zero;
        var plateImg = plate.gameObject.AddComponent<Image>(); plateImg.color = new Color(0.05f, 0.045f, 0.04f, 0.78f); plateImg.raycastTarget = false;
        Outline(plate.gameObject, new Color(Gold.r, Gold.g, Gold.b, 0.55f), 2f);

        var label = Text("Label", crt, font, 46f, Cream, FontStyles.Bold, TextAlignmentOptions.Left);
        label.rectTransform.anchorMin = new Vector2(0f, 0.12f); label.rectTransform.anchorMax = new Vector2(1f, 0.88f);
        label.rectTransform.offsetMin = new Vector2(120f, 0f); label.rectTransform.offsetMax = new Vector2(-16f, 0f);
        label.characterSpacing = 6f; label.text = "USAR"; label.textWrappingMode = TextWrappingModes.NoWrap;

        var key = Rect("Key", crt); key.anchorMin = key.anchorMax = new Vector2(0f, 0.5f); key.pivot = new Vector2(0f, 0.5f);
        key.sizeDelta = new Vector2(84f, 84f); key.anchoredPosition = Vector2.zero;
        var keyImg = key.gameObject.AddComponent<Image>(); keyImg.color = new Color(0.10f, 0.09f, 0.07f, 0.95f); keyImg.raycastTarget = false;
        Outline(key.gameObject, Gold, 3f);
        var letter = Text("Letter", key, font, 52f, Gold, FontStyles.Bold, TextAlignmentOptions.Center);
        Stretch(letter.rectTransform); letter.text = "E";
        return root;
    }

    static GameObject BuildHUD(TMP_FontAsset sans, TMP_FontAsset serif)
    {
        var root = new GameObject("WarRoomHUD", typeof(RectTransform));
        var canvas = root.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 50;
        var scaler = root.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
        root.AddComponent<GraphicRaycaster>();
        root.AddComponent<CanvasGroup>();
        var hud = root.AddComponent<WarRoomHUD>();
        hud.party = PartyInOrder();
        var rt = (RectTransform)root.transform;

        // ---- top left: title + objective
        var tl = Rect("TopLeft", rt); Anchor(tl, new Vector2(0f, 1f)); tl.sizeDelta = new Vector2(640f, 210f); tl.anchoredPosition = new Vector2(28f, -24f);
        var tlBg = tl.gameObject.AddComponent<Image>(); tlBg.sprite = Gradient(true); tlBg.color = new Color(0f, 0f, 0f, 0.55f); tlBg.raycastTarget = false;
        var bar = Rect("Accent", tl); bar.anchorMin = new Vector2(0f, 0f); bar.anchorMax = new Vector2(0f, 1f); bar.sizeDelta = new Vector2(4f, 0f); bar.anchoredPosition = new Vector2(2f, 0f);
        var barImg = bar.gameObject.AddComponent<Image>(); barImg.color = Gold; barImg.raycastTarget = false;
        var title = Text("Title", tl, sans, 30f, Cream, FontStyles.Bold, TextAlignmentOptions.TopLeft);
        Box(title.rectTransform, 22f, -14f, 600f, 44f); title.characterSpacing = 4f; title.text = "SALA DE GUERRA  -  DIA 1"; title.textWrappingMode = TextWrappingModes.NoWrap;
        var oh = Text("ObjectiveHeader", tl, sans, 22f, Gold, FontStyles.Bold, TextAlignmentOptions.TopLeft);
        Box(oh.rectTransform, 22f, -66f, 600f, 30f); oh.characterSpacing = 3f; oh.text = "OBJETIVO:";
        var obj = Text("Objectives", tl, sans, 22f, Cream, FontStyles.Normal, TextAlignmentOptions.TopLeft);
        Box(obj.rectTransform, 22f, -98f, 600f, 100f); obj.text = "•  Descanse e prepare o grupo."; obj.fontSizeMin = 14f; obj.lineSpacing = 8f;

        // ---- top right: money
        var tr = Rect("TopRight", rt); Anchor(tr, new Vector2(1f, 1f)); tr.sizeDelta = new Vector2(260f, 90f); tr.anchoredPosition = new Vector2(-28f, -24f);
        var trBg = tr.gameObject.AddComponent<Image>(); trBg.sprite = Gradient(false); trBg.color = new Color(0f, 0f, 0f, 0.55f); trBg.raycastTarget = false;
        var gl = Text("GoldLabel", tr, sans, 18f, new Color(0.75f, 0.72f, 0.65f), FontStyles.Bold, TextAlignmentOptions.TopRight);
        Box(gl.rectTransform, 0f, -10f, 240f, 26f, true); gl.characterSpacing = 4f; gl.text = "Ouro";
        var gold = Text("Gold", tr, serif, 40f, Gold, FontStyles.Bold, TextAlignmentOptions.TopRight);
        Box(gold.rectTransform, 0f, -34f, 240f, 50f, true); gold.text = "0";

        // ---- bottom left: the party
        var party = Rect("Party", rt); Anchor(party, new Vector2(0f, 0f)); party.sizeDelta = new Vector2(560f, 170f); party.anchoredPosition = new Vector2(28f, 24f);
        var hl = party.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 12f; hl.childControlWidth = hl.childControlHeight = false; hl.childForceExpandWidth = hl.childForceExpandHeight = false; hl.childAlignment = TextAnchor.LowerLeft;
        for (int i = 0; i < 4; i++)
        {
            var m = Rect("Member" + i, party); m.sizeDelta = new Vector2(120f, 162f);
            var frame = m.gameObject.AddComponent<Image>(); frame.color = Panel; frame.raycastTarget = false;
            Outline(m.gameObject, new Color(Gold.r, Gold.g, Gold.b, 0.6f), 2f);
            var face = Rect("Face", m); face.anchorMin = new Vector2(0f, 0f); face.anchorMax = new Vector2(1f, 1f); face.offsetMin = new Vector2(5f, 36f); face.offsetMax = new Vector2(-5f, -5f);
            var faceImg = face.gameObject.AddComponent<Image>(); faceImg.preserveAspect = true; faceImg.raycastTarget = false;
            var n = Text("Name", m, sans, 20f, Cream, FontStyles.Bold, TextAlignmentOptions.Center);
            n.rectTransform.anchorMin = new Vector2(0f, 0f); n.rectTransform.anchorMax = new Vector2(1f, 0f); n.rectTransform.pivot = new Vector2(0.5f, 0f);
            n.rectTransform.sizeDelta = new Vector2(-8f, 32f); n.rectTransform.anchoredPosition = new Vector2(0f, 3f); n.textWrappingMode = TextWrappingModes.NoWrap;
            var lvBg = Rect("LevelBg", m); lvBg.anchorMin = lvBg.anchorMax = lvBg.pivot = new Vector2(1f, 1f); lvBg.sizeDelta = new Vector2(58f, 26f); lvBg.anchoredPosition = new Vector2(-4f, -4f);
            var lvImg = lvBg.gameObject.AddComponent<Image>(); lvImg.color = new Color(0f, 0f, 0f, 0.7f); lvImg.raycastTarget = false;
            var lv = Text("Level", m, sans, 17f, Gold, FontStyles.Bold, TextAlignmentOptions.Center);
            lv.rectTransform.anchorMin = lv.rectTransform.anchorMax = lv.rectTransform.pivot = new Vector2(1f, 1f); lv.rectTransform.sizeDelta = new Vector2(58f, 26f); lv.rectTransform.anchoredPosition = new Vector2(-4f, -4f);
        }

        // ---- bottom right: actions
        var actions = Rect("Actions", rt); Anchor(actions, new Vector2(1f, 0f)); actions.sizeDelta = new Vector2(480f, 130f); actions.anchoredPosition = new Vector2(-28f, 24f);
        var al = actions.gameObject.AddComponent<HorizontalLayoutGroup>(); al.spacing = 14f; al.childControlWidth = al.childControlHeight = false; al.childForceExpandWidth = al.childForceExpandHeight = false; al.childAlignment = TextAnchor.LowerRight;
        ActionButton(actions, "Plan", "Planejar", "icon_plan", null, sans);
        ActionButton(actions, "Rest", "Descansar", "icon_rest", null, sans);
        ActionButton(actions, "Inventory", "Inventário", "icon_bag", "TAB", sans);
        return root;
    }

    static void ActionButton(RectTransform parent, string name, string text, string icon, string key, TMP_FontAsset font)
    {
        var b = Rect(name, parent); b.sizeDelta = new Vector2(140f, 118f);
        var img = b.gameObject.AddComponent<Image>(); img.color = Panel;
        Outline(b.gameObject, new Color(Gold.r, Gold.g, Gold.b, 0.7f), 2f);
        var btn = b.gameObject.AddComponent<Button>(); btn.targetGraphic = img;
        var colors = btn.colors; colors.normalColor = Color.white; colors.highlightedColor = new Color(1.25f, 1.15f, 0.9f); colors.pressedColor = new Color(0.8f, 0.75f, 0.6f); btn.colors = colors;
        var nav = btn.navigation; nav.mode = Navigation.Mode.None; btn.navigation = nav;
        var ic = Rect("Icon", b); ic.anchorMin = ic.anchorMax = ic.pivot = new Vector2(0.5f, 1f); ic.sizeDelta = new Vector2(58f, 58f); ic.anchoredPosition = new Vector2(0f, -14f);
        var icImg = ic.gameObject.AddComponent<Image>(); icImg.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "/Icons/" + icon + ".png"); icImg.color = Gold; icImg.preserveAspect = true; icImg.raycastTarget = false;
        var label = Text("Label", b, font, 20f, Cream, FontStyles.Bold, TextAlignmentOptions.Center);
        label.rectTransform.anchorMin = new Vector2(0f, 0f); label.rectTransform.anchorMax = new Vector2(1f, 0f); label.rectTransform.pivot = new Vector2(0.5f, 0f);
        label.rectTransform.sizeDelta = new Vector2(-10f, 34f); label.rectTransform.anchoredPosition = new Vector2(0f, 8f); label.text = text; label.textWrappingMode = TextWrappingModes.NoWrap;
        if (key == null) return;
        var k = Rect("Key", b); k.anchorMin = k.anchorMax = k.pivot = new Vector2(0.5f, 1f); k.sizeDelta = new Vector2(56f, 26f); k.anchoredPosition = new Vector2(0f, 14f);
        var kImg = k.gameObject.AddComponent<Image>(); kImg.color = new Color(0.10f, 0.09f, 0.07f, 0.95f); kImg.raycastTarget = false;
        Outline(k.gameObject, Gold, 2f);
        var letter = Text("Letter", k, font, 16f, Gold, FontStyles.Bold, TextAlignmentOptions.Center); Stretch(letter.rectTransform); letter.text = key;
    }

    static GameObject BuildBoard(TMP_FontAsset sans, TMP_FontAsset serif)
    {
        var root = new GameObject("WarRoomBoard", typeof(RectTransform));
        var canvas = root.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 30500;
        var scaler = root.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
        root.AddComponent<GraphicRaycaster>();
        var group = root.AddComponent<CanvasGroup>(); group.alpha = 0f;
        root.AddComponent<WarRoomBoardUI>();
        var rt = (RectTransform)root.transform;

        var dim = Rect("Dim", rt); Stretch(dim); var dimImg = dim.gameObject.AddComponent<Image>(); dimImg.color = new Color(0f, 0f, 0f, 0.55f);
        var panel = Rect("Panel", rt); panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f); panel.sizeDelta = new Vector2(1440f, 820f);
        var pImg = panel.gameObject.AddComponent<Image>(); pImg.color = new Color(0.06f, 0.05f, 0.045f, 0.95f);
        Outline(panel.gameObject, new Color(Gold.r, Gold.g, Gold.b, 0.6f), 2f);

        var header = Text("Header", panel, serif, 54f, Gold, FontStyles.Bold, TextAlignmentOptions.TopLeft);
        Box(header.rectTransform, 48f, -30f, 900f, 70f); header.characterSpacing = 8f; header.text = "PLANEJAMENTO";
        var day = Text("Day", panel, sans, 26f, Cream, FontStyles.Bold, TextAlignmentOptions.TopRight);
        Box(day.rectTransform, -48f, -44f, 300f, 40f, true); day.characterSpacing = 6f; day.text = "DIA 1";
        var line = Rect("HeaderLine", panel); line.anchorMin = new Vector2(0f, 1f); line.anchorMax = new Vector2(1f, 1f); line.pivot = new Vector2(0.5f, 1f);
        line.sizeDelta = new Vector2(-96f, 2f); line.anchoredPosition = new Vector2(0f, -112f);
        var lImg = line.gameObject.AddComponent<Image>(); lImg.color = new Color(Gold.r, Gold.g, Gold.b, 0.6f); lImg.raycastTarget = false;

        // list of quests (left)
        var list = Rect("List", panel); list.anchorMin = list.anchorMax = list.pivot = new Vector2(0f, 1f); list.sizeDelta = new Vector2(480f, 600f); list.anchoredPosition = new Vector2(48f, -140f);
        var vl = list.gameObject.AddComponent<VerticalLayoutGroup>(); vl.spacing = 8f; vl.childControlWidth = true; vl.childControlHeight = false; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
        var row = Rect("RowTemplate", list); row.sizeDelta = new Vector2(480f, 76f);
        var rowImg = row.gameObject.AddComponent<Image>(); rowImg.color = new Color(1f, 1f, 1f, 0.04f);
        var rowBtn = row.gameObject.AddComponent<Button>(); rowBtn.targetGraphic = rowImg; rowBtn.transition = Selectable.Transition.None;
        var rnav = rowBtn.navigation; rnav.mode = Navigation.Mode.None; rowBtn.navigation = rnav;
        var rt1 = Text("Title", row, sans, 26f, Cream, FontStyles.Bold, TextAlignmentOptions.TopLeft); Box(rt1.rectTransform, 18f, -8f, 440f, 34f); rt1.textWrappingMode = TextWrappingModes.NoWrap;
        var rt2 = Text("State", row, sans, 19f, Gold, FontStyles.Normal, TextAlignmentOptions.TopLeft); Box(rt2.rectTransform, 18f, -44f, 440f, 26f);
        var empty = Text("Empty", panel, sans, 26f, new Color(0.75f, 0.72f, 0.65f), FontStyles.Italic, TextAlignmentOptions.Center);
        empty.rectTransform.anchorMin = empty.rectTransform.anchorMax = new Vector2(0.5f, 0.5f); empty.rectTransform.sizeDelta = new Vector2(900f, 140f); empty.text = "Nenhuma missão ainda.";

        // the chosen quest (right)
        var detail = Rect("Detail", panel); detail.anchorMin = detail.anchorMax = detail.pivot = new Vector2(0f, 1f); detail.sizeDelta = new Vector2(820f, 600f); detail.anchoredPosition = new Vector2(572f, -140f);
        var dImg = detail.gameObject.AddComponent<Image>(); dImg.color = new Color(1f, 1f, 1f, 0.03f); dImg.raycastTarget = false;
        var dt = Text("Title", detail, serif, 40f, Cream, FontStyles.Bold, TextAlignmentOptions.TopLeft); Box(dt.rectTransform, 30f, -24f, 760f, 54f);
        var ds = Text("Status", detail, sans, 21f, Gold, FontStyles.Bold, TextAlignmentOptions.TopLeft); Box(ds.rectTransform, 30f, -84f, 760f, 30f);
        var dd = Text("Description", detail, sans, 23f, new Color(0.85f, 0.82f, 0.75f), FontStyles.Normal, TextAlignmentOptions.TopLeft); Box(dd.rectTransform, 30f, -130f, 760f, 150f); dd.fontSizeMin = 15f;
        var doh = Text("ObjectivesHeader", detail, sans, 21f, Gold, FontStyles.Bold, TextAlignmentOptions.TopLeft); Box(doh.rectTransform, 30f, -300f, 760f, 30f); doh.characterSpacing = 4f; doh.text = "OBJETIVOS";
        var dob = Text("Objectives", detail, sans, 23f, Cream, FontStyles.Normal, TextAlignmentOptions.TopLeft); Box(dob.rectTransform, 30f, -338f, 760f, 180f); dob.fontSizeMin = 15f; dob.lineSpacing = 10f;
        var dr = Text("Rewards", detail, sans, 21f, new Color(0.75f, 0.72f, 0.65f), FontStyles.Italic, TextAlignmentOptions.BottomLeft); Box(dr.rectTransform, 30f, -540f, 760f, 40f);

        var hint = Text("Hint", panel, sans, 20f, new Color(0.7f, 0.67f, 0.6f), FontStyles.Normal, TextAlignmentOptions.BottomLeft);
        hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = hint.rectTransform.pivot = new Vector2(0f, 0f); hint.rectTransform.sizeDelta = new Vector2(800f, 30f); hint.rectTransform.anchoredPosition = new Vector2(48f, 26f);
        hint.characterSpacing = 2f; hint.text = "[W/S] Escolher     [Q] Voltar";

        var close = Rect("Close", panel); close.anchorMin = close.anchorMax = close.pivot = new Vector2(1f, 0f); close.sizeDelta = new Vector2(200f, 56f); close.anchoredPosition = new Vector2(-48f, 20f);
        var cImg = close.gameObject.AddComponent<Image>(); cImg.color = new Color(1f, 1f, 1f, 0.06f);
        Outline(close.gameObject, new Color(Gold.r, Gold.g, Gold.b, 0.6f), 2f);
        var cBtn = close.gameObject.AddComponent<Button>(); cBtn.targetGraphic = cImg;
        var cnav = cBtn.navigation; cnav.mode = Navigation.Mode.None; cBtn.navigation = cnav;
        var cl = Text("Label", close, sans, 24f, Gold, FontStyles.Bold, TextAlignmentOptions.Center); Stretch(cl.rectTransform); cl.characterSpacing = 4f; cl.text = "Fechar";
        return root;
    }

    static List<UnitData> PartyInOrder()
    {
        var list = new List<UnitData>();
        foreach (string n in new[] { "Ivar", "Mads_Intro", "Ingrid", "Gunnar" })
        {
            var u = AssetDatabase.LoadAssetAtPath<UnitData>("Assets/Data/Units/PlayerCharacters/" + n + ".asset");
            if (u != null) list.Add(u);
        }
        return list;
    }

    // ---- UI helpers

    static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
    static void Anchor(RectTransform r, Vector2 corner) { r.anchorMin = r.anchorMax = r.pivot = corner; }

    // a box from the top-left (or top-right) corner of its parent
    static void Box(RectTransform r, float x, float y, float w, float h, bool fromRight = false)
    {
        Vector2 c = fromRight ? new Vector2(1f, 1f) : new Vector2(0f, 1f);
        r.anchorMin = r.anchorMax = r.pivot = c; r.sizeDelta = new Vector2(w, h); r.anchoredPosition = new Vector2(x, y);
    }

    static TextMeshProUGUI Text(string name, Transform parent, TMP_FontAsset font, float size, Color color, FontStyles style, TextAlignmentOptions align)
    {
        var t = Rect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size; t.color = color; t.fontStyle = style; t.alignment = align;
        t.textWrappingMode = TextWrappingModes.Normal; t.raycastTarget = false;
        t.enableAutoSizing = true; t.fontSizeMax = size; t.fontSizeMin = Mathf.Max(10f, size * 0.55f);
        t.overflowMode = TextOverflowModes.Ellipsis;
        return t;
    }

    static void Outline(GameObject go, Color c, float w)
    {
        var o = go.AddComponent<UnityEngine.UI.Outline>(); o.effectColor = c; o.effectDistance = new Vector2(w, -w);
    }

    static Sprite Gradient(bool leftToRight)
    {
        string path = ArtDir + "/Icons/" + (leftToRight ? "fade_right.png" : "fade_left.png");
        if (!File.Exists(path))
        {
            var tex = new Texture2D(256, 4, TextureFormat.RGBA32, false);
            for (int x = 0; x < 256; x++)
            {
                float t = x / 255f; float a = leftToRight ? Mathf.Clamp01(1.25f - t * 1.25f) : Mathf.Clamp01(t * 1.25f);
                for (int y = 0; y < 4; y++) tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, a)));
            }
            File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            SpriteImport(path);
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static void SpriteImport(string path)
    {
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Sprite; imp.alphaIsTransparency = true; imp.mipmapEnabled = false;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.SaveAndReimport();
    }

    // ---- icons: simple white silhouettes (replace the PNGs with real art whenever you like)

    delegate bool Shape(float x, float y);   // x, y in 0..1, y up

    static void MakeIcons()
    {
        Icon("icon_plan", (x, y) =>
        {
            // an unrolled map with folds, and a cross on it
            bool sheet = x > 0.1f && x < 0.9f && y > 0.18f + 0.05f * Fold(x) && y < 0.82f + 0.05f * Fold(x);
            bool foldLine = Mathf.Abs(x - 0.37f) < 0.012f || Mathf.Abs(x - 0.63f) < 0.012f;
            bool cross = InSeg(x, y, 0.62f, 0.38f, 0.76f, 0.56f, 0.035f) || InSeg(x, y, 0.62f, 0.56f, 0.76f, 0.38f, 0.035f);
            bool path = InSeg(x, y, 0.2f, 0.7f, 0.42f, 0.55f, 0.02f) || InSeg(x, y, 0.42f, 0.55f, 0.6f, 0.48f, 0.02f);
            return sheet && !foldLine && !cross && !path;
        });
        Icon("icon_rest", (x, y) =>
        {
            bool frame = x > 0.08f && x < 0.92f && y > 0.32f && y < 0.46f;                  // mattress
            bool head = x > 0.08f && x < 0.16f && y > 0.2f && y < 0.72f;                    // headboard
            bool foot = x > 0.84f && x < 0.92f && y > 0.2f && y < 0.56f;                    // foot
            bool pillow = Ellipse(x, y, 0.29f, 0.53f, 0.1f, 0.065f);
            bool blanket = x > 0.42f && x < 0.84f && y > 0.46f && y < 0.56f;
            return frame || head || foot || pillow || blanket;
        });
        Icon("icon_bag", (x, y) =>
        {
            bool body = RoundRect(x, y, 0.2f, 0.12f, 0.8f, 0.72f, 0.12f);
            bool flap = RoundRect(x, y, 0.24f, 0.5f, 0.76f, 0.78f, 0.1f);
            bool flapGap = x > 0.2f && x < 0.8f && Mathf.Abs(y - 0.5f) < 0.02f;
            bool strap = RoundRect(x, y, 0.36f, 0.74f, 0.64f, 0.92f, 0.08f) && !RoundRect(x, y, 0.42f, 0.74f, 0.58f, 0.86f, 0.04f);
            bool buckle = x > 0.46f && x < 0.54f && y > 0.4f && y < 0.56f;
            return (body || flap || strap) && !flapGap && !buckle || (buckle && false);
        });
        Icon("icon_door", (x, y) =>
        {
            bool door = RoundRect(x, y, 0.26f, 0.08f, 0.74f, 0.92f, 0.04f);
            bool panel = RoundRect(x, y, 0.34f, 0.55f, 0.66f, 0.84f, 0.02f) || RoundRect(x, y, 0.34f, 0.16f, 0.66f, 0.47f, 0.02f);
            bool knob = Ellipse(x, y, 0.62f, 0.51f, 0.035f, 0.035f);
            return door && !panel || knob;
        });
    }

    static float Fold(float x) => x < 0.37f ? 0f : x < 0.63f ? 1f : 0f;

    static bool Ellipse(float x, float y, float cx, float cy, float rx, float ry) { float dx = (x - cx) / rx, dy = (y - cy) / ry; return dx * dx + dy * dy <= 1f; }

    static bool RoundRect(float x, float y, float x0, float y0, float x1, float y1, float r)
    {
        if (x < x0 || x > x1 || y < y0 || y > y1) return false;
        float cx = Mathf.Clamp(x, x0 + r, x1 - r), cy = Mathf.Clamp(y, y0 + r, y1 - r);
        return (x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r;
    }

    static bool InSeg(float x, float y, float ax, float ay, float bx, float by, float w)
    {
        Vector2 p = new Vector2(x, y), a = new Vector2(ax, ay), b = new Vector2(bx, by);
        float t = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude);
        return (p - (a + t * (b - a))).magnitude <= w;
    }

    static void Icon(string name, Shape shape)
    {
        string path = ArtDir + "/Icons/" + name + ".png";
        if (File.Exists(path)) return;
        const int S = 128, SS = 4;
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
        for (int py = 0; py < S; py++)
            for (int px = 0; px < S; px++)
            {
                int hit = 0;
                for (int sy = 0; sy < SS; sy++)
                    for (int sx = 0; sx < SS; sx++)
                        if (shape((px + (sx + 0.5f) / SS) / S, (py + (sy + 0.5f) / SS) / S)) hit++;
                tex.SetPixel(px, py, new Color(1f, 1f, 1f, hit / (float)(SS * SS)));
            }
        File.WriteAllBytes(path, tex.EncodeToPNG());
        AssetDatabase.ImportAsset(path);
        SpriteImport(path);
    }

    // ====================================================================== 2. the scene

    [MenuItem("Tools/SRPG/War Room/2. Build Scene")]
    public static void BuildScene()
    {
        BuildUI();
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool wasOpen = scene.IsValid() && scene.isLoaded;
        if (wasOpen && scene.isDirty) { Debug.LogError("[WarRoomBuilder] Save the WarRoom scene first (it has unsaved changes)."); return; }

        if (!File.Exists(ScenePath))
        {
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SaveScene(scene, ScenePath);
            wasOpen = false;
        }
        else if (!wasOpen) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);

        BuildInto(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        if (!wasOpen) EditorSceneManager.CloseScene(scene, true);
        Debug.Log("[WarRoomBuilder] " + ScenePath + " built.");
    }

    static Material _brick, _plaster, _woodDark, _woodLight, _ceiling, _map, _sky, _silhouette, _glow, _iron, _paper, _floorDark;

    static void BuildInto(Scene scene)
    {
        Directory.CreateDirectory(ArtDir + "/Materials");
        Directory.CreateDirectory(ArtDir + "/Meshes");
        MakeMaterials();

        // the generated room is made again; everything else in the scene stays
        GameObject old = null;
        foreach (GameObject r in scene.GetRootGameObjects()) if (r.name == RoomRootName) old = r;
        if (old != null)
        {
            var marker = old.GetComponent<WarRoomGenerated>();
            if (marker != null && !marker.rebuildRoom) { Debug.LogWarning("[WarRoomBuilder] 'Rebuild Room' is off: the room was left as it is."); }
            else Object.DestroyImmediate(old);
        }

        Transform room = null;
        if (old == null || old.Equals(null))
        {
            var go = new GameObject(RoomRootName);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<WarRoomGenerated>();
            go.transform.position = Origin;
            room = go.transform;
            BuildShell(room);
            BuildWindowView(room);
            BuildFurniture(room);
            BuildLights(room);
        }
        else room = old.transform;

        // the parts the user may tune are made once (kept on rebuilds)
        Transform logic = Root(scene, "WarRoom Logic");
        EnsureDistrict(logic);
        EnsureCamera(logic);
        EnsureBounds(logic);
        EnsureInteractions(logic);
        EnsureHUD(scene);
        EnsureLighting(scene);
    }

    static Transform Root(Scene scene, string name)
    {
        foreach (GameObject r in scene.GetRootGameObjects()) if (r.name == name) return r.transform;
        var go = new GameObject(name);
        SceneManager.MoveGameObjectToScene(go, scene);
        go.transform.position = Origin;
        return go.transform;
    }

    static Transform Child(Transform parent, string name, Vector3 local, Vector3 euler = default)
    {
        Transform t = parent.Find(name);
        if (t == null) { t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = local; t.localEulerAngles = euler; }
        return t;
    }

    // ---------------------------------------------------------------- materials

    static void MakeMaterials()
    {
        _brick = Mat("WR_Brick", "Assets/LeartesStudios/RetroPoliceStation/Art/Textures/Building/T_BrickWall01a_B.png", "Assets/LeartesStudios/RetroPoliceStation/Art/Textures/Building/T_BrickWall01a_N.png", new Color(0.78f, 0.70f, 0.64f), 0.12f);
        _plaster = Mat("WR_Plaster", "Assets/LeartesStudios/MedievalLakesideTown/HDRP/Art/Textures/T_Tileable_Wall_Plaster_01_BC.PNG", "Assets/LeartesStudios/MedievalLakesideTown/HDRP/Art/Textures/T_Tileable_Wall_Plaster_01_N.PNG", new Color(0.62f, 0.58f, 0.52f), 0.1f);
        _woodDark = Mat("WR_WoodDark", "Assets/LeartesStudios/Abandoned Village/Art/Textures/T_Wood_Albedo.PNG", "Assets/LeartesStudios/Abandoned Village/Art/Textures/T_Wood_Normal.png", new Color(0.42f, 0.33f, 0.26f), 0.15f);
        _woodLight = Mat("WR_WoodPlanks", "Assets/LeartesStudios/MedievalLakesideTown/HDRP/Art/Textures/T_Planks_BC.PNG", "Assets/LeartesStudios/MedievalLakesideTown/HDRP/Art/Textures/T_Planks_N.PNG", new Color(0.72f, 0.62f, 0.52f), 0.15f);
        _ceiling = Mat("WR_Ceiling", "Assets/LeartesStudios/MedievalLakesideTown/HDRP/Art/Textures/T_Planks_BC.PNG", "Assets/LeartesStudios/MedievalLakesideTown/HDRP/Art/Textures/T_Planks_N.PNG", new Color(0.35f, 0.29f, 0.24f), 0.1f);
        _floorDark = Mat("WR_FloorEdge", null, null, new Color(0.12f, 0.1f, 0.08f), 0.1f);
        _map = Mat("WR_Map", "Assets/LeartesStudios/RetroPoliceStation/Art/Textures/Props/T_Map_B.png", null, new Color(0.92f, 0.86f, 0.74f), 0.05f);
        _paper = Mat("WR_Paper", null, null, new Color(0.86f, 0.80f, 0.66f), 0.05f);
        _iron = Mat("WR_Iron", null, null, new Color(0.10f, 0.10f, 0.10f), 0.35f, 0.8f);
        _sky = Unlit("WR_WindowSky", new Color(0.74f, 0.77f, 0.80f));
        _silhouette = Unlit("WR_Skyline", new Color(0.24f, 0.26f, 0.29f));
        _glow = Glow("WR_LampGlow", new Color(1f, 0.72f, 0.38f), 6f);
    }

    static Material Mat(string name, string albedo, string normal, Color tint, float smooth, float metal = 0f)
    {
        string path = ArtDir + "/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", tint);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", metal);
        if (albedo != null) { var t = AssetDatabase.LoadAssetAtPath<Texture2D>(albedo); if (t != null) m.SetTexture("_BaseMap", t); }
        if (normal != null)
        {
            var imp = AssetImporter.GetAtPath(normal) as TextureImporter;
            var n = AssetDatabase.LoadAssetAtPath<Texture2D>(normal);
            if (n != null && imp != null && imp.textureType == TextureImporterType.NormalMap) { m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP"); }
        }
        m.enableInstancing = true;
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Material Unlit(string name, Color c)
    {
        string path = ArtDir + "/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        m.SetColor("_BaseColor", c);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Material Glow(string name, Color c, float intensity)
    {
        string path = ArtDir + "/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", c);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", c * intensity);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    // ---------------------------------------------------------------- blocks with real-size texture tiling

    // a box whose texture repeats every `tile` metres on every face (so a 7 m wall and a 1 m wall look alike)
    static GameObject Block(Transform parent, string name, Vector3 center, Vector3 size, Material mat, float tile = 2f, bool collider = true, Vector3 euler = default)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = center;
        go.transform.localEulerAngles = euler;
        go.AddComponent<MeshFilter>().sharedMesh = BoxMesh(size, tile);
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
        if (collider) go.AddComponent<BoxCollider>().size = size;
        go.isStatic = true;
        return go;
    }

    static Mesh BoxMesh(Vector3 s, float tile)
    {
        string key = string.Format("WR_Box_{0:0.###}x{1:0.###}x{2:0.###}_t{3:0.##}", s.x, s.y, s.z, tile).Replace(',', '.');
        string path = ArtDir + "/Meshes/" + key + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) return existing;

        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
        Vector3 h = s * 0.5f;
        void Face(Vector3 normal, Vector3 u, Vector3 w, float uLen, float wLen)
        {
            int i = v.Count;
            Vector3 c = Vector3.Scale(normal, h);
            Vector3 hu = u * (uLen * 0.5f), hw = w * (wLen * 0.5f);
            v.Add(c - hu - hw); v.Add(c + hu - hw); v.Add(c + hu + hw); v.Add(c - hu + hw);
            for (int k = 0; k < 4; k++) n.Add(normal);
            // texture coordinates in metres from a fixed corner, so neighbours line up
            foreach (Vector3 p in new[] { v[i], v[i + 1], v[i + 2], v[i + 3] })
                uv.Add(new Vector2(Vector3.Dot(p + h, u), Vector3.Dot(p + h, w)) / tile);
            tris.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
        }
        Face(Vector3.forward, Vector3.left, Vector3.up, s.x, s.y);
        Face(Vector3.back, Vector3.right, Vector3.up, s.x, s.y);
        Face(Vector3.right, Vector3.forward, Vector3.up, s.z, s.y);
        Face(Vector3.left, Vector3.back, Vector3.up, s.z, s.y);
        Face(Vector3.up, Vector3.right, Vector3.forward, s.x, s.z);
        Face(Vector3.down, Vector3.right, Vector3.back, s.x, s.z);
        var mesh = new Mesh { name = key };
        mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0);
        mesh.RecalculateTangents(); mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    // a flat quad facing +Y (or rotated), showing the part `uvRect` of its material's texture
    static GameObject Sheet(Transform parent, string name, Vector3 center, Vector2 size, Material mat, Rect uvRect, Vector3 euler)
    {
        string key = string.Format("WR_Quad_{0:0.###}x{1:0.###}_{2:0.###}_{3:0.###}_{4:0.###}_{5:0.###}", size.x, size.y, uvRect.x, uvRect.y, uvRect.width, uvRect.height).Replace(',', '.');
        string path = ArtDir + "/Meshes/" + key + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            float hx = size.x * 0.5f, hz = size.y * 0.5f;
            mesh = new Mesh { name = key };
            mesh.vertices = new[] { new Vector3(-hx, 0, -hz), new Vector3(hx, 0, -hz), new Vector3(hx, 0, hz), new Vector3(-hx, 0, hz) };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.uv = new[] { new Vector2(uvRect.xMin, uvRect.yMin), new Vector2(uvRect.xMax, uvRect.yMin), new Vector2(uvRect.xMax, uvRect.yMax), new Vector2(uvRect.xMin, uvRect.yMax) };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateTangents(); mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
        }
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = center; go.transform.localEulerAngles = euler;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = ShadowCastingMode.Off;
        go.isStatic = true;
        return go;
    }

    // ---------------------------------------------------------------- props

    const string L = "Assets/LeartesStudios/";

    /// <summary>A prop from the asset packs, standing with its base at `floor` (local), turned `yaw`, scaled to
    /// `fit` metres on its longest side when given. Gets a box collider (solid) when asked.</summary>
    static GameObject Prop(Transform parent, string prefab, Vector3 floor, float yaw, bool solid = true, float scale = 1f, Vector3? tilt = null, string name = null)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(L + prefab + ".prefab");
        if (pf == null) { Debug.LogWarning("[WarRoomBuilder] missing prop " + prefab); return null; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
        if (name != null) go.name = name;
        go.transform.localRotation = Quaternion.Euler(tilt ?? Vector3.zero) * Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale *= scale;
        go.transform.localPosition = Vector3.zero;
        // put the bottom centre of its visible model on the spot
        Bounds b = WorldBounds(go);
        Vector3 target = parent.TransformPoint(floor);
        go.transform.position += target - new Vector3(b.center.x, b.min.y, b.center.z);
        foreach (var c in go.GetComponentsInChildren<Collider>()) if (!c.isTrigger) Object.DestroyImmediate(c);
        if (solid)
        {
            Bounds wb = WorldBounds(go);
            var holder = new GameObject("Solid");
            holder.transform.SetParent(go.transform, false);
            holder.transform.position = wb.center; holder.transform.rotation = Quaternion.identity;
            var bc = holder.AddComponent<BoxCollider>();
            Vector3 ls = holder.transform.lossyScale;
            bc.size = new Vector3(wb.size.x / ls.x, wb.size.y / ls.y, wb.size.z / ls.z);
        }
        foreach (var t in go.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;
        return go;
    }

    static Bounds WorldBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = rs[0].bounds;
        foreach (var r in rs) if (!(r is ParticleSystemRenderer)) b.Encapsulate(r.bounds);
        return b;
    }

    static float TopOf(GameObject go, Transform room) => go == null ? 0f : room.InverseTransformPoint(WorldBounds(go).max).y;

    // ---------------------------------------------------------------- the shell

    static void BuildShell(Transform room)
    {
        var shell = new GameObject("Shell").transform; shell.SetParent(room, false);

        // floor: worn planks (4 x 4 m tiles) on a dark base
        var floor = new GameObject("Floor").transform; floor.SetParent(shell, false);
        Block(floor, "FloorBase", new Vector3(0f, -0.17f, 0f), new Vector3(2 * HX + 2 * T, 0.3f, 2 * HZ + 2 * T), _floorDark, 2f, true);
        for (float x = -4f; x <= 4.01f; x += 4f)
            for (float z = -4f; z <= 4.01f; z += 4f)
                Prop(floor, "Art/Prefabs/SM_Floor_Wooden", new Vector3(x, -0.12f, z),(Mathf.RoundToInt(x + z) % 8 == 0) ? 0f : 180f, false);

        var walls = new GameObject("Walls").transform; walls.SetParent(shell, false);
        float wy = H * 0.5f;

        // LEFT wall (brick) with the door opening near the front: door z -3.9..-2.7, height 2.35
        float dz0 = -3.9f, dz1 = -2.7f, dh = 2.35f;
        Block(walls, "Left_Back", new Vector3(-HX - T / 2, wy, (dz1 + HZ) / 2), new Vector3(T, H, HZ - dz1), _brick);
        Block(walls, "Left_Front", new Vector3(-HX - T / 2, wy, (-HZ + dz0) / 2), new Vector3(T, H, dz0 + HZ), _brick);
        Block(walls, "Left_OverDoor", new Vector3(-HX - T / 2, (dh + H) / 2, (dz0 + dz1) / 2), new Vector3(T, H - dh, dz1 - dz0), _brick);
        // the door itself, closed, in the opening
        var door = Prop(walls, "Abandoned Village/Art/Prefabs/SM_Door_01_000", new Vector3(-HX - 0.05f, 0f, (dz0 + dz1) / 2), 0f, true, 1.12f, null, "Door");
        if (door != null) { Bounds b = WorldBounds(door); if (b.size.x > b.size.z) door.transform.Rotate(0f, 90f, 0f, Space.World); }
        Block(walls, "DoorFrame_Top", new Vector3(-HX + 0.02f, dh + 0.06f, (dz0 + dz1) / 2), new Vector3(0.14f, 0.12f, dz1 - dz0 + 0.24f), _woodDark, 1f, false);
        Block(walls, "DoorFrame_A", new Vector3(-HX + 0.02f, dh / 2, dz0 - 0.06f), new Vector3(0.14f, dh, 0.12f), _woodDark, 1f, false);
        Block(walls, "DoorFrame_B", new Vector3(-HX + 0.02f, dh / 2, dz1 + 0.06f), new Vector3(0.14f, dh, 0.12f), _woodDark, 1f, false);

        // BACK wall (brick) with the window: x 0.2..2.6, y 1.15..3.25
        float wx0 = 0.2f, wx1 = 2.6f, wy0 = 1.15f, wy1 = 3.25f;
        Block(walls, "Back_Left", new Vector3((-HX + wx0) / 2, wy, HZ + T / 2), new Vector3(wx0 + HX, H, T), _brick);
        Block(walls, "Back_Right", new Vector3((wx1 + HX) / 2, wy, HZ + T / 2), new Vector3(HX - wx1, H, T), _brick);
        Block(walls, "Back_UnderWindow", new Vector3((wx0 + wx1) / 2, wy0 / 2, HZ + T / 2), new Vector3(wx1 - wx0, wy0, T), _brick);
        Block(walls, "Back_OverWindow", new Vector3((wx0 + wx1) / 2, (wy1 + H) / 2, HZ + T / 2), new Vector3(wx1 - wx0, H - wy1, T), _brick);
        BuildWindowFrame(walls, wx0, wx1, wy0, wy1);

        // RIGHT wall (plaster over brick) with a wooden wainscot; FRONT wall (behind the camera)
        Block(walls, "Right", new Vector3(HX + T / 2, wy, 0f), new Vector3(T, H, 2 * HZ + 2 * T), _plaster);
        Block(walls, "Right_Wainscot", new Vector3(HX - 0.03f, 0.55f, 0f), new Vector3(0.06f, 1.1f, 2 * HZ), _woodLight, 1.5f, false);
        Block(walls, "Right_WainscotCap", new Vector3(HX - 0.06f, 1.12f, 0f), new Vector3(0.1f, 0.06f, 2 * HZ), _woodDark, 1f, false);
        // the front wall is behind the camera: it still blocks the light (shadows) but is never drawn
        var front = Block(walls, "Front", new Vector3(0f, wy, -HZ - T / 2), new Vector3(2 * HX + 2 * T, H, T), _brick);
        front.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        // plaster patches on the brick, as in an old workshop
        Block(walls, "Patch_Left", new Vector3(-HX + 0.01f, 2.9f, 3.2f), new Vector3(0.02f, 1.6f, 2.6f), _plaster, 2f, false);
        Block(walls, "Patch_Back", new Vector3(-4.0f, 1.2f, HZ - 0.01f), new Vector3(2.2f, 1.4f, 0.02f), _plaster, 2f, false);

        // skirting
        Block(walls, "Skirt_Left", new Vector3(-HX + 0.03f, 0.08f, 0f), new Vector3(0.06f, 0.16f, 2 * HZ), _woodDark, 1f, false);
        Block(walls, "Skirt_Back", new Vector3(0f, 0.08f, HZ - 0.03f), new Vector3(2 * HX, 0.16f, 0.06f), _woodDark, 1f, false);

        // ceiling: planks, heavy beams front-to-back and one girder across
        var ceil = new GameObject("Ceiling").transform; ceil.SetParent(shell, false);
        Block(ceil, "Ceiling", new Vector3(0f, H + 0.08f, 0f), new Vector3(2 * HX + 2 * T, 0.16f, 2 * HZ + 2 * T), _ceiling, 2.5f, false);
        foreach (float x in new[] { -4.5f, -1.5f, 1.5f, 4.5f })
            Block(ceil, "Beam " + x, new Vector3(x, H - 0.15f, 0f), new Vector3(0.28f, 0.3f, 2 * HZ), _woodDark, 1.5f, false);
        Block(ceil, "Girder", new Vector3(0f, H - 0.42f, 0.4f), new Vector3(2 * HX, 0.34f, 0.36f), _woodDark, 1.5f, false);
        // the girder rests on posts against the side walls (out of the way of the camera)
        foreach (float x in new[] { -HX + 0.15f, HX - 0.15f })
            Block(ceil, "Post " + x, new Vector3(x, (H - 0.6f) / 2, 0.4f), new Vector3(0.3f, H - 0.6f, 0.3f), _woodDark, 1.5f, true);
        // pipes along the ceiling (the district's steam)
        Block(ceil, "Pipe", new Vector3(0f, H - 0.75f, HZ - 0.25f), new Vector3(2 * HX, 0.12f, 0.12f), _iron, 1f, false);
        Block(ceil, "PipeDown", new Vector3(HX - 0.25f, H / 2, HZ - 0.25f), new Vector3(0.12f, H, 0.12f), _iron, 1f, false);
    }

    static void BuildWindowFrame(Transform walls, float x0, float x1, float y0, float y1)
    {
        var w = new GameObject("Window").transform; w.SetParent(walls, false);
        float z = HZ + 0.02f, d = 0.12f;
        float cx = (x0 + x1) / 2, cy = (y0 + y1) / 2, wdt = x1 - x0, hgt = y1 - y0;
        Block(w, "Sill", new Vector3(cx, y0 - 0.04f, HZ - 0.08f), new Vector3(wdt + 0.3f, 0.08f, 0.3f), _woodDark, 1f, false);
        Block(w, "Top", new Vector3(cx, y1 + 0.05f, z), new Vector3(wdt + 0.2f, 0.12f, d), _woodDark, 1f, false);
        Block(w, "Bottom", new Vector3(cx, y0 + 0.04f, z), new Vector3(wdt + 0.2f, 0.08f, d), _woodDark, 1f, false);
        Block(w, "Left", new Vector3(x0 - 0.04f, cy, z), new Vector3(0.1f, hgt + 0.2f, d), _woodDark, 1f, false);
        Block(w, "Right", new Vector3(x1 + 0.04f, cy, z), new Vector3(0.1f, hgt + 0.2f, d), _woodDark, 1f, false);
        // iron muntins: a 4 x 3 grid of panes
        for (int i = 1; i < 4; i++) Block(w, "MuntinV" + i, new Vector3(x0 + wdt * i / 4f, cy, z + 0.02f), new Vector3(0.035f, hgt, 0.04f), _iron, 1f, false);
        for (int j = 1; j < 3; j++) Block(w, "MuntinH" + j, new Vector3(cx, y0 + hgt * j / 3f, z + 0.02f), new Vector3(wdt, 0.035f, 0.04f), _iron, 1f, false);
    }

    // what is seen through the window: an overcast sky and the factories' silhouettes (cheap: unlit, no shadows)
    static void BuildWindowView(Transform room)
    {
        var view = new GameObject("Window View").transform; view.SetParent(room, false);
        var sky = Block(view, "Sky", new Vector3(1.4f, 3f, HZ + 9f), new Vector3(30f, 16f, 0.1f), _sky, 10f, false);
        Unshadowed(sky);
        var rnd = new System.Random(7);
        for (int i = 0; i < 14; i++)
        {
            float x = -6f + i * 1.2f + (float)rnd.NextDouble() * 0.6f;
            float h = 1.8f + (float)rnd.NextDouble() * 1.8f;
            float w = 1f + (float)rnd.NextDouble() * 1.6f;
            var b = Block(view, "Building" + i, new Vector3(x, h / 2 - 1f, HZ + 6.5f + (float)rnd.NextDouble() * 1.5f), new Vector3(w, h, 0.5f), _silhouette, 10f, false);
            Unshadowed(b);
        }
        foreach (var (x, h) in new[] { (-0.2f, 6.5f), (1.9f, 8f), (3.4f, 5.5f) })
        {
            var c = Block(view, "Chimney" + x, new Vector3(x, h / 2 - 1f, HZ + 8f), new Vector3(0.45f, h, 0.45f), _silhouette, 10f, false);
            Unshadowed(c);
        }
    }

    static void Unshadowed(GameObject go)
    {
        foreach (var r in go.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
    }

    // ---------------------------------------------------------------- furniture

    static void BuildFurniture(Transform room)
    {
        var f = new GameObject("Furniture").transform; f.SetParent(room, false);

        // ---- the planning table in the middle, with the map of Kirkestrand on it
        var table = Prop(f, "Dark_Fantasy_Church/HDRP/Art/Prefabs/SM_Table_01", new Vector3(-0.6f, 0f, 0.6f), 90f, true, 1f, null, "PlanningTable");
        float top = TopOf(table, room);
        // the city map (the river) and papers on it
        Sheet(f, "TableMap", new Vector3(-0.6f, top + 0.006f, 0.6f), new Vector2(1.9f, 0.85f), _map, new Rect(0.615f, 0.45f, 0.38f, 0.43f), new Vector3(0f, 2f, 0f));
        Sheet(f, "Note1", new Vector3(-1.65f, top + 0.01f, 0.95f), new Vector2(0.22f, 0.3f), _paper, new Rect(0, 0, 1, 1), new Vector3(0f, 18f, 0f));
        Sheet(f, "Note2", new Vector3(0.5f, top + 0.01f, 0.25f), new Vector2(0.21f, 0.29f), _paper, new Rect(0, 0, 1, 1), new Vector3(0f, -12f, 0f));
        Flame(f, room, Prop(f, "Dark_Fantasy_Church/HDRP/Art/Prefabs/SM_Candle_Holder_03", new Vector3(0.55f, top, 0.95f), 0f, false));
        Prop(f, "Dark_Fantasy_Church/HDRP/Art/Prefabs/SM_Book_Open_01", new Vector3(-1.55f, top, 0.35f), 25f, false);
        Prop(f, "UnderwaterShip/Art/Prefabs/SM_BookStack03", new Vector3(0.6f, top, 0.35f), -15f, false);
        Prop(f, "FireWatchTower/HDRP/Art/Prefabs/SM_Cup01", new Vector3(-1.25f, top, 1.0f), 0f, false);
        Prop(f, "FireWatchTower/HDRP/Art/Prefabs/SM_Lantern", new Vector3(-0.05f, top, 1.0f), 30f, false, 1.4f);
        Prop(f, "MedievalLakesideTown/HDRP/Art/Prefabs/SM_Sword_Scabbard", new Vector3(-0.4f, top + 0.03f, 0.22f), 0f, false, 0.8f, new Vector3(0f, 0f, 90f));
        Prop(f, "Art/Prefabs/SM_WW2_WoodenChair_c1_LOD0", new Vector3(-0.2f, 0f, 1.45f), 180f);
        Prop(f, "Art/Prefabs/SM_WW2_WoodenChair_c1_LOD0", new Vector3(-1.3f, 0f, -0.25f), 10f);
        Prop(f, "FireWatchTower/HDRP/Art/Prefabs/SM_Stool", new Vector3(1.05f, 0f, 0.85f), 0f);

        // ---- the left wall: the wall map board and the writing desk
        BuildWallMap(f);
        var desk = Prop(f, "Art/Prefabs/SM_WW2_Table02_c1_LOD0", new Vector3(-5.45f, 0f, 2.3f), 90f, true, 1f, null, "Desk");
        float dtop = TopOf(desk, room);
        Prop(f, "UnderwaterShip/Art/Prefabs/SM_BookStack02", new Vector3(-5.6f, dtop, 3.0f), 80f, false);
        Prop(f, "Dark_Fantasy_Church/HDRP/Art/Prefabs/SM_Book_Open_02", new Vector3(-5.35f, dtop, 2.2f), 95f, false);
        Flame(f, room, Prop(f, "Dark_Fantasy_Church/HDRP/Art/Prefabs/SM_Candle_Holder_04", new Vector3(-5.7f, dtop, 1.55f), 0f, false));
        Prop(f, "FireWatchTower/HDRP/Art/Prefabs/SM_Cup02", new Vector3(-5.2f, dtop, 2.8f), 40f, false);
        Sheet(f, "DeskPapers", new Vector3(-5.4f, dtop + 0.008f, 1.85f), new Vector2(0.25f, 0.34f), _paper, new Rect(0, 0, 1, 1), new Vector3(0f, 74f, 0f));
        Prop(f, "Art/Prefabs/SM_WW2_WoodenChair_c1_LOD0", new Vector3(-4.6f, 0f, 2.1f), -80f);

        // ---- the back: shelves and cabinet on the left, radiator under the window, supplies on the right
        Prop(f, "UnderwaterShip/Art/Prefabs/SM_Bookshelf", new Vector3(-5.2f, 0f, 4.55f), 90f);
        Prop(f, "Art/Prefabs/SM_CS1_WorkCabinet_01a_c1_Nanite", new Vector3(-2.9f, 0f, 4.7f), 90f);
        Prop(f, "Art/Prefabs/SM_RPS_Radiator01_c1_LOD0", new Vector3(1.4f, 0f, 4.82f), 0f);
        Prop(f, "FireWatchTower/HDRP/Art/Prefabs/SM_Box01", new Vector3(3.1f, 0f, 4.35f), 8f);
        var crateTop = Prop(f, "MedievalLakesideTown/HDRP/Art/Prefabs/SM_Wooden_Crate", new Vector3(4.15f, 0f, 4.5f), 90f);
        Prop(f, "MedievalLakesideTown/HDRP/Art/Prefabs/SM_Wooden_Crate_02", new Vector3(4.15f, TopOf(crateTop, room), 4.5f), 84f);
        Prop(f, "FireWatchTower/HDRP/Art/Prefabs/SM_Barrel", new Vector3(5.4f, 0f, 4.4f), 0f);
        Prop(f, "MedievalLakesideTown/HDRP/Art/Prefabs/SM_SackSet01_LOD0", new Vector3(4.7f, 0f, 3.65f), 30f);

        // ---- the right: two bunks (iron beds one over the other) and bedrolls on the floor
        Bunk(f, room, new Vector3(5.45f, 0f, 2.2f));
        Bunk(f, room, new Vector3(5.45f, 0f, -0.9f));
        Prop(f, "SpanishCottage/HDRP/Art/Prefabs/SM_Ground_Clothes_01", new Vector3(3.3f, 0f, -2.9f), 80f, false);
        Prop(f, "SpanishCottage/HDRP/Art/Prefabs/SM_Ground_Clothes_02", new Vector3(3.6f, 0f, -0.4f), 95f, false);
        Prop(f, "UnderwaterShip/Art/Prefabs/SM_Pillow01", new Vector3(2.4f, 0.02f, -2.8f), 85f, false);
        Prop(f, "SpanishCottage/HDRP/Art/Prefabs/SM_Bag", new Vector3(4.4f, 0f, -3.8f), 20f);
        Prop(f, "SpanishCottage/HDRP/Art/Prefabs/SM_Bag", new Vector3(4.55f, 0f, 0.65f), -35f);
        Prop(f, "UnderwaterShip/Art/Prefabs/SM_Sack03", new Vector3(5.45f, 0f, -3.9f), 0f);
        Prop(f, "MedievalLakesideTown/HDRP/Art/Prefabs/SM_Sword_Scabbard", new Vector3(5.85f, 0f, 0.65f), 90f, false, 1f, new Vector3(0f, 0f, -12f));

        // ---- by the door
        Prop(f, "MedievalLakesideTown/HDRP/Art/Prefabs/SM_Barrel_01", new Vector3(-5.4f, 0f, -1.5f), 0f);
        Prop(f, "Dark_Fantasy_Church/HDRP/Art/Prefabs/SM_WoodBox_02", new Vector3(-5.4f, 0f, -0.5f), 12f);
    }

    // a small flame on top of a candle (the church pack's particle)
    static void Flame(Transform f, Transform room, GameObject candle)
    {
        if (candle == null) return;
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(L + "Dark_Fantasy_Church/HDRP/Art/Prefabs/Candle_Flame_PS.prefab");
        if (pf == null) return;
        Bounds b = WorldBounds(candle);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, f);
        go.transform.position = new Vector3(b.center.x, b.max.y + 0.01f, b.center.z);
    }

    static void Bunk(Transform f, Transform room, Vector3 at)
    {
        var lower = Prop(f, "FireWatchTower/HDRP/Art/Prefabs/SM_bed", at, 90f, true, 1f, null, "Bunk Lower");
        float h = TopOf(lower, room);
        Prop(f, "FireWatchTower/HDRP/Art/Prefabs/SM_bed", new Vector3(at.x, h + 0.02f, at.z), 90f, false, 1f, null, "Bunk Upper");
        Prop(f, "UnderwaterShip/Art/Prefabs/SM_Blanket", new Vector3(at.x - 0.05f, h * 0.45f, at.z - 0.35f), 0f, false, 0.9f);
        Prop(f, "UnderwaterShip/Art/Prefabs/SM_Pillow01", new Vector3(at.x, 0.46f, at.z + 0.75f), 0f, false, 0.8f);
        Prop(f, "UnderwaterShip/Art/Prefabs/SM_Pillow02", new Vector3(at.x, h + 0.47f, at.z + 0.75f), 0f, false, 0.8f);
    }

    // a board of planks on the left wall with the big map, pinned notes and string between the pins
    static void BuildWallMap(Transform f)
    {
        var board = new GameObject("WallMap").transform; board.SetParent(f, false);
        float x = -HX + 0.06f, cz = 2.3f, cy = 2.35f, w = 3.2f, h = 1.75f;
        Block(board, "Board", new Vector3(x, cy, cz), new Vector3(0.05f, h, w), _woodLight, 1.2f, false);
        Block(board, "Frame_T", new Vector3(x + 0.03f, cy + h / 2, cz), new Vector3(0.07f, 0.07f, w + 0.07f), _woodDark, 1f, false);
        Block(board, "Frame_B", new Vector3(x + 0.03f, cy - h / 2, cz), new Vector3(0.07f, 0.07f, w + 0.07f), _woodDark, 1f, false);
        Block(board, "Frame_L", new Vector3(x + 0.03f, cy, cz - w / 2), new Vector3(0.07f, h, 0.07f), _woodDark, 1f, false);
        Block(board, "Frame_R", new Vector3(x + 0.03f, cy, cz + w / 2), new Vector3(0.07f, h, 0.07f), _woodDark, 1f, false);
        // the map (the long city map of the texture, lying on its side): faces +X
        Sheet(board, "Map", new Vector3(x + 0.03f, cy + 0.05f, cz - 0.25f), new Vector2(1.45f, 2.35f), _map, new Rect(0.215f, 0.0f, 0.38f, 0.78f), new Vector3(0f, 0f, -90f));
        var rnd = new System.Random(3);
        Vector3[] notes = { new Vector3(0, 0.55f, 1.25f), new Vector3(0, 0.05f, 1.3f), new Vector3(0, -0.5f, 1.2f), new Vector3(0, 0.6f, -1.45f), new Vector3(0, -0.55f, -1.4f) };
        foreach (var n in notes)
            Sheet(board, "Note", new Vector3(x + 0.035f, cy + n.y, cz + n.z), new Vector2(0.24f, 0.3f), _paper, new Rect(0, 0, 1, 1), new Vector3((float)rnd.NextDouble() * 10f - 5f, 0f, -90f));
        var pinMat = Unlit("WR_PinRed", new Color(0.6f, 0.08f, 0.06f));
        Vector3[] pins = { new Vector3(0, 0.3f, -0.6f), new Vector3(0, -0.2f, 0.1f), new Vector3(0, 0.45f, 0.5f), new Vector3(0, -0.45f, -0.9f) };
        foreach (var p in pins) Block(board, "Pin", new Vector3(x + 0.06f, cy + p.y, cz + p.z), new Vector3(0.03f, 0.03f, 0.03f), pinMat, 1f, false);
    }

    // ---------------------------------------------------------------- lights

    static void BuildLights(Transform room)
    {
        var lights = new GameObject("Lights").transform; lights.SetParent(room, false);
        HangingLamp(lights, "Lamp Table", new Vector3(-0.6f, 3.0f, 0.6f), 7f, true);
        HangingLamp(lights, "Lamp Bunks", new Vector3(4.0f, 3.2f, 0.6f), 5f, false);
        HangingLamp(lights, "Lamp Desk", new Vector3(-4.5f, 3.2f, 2.3f), 5f, false);

        // the grey daylight through the window
        var win = new GameObject("Window Light").transform; win.SetParent(lights, false);
        win.localPosition = new Vector3(1.4f, 3.4f, HZ + 0.6f); win.localEulerAngles = new Vector3(38f, 180f, 0f);
        var wl = win.gameObject.AddComponent<Light>(); wl.type = LightType.Spot; wl.color = new Color(0.72f, 0.80f, 0.92f);
        wl.intensity = 16f; wl.range = 12f; wl.spotAngle = 78f; wl.innerSpotAngle = 30f; wl.shadows = LightShadows.Soft;

        // a candle glow at the desk
        var cand = new GameObject("Desk Candle Light").transform; cand.SetParent(lights, false);
        cand.localPosition = new Vector3(-5.5f, 1.25f, 1.55f);
        var cl = cand.gameObject.AddComponent<Light>(); cl.type = LightType.Point; cl.color = new Color(1f, 0.62f, 0.3f); cl.intensity = 0.8f; cl.range = 2.6f; cl.shadows = LightShadows.None;
        var ff = cand.gameObject.AddComponent<Title.FireFlicker>(); ff.baseIntensity = cl.intensity; ff.amount = 0.3f; ff.speed = 9f;
    }

    static void HangingLamp(Transform parent, string name, Vector3 at, float intensity, bool shadows)
    {
        var lamp = new GameObject(name).transform; lamp.SetParent(parent, false); lamp.localPosition = at;
        // the chain up to the ceiling beam
        float up = H - 0.3f - at.y;
        Block(lamp, "Chain", new Vector3(0f, up / 2 + 0.25f, 0f), new Vector3(0.02f, up, 0.02f), _iron, 1f, false);
        // shade + glowing bulb of an oil lamp
        Block(lamp, "Cap", new Vector3(0f, 0.22f, 0f), new Vector3(0.18f, 0.06f, 0.18f), _iron, 1f, false);
        var shade = Block(lamp, "Shade", new Vector3(0f, 0.12f, 0f), new Vector3(0.5f, 0.05f, 0.5f), _iron, 1f, false);
        var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.DestroyImmediate(bulb.GetComponent<Collider>());
        bulb.name = "Glow"; bulb.transform.SetParent(lamp, false); bulb.transform.localPosition = new Vector3(0f, 0.02f, 0f); bulb.transform.localScale = new Vector3(0.14f, 0.18f, 0.14f);
        var br = bulb.GetComponent<MeshRenderer>(); br.sharedMaterial = _glow; br.shadowCastingMode = ShadowCastingMode.Off;
        var lightGo = new GameObject("Light"); lightGo.transform.SetParent(lamp, false); lightGo.transform.localPosition = new Vector3(0f, -0.08f, 0f);
        var l = lightGo.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.70f, 0.42f);
        l.intensity = intensity; l.range = 8.5f; l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        if (shadows) l.shadowNearPlane = 0.25f;
        var ff = lightGo.AddComponent<Title.FireFlicker>(); ff.baseIntensity = intensity; ff.amount = 0.08f; ff.speed = 3f;   // an oil flame, barely moving
    }

    // ---------------------------------------------------------------- logic (made once, then left to the user)

    static void EnsureDistrict(Transform logic)
    {
        var d = logic.GetComponent<ExplorationDistrict>();
        if (d != null) return;
        d = logic.gameObject.AddComponent<ExplorationDistrict>();
        d.startHere = false;
        d.deactivateWhenAway = true;   // nothing of the room runs or draws while the player is in the city
    }

    static void EnsureCamera(Transform logic)
    {
        Transform zone = logic.Find("CameraZone");
        if (zone != null) return;
        zone = new GameObject("CameraZone").transform; zone.SetParent(logic, false);
        zone.localPosition = new Vector3(0f, H / 2, 0f);
        var box = zone.gameObject.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(2 * HX, H, 2 * HZ);
        var cz = zone.gameObject.AddComponent<CameraZone>();
        var point = new GameObject("CameraPoint").transform; point.SetParent(zone, false);
        point.position = Origin + new Vector3(0.7f, 3.4f, -HZ - 0.9f);
        point.rotation = Quaternion.Euler(25f, -4f, 0f);
        var so = new SerializedObject(cz);
        so.FindProperty("mode").enumValueIndex = (int)CameraZone.ZoneMode.FixedPoint;
        so.FindProperty("fixedPoint").objectReferenceValue = point;
        so.FindProperty("lookAtPlayer").boolValue = false;
        so.FindProperty("alignWithRoad").boolValue = false;
        so.FindProperty("preset.fov").floatValue = 54f;
        so.FindProperty("preset.blendTime").floatValue = 0f;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void EnsureBounds(Transform logic)
    {
        if (logic.Find("RoadBounds") != null) return;
        var rb = new GameObject("RoadBounds").transform; rb.SetParent(logic, false);
        rb.localPosition = new Vector3(0f, 1f, 0f);
        var box = rb.gameObject.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(2 * HX - 0.2f, 2f, 2 * HZ - 0.2f);
        var road = rb.gameObject.AddComponent<RoadBounds>();
        var so = new SerializedObject(road);
        so.FindProperty("direction").enumValueIndex = (int)RoadBounds.DirectionMode.None;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static InteractPrompt Prompt(Transform parent, string name, Vector3 local, LocalizedText text)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(UIDir + "/InteractPrompt.prefab");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
        go.name = name;
        go.transform.localPosition = local;
        var p = go.GetComponent<InteractPrompt>();
        p.label = text;
        return p;
    }

    static void EnsureInteractions(Transform logic)
    {
        // where the player arrives (and wakes up)
        if (logic.Find("SpawnPoint") == null)
        {
            var sp = new GameObject("SpawnPoint").transform; sp.SetParent(logic, false);
            sp.localPosition = new Vector3(-4.9f, 0.05f, -3.3f); sp.localEulerAngles = new Vector3(0f, 90f, 0f);
        }

        // the planning table
        if (logic.Find("Plan Spot") == null)
        {
            var spot = new GameObject("Plan Spot").transform; spot.SetParent(logic, false);
            spot.localPosition = new Vector3(-0.6f, 1f, 0.6f);
            var box = spot.gameObject.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(4.2f, 2f, 3.0f);
            var s = spot.gameObject.AddComponent<WarRoomSpot>();
            s.prompt = Prompt(spot, "Prompt", new Vector3(0.2f, 0.85f, 0f), new LocalizedText("PLAN", "PLANEJAR"));
        }

        // the bunks: rest until tomorrow
        if (logic.Find("Rest Spot") == null)
        {
            var spot = new GameObject("Rest Spot").transform; spot.SetParent(logic, false);
            spot.localPosition = new Vector3(4.4f, 1f, 0.65f);
            var box = spot.gameObject.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(2.0f, 2f, 5.6f);
            var bed = spot.gameObject.AddComponent<RestBed>();
            var wake = new GameObject("WakeUpPoint").transform; wake.SetParent(spot, false);
            wake.localPosition = new Vector3(-0.6f, -0.95f, -1.1f); wake.localEulerAngles = new Vector3(0f, -90f, 0f);
            bed.wakeUpPoint = wake;
            bed.prompt = Prompt(spot, "Prompt", new Vector3(-0.4f, 1.3f, 0f), new LocalizedText("REST", "DESCANSAR"));
        }

        // the door back to the city
        if (logic.Find("Exit Door") == null)
        {
            var exit = new GameObject("Exit Door").transform; exit.SetParent(logic, false);
            exit.localPosition = new Vector3(-HX + 0.55f, 1f, -3.3f);
            var box = exit.gameObject.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(1.1f, 2f, 1.6f);
            var door = exit.gameObject.AddComponent<SceneDoor>();
            var prompt = Prompt(exit, "Prompt", new Vector3(0.3f, 1.75f, 0f), new LocalizedText("LEAVE", "SAIR"));
            var so = new SerializedObject(door);
            so.FindProperty("targetScene").stringValue = "Kirkestrand";
            so.FindProperty("spawnPointName").stringValue = "WarRoomExit";
            so.FindProperty("prompt").objectReferenceValue = prompt;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    static void EnsureHUD(Scene scene)
    {
        foreach (GameObject r in scene.GetRootGameObjects()) if (r.GetComponent<WarRoomHUD>() != null) return;
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(UIDir + "/WarRoomHUD.prefab");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, scene);
        go.name = "WarRoomHUD";
    }

    static void EnsureLighting(Scene scene)
    {
        // this scene's own ambient light and fog (used while it is the active scene, i.e. while the player is here)
        Scene active = SceneManager.GetActiveScene();
        SceneManager.SetActiveScene(scene);
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.34f, 0.32f, 0.30f);
        RenderSettings.ambientEquatorColor = new Color(0.24f, 0.21f, 0.18f);
        RenderSettings.ambientGroundColor = new Color(0.11f, 0.10f, 0.09f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.16f, 0.15f, 0.14f);
        RenderSettings.fogStartDistance = 6f;
        RenderSettings.fogEndDistance = 40f;
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.reflectionIntensity = 0.3f;
        if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
    }

    // ====================================================================== 3. connect to the city

    [MenuItem("Tools/SRPG/War Room/3. Connect to Kirkestrand")]
    public static void ConnectToKirkestrand()
    {
        // build settings
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (!scenes.Exists(s => s.path == ScenePath)) { scenes.Add(new EditorBuildSettingsScene(ScenePath, true)); EditorBuildSettings.scenes = scenes.ToArray(); }

        Scene city = SceneManager.GetSceneByName("Kirkestrand");
        if (!city.IsValid() || !city.isLoaded) { Debug.LogError("[WarRoomBuilder] Open Kirkestrand first."); return; }
        if (city.isDirty) { Debug.LogError("[WarRoomBuilder] Save Kirkestrand first (it has unsaved changes)."); return; }

        foreach (var c in Object.FindObjectsByType<CompanionScenes>(FindObjectsInactive.Include))
            if (c.gameObject.scene == city && !c.scenes.Contains(SceneName)) { c.scenes.Add(SceneName); EditorUtility.SetDirty(c); }

        GameObject existing = null;
        foreach (GameObject r in city.GetRootGameObjects()) if (r.name == "Door_To_WarRoom") existing = r;
        if (existing == null)
        {
            // the arched wooden door of the stone house by the church, where Regular_Woman2 stands
            var door = new GameObject("Door_To_WarRoom");
            SceneManager.MoveGameObjectToScene(door, city);
            door.transform.position = new Vector3(-240.3f, 4.6f, -387.9f);
            var box = door.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(1.6f, 2.2f, 1.6f);
            var sd = door.AddComponent<SceneDoor>();
            var prompt = Prompt(door.transform, "Prompt", new Vector3(0f, 2.0f, 0f), new LocalizedText("WAR ROOM", "SALA DE GUERRA"));
            prompt.transform.localScale = Vector3.one * 2.2f;   // the city camera is far away
            var so = new SerializedObject(sd);
            so.FindProperty("targetScene").stringValue = SceneName;
            so.FindProperty("spawnPointName").stringValue = "SpawnPoint";
            so.FindProperty("prompt").objectReferenceValue = prompt;
            so.ApplyModifiedPropertiesWithoutUndo();

            var exit = new GameObject("WarRoomExit");
            SceneManager.MoveGameObjectToScene(exit, city);
            exit.transform.position = new Vector3(-241.1f, 3.55f, -387.4f);
            exit.transform.rotation = Quaternion.Euler(0f, 270f, 0f);   // stepping out, back to the door
        }
        EditorSceneManager.MarkSceneDirty(city);
        EditorSceneManager.SaveScene(city);
        Debug.Log("[WarRoomBuilder] Kirkestrand connected to the War Room.");
    }
}
