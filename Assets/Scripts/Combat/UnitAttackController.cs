using UnityEngine;
using System;

public class UnitAttackController : MonoBehaviour
{
    [SerializeField]
    private AttackRangeCalculator attackRange;
    
[SerializeField]
private AttackTargetSelector targetSelector;


    private Unit attackingUnit;
    private AbilityData currentAbility; // null = normal attack
    private CombatPrediction currentPrediction;
    private Unit targetUnit;
    public AttackState State { get; private set; } = AttackState.None;


    public event Action<Unit> OnAttackConfirmed;



    public Unit CurrentTarget => targetUnit;


    public void BeginAttack(Unit unit, AbilityData ability = null)
    {
        attackingUnit = unit;
        currentAbility = ability;

        State = AttackState.SelectingTarget;

        if (ability != null && ability.MaxRange > 0)
            attackRange.ShowAttackRange(unit, ability.MinRange, ability.MaxRange);
        else
            attackRange.ShowAttackRange(unit);

        targetSelector.BuildTargetList(
            unit,
            attackRange.CurrentRange
        );

        Debug.Log(
            $"[UnitAttackController] BeginAttack for {unit.name}. Valid targets count: {targetSelector.ValidTargets.Count}"
        );

        // Se houver algum alvo válido ao alcance, seleciona ele IMEDIATAMENTE e força a exibição do Combat Preview
        if (targetSelector.CurrentTarget != null)
        {
            Debug.Log($"[UnitAttackController] targetSelector.CurrentTarget is {targetSelector.CurrentTarget.name}. Calling SetTargetExplicit.");
            SetTargetExplicit(targetSelector.CurrentTarget);
            // the selector jumps to that target (the nearest enemy in range) instead of staying on the attacker
            MouseSelector.Instance?.PlaceCursorOn(targetSelector.CurrentTarget.CurrentTile);
        }
        else
        {
            Debug.LogWarning("[UnitAttackController] targetSelector.CurrentTarget is NULL! No valid target found in attack range.");
        }
    }

    private void SetTargetExplicit(Unit target)
    {
        if (target == null) return;

        Debug.Log($"[UnitAttackController] SetTargetExplicit called for {target.name}");

        ClearTargetPreview();

        targetUnit = target;
        targetUnit.Visual?.SetHoveredTarget(true, attackingUnit.IsAlliedWith(targetUnit));

        if (CombatPreviewController.Instance != null)
        {
            Debug.Log("[UnitAttackController] Calling CombatPreviewController.Instance.PreviewAttack");
            currentPrediction = CombatPreviewController.Instance.PreviewAttack(
                attackingUnit,
                targetUnit
            );
        }
        else
        {
            Debug.LogError("[UnitAttackController] CombatPreviewController.Instance is NULL!");
        }

        ArrowController.Instance?.ForceTarget(targetUnit);

        Debug.Log($"[UnitAttackController] Target locked on attack start: {target.Data.UnitName}");
    }





private void ExecuteAttack()
{
    if (targetUnit == null)
        return;

    // Desliga imediatamente o Side Action Menu e o frame visual assim que o ataque for acionado
    ActionMenuController.Instance?.Hide();

    attackRange.ClearAttackRange();

    if (CombatPreviewController.Instance != null)
    {
        currentPrediction =
            CombatPreviewController.Instance.PreviewAttack(
                attackingUnit,
                targetUnit
            );
    }

    Unit attacker = attackingUnit;

    // Oculta o preview imediatamente antes do ataque começar a ser animado
    CombatPreviewController.Instance?.ClearPreview();

    AbilityData ability = currentAbility;

    // from here the attack is playing: no second confirm, and the player can't act with anyone until it ends
    State = AttackState.Executing;
    UnitActionController.Instance?.MarkActing();

    CombatSystem.Instance.Attack(
        attackingUnit,
        targetUnit,
        () => 
        {
            ClearTargetPreview();

            attackingUnit = null;
            currentAbility = null;
            State = AttackState.None;

            OnAttackConfirmed?.Invoke(attacker);
        },
        false,
        ability
    );
}



public void TryAttack(GridTile tile)
{
    if(State != AttackState.SelectingTarget)
        return;

    if(attackingUnit == null)
        return;

    if(tile == null)
        return;

   Unit target = tile.Occupant;

if(target == null)
{
    Debug.Log("No target.");
    return;
}


if(!targetSelector.IsValidTarget(target))
{
    Debug.Log("Invalid attack target.");
    return;
}


targetSelector.SetTarget(target);

targetUnit = target;


Debug.Log(
    $"Target selected: {target.name}"
);

ExecuteAttack();
}


// Returns true if an in-progress target selection was actually
// cancelled, false if there was nothing to cancel (already idle) - lets
// UnitActionController.CancelAction() tell "something was cancelled"
// apart from "Escape was pressed while nothing was happening".
public bool CancelAttack()
{
    if(State != AttackState.SelectingTarget)
        return false;

    ClearTargetPreview();

    attackRange.ClearAttackRange();

    attackingUnit = null;
    currentAbility = null;
    State = AttackState.None;

    Debug.Log("Attack cancelled");

    return true;
}

public void ChangeTarget(GridTile tile)
{
    if(State != AttackState.SelectingTarget)
        return;


    if(tile == null)
        return;


    Unit target = tile.Occupant;


    if(target == null)
        return;


    if(attackingUnit.IsAlliedWith(target))
        return;


    if(!attackRange.IsInAttackRange(tile))
        return;



    // Same target, don't rebuild preview
    if(targetUnit == target)
        return;



    ClearTargetPreview();


    targetUnit = target;


    targetUnit.Visual?.SetHoveredTarget(true, attackingUnit.IsAlliedWith(targetUnit));



    if(CombatPreviewController.Instance != null)
    {
        currentPrediction =
            CombatPreviewController.Instance.PreviewAttack(
                attackingUnit,
                targetUnit
            );
    }
    
    ArrowController.Instance?.ForceTarget(targetUnit);
}

public bool IsValidAttackTile(GridTile tile)
{
    if(tile == null)
        return false;


    Unit target = tile.Occupant;


    if(target == null)
        return false;


    if(attackingUnit.IsAlliedWith(target))
        return false;


    return attackRange.IsInAttackRange(tile);
}


public void ConfirmCurrentTarget()
{
    if(State != AttackState.SelectingTarget)
        return;


    if(targetUnit == null)
    {
        Debug.Log("No attack target selected.");
        return;
    }


    ExecuteAttack();
}
private void ClearTargetPreview()
{
    if(targetUnit != null)
    {
        targetUnit.Visual.SetHoveredTarget(false);
    }

    targetUnit = null;
    currentPrediction = null;

    CombatPreviewController.Instance?.ClearPreview();
    ArrowController.Instance?.ClearForcedTarget();
}

public bool CanHoverTarget(GridTile tile)
{
    if(tile == null)
        return false;


    Unit target = tile.Occupant;


    if(target == null)
        return false;


    if(targetUnit == target)
        return true;


    return targetSelector.IsValidTarget(target);
}

}
