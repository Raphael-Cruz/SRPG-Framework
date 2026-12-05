using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class MouseSelector : MonoBehaviour
{
    [SerializeField] private Camera mainCamera;
    [SerializeField] private SelectionManager selectionManager;

    // currentTile = the tile that clicks / Enter act on (under the mouse, or the keyboard cursor).
    // cursorTile  = where the keyboard cursor is. Mouse movement never changes it.
    private GridTile currentTile;
    private GridTile cursorTile;
    private GridTile hoveredUnitTile;

    public event Action<GridTile> HoveredTileChanged;

    // The tile the yellow marker (TacticalCursor) is showing: the last tile announced - the marker ignores
    // "nothing" (it stays on the last unit when the mouse goes over empty ground) and, while aiming, tiles that
    // are not a valid target. E / Enter act on THIS tile, so the key always does what the marker shows.
    private GridTile markedTile;

    private void Mark(GridTile tile)
    {
        if (tile != null)
        {
            bool aiming = UnitActionController.Instance != null &&
                          UnitActionController.Instance.State == UnitActionState.SelectingAttackTarget;
            if (!aiming || UnitActionController.Instance.CanAimAt(tile)) markedTile = tile;
        }
        HoveredTileChanged?.Invoke(tile);
    }

    public GridTile CurrentTile => currentTile;

    /// <summary>The tile the yellow marker shows (what E / Enter act on): the cursor's tile in cursor mode.</summary>
    public GridTile MarkedTile => cursorMode ? currentTile : markedTile;

    public static MouseSelector Instance { get; private set; }

    /// <summary>Puts the keyboard cursor (the tile selector) on a tile, e.g. on the nearest enemy when an attack
    /// starts. The camera follows it like any cursor move.</summary>
    public void PlaceCursorOn(GridTile tile)
    {
        if (tile == null) return;
        cursorMode = true;
        SetCursorTile(tile);
    }


    // Keyboard / gamepad cursor: W A S D, D-pad or left stick move it (relative to the camera),
    // Enter / South confirms. Moving the mouse hands control back to the mouse.
    private bool cursorMode;
    private bool wasPreviewingLastFrame;

    private void OnEnable()
    {
        Instance = this;
        if (InputManager.Instance != null)
            InputManager.Instance.ConfirmPressed += HandleCursorConfirm;
    }

    private void OnDisable()
    {
        if (InputManager.Instance != null)
            InputManager.Instance.ConfirmPressed -= HandleCursorConfirm;
    }

    private void Start()
    {
        // InputManager may not exist yet in OnEnable.
        if (InputManager.Instance != null)
        {
            InputManager.Instance.ConfirmPressed -= HandleCursorConfirm;
            InputManager.Instance.ConfirmPressed += HandleCursorConfirm;
        }
    }

    // ------------------------------------------------------------------ the turn's unit: cursor + camera go to it

    private bool turnHooked;

    private void HookTurns()
    {
        if (turnHooked || TurnManager.Instance == null) return;
        TurnManager.Instance.OnUnitTurnStarted += HandleTurnStarted;
        turnHooked = true;
    }

    private void OnDestroy()
    {
        if (turnHooked && TurnManager.Instance != null) TurnManager.Instance.OnUnitTurnStarted -= HandleTurnStarted;
    }

    private Coroutine turnFocus;

    private void HandleTurnStarted(Unit unit)
    {
        if (unit == null) return;
        if (turnFocus != null) StopCoroutine(turnFocus);
        turnFocus = StartCoroutine(TurnFocusRoutine(unit));
    }

    // waits until no dialogue / tip / banner / scenario event is on screen, then: cursor on the unit, camera to it
    private System.Collections.IEnumerator TurnFocusRoutine(Unit unit)
    {
        float guard = 0f;
        while (guard < 60f && ScreenBusy()) { guard += Time.unscaledDeltaTime; yield return null; }
        yield return null;
        turnFocus = null;
        if (unit == null || !unit.IsAlive || unit.CurrentTile == null) yield break;
        if (TurnManager.Instance == null || TurnManager.Instance.CurrentUnit != unit) yield break;

        cursorMode = true;
        cursorTile = unit.CurrentTile;
        currentTile = unit.CurrentTile;
        // the player's unit: hovered like with the cursor (its move / attack range shows);
        // an enemy / ally: the cursor waits on it but its range stays off (it would cover the field while it acts)
        hoveredUnitTile = unit.IsPlayerControlled ? unit.CurrentTile : null;
        Mark(hoveredUnitTile);
        CameraController.Instance?.FocusOnTurnUnit(unit);
    }

    private static bool ScreenBusy()
    {
        if (TurnManager.Instance != null && TurnManager.Instance.IsPaused) return true;
        if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive) return true;
        if (TipsUI.IsOpen || BattleMenuUI.IsOpen) return true;
        if (FindFirstObjectByType<BattleStartBanner>() != null) return true;
        var dir = FindFirstObjectByType<BattleScenarioDirector>();
        return dir != null && dir.IsPlaying;
    }

    private void Update()
    {
        HookTurns();
        bool mouseMoved = Mouse.current != null && Mouse.current.delta.ReadValue().sqrMagnitude > 0.01f;
        if (mouseMoved) cursorMode = false;

        if (!cursorMode)
            DetectTile();

        UpdateCursor();

        if (Mouse.current != null &&
            Mouse.current.leftButton.wasPressedThisFrame)
        {
            cursorMode = false;
            HandleClick();
        }
    }

    private void LateUpdate()
    {
        wasPreviewingLastFrame = IsPreviewingMovement();
    }

    private static bool IsPreviewingMovement()
    {
        return UnitActionController.Instance != null &&
               UnitActionController.Instance.State == UnitActionState.Moving &&
               UnitMovementController.Instance != null &&
               UnitMovementController.Instance.State == MovementState.Previewing;
    }

    // The side action menu and the Skill/Item windows own W A S D while they are open.
    private static bool MenusOwnInput()
    {
        return ActionMenuUI.Instance != null && ActionMenuUI.Instance.IsNavigatingMenus;
    }

    private void UpdateCursor()
    {
        if (InputManager.Instance == null || MenusOwnInput() || BattleMenuUI.IsOpen) return;
        if (UnitActionController.Instance != null && UnitActionController.Instance.State == UnitActionState.SelectingAttackTarget)
        {
            UpdateTargetingCursor();
            return;
        }
        if (TryCycleUnit()) return;
        if (!InputManager.Instance.TryGetCursorStep(out Vector2Int step)) return;
        if (GridManager.Instance == null) return;

        cursorMode = true;

        // Start from the selected unit / the current unit when there is no cursor yet.
        if (cursorTile == null)
        {
            Unit start = selectionManager != null ? selectionManager.SelectedUnit : null;
            if (start == null && TurnManager.Instance != null) start = TurnManager.Instance.CurrentUnit;
            if (start != null && start.CurrentTile != null) SetCursorTile(start.CurrentTile);
            return;
        }

        // W A S D are relative to the camera, snapped to the nearest grid axis.
        Vector3 forward = Vector3.forward, right = Vector3.right;
        if (CameraController.Instance != null)
        {
            forward = CameraController.Instance.PlanarForward;
            right = CameraController.Instance.PlanarRight;
        }

        Vector3 wanted = right * step.x + forward * step.y;
        Vector2Int axis = Mathf.Abs(wanted.x) >= Mathf.Abs(wanted.z)
            ? new Vector2Int(wanted.x >= 0f ? 1 : -1, 0)
            : new Vector2Int(0, wanted.z >= 0f ? 1 : -1);

        GridTile next = GridManager.Instance.GetTile(cursorTile.X + axis.x, cursorTile.Y + axis.y);
        if (next != null) SetCursorTile(next);
    }

    // LB / RB (keyboard 1 / 2): the cursor jumps to the previous / next unit of the player, going round the list.
    // Only while no unit is selected (free cursor), like browsing the party.
    private int cycleIndex = -1;

    private bool TryCycleUnit()
    {
        if (InputManager.Instance.GameplayBlocked) return false;
        var kb = Keyboard.current; var pad = Gamepad.current;
        bool prev = (pad != null && pad.leftShoulder.wasPressedThisFrame) || (kb != null && (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame));
        bool next = (pad != null && pad.rightShoulder.wasPressedThisFrame) || (kb != null && (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame));
        if (!prev && !next) return false;
        if (UnitActionController.Instance != null && !UnitActionController.Instance.IsIdle) return false;
        if (GridManager.Instance == null) return false;

        // the player's living units, in a stable order (left to right, then front to back on the grid)
        var list = new System.Collections.Generic.List<Unit>();
        foreach (var u in FindObjectsByType<Unit>())
            if (u != null && u.IsAlive && u.IsPlayerControlled && u.CurrentTile != null) list.Add(u);
        if (list.Count == 0) return false;
        list.Sort((x, y) => x.CurrentTile.X != y.CurrentTile.X ? x.CurrentTile.X.CompareTo(y.CurrentTile.X) : x.CurrentTile.Y.CompareTo(y.CurrentTile.Y));

        // start from the unit under the cursor, if any
        int at = cursorTile != null && cursorTile.Occupant != null ? list.IndexOf(cursorTile.Occupant) : -1;
        if (at < 0) at = Mathf.Clamp(cycleIndex, -1, list.Count - 1);
        int n = list.Count;
        if (at < 0) cycleIndex = next ? 0 : n - 1;
        else cycleIndex = ((at + (next ? 1 : -1)) % n + n) % n;

        cursorMode = true;
        SetCursorTile(list[cycleIndex].CurrentTile);
        UiSounds.UpDown();
        return true;
    }

    // ---- choosing a target with the keyboard / gamepad: same as hovering with the mouse ----
    // W A S D, the arrows, the D-pad or the stick jump to the nearest valid target in that direction ON SCREEN
    // (area skills: move the area's centre one tile). The camera stays put unless the target is off screen.
    private void UpdateTargetingCursor()
    {
        Vector2Int step = Vector2Int.zero;
        if (!InputManager.Instance.TryGetCursorStep(out step))
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.leftArrowKey.wasPressedThisFrame) step = Vector2Int.left;
                else if (kb.rightArrowKey.wasPressedThisFrame) step = Vector2Int.right;
                else if (kb.upArrowKey.wasPressedThisFrame) step = Vector2Int.up;
                else if (kb.downArrowKey.wasPressedThisFrame) step = Vector2Int.down;
            }
        }
        if (step == Vector2Int.zero) return;

        Vector3 forward = Vector3.forward, right = Vector3.right;
        if (CameraController.Instance != null) { forward = CameraController.Instance.PlanarForward; right = CameraController.Instance.PlanarRight; }
        Vector3 wanted = (right * step.x + forward * step.y).normalized;
        var uac = UnitActionController.Instance;
        cursorMode = true;

        if (uac.AimingArea)
        {
            GridTile from = uac.AreaCenter != null ? uac.AreaCenter : cursorTile;
            if (from == null || GridManager.Instance == null) return;
            Vector2Int axis = Mathf.Abs(wanted.x) >= Mathf.Abs(wanted.z)
                ? new Vector2Int(wanted.x >= 0f ? 1 : -1, 0) : new Vector2Int(0, wanted.z >= 0f ? 1 : -1);
            GridTile next = GridManager.Instance.GetTile(from.X + axis.x, from.Y + axis.y);
            if (next != null && uac.CanAimAt(next)) { SetCursorTile(next, false); UiSounds.UpDown(); }
            return;
        }

        var targets = uac.ValidAttackTargets;
        Unit current = uac.CurrentAttackTarget;
        if (targets == null || targets.Count == 0) return;
        Vector3 origin = current != null ? current.transform.position : (cursorTile != null ? cursorTile.transform.position : transform.position);

        Unit best = null; float bestScore = float.MaxValue;
        foreach (Unit u in targets)
        {
            if (u == null || u == current || !u.IsAlive || u.CurrentTile == null) continue;
            Vector3 v = u.transform.position - origin; v.y = 0f;
            float d = v.magnitude; if (d < 0.01f) continue;
            float dot = Vector3.Dot(v / d, wanted);
            if (dot < 0.35f) continue;                         // roughly in the pressed direction
            float score = d * (2f - dot);                      // near and well aligned first
            if (score < bestScore) { bestScore = score; best = u; }
        }
        if (best == null) return;
        SetCursorTile(best.CurrentTile, false);
        UiSounds.UpDown();
    }

    private void SetCursorTile(GridTile tile)
    {
        SetCursorTile(tile, true);
    }

    // followCamera = false: the camera moves only if the tile is off screen (choosing a target)
    private void SetCursorTile(GridTile tile, bool followCamera)
    {
        if (tile == cursorTile && tile == currentTile) return;

        cursorTile = tile;
        currentTile = tile;
        hoveredUnitTile = tile;
        Mark(currentTile);

        if (UnitActionController.Instance != null &&
            UnitActionController.Instance.State == UnitActionState.SelectingAttackTarget)
        {
            UnitActionController.Instance.ChangeAttackTarget(currentTile);
        }

        // The camera follows the cursor (when choosing a target: only if it went off screen).
        if (CameraController.Instance != null)
        {
            Vector3 p = tile.Occupant != null ? tile.Occupant.transform.position : tile.transform.position;
            if (followCamera || !CameraController.Instance.IsOnScreen(p))
                CameraController.Instance.FocusOnPosition(p);
        }
    }

    // Enter / South on the cursor tile = a click on it. Ignored while a movement preview is waiting
    // (the movement controller confirms that one) and while a menu has the focus.
    private void HandleCursorConfirm()
    {
        if (MenusOwnInput() || wasPreviewingLastFrame) return;
        // the tile the marker shows: the keyboard cursor's, or with the mouse the last unit / tile it marked
        // (NOT the empty ground the pointer may be resting on: E there opened the battle menu with the marker
        // still on a character)
        GridTile tile = cursorMode ? currentTile : markedTile;
        if (tile == null) return;
        HandleClick(tile, true);
    }


    // The turn belongs to the AI (an Enemy / Ally unit) or a death is being shown: the player's clicks and
    // confirms do nothing on the battlefield.
    private static bool NotPlayersTurn()
    {
        var tm = TurnManager.Instance;
        if (tm == null) return false;
        if (tm.DeathInProgress) return true;
        return tm.CurrentUnit != null && !tm.CurrentUnit.IsPlayerControlled;
    }

    private void HandleClick()
    {
        HandleClick(currentTile, false);
    }

    // tile: what to act on; byKey: E / Enter (the mouse pointer's position over a window does not matter then)
    private void HandleClick(GridTile tile, bool byKey)
    {
        if (BattleMenuUI.IsOpen) return;
        if (ActionMenuController.PickedJustNow) return;   // that press picked an action in the side menu
        if (NotPlayersTurn()) return;
        // an attack is playing: nothing can be selected, moved or confirmed until it ends
        if (UnitActionController.Instance != null && UnitActionController.Instance.State == UnitActionState.Acting) return;

        // Ignore gameplay clicks when interacting with UI
        if (!byKey && !cursorMode && EventSystem.current != null &&
            EventSystem.current.IsPointerOverGameObject())
        {
            return;
        }

        if (tile == null)
            return;

        // While a movement destination is selected and waiting for confirmation,
        // block ALL grid/unit clicks. Only the Confirm button or Enter should act.
        if (UnitActionController.Instance != null &&
            UnitActionController.Instance.State == UnitActionState.Moving &&
            UnitMovementController.Instance != null &&
            UnitMovementController.Instance.State == MovementState.Previewing)
        {
            return;
        }

        Unit unit = tile.Occupant;

        // ==============================
        // Attack targeting has priority
        // ==============================
      if(UnitActionController.Instance.State == UnitActionState.SelectingAttackTarget)
{
    UnitActionController.Instance.ConfirmAttackTarget();
    return;
}



        // ==============================
        // Clicking a unit has priority
        // over movement routing.
        //
        // This allows:
        // Select unit
        // -> movement mode
        // -> click same unit
        // -> open action menu
        // ==============================
        if (unit != null)
        {
            selectionManager.SelectUnit(unit);
            return;
        }



        // ==============================
        // Tile actions
        // ==============================
        if (UnitActionController.Instance != null)
        {
            switch (UnitActionController.Instance.State)
            {
                case UnitActionState.Moving:

                    UnitActionController.Instance.TryMove(tile);
                    return;


                case UnitActionState.None:
                case UnitActionState.Finished:      // the last unit just ended its turn: free again
                    // an EMPTY tile with nothing selected, during the player's turn: the battle menu
                    if (unit == null && BattleMenuUI.CanOpen()) { BattleMenuUI.Open(); return; }
                    break;

                case UnitActionState.SelectingAction:
                    break;
            }
        }


        Debug.Log("No valid action on this tile.");
    }



    // The mouse HOVERS UNITS (highlight / preview) and clicks; it never moves the keyboard cursor.
    // Exception: while choosing a movement destination, hovering ANY tile shows the path preview.
    private void DetectTile()
    {
        GridTile tile = GetTileUnderMouse();

        currentTile = tile; // what a click acts on

        bool choosingDestination = UnitMovementController.Instance != null &&
                                   UnitMovementController.Instance.State == MovementState.SelectingDestination;
        // aiming an AREA skill: any tile can be the centre
        bool aimingArea = UnitActionController.Instance != null &&
                          UnitActionController.Instance.State == UnitActionState.SelectingAttackTarget &&
                          UnitActionController.Instance.AimingArea;
        if (aimingArea)
        {
            if (tile != null && tile != hoveredUnitTile)
            {
                hoveredUnitTile = tile;
                Mark(tile);
                UnitActionController.Instance.ChangeAttackTarget(tile);
            }
            return;
        }

        GridTile hovered = choosingDestination ? tile
                         : (tile != null && tile.Occupant != null ? tile : null);

        if (hovered == hoveredUnitTile)
            return;

        hoveredUnitTile = hovered;

        // null clears the path preview when the mouse leaves the reachable tiles.
        if (hovered != null || choosingDestination)
            Mark(hovered);

        if (hovered != null && hovered.Occupant != null &&
            UnitActionController.Instance != null &&
            UnitActionController.Instance.State == UnitActionState.SelectingAttackTarget)
        {
            UnitActionController.Instance.ChangeAttackTarget(hovered);
        }
    }
    private GridTile GetTileUnderMouse()
    {
        if (mainCamera == null)
            return null;

        Vector2 pointer = InputManager.Instance.MousePosition;

        // The pointer on a character's BODY means that character's tile (units have no colliders: without this the
        // ray goes through the body to the tile behind it, and clicking a character only worked near its feet).
        Unit under = UnitUnderPointer(pointer);
        if (under != null && under.CurrentTile != null)
            return under.CurrentTile;

        Ray ray = mainCamera.ScreenPointToRay(pointer);
        RaycastHit[] hits = Physics.RaycastAll(ray, 1000f, ~0, QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit hit in hits)
        {
            // a unit's collider (if it has one): the tile it stands on
            Unit hitUnit = hit.collider.GetComponentInParent<Unit>();
            if (hitUnit != null && hitUnit.CurrentTile != null)
                return hitUnit.CurrentTile;

            // a tile's own collider: that tile (its position can round to the neighbour at the tile's edge)
            GridTile hitTile = hit.collider.GetComponentInParent<GridTile>();
            if (hitTile != null)
                return hitTile;

            // the ground under the grid
            GridTile byPosition = GridManager.Instance.GetTileFromWorldPosition(hit.point);
            if (byPosition != null)
                return byPosition;

            // anything else (an invisible wall such as the BattlefieldBounds the camera stays inside) is looked
            // through: it used to swallow the click when the camera was near the edge of the field
        }

        return null;
    }

    // ---- characters under the pointer, by the box they cover on screen
    private Unit[] unitsCache = new Unit[0];
    private float unitsCacheTime = -1f;

    private Unit UnitUnderPointer(Vector2 pointer)
    {
        if (Time.unscaledTime - unitsCacheTime > 0.5f)
        {
            unitsCache = FindObjectsByType<Unit>(FindObjectsSortMode.None);
            unitsCacheTime = Time.unscaledTime;
        }

        Unit best = null;
        float bestDistance = float.MaxValue;
        Vector3[] corners = new Vector3[8];
        foreach (Unit u in unitsCache)
        {
            if (u == null || !u.IsAlive || u.CurrentTile == null) continue;
            if (!ScreenBox(u, corners, out Rect box, out float distance)) continue;
            if (box.Contains(pointer) && distance < bestDistance) { best = u; bestDistance = distance; }
        }
        return best;
    }

    // the character's body on screen: the box of its visible meshes, a little narrower than the mesh bounds
    // (arms and weapons stick out), and how far it is from the camera (the nearest one wins)
    private bool ScreenBox(Unit u, Vector3[] corners, out Rect box, out float distance)
    {
        box = default; distance = float.MaxValue;
        bool any = false;
        Bounds b = default;
        foreach (Renderer r in u.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || !(r is SkinnedMeshRenderer)) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        if (!any) return false;

        Vector3 c = b.center, e = b.extents;
        int k = 0;
        for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
                for (int z = -1; z <= 1; z += 2)
                    corners[k++] = mainCamera.WorldToScreenPoint(c + Vector3.Scale(e, new Vector3(x, y, z)));
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        foreach (Vector3 p in corners)
        {
            if (p.z <= 0f) return false;
            minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
            minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
        }
        float trim = (maxX - minX) * 0.15f;
        box = Rect.MinMaxRect(minX + trim, minY, maxX - trim, maxY);
        distance = Vector3.Distance(mainCamera.transform.position, c);
        return true;
    }
}