using System.Collections.Generic;
using UnityEngine;

public class CombatPrediction
{
    public bool CanExecute { get; }

    public int Attack { get; }
    public int Defense { get; }

    /// <summary>The whole attack's damage range (a skill: every hit together) - what the preview shows.</summary>
    public int MinDamage { get; }
    public int MaxDamage { get; }

    /// <summary>One hit's range (a skill's Damage Multiplier included) and how many hits (AbilityData.Hits).
    /// The real attack draws one value in this range and deals it on each hit.</summary>
    public int HitMinDamage { get; set; }
    public int HitMaxDamage { get; set; }
    public int Hits { get; set; } = 1;
    public int CritDamage => Mathf.RoundToInt(MaxDamage * 1.5f);

    public int Accuracy { get; }
    public int Avoid { get; }

    public float HitChance { get; }
    public float CritChance { get; }

    public HPGaugeState AttackerGauge { get; }
    public HPGaugeState DefenderGauge { get; }

    public SPGaugeState AttackerSPGauge { get; }
    public SPGaugeState DefenderSPGauge { get; }

    public IReadOnlyList<CombatModifier> Modifiers => modifiers;

    private readonly List<CombatModifier> modifiers = new();

    public CombatPrediction(
        bool canExecute,
        int attack,
        int defense,
        int minDamage,
        int maxDamage,
        int accuracy,
        int avoid,
        float hitChance,
        float critChance,
        HPGaugeState attackerGauge,
        HPGaugeState defenderGauge,
        SPGaugeState attackerSPGauge,
        SPGaugeState defenderSPGauge)
    {
        CanExecute = canExecute;

        Attack = attack;
        Defense = defense;

        MinDamage = minDamage;
        MaxDamage = maxDamage;
        HitMinDamage = minDamage;
        HitMaxDamage = maxDamage;

        Accuracy = accuracy;
        Avoid = avoid;

        HitChance = hitChance;
        CritChance = critChance;

        AttackerGauge = attackerGauge;
        DefenderGauge = defenderGauge;

        AttackerSPGauge = attackerSPGauge;
        DefenderSPGauge = defenderSPGauge;
    }

    public void AddModifier(CombatModifier modifier)
    {
        modifiers.Add(modifier);
    }
}