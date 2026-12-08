using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Representa a linha de atributos de uma classe em determinado nível.
/// </summary>
[Serializable]
public struct ClassLevelStats
{
    [Tooltip("Nível correspondente (1, 2, 3, etc.)")]
    public int Level;

    public int HP;
    public int Strength;   // STR (mapeado para Attack)
    public int Dexterity;  // DEX
    public int Defense;    // DEF
    public int Resistance; // RES
    public int Movement;   // MOV
    public int MinRange;   // Alcance Mínimo de Ataque
    public int MaxRange;   // Alcance Máximo de Ataque
    public int Crit;       // Chance de Crítico em % (ex: 5 para 5%)

    public ClassLevelStats(int level, int hp, int str, int dex, int def, int res, int mov, int minRange, int maxRange, int crit)
    {
        Level = level;
        HP = hp;
        Strength = str;
        Dexterity = dex;
        Defense = def;
        Resistance = res;
        Movement = mov;
        MinRange = minRange;
        MaxRange = maxRange;
        Crit = crit;
    }
}

public enum ClassTier
{
    Base = 1,
    Specialization = 10,
    Evolution = 25
}

public enum MoralityAlignment
{
    None,
    Good,
    Neutral,
    Evil
}

public enum WeaponType
{
    Sword,
    Greatsword,
    SwordAndShield,
    Axe,
    DualAxes,
    AxeAndShield,
    Dagger,
    DualDaggers,
    Bow,
    Mace,
    MaceAndShield,
    Staff,
    Tome,
    Relic,
    Crossbow,
    Gadget
}

public enum ArmorType
{
    Cloth,
    Light,
    Medium,
    Heavy
}

/// <summary>
/// ScriptableObject que define uma Classe no universo STIGMATA com suporte a progressão por nível.
/// </summary>
[CreateAssetMenu(fileName = "NewCharacterClass", menuName = "SRPG/Classes/Character Class")]
public class CharacterClassData : ScriptableObject
{
    [Header("Identidade da Classe")]
    public string ClassName;
    [Header("Equipment allowed")]
    [Tooltip("Weapon families this class can wield (item 'family', e.g. Longsword, Shortsword). Empty = any weapon.")]
    public System.Collections.Generic.List<string> weaponFamilies = new System.Collections.Generic.List<string>();
    [Tooltip("The class can carry a shield in the off hand.")]
    public bool canUseShields = true;
    public ClassTier Tier = ClassTier.Base;
    public MoralityAlignment Alignment = MoralityAlignment.None;
    [TextArea(2, 5)] public string Description;
    public Sprite ClassIcon;
    [Tooltip("Small glyph on the unit's battle plate (over its head). Empty = the weapon's glyph (Resources/UI/ClassGlyphs).")]
    public Sprite PlateGlyph;

    [Header("Localização (PT / EN)")]
    public LocalizedText LocalizedClassName;
    public LocalizedText LocalizedDescription;

    public string GetDisplayName()
    {
        string localized = LocalizedClassName.Current;
        return !string.IsNullOrEmpty(localized) ? localized : ClassName;
    }

    public string GetDescription()
    {
        string localized = LocalizedDescription.Current;
        return !string.IsNullOrEmpty(localized) ? localized : Description;
    }

    // Magic classes pay SP for all their skills: staff/tome users and the Priest and
    // Apostate lines (found by following the class tree up to its first class).
    public bool UsesMagic
    {
        get
        {
            if (Weapon == WeaponType.Staff || Weapon == WeaponType.Tome) return true;

            CharacterClassData root = this;
            for (int depth = 0; depth < 10 && root.RequiredPreviousClass != null; depth++)
                root = root.RequiredPreviousClass;

            return root.ClassName == "Priest" || root.ClassName == "Apostate";
        }
    }

    [Header("Equipamento")]
    public WeaponType Weapon = WeaponType.Sword;
    public ArmorType Armor = ArmorType.Medium;

    [Header("Habilidades da Classe")]
    [Tooltip("Habilidades desbloqueadas por esta classe.")]
    public List<AbilityData> Abilities = new List<AbilityData>();

    [Header("Tabela de Progressão de Stats por Nível")]
    [Tooltip("Valores exatos de stats para cada nível desta classe.")]
    public List<ClassLevelStats> LevelProgression = new List<ClassLevelStats>();

    [Header("Árvore de Progressão")]
    public CharacterClassData RequiredPreviousClass;
    public int RequiredLevel = 1;
    public List<CharacterClassData> NextClassBranches = new List<CharacterClassData>();

