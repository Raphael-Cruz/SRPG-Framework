using TMPro;
using UnityEngine;

/// <summary>
/// A floating label in the world that says what can be done there: "PLAN", "REST", "DIARY" - a plate with the name.
/// It is always faintly visible (so the player sees where things are) and lights up while the player can use it.
/// Whoever owns the action (RestBed, SceneDoor, WarRoomSpot) calls SetActive(true / false).
///
/// In play it shows as a screen overlay copy (screenSpace, prefab Resources/UI/Prompts/ScreenPrompt - see
/// ScreenPromptFollow); the world look is the prefab Resources/UI/WarRoom/InteractPrompt (a small world-space Canvas; edit it freely - parts
/// are found by name: Plate, Label, DPad, DPad/Key, DPadGlow). It is the action banner: the button icon (DPad), the
/// leather strip (Plate) and the action name (Label). DPadGlow lights up and pulses while the action can be used.
///
/// Button: which button does it - Action (A / Cross), Up or Down on the D-pad. The icon follows the device the
/// player is using (InputGlyphs): Xbox, PlayStation, or the keyboard (a blank badge with the key's letter in Key).
/// On the keyboard every prompt is E (W / S walk). Owners read Pressed (or PressedFor(prompt) when it may be null).
/// </summary>
public class InteractPrompt : MonoBehaviour
{
    public enum Button { Action, Up, Down }

    [Tooltip("Which button does it: the action button (A / Cross), or Up / Down on the D-pad. Keyboard: always E.")]
    public Button button = Button.Action;
    [Tooltip("What the label says (English / Portuguese).")]
    public LocalizedText label = new LocalizedText("USE", "USAR");
    [Tooltip("Opacity while the player is NOT close enough to use it (0 = hidden).")]
    [Range(0f, 1f)] public float idleAlpha = 0.45f;
    [Tooltip("Seconds to light up / dim.")]
    public float fadeTime = 0.15f;
    [Tooltip("How much it bobs up and down (m) while lit.")]
    public float bobHeight = 0.04f;
    public float bobSpeed = 2.4f;
    [Tooltip("The plate's art while usable / while not (codex button_active / button_desactived). Empty = leave the plate as it is. " +
             "If the Plate's own Image shows any other picture, that picture is kept and these are not used.")]
    public Sprite plateActive, plateIdle;
    [Tooltip("The D-pad glow (child named DPadGlow): its opacity while usable, and how much it breathes.")]
    [Range(0f, 1f)] public float glowAlpha = 0.85f;
    [Range(0f, 1f)] public float glowPulse = 0.25f;
    public float glowPulseSpeed = 2.2f;
    [Header("Button icons (Resources/UI/Glyphs)")]
    public Sprite xboxAction, psAction, padUp, padDown;
    [Tooltip("Keyboard: the blank badge; the key's letter goes in the DPad/Key text.")]
    public Sprite keyBadge;
    public string keyboardKey = "E";
    [Header("Screen copy")]
    [Tooltip("Show the prompt as a screen overlay over this spot (prefab Resources/UI/Prompts/ScreenPrompt): same size at " +
             "any distance, never cut by walls. Off = the old world-space canvas of this object.")]
    public bool screenSpace = true;

    CanvasGroup _group;
    Transform _parts;                // where the parts are: this object, or its screen copy
    ScreenPromptFollow _screen;
    TMP_Text _label;
    UnityEngine.UI.Image _plate, _glow, _icon;
    TMP_Text _key;
    float _glowLevel;
    bool _ownArt;
    bool _active, _hidden;
    float _alpha = -1f, _baseY;

    void Awake()
    {
        _parts = transform;
        Sprite handPlate = null;
        var worldPlate = Find("Plate")?.GetComponent<UnityEngine.UI.Image>();
        if (worldPlate != null && worldPlate.sprite != null && worldPlate.sprite != plateIdle && worldPlate.sprite != plateActive) handPlate = worldPlate.sprite;
        if (screenSpace && Application.isPlaying) MakeScreenCopy();
        _group = _screen != null ? _screen.GetComponent<CanvasGroup>() : GetComponentInChildren<CanvasGroup>(true);
        if (_screen != null && handPlate != null) { var sp = Find("Plate")?.GetComponent<UnityEngine.UI.Image>(); if (sp != null) sp.sprite = handPlate; }
        _label = Find("Label")?.GetComponent<TMP_Text>();
        _plate = Find("Plate")?.GetComponent<UnityEngine.UI.Image>();
        _glow = Find("DPadGlow")?.GetComponent<UnityEngine.UI.Image>();
        _icon = Find("DPad")?.GetComponent<UnityEngine.UI.Image>();
        _key = Find("DPad/Key")?.GetComponent<TMP_Text>();
        // a plate whose picture was changed by hand (in the prefab or the scene) keeps it: only the default art lights up
        _ownArt = _plate != null && _plate.sprite != null && _plate.sprite != plateIdle && _plate.sprite != plateActive;
        _baseY = transform.localPosition.y;
        Refresh();
    }

