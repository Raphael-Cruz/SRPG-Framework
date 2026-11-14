using System;
using System.Collections.Generic;
using UnityEngine;

public enum AbilityType
{
    Active,
    Passive
}

// Skills that do not use magic cost AP (Action Points, do not refill during a battle);
// magic skills cost SP (Spirit Points, regenerate a little each turn).
public enum AbilityCostType
{
    SP,
    AP
}

// Force a cost type on one skill. Auto (default) lets the game decide: magic -> SP, physical -> AP.
public enum AbilityCostOverride
{
    Auto,
    AP,
    SP
}

public enum AbilityTargetType
{
    Enemy,
    Ally,
    Self,
    Area
}

public enum AbilityDamageType
{
    Physical,
    Magical,
    None
}

/// <summary>
/// ScriptableObject que define uma habilidade de classe ou personagem no sistema STIGMATA.
/// </summary>
[CreateAssetMenu(fileName = "NewAbility", menuName = "SRPG/Classes/Ability Data")]
public class AbilityData : ScriptableObject
{
    [Header("Identidade")]
    public string AbilityName;
    public Sprite Icon;
    [TextArea(2, 4)] public string Description;

    [Header("Localização (PT / EN)")]
    public LocalizedText LocalizedName;
    public LocalizedText LocalizedDescription;

    public string GetDisplayName()
    {
        string localized = LocalizedName.Current;
        return !string.IsNullOrEmpty(localized) ? localized : AbilityName;
    }

    public string GetDescription()
    {
        string localized = LocalizedDescription.Current;
        return !string.IsNullOrEmpty(localized) ? localized : Description;
    }

    [Header("Apresentação")]
    [Tooltip("Como esta skill aparece (animação, impacto; no Battlefloor também avanço e volta). " +
             "Vazio = usa o ataque padrão da unidade.")]
    public AttackPresentation Presentation;
    [Tooltip("ON = esta skill abre o Battlefloor (palco de combate) mesmo com a batalha jogando tudo no grid. " +
             "Para skills especiais.")]
    public bool UseBattlefloor = false;

    [Header("Tipo e Alvo")]
    public AbilityType SkillType = AbilityType.Active;
    public AbilityTargetType TargetType = AbilityTargetType.Enemy;
    public AbilityDamageType DamageType = AbilityDamageType.Physical;

    [Header("Custos e Restrições")]
    [Tooltip("Auto (padrão): skills físicas gastam AP e magias gastam SP (qualquer skill de uma classe que usa magia, " +
             "ou com dano mágico/cura). Só mude se uma skill específica fugir da regra.")]
    public AbilityCostOverride CostOverride = AbilityCostOverride.Auto;
    [Tooltip("Valor do custo, pago em AP ou SP conforme a regra acima.")]
    public int SpCost = 2;
    public int Cooldown = 1;
    public int UnlockedAtLevel = 1;
    public string ChoiceGroup = "";

    [Header("Alcance e Área")]
    public int MinRange = 1;
    public int MaxRange = 1;
    public int AreaRadius = 0;

    [Header("Eficácia")]
    public float DamageMultiplier = 1.0f;
    public float HealMultiplier = 0.0f;
    public int BonusCrit = 0;
    public int Hits = 1;

    [Header("Efeitos Adicionais (Tags)")]
    [Tooltip("Lista de tags de efeitos (ex: Bleed, Taunt, BuffDEF, Stun, etc.)")]
    public List<string> Effects = new List<string>();

    public bool HasEffect(string effectTag)
    {
        if (Effects == null) return false;
        return Effects.Exists(e => string.Equals(e, effectTag, StringComparison.OrdinalIgnoreCase));
    }
}