    /// <summary>
    /// Retorna todas as habilidades que esta classe já desbloqueou no nível especificado.
    /// </summary>
    public List<AbilityData> GetAbilitiesForLevel(int level)
    {
        List<AbilityData> unlocked = new List<AbilityData>();
        if (Abilities == null) return unlocked;

        foreach (var ability in Abilities)
        {
            if (ability != null && ability.UnlockedAtLevel <= level)
            {
                unlocked.Add(ability);
            }
        }
        return unlocked;
    }

    /// <summary>
    /// Retorna os stats configurados para o nível informado (ou o mais próximo/último se o nível ultrapassar).
    /// </summary>
    public ClassLevelStats GetStatsForLevel(int level)
    {
        if (LevelProgression == null || LevelProgression.Count == 0)
        {
            // Tenta carregar automaticamente do JSON caso a lista ainda não tenha sido preenchida
            LoadProgressionFromJson();
        }

        if (LevelProgression == null || LevelProgression.Count == 0)
        {
            // Fallback genérico de segurança caso a tabela e o JSON ainda não tenham sido preenchidos
            return new ClassLevelStats(level, 20, 5, 5, 2, 2, 4, 1, 1, 5);
        }

        // Tenta encontrar o nível exato
        for (int i = 0; i < LevelProgression.Count; i++)
        {
            if (LevelProgression[i].Level == level)
                return LevelProgression[i];
        }

        // Se o nível for menor que o primeiro elemento
        if (level < LevelProgression[0].Level)
            return LevelProgression[0];

        // Se o nível for maior, retorna o último nível cadastrado na tabela
        return LevelProgression[LevelProgression.Count - 1];
    }

