using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Battle-specific voice rules: put ONE in a battle scene (BattleMap1 has it on the BattleScenarioDirector object).
///   Battle Start On First Move - these characters do NOT say their battle-start line on their first turn;
///   they say it the moment they first move (e.g. Mads watching until round 5 in BattleMap1).
/// Battles without this component use the normal rule (battle-start line on the first turn, round 1).
/// </summary>
public class BattleVoiceRules : MonoBehaviour
{
    [Tooltip("Characters that say their battle-start line only when they first move (not on their first turn).")]
    public List<UnitData> battleStartOnFirstMove = new List<UnitData>();

    static readonly List<BattleVoiceRules> _active = new List<BattleVoiceRules>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => _active.Clear();

    void OnEnable() { if (!_active.Contains(this)) _active.Add(this); }
    void OnDisable() => _active.Remove(this);

    public static bool WaitsForFirstMove(Unit unit)
    {
        if (unit == null || unit.Data == null) return false;
        foreach (var r in _active)
        {
            if (r == null) continue;
            foreach (var d in r.battleStartOnFirstMove)
                if (d != null && (d == unit.Data || (!string.IsNullOrEmpty(d.UnitName) && d.UnitName == unit.Data.UnitName)))
                    return true;
        }
        return false;
    }
}
