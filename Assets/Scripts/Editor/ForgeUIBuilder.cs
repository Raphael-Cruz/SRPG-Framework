using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tools > SRPG > UI > Build Forge UI: makes the prefab Resources/UI/Forge/ForgeUI (the blacksmith's Services box and
/// Forge window, see ForgeUI). It does NOT overwrite an existing prefab - rename or move the old one first.
/// Placeholder look (dark panels, codex buttons, storage-chest rows): replace the art in the prefab freely.
/// </summary>
public static class ForgeUIBuilder
{
    const string Folder = "Assets/Resources/UI/Forge";
    const string PrefabPath = Folder + "/ForgeUI.prefab";

    static TMP_FontAsset _font;
    static readonly Color Gold = new Color(0.86f, 0.66f, 0.38f);
    static readonly Color Cream = new Color(0.94f, 0.88f, 0.74f);
    static readonly Color Dim = new Color(0.62f, 0.60f, 0.56f);

    [MenuItem("Tools/SRPG/UI/Build Forge UI")]
    public static void Build()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
        {
            EditorUtility.DisplayDialog("Forge UI", PrefabPath + " already exists. Rename or move it first (it is never overwritten).", "OK");
            return;
        }
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Resources/UI", "Forge");

        foreach (var f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>()) if (f.name.StartsWith("EBGaramond")) { _font = f; break; }
        var chest = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/Codex/StorageChest.prefab");
        var chestUI = chest != null ? chest.GetComponent<StorageChestUI>() : null;
        Sprite btnOn = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/UI/Codex/button_active.png");
        Sprite btnOff = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/UI/Codex/button_desactived.png");
        Sprite coin = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/ShopUI/CoinIcon.png");
        Sprite divider = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/UI/Codex/divider.png");

        var root = new GameObject("ForgeUI", typeof(RectTransform));
        var canvas = root.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 30500;
        var scaler = root.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
        root.AddComponent<GraphicRaycaster>();
        root.AddComponent<CanvasGroup>();
        var ui = root.AddComponent<ForgeUI>();
        ui.rowActive = chestUI != null ? chestUI.rowActive : null; ui.rowIdle = chestUI != null ? chestUI.rowIdle : null;
        ui.tabActive = btnOn; ui.tabIdle = btnOff; ui.coinIcon = coin;

        var dim = R("Dim", root.transform); Stretch(dim);
        dim.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);

        // ---- services box
        var svc = R("Services", root.transform); svc.sizeDelta = new Vector2(560f, 440f);
        Panel(svc);
        var st = T("Title", svc, new Vector2(0f, 160f), new Vector2(480f, 60f), 34f, Gold, FontStyles.Bold | FontStyles.SmallCaps); st.text = "Blacksmith";
        Div(svc, new Vector2(0f, 118f), 420f, divider);
        string[] names = { "Buy", "Forge", "Leave" }; string[] words = { "BUY", "FORGE", "LEAVE" };
        for (int i = 0; i < 3; i++) Btn(names[i], svc, new Vector2(0f, 50f - i * 92f), new Vector2(380f, 76f), ui.rowIdle, words[i], 30f);

        // ---- forge window
        var forge = R("Forge", root.transform); forge.sizeDelta = new Vector2(1700f, 920f);
        Panel(forge);
        var hd = T("Header", forge, new Vector2(0f, 410f), new Vector2(600f, 70f), 48f, Gold, FontStyles.Bold | FontStyles.SmallCaps); hd.text = "FORGE";
        var gold = T("Gold", forge, new Vector2(640f, 410f), new Vector2(360f, 50f), 28f, Cream, FontStyles.Bold); gold.alignment = TextAlignmentOptions.Right; gold.text = "2.350 Gold";
        Div(forge, new Vector2(0f, 368f), 1560f, divider);
        var hint = T("Hint", forge, new Vector2(0f, -420f), new Vector2(1500f, 40f), 22f, Dim, FontStyles.Normal); hint.text = "[W/S] Choose   [A/D] Tab   [E] Confirm   [Q] Back";

        // left: pieces
        var pieces = R("Pieces", forge); pieces.anchoredPosition = new Vector2(-560f, -20f); pieces.sizeDelta = new Vector2(520f, 740f);
        var ptitle = T("Title", pieces, new Vector2(0f, 345f), new Vector2(500f, 44f), 26f, Gold, FontStyles.Bold); ptitle.alignment = TextAlignmentOptions.Left; ptitle.text = "EQUIPMENT";
        var plist = List("List", pieces, new Vector2(0f, -25f), new Vector2(520f, 690f), 6f);
        var prow = Row("RowTemplate", plist, 84f, ui.rowIdle);
        Icon(prow, new Vector2(14f, 0f), 62f);
        var pn = T("Name", prow, new Vector2(88f, 14f), new Vector2(340f, 34f), 23f, Cream, FontStyles.Normal); Left(pn); pn.text = "Carbon Steel Longsword";
        var po = T("Owner", prow, new Vector2(88f, -18f), new Vector2(340f, 28f), 18f, Dim, FontStyles.Italic); Left(po); po.text = "Ivar - equipped";
        var pt = T("Tier", prow, new Vector2(440f, 0f), new Vector2(56f, 40f), 24f, Gold, FontStyles.Bold); Left(pt); pt.text = "T2";
        var pu = T("Upgrade", prow, new Vector2(486f, 14f), new Vector2(26f, 30f), 24f, new Color(0.55f, 0.88f, 0.45f), FontStyles.Bold); Left(pu); pu.text = "+";
        var empty = T("Empty", pieces, new Vector2(0f, 100f), new Vector2(480f, 80f), 22f, Dim, FontStyles.Italic, true); empty.text = "The party has no equipment to work on.";

        // middle: tabs + panes
        var work = R("Work", forge); work.anchoredPosition = new Vector2(0f, -20f); work.sizeDelta = new Vector2(540f, 740f);
        Btn("TabReforge", work, new Vector2(-136f, 340f), new Vector2(260f, 62f), btnOn, "REFORGE", 26f);
        Btn("TabWorkshop", work, new Vector2(136f, 340f), new Vector2(260f, 62f), btnOff, "WORKSHOP", 26f);

        var rf = R("Reforge", work); rf.sizeDelta = new Vector2(540f, 640f); rf.anchoredPosition = new Vector2(0f, -40f);
        Piece("From", rf, new Vector2(0f, 200f));
        var arrow = T("Arrow", rf, new Vector2(0f, 60f), new Vector2(120f, 70f), 56f, Gold, FontStyles.Bold); arrow.text = "↓";
        Piece("To", rf, new Vector2(0f, -80f));
        var note = T("Note", rf, new Vector2(0f, -240f), new Vector2(500f, 110f), 22f, Cream, FontStyles.Italic, true); note.text = "";

        var ws = R("Workshop", work); ws.sizeDelta = new Vector2(540f, 640f); ws.anchoredPosition = new Vector2(0f, -40f);
        var inst = T("Installed", ws, new Vector2(0f, 280f), new Vector2(520f, 44f), 22f, Gold, FontStyles.Italic, true); inst.text = "Installed: none";
        var ulist = List("List", ws, new Vector2(0f, -10f), new Vector2(540f, 520f), 8f);
        var urow = Row("RowTemplate", ulist, 120f, ui.rowIdle);
        var un = T("Name", urow, new Vector2(20f, 32f), new Vector2(500f, 36f), 24f, Cream, FontStyles.Bold); Left(un); un.text = "Serrated Edge";
        var ue = T("Effect", urow, new Vector2(20f, -16f), new Vector2(500f, 64f), 19f, Dim, FontStyles.Normal, true); Left(ue); ue.text = "Crit +10%, Hit -5%";
        var wn = T("Note", ws, new Vector2(0f, -290f), new Vector2(500f, 60f), 20f, Dim, FontStyles.Italic, true); wn.text = "";
        ws.gameObject.SetActive(false);

        // right: preview
        var pv = R("Preview", forge); pv.anchoredPosition = new Vector2(560f, -20f); pv.sizeDelta = new Vector2(520f, 740f);
        var pvt = T("Title", pv, new Vector2(0f, 345f), new Vector2(500f, 44f), 26f, Gold, FontStyles.Bold); pvt.alignment = TextAlignmentOptions.Left; pvt.text = "PREVIEW";
        var diff = T("Diff", pv, new Vector2(0f, 175f), new Vector2(500f, 300f), 23f, Cream, FontStyles.Normal, true);
        diff.alignment = TextAlignmentOptions.TopLeft; diff.text = "Damage  1~8  →  2~10\nHit  +0%  →  +5%";
        var ct = T("CostTitle", pv, new Vector2(0f, 0f), new Vector2(500f, 40f), 26f, Gold, FontStyles.Bold); ct.alignment = TextAlignmentOptions.Left; ct.text = "COST";
        var costs = R("Costs", pv); costs.anchoredPosition = new Vector2(0f, -110f); costs.sizeDelta = new Vector2(500f, 170f);
        var vl = costs.gameObject.AddComponent<VerticalLayoutGroup>(); vl.spacing = 4f; vl.childAlignment = TextAnchor.UpperLeft;
        vl.childControlWidth = true; vl.childControlHeight = false; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
        var crow = R("CostTemplate", costs); crow.sizeDelta = new Vector2(500f, 40f);
        Icon(crow, new Vector2(0f, 0f), 36f);
        var ctx = T("Text", crow, new Vector2(46f, 0f), new Vector2(450f, 36f), 22f, Cream, FontStyles.Normal); Left(ctx); ctx.text = "Carbon Steel Ingot  1 / 2";
        var msg = T("Message", pv, new Vector2(0f, -225f), new Vector2(500f, 56f), 21f, new Color(0.94f, 0.42f, 0.36f), FontStyles.Italic, true); msg.text = "";
        Btn("Confirm", pv, new Vector2(-128f, -310f), new Vector2(240f, 72f), btnOn, "CONFIRM", 28f);
        Btn("Back", pv, new Vector2(128f, -310f), new Vector2(240f, 72f), btnOff, "BACK", 28f);

        forge.gameObject.SetActive(false);
        var saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        Debug.Log("[ForgeUIBuilder] Saved " + PrefabPath, saved);
    }

    // ------------------------------------------------------------------ parts

    static RectTransform R(string name, Transform parent) { var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false); return (RectTransform)go.transform; }
    static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
    static void Left(TMP_Text t) { t.alignment = TextAlignmentOptions.Left; var r = t.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0f, 0.5f); r.pivot = new Vector2(0f, 0.5f); }

    static void Panel(RectTransform r)
    {
        var img = r.gameObject.AddComponent<Image>(); img.color = new Color(0.075f, 0.06f, 0.05f, 0.97f);
        var o = r.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0.62f, 0.46f, 0.22f, 0.9f); o.effectDistance = new Vector2(3f, -3f);
    }

    static void Div(RectTransform parent, Vector2 pos, float w, Sprite sp)
    {
        var d = R("Divider", parent); d.anchoredPosition = pos; d.sizeDelta = new Vector2(w, sp != null ? 18f : 2f);
        var img = d.gameObject.AddComponent<Image>(); img.raycastTarget = false;
        if (sp != null) { img.sprite = sp; img.preserveAspect = false; } else img.color = new Color(0.62f, 0.46f, 0.22f, 0.7f);
    }

    static TextMeshProUGUI T(string name, Transform parent, Vector2 pos, Vector2 size, float fs, Color c, FontStyles st, bool wrap = false)
    {
        var r = R(name, parent); r.anchoredPosition = pos; r.sizeDelta = size;
        var t = r.gameObject.AddComponent<TextMeshProUGUI>();
        if (_font != null) t.font = _font;
        t.fontSize = fs; t.enableAutoSizing = true; t.fontSizeMax = fs; t.fontSizeMin = Mathf.Max(10f, fs * 0.55f);
        t.color = c; t.fontStyle = st; t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false;
        t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Ellipsis;
        return t;
    }

    static void Btn(string name, Transform parent, Vector2 pos, Vector2 size, Sprite sp, string label, float fs)
    {
        var b = R(name, parent); b.anchoredPosition = pos; b.sizeDelta = size;
        var img = b.gameObject.AddComponent<Image>(); img.sprite = sp; if (sp == null) img.color = new Color(1f, 1f, 1f, 0.08f);
        b.gameObject.AddComponent<Button>().targetGraphic = img;
        var l = T("Label", b, Vector2.zero, size - new Vector2(30f, 14f), fs, Cream, FontStyles.Bold | FontStyles.SmallCaps); l.text = label;
    }

    static RectTransform List(string name, Transform parent, Vector2 pos, Vector2 size, float spacing)
    {
        var l = R(name, parent); l.anchoredPosition = pos; l.sizeDelta = size;
        var sr = l.gameObject.AddComponent<ScrollRect>(); sr.horizontal = false; sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 30f;
        var vp = R("Viewport", l); Stretch(vp); vp.gameObject.AddComponent<RectMask2D>();
        var vimg = vp.gameObject.AddComponent<Image>(); vimg.color = new Color(0f, 0f, 0f, 0.001f);
        var c = R("Content", vp); c.anchorMin = new Vector2(0f, 1f); c.anchorMax = new Vector2(1f, 1f); c.pivot = new Vector2(0.5f, 1f); c.offsetMin = c.offsetMax = Vector2.zero;
        var vl = c.gameObject.AddComponent<VerticalLayoutGroup>(); vl.spacing = spacing; vl.childControlWidth = true; vl.childControlHeight = false; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
        c.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        sr.viewport = vp; sr.content = c;
        return c;
    }

    static RectTransform Row(string name, RectTransform content, float h, Sprite sp)
    {
        var r = R(name, content); r.sizeDelta = new Vector2(0f, h);
        var img = r.gameObject.AddComponent<Image>(); img.sprite = sp; if (sp == null) img.color = new Color(1f, 1f, 1f, 0.06f);
        r.gameObject.AddComponent<Button>().targetGraphic = img;
        var le = r.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = h; le.minHeight = h;
        return r;
    }

    static void Icon(RectTransform parent, Vector2 pos, float size)
    {
        var i = R("Icon", parent); i.anchorMin = i.anchorMax = new Vector2(0f, 0.5f); i.pivot = new Vector2(0f, 0.5f); i.anchoredPosition = pos; i.sizeDelta = new Vector2(size, size);
        var img = i.gameObject.AddComponent<Image>(); img.preserveAspect = true; img.raycastTarget = false;
    }

    static void Piece(string name, Transform parent, Vector2 pos)
    {
        var p = R(name, parent); p.anchoredPosition = pos; p.sizeDelta = new Vector2(500f, 120f);
        var bg = p.gameObject.AddComponent<Image>(); bg.color = new Color(1f, 1f, 1f, 0.05f); bg.raycastTarget = false;
        Icon(p, new Vector2(16f, 0f), 92f);
        var n = T("Name", p, new Vector2(124f, 18f), new Vector2(360f, 44f), 26f, Cream, FontStyles.Bold); Left(n); n.text = "Pig-Iron Longsword";
        var d = T("Detail", p, new Vector2(124f, -24f), new Vector2(360f, 34f), 20f, Gold, FontStyles.Italic); Left(d); d.text = "Tier 1 - Pig-Iron";
    }
}
