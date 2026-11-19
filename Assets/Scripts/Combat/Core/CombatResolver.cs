using System.Collections.Generic;
using UnityEngine;

public class CombatResolver
{
    public const int MinHitChance = 60;
    public const int MaxHitChance = 99;

    public CombatPrediction Resolve(
        CombatContext context,
        List<CombatModifier> modifiers)
    {
        int finalAttack = context.Attack;
        int finalDefense = context.Defense;

        int finalAccuracy = context.Accuracy;
        int finalAvoid = context.Avoid;
        int finalCrit = context.Crit;
        int damagePercent = 0;                 // DamagePercent modifiers (flanking), applied after Defense

        foreach (CombatModifier modifier in modifiers)
        {
            // Passamos o 'context' para que o modificador possa avaliar o ambiente
            ApplyModifier(
                context, 
                modifier,
                ref finalAttack,
                ref finalDefense,
                ref finalAccuracy,
                ref finalAvoid
            );

            if (modifier.Type == CombatModifierType.CriticalChance)
                finalCrit += modifier.GetContextualValue(context);
            if (modifier.Type == CombatModifierType.DamagePercent)
                damagePercent += modifier.GetContextualValue(context);
        }

        // Damage type against armor type (DamageMatchup): piercing ignores part of the Defense,
        // slashing / bludgeoning change the damage, bludgeoning is less precise against agile targets
        DamageKind dk = context.Attacker != null && context.Attacker.Data != null ? context.Attacker.Data.AttackDamageType : DamageKind.Slashing;
        ArmorKind ak = context.Defender != null && context.Defender.Data != null ? context.Defender.Data.ArmorType : ArmorKind.None;
        int effectiveDefense = finalDefense - Mathf.RoundToInt(finalDefense * DamageMatchup.DefenseIgnored(dk));
        float typeMultiplier = DamageMatchup.DamageMultiplier(dk, ak);
        int typeHit = DamageMatchup.HitModifier(dk, ak);

        // Damage = attack - defense, plus the attacker's weapon range (a value from min to max is drawn on each hit)
        int baseDamage = finalAttack - effectiveDefense;
        int wMin = 0, wMax = 0;
        if (context.Attacker != null && context.Attacker.Data != null)
        {
            wMin = context.Attacker.Data.WeaponDamageMin;
            wMax = context.Attacker.Data.WeaponDamageMax;
        }
        // % bonuses on the final damage (flanking): after Defense, so they scale the damage and not the Attack stat
        float percentMultiplier = Mathf.Max(0f, 1f + damagePercent / 100f);
        int minDamage = Mathf.Max(Mathf.RoundToInt((baseDamage + wMin) * typeMultiplier * percentMultiplier), 1);
        int maxDamage = Mathf.Max(Mathf.RoundToInt((baseDamage + wMax) * typeMultiplier * percentMultiplier), minDamage);
        // a skill: its Damage Multiplier is PER HIT and it lands Hits times (Sneak Attack 0.7 x 2); the preview / AI
        // see the total, the attack deals the per-hit value on each hit
        int hits = 1, hitMin = minDamage, hitMax = maxDamage;
        if (context.Ability != null)
        {
            float mult = context.Ability.DamageMultiplier > 0f ? context.Ability.DamageMultiplier : 1f;
            hits = Mathf.Max(1, context.Ability.Hits);
            hitMin = Mathf.Max(1, Mathf.RoundToInt(minDamage * mult));
            hitMax = Mathf.Max(hitMin, Mathf.RoundToInt(maxDamage * mult));
            minDamage = hitMin * hits;
            maxDamage = hitMax * hits;
        }
        int finalCritChance = Mathf.Clamp(finalCrit, 0, 100);

        // hit chance: never below MinHitChance (missing too often is no fun), never a sure hit
        int finalHitChance = Mathf.Clamp(
            finalAccuracy - finalAvoid + typeHit,
            MinHitChance,
            MaxHitChance
        );

        // -------------------------
        // HP Prediction
        // -------------------------

        HPGaugeState attackerGauge =
            new HPGaugeState(
                context.Attacker.CurrentHP,
                context.Attacker.Data.MaxHP,
                0
            );

        HPGaugeState defenderGauge =
            new HPGaugeState(
                context.Defender.CurrentHP,
                context.Defender.Data.MaxHP,
                maxDamage // showing max potential damage
            );

        // -------------------------
        // SP Prediction
        // -------------------------

        SPGaugeState attackerSPGauge =
            new SPGaugeState(
                context.Attacker.CurrentSP,
                context.Attacker.Data.MaxSP,
                0
            );

        SPGaugeState defenderSPGauge =
            new SPGaugeState(
                context.Defender.CurrentSP,
                context.Defender.Data.MaxSP,
                0
            );

        CombatPrediction prediction =
            new CombatPrediction(
                true,
                finalAttack,
                finalDefense,
                minDamage,
                maxDamage,
                finalAccuracy,
                finalAvoid,
                finalHitChance,
                finalCritChance,
                attackerGauge,
                defenderGauge,
                attackerSPGauge,
                defenderSPGauge
            );

        prediction.HitMinDamage = hitMin;
        prediction.HitMaxDamage = hitMax;
        prediction.Hits = hits;

        foreach (CombatModifier modifier in modifiers)
        {
            prediction.AddModifier(modifier);
        }

        // the matchup is listed in the preview (shown only, already counted above)
        if (!Mathf.Approximately(typeMultiplier, 1f))
            prediction.AddModifier(new CombatModifier(CombatModifierType.Damage, Mathf.RoundToInt((typeMultiplier - 1f) * 100f),
                                                      DamageMatchup.Label(dk, ak) + " (" + (typeMultiplier > 1f ? "+" : "") + Mathf.RoundToInt((typeMultiplier - 1f) * 100f) + "%)"));
        if (DamageMatchup.DefenseIgnored(dk) > 0f && finalDefense > 0)
            prediction.AddModifier(new CombatModifier(CombatModifierType.Defense, -(finalDefense - effectiveDefense), DamageMatchup.PierceLabel()));
        if (typeHit != 0)
            prediction.AddModifier(new CombatModifier(CombatModifierType.HitChance, typeHit, DamageMatchup.Label(dk, ak)));

        return prediction;
    }

    private void ApplyModifier(
        CombatContext context,
        CombatModifier modifier,
        ref int attack,
        ref int defense,
        ref int accuracy,
        ref int avoid)
    {
        // O valor base (ou dinâmico, se o modifier depender do contexto) é resolvido aqui
        int modValue = modifier.GetContextualValue(context);

        switch (modifier.Type)
        {
            case CombatModifierType.Attack:
                attack += modValue;
                break;

            case CombatModifierType.Defense:
                defense += modValue;
                break;

            case CombatModifierType.Accuracy:
                accuracy += modValue;
                break;

            case CombatModifierType.Avoid:
                avoid += modValue; 
                break;

            case CombatModifierType.Damage:
                attack += modValue;
                break;

            case CombatModifierType.HitChance:
                accuracy += modValue;
                break;
        }
    }
}