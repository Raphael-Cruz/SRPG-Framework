using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Met when ANY of the listed characters falls (knocked out or dead) - e.g. a loss condition "Ivar or Mads falls".
/// A listed character that is not in this battle does not count.
/// </summary>
[CreateAssetMenu(menuName = "SRPG/Battle Conditions/Units Fall")]
public class UnitsFallCondition : BattleCondition
{
    [Tooltip("The characters (their UnitData). If any of them falls, the condition is met.")]
    public List<UnitData> units = new List<UnitData>();

    protected override LocalizedText DefaultDescription
    {
        get
        {
            var names = new List<string>();
            foreach (var u in units) if (u != null) names.Add(u.UnitName);
            string list = string.Join(" / ", names);
            return new LocalizedText(list + " falls", list + " cai");
        }
    }

    public override bool IsConditionMet(BattleManager manager)
    {
        if (InitiativeOrderSystem.Instance == null || units == null) return false;
        foreach (Unit unit in InitiativeOrderSystem.Instance.AllUnits)
            if (unit != null && unit.Data != null && units.Contains(unit.Data) && !unit.IsAlive && !unit.HasFled) return true;
        // fell and was already taken off the field
        foreach (UnitData d in units)
        {
            BattleStats.Entry e = BattleStats.For(d);
            if (e != null && (e.knockedOut || e.died)) return true;
        }
        return false;
    }
}