    Transform Find(string path)
    {
        Transform t = _parts.Find(path);
        if (t != null) return t;
        foreach (Transform c in _parts) { t = c.Find(path); if (t != null) return t; }   // under the Canvas / Prompt child
        return null;
    }

    // the screen overlay copy; the world canvas is switched off (kept, so turning screenSpace off brings it back)
    void MakeScreenCopy()
    {
        var prefab = Resources.Load<ScreenPromptFollow>("UI/Prompts/ScreenPrompt");
        if (prefab == null) return;
        _screen = Instantiate(prefab);
        _screen.name = "ScreenPrompt (" + name + ")";
        _screen.target = transform;
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(_screen.gameObject, gameObject.scene);
        foreach (Canvas c in GetComponentsInChildren<Canvas>(true)) c.enabled = false;
        _parts = _screen.transform;
    }

    void OnDestroy() { if (_screen != null) Destroy(_screen.gameObject); }

    void OnEnable() { LocalizationManager.OnLanguageChanged += OnLanguage; InputGlyphs.Changed += RefreshIcon; Refresh(); }
    void OnDisable() { LocalizationManager.OnLanguageChanged -= OnLanguage; InputGlyphs.Changed -= RefreshIcon; }
    void OnLanguage(GameLanguage _) => Refresh();

    void Refresh()
    {
        if (_label != null) _label.text = label.Current;
        RefreshIcon();
    }

    /// <summary>The icon of this prompt's button on the device in use.</summary>
    void RefreshIcon()
    {
        if (_icon == null) return;
        bool pad = InputGlyphs.UsingPad;
        Sprite s = !pad ? keyBadge
                 : button == Button.Up ? padUp
                 : button == Button.Down ? padDown
                 : InputGlyphs.PadKind == InputGlyphs.Pad.PlayStation ? psAction : xboxAction;
        if (s != null) _icon.sprite = s;
        if (_key != null) { _key.gameObject.SetActive(!pad); _key.text = keyboardKey; }
    }

    /// <summary>This prompt's button was pressed this frame.</summary>
    public bool Pressed
    {
        get
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            var g = UnityEngine.InputSystem.Gamepad.current;
            switch (button)
            {
                case Button.Up:   return (kb != null && kb.eKey.wasPressedThisFrame) || (g != null && g.dpad.up.wasPressedThisFrame);
                case Button.Down: return (kb != null && kb.eKey.wasPressedThisFrame) || (g != null && g.dpad.down.wasPressedThisFrame);
                default:          return GameInput.InteractDown;
            }
        }
    }

    /// <summary>The prompt's button, or the action button when there is no prompt.</summary>
    public static bool PressedFor(InteractPrompt p) => p != null ? p.Pressed : GameInput.InteractDown;

    /// <summary>Lit (the player can use it now) or dim.</summary>
    public void SetActive(bool on) { _active = on; }

    /// <summary>Hidden completely (e.g. while a window is open or during a dialogue).</summary>
    public void SetHidden(bool hidden) { _hidden = hidden; }

    void LateUpdate()
    {
        float target = _hidden ? 0f : (_active ? 1f : idleAlpha);
        if (_alpha < 0f) _alpha = target;
        _alpha = Mathf.MoveTowards(_alpha, target, fadeTime > 0f ? Time.unscaledDeltaTime / fadeTime : 1f);
        if (_group != null) _group.alpha = _alpha;
        if (_screen != null) _screen.lit = _active && !_hidden;
        Sprite plate = _active ? plateActive : plateIdle;
        if (!_ownArt && _plate != null && plate != null && _plate.sprite != plate) _plate.sprite = plate;
        if (_glow != null)
        {
            _glowLevel = Mathf.MoveTowards(_glowLevel, _active && !_hidden ? 1f : 0f, fadeTime > 0f ? Time.unscaledDeltaTime / (fadeTime * 2f) : 1f);
            float breathe = 1f - glowPulse * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * glowPulseSpeed));
            Color c = _glow.color; c.a = glowAlpha * _glowLevel * breathe; _glow.color = c;
        }

        Vector3 p = transform.localPosition;
        p.y = _baseY + (_active ? Mathf.Sin(Time.time * bobSpeed) * bobHeight : 0f);
        transform.localPosition = p;

        Camera cam = Camera.main;
        if (cam != null) transform.rotation = cam.transform.rotation;   // flat to the screen, never skewed
    }
}
