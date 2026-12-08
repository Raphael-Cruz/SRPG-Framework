using UnityEngine;

public class UnitActionController : MonoBehaviour
{
    public static UnitActionController Instance { get; private set; }


    public UnitActionState State { get; private set; }
        = UnitActionState.None;


    private Unit selectedUnit;
public Unit SelectedUnit => selectedUnit;

[SerializeField]
private UnitMovementController movementController;


[SerializeField]
private UnitAttackController attackController;
[SerializeField]
private ActionMenuController actionMenu;



    private void Awake()
    {
        if(Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

private void Start()
{
    movementController.OnMovementConfirmed += HandleMovementConfirmed;
    attackController.OnAttackConfirmed += HandleAttackConfirmed;

    InputManager.Instance.CancelPressed += HandleCancelPressed;

}
// this function was being used to select the target before attacking instead of
// 1 click and attack - maybe i can reuse once i set the joystick
//
//private void HandleConfirmPressed()
//{
//    if (selectedUnit == null)
//        return;
//
//    if (State == UnitActionState.SelectingAttackTarget)
//    {
//        attackController.ConfirmCurrentTarget();
//    }
//}

private void HandleCancelPressed()
{
    if(selectedUnit == null)
        return;

    CancelAction();
}

public void BeginUnitTurn(Unit unit)
{
    Debug.Log("UnitActionController -> BeginUnitTurn");

    selectedUnit = unit;

    State = UnitActionState.Selected;
    Debug.Log(
        $"Action selection started for {unit.name}"
    );

    
    // The menu now opens only after:
    //  clicking the selected unit again, or
    //  confirming movement.
}


public void OpenActionSelection()
{
    if(selectedUnit == null)
        return;


    movementController.CancelMove();
    moveFromMenu = false;


    State = UnitActionState.SelectingAction;


    actionMenu.Show(selectedUnit);


    Debug.Log(
        $"{selectedUnit.name} opened action menu."
    );
}

// the move was chosen in the side action menu (not by clicking the unit): its cancel returns to that menu
private bool moveFromMenu;

/// <summary>Move picked in the side action menu.</summary>
public void StartMoveFromMenu()
{
    if (selectedUnit == null || !selectedUnit.CanMove) return;
    StartMove();
    moveFromMenu = State == UnitActionState.Moving;
}

public void StartMove()
{
    moveFromMenu = false;
    
    if(selectedUnit == null)
        return;


    if(!selectedUnit.CanMove)
    {
        Debug.Log("Unit already moved.");
        return;
    }


    State = UnitActionState.Moving;


    // Hide the menu while the player is choosing a destination tile;
    // HandleMovementConfirmed() re-shows it once the move is committed.
    actionMenu.Hide();


    movementController.BeginMovement(selectedUnit);


    Debug.Log(
        $"{selectedUnit.name} is choosing movement"
    );
}


public void CancelAction()
{
    // Cancel attack targeting
    if (State == UnitActionState.SelectingAttackTarget)
    {
        bool cancelled = attackController != null && attackController.CancelAttack();
        if (!cancelled) return;
        UiSounds.Cancel();

        State = UnitActionState.SelectingAction;
        actionMenu?.Show(selectedUnit);
        Debug.Log("Attack cancelled. Returning to action menu.");
        return;
    }

    // Cancel item targeting: back to the item list
    if (State == UnitActionState.SelectingItemTarget)
    {
        UiSounds.Cancel();
        if (itemUse != null) itemUse.Cancel();
        State = UnitActionState.SelectingSkill;
        ItemWindowUI.Find()?.Open(selectedUnit, StartItem);
        return;
    }

    // Cancel skill selection (placeholder for future)
    if (State == UnitActionState.SelectingSkill)
    {
        UiSounds.Cancel();
        SkillWindowUI.Find()?.Close();
        ItemWindowUI.Find()?.Close();

        State = UnitActionState.SelectingAction;
        actionMenu?.Show(selectedUnit);
        Debug.Log("Skill cancelled. Returning to action menu.");
        return;
    }

    // Cancel from action menu → go back to movement selection
    if (State == UnitActionState.SelectingAction)
    {
        UiSounds.Cancel();
        actionMenu?.Hide();

        // Só volta para seleção de movimento se a unidade AINDA pode mover
        if (selectedUnit != null && selectedUnit.CanMove)
        {
            State = UnitActionState.Moving;
            movementController.ResumeMovement();
            Debug.Log("Action menu cancelled. Returning to movement.");
        }
        else
        {
            // Não pode mais mover. Não tem pra onde voltar.
            Debug.Log("Action menu cancelled but unit can't move. Staying idle.");
            State = UnitActionState.Selected;
        }
        return;
    }

    // Cancel from movement selection
    if (State == UnitActionState.Moving)
    {
        bool cancelled = movementController != null && movementController.CancelMove();
        if (!cancelled) return;
        UiSounds.Cancel();

        // Se o movimento foi cancelado em preview, o CancelMove já volta para SelectingDestination.
        // Se foi cancelado completamente, a unidade é desselecionada (volta ao estado livre, com o hover).
        // (escolhido no menu lateral -> volta ao menu lateral, como cancelar uma skill)
        if (movementController.State == MovementState.None)
        {
            if (moveFromMenu && selectedUnit != null)
            {
                moveFromMenu = false;
                State = UnitActionState.SelectingAction;
                actionMenu?.Show(selectedUnit);
                Debug.Log("Movement cancelled. Returning to action menu.");
                return;
            }
            DeselectUnit();
        }
        Debug.Log("Movement cancelled.");
        return;
    }

    // Selected and not moved yet: cancel lets go of the unit
    if (State == UnitActionState.Selected && selectedUnit != null && selectedUnit.CanMove)
    {
        UiSounds.Cancel();
        DeselectUnit();
    }
}

/// <summary>Nothing is being done with a unit: free cursor (None), or the last unit just ended its turn (Finished).</summary>
public bool IsIdle => State == UnitActionState.None || State == UnitActionState.Finished;

/// <summary>Lets go of the selected unit (nothing done yet): back to the free state, where hovering shows ranges.</summary>
private void DeselectUnit()
{
    SelectionManager.Instance?.DeselectCurrentUnit();
    selectedUnit = null;
    State = UnitActionState.None;
    Debug.Log("Unit deselected.");
}

   public void FinishTurn()
{
    if (selectedUnit == null)
        return;

    State = UnitActionState.Finished;


    actionMenu.Hide();


    TurnManager.Instance.EndTurn(selectedUnit);
}

private void OnDestroy()
{
    if(movementController != null)
    {
        movementController.OnMovementConfirmed -= HandleMovementConfirmed;
    }

    if(attackController != null)
    {
        attackController.OnAttackConfirmed -= HandleAttackConfirmed;
    }

 if(InputManager.Instance != null)
{
    InputManager.Instance.CancelPressed -= HandleCancelPressed;
}
}


public void StartAttack()
{
    if(selectedUnit == null)
        return;


    if(movementController.State == MovementState.Previewing)
    {
        Debug.Log("Confirm movement first.");
        return;
    }


    if(!selectedUnit.CanAct)
    {
        Debug.Log("Unit already acted.");
        return;
    }


    State = UnitActionState.SelectingAttackTarget;


    // Hide the menu while the player is picking a target;
    // HandleAttackConfirmed() -> CheckRemainingActions() re-shows it if
    // the unit can still do something this turn.
    actionMenu.Hide();


    attackController.BeginAttack(selectedUnit);
}


// ---- Skill and Item windows ----

public void OpenSkills()
{
    if (selectedUnit == null) return;

    if (movementController.State == MovementState.Previewing)
    {
        Debug.Log("Confirm movement first.");
        return;
    }

    if (!selectedUnit.CanAct && !selectedUnit.CanStillUseSelfBuff)
    {
        Debug.Log("Unit already acted.");
        return;
    }

    SkillWindowUI window = SkillWindowUI.Find();
    if (window == null)
    {
        Debug.LogWarning("[UnitActionController] No SkillWindowUI in the scene.");
        return;
    }

    State = UnitActionState.SelectingSkill;
    window.Open(selectedUnit, StartSkill);
}

public void OpenItems()
{
    if (selectedUnit == null) return;

    if (movementController.State == MovementState.Previewing)
    {
        Debug.Log("Confirm movement first.");
        return;
    }

    if (FinishingBlow.LocksSkills(selectedUnit)) { UiSounds.Cancel(); return; }   // the bonus action is the Execute only

    if (!selectedUnit.CanAct)
    {
        Debug.Log("Unit already acted.");
        return;
    }

    ItemWindowUI window = ItemWindowUI.Find();
    if (window == null)
    {
        Debug.LogWarning("[UnitActionController] No ItemWindowUI in the scene.");
        return;
    }

    State = UnitActionState.SelectingSkill; // same "sub-menu" state: Esc closes it
    window.Open(selectedUnit, StartItem);
}

// An item was picked in the Item window: choose who receives it (or use it at once on the user).
private BattleItemUse itemUse;
public void StartItem(DbItem item)
{
    if (selectedUnit == null || item == null) return;
    if (itemUse == null) itemUse = GetComponent<BattleItemUse>();
    if (itemUse == null) itemUse = gameObject.AddComponent<BattleItemUse>();

    ItemWindowUI.Find()?.Close();
    actionMenu.Hide();
    State = UnitActionState.SelectingItemTarget;
    bool ok = itemUse.Begin(selectedUnit, item, CheckRemainingActions);
    if (!ok)
    {
        // nobody in range for it: back to the item list
        State = UnitActionState.SelectingSkill;
        ItemWindowUI.Find()?.Open(selectedUnit, StartItem);
    }
}

// A skill was picked in the window: choose its target like a normal attack.
public void StartSkill(AbilityData ability)
{
    if (selectedUnit == null || ability == null)
        return;

    // a buff on oneself: used at once (no target), the action is kept, the movement ends
    if (ability.IsSelfBuff)
    {
        if (selectedUnit.UseSelfSkill(ability))
        {
            UiSounds.Confirm();
            movementController.CancelMove();      // no movement range left on screen
            if (selectedUnit.SelfSkillShowPlaying)
            {
                // the menu comes back when its animation is over
                StartCoroutine(AfterSelfSkillShow(selectedUnit));
                return;
            }
        }
        CheckRemainingActions(selectedUnit);
        return;
    }

    State = UnitActionState.SelectingAttackTarget;

    actionMenu.Hide();

    attackController.BeginAttack(selectedUnit, ability);
}

public void TryAttack(GridTile tile)
{
    attackController.TryAttack(tile);
}
public void TryMove(GridTile tile)
{
    movementController.HandleTileClick(tile);
}


private void HandleMovementConfirmed(Unit unit)
{
    Debug.Log("UnitActionController -> HandleMovementConfirmed");


    if (!unit.CanMove && !unit.CanAct)
    {
        FinishTurn();
        return;
    }


    State = UnitActionState.SelectingAction;

    // stopped in front of a closed treasure chest: "Open the chest?" first (free, the action is kept)
    if (BattleChest.Offer(unit, () => { if (selectedUnit == unit && State == UnitActionState.SelectingAction) actionMenu.Show(unit); }))
        return;

    actionMenu.Show(unit);


    Debug.Log(
        $"{unit.name} finished moving. Choose next action."
    );
}
private void HandleAttackConfirmed(Unit unit)
{
    // only the unit whose turn it still is (a late callback must never end someone else's turn)
    if (unit == null || TurnManager.Instance == null || TurnManager.Instance.CurrentUnit != unit) return;
    selectedUnit = unit;
    // Finishing Blow: knocked an enemy to its knees - the Execute / Cancel buttons over it, no side menu meanwhile
    if (FinishingBlow.Offer(unit, attackController.CanReach, v => attackController.ExecuteOn(unit, v),
                            () => { if (selectedUnit == unit) CheckRemainingActions(unit); }))
    {
        State = UnitActionState.Acting;
        actionMenu.Hide();
        return;
    }
    CheckRemainingActions(unit);
}

/// <summary>An attack started playing: no clicks / selections until it ends (HandleAttackConfirmed).</summary>
public void MarkActing()
{
    State = UnitActionState.Acting;
}

// a self-buff's animation is playing: no menu and no map input until it is over
private System.Collections.IEnumerator AfterSelfSkillShow(Unit unit)
{
    State = UnitActionState.Acting;
    SkillWindowUI.Find()?.Close();
    actionMenu.Hide();
    InputManager input = InputManager.Instance;
    bool blockedBefore = input != null && input.GameplayBlocked;
    if (input != null) input.GameplayBlocked = true;

    while (unit != null && unit.SelfSkillShowPlaying) yield return null;

    if (input != null) input.GameplayBlocked = blockedBefore;
    if (unit != null && unit == selectedUnit) CheckRemainingActions(unit);
}

private void CheckRemainingActions(Unit unit)
{
    bool canMove = unit.CanMove;
    bool canAct = unit.CanAct;


    Debug.Log(
        $"Remaining options - Move: {canMove}, Act: {canAct}"
    );


    // Nothing left to do
    if (!canMove && !canAct)
    {
        FinishTurn();
        return;
    }


    // Something remains (movement or action)
    State = UnitActionState.SelectingAction;

    actionMenu.Show(unit);
}

/// <summary>The skill being aimed is an AREA skill (aim at tiles, not units).</summary>
public bool AimingArea => attackController != null && attackController.AimingArea;
public System.Collections.Generic.IReadOnlyList<Unit> ValidAttackTargets => attackController != null ? attackController.ValidTargets : null;
public Unit CurrentAttackTarget => attackController != null ? attackController.CurrentTarget : null;
public GridTile AreaCenter => attackController != null ? attackController.AreaCenter : null;
public bool CanAimAt(GridTile tile) => attackController != null && attackController.CanHoverTarget(tile);

public void ChangeAttackTarget(GridTile tile)
{
    attackController.ChangeTarget(tile);
}

public void ConfirmAttackTarget()
{
    attackController.ConfirmCurrentTarget();
}


}
