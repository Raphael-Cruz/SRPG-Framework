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

/// <summary>Shape of an area skill around the tile the player aims at.</summary>
public enum AreaShape
{
    Diamond,   // grid distance (steps): radius 1 = a plus sign of 5 tiles
    Square     // radius 1 = the 3x3 square of 9 tiles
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
    public SkillPresentation Presentation;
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
    [Tooltip("Level at which the character gets this skill - for the class's skills AND for a character's own skills " +
             "(UnitData > Bonus Abilities). Check the result in the character's 'Skills at this level' list.")]
    public int UnlockedAtLevel = 1;
    public string ChoiceGroup = "";

    [Header("Alcance e Área")]
    public int MinRange = 1;
    public int MaxRange = 1;
    [Tooltip("Area skills (Target Type = Area): radius around the aimed tile (0 = only that tile).")]
    public int AreaRadius = 0;
    [Tooltip("Area skills: Diamond = by steps (radius 1 = 5 tiles), Square = radius 1 is the 3x3 square.")]
    public AreaShape AreaShape = AreaShape.Diamond;
    [Tooltip("Area skills: also hits the user's allies standing inside (friendly fire).")]
    public bool AffectsAllies = false;
    [Tooltip("Area skills: what the ground becomes where it lands (e.g. burning ground). Empty = nothing stays.")]
    public GroundEffect GroundEffect;

    /// <summary>A skill aimed at a TILE that hits everyone inside its area.</summary>
    public bool IsArea => SkillType == AbilityType.Active && TargetType == AbilityTargetType.Area;

    [Header("Eficácia")]
    public float DamageMultiplier = 1.0f;
    public float HealMultiplier = 0.0f;
    public int BonusCrit = 0;
    [Tooltip("Muda a chance de acerto deste ataque (negativo = mais difícil de acertar). Ex.: Aimed Shot -15.")]
    public int BonusHit = 0;
    public int Hits = 1;

    [Header("Efeito de status (buff / debuff)")]
    [Tooltip("Força do efeito das tags (ex.: BuffDEF 3 = +3 DEF).")]
    public int EffectValue = 0;
    [Tooltip("Duração em turnos DO PERSONAGEM, contando o turno em que é usado: 2 = este turno + o próximo; some no início do 3º.")]
    public int EffectTurns = 0;

    [Header("Requisitos")]
    [Tooltip("Só pode ser usada com um escudo equipado (mão secundária).")]
    public bool RequiresShield = false;

    /// <summary>
    /// A buff the unit casts on itself. RULE: it does NOT use the action (the unit can still attack), but it can only be
    /// used before moving, it ends the unit's movement for the turn, and only one per turn.
    /// </summary>
    public bool IsSelfBuff => SkillType == AbilityType.Active && TargetType == AbilityTargetType.Self;

    [Header("Efeitos Adicionais (Tags)")]
    [Tooltip("Lista de tags de efeitos (ex: Bleed, Taunt, BuffDEF, Stun, etc.)")]
    public List<string> Effects = new List<string>();

    public bool HasEffect(string effectTag)
    {
        if (Effects == null) return false;
        return Effects.Exists(e => string.Equals(e, effectTag, StringComparison.OrdinalIgnoreCase));
    }
}
