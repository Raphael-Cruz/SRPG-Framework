using UnityEngine;

[CreateAssetMenu(fileName = "Unit", menuName = "SRPG/Units/Unit Data")]
public class UnitData : ScriptableObject
{
    [Header("Identity")]
    public string UnitName;

    public Sprite Portrait;

    [Tooltip("Portrait específico para a esteira da ordem de turnos (Turn Order Roulette).")]
    public Sprite TurnOrderRoulettePortrait;

    [Tooltip("Big picture of the CHARACTER panel in the in-game menu. Empty = uses Portrait.")]
    public Sprite MenuPortrait;

    [Tooltip("ID do portrait da esteira de turnos = nome do arquivo em Art/Portraits/TurnOrder, sem .png " +
             "(ex.: Knight_with_Mace2). Vazio = tenta usar o Unit Name.")]
    public string PortraitId;

    public GameObject Prefab;
    
    [Tooltip("Marca se esta unidade é o personagem principal da história.")]
    public bool IsMainCharacter;

    [Tooltip("Not in the party from the start: joins when a battle that lists it in 'Party Joins On Victory' is won " +
             "(BattleManager). Its level then becomes the party's highest. Hidden from the squad menu until then.")]
    public bool joinsLater;

    [Tooltip("Joins Later: it also joins (if it has not yet) as soon as this quest is active or finished - e.g. Mads " +
             "with the quest that follows his battle, so saves made before the joining rule existed are fixed too.")]
    public QuestData joinsWithQuest;

    [Header("AI")]
    [Tooltip("Personalidade da IA (Enemy e Ally). Se vazio, usa o perfil padrão do AITurnController.")]
    public AIPersonalityProfile AIProfile;

    [Tooltip("Marca este inimigo como líder (alvo de regras como 'Chase Enemy Leader').")]
    public bool IsLeader;


    [Header("Classe e Nível (STIGMATA System)")]
    [Tooltip("Classe ativa da unidade (Archer, Rogue, Squire, Warrior, etc.).")]
    public CharacterClassData CharacterClass;
    [Tooltip("Optional: this unit's own icon on its battle plate (e.g. a bandit holding a mace in an axe class). " +
             "Empty = the class's Plate Glyph, or its weapon's glyph.")]
    public Sprite PlateGlyph;
    [Tooltip("Finishing moves this character plays as a mini cutscene when it executes a kneeling enemy (Finishing Blow). Empty = a normal attack.")]
    public FinisherData[] Finishers;
    [Tooltip("Optional: the face in the comic panel when this unit lands a critical hit (e.g. Ivar_Angry). Empty = no panel.")]
    public Sprite CritPortrait;
    [Tooltip("Mirror the crit portrait (it should look to the right).")]
    public bool CritPortraitFlip;

    [Tooltip("Nível atual da unidade. Determina quais valores da classe são consumidos.")]
    [Range(1, 50)]
    public int Level = 1;
    [Tooltip("EXP towards the next level (100 per level). Won on the victory screen.")]
    public int Exp = 0;

    [Tooltip("Items this unit may drop when it falls (enemies), each with its chance (0-100).")]
    public System.Collections.Generic.List<ItemDrop> Drops = new System.Collections.Generic.List<ItemDrop>();

    [Header("Modificadores Individuais do Personagem (Unit-Specific)")]
    [Tooltip("Bônus adicionais específicos deste indivíduo (somados aos valores da classe).")]
    public int BonusHP = 0;
    public int BonusSTR = 0;
    public int BonusDEX = 0;
    public int BonusDEF = 0;
    public int BonusRES = 0;
    public int BonusMOV = 0;

    [Header("Voz na batalha")]
    [Tooltip("As falas deste personagem na batalha (Battle Voice Set). Vazio: inimigos usam a voz genérica " +
             "(Resources/Audio/BattleVoices/EnemyVoices); aliados ficam mudos.")]
    public BattleVoiceSet BattleVoices;

    [Header("Equipamento")]
    [Tooltip("Itens que o personagem já usa no começo (nomes do banco de itens; use o botão Search).")]
    [ItemSearch] public System.Collections.Generic.List<string> StartingEquipment = new System.Collections.Generic.List<string>();
    [Tooltip("O banco de itens (Assets/Data/items.srpg.json). Preenchido sozinho.")]
    public TextAsset ItemDatabaseFile;

    [Header("Tipo de dano e de armadura (sem equipamento)")]
    [Tooltip("Como esta unidade ataca quando não tem arma equipada (garras = Corte, chifres = Perfuração, socos/patas = Impacto).")]
    public DamageKind NaturalDamageType = DamageKind.Slashing;
    [Tooltip("A proteção desta unidade quando não tem armadura equipada (pele/couro = None ou Light, carapaça = Medium/Heavy).")]
    public ArmorKind NaturalArmor = ArmorKind.None;

    /// <summary>Damage type of the attacks: the worn weapon's, else the natural one.</summary>
    public DamageKind AttackDamageType
    {
        get
        {
            DbItem w = PartyEquipment.Get(this, EquipSlot.Weapon);
            return w != null && DamageMatchup.TryParse(w.damageType, out DamageKind d) ? d : NaturalDamageType;
        }
    }

    /// <summary>Armor type: the worn armor's, else the natural one.</summary>
    public ArmorKind ArmorType
    {
        get
        {
            DbItem a = PartyEquipment.Get(this, EquipSlot.Armor);
            return a != null && DamageMatchup.TryParse(a.armorType, out ArmorKind k) ? k : NaturalArmor;
        }
    }

    /// <summary>Damage range of the worn weapon, added to every hit (0 / 0 without a weapon).</summary>
    // a "one or two hands" weapon hits harder when the Off Hand is free
    bool UsesTwoHandDamage
    {
        get
        {
            DbItem w = PartyEquipment.Get(this, EquipSlot.Weapon);
            return w != null && w.twoHandDamageMax > 0 && PartyEquipment.Get(this, EquipSlot.OffHand) == null;
        }
    }
    /// <summary>A shield is worn in the off hand (Shield, Buckler).</summary>
    public bool HasShield
    {
        get
        {
            DbItem off = PartyEquipment.Get(this, EquipSlot.OffHand);
            if (off == null || string.IsNullOrEmpty(off.name)) return false;
            string n = off.name.ToLowerInvariant();
            return n.Contains("shield") || n.Contains("buckler");
        }
    }

    public int WeaponDamageMin => UsesTwoHandDamage ? PartyEquipment.Get(this, EquipSlot.Weapon).twoHandDamageMin : EquipBonus(i => i.damageMin);
    public int WeaponDamageMax => Mathf.Max(WeaponDamageMin, UsesTwoHandDamage ? PartyEquipment.Get(this, EquipSlot.Weapon).twoHandDamageMax : EquipBonus(i => i.damageMax));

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

    public int MaxAP => ApForLevel(Level) + BonusAP + EquipBonus(i => i.bonusAP);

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

    // STR mapeado para Attack. Arma finesse / de disparo (adaga, rapieira, arcos, bestas...): usa o MAIOR entre STR e DEX.
    public int Attack => (UsesFinesseWeapon ? Mathf.Max(BaseStrength, Dexterity) : BaseStrength) + EquipBonus(i => i.bonusAttack);
    int BaseStrength => CurrentClassStats.Strength + BonusSTR;
    public bool UsesFinesseWeapon { get { var w = PartyEquipment.Get(this, EquipSlot.Weapon); return w != null && w.finesse; } }
    public int Strength => Attack;

    // DEX
    public int Dexterity => CurrentClassStats.Dexterity + BonusDEX + EquipBonus(i => i.bonusDexterity);

    // DEF mapeado para Defense
    public int Defense => CurrentClassStats.Defense + BonusDEF + EquipBonus(i => i.bonusDefense);

    // RES (Resistência Mágica / Dano Especial)
    public int Resistance => CurrentClassStats.Resistance + BonusRES + EquipBonus(i => i.bonusResistance);

    /// <summary>HP added to this character's healing skills by what they hold (a staff's Heal Power).</summary>
    public int HealPower => EquipBonus(i => i.healPower);

    /// <summary>Tiles added to the reach of this character's magic skills by what they hold (a staff's Spell Range).</summary>
    public int SpellRangeBonus => EquipBonus(i => i.spellRange);

    // MOV mapeado para MovementRange
    public int MovementRange => CurrentClassStats.Movement + BonusMOV + EquipBonus(i => i.bonusMovement);
    public int Movement => MovementRange;

    // Velocidade de iniciativa (baseada em DEX e MOV)
    public int Speed => 5 + (Dexterity / 2) + EquipBonus(i => i.bonusInitiative);

    // Precisão baseada em DEX
    public int Accuracy => 85 + (Dexterity * 2) + EquipBonus(i => i.hitBonus);

    // Esquiva baseada em DEX e MOV
    public int Avoid => Dexterity + MovementRange + EquipBonus(i => i.bonusEvasion);

    // Chance de Crítico em %
    public int Crit => CurrentClassStats.Crit + EquipBonus(i => i.bonusCrit);

    // Alcance Mínimo e Máximo (suporta 2-3, 2-4, 1-1, etc.)
    // Close-quarter fighter: can only hit adjacent tiles. Only these units
    // trigger opportunity attacks.
    // Melee = can hit the tile next to it. Reach/thrown weapons (spear, dagger, handaxe 1~2) stay melee;
    // bows and crossbows (2~3) are ranged.
    public bool IsMelee => MinAttackRange <= 1;

    // the worn weapon's reach replaces the class's when it has one (bows 2~3, spears 1~2...)
    public int MinAttackRange
    {
        get
        {
            DbItem w = PartyEquipment.Get(this, EquipSlot.Weapon);
            return w != null && w.rangeMax > 0 ? Mathf.Max(1, w.rangeMin) : Mathf.Max(1, CurrentClassStats.MinRange);
        }
    }
    public int MaxAttackRange
    {
        get
        {
            DbItem w = PartyEquipment.Get(this, EquipSlot.Weapon);
            return Mathf.Max(MinAttackRange, w != null && w.rangeMax > 0 ? w.rangeMax : CurrentClassStats.MaxRange);
        }
    }

    // Mantém compatibilidade com código legado que consulta apenas AttackRange
    public int AttackRange => MaxAttackRange;

    [Header("Combate")]
    [Tooltip("Como os golpes DESTA unidade parecem no Battlefloor (recuo do alvo, brilho, tremor de tela). " +
             "Vazio = usa o perfil padrao do CombatPresentationController.")]
    public ImpactProfile ImpactProfile;

    [Tooltip("Como o ATAQUE PADRAO desta unidade aparece no Battlefloor (trigger de animacao, correr ate o inimigo, voltar). " +
             "Unidades a distancia nunca avancam. Vazio = comportamento antigo (ImpactProfile).")]
    public SkillPresentation StandardAttack;

    [Tooltip("Sons do golpe QUANDO ESTA unidade acerta (tocam todos juntos, ex.: som do machado + impacto na carne). " +
             "Vazio = usa o som do ImpactProfile.")]
    public AudioClip[] HitSounds;
    [Range(0f, 1f)] public float HitSoundVolume = 1f;

    [Tooltip("Chance (0-100) de contra-atacar quando atacado corpo a corpo, sem precisar da skill. 0 = só contra-ataca com a skill Counter Attack.")]
    [Range(0, 100)]
    public int CounterChance = 0;

    [Tooltip("Skills próprias deste personagem (somadas às da classe). Cada uma aparece quando o personagem chega ao " +
             "'Unlocked At Level' dela (ver a lista 'Skills at this level' no fim da ficha). Ex.: arraste 'Counter Attack' aqui.")]
    public System.Collections.Generic.List<AbilityData> BonusAbilities;

    // Efeito de skill que dá contra-ataque garantido (ver asset 'Counter Attack').
    public const string CounterAttackEffect = "CounterAttack";

    // True se o personagem tem, por classe/nível ou por BonusAbilities,
    // uma skill com a tag de efeito indicada.
    public bool HasAbilityEffect(string effectTag)
    {
        foreach (AbilityData a in GetAbilities())
            if (a.HasEffect(effectTag)) return true;
        return false;
    }

    /// <summary>All the skills this character has at 'level' (default: its current Level): the class's ones unlocked
    /// by then, plus its own (BonusAbilities) unlocked by then. Each skill's "Unlocked At Level" decides.</summary>
    public System.Collections.Generic.List<AbilityData> GetAbilities(int level = -1)
    {
        if (level < 0) level = Level;
        var result = new System.Collections.Generic.List<AbilityData>();
        if (CharacterClass != null) result.AddRange(CharacterClass.GetAbilitiesForLevel(level));
        if (BonusAbilities != null)
            foreach (AbilityData a in BonusAbilities)
                if (a != null && a.UnlockedAtLevel <= level && !result.Contains(a)) result.Add(a);
        result.RemoveAll(a => a == null);
        return result;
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
