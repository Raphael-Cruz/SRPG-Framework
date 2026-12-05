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
        public int damageDealt, hits, kills, exp, healed, heals;
        /// <summary>Fell in the battle: knocked out (Rookie / a battle where nobody dies: back after it) or dead (Veteran).</summary>
        public bool knockedOut, died;
    }

    static readonly Dictionary<Unit, Entry> _byUnit = new Dictionary<Unit, Entry>();
    public static int DamageTaken { get; private set; }        // by the player's party
    public static int EnemiesAtStart { get; private set; }
    public static int PartyMaxHP { get; private set; }
    /// <summary>The player's characters that started the battle (they stay listed even if they fell).</summary>
    public static readonly List<UnitData> Party = new List<UnitData>();
    static readonly Dictionary<UnitData, Entry> _byData = new Dictionary<UnitData, Entry>();

    // EXP rules (tuned 2026-11-21; 100 EXP = 1 level, BattleResults.ExpPerLevel):
    //  - each blow that lands: 10, +-3 per level the enemy is above / below the unit, between 1 and 30
    //  - a kill adds 30 on top, +-8 per level of difference, between 5 and 100 (beating a stronger enemy pays well;
    //    farming weaker ones pays almost nothing)
    //  Same level: hit 10, hit + kill 40. A unit that lands ~3 blows and 1 kill gets ~60 (+20 as MVP): about one level
    //  every two battles for the front line, a bit slower for the others.
    //  - a healer (Einer) is not a fighter: each heal SKILL on an ally pays 1 EXP per 2 HP it really restored, between
    //    2 and 30 (healing someone at full HP pays nothing; items pay nothing - anyone can drink a potion).
    //    A ~20 HP heal = 10 EXP, like a blow.
    public const float ExpPerHealedHP = 0.5f; public const int ExpMinHeal = 2, ExpMaxHeal = 30;
    public const int ExpPerHit = 10, ExpPerKill = 30, ExpHitPerLevelGap = 3, ExpKillPerLevelGap = 8;
    public const int ExpMinHit = 1, ExpMaxHit = 30, ExpMinKill = 5, ExpMaxKill = 100;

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
        e.exp += Mathf.Clamp(ExpPerHit + ExpHitPerLevelGap * gap, ExpMinHit, ExpMaxHit);
        if (killed)
        {
            e.kills++;
            e.exp += Mathf.Clamp(ExpPerKill + ExpKillPerLevelGap * gap, ExpMinKill, ExpMaxKill);
            if (target.Team == UnitTeam.Enemy) BattleRewards.RollDrops(target);   // its drops
        }
    }

    /// <summary>A heal skill restored 'restored' HP to an ally (CurrentHP after - before): the healer earns EXP for it.</summary>
    public static void RecordHeal(Unit healer, Unit target, int restored)
    {
        if (healer == null || target == null || restored <= 0 || healer.Team == UnitTeam.Enemy || target.Team == UnitTeam.Enemy) return;
        Entry e = For(healer);
        e.healed += restored;
        e.heals++;
        e.exp += Mathf.Clamp(Mathf.RoundToInt(restored * ExpPerHealedHP), ExpMinHeal, ExpMaxHeal);
    }

    /// <summary>A party member fell: knocked out (it only withdrew) or dead for good.</summary>
    public static void RecordFall(Unit unit, bool withdrew)
    {
        if (unit == null || !GameDifficulty.IsPartyCharacter(unit)) return;
        Entry e = For(unit);
        if (withdrew) e.knockedOut = true; else e.died = true;
    }

    public static IEnumerable<Entry> All => _byData.Values;
}
