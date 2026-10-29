using System;
using System.Collections.Generic;
using UnityEngine;

public enum StatusEffectType
{
    Bleed,
    Burn,
    Poison,
    Stun,
    Root,
    Taunt,
    BuffDEF,
    BuffRES,
    BuffDamage,
    BuffCrit,
    DefDown,
    MovDown,
    AccDown
}

[Serializable]
public class ActiveStatusEffect
{
    public string Name;
    public StatusEffectType Type;
    public int RemainingTurns;
    public int Intensity;
    public Unit Source;

    public ActiveStatusEffect(string name, StatusEffectType type, int turns, int intensity, Unit source)
    {
        Name = name;
        Type = type;
        RemainingTurns = turns;
        Intensity = intensity;
        Source = source;
    }
}

/// <summary>
/// Gerencia os efeitos de status ativos (DoTs, Buffs, Debuffs, Stun, Taunt) em uma unidade.
/// </summary>
public class UnitStatusController : MonoBehaviour
{
    private Unit unit;
    private readonly List<ActiveStatusEffect> activeEffects = new List<ActiveStatusEffect>();

    public IReadOnlyList<ActiveStatusEffect> ActiveEffects => activeEffects;

    // Raised when an effect is applied/renewed (true) or ends (false).
    // Used by the floating popups and the status icons over the unit.
    public static event Action<Unit, ActiveStatusEffect, bool> AnyEffectChanged;
    public event Action Changed;

    private void NotifyChanged(ActiveStatusEffect effect, bool applied)
    {
        AnyEffectChanged?.Invoke(unit, effect, applied);
        Changed?.Invoke();
    }

    // Movement change from effects such as MovDown (negative).
    public int MovementBonus
    {
        get
        {
            int bonus = 0;
            foreach (ActiveStatusEffect e in activeEffects)
                if (e.Type == StatusEffectType.MovDown) bonus -= Mathf.Abs(e.Intensity);
            return bonus;
        }
    }

    public bool IsStunned => HasEffect(StatusEffectType.Stun);
    public bool IsRooted => HasEffect(StatusEffectType.Root);
    public Unit TauntTarget => GetSourceForEffect(StatusEffectType.Taunt);

    private void Awake()
    {
        unit = GetComponent<Unit>();
    }

    public void ApplyEffect(string name, StatusEffectType type, int durationTurns, int intensity, Unit source = null)
    {
        // Se já tiver um efeito do mesmo tipo, renova a duração
        var existing = activeEffects.Find(e => e.Type == type);
        if (existing != null)
        {
            existing.RemainingTurns = Mathf.Max(existing.RemainingTurns, durationTurns);
            existing.Intensity = Mathf.Max(existing.Intensity, intensity);
            Debug.Log($"[Status] {unit.name}: Efeito '{name}' renovado para {existing.RemainingTurns} turnos.");
            NotifyChanged(existing, true);
            return;
        }

        ActiveStatusEffect newEffect = new ActiveStatusEffect(name, type, durationTurns, intensity, source);
        activeEffects.Add(newEffect);
        Debug.Log($"[Status] {unit.name}: Aplicado efeito '{name}' ({type}) por {durationTurns} turnos!");

        // Se for buff/debuff de atributos, aplica no sistema de CombatModifiers
        ApplyModifierForStatus(newEffect, true);
        NotifyChanged(newEffect, true);
    }

    /// <summary>
    /// Processa o início do turno da unidade (DoTs, redução de duração, expiração).
    /// </summary>
    public void ProcessTurnStart()
    {
        for (int i = activeEffects.Count - 1; i >= 0; i--)
        {
            var eff = activeEffects[i];

            // 1. Aplica efeitos contínuos de início de turno (DoTs)
            switch (eff.Type)
            {
                case StatusEffectType.Bleed:
                case StatusEffectType.Burn:
                case StatusEffectType.Poison:
                    int dotDamage = Mathf.Max(1, eff.Intensity);
                    Debug.Log($"[Status] {unit.name} sofre {dotDamage} de dano por {eff.Type}!");
                    unit.TakeDamage(dotDamage);
                    break;
            }

            // 2. Reduz duração
            eff.RemainingTurns--;

            // 3. Remove se expirou
            if (eff.RemainingTurns <= 0)
            {
                Debug.Log($"[Status] {unit.name}: Efeito '{eff.Name}' expirou.");
                ApplyModifierForStatus(eff, false);
                activeEffects.RemoveAt(i);
                NotifyChanged(eff, false);
            }
            else
            {
                Changed?.Invoke(); // remaining turns changed
            }
        }

        // Se estiver com Stun, perde a ação e o movimento imediatamente
        if (IsStunned && unit.IsAlive)
        {
            Debug.Log($"[Status] {unit.name} está ATORDOADO (Stun) e perde o turno!");
            unit.MoveUsed();
            unit.ActionUsed();
        }
    }

    public void RemoveDebuffs(int count = 1)
    {
        int removed = 0;
        for (int i = activeEffects.Count - 1; i >= 0; i--)
        {
            if (IsDebuff(activeEffects[i].Type))
            {
                ApplyModifierForStatus(activeEffects[i], false);
                ActiveStatusEffect gone = activeEffects[i];
                activeEffects.RemoveAt(i);
                NotifyChanged(gone, false);
                removed++;
                if (removed >= count) break;
            }
        }
    }

    public bool HasEffect(StatusEffectType type)
    {
        return activeEffects.Exists(e => e.Type == type);
    }

    private Unit GetSourceForEffect(StatusEffectType type)
    {
        var eff = activeEffects.Find(e => e.Type == type);
        return eff != null ? eff.Source : null;
    }

    private bool IsDebuff(StatusEffectType type)
    {
        return type == StatusEffectType.Bleed ||
               type == StatusEffectType.Burn ||
               type == StatusEffectType.Poison ||
               type == StatusEffectType.Stun ||
               type == StatusEffectType.Root ||
               type == StatusEffectType.Taunt ||
               type == StatusEffectType.DefDown ||
               type == StatusEffectType.MovDown ||
               type == StatusEffectType.AccDown;
    }

    private void ApplyModifierForStatus(ActiveStatusEffect eff, bool add)
    {
        if (unit == null) return;

        CombatModifierType modType;
        int value = eff.Intensity;

        switch (eff.Type)
        {
            case StatusEffectType.BuffDEF:
                modType = CombatModifierType.Defense;
                break;
            case StatusEffectType.DefDown:
                modType = CombatModifierType.Defense;
                value = -Mathf.Abs(value);
                break;
            case StatusEffectType.BuffDamage:
                modType = CombatModifierType.Damage;
                break;
            case StatusEffectType.BuffCrit:
                modType = CombatModifierType.CriticalChance;
                break;
            case StatusEffectType.AccDown:
                modType = CombatModifierType.Accuracy;
                value = -Mathf.Abs(value);
                break;
            default:
                return;
        }

        string modName = $"Status_{eff.Type}";

        if (add)
        {
            unit.ActiveModifiers.Add(new CombatModifier(modType, value, eff.Name, value > 0 ? $"+{value}" : $"{value}"));
        }
        else
        {
            unit.ActiveModifiers.RemoveAll(m => m.Source == eff.Name);
        }
    }
}
