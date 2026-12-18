using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Which buttons the texts show: the keyboard's or the controller's, following what the player used LAST (a stick
/// or button on the controller -> controller; a key or the mouse -> keyboard). Starts on the controller when one is
/// plugged in. PlayStation controllers get their own names (Cross, Circle...), the others Xbox's (A, B, X, Y).
///
/// Two ways to use it:
///  - Tokens inside any text (tips, hints): "{CONFIRM} Continue" -> "E Continue" / "A Continue". Resolve(text).
///      {CONFIRM} {BACK} {CANCEL} {MENU} {SKIP} {UP_DOWN} {LEFT_RIGHT} {NAV} {PREV} {NEXT} {PREV_NEXT} {TABS}
///      {INFO} (hold: unit plates) {CAM_TURN} {CAM_TILT} (battle camera)
///  - Bind(label, () => UsingPad ? padText : keysText): the label is filled now and again every time the device
///    or the language changes (while the label exists).
/// The buttons match GameInput.
/// </summary>
public class InputGlyphs : MonoBehaviour
{
    public enum Pad { Xbox, PlayStation }

    /// <summary>True while the texts show the controller's buttons.</summary>
    public static bool UsingPad { get; private set; }
    public static Pad PadKind { get; private set; } = Pad.Xbox;
    /// <summary>The device changed (keyboard &lt;-&gt; controller, or another kind of controller).</summary>
    public static event Action Changed;

    static InputGlyphs _inst;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (_inst != null) return;
        var go = new GameObject("InputGlyphs");
        DontDestroyOnLoad(go);
        _inst = go.AddComponent<InputGlyphs>();
        UsingPad = Gamepad.current != null;
        PadKind = KindOf(Gamepad.current);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _inst = null; Changed = null; _binds.Clear(); UsingPad = false; PadKind = Pad.Xbox; }

    static Pad KindOf(Gamepad g)
    {
        if (g == null) return Pad.Xbox;
        string id = (g.GetType().Name + " " + g.description.manufacturer + " " + g.description.product).ToLowerInvariant();
        return g is UnityEngine.InputSystem.DualShock.DualShockGamepad || id.Contains("sony") || id.Contains("dualsense") || id.Contains("dualshock")
            ? Pad.PlayStation : Pad.Xbox;
    }

    void OnEnable() { LocalizationManager.OnLanguageChanged += OnLanguage; }
    void OnDisable() { LocalizationManager.OnLanguageChanged -= OnLanguage; }
    void OnLanguage(GameLanguage _) => RefreshBinds();

    void Update()
    {
        bool pad = UsingPad;
        Gamepad g = Gamepad.current;
        if (g != null && PadActive(g)) pad = true;
        else if (KeyboardOrMouseActive()) pad = false;
        else if (g == null && pad) pad = false;                 // the controller was unplugged
        Pad kind = g != null ? KindOf(g) : PadKind;
        if (pad == UsingPad && kind == PadKind) return;
        UsingPad = pad; PadKind = kind;
        Changed?.Invoke();
        RefreshBinds();
    }

    // a real press / push on the controller (sticks past a dead zone: a drifting stick does not count)
    static bool PadActive(Gamepad g)
    {
        if (g.leftStick.ReadValue().sqrMagnitude > 0.25f || g.rightStick.ReadValue().sqrMagnitude > 0.25f) return true;
        if (g.leftTrigger.ReadValue() > 0.4f || g.rightTrigger.ReadValue() > 0.4f) return true;
        foreach (var c in g.allControls)
            if (c is UnityEngine.InputSystem.Controls.ButtonControl b && !b.synthetic && b != g.leftTrigger && b != g.rightTrigger && b.wasPressedThisFrame) return true;
        return false;
    }

    static bool KeyboardOrMouseActive()
    {
        if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) return true;
        Mouse m = Mouse.current;
        if (m == null) return false;
        return m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame || m.delta.ReadValue().sqrMagnitude > 16f;
    }

    // ------------------------------------------------------------------ names of the buttons

    /// <summary>The name of a button of the game (CONFIRM, BACK...) on the device in use.</summary>
    public static string Name(string token)
    {
        bool ps = PadKind == Pad.PlayStation;
        switch (token)
        {
            case "CONFIRM": return UsingPad ? (ps ? Cross : "A") : "E";
            case "BACK": return UsingPad ? (ps ? Circle : "B") : "Q";
            case "CANCEL": return UsingPad ? (ps ? Circle : "B") : "Esc";
            case "MENU": return UsingPad ? (ps ? "Options" : "Start") : "Tab";
            case "SKIP": return UsingPad ? (ps ? "Options" : "Start") : "Esc";
            case "UP_DOWN": return UsingPad ? "D-Pad" : "W/S";
            case "LEFT_RIGHT": return UsingPad ? "D-Pad" : "A/D";
            case "NAV": return UsingPad ? "D-Pad" : "WASD";
            case "PREV": return UsingPad ? (ps ? "L1" : "LB") : "1";
            case "NEXT": return UsingPad ? (ps ? "R1" : "RB") : "2";
            case "PREV_NEXT": return UsingPad ? (ps ? "L1/R1" : "LB/RB") : "Z/C";
            case "TABS": return UsingPad ? (ps ? "L2/R2" : "LT/RT") : "1-5";
            case "INFO": return UsingPad ? (ps ? "L2" : "LT") : "Shift";                     // hold: unit plates (GameInput.InfoHeld)
            case "CAM_TURN": return UsingPad ? (Pt ? "analógico direito para os lados" : "right stick left/right") : (Pt ? "setas esquerda/direita" : "Left/Right arrows");
            case "CAM_TILT": return UsingPad ? (Pt ? "analógico direito para cima/baixo" : "right stick up/down") : (Pt ? "setas cima/baixo" : "Up/Down arrows");
            default: return null;
        }
    }

    // PlayStation buttons by their names in the player's language
    static bool Pt => LocalizationManager.CurrentLanguage == GameLanguage.Portuguese;
    static string Cross => Pt ? "X" : "Cross";
    static string Circle => Pt ? "Bola" : "Circle";
    static string Square => Pt ? "Quadrado" : "Square";
    static string Triangle => Pt ? "Triângulo" : "Triangle";

    static readonly Regex XboxButton = new Regex(@"\[[ABXY]\]|LB/RB|LT/RT|\[LB\]|\[RB\]");
    static readonly Regex Token = new Regex(@"\{([A-Z_]+)\}");

    /// <summary>The text with its {TOKENS} replaced by the buttons of the device in use (unknown tokens stay).</summary>
    public static string Resolve(string text)
    {
        if (string.IsNullOrEmpty(text) || text.IndexOf('{') < 0) return text;
        return Token.Replace(text, m => Name(m.Groups[1].Value) ?? m.Value);
    }

    /// <summary>Hint lines written for the Xbox pad ([A] [B] [X] [Y] [LB/RB] [LT/RT]): PlayStation names on a PlayStation pad.</summary>
    public static string PadNames(string xboxText)
    {
        if (PadKind != Pad.PlayStation || string.IsNullOrEmpty(xboxText)) return xboxText;
        // one pass, so a name put in (Portuguese "X" for Cross) is never replaced again
        return XboxButton.Replace(xboxText, m =>
        {
            switch (m.Value)
            {
                case "[A]": return "[" + Cross + "]";
                case "[B]": return "[" + Circle + "]";
                case "[X]": return "[" + Square + "]";
                case "[Y]": return "[" + Triangle + "]";
                case "LB/RB": return "L1/R1";
                case "LT/RT": return "L2/R2";
                case "[LB]": return "[L1]";
                case "[RB]": return "[R1]";
                default: return m.Value;
            }
        });
    }

    /// <summary>The keyboard line or the controller line, whichever device is in use.</summary>
    public static string Pick(LocalizedText keys, LocalizedText pad) => UsingPad ? PadNames(pad.Current) : keys.Current;

    // ------------------------------------------------------------------ labels kept up to date

    static readonly List<(TMP_Text label, Func<string> text)> _binds = new List<(TMP_Text, Func<string>)>();

    /// <summary>Fills the label now and every time the device or the language changes (until the label is gone).
    /// Binding the same label again replaces its text.</summary>
    public static void Bind(TMP_Text label, Func<string> text)
    {
        if (label == null || text == null) return;
        _binds.RemoveAll(b => b.label == null || b.label == label);
        _binds.Add((label, text));
        // a hint is one line: the controller's line is longer, so the font shrinks instead of breaking it in two
        label.textWrappingMode = TextWrappingModes.NoWrap;
        if (!label.enableAutoSizing) TextFit.Auto(label);
        label.text = text();
    }

    static void RefreshBinds()
    {
        _binds.RemoveAll(b => b.label == null);
        foreach (var b in _binds) { try { b.label.text = b.text(); } catch (Exception e) { Debug.LogWarning("[InputGlyphs] " + e.Message); } }
    }
}
