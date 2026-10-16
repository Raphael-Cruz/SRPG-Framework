using System;
using UnityEngine;

/// <summary>
/// Estrutura de Atributos Primários (Estilo D&D / Final Fantasy Tactics).
/// </summary>
[Serializable]
public struct CharacterAttributes
{
    [Tooltip("Força: afeta dano físico corpo a corpo e armas pesadas.")]
    public int Strength; // STR

    [Tooltip("Destreza: afeta precisão (Accuracy), chance de crítico e armas leves/projéteis.")]
    public int Dexterity; // DEX

    [Tooltip("Constituição: afeta MaxHP e mitigação de dano físico.")]
    public int Constitution; // CON / VIT

    [Tooltip("Inteligência: afeta MaxSP, dano mágico e afinidade elemental.")]
    public int Intelligence; // INT / MAG

    [Tooltip("Mente/Espírito: afeta poder de cura, resistência mágica e suporte.")]
    public int Mind; // MND / FAI

    [Tooltip("Agilidade: afeta esquiva (Avoid), velocidade de iniciativa (Speed) e bônus de movimento.")]
    public int Agility; // AGI

    public CharacterAttributes(int str, int dex, int con, int intel, int mnd, int agi)
    {
        Strength = str;
        Dexterity = dex;
        Constitution = con;
        Intelligence = intel;
        Mind = mnd;
        Agility = agi;
    }

    public static CharacterAttributes operator +(CharacterAttributes a, CharacterAttributes b)
    {
        return new CharacterAttributes(
            a.Strength + b.Strength,
            a.Dexterity + b.Dexterity,
            a.Constitution + b.Constitution,
            a.Intelligence + b.Intelligence,
            a.Mind + b.Mind,
            a.Agility + b.Agility
        );
    }
}
