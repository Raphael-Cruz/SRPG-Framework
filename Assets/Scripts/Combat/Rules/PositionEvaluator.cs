using UnityEngine;

public class PositionEvaluator : ICombatEvaluator
{
    public const int OppositeFlankPercent = 30;   // enemy between two allies, on opposite sides
    public const int SideFlankPercent = 15;       // enemy touched by two allies, not opposite

    public CombatModifier Evaluate(CombatContext context, CombatFacts facts)
    {
        // FLANKING OPOSTO: +75% de dano base (ou multiplicador no resolver), para simplicidade
        // vamos aplicar um bonus flat massivo se o ataque base for pequeno, ou tentar simular um multiplicador.
        // O Modifier do jogo suporta valores absolutos atualmente. Para simular multiplicador,
        // calcularíamos o bonus baseado no contexto.Attack.
        // Flanking (2026-11-19): a TACTICAL bonus, not a fight decider - a % on the final damage, after Defense
        // (it used to add 75% / 25% of the Attack stat before Defense: ~2.75x the damage, ~4x with a crit).
        // A crit still multiplies on top: Opposite + crit = 1.30 x 1.5 = ~1.95x.
        if (facts.Has("IsFlankedOpposite"))
            return new CombatModifier(CombatModifierType.DamagePercent, OppositeFlankPercent, "Opposite Flank", "x1.30");

        if (facts.Has("IsFlankedSide"))
            return new CombatModifier(CombatModifierType.DamagePercent, SideFlankPercent, "Side Flank", "x1.15");

        return null;
    }
}

