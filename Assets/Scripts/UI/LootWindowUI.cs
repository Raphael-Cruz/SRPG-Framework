using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// "Treasure!" window: what was found (a chest), one row per thing - icon, name, and a note (who got it).
/// LootWindowUI.Show(title, rows, closed). Confirm / back / the OK button close it.
/// The look is the prefab Resources/UI/Common/LootWindow (made once by BuildHierarchy; edit it freely - parts are
/// found by name: Panel/Title, Panel/Rows, Panel/Rows/Row (template: Icon, Name, Note), Panel/OK(/Label)).
/// </summary>
public class LootWindowUI : MonoBehaviour
{
    public struct Row { public Sprite icon; public string name; public string note; }

    public float fadeSeconds = 0.18f;

    static LootWindowUI _inst;
    static readonly LocalizedText DefTitle = new LocalizedText("TREASURE!", "TESOURO!");
    static readonly LocalizedText OkWord = new LocalizedText("OK", "OK");

    CanvasGroup _group;
    TMP_Text _title, _okLabel;
    RectTransform _rows;
    GameObject _template;
    readonly List<GameObject> _made = new List<GameObject>();
    Action _closed;
    int _openFrame;
    bool _open;

    public static bool IsOpen => _inst != null && _inst._open;

    public static void Show(string title, List<Row> rows, Action closed)
    {
        if (_inst == null)
        {
            var prefab = Resources.Load<GameObject>("UI/Common/LootWindow");
            GameObject go = prefab != null ? Instantiate(prefab) : new GameObject("LootWindow", typeof(RectTransform), typeof(LootWindowUI));
            go.name = "LootWindow";
            DontDestroyOnLoad(go);
            _inst = go.GetComponent<LootWindowUI>();
            if (prefab == null) _inst.BuildHierarchy(null, null);
            _inst.Bind();
        }
        _inst.Open(title, rows, closed);
    }

    void Bind()
    {
        TextFit.All(gameObject);   // every text fits its box (long titles, translations)
        _group = GetComponent<CanvasGroup>();
        _title = transform.Find("Panel/Title")?.GetComponent<TMP_Text>();
        _rows = transform.Find("Panel/Rows") as RectTransform;
        _template = transform.Find("Panel/Rows/Row")?.gameObject;
        if (_template != null) _template.SetActive(false);
        Transform ok = transform.Find("Panel/OK");
        if (ok != null) { _okLabel = ok.Find("Label")?.GetComponent<TMP_Text>(); ok.GetComponent<Button>()?.onClick.AddListener(Close); }
        if (_group != null) { _group.alpha = 0f; _group.blocksRaycasts = false; _group.interactable = false; }
    }

    void Open(string title, List<Row> rows, Action closed)
    {
        _closed = closed;
        if (_title != null) _title.text = string.IsNullOrEmpty(title) ? DefTitle.Current : title;
        if (_okLabel != null) _okLabel.text = OkWord.Current;
        foreach (var g in _made) if (g != null) Destroy(g);
        _made.Clear();
        if (_template != null && rows != null)
            foreach (Row r in rows)
            {
                GameObject row = Instantiate(_template, _rows);
                row.SetActive(true);
                var icon = row.transform.Find("Icon")?.GetComponent<Image>();
                if (icon != null) { icon.sprite = r.icon; icon.enabled = r.icon != null; }
                var n = row.transform.Find("Name")?.GetComponent<TMP_Text>(); if (n != null) n.text = r.name;
                var note = row.transform.Find("Note")?.GetComponent<TMP_Text>(); if (note != null) note.text = r.note ?? "";
                _made.Add(row);
            }
        _open = true; _openFrame = Time.frameCount;
        UIFocus.Push(this);
        if (_group != null) { _group.blocksRaycasts = true; _group.interactable = true; }
        StopAllCoroutines(); StartCoroutine(Fade(1f));
        UiSounds.Confirm();
    }

    void Update()
    {
        if (!_open || Time.frameCount - _openFrame < 2) return;   // the press that opened it is not an answer
        if (GameInput.TakeConfirm() || GameInput.TakeBack()) Close();
    }

    void Close()
    {
        if (!_open) return;
        _open = false;
        UIFocus.Pop(this);
        if (_group != null) { _group.blocksRaycasts = false; _group.interactable = false; }
        StopAllCoroutines(); StartCoroutine(Fade(0f));
        UiSounds.Confirm();
        Action a = _closed; _closed = null;
        a?.Invoke();
    }

    IEnumerator Fade(float to)
    {
        if (_group == null) yield break;
        float from = _group.alpha;
        for (float t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime) { _group.alpha = Mathf.Lerp(from, to, t / fadeSeconds); yield return null; }
        _group.alpha = to;
    }

    // ------------------------------------------------------------------ the look (used once to make the prefab)

