using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;


public class CombatPreviewController : MonoBehaviour
{
    public static CombatPreviewController Instance { get; private set; }


    private CombatSimulator simulator;


    public CombatPrediction CurrentPrediction { get; private set; }

[SerializeField]
private CombatPreviewUI previewUI;


    private void Awake()
    {
        if(Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        

        Instance = this;


        InitializeSimulator();
    }


    

    private void InitializeSimulator()
    {
simulator = CombatSimulatorFactory.CreateStandard();
}
    


public CombatPrediction PreviewAttack(
    Unit attacker,
    Unit target,
    AbilityData ability = null
)
{
    Debug.Log($"[CombatPreviewController] PreviewAttack called with attacker={attacker?.Data?.UnitName}, target={target?.Data?.UnitName}");

    if(attacker == null || target == null)
    {
        Debug.LogWarning("[CombatPreviewController] PreviewAttack aborted: attacker or target is NULL!");
        return null;
    }


 CombatContext context =
    new CombatContext(
        attacker,
        target,
        attacker.Data.Attack,
        target.Data.Defense,
        attacker.Data.Accuracy,
        target.Data.Avoid,
        attacker.Data.Crit
    ) { Ability = ability };


    CurrentPrediction =
        simulator.Simulate(
            context
        );

    if (previewUI != null)
    {
        Debug.Log("[CombatPreviewController] Calling previewUI.Show()");
        previewUI.Show(
            attacker,
            target,
            CurrentPrediction
        );
    }
    else
    {
        Debug.LogError("[CombatPreviewController] previewUI field is NULL in Inspector!");
    }


    Debug.Log(
        $"Combat Preview: {attacker.Data.UnitName} -> {target.Data.UnitName} | Damage: {CurrentPrediction.MaxDamage} | Hit: {CurrentPrediction.HitChance}%"
    );


    return CurrentPrediction;
}


    public void ClearPreview()
    {
        Debug.Log("[CombatPreviewController] ClearPreview called!");
        CurrentPrediction = null;

        previewUI?.Hide();
    }


}