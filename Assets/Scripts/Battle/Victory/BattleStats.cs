using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What happened in the battle, for the victory screen: per unit the damage it dealt, its hits and kills and the
/// EXP those earned (each scaled by the level gap), the damage the party took, how many enemies there were.
/// Filled by CombatSystem / AreaSkillRunner (RecordHit) and Unit.AnyDamaged; reset when a battle starts.
/// </summary>
public static class BattleStats
{
    public class Entry
    {
        public Unit unit;                 // null once it fell and was removed
        public UnitData data;
        public int damageDealt, hits, kills, exp;
    }

    static readonly Dictionary<Unit, Entry> _byUnit = new Dictionary<Unit, Entry>();
    public static int DamageTaken { get; private set; }        // by the player's party
    public static int EnemiesAtStart { get; private set; }
    public static int PartyMaxHP { get; private set; }
    /// <summary>The player's characters that started the battle (they stay listed even if they fell).</summary>
    public static readonly List<UnitData> Party = new List<UnitData>();
    static readonly Dictionary<UnitData, Entry> _byData = new Dictionary<UnitData, Entry>();

    // EXP rules (2026-11-19): a hit 10, a kill 30, each +-3 per level of difference (enemy - unit)
    public const int ExpPerHit = 10, ExpPerKill = 30, ExpPerLevelGap = 3, ExpMinHit = 1, ExpMinKill = 5;

    static bool _listening;

    public static void Reset()
    {
        _byUnit.Clear(); _byData.Clear(); Party.Clear();
        DamageTaken = 0; EnemiesAtStart = 0; PartyMaxHP = 0;
        if (InitiativeOrderSystem.Instance != null)
            foreach (Unit u in InitiativeOrderSystem.Instance.AllUnits)
            {
                if (u == null || u.Data == null) continue;
                if (u.Team == UnitTeam.Enemy) EnemiesAtStart++;
                else if (u.Team == UnitTeam.Player) { PartyMaxHP += u.Data.MaxHP; if (!Party.Contains(u.Data)) Party.Add(u.Data); For(u); }
            }
        if (!_listening) { Unit.AnyDamaged += OnAnyDamaged; _listening = true; }
    }

    static void OnAnyDamaged(Unit target, int amount, bool crit)
    {
        if (target != null && target.Team == UnitTeam.Player) DamageTaken += Mathf.Max(0, amount);
    }

    public static Entry For(Unit u)
    {
        if (u == null) return null;
        if (!_byUnit.TryGetValue(u, out Entry e))
        {
            if (u.Data == null || !_byData.TryGetValue(u.Data, out e)) e = new Entry { unit = u, data = u.Data };
            _byUnit[u] = e;
            if (u.Data != null) _byData[u.Data] = e;
        }
        return e;
    }

    /// <summary>The entry of a character (by its sheet), or null.</summary>
    public static Entry For(UnitData d) { return d != null && _byData.TryGetValue(d, out Entry e) ? e : null; }

    /// <summary>A blow landed: who dealt it, on whom, how much, and whether the target fell.</summary>
    public static void RecordHit(Unit attacker, Unit target, int damage, bool killed)
    {
        if (attacker == null || target == null || attacker.Team == target.Team) return;
        Entry e = For(attacker);
        e.damageDealt += Mathf.Max(0, damage);
        e.hits++;
        int gap = (target.Data != null ? target.Data.Level : 1) - (attacker.Data != null ? attacker.Data.Level : 1);
        e.exp += Mathf.Max(ExpMinHit, ExpPerHit + ExpPerLevelGap * gap);
        if (killed)
        {
            e.kills++;
            e.exp += Mathf.Max(ExpMinKill, ExpPerKill + ExpPerLevelGap * gap);
            if (target.Team == UnitTeam.Enemy) BattleRewards.RollDrops(target);   // its drops
        }
    }

    public static IEnumerable<Entry> All => _byData.Values;
}
