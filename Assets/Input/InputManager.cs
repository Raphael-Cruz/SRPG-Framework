using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class InputManager : MonoBehaviour
{
    public static InputManager Instance { get; private set; }

    private PlayerInputActions inputActions;

    public Vector2 MousePosition =>
        inputActions.Player.Point.ReadValue<Vector2>();

    // Exploration-mode movement/look, driven by the New Input System.
    // BasicBehaviour, MoveBehaviour and ThirdPersonOrbitCamBasic read
    // these instead of the legacy UnityEngine.Input axis calls.
    /// <summary>Trailer / testing tool: when set, the exploration movement reads this instead of the keys (null in the game).</summary>
    public static Vector2? TrailerMove;

    public Vector2 MoveInput
    {
        get
        {
            if (TrailerMove.HasValue) return TrailerMove.Value;
            // keyboard from the action; the controller's left stick (or D-pad) when it is the one being used
            Vector2 v = inputActions.Player.Move.ReadValue<Vector2>();
            Gamepad pad = Gamepad.current;
            if (pad != null)
            {
                Vector2 s = pad.leftStick.ReadValue();
                if (s.sqrMagnitude < 0.02f) s = pad.dpad.ReadValue();
                if (s.sqrMagnitude > v.sqrMagnitude) v = Vector2.ClampMagnitude(s, 1f);
            }
            return v;
        }
    }

    public Vector2 LookInput =>
        inputActions.Player.Look.ReadValue<Vector2>();

    public bool JumpPressedThisFrame =>
        inputActions.Player.Jump.WasPressedThisFrame() ||
        (Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame);   // Y / Triangle

    // ------------------------------------------------------------------
    // Battle input scheme
    //   Arrow keys / right stick : camera only
    //   W A S D / D-pad / left stick : grid cursor and menus only
    // ------------------------------------------------------------------
    private const float StickThreshold = 0.6f;
    private const float FirstRepeatDelay = 0.35f;
    private const float RepeatInterval = 0.12f;

    private bool yawStickLatched;
    private Vector2Int heldCursorDir;
    private float nextCursorRepeat;

    // Left/right camera rotation request: -1 = left, +1 = right, 0 = none. One step per key press
    // (or per flick of the right stick). Call it once per frame, from the camera only.
    public int ConsumeCameraYawStep()
    {
        if (GameplayBlocked) return 0;

        Keyboard kb = Keyboard.current;
        Gamepad pad = Gamepad.current;
        int step = 0;

        if (kb != null)
        {
            if (kb.leftArrowKey.wasPressedThisFrame) step = -1;
            else if (kb.rightArrowKey.wasPressedThisFrame) step = 1;
        }

        if (pad != null)
        {
            float x = pad.rightStick.x.ReadValue();
            if (Mathf.Abs(x) < StickThreshold) yawStickLatched = false;
            else if (!yawStickLatched)
            {
                yawStickLatched = true;
                if (step == 0) step = x < 0f ? -1 : 1;
            }
        }

        return step;
    }

    // Camera pitch while held: +1 = up arrow / stick up (camera goes lower), -1 = down (camera goes top-down).
    public float CameraPitchAxis
    {
        get
        {
            if (GameplayBlocked) return 0f;

            float v = 0f;
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.upArrowKey.isPressed) v += 1f;
                if (kb.downArrowKey.isPressed) v -= 1f;
            }

            Gamepad pad = Gamepad.current;
            if (pad != null && Mathf.Abs(pad.rightStick.y.ReadValue()) > 0.2f)
                v += pad.rightStick.y.ReadValue();

            return Mathf.Clamp(v, -1f, 1f);
        }
    }

    // Grid cursor / menu step from W A S D, D-pad or left stick: x = -1 left, +1 right, y = +1 up, -1 down.
    // Returns true once on press, then repeats while held. One axis at a time. Call once per frame.
    public bool TryGetCursorStep(out Vector2Int dir)
    {
        dir = Vector2Int.zero;
        if (GameplayBlocked) { heldCursorDir = Vector2Int.zero; return false; }

        Keyboard kb = Keyboard.current;
        Gamepad pad = Gamepad.current;

        int x = 0, y = 0;
        if (kb != null)
        {
            if (kb.aKey.isPressed) x -= 1;
            if (kb.dKey.isPressed) x += 1;
            if (kb.wKey.isPressed) y += 1;
            if (kb.sKey.isPressed) y -= 1;
        }

        if (pad != null)
        {
            Vector2 stick = pad.leftStick.ReadValue();
            if (pad.dpad.left.isPressed || stick.x < -StickThreshold) x -= 1;
            if (pad.dpad.right.isPressed || stick.x > StickThreshold) x += 1;
            if (pad.dpad.up.isPressed || stick.y > StickThreshold) y += 1;
            if (pad.dpad.down.isPressed || stick.y < -StickThreshold) y -= 1;
        }

        x = Mathf.Clamp(x, -1, 1);
        y = Mathf.Clamp(y, -1, 1);
        if (x != 0 && y != 0) y = 0; // one axis at a time

        Vector2Int now = new Vector2Int(x, y);
        if (now == Vector2Int.zero) { heldCursorDir = Vector2Int.zero; return false; }

        bool fresh = now != heldCursorDir;
        heldCursorDir = now;

        if (!fresh && Time.unscaledTime < nextCursorRepeat) return false;

        nextCursorRepeat = Time.unscaledTime + (fresh ? FirstRepeatDelay : RepeatInterval);
        dir = now;
        return true;
    }

    public event Action LeftClick;

    // While true (cutscene, dialogue, phase banner) clicks and confirm/cancel
    // are swallowed so the player can't act behind the scenes.
    public bool GameplayBlocked { get; set; }

    // Confirm/Cancel for gameplay flows that sit outside the UI button
    // menu (e.g. confirming a movement preview, cancelling mid-action).
    // Polled directly against Keyboard/Gamepad rather than added to the
    // generated PlayerInputActions asset, so this works without editing
    // that asset - swap for a proper rebindable "Confirm"/"Cancel" action
    // later if needed.
    public event Action ConfirmPressed;
    public event Action CancelPressed;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        inputActions = new PlayerInputActions();
    }

    private void OnEnable()
    {
        if (inputActions != null)
        {
            inputActions.Enable();
            inputActions.Player.Click.performed += OnLeftClick;
        }
    }

    private void OnDisable()
    {
        if (inputActions != null)
        {
            inputActions.Player.Click.performed -= OnLeftClick;
            inputActions.Disable();
        }
    }

    private void Update()
    {
        if (GameplayBlocked)
            return;

        if (WasConfirmPressedThisFrame())
        {
            ConfirmPressed?.Invoke();
        }

        if (WasCancelPressedThisFrame())
        {
            CancelPressed?.Invoke();
        }
    }

    private bool WasConfirmPressedThisFrame()
    {
        bool keyboard = Keyboard.current != null &&
            (Keyboard.current.enterKey.wasPressedThisFrame ||
             Keyboard.current.numpadEnterKey.wasPressedThisFrame ||
             Keyboard.current.eKey.wasPressedThisFrame);

        bool gamepad = Gamepad.current != null &&
            Gamepad.current.buttonSouth.wasPressedThisFrame;

        return keyboard || gamepad;
    }

    private bool WasCancelPressedThisFrame()
    {
        bool keyboard = Keyboard.current != null &&
            (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.qKey.wasPressedThisFrame);

        bool gamepad = Gamepad.current != null &&
            Gamepad.current.buttonEast.wasPressedThisFrame;

        return keyboard || gamepad;
    }

    private void OnLeftClick(InputAction.CallbackContext context)
    {
        if (GameplayBlocked)
            return;

        LeftClick?.Invoke();
    }
}