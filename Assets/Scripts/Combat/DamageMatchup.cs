using UnityEngine;

/// <summary>What a hit is made with: blades cut, points pierce, maces and hammers crush.</summary>
public enum DamageKind { Slashing, Piercing, Bludgeoning }

/// <summary>How much armor the target wears (None = cloth, fur, skin).</summary>
public enum ArmorKind { None, Light, Medium, Heavy }

/// <summary>
/// The damage type against armor type rule:
///   - Slashing: +30% damage against no / light armor, -30% against heavy armor;
///   - Piercing: ignores 30% of the target's Defense (good against medium armor);
///   - Bludgeoning: +30% damage against heavy armor, but -20% hit chance against no / light armor (agile targets).
/// </summary>
public static class DamageMatchup
{
    public static float DamageMultiplier(DamageKind d, ArmorKind a)
    {
        switch (d)
        {
            case DamageKind.Slashing: return a == ArmorKind.Heavy ? 0.7f : (a == ArmorKind.None || a == ArmorKind.Light) ? 1.3f : 1f;
            case DamageKind.Bludgeoning: return a == ArmorKind.Heavy ? 1.3f : 1f;
            default: return 1f;
        }
    }

    /// <summary>Part of the target's Defense that does not count (0..1).</summary>
    public static float DefenseIgnored(DamageKind d) => d == DamageKind.Piercing ? 0.3f : 0f;

    /// <summary>Hit chance change in %.</summary>
    public static int HitModifier(DamageKind d, ArmorKind a) =>
        d == DamageKind.Bludgeoning && (a == ArmorKind.None || a == ArmorKind.Light) ? -20 : 0;

    static readonly LocalizedText Slash = new LocalizedText("Slashing", "Corte");
    static readonly LocalizedText Pierce = new LocalizedText("Piercing", "Perfuração");
    static readonly LocalizedText Blunt = new LocalizedText("Bludgeoning", "Impacto");
    static readonly LocalizedText NoArmor = new LocalizedText("no armor", "sem armadura");
    static readonly LocalizedText LightArmor = new LocalizedText("light armor", "armadura leve");
    static readonly LocalizedText MediumArmor = new LocalizedText("medium armor", "armadura média");
    static readonly LocalizedText HeavyArmor = new LocalizedText("heavy armor", "armadura pesada");
    static readonly LocalizedText Vs = new LocalizedText("vs", "vs");
    static readonly LocalizedText IgnoresDef = new LocalizedText("ignores 30% DEF", "ignora 30% DEF");

    public static string Name(DamageKind d) => (d == DamageKind.Slashing ? Slash : d == DamageKind.Piercing ? Pierce : Blunt).Current;
    public static string Name(ArmorKind a) =>
        (a == ArmorKind.None ? NoArmor : a == ArmorKind.Light ? LightArmor : a == ArmorKind.Medium ? MediumArmor : HeavyArmor).Current;

    /// <summary>"Slashing vs heavy armor" (for the combat preview).</summary>
    public static string Label(DamageKind d, ArmorKind a) => Name(d) + " " + Vs.Current + " " + Name(a);
    public static string PierceLabel() => Name(DamageKind.Piercing) + ": " + IgnoresDef.Current;

    public static bool TryParse(string s, out DamageKind d) { d = DamageKind.Slashing; return !string.IsNullOrEmpty(s) && System.Enum.TryParse(s, true, out d); }
    public static bool TryParse(string s, out ArmorKind a) { a = ArmorKind.None; return !string.IsNullOrEmpty(s) && System.Enum.TryParse(s, true, out a); }
}