    static readonly Color Gold = new Color(0.86f, 0.70f, 0.38f, 1f);
    static readonly Color TextColor = new Color(0.93f, 0.88f, 0.78f, 1f);
    static readonly Color NoteColor = new Color(0.72f, 0.66f, 0.56f, 1f);

    public void BuildHierarchy(TMP_FontAsset font, Sprite buttonSprite)
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 30700;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        var group = gameObject.AddComponent<CanvasGroup>(); group.alpha = 0f;

        var root = (RectTransform)transform; root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.offsetMin = root.offsetMax = Vector2.zero;
        var dim = Rect("Dim", root); dim.anchorMin = Vector2.zero; dim.anchorMax = Vector2.one; dim.offsetMin = dim.offsetMax = Vector2.zero;
        dim.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);

        var panel = Rect("Panel", root);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f); panel.sizeDelta = new Vector2(760f, 470f);
        panel.gameObject.AddComponent<Image>().color = new Color(0.05f, 0.04f, 0.04f, 0.94f);
        Line(panel, "TopLine", 1f); Line(panel, "BottomLine", 0f);

        var title = Text("Title", panel, font, 50f, Gold, FontStyles.Bold);
        title.rectTransform.anchorMin = new Vector2(0.05f, 0.8f); title.rectTransform.anchorMax = new Vector2(0.95f, 0.96f);
        title.characterSpacing = 8f;
        Line(panel, "TitleLine", 0.79f);

        var rows = Rect("Rows", panel);
        rows.anchorMin = new Vector2(0.08f, 0.27f); rows.anchorMax = new Vector2(0.92f, 0.76f); rows.offsetMin = rows.offsetMax = Vector2.zero;
        var v = rows.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 10f; v.childAlignment = TextAnchor.MiddleCenter; v.childControlHeight = false; v.childControlWidth = true;
        v.childForceExpandHeight = false; v.childForceExpandWidth = true;

        var row = Rect("Row", rows); row.sizeDelta = new Vector2(0f, 84f);
        var icon = Rect("Icon", row); icon.anchorMin = icon.anchorMax = new Vector2(0f, 0.5f); icon.pivot = new Vector2(0f, 0.5f);
        icon.sizeDelta = new Vector2(72f, 72f); icon.anchoredPosition = new Vector2(8f, 0f);
        var img = icon.gameObject.AddComponent<Image>(); img.preserveAspect = true; img.raycastTarget = false;
        var name = Text("Name", row, font, 38f, TextColor, FontStyles.Normal);
        name.alignment = TextAlignmentOptions.MidlineLeft;
        name.rectTransform.anchorMin = new Vector2(0f, 0f); name.rectTransform.anchorMax = new Vector2(0.62f, 1f);
        name.rectTransform.offsetMin = new Vector2(100f, 0f); name.rectTransform.offsetMax = Vector2.zero;
        var note = Text("Note", row, font, 28f, NoteColor, FontStyles.Italic);
        note.alignment = TextAlignmentOptions.MidlineRight;
        note.rectTransform.anchorMin = new Vector2(0.62f, 0f); note.rectTransform.anchorMax = new Vector2(1f, 1f);

        var ok = Rect("OK", panel); ok.anchorMin = new Vector2(0.33f, 0.06f); ok.anchorMax = new Vector2(0.67f, 0.22f); ok.offsetMin = ok.offsetMax = Vector2.zero;
        var bimg = ok.gameObject.AddComponent<Image>();
        if (buttonSprite != null) { bimg.sprite = buttonSprite; bimg.color = Color.white; } else bimg.color = new Color(0.86f, 0.70f, 0.38f, 0.35f);
        var b = ok.gameObject.AddComponent<Button>(); b.targetGraphic = bimg; b.transition = Selectable.Transition.None;
        var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
        var lbl = Text("Label", ok, font, 32f, new Color(1f, 0.92f, 0.70f, 1f), FontStyles.Bold);
        lbl.rectTransform.anchorMin = Vector2.zero; lbl.rectTransform.anchorMax = Vector2.one; lbl.characterSpacing = 4f;
    }

    static void Line(RectTransform parent, string name, float y)
    {
        var r = Rect(name, parent);
        r.anchorMin = new Vector2(0.06f, y); r.anchorMax = new Vector2(0.94f, y); r.sizeDelta = new Vector2(0f, 2f); r.anchoredPosition = Vector2.zero;
        var img = r.gameObject.AddComponent<Image>(); img.color = new Color(Gold.r, Gold.g, Gold.b, 0.8f); img.raycastTarget = false;
    }

    static RectTransform Rect(string name, RectTransform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static TMP_Text Text(string name, RectTransform parent, TMP_FontAsset font, float size, Color color, FontStyles style)
    {
        var t = Rect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size; t.color = color; t.fontStyle = style; t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap; t.raycastTarget = false;
        t.enableAutoSizing = true; t.fontSizeMax = size; t.fontSizeMin = size * 0.45f;   // text must fit its box
        t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
        return t;
    }
}
