using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A yes / no question in the middle of the screen (e.g. "Rest until tomorrow?"). ConfirmPopupUI.Ask(question,
/// answer). Keyboard / controller: left-right to choose, confirm, back = no. The mouse can click the buttons.
/// The look is the prefab Resources/UI/Common/ConfirmPopup (made by BuildHierarchy; edit it freely - parts are
/// found by name: Panel, Panel/Question, Panel/Yes(/Label), Panel/No(/Label)).
/// </summary>
public class ConfirmPopupUI : MonoBehaviour
{
    public float fadeSeconds = 0.15f;
    public Color selectedColor = new Color(0.86f, 0.70f, 0.38f, 0.35f);
    public Color idleColor = new Color(1f, 1f, 1f, 0.06f);
    [Tooltip("The buttons' art (codex button_active / button_desactived). Empty = the plain tinted boxes above.")]
    public Sprite selectedSprite, idleSprite;
    public Color labelSelected = new Color(1f, 0.92f, 0.70f, 1f);
    public Color labelIdle = new Color(0.70f, 0.64f, 0.54f, 1f);

    static ConfirmPopupUI _inst;
    static readonly LocalizedText DefYes = new LocalizedText("Yes", "Sim");
    static readonly LocalizedText DefNo = new LocalizedText("No", "Não");

    CanvasGroup _group;
    TMP_Text _question, _yesLabel, _noLabel;
    Image _yesBg, _noBg;
    Action<bool> _answer;
    int _selected;          // 0 = yes, 1 = no
    int _openFrame;
    bool _open;

    public static bool IsOpen => _inst != null && _inst._open;

    public static void Ask(string question, Action<bool> answer, string yes = null, string no = null)
    {
        if (_inst == null)
        {
            var prefab = Resources.Load<GameObject>("UI/Common/ConfirmPopup");
            GameObject go = prefab != null ? Instantiate(prefab) : new GameObject("ConfirmPopup", typeof(RectTransform), typeof(ConfirmPopupUI));
            go.name = "ConfirmPopup";
            DontDestroyOnLoad(go);
            _inst = go.GetComponent<ConfirmPopupUI>();
            if (prefab == null) _inst.BuildHierarchy(null);
            _inst.Bind();
        }
        _inst.Open(question, answer, yes, no);
    }

    static readonly LocalizedText DefOk = new LocalizedText("OK", "OK");

    /// <summary>Changes the open question's text (e.g. a countdown "... 9 s").</summary>
    public static void SetText(string question) { if (IsOpen && _inst._question != null) _inst._question.text = question; }

    /// <summary>Closes the open question as if the player chose yes / no (e.g. a time limit ran out).</summary>
    public static void Dismiss(bool yes) { if (IsOpen) _inst.Choose(yes); }

    /// <summary>A message with a single OK button (e.g. "Quest not available yet"). 'done' runs when it closes.</summary>
    public static void Tell(string message, Action done = null, string ok = null)
    {
        Ask(message, _ => done?.Invoke(), string.IsNullOrEmpty(ok) ? DefOk.Current : ok, null);
        _inst.SetSingle(true);
    }

    bool _single;
    Vector2 _yesPos; bool _hasYesPos;

    // one button: No hidden and Yes centred under the text (put back for the next question)
    void SetSingle(bool on)
    {
        _single = on;
        var y = _yesBg != null ? _yesBg.rectTransform : null;
        if (y != null && !_hasYesPos) { _yesPos = y.anchoredPosition; _hasYesPos = true; }
        if (_noBg != null) _noBg.gameObject.SetActive(!on);
        else if (_noLabel != null) _noLabel.gameObject.SetActive(!on);
        if (y != null && _noBg != null)
        {
            var n = _noBg.rectTransform;
            y.anchoredPosition = on ? new Vector2((_yesPos.x + n.anchoredPosition.x) * 0.5f, _yesPos.y) : _yesPos;
        }
        _selected = 0; Paint();
    }

    void Bind()
    {
        _group = GetComponent<CanvasGroup>();
        _question = transform.Find("Panel/Question")?.GetComponent<TMP_Text>();
        Transform y = transform.Find("Panel/Yes"), n = transform.Find("Panel/No");
        if (y != null) { _yesBg = y.GetComponent<Image>(); _yesLabel = y.Find("Label")?.GetComponent<TMP_Text>(); y.GetComponent<Button>()?.onClick.AddListener(() => Choose(true)); }
        if (n != null) { _noBg = n.GetComponent<Image>(); _noLabel = n.Find("Label")?.GetComponent<TMP_Text>(); n.GetComponent<Button>()?.onClick.AddListener(() => Choose(false)); }
        if (_group != null) { _group.alpha = 0f; _group.blocksRaycasts = false; _group.interactable = false; }
        // a button whose picture was changed by hand in the prefab keeps it (then only the label shows the choice)
        _ownArt = Own(_yesBg) || Own(_noBg);
    }

    bool _ownArt;
    bool Own(Image bg) => bg != null && bg.sprite != null && bg.sprite != selectedSprite && bg.sprite != idleSprite;

    void Open(string question, Action<bool> answer, string yes, string no)
    {
        if (_open) Choose(false);
        if (_single) SetSingle(false);
        _answer = answer;
        if (_question != null) _question.text = question;
        if (_yesLabel != null) _yesLabel.text = string.IsNullOrEmpty(yes) ? DefYes.Current : yes;
        if (_noLabel != null) _noLabel.text = string.IsNullOrEmpty(no) ? DefNo.Current : no;
        _selected = 0; Paint();
        _open = true; _openFrame = Time.frameCount;
        UIFocus.Push(this);
        if (_group != null) { _group.blocksRaycasts = true; _group.interactable = true; }
        StopAllCoroutines(); StartCoroutine(Fade(1f));
        UiSounds.Confirm();
    }

    void Update()
    {
        if (!_open || Time.frameCount == _openFrame) return;   // the press that opened it is not an answer
        int h = GameInput.MenuHorizontal, v = GameInput.MenuVertical;     // side by side or one above the other
        int dir = h != 0 ? h : v;
        if (dir != 0 && !_single) { int to = dir < 0 ? 0 : 1; if (to != _selected) { _selected = to; Paint(); UiSounds.UpDown(); } }
        if (GameInput.TakeBack()) { Choose(_single); return; }
        if (GameInput.TakeConfirm()) Choose(_selected == 0);
    }

    void Paint()
    {
        PaintButton(_yesBg, _yesLabel, _selected == 0);
        PaintButton(_noBg, _noLabel, _selected == 1);
    }

    void PaintButton(Image bg, TMP_Text label, bool on)
    {
        bool art = selectedSprite != null && idleSprite != null;
        if (bg != null && _ownArt) { bg.color = on ? Color.white : new Color(0.65f, 0.65f, 0.65f, 1f); art = true; }
        else if (bg != null)
        {
            if (art) { bg.sprite = on ? selectedSprite : idleSprite; bg.color = Color.white; }
            else bg.color = on ? selectedColor : idleColor;
        }
        if (label != null && art) label.color = on ? labelSelected : labelIdle;
        // the gold glow of the choice window is switched off for now (it did not look good); turn ShowGlow on to bring it back
        var glow = bg != null ? bg.transform.Find("Glow") : null;
        bool lit = on && ShowGlow;
        if (glow != null && glow.gameObject.activeSelf != lit) glow.gameObject.SetActive(lit);
    }

    const bool ShowGlow = false;

    void Choose(bool yes)
    {
        if (!_open) return;
        _open = false;
        UIFocus.Pop(this);
        if (_group != null) { _group.blocksRaycasts = false; _group.interactable = false; }
        StopAllCoroutines(); StartCoroutine(Fade(0f));
        if (yes) UiSounds.Confirm(); else UiSounds.Cancel();
        Action<bool> a = _answer; _answer = null;
        a?.Invoke(yes);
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

    public void BuildHierarchy(TMP_FontAsset font)
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 30800;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        var group = gameObject.AddComponent<CanvasGroup>(); group.alpha = 0f;

        var root = (RectTransform)transform; root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.offsetMin = root.offsetMax = Vector2.zero;
        var dim = Rect("Dim", root); dim.anchorMin = Vector2.zero; dim.anchorMax = Vector2.one; dim.offsetMin = dim.offsetMax = Vector2.zero;
        dim.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);

        var panel = Rect("Panel", root);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f); panel.sizeDelta = new Vector2(680f, 230f);
        panel.gameObject.AddComponent<Image>().color = new Color(0.05f, 0.04f, 0.04f, 0.92f);
        Line(panel, "TopLine", 1f); Line(panel, "BottomLine", 0f);

        var q = Text("Question", panel, font, 36f, TextColor, FontStyles.Normal);
        q.rectTransform.anchorMin = new Vector2(0.05f, 0.5f); q.rectTransform.anchorMax = new Vector2(0.95f, 0.9f);
        Button("Yes", panel, font, new Vector2(0.14f, 0.12f), new Vector2(0.47f, 0.4f));
        Button("No", panel, font, new Vector2(0.53f, 0.12f), new Vector2(0.86f, 0.4f));
    }

    static void Button(string name, RectTransform parent, TMP_FontAsset font, Vector2 min, Vector2 max)
    {
        var r = Rect(name, parent); r.anchorMin = min; r.anchorMax = max; r.offsetMin = r.offsetMax = Vector2.zero;
        var img = r.gameObject.AddComponent<Image>(); img.color = new Color(1f, 1f, 1f, 0.06f);
        var b = r.gameObject.AddComponent<Button>(); b.targetGraphic = img; b.transition = Selectable.Transition.None;
        var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
        var t = Text("Label", r, font, 30f, Gold, FontStyles.Bold);
        t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one; t.characterSpacing = 4f;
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
        t.textWrappingMode = TextWrappingModes.Normal; t.raycastTarget = false;
        t.enableAutoSizing = true; t.fontSizeMax = size; t.fontSizeMin = size * 0.5f;
        t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
        return t;
    }
}
