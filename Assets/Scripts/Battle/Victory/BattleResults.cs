using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The victory screen's numbers, worked out once when the battle is won:
///  - each party member's EXP (BattleStats: hits / kills by level gap; 10 for taking part; +20 for the MVP),
///    then its level-ups (100 EXP a level) and the skills those levels unlock;
///  - the MVP (most damage dealt, then most kills);
///  - the grade S/A/B/C from the turns taken, the damage the party took and who fell.
/// </summary>
public class BattleResults
{
    public class UnitResult
    {
        public UnitData data;
        public int levelBefore, expBefore, gained, levelAfter, expAfter;
        public bool mvp, fell;
        public readonly List<AbilityData> newSkills = new List<AbilityData>();
        /// <summary>The stats a level-up raised (label, before, after) - only those that changed.</summary>
        public readonly List<StatChange> statChanges = new List<StatChange>();
        public bool LeveledUp => levelAfter > levelBefore;
    }

    public struct StatChange { public LocalizedText label; public int before, after; }

    static readonly (LocalizedText label, System.Func<UnitData, int> get)[] Stats =
    {
        (new LocalizedText("HP", "PV"),    d => d.MaxHP),
        (new LocalizedText("AP", "AP"),    d => d.MaxAP),
        (new LocalizedText("STR", "FOR"),  d => d.Strength),
        (new LocalizedText("DEX", "DES"),  d => d.Dexterity),
        (new LocalizedText("DEF", "DEF"),  d => d.Defense),
        (new LocalizedText("RES", "RES"),  d => d.Resistance),
        (new LocalizedText("MOV", "MOV"),  d => d.MovementRange),
        (new LocalizedText("CRIT", "CRIT"), d => d.Crit),
    };

    // the character's stats at a level (its class table for that level + its own bonuses and equipment)
    static int[] StatsAt(UnitData d, int level)
    {
        int keep = d.Level;
        d.Level = level;
        var v = new int[Stats.Length];
        for (int i = 0; i < Stats.Length; i++) v[i] = Stats[i].get(d);
        d.Level = keep;
        return v;
    }

    // 100 EXP per level; anyone who took part but landed no blow gets 10; the MVP gets +20; level cap 99
    public const int ExpPerLevel = 100, ParticipationExp = 10, MvpBonusExp = 20, MaxLevel = 99;

    public readonly List<UnitResult> units = new List<UnitResult>();
    public int turns, gold;
    public readonly List<string> items = new List<string>();
    public string grade = "C";
    public int score;
    public UnitData mvp;

    public static BattleResults Compute()
    {
        var r = new BattleResults();
        r.turns = TurnManager.Instance != null ? Mathf.Max(1, TurnManager.Instance.RoundNumber) : 1;
        r.gold = BattleRewards.Gold;
        r.items.AddRange(BattleRewards.Items);

        // MVP: most damage dealt (then kills) among the party
        BattleStats.Entry best = null;
        foreach (UnitData d in BattleStats.Party)
        {
            BattleStats.Entry e = BattleStats.For(d);
            if (e == null || e.damageDealt <= 0) continue;
            if (e.unit == null || !e.unit.IsAlive) continue;       // the MVP is one who is still standing
            if (best == null || e.damageDealt > best.damageDealt || (e.damageDealt == best.damageDealt && e.kills > best.kills)) best = e;
        }
        r.mvp = best != null ? best.data : null;

        int fallen = 0;
        foreach (UnitData d in BattleStats.Party)
        {
            BattleStats.Entry e = BattleStats.For(d);
            var u = new UnitResult { data = d, levelBefore = d.Level, expBefore = UnitProgress.GetExp(d) };
            u.fell = e == null || e.unit == null || !e.unit.IsAlive;
            if (u.fell) fallen++;
            int gained = e != null ? e.exp : 0;
            if (gained <= 0) gained = ParticipationExp;
            u.mvp = d == r.mvp;
            if (u.mvp) gained += MvpBonusExp;
            if (BattleManager.Instance != null) gained += Mathf.Max(0, BattleManager.Instance.victoryBonusExp);   // the battle's bonus for winning
            if (u.fell) gained = 0;         // fell in the battle (knocked out or dead): no EXP for it
            u.gained = gained;

            // levels: 100 EXP each; the skills each new level unlocks
            int level = u.levelBefore, exp = u.expBefore + gained;
            List<AbilityData> had = d.GetAbilities(level);
            while (exp >= ExpPerLevel && level < MaxLevel) { exp -= ExpPerLevel; level++; }
            if (level >= MaxLevel) { level = MaxLevel; exp = 0; }
            u.levelAfter = level; u.expAfter = exp;
            if (level > u.levelBefore)
            {
                foreach (AbilityData a in d.GetAbilities(level))
                    if (!had.Contains(a) && a.SkillType == AbilityType.Active) u.newSkills.Add(a);
                int[] before = StatsAt(d, u.levelBefore), after = StatsAt(d, level);
                for (int i = 0; i < Stats.Length; i++)
                    if (after[i] != before[i]) u.statChanges.Add(new StatChange { label = Stats[i].label, before = before[i], after = after[i] });
            }
            r.units.Add(u);
        }

        // grade: 100, minus turns over par, minus the share of the party's HP lost, minus each fallen member
        int par = 2 + Mathf.CeilToInt(BattleStats.EnemiesAtStart * 0.75f);
        float hpLost = BattleStats.PartyMaxHP > 0 ? BattleStats.DamageTaken / (float)BattleStats.PartyMaxHP : 0f;
        r.score = Mathf.Clamp(100 - 6 * Mathf.Max(0, r.turns - par) - Mathf.RoundToInt(40f * Mathf.Clamp01(hpLost)) - 20 * fallen, 0, 100);
        r.grade = r.score >= 90 ? "S" : r.score >= 75 ? "A" : r.score >= 55 ? "B" : "C";
        return r;
    }

    /// <summary>Writes the new levels / EXP into the characters (UnitProgress).</summary>
    public void Apply()
    {
        foreach (UnitResult u in units) UnitProgress.Set(u.data, u.levelAfter, u.expAfter);
    }
}
