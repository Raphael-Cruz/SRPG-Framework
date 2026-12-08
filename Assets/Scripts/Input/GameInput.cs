using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The game's buttons in one place, keyboard and controller alike (Input System: works with Xbox, PlayStation,
/// Switch Pro and generic controllers - "south" is A / Cross, "east" is B / Circle).
///
///   Confirm   E, Enter, Space            | A / Cross
///   Back      Q, Esc, Backspace          | B / Circle
///   Menu      Tab, I                     | Start / Options
///   Skip      Esc                        | Start / Options (cutscenes)
///   Navigate  W A S D, arrows            | D-pad, left stick   (press, then repeat while held)
///   Info      Shift (held)               | LT / L2 (held)       (battle: unit plates with HP bars)
///
/// Every screen should read input through here, so the controller works everywhere the keyboard does.
/// </summary>
public static class GameInput
{
    const float Stick = 0.55f, FirstRepeat = 0.38f, Repeat = 0.11f;

    static Keyboard Kb => Keyboard.current;
    static Gamepad Pad => Gamepad.current;

    public static bool ConfirmDown =>
        (Kb != null && (Kb.eKey.wasPressedThisFrame || Kb.enterKey.wasPressedThisFrame || Kb.numpadEnterKey.wasPressedThisFrame || Kb.spaceKey.wasPressedThisFrame))
        || (Pad != null && Pad.buttonSouth.wasPressedThisFrame);

    /// <summary>Confirm without Space (for places where Space has another use).</summary>
    public static bool InteractDown =>
        (Kb != null && Kb.eKey.wasPressedThisFrame) || (Pad != null && Pad.buttonSouth.wasPressedThisFrame);

    public static bool BackDown =>
        (Kb != null && (Kb.qKey.wasPressedThisFrame || Kb.escapeKey.wasPressedThisFrame || Kb.backspaceKey.wasPressedThisFrame))
        || (Pad != null && Pad.buttonEast.wasPressedThisFrame);

    // a press is used by ONE screen: the first one that takes it (so Back that closes the Settings is not seen
    // again, in the same frame, by the menu underneath)
    static int _backTaken = -1, _confirmTaken = -1;

    /// <summary>Back this frame, if no other screen has already taken it.</summary>
    public static bool TakeBack()
    {
        if (_backTaken == Time.frameCount || !BackDown) return false;
        _backTaken = Time.frameCount; return true;
    }

    /// <summary>Confirm this frame, if no other screen has already taken it.</summary>
    public static bool TakeConfirm()
    {
        if (_confirmTaken == Time.frameCount || !ConfirmDown) return false;
        _confirmTaken = Time.frameCount; return true;
    }

    /// <summary>Held: Shift (either) or the left trigger (LT / L2). In battle: shows the unit plates (HP bars).</summary>
    public static bool InfoHeld =>
        (Kb != null && (Kb.leftShiftKey.isPressed || Kb.rightShiftKey.isPressed)) || (Pad != null && Pad.leftTrigger.ReadValue() > 0.4f);

    public static bool MenuDown =>
        (Kb != null && (Kb.tabKey.wasPressedThisFrame || Kb.iKey.wasPressedThisFrame)) || (Pad != null && Pad.startButton.wasPressedThisFrame);

    public static bool SkipDown =>
        (Kb != null && Kb.escapeKey.wasPressedThisFrame) || (Pad != null && Pad.startButton.wasPressedThisFrame);

    /// <summary>Any keyboard key or controller button this frame (for "press any button").</summary>
    public static bool AnyDown
    {
        get
        {
            if (Kb != null && Kb.anyKey.wasPressedThisFrame && !Kb.escapeKey.wasPressedThisFrame) return true;
            if (Pad == null) return false;
            foreach (var c in Pad.allControls)
                if (c is UnityEngine.InputSystem.Controls.ButtonControl b && b.wasPressedThisFrame && !b.synthetic) return true;
            return false;
        }
    }

    /// <summary>Held direction right now: x -1 left / +1 right, y +1 up / -1 down (one axis at a time).</summary>
    public static Vector2Int HeldDirection
    {
        get
        {
            int x = 0, y = 0;
            if (Kb != null)
            {
                if (Kb.aKey.isPressed || Kb.leftArrowKey.isPressed) x -= 1;
                if (Kb.dKey.isPressed || Kb.rightArrowKey.isPressed) x += 1;
                if (Kb.wKey.isPressed || Kb.upArrowKey.isPressed) y += 1;
                if (Kb.sKey.isPressed || Kb.downArrowKey.isPressed) y -= 1;
            }
            if (Pad != null)
            {
                Vector2 s = Pad.leftStick.ReadValue();
                if (Pad.dpad.left.isPressed || s.x < -Stick) x -= 1;
                if (Pad.dpad.right.isPressed || s.x > Stick) x += 1;
                if (Pad.dpad.up.isPressed || s.y > Stick) y += 1;
                if (Pad.dpad.down.isPressed || s.y < -Stick) y -= 1;
            }
            x = Mathf.Clamp(x, -1, 1); y = Mathf.Clamp(y, -1, 1);
            if (x != 0 && y != 0) { if (Mathf.Abs(StickRaw.x) > Mathf.Abs(StickRaw.y)) y = 0; else x = 0; }
            return new Vector2Int(x, y);
        }
    }

    static Vector2 StickRaw => Pad != null ? Pad.leftStick.ReadValue() : Vector2.zero;

    // one shared repeat state, computed once per frame, so every reader in a frame gets the same answer
    static int _frame = -1;
    static Vector2Int _held, _step;
    static float _next;

    /// <summary>Navigation step this frame: once on press, then repeating while held. Zero when nothing.</summary>
    public static Vector2Int NavStep
    {
        get
        {
            if (_frame == Time.frameCount) return _step;
            _frame = Time.frameCount;
            var now = HeldDirection;
            _step = Vector2Int.zero;
            if (now == Vector2Int.zero) { _held = now; return _step; }
            bool fresh = now != _held;
            _held = now;
            if (!fresh && Time.unscaledTime < _next) return _step;
            _next = Time.unscaledTime + (fresh ? FirstRepeat : Repeat);
            _step = now;
            return _step;
        }
    }

    /// <summary>Vertical menu step: -1 = up the list, +1 = down the list, 0 = none.</summary>
    public static int MenuVertical => -NavStep.y;

    /// <summary>Horizontal step: -1 left, +1 right.</summary>
    public static int MenuHorizontal => NavStep.x;
}
