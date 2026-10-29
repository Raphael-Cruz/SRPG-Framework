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

    public GridTile CurrentTile => currentTile;


    // Keyboard / gamepad cursor: W A S D, D-pad or left stick move it (relative to the camera),
    // Enter / South confirms. Moving the mouse hands control back to the mouse.
    private bool cursorMode;
    private bool wasPreviewingLastFrame;

    private void OnEnable()
    {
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

    private void Update()
    {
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
        if (InputManager.Instance == null || MenusOwnInput()) return;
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

    private void SetCursorTile(GridTile tile)
    {
        if (tile == cursorTile && tile == currentTile) return;

        cursorTile = tile;
        currentTile = tile;
        hoveredUnitTile = tile;
        HoveredTileChanged?.Invoke(currentTile);

        if (UnitActionController.Instance != null &&
            UnitActionController.Instance.State == UnitActionState.SelectingAttackTarget)
        {
            UnitActionController.Instance.ChangeAttackTarget(currentTile);
        }

        // The camera follows the cursor.
        if (CameraController.Instance != null)
        {
            Vector3 p = tile.Occupant != null ? tile.Occupant.transform.position : tile.transform.position;
            CameraController.Instance.FocusOnPosition(p);
        }
    }

    // Enter / South on the cursor tile = a click on it. Ignored while a movement preview is waiting
    // (the movement controller confirms that one) and while a menu has the focus.
    private void HandleCursorConfirm()
    {
        if (!cursorMode || MenusOwnInput() || wasPreviewingLastFrame) return;
        HandleClick();
    }


    private void HandleClick()
    {
        // Ignore gameplay clicks when interacting with UI
        if (!cursorMode && EventSystem.current != null &&
            EventSystem.current.IsPointerOverGameObject())
        {
            return;
        }

        if (currentTile == null)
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

        Unit unit = currentTile.Occupant;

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

                    UnitActionController.Instance.TryMove(currentTile);
                    return;


                case UnitActionState.SelectingAction:
                case UnitActionState.None:
                case UnitActionState.Finished:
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

        GridTile hovered = choosingDestination ? tile
                         : (tile != null && tile.Occupant != null ? tile : null);

        if (hovered == hoveredUnitTile)
            return;

        hoveredUnitTile = hovered;

        // null clears the path preview when the mouse leaves the reachable tiles.
        if (hovered != null || choosingDestination)
            HoveredTileChanged?.Invoke(hovered);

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

        Ray ray = mainCamera.ScreenPointToRay(
            InputManager.Instance.MousePosition
        );

        if (Physics.Raycast(ray, out RaycastHit hit))
        {
            // Se o raio bater diretamente em uma Unidade (o collider dela), 
            // retornamos o tile onde a unidade está pisando!
            // Isso previne que clicar na cabeça do personagem retorne o tile de trás.
            Unit hitUnit = hit.collider.GetComponentInParent<Unit>();
            if (hitUnit != null && hitUnit.CurrentTile != null)
            {
                return hitUnit.CurrentTile;
            }

            return GridManager.Instance.GetTileFromWorldPosition(hit.point);
        }

        return null;
    }
}