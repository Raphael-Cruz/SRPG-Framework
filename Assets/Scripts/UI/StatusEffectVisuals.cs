using UnityEngine;

// Names (English + Portuguese), short icon labels and colors for every status
// effect. Used by the floating popups and by the icons over the units.
public static class StatusEffectVisuals
{
    public static readonly Color BuffColor = new Color(0.45f, 0.95f, 0.5f);
    public static readonly Color DebuffColor = new Color(1f, 0.4f, 0.4f);

    public static bool IsDebuff(StatusEffectType type)
    {
        switch (type)
        {
            case StatusEffectType.BuffDEF:
            case StatusEffectType.BuffRES:
            case StatusEffectType.BuffDamage:
            case StatusEffectType.BuffCrit:
                return false;
            default:
                return true;
        }
    }

    public static Color ColorFor(StatusEffectType type)
    {
        return IsDebuff(type) ? DebuffColor : BuffColor;
    }

    public static string DisplayName(StatusEffectType type)
    {
        return Name(type).Current;
    }

    // Two-letter label drawn on the icon when there is no sprite for it.
    public static string Abbreviation(StatusEffectType type)
    {
        switch (type)
        {
            case StatusEffectType.Bleed:      return "BL";
            case StatusEffectType.Burn:       return "BR";
            case StatusEffectType.Poison:     return "PS";
            case StatusEffectType.Stun:       return "ST";
            case StatusEffectType.Root:       return "RT";
            case StatusEffectType.Taunt:      return "TN";
            case StatusEffectType.BuffDEF:    return "D+";
            case StatusEffectType.BuffRES:    return "R+";
            case StatusEffectType.BuffDamage: return "A+";
            case StatusEffectType.BuffCrit:   return "C+";
            case StatusEffectType.DefDown:    return "D-";
            case StatusEffectType.MovDown:    return "M-";
            case StatusEffectType.AccDown:    return "P-";
            default:                          return "?";
        }
    }

    private static LocalizedText Name(StatusEffectType type)
    {
        switch (type)
        {
            case StatusEffectType.Bleed:      return new LocalizedText("Bleeding", "Sangramento");
            case StatusEffectType.Burn:       return new LocalizedText("Burning", "Queimadura");
            case StatusEffectType.Poison:     return new LocalizedText("Poisoned", "Envenenado");
            case StatusEffectType.Stun:       return new LocalizedText("Stunned", "Atordoado");
            case StatusEffectType.Root:       return new LocalizedText("Rooted", "Imobilizado");
            case StatusEffectType.Taunt:      return new LocalizedText("Taunted", "Provocado");
            case StatusEffectType.BuffDEF:    return new LocalizedText("DEF Up", "DEF Aumentada");
            case StatusEffectType.BuffRES:    return new LocalizedText("RES Up", "RES Aumentada");
            case StatusEffectType.BuffDamage: return new LocalizedText("Damage Up", "Dano Aumentado");
            case StatusEffectType.BuffCrit:   return new LocalizedText("Crit Up", "Crítico Aumentado");
            case StatusEffectType.DefDown:    return new LocalizedText("DEF Down", "DEF Reduzida");
            case StatusEffectType.MovDown:    return new LocalizedText("MOV Down", "MOV Reduzido");
            case StatusEffectType.AccDown:    return new LocalizedText("Accuracy Down", "Precisão Reduzida");
            default:                          return new LocalizedText(type.ToString(), type.ToString());
        }
    }
}
