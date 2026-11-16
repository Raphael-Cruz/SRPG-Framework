using UnityEngine;

[CreateAssetMenu(menuName = "SRPG/Battle Conditions/Defeat All Enemies")]
public class DefeatAllEnemiesCondition : BattleCondition
{
    protected override LocalizedText DefaultDescription =>
        new LocalizedText("Defeat all enemies", "Derrote todos os inimigos");

    public override bool IsConditionMet(BattleManager manager)
    {
        // Pega todos os inimigos na ordem de iniciativa e checa se algum está vivo.
        foreach (Unit unit in InitiativeOrderSystem.Instance.AllUnits)
        {
            // Se for um inimigo, não for nulo e estiver vivo, a condição AINDA NÃO foi atingida.
            if (unit != null && unit.Team == UnitTeam.Enemy && unit.IsAlive)
            {
                return false; 
            }
        }
        
        // Se o loop terminar sem achar inimigos vivos, a condição foi atingida.
        return true;
    }
}
