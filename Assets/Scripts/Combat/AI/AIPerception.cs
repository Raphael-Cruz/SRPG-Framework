using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class AIPerception
{
    private readonly UnitManager unitManager;

    public AIPerception(UnitManager unitManager)
    {
        this.unitManager = unitManager;
    }

    public BattlefieldSnapshot Observe(Unit self)
    {
        Debug.Log($"AIPerception sees {unitManager.Units.Count} total units in UnitManager.");

        List<Unit> allies = new List<Unit>();
        List<Unit> enemies = new List<Unit>();

        foreach (Unit unit in unitManager.Units)
        {
            if (unit == null || !unit.IsAlive || unit == self)
                continue;

            if (self.IsAlliedWith(unit))
            {
                allies.Add(unit);
            }
            else if (self.IsHostileTo(unit))   // a captive is neither: the AI ignores it until it is freed
            {
                enemies.Add(unit);
            }
        }

        return new BattlefieldSnapshot(self, allies, enemies);
    }
}