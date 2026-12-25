using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The small journal in the bottom right corner of the screen, with the button that opens it (J / the controller's
/// Select): there only while the player is Gunnar in Jernborough and walks freely. It pulses gently.
/// The look is the prefab Resources/UI/Investigation/JournalShortcut (SRPG/Journal/5. Build Shortcut). Parts by name:
/// Root (what pulses), Root/Glow, Root/Button (the button's picture), Root/Button/Key (the letter on a keyboard), Root/Label.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class JournalShortcutUI : MonoBehaviour
{
    [Header("The button's picture")]
    public Sprite keyboard;
    public Sprite xbox, playStation;
    [Header("Pulse")]
    [Tooltip("Seconds of one pulse.")] public float period = 2.4f;
    [Tooltip("How much it grows (0.05 = 5%).")] public float grow = 0.05f;
    [Range(0f, 1f)] public float glowMin = 0.15f, glowMax = 0.7f;
    [Tooltip("Seconds to fade in / out.")] public float fade = 0.3f;
    public LocalizedText label = new LocalizedText("JOURNAL", "DIÁRIO");

    CanvasGroup _group;
    Transform _root;
    Image _glow, _button;
    TMP_Text _key, _label;

    void Awake()
    {
        _group = GetComponent<CanvasGroup>();
        _group.alpha = 0f; _group.blocksRaycasts = false; _group.interactable = false;
        _root = transform.Find("Root");
        _glow = Part<Image>("Root/Glow"); _button = Part<Image>("Root/Button");
        _key = Part<TMP_Text>("Root/Button/Key"); _label = Part<TMP_Text>("Root/Label");
        Refresh();
    }

    T Part<T>(string path) where T : Component { Transform t = transform.Find(path); return t != null ? t.GetComponent<T>() : null; }

    void OnEnable() { LocalizationManager.OnLanguageChanged += OnLanguage; }
    void OnDisable() { LocalizationManager.OnLanguageChanged -= OnLanguage; }
    void OnLanguage(GameLanguage l) { Refresh(); }

    bool _pad;
    InputGlyphs.Pad _kind;

    void Refresh()
    {
        bool pad = _pad = InputGlyphs.UsingPad;
        _kind = InputGlyphs.PadKind;
        if (_button != null) _button.sprite = !pad ? keyboard : InputGlyphs.PadKind == InputGlyphs.Pad.PlayStation ? playStation : xbox;
        if (_key != null) _key.enabled = !pad;
        if (_label != null) _label.text = label.Current;
    }

    static bool Wanted => InGameMenu.UI.JournalPanelUI.Available && !UIFocus.AnyOpen && !SceneFader.IsCovering && !LoadingScreen.IsShowing
                          && !(DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive);

    void Update()
    {
        _group.alpha = Mathf.MoveTowards(_group.alpha, Wanted ? 1f : 0f, Time.unscaledDeltaTime / Mathf.Max(0.01f, fade));
        if (_group.alpha <= 0f) return;
        // checked here, not by InputGlyphs.Changed: the controller found at start-up does not raise it
        if (_pad != InputGlyphs.UsingPad || _kind != InputGlyphs.PadKind) Refresh();
        float k = 0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * 2f * Mathf.PI / Mathf.Max(0.1f, period));
        if (_root != null) _root.localScale = Vector3.one * (1f + grow * k);
        if (_glow != null) { Color c = _glow.color; c.a = Mathf.Lerp(glowMin, glowMax, k); _glow.color = c; }
    }
}
