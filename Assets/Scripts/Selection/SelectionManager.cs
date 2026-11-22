using System;
using UnityEngine;

public class SelectionManager : MonoBehaviour
{
      public static SelectionManager Instance { get; private set; }
    private Unit selectedUnit;


    public Unit SelectedUnit => selectedUnit;


    public event Action<Unit> OnUnitSelected;
    public event Action OnUnitDeselected;


    [SerializeField] private SelectionIndicator indicator;
    [SerializeField] private MovementRangeCalculator movementRange;


    private void Awake()
    {
        if(Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }
    
    public void SelectUnit(Unit unit)
    {
  
        if (unit == null)
            return;



        // Only allow selection during active battle
        if (BattleManager.Instance != null &&
            BattleManager.Instance.State != BattleState.Fighting)
        {
            return;
        }



        // Unit has finished all actions
        if (!unit.CanBeSelected)
        {
            Debug.Log($"{unit.name} has no actions left.");
            return;
        }



        // Only current turn unit can be controlled
        if (TurnManager.Instance != null &&
            unit != TurnManager.Instance.CurrentUnit)
        {
            return;
        }

        // The player only ever controls the player's own units: during an Enemy / Ally turn the current unit is
        // the AI's, and nothing the player does may select or move it.
        if (!unit.IsPlayerControlled)
            return;
        // ...and not while a death is being shown (the turn is about to pass)
        if (TurnManager.Instance != null && TurnManager.Instance.DeathInProgress)
            return;



     // Clicking the selected unit again leaves movement selection
    // and returns to action choices.
    if (selectedUnit == unit && UnitActionController.Instance != null && UnitActionController.Instance.SelectedUnit == unit)
    {
        UiSounds.Confirm();
        UnitActionController.Instance.OpenActionSelection();
        return;
    }
    // (selected here, but the action controller let go of it: pick it again from the start)



        // Remove previous selection
        if (selectedUnit != null)
        {
            DeselectCurrentUnit();
        }



        selectedUnit = unit;
        UiSounds.Confirm();                 // the first click on the unit picks it



        selectedUnit.Select();



        indicator.Show(
            selectedUnit.transform.position
        );



        RefreshSelectionOptions();

        //select the unit starts the unit movement.
        UnitActionController.Instance.BeginUnitTurn(selectedUnit);
        UnitActionController.Instance.StartMove();



        OnUnitSelected?.Invoke(selectedUnit);



        Debug.Log(
            $"Selected Unit: {selectedUnit.name}"
        );
    }




    private void RefreshSelectionOptions()
    {
        if (selectedUnit == null)
            return;



        movementRange.ClearMovementRange();



        // Only show movement if the unit still has movement available
        if (selectedUnit.CanMove)
        {
            movementRange.ShowMovementRange(selectedUnit);
        }
    }





    public void DeselectCurrentUnit()
    {
        if (selectedUnit == null)
            return;



        Debug.Log(
            $"Deselected Unit: {selectedUnit.name}"
        );



        selectedUnit.Deselect();



        movementRange.ClearMovementRange();



        indicator.Hide();



        OnUnitDeselected?.Invoke();



        selectedUnit = null;
    }
}