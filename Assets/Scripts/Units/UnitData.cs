using UnityEngine;

[CreateAssetMenu(fileName = "Unit", menuName = "SRPG/Units/Unit Data")]
public class UnitData : ScriptableObject
{
    [Header("Identity")]
    public string UnitName;

    public Sprite Portrait;

    [Tooltip("Portrait específico para a esteira da ordem de turnos (Turn Order Roulette).")]
    public Sprite TurnOrderRoulettePortrait;

    public GameObject Prefab;
    
    [Tooltip("Marca se esta unidade é o personagem principal da história.")]
    public bool IsMainCharacter;

    [Header("AI")]
    [Tooltip("Personalidade da IA (Enemy e Ally). Se vazio, usa o perfil padrão do AITurnController.")]
    public AIPersonalityProfile AIProfile;

    [Tooltip("Marca este inimigo como líder (alvo de regras como 'Chase Enemy Leader').")]
    public bool IsLeader;


    [Header("Classe e Nível (STIGMATA System)")]
    [Tooltip("Classe ativa da unidade (Archer, Rogue, Squire, Warrior, etc.).")]
    public CharacterClassData CharacterClass;

    [Tooltip("Nível atual da unidade. Determina quais valores da classe são consumidos.")]
    [Range(1, 50)]
    public int Level = 1;

    [Header("Modificadores Individuais do Personagem (Unit-Specific)")]
    [Tooltip("Bônus adicionais específicos deste indivíduo (somados aos valores da classe).")]
    public int BonusHP = 0;
    public int BonusSTR = 0;
    public int BonusDEX = 0;
    public int BonusDEF = 0;
    public int BonusRES = 0;
    public int BonusMOV = 0;

    [Header("Regras de Comportamento (IA) - cada regra mostra uma explicação ao ser aberta")]
    [Tooltip("Regras 'se condição então ação', checadas de cima para baixo. A primeira que valer " +
             "substitui o comportamento normal. Ex.: esperar até o round 5, perseguir o líder inimigo.")]
    public System.Collections.Generic.List<AllyBehaviorRule> BehaviorRules;

    // --- OBTENÇÃO DA LINHA DE STATS DA CLASSE NO NÍVEL ATUAL ---
    public ClassLevelStats CurrentClassStats
    {
        get
        {
            if (CharacterClass != null)
                return CharacterClass.GetStatsForLevel(Level);

            // Valores de fallback padrão caso não tenha classe atribuída
            return new ClassLevelStats(Level, 20, 5, 5, 2, 2, 4, 1, 1, 5);
        }
    }

    // --- STATS FINAIS MAPEIADOS PARA O SISTEMA DE COMBATE EXISTENTE ---
    public int MaxHP => CurrentClassStats.HP + BonusHP;

    public int MaxSP
    {
        get
        {
            if (CharacterClass != null)
            {
                switch (CharacterClass.Tier)
                {
                    case ClassTier.Specialization: return 15;
                    case ClassTier.Evolution: return 20;
                    default: return 10;
                }
            }
            return 10;
        }
    }

    // STR mapeado diretamente para Attack
    public int Attack => CurrentClassStats.Strength + BonusSTR;
    public int Strength => Attack;

    // DEX
    public int Dexterity => CurrentClassStats.Dexterity + BonusDEX;

    // DEF mapeado para Defense
    public int Defense => CurrentClassStats.Defense + BonusDEF;

    // RES (Resistência Mágica / Dano Especial)
    public int Resistance => CurrentClassStats.Resistance + BonusRES;

    // MOV mapeado para MovementRange
    public int MovementRange => CurrentClassStats.Movement + BonusMOV;
    public int Movement => MovementRange;

    // Velocidade de iniciativa (baseada em DEX e MOV)
    public int Speed => 5 + (Dexterity / 2);

    // Precisão baseada em DEX
    public int Accuracy => 75 + (Dexterity * 2);

    // Esquiva baseada em DEX e MOV
    public int Avoid => Dexterity + (MovementRange * 2);

    // Chance de Crítico em %
    public int Crit => CurrentClassStats.Crit;

    // Alcance Mínimo e Máximo (suporta 2-3, 2-4, 1-1, etc.)
    public int MinAttackRange => Mathf.Max(1, CurrentClassStats.MinRange);
    public int MaxAttackRange => Mathf.Max(MinAttackRange, CurrentClassStats.MaxRange);

    // Mantém compatibilidade com código legado que consulta apenas AttackRange
    public int AttackRange => MaxAttackRange;

    public int CounterChance => 100;

    /// <summary>
    /// Retorna uma string formatada para debug/inspeção com todos os stats finais da unidade.
    /// </summary>
    public string GetStatsDebugString()
    {
        string className = CharacterClass != null ? CharacterClass.ClassName : "None";
        string rangeStr = MinAttackRange == MaxAttackRange ? $"{MinAttackRange}" : $"{MinAttackRange}–{MaxAttackRange}";

        return $"Class: {className}\n" +
               $"Level: {Level}\n\n" +
               $"HP: {MaxHP}\n" +
               $"STR: {Strength}\n" +
               $"DEX: {Dexterity}\n" +
               $"DEF: {Defense}\n" +
               $"RES: {Resistance}\n" +
               $"MOV: {Movement}\n" +
               $"Range: {rangeStr}\n" +
               $"Crit: {Crit}%";
    }
}