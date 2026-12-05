using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Full-screen tips / tutorial screen. Its look is the prefab Resources/UI/Tips/TipsUI: edit it freely (scale, move,
/// reorder, put the picture over the frame...). The code only finds these objects BY NAME and fills them:
///   Picture  (Image, the tip's picture; an AspectRatioFitter on it keeps the proportions)
///   Title / Header / Body / Controls  (TextMeshPro texts)
///   Content  (optional CanvasGroup: faded when the page changes)
///   Dots     (container) with one child "Dot" (Image): copied once per page
/// Controls: LB / RB or 1 / 2 = previous / next page; E / Enter / Space / A / click = next page, or close on the last.
/// While it is open the battle input is blocked.
///
///   yield return TipsUI.Show(tip);   // waits until the player closes it (scenario action "Show Tip")
///   TipsUI.Open(tip);                // fire and forget
/// No prefab = it is built by code with the same layout (Tools > Tips > Create Tips UI Prefab makes the prefab).
/// </summary>
public class TipsUI : MonoBehaviour
{
    public const string PrefabResource = "UI/Tips/TipsUI";
    public const string DotResource = "UI/Tips/TipDot";

    public static bool IsOpen { get; private set; }

    static readonly LocalizedText PrevWord = new LocalizedText("Previous", "Anterior");
    static readonly LocalizedText NextWord = new LocalizedText("Next", "Próxima");
    static readonly LocalizedText ContinueWord = new LocalizedText("Continue", "Continuar");
    static readonly LocalizedText CloseWord = new LocalizedText("Close", "Fechar");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { IsOpen = false; }

    /// <summary>Opens the tip and returns when the player closes it.</summary>
    public static IEnumerator Show(TipData tip)
    {
        var ui = Open(tip);
        while (ui != null) yield return null;
    }

    /// <summary>Opens the tip without waiting. Returns null when there is nothing to show.</summary>
    public static TipsUI Open(TipData tip)
    {
        if (tip == null || tip.pages == null || tip.pages.Count == 0) { Debug.LogWarning("[TipsUI] Tip is empty."); return null; }
        var s = TipsSettings.Load();
        if (s == null) { Debug.LogWarning("[TipsUI] Resources/UI/Tips/TipsSettings is missing."); return null; }

        var prefab = Resources.Load<GameObject>(PrefabResource);
        GameObject go = prefab != null ? Instantiate(prefab) : BuildHierarchy(s, Resources.Load<Sprite>(DotResource));
        go.name = "TipsUI";
        var ui = go.GetComponent<TipsUI>();
        if (ui == null) ui = go.AddComponent<TipsUI>();
        ui._tip = tip; ui._s = s;
        ui.Bind();
        ui.StartCoroutine(ui.Run());
        return ui;
    }

    TipData _tip;
    TipsSettings _s;
    int _page;
    CanvasGroup _all, _content;
    Image _picture;
    AspectRatioFitter _pictureFit;
    TMP_Text _title, _header, _body, _hints;
    readonly List<Image> _dots = new List<Image>();

    // ------------------------------------------------------------------ binding (objects found by name)

    void Bind()
    {
        _all = GetComponent<CanvasGroup>();
        if (_all == null) _all = gameObject.AddComponent<CanvasGroup>();
        _all.alpha = 0f;

        _picture = Find<Image>("Picture");
        _pictureFit = _picture != null ? _picture.GetComponent<AspectRatioFitter>() : null;
        _title = Find<TMP_Text>("Title");
        _header = Find<TMP_Text>("Header");
        _body = Find<TMP_Text>("Body");
        _hints = Find<TMP_Text>("Controls");
        _content = Find<CanvasGroup>("Content");

        var dots = FindTransform("Dots");
        var dot = dots != null ? dots.Find("Dot") : null;
        int n = _tip.pages.Count;
        if (dots != null) dots.gameObject.SetActive(n > 1 && dot != null);
        if (dot != null && n > 1)
        {
            var first = dot.GetComponent<Image>();
            _dots.Add(first);
            for (int i = 1; i < n; i++)
            {
                var c = Instantiate(dot.gameObject, dots);
                c.name = "Dot" + (i + 1);
                _dots.Add(c.GetComponent<Image>());
            }
        }

        ShowPage(0);
    }

    Transform FindTransform(string name)
    {
        foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
        return null;
    }

    T Find<T>(string name) where T : Component
    {
        var t = FindTransform(name);
        return t != null ? t.GetComponent<T>() : null;
    }

    // ------------------------------------------------------------------ run

    IEnumerator Run()
    {
        IsOpen = true;
        bool blockedBefore = InputManager.Instance != null && InputManager.Instance.GameplayBlocked;
        if (InputManager.Instance != null) InputManager.Instance.GameplayBlocked = true;

        for (float t = 0f; t < _s.fadeTime; t += Time.unscaledDeltaTime) { _all.alpha = t / _s.fadeTime; yield return null; }
        _all.alpha = 1f;

        float opened = Time.unscaledTime;
        while (true)
        {
            yield return null;
            if (Time.unscaledTime - opened < _s.inputDelay) { GameInput.TakeConfirm(); continue; }

            var kb = Keyboard.current; var pad = Gamepad.current; var mouse = Mouse.current;
            bool prev = (kb != null && (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame)) || (pad != null && pad.leftShoulder.wasPressedThisFrame);
            bool next = (kb != null && (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame)) || (pad != null && pad.rightShoulder.wasPressedThisFrame);
            bool confirm = GameInput.TakeConfirm() || (mouse != null && mouse.leftButton.wasPressedThisFrame);

            if (prev && _page > 0) yield return Turn(_page - 1);
            else if (next && _page < _tip.pages.Count - 1) yield return Turn(_page + 1);
            else if (confirm)
            {
                if (_page < _tip.pages.Count - 1) yield return Turn(_page + 1);
                else break;
            }
        }

        UiSounds.Confirm();
        for (float t = 0f; t < _s.fadeTime; t += Time.unscaledDeltaTime) { _all.alpha = 1f - t / _s.fadeTime; yield return null; }

        if (InputManager.Instance != null) InputManager.Instance.GameplayBlocked = blockedBefore;
        IsOpen = false;
        Destroy(gameObject);
    }

    void OnDestroy() { if (IsOpen) IsOpen = false; }

    // keyboard <-> controller while the tip is open: its buttons are written again
    void OnEnable() { InputGlyphs.Changed += OnDeviceChanged; }
    void OnDisable() { InputGlyphs.Changed -= OnDeviceChanged; }
    void OnDeviceChanged() { if (_tip != null && _tip.pages.Count > 0) ShowPage(_page); }

    IEnumerator Turn(int to)
    {
        UiSounds.UpDown();
        const float half = 0.1f;
        for (float t = 0f; t < half; t += Time.unscaledDeltaTime) { SetPageAlpha(1f - t / half); yield return null; }
        ShowPage(to);
        for (float t = 0f; t < half; t += Time.unscaledDeltaTime) { SetPageAlpha(t / half); yield return null; }
        SetPageAlpha(1f);
    }

    void SetPageAlpha(float a)
    {
        if (_content != null) _content.alpha = a;
        if (_picture != null) _picture.color = new Color(1f, 1f, 1f, a);
    }

    void ShowPage(int i)
    {
        _page = Mathf.Clamp(i, 0, _tip.pages.Count - 1);
        var p = _tip.pages[_page];
        int n = _tip.pages.Count;

        if (_picture != null)
        {
            _picture.sprite = p.image;
            _picture.enabled = p.image != null;
            if (p.image != null && _pictureFit != null) _pictureFit.aspectRatio = p.image.rect.width / Mathf.Max(1f, p.image.rect.height);
        }

        if (_title != null) _title.text = p.title.Current;
        string cat = _tip.category.Current;
        if (_header != null) _header.text = n > 1 ? $"{cat} ({_page + 1}/{n})" : cat;
        if (_body != null) _body.text = InputGlyphs.Resolve(p.Body);   // {CONFIRM}, {CANCEL}... -> the player's buttons

        for (int d = 0; d < _dots.Count; d++) if (_dots[d] != null) _dots[d].color = d == _page ? _s.dotOn : _s.dotOff;

        if (_hints != null)
        {
            bool last = _page == n - 1;
            string go = $"<color=#E8C27A>{InputGlyphs.Name("CONFIRM")}</color>  {(last ? CloseWord.Current : ContinueWord.Current)}";
            _hints.text = n > 1
                ? $"<color=#E8C27A>{InputGlyphs.Name("PREV")}</color>  {PrevWord.Current}      <color=#E8C27A>{InputGlyphs.Name("NEXT")}</color>  {NextWord.Current}\n{go}"
                : go;
        }
    }

    // ------------------------------------------------------------------ default layout (prefab maker / fallback)

    /// <summary>Builds the default tips screen hierarchy (used to make the prefab, or when the prefab is missing).</summary>
    public static GameObject BuildHierarchy(TipsSettings s, Sprite dotSprite)
    {
        var root = new GameObject("TipsUI", typeof(RectTransform));
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 450;
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        root.AddComponent<GraphicRaycaster>();                       // the screen catches the clicks: nothing behind it reacts
        root.AddComponent<CanvasGroup>();
        root.AddComponent<TipsUI>();

        var backdrop = NewImage("Backdrop", root.transform, null, new Color(0f, 0f, 0f, s.backdropAlpha));
        backdrop.raycastTarget = true;
        Stretch(backdrop.rectTransform);

        Vector2 tex = s.frame != null ? s.frame.rect.size : new Vector2(1672f, 941f);
        var panel = new GameObject("Panel", typeof(RectTransform)).GetComponent<RectTransform>();
        panel.SetParent(root.transform, false);
        panel.sizeDelta = new Vector2(s.frameWidth, s.frameWidth * tex.y / tex.x);

        // the picture, clipped to the frame window (behind the frame by default: reorder freely in the prefab)
        var window = new GameObject("PictureWindow", typeof(RectTransform)).GetComponent<RectTransform>();
        window.SetParent(panel, false);
        Place(window, s.pictureRect, tex);
        window.gameObject.AddComponent<RectMask2D>();
        var picture = NewImage("Picture", window, null, Color.white);
        var fit = picture.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fit.aspectRatio = 1.25f;

        var frame = NewImage("Frame", panel, s.frame, Color.white);
        Stretch(frame.rectTransform);

        var content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
        content.SetParent(panel, false);
        Stretch(content);
        content.gameObject.AddComponent<CanvasGroup>();

        var title = NewText("Title", content, s.titleRect, tex, s.titleFont, s.titleSize, s.titleColor, TextAlignmentOptions.Center);
        title.enableAutoSizing = true; title.fontSizeMin = s.titleSize * 0.55f; title.fontSizeMax = s.titleSize;
        title.text = "Title";
        var header = NewText("Header", content, s.headerRect, tex, s.bodyFont, s.headerSize, s.headerColor, TextAlignmentOptions.Center);
        header.characterSpacing = 6f;
        header.text = "TUTORIAL (1/3)";
        var body = NewText("Body", content, s.bodyRect, tex, s.bodyFont, s.bodySize, s.bodyColor, TextAlignmentOptions.TopLeft);
        body.enableAutoSizing = true; body.fontSizeMin = s.bodySize * 0.65f; body.fontSizeMax = s.bodySize;
        body.lineSpacing = 6f; body.paragraphSpacing = 14f;
        body.text = "Body text of the tip.";
        var hints = NewText("Controls", content, s.hintsRect, tex, s.bodyFont, s.hintSize, s.hintColor, TextAlignmentOptions.Center);
        hints.enableAutoSizing = true; hints.fontSizeMin = s.hintSize * 0.7f; hints.fontSizeMax = s.hintSize;
        hints.text = "1 / LB  Previous      2 / RB  Next\nE / A  Continue";

        // page dots: one "Dot" child, copied once per page
        var dots = new GameObject("Dots", typeof(RectTransform)).GetComponent<RectTransform>();
        dots.SetParent(panel, false);
        dots.anchorMin = dots.anchorMax = new Vector2(s.dotsCenter.x / tex.x, 1f - s.dotsCenter.y / tex.y);
        dots.sizeDelta = new Vector2(300f, s.dotSize);
        var row = dots.gameObject.AddComponent<HorizontalLayoutGroup>();
        row.spacing = Mathf.Max(0f, s.dotSpacing - s.dotSize);
        row.childAlignment = TextAnchor.MiddleCenter;
        row.childControlWidth = row.childControlHeight = false;
        row.childForceExpandWidth = row.childForceExpandHeight = false;
        var dot = NewImage("Dot", dots, dotSprite, s.dotOn);
        dot.rectTransform.sizeDelta = Vector2.one * s.dotSize;

        return root;
    }

    // rect in frame-picture pixels from the top-left: (left, top, right, bottom)
    static void Place(RectTransform rt, Vector4 r, Vector2 tex)
    {
        rt.anchorMin = new Vector2(r.x / tex.x, 1f - r.w / tex.y);
        rt.anchorMax = new Vector2(r.z / tex.x, 1f - r.y / tex.y);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    static TMP_Text NewText(string name, Transform parent, Vector4 rect, Vector2 tex, TMP_FontAsset font, float size, Color color, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size; t.color = color; t.alignment = align;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.richText = true; t.raycastTarget = false; TextFit.Auto(t);
        Place(t.rectTransform, rect, tex);
        return t;
    }

    static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.sprite = sprite; img.color = color; img.raycastTarget = false;
        return img;
    }

    static void Stretch(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; }
}
