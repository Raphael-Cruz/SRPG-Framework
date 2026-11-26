using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tools > SRPG > UI > Build Storage Chest: makes Resources/UI/Codex/StorageChest from the QUEST CODEX prefab as it is
/// now (frame, header, hint, CLOSE, divider - with your edits), with two item lists: CARRIED and IN THE CHEST.
/// An existing chest prefab is kept (delete it to make it again).
/// </summary>
public static class StorageChestBuilder
{
    const string Codex = "Assets/Resources/UI/Codex/QuestCodex.prefab";
    const string PrefabPath = "Assets/Resources/UI/Codex/StorageChest.prefab";

    [MenuItem("Tools/SRPG/UI/Build Storage Chest")]
    public static void Build() => Build(false);

    public static void Build(bool replace)
    {
        if (File.Exists(PrefabPath) && !replace) { Debug.Log("[StorageChestBuilder] " + PrefabPath + " exists (delete it to rebuild)."); return; }
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(Codex);
        if (src == null) { Debug.LogError("[StorageChestBuilder] The quest codex prefab is missing."); return; }

        GameObject root = Object.Instantiate(src);
        root.name = "StorageChest";
        var codex = root.GetComponent<QuestCodexUI>();
        Sprite active = codex.rowActive, idle = codex.rowIdle;
        Object.DestroyImmediate(codex);
        var ui = root.AddComponent<StorageChestUI>();
        ui.rowActive = active; ui.rowIdle = idle;

        Transform panel = root.transform.Find("Panel");
        foreach (string n in new[] { "List", "Detail", "Empty", "Deploy", "Tabs", "DayBadge", "Divider/Handle" })
        { var t = panel.Find(n); if (t != null) Object.DestroyImmediate(t.gameObject); }
        var header = panel.Find("Header").GetComponent<TMP_Text>(); header.text = "BAÚ";
        TMP_FontAsset font = header.font;

        Side(panel, "Carried", "COM O GRUPO", "O grupo não carrega nada.", 180, 482, font, idle);
        Side(panel, "Chest", "NO BAÚ", "O baú está vazio.", 712, 476, font, idle);

        var hint = panel.Find("Hint")?.GetComponent<TMP_Text>();
        if (hint != null) hint.text = "[W/S] Escolher   [A/D] Lado   [E] Mover 1   [X] Mover tudo   [Q] Voltar";

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log("[StorageChestBuilder] " + PrefabPath + " built.");
    }

    static void Side(Transform panel, string name, string title, string empty, float x, float w, TMP_FontAsset font, Sprite idle)
    {
        var side = Rect(name, panel); Box(side, x, 178, w, 470);
        var t = Text("Title", side, font, 21f, new Color(0.86f, 0.66f, 0.38f), FontStyles.Bold, TextAlignmentOptions.Left);
        Box(t.rectTransform, 12, 0, w - 24, 32); t.characterSpacing = 2f; t.text = title;

        var list = Rect("List", side); Box(list, 0, 40, w, 428);
        list.gameObject.AddComponent<RectMask2D>();
        list.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
        var content = Rect("Content", list); content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f); content.pivot = new Vector2(0.5f, 1f);
        content.offsetMin = content.offsetMax = Vector2.zero;
        var vl = content.gameObject.AddComponent<VerticalLayoutGroup>(); vl.spacing = 2f; vl.childControlWidth = true; vl.childControlHeight = false; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var sr = list.gameObject.AddComponent<ScrollRect>(); sr.content = content; sr.viewport = list; sr.horizontal = false; sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 30f; sr.inertia = false;

        var row = Rect("RowTemplate", content); row.sizeDelta = new Vector2(w, 58f);
        var img = row.gameObject.AddComponent<Image>(); img.sprite = idle; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 4.2f;
        var b = row.gameObject.AddComponent<Button>(); b.targetGraphic = img; b.transition = Selectable.Transition.None;
        var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
        var icon = Rect("Icon", row); icon.anchorMin = icon.anchorMax = icon.pivot = new Vector2(0f, 0.5f); icon.sizeDelta = new Vector2(40f, 40f); icon.anchoredPosition = new Vector2(44f, 0f);
        var ii = icon.gameObject.AddComponent<Image>(); ii.preserveAspect = true; ii.raycastTarget = false;
        var n = Text("Name", row, font, 20f, new Color(0.94f, 0.88f, 0.74f), FontStyles.Normal, TextAlignmentOptions.Left);
        n.rectTransform.anchorMin = Vector2.zero; n.rectTransform.anchorMax = Vector2.one; n.rectTransform.offsetMin = new Vector2(94f, 4f); n.rectTransform.offsetMax = new Vector2(-110f, -4f); n.text = "Potion of Healing";
        var c = Text("Count", row, font, 20f, new Color(0.86f, 0.66f, 0.38f), FontStyles.Bold, TextAlignmentOptions.Right);
        c.rectTransform.anchorMin = new Vector2(1f, 0f); c.rectTransform.anchorMax = new Vector2(1f, 1f); c.rectTransform.pivot = new Vector2(1f, 0.5f);
        c.rectTransform.sizeDelta = new Vector2(70f, -8f); c.rectTransform.anchoredPosition = new Vector2(-40f, 0f); c.text = "x3";

        var e = Text("Empty", side, font, 19f, new Color(0.62f, 0.60f, 0.56f), FontStyles.Italic, TextAlignmentOptions.Center);
        Box(e.rectTransform, 0, 200, w, 40); e.text = empty;
    }

    static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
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
        t.enableAutoSizing = true; t.fontSizeMax = size; t.fontSizeMin = Mathf.Max(10f, size * 0.6f);
        return t;
    }
}
