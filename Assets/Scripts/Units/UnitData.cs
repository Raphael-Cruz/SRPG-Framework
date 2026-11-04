using UnityEngine;

[CreateAssetMenu(fileName = "Unit", menuName = "SRPG/Units/Unit Data")]
public class UnitData : ScriptableObject
{
    [Header("Identity")]
    public string UnitName;

    public Sprite Portrait;

    [Tooltip("Portrait específico para a esteira da ordem de turnos (Turn Order Roulette).")]
    public Sprite TurnOrderRoulettePortrait;

    [Tooltip("ID do portrait da esteira de turnos = nome do arquivo em Art/Portraits/TurnOrder, sem .png " +
             "(ex.: Knight_with_Mace2). Vazio = tenta usar o Unit Name.")]
    public string PortraitId;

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

    [Header("Equipamento")]
    [Tooltip("Itens que o personagem já usa no começo (nomes do banco de itens; use o botão Search).")]
    [ItemSearch] public System.Collections.Generic.List<string> StartingEquipment = new System.Collections.Generic.List<string>();
    [Tooltip("O banco de itens (Assets/Data/items.srpg.json). Preenchido sozinho.")]
    public TextAsset ItemDatabaseFile;

    /// <summary>Bonus of the worn equipment (PartyEquipment) for one stat.</summary>
    public int EquipBonus(System.Func<DbItem, int> pick) => PartyEquipment.Bonus(this, pick);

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
    // --- PONTOS DE AÇÃO (AP) ---
    // Skills físicas gastam AP. O AP NÃO recarrega durante a batalha, só ao fim dela (a unidade "descansa").
    // O máximo cresce com o nível numa curva quadrática: devagar no começo, rápido no fim.
    //   AP = 1 + floor(44 * ((nível - 1) / 98) ^ 2)      ->  1 no nível 1, 45 no nível 99.
    private const int ApAtLevel1 = 1;
    private const int ApAtLevel99 = 45;
    private const float ApCurvePower = 2f;

    [Header("Pontos de Ação (AP)")]
    [Tooltip("AP extra deste personagem, somado ao AP do nível (use só para casos especiais).")]
    public int BonusAP = 0;

    public int MaxAP => ApForLevel(Level) + BonusAP;

    public static int ApForLevel(int level)
    {
        float t = Mathf.Clamp01((level - 1) / 98f);
        int ap = ApAtLevel1 + Mathf.FloorToInt((ApAtLevel99 - ApAtLevel1) * Mathf.Pow(t, ApCurvePower));
        return Mathf.Max(1, ap);
    }

    public int MaxHP => CurrentClassStats.HP + BonusHP + EquipBonus(i => i.bonusHP);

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
    public int Attack => CurrentClassStats.Strength + BonusSTR + EquipBonus(i => i.bonusAttack);
    public int Strength => Attack;

    // DEX
    public int Dexterity => CurrentClassStats.Dexterity + BonusDEX + EquipBonus(i => i.bonusDexterity);

    // DEF mapeado para Defense
    public int Defense => CurrentClassStats.Defense + BonusDEF + EquipBonus(i => i.bonusDefense);

    // RES (Resistência Mágica / Dano Especial)
    public int Resistance => CurrentClassStats.Resistance + BonusRES + EquipBonus(i => i.bonusResistance);

    // MOV mapeado para MovementRange
    public int MovementRange => CurrentClassStats.Movement + BonusMOV + EquipBonus(i => i.bonusMovement);
    public int Movement => MovementRange;

    // Velocidade de iniciativa (baseada em DEX e MOV)
    public int Speed => 5 + (Dexterity / 2) + EquipBonus(i => i.bonusInitiative);

    // Precisão baseada em DEX
    public int Accuracy => 75 + (Dexterity * 2);

    // Esquiva baseada em DEX e MOV
    public int Avoid => Dexterity + (MovementRange * 2) + EquipBonus(i => i.bonusEvasion);

    // Chance de Crítico em %
    public int Crit => CurrentClassStats.Crit + EquipBonus(i => i.bonusCrit);

    // Alcance Mínimo e Máximo (suporta 2-3, 2-4, 1-1, etc.)
    // Close-quarter fighter: can only hit adjacent tiles. Only these units
    // trigger opportunity attacks.
    public bool IsMelee => MaxAttackRange <= 1;

    public int MinAttackRange =>Mathf.Max(1, CurrentClassStats.MinRange);
    public int MaxAttackRange => Mathf.Max(MinAttackRange, CurrentClassStats.MaxRange);

    // Mantém compatibilidade com código legado que consulta apenas AttackRange
    public int AttackRange => MaxAttackRange;

    [Header("Combate")]
    [Tooltip("Como os golpes DESTA unidade parecem no Battlefloor (recuo do alvo, brilho, tremor de tela). " +
             "Vazio = usa o perfil padrao do CombatPresentationController.")]
    public ImpactProfile ImpactProfile;

    [Tooltip("Como o ATAQUE PADRAO desta unidade aparece no Battlefloor (trigger de animacao, correr ate o inimigo, voltar). " +
             "Unidades a distancia nunca avancam. Vazio = comportamento antigo (ImpactProfile).")]
    public AttackPresentation StandardAttack;

    [Tooltip("Chance (0-100) de contra-atacar quando atacado corpo a corpo, sem precisar da skill. 0 = só contra-ataca com a skill Counter Attack.")]
    [Range(0, 100)]
    public int CounterChance = 0;

    [Tooltip("Skills extras só deste personagem (somadas às da classe). Ex.: arraste 'Counter Attack' aqui.")]
    public System.Collections.Generic.List<AbilityData> BonusAbilities;

    // Efeito de skill que dá contra-ataque garantido (ver asset 'Counter Attack').
    public const string CounterAttackEffect = "CounterAttack";

    // True se o personagem tem, por classe/nível ou por BonusAbilities,
    // uma skill com a tag de efeito indicada.
    public bool HasAbilityEffect(string effectTag)
    {
        if (BonusAbilities != null)
        {
            foreach (AbilityData a in BonusAbilities)
            {
                if (a != null && a.HasEffect(effectTag)) return true;
            }
        }

        if (CharacterClass != null)
        {
            foreach (AbilityData a in CharacterClass.GetAbilitiesForLevel(Level))
            {
                if (a != null && a.HasEffect(effectTag)) return true;
            }
        }

        return false;
    }

    // Chance final de contra-atacar: 100% com a skill, senão o valor fixo.
    public int EffectiveCounterChance => HasAbilityEffect(CounterAttackEffect) ? 100 : CounterChance;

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

#if UNITY_EDITOR
    void OnValidate()
    {
        if (ItemDatabaseFile == null)
            ItemDatabaseFile = UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/items.srpg.json");
    }
#endif
}
