using System.Collections.Generic;

public class CombatSimulator
{
    private readonly List<ICombatFactProvider> factProviders;
    private readonly List<ICombatEvaluator> evaluators;

    private readonly CombatResolver resolver;

    public CombatSimulator(
        List<ICombatFactProvider> factProviders,
        List<ICombatEvaluator> evaluators,
        CombatResolver resolver)
    {
        this.factProviders = factProviders;
        this.evaluators = evaluators;
        this.resolver = resolver;
    }

    public CombatPrediction Simulate(
        CombatContext context)
    {
        CombatFacts facts = new CombatFacts();

        // Step 1:
        // Gather information about the battlefield.
        foreach (ICombatFactProvider provider in factProviders)
        {
            provider.ProvideFacts(
                context,
                facts
            );
        }

        // Step 2:
        // Convert facts into gameplay modifiers.
        List<CombatModifier> modifiers =
            new List<CombatModifier>();

        foreach (ICombatEvaluator evaluator in evaluators)
        {
            CombatModifier modifier =
                evaluator.Evaluate(
                    context,
                    facts
                );

            if (modifier != null)
            {
                modifiers.Add(modifier);
            }
        }

        // Step 2b:
        // Modifiers carried by the units themselves (terrain, buffs, debuffs).
        AddUnitModifiers(context, modifiers);
        AddAbilityModifiers(context, modifiers);

        // Step 3:
        // Produce the predicted outcome.
        return resolver.Resolve(
            context,
            modifiers
        );
    }

    // The skill used for this attack: its hit / crit changes (listed in the preview under the skill's name).
    private static void AddAbilityModifiers(CombatContext context, List<CombatModifier> into)
    {
        AbilityData a = context.Ability;
        if (a == null) return;
        string label = a.GetDisplayName();
        if (a.BonusHit != 0)
            into.Add(new CombatModifier(CombatModifierType.HitChance, a.BonusHit, label, (a.BonusHit > 0 ? "+" : "") + a.BonusHit + "%"));
        if (a.BonusCrit != 0)
            into.Add(new CombatModifier(CombatModifierType.CriticalChance, a.BonusCrit, label, (a.BonusCrit > 0 ? "+" : "") + a.BonusCrit + "%"));
    }

    // The attacker's offensive modifiers and the defender's defensive ones apply
    // to this fight; the opposite (attacker's Defense, defender's Damage) do not.
    private static void AddUnitModifiers(CombatContext context, List<CombatModifier> into)
    {
        if (context.Attacker != null && context.Attacker.ActiveModifiers != null)
        {
            foreach (CombatModifier m in context.Attacker.ActiveModifiers)
            {
                if (m == null) continue;

                switch (m.Type)
                {
                    case CombatModifierType.Attack:
                    case CombatModifierType.Damage:
                    case CombatModifierType.Accuracy:
                    case CombatModifierType.HitChance:
                    case CombatModifierType.CriticalChance:
                        into.Add(m);
                        break;
                }
            }
        }

        if (context.Defender != null && context.Defender.ActiveModifiers != null)
        {
            foreach (CombatModifier m in context.Defender.ActiveModifiers)
            {
                if (m == null) continue;

                switch (m.Type)
                {
                    case CombatModifierType.Defense:
                    case CombatModifierType.Avoid:
                        into.Add(m);
                        break;
                }
            }
        }
    }
}