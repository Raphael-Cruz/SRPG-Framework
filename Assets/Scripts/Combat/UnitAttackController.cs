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
    /// <summary>The enemies that can be picked for the attack being aimed.</summary>
    public System.Collections.Generic.IReadOnlyList<Unit> ValidTargets => targetSelector.ValidTargets;
    /// <summary>The centre tile of the area being aimed (area skills).</summary>
    public GridTile AreaCenter => areaCenter;
    /// <summary>Aiming an area skill right now.</summary>
    public bool AimingArea => State == AttackState.SelectingTarget && IsAreaMode;


    // ---- AREA skills: the player aims at a TILE in range; the area around it is shown in orange ----
    private GridTile areaCenter;
    private readonly System.Collections.Generic.List<GridTile> areaTiles = new System.Collections.Generic.List<GridTile>();
    private readonly System.Collections.Generic.List<Unit> areaTargets = new System.Collections.Generic.List<Unit>();
    private bool IsAreaMode => currentAbility != null && currentAbility.IsArea;

    private void SetAreaCenter(GridTile center)
    {
        if (center == null || center == areaCenter) return;
        ClearAreaPreview();
        areaCenter = center;
        areaTiles.AddRange(AreaSkillRunner.Tiles(center, currentAbility.AreaRadius, currentAbility.AreaShape));
        foreach (GridTile t in areaTiles) t.SetAreaTarget(true);
        areaTargets.AddRange(AreaSkillRunner.Targets(attackingUnit, currentAbility, areaTiles));
        foreach (Unit u in areaTargets) u.Visual?.SetHoveredTarget(true, attackingUnit.IsAlliedWith(u));
    }

    private void ClearAreaPreview()
    {
        foreach (GridTile t in areaTiles) if (t != null) t.SetAreaTarget(false);
        foreach (Unit u in areaTargets) if (u != null) u.Visual?.SetHoveredTarget(false);
        areaTiles.Clear();
        areaTargets.Clear();
        areaCenter = null;
    }

    private void ExecuteAreaAttack()
    {
        if (areaCenter == null) return;
        ActionMenuController.Instance?.Hide();
        attackRange.ClearAttackRange();
        GridTile center = areaCenter;
        ClearAreaPreview();

        Unit attacker = attackingUnit;
        AbilityData ability = currentAbility;
        State = AttackState.Executing;
        UnitActionController.Instance?.MarkActing();

        CombatSystem.Instance.AreaAttack(attacker, center, ability, () =>
        {
            attackingUnit = null;
            currentAbility = null;
            State = AttackState.None;
            OnAttackConfirmed?.Invoke(attacker);
        });
    }

    private int beginFrame = -1;

    // a healing skill (SupportSkills): aimed at FRIENDS, previewed on the mini HP bar, played by SupportSkills.Run
    private bool HealMode => SupportSkills.IsHeal(currentAbility);

    private void PreviewHeal(Unit target)
    {
        if (target == null || target.Data == null) return;
        int after = Mathf.Min(target.Data.MaxHP, target.CurrentHP + SupportSkills.HealAmount(attackingUnit, currentAbility));
        MiniHPBarsUI.ShowPreview(target, after);
    }

    public void BeginAttack(Unit unit, AbilityData ability = null)
    {
        beginFrame = Time.frameCount;
        attackingUnit = unit;
        currentAbility = ability;

        if (ability != null && ability.IsArea)
        {
            State = AttackState.SelectingTarget;
            attackRange.ShowAttackRange(unit, ability.MinRange, SupportSkills.MaxRange(unit, ability));   // + a staff's Spell Range (magic)
            targetSelector.BuildTargetList(unit, attackRange.CurrentRange);
            // the aim starts on the nearest enemy in range (else the first tile of the range)
            GridTile start = targetSelector.CurrentTarget != null ? targetSelector.CurrentTarget.CurrentTile
                           : (attackRange.CurrentRange.Count > 0 ? attackRange.CurrentRange[0] : null);
            SetAreaCenter(start);
            if (start != null) MouseSelector.Instance?.PlaceCursorOn(start);
            return;
        }

        State = AttackState.SelectingTarget;
        targetSelector.AlliesMode = HealMode;

        if (HealMode)
            attackRange.ShowAttackRange(unit, Mathf.Max(1, ability.MinRange), SupportSkills.MaxRange(unit, ability));   // + a staff's Spell Range
        else if (ability != null && ability.MaxRange > 0)
            attackRange.ShowAttackRange(unit, ability.MinRange, SupportSkills.MaxRange(unit, ability));   // + a staff's Spell Range (magic)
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

        if (HealMode) PreviewHeal(targetUnit);
        else if (CombatPreviewController.Instance != null)
        {
            Debug.Log("[UnitAttackController] Calling CombatPreviewController.Instance.PreviewAttack");
            currentPrediction = CombatPreviewController.Instance.PreviewAttack(attackingUnit, targetUnit, currentAbility);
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

    if (HealMode)
    {
        // a healing skill: SupportSkills plays it (turn, cast, healing circle, +HP)
        Unit healer = attackingUnit, friend = targetUnit;
        AbilityData heal = currentAbility;
        MiniHPBarsUI.EndPreview(false);
        State = AttackState.Executing;
        UnitActionController.Instance?.MarkActing();
        StartCoroutine(SupportSkills.Run(healer, friend, heal, () =>
        {
            ClearTargetPreview();
            targetSelector.AlliesMode = false;
            attackingUnit = null;
            currentAbility = null;
            State = AttackState.None;
            MiniHPBarsUI.HideSoon();
            OnAttackConfirmed?.Invoke(healer);
        }));
        return;
    }

    if (CombatPreviewController.Instance != null)
    {
        currentPrediction =
            CombatPreviewController.Instance.PreviewAttack(attackingUnit, targetUnit, currentAbility);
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
    targetSelector.AlliesMode = false;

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

    if (IsAreaMode)
    {
        if (tile != null && attackRange.IsInAttackRange(tile)) SetAreaCenter(tile);
        return;
    }


    if(tile == null)
        return;


    Unit target = tile.Occupant;


    if(target == null)
        return;


    // an attack aims at foes, a healing skill at friends
    if(HealMode ? !targetSelector.IsValidTarget(target) : attackingUnit.IsAlliedWith(target))
        return;


    if(!attackRange.IsInAttackRange(tile))
        return;



    // Same target, don't rebuild preview
    if(targetUnit == target)
        return;



    ClearTargetPreview();


    targetUnit = target;


    targetUnit.Visual?.SetHoveredTarget(true, attackingUnit.IsAlliedWith(targetUnit));



    if (HealMode) PreviewHeal(targetUnit);
    else if(CombatPreviewController.Instance != null)
    {
        currentPrediction =
            CombatPreviewController.Instance.PreviewAttack(attackingUnit, targetUnit, currentAbility);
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


    if(HealMode ? !targetSelector.IsValidTarget(target) : attackingUnit.IsAlliedWith(target))
        return false;


    return attackRange.IsInAttackRange(tile);
}


/// <summary>EXPERIMENT Finishing Blow: is 'target' within the attacker's weapon range (no tiles lit up)?</summary>
public bool CanReach(Unit target)
{
    Unit attacker = TurnManager.Instance != null ? TurnManager.Instance.CurrentUnit : null;
    return attacker != null && target != null && target.CurrentTile != null && attackRange.CalculateRange(attacker).Contains(target.CurrentTile);
}

/// <summary>EXPERIMENT Finishing Blow: the Execute - a basic attack on 'target' right away, no target picking.</summary>
public void ExecuteOn(Unit attacker, Unit target)
{
    if (attacker == null || target == null) return;
    beginFrame = Time.frameCount;
    attackingUnit = attacker;
    currentAbility = null;
    targetSelector.AlliesMode = false;
    State = AttackState.SelectingTarget;
    targetUnit = target;
    ExecuteAttack();
}

public void ConfirmCurrentTarget()
{
    if(State != AttackState.SelectingTarget)
        return;
    // the E / click that chose the skill or Attack is not also the one that picks the target
    if (Time.frameCount <= beginFrame)
        return;


    if (IsAreaMode) { ExecuteAreaAttack(); return; }

    if(targetUnit == null)
    {
        Debug.Log("No attack target selected.");
        return;
    }


    ExecuteAttack();
}
private void ClearTargetPreview()
{
    ClearAreaPreview();
    if(targetUnit != null)
    {
        targetUnit.Visual.SetHoveredTarget(false);
    }

    targetUnit = null;
    currentPrediction = null;

    CombatPreviewController.Instance?.ClearPreview();
    ArrowController.Instance?.ClearForcedTarget();
    if (HealMode) MiniHPBarsUI.EndPreview(true);
}

public bool CanHoverTarget(GridTile tile)
{
    if(tile == null)
        return false;

    if (IsAreaMode) return attackRange.IsInAttackRange(tile);


    Unit target = tile.Occupant;


    if(target == null)
        return false;


    if(targetUnit == target)
        return true;


    return targetSelector.IsValidTarget(target);
}

}