    /// <summary>
    /// Carrega a tabela de progressão desta classe diretamente do arquivo ClassesProgression.json.
    /// </summary>
    [ContextMenu("Carregar Progressão do JSON")]
    public void LoadProgressionFromJson()
    {
        string path = System.IO.Path.Combine(Application.dataPath, "Data/Units/ClassesProgression.json");
        if (!System.IO.File.Exists(path))
        {
            Debug.LogWarning($"[CharacterClassData] Arquivo JSON não encontrado em: {path}");
            return;
        }

        string json = System.IO.File.ReadAllText(path);
        ClassProgressionDatabaseJson db = JsonUtility.FromJson<ClassProgressionDatabaseJson>(json);
        if (db == null || db.classes == null) return;

        string targetName = !string.IsNullOrEmpty(ClassName) ? ClassName : name;
        var entry = db.classes.Find(c => string.Equals(c.className, targetName, StringComparison.OrdinalIgnoreCase));
        if (entry != null && entry.levels != null)
        {
            LevelProgression.Clear();
            foreach (var lvl in entry.levels)
            {
                LevelProgression.Add(new ClassLevelStats(
                    lvl.level, lvl.hp, lvl.str, lvl.dex, lvl.def, lvl.res, lvl.mov, lvl.minRange, lvl.maxRange, lvl.crit
                ));
            }
            Debug.Log($"[CharacterClassData] {targetName} carregou {LevelProgression.Count} níveis com sucesso do JSON!");
#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(this);
#endif
        }
        else
        {
            Debug.LogWarning($"[CharacterClassData] Nenhuma entrada encontrada no JSON para a classe '{targetName}'.");
        }
    }

#if UNITY_EDITOR
    [UnityEditor.MenuItem("SRPG/Classes/Importar Todas as Classes e Habilidades do JSON")]
    public static void ImportAllClassesFromJson()
    {
        string path = System.IO.Path.Combine(Application.dataPath, "Data/Units/ClassesProgression.json");
        if (!System.IO.File.Exists(path))
        {
            Debug.LogError($"[SRPG] Arquivo JSON não encontrado em: {path}");
            return;
        }

        string json = System.IO.File.ReadAllText(path);
        ClassProgressionDatabaseJson db = JsonUtility.FromJson<ClassProgressionDatabaseJson>(json);
        if (db == null || db.classes == null)
        {
            Debug.LogError("[SRPG] Falha ao desserializar ClassesProgression.json.");
            return;
        }

        // Garante que os diretórios existam
        string abilitiesFolder = "Assets/Data/Abilities";
        string classesFolder = "Assets/Data/Units/Character Class";
        if (!UnityEditor.AssetDatabase.IsValidFolder(abilitiesFolder))
        {
            UnityEditor.AssetDatabase.CreateFolder("Assets/Data", "Abilities");
        }
        if (!UnityEditor.AssetDatabase.IsValidFolder(classesFolder))
        {
            UnityEditor.AssetDatabase.CreateFolder("Assets/Data/Units", "Character Class");
        }

        Dictionary<string, CharacterClassData> createdClasses = new Dictionary<string, CharacterClassData>(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, AbilityData> createdAbilities = new Dictionary<string, AbilityData>(StringComparer.OrdinalIgnoreCase);

        // 1. Cria ou atualiza todas as Habilidades e Classes
        foreach (var c in db.classes)
        {
            // --- HABILIDADES ---
            List<AbilityData> classAbilities = new List<AbilityData>();
            if (c.skills != null)
            {
                foreach (var s in c.skills)
                {
                    if (string.IsNullOrEmpty(s.name)) continue;

                    string sanitizedSkillName = MakeValidFileName(s.name);
                    string skillAssetPath = $"{abilitiesFolder}/{sanitizedSkillName}.asset";

                    AbilityData ability = UnityEditor.AssetDatabase.LoadAssetAtPath<AbilityData>(skillAssetPath);
                    if (ability == null)
                    {
                        ability = ScriptableObject.CreateInstance<AbilityData>();
                        UnityEditor.AssetDatabase.CreateAsset(ability, skillAssetPath);
                    }

                    ability.AbilityName = !string.IsNullOrEmpty(s.name_en) ? s.name_en : s.name;
                    ability.Description = !string.IsNullOrEmpty(s.desc_pt) ? s.desc_pt : s.description;

                    // Localização Bilíngue (PT / EN)
                    ability.LocalizedName = new LocalizedText(
                        !string.IsNullOrEmpty(s.name_en) ? s.name_en : s.name,
                        !string.IsNullOrEmpty(s.name_pt) ? s.name_pt : s.name
                    );
                    ability.LocalizedDescription = new LocalizedText(
                        !string.IsNullOrEmpty(s.desc_en) ? s.desc_en : s.description,
                        !string.IsNullOrEmpty(s.desc_pt) ? s.desc_pt : s.description
                    );

                    ability.SpCost = s.spCost;
                    ability.Cooldown = s.cooldown;
                    ability.UnlockedAtLevel = s.unlockedAtLevel;
                    ability.MinRange = s.minRange;
                    ability.MaxRange = s.maxRange;
                    ability.AreaRadius = s.areaRadius;
                    ability.DamageMultiplier = s.damageMultiplier;
                    ability.HealMultiplier = s.healMultiplier;
                    ability.BonusCrit = s.bonusCrit;
                    ability.BonusHit = s.bonusHit;
                    ability.EffectValue = s.effectValue;
                    ability.EffectTurns = s.effectTurns;
                    ability.RequiresShield = s.requiresShield;
                    ability.AffectsAllies = s.affectsAllies;
                    ability.AreaShape = Enum.TryParse(s.areaShape, true, out AreaShape shape) ? shape : AreaShape.Diamond;
                    ability.Hits = Mathf.Max(1, s.hits);
                    ability.ChoiceGroup = s.choiceGroup;
                    ability.Effects = s.effects != null ? new List<string>(s.effects) : new List<string>();

                    if (Enum.TryParse(s.skillType, true, out AbilityType st)) ability.SkillType = st;
                    if (Enum.TryParse(s.targetType, true, out AbilityTargetType tt)) ability.TargetType = tt;
                    if (Enum.TryParse(s.damageType, true, out AbilityDamageType dt)) ability.DamageType = dt;

                    UnityEditor.EditorUtility.SetDirty(ability);
                    classAbilities.Add(ability);
                    createdAbilities[s.name] = ability;
                }
            }

            // --- CLASSE ---
            string sanitizedClassName = MakeValidFileName(c.className);
            string classAssetPath = $"{classesFolder}/{sanitizedClassName}.asset";

            CharacterClassData classAsset = UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterClassData>(classAssetPath);
            if (classAsset == null)
            {
                classAsset = ScriptableObject.CreateInstance<CharacterClassData>();
                UnityEditor.AssetDatabase.CreateAsset(classAsset, classAssetPath);
            }

            classAsset.ClassName = !string.IsNullOrEmpty(c.className_en) ? c.className_en : c.className;
            classAsset.Description = !string.IsNullOrEmpty(c.desc_pt) ? c.desc_pt : c.description;

            // Localização Bilíngue (PT / EN)
            classAsset.LocalizedClassName = new LocalizedText(
                !string.IsNullOrEmpty(c.className_en) ? c.className_en : c.className,
                !string.IsNullOrEmpty(c.className_pt) ? c.className_pt : c.className
            );
            classAsset.LocalizedDescription = new LocalizedText(
                !string.IsNullOrEmpty(c.desc_en) ? c.desc_en : c.description,
                !string.IsNullOrEmpty(c.desc_pt) ? c.desc_pt : c.description
            );

            if (Enum.TryParse(c.tier, true, out ClassTier tier)) classAsset.Tier = tier;
            if (Enum.TryParse(c.alignment, true, out MoralityAlignment align)) classAsset.Alignment = align;
            if (Enum.TryParse(c.weapon, true, out WeaponType wep)) classAsset.Weapon = wep;
            if (Enum.TryParse(c.armor, true, out ArmorType arm)) classAsset.Armor = arm;

            // Preenche progressão de níveis
            classAsset.LevelProgression.Clear();
            if (c.levels != null)
            {
                foreach (var lvl in c.levels)
                {
                    classAsset.LevelProgression.Add(new ClassLevelStats(
                        lvl.level, lvl.hp, lvl.str, lvl.dex, lvl.def, lvl.res, lvl.mov, lvl.minRange, lvl.maxRange, lvl.crit
                    ));
                }
            }

            // Vincula habilidades
            classAsset.Abilities = classAbilities;

            UnityEditor.EditorUtility.SetDirty(classAsset);
            createdClasses[c.className] = classAsset;
        }

        // 2. Segunda passagem: vincula árvore de classes (ParentClass e NextClassBranches)
        foreach (var c in db.classes)
        {
            if (createdClasses.TryGetValue(c.className, out CharacterClassData currentClass))
            {
                currentClass.NextClassBranches.Clear();

                if (!string.IsNullOrEmpty(c.parentClass) && createdClasses.TryGetValue(c.parentClass, out CharacterClassData parentClass))
                {
                    currentClass.RequiredPreviousClass = parentClass;
                    currentClass.RequiredLevel = c.minLevel > 0 ? c.minLevel : (currentClass.Tier == ClassTier.Evolution ? 25 : 10);

                    if (!parentClass.NextClassBranches.Contains(currentClass))
                    {
                        parentClass.NextClassBranches.Add(currentClass);
                        UnityEditor.EditorUtility.SetDirty(parentClass);
                    }
                }

                UnityEditor.EditorUtility.SetDirty(currentClass);
            }
        }

        UnityEditor.AssetDatabase.SaveAssets();
        UnityEditor.AssetDatabase.Refresh();
        Debug.Log($"[SRPG] Importação CONCLUÍDA com sucesso! {createdClasses.Count} classes e {createdAbilities.Count} habilidades criadas/atualizadas com suporte a PT/EN.");
    }

    private static string MakeValidFileName(string name)
    {
        string invalid = new string(System.IO.Path.GetInvalidFileNameChars());
        foreach (char c in invalid)
        {
            name = name.Replace(c.ToString(), "");
        }
        return name.Trim();
    }
#endif
}

// --- DTOs PARA SERIALIZAÇÃO JSON ---
[Serializable]
public class ClassProgressionDatabaseJson
{
    public List<ClassProgressionEntryJson> classes;
}

[Serializable]
public class ClassProgressionEntryJson
{
    public string className;
    public string className_en;
    public string className_pt;
    public string tier;
    public string alignment;
    public string parentClass;
    public int minLevel;
    public int maxLevel;
    public string description;
    public string desc_en;
    public string desc_pt;
    public string weapon;
    public string armor;
    public List<ClassLevelStatJson> levels;
    public List<ClassSkillJson> skills;
}

[Serializable]
public class ClassSkillJson
{
    public string name;
    public string name_en;
    public string name_pt;
    public int unlockedAtLevel;
    public string description;
    public string desc_en;
    public string desc_pt;
    public string skillType;
    public int spCost;
    public int cooldown;
    public int minRange;
    public int maxRange;
    public string targetType;
    public float damageMultiplier;
    public int bonusCrit;
    public int bonusHit;
    public int effectValue;
    public int effectTurns;
    public bool requiresShield;
    public string areaShape;      // "Diamond" (default) / "Square"
    public bool affectsAllies;
    public string damageType;
    public int hits;
    public float healMultiplier;
    public int areaRadius;
    public List<string> effects;
    public string choiceGroup;
}

[Serializable]
public class ClassLevelStatJson
{
    public int level;
    public int hp;
    public int str;
    public int dex;
    public int def;
    public int res;
    public int mov;
    public int minRange;
    public int maxRange;
    public int crit;
}
