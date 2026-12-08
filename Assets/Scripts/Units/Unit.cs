using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Unit : MonoBehaviour
{
    [Header("Configuration")]
    [SerializeField] private UnitData data;

    [Header("Runtime State")]
    [SerializeField] private int currentHP;
    [SerializeField] private int currentSP;

    private UnitVisual visual;
    public UnitVisual Visual => visual;

    private UnitStatusController statusController;
    public UnitStatusController Status => statusController;

    private GridTile currentTile;
    private GridTile previewTile;

    private bool hasMoved;
    private bool hasActed;

    [Header("Team")]
    [SerializeField] private UnitTeam team;
    public UnitTeam Team => team;

    // --- TERRENO & MODIFICADORES ---
    public List<CombatModifier> ActiveModifiers = new List<CombatModifier>();
    private CombatModifier currentTerrainModifier;
    // -------------------------------

    public UnitData Data => data;
    public int CurrentHP => currentHP;
    public int CurrentSP => currentSP;

    // ---- Action Points (AP) and skill cooldowns ----
    private int currentAP;
    private bool apInitialized;
    private readonly Dictionary<AbilityData, int> cooldowns = new Dictionary<AbilityData, int>();

    public int MaxAP => data != null ? data.MaxAP : 0;

    public int CurrentAP
    {
        get
        {
            if (!apInitialized) { currentAP = MaxAP; apInitialized = true; }
            return currentAP;
        }
    }

    // After a battle the unit rests: AP (and cooldowns) are back to full.
    public void RestoreAP()
    {
        currentAP = MaxAP;
        apInitialized = true;
        cooldowns.Clear();
    }

    public int GetCooldown(AbilityData ability)
    {
        return ability != null && cooldowns.TryGetValue(ability, out int turns) ? turns : 0;
    }

    // Which pool pays for a skill: physical skills use AP (physical effort), magic uses SP.
    // Magic = magical damage, healing, or any skill of a class that uses magic.
    public AbilityCostType GetCostType(AbilityData ability)
    {
        if (ability == null) return AbilityCostType.AP;

        if (ability.CostOverride == AbilityCostOverride.AP) return AbilityCostType.AP;
        if (ability.CostOverride == AbilityCostOverride.SP) return AbilityCostType.SP;

        bool magic = ability.DamageType == AbilityDamageType.Magical ||
                     ability.HealMultiplier > 0f ||
                     (data != null && data.CharacterClass != null && data.CharacterClass.UsesMagic);

        return magic ? AbilityCostType.SP : AbilityCostType.AP;
    }

    /// <summary>ON = SP skills cost nothing (a guest healer in a scripted battle, e.g. Einer in BattleMap2 - set by
    /// HostageRescue). AP and cooldowns still count.</summary>
    public bool FreeSP { get; set; }

    public bool CanPay(AbilityData ability)
    {
        if (ability == null) return false;
        if (GetCooldown(ability) > 0) return false;
        if (FreeSP && GetCostType(ability) == AbilityCostType.SP) return true;

        return GetCostType(ability) == AbilityCostType.AP
            ? CurrentAP >= ability.SpCost
            : currentSP >= ability.SpCost;
    }

    // Spends the cost and starts the cooldown. Returns false if it can't be paid.
    public bool Pay(AbilityData ability)
    {
        if (!CanPay(ability)) return false;

        if (GetCostType(ability) == AbilityCostType.AP) currentAP -= ability.SpCost;
        else if (!FreeSP) currentSP -= ability.SpCost;

        if (ability.Cooldown > 0)
            cooldowns[ability] = ability.Cooldown;

        return true;
    }

    // ---- Self-buff skills -------------------------------------------------------------------------------------
    // RULE: a buff on oneself does not use the action (the unit can still attack), but only BEFORE moving; it ends
    // the movement for the turn, and only one per turn.
    private bool usedSelfSkillThisTurn;

    public static readonly LocalizedText ReasonMoved = new LocalizedText("Only before moving this turn.", "Só antes de se mover neste turno.");
    public static readonly LocalizedText ReasonOncePerTurn = new LocalizedText("Only one stance / buff per turn.", "Só uma postura / buff por turno.");
    public static readonly LocalizedText ReasonShield = new LocalizedText("Requires a shield.", "Requer escudo.");
    public static readonly LocalizedText ReasonCost = new LocalizedText("Not enough points, or still recharging.", "Pontos insuficientes, ou ainda recarregando.");
    public static readonly LocalizedText ReasonActed = new LocalizedText("Already acted this turn.", "Já agiu neste turno.");

    /// <summary>Can this unit use the skill right now? reason = why not, in the current language (null when it can).</summary>
    public bool CanUseSkill(AbilityData ability, out string reason)
    {
        reason = null;
        if (ability == null || ability.SkillType != AbilityType.Active) return false;
        if (FinishingBlow.LocksSkills(this)) { reason = FinishingBlow.ReasonExecute.Current; return false; }
        if (ability.RequiresShield && (data == null || !data.HasShield)) { reason = ReasonShield.Current; return false; }
        if (ability.IsSelfBuff)
        {
            if (hasMoved) { reason = ReasonMoved.Current; return false; }
            if (usedSelfSkillThisTurn) { reason = ReasonOncePerTurn.Current; return false; }
            if (statusController != null && statusController.IsStunned) return false;
        }
        else if (!CanAct) { reason = ReasonActed.Current; return false; }
        if (!CanPay(ability)) { reason = ReasonCost.Current; return false; }
        return true;
    }

    /// <summary>A self-buff is still possible this turn (the Skill button stays on even after attacking).</summary>
    public bool CanStillUseSelfBuff => !hasMoved && !usedSelfSkillThisTurn;

    /// <summary>Uses a self-buff: pays, applies its effects (tags) for EffectTurns turns, ends the movement.
    /// The action is NOT spent.</summary>
    public bool UseSelfSkill(AbilityData ability)
    {
        if (ability == null || !ability.IsSelfBuff || !CanUseSkill(ability, out _)) return false;
        if (!Pay(ability)) return false;

        if (statusController != null && ability.Effects != null)
            foreach (string tag in ability.Effects)
                if (Enum.TryParse(tag, true, out StatusEffectType type))
                    statusController.ApplyEffect(ability.GetDisplayName(), type, Mathf.Max(1, ability.EffectTurns), ability.EffectValue, this);

        usedSelfSkillThisTurn = true;
        MoveUsed();                    // standing firm: no more movement this turn

        if (ability.Presentation != null) StartCoroutine(SelfSkillShow(ability.Presentation));
        return true;
    }

    /// <summary>A self-buff's animation / effect / sound is still playing (the player and the AI wait for it).</summary>
    public bool SelfSkillShowPlaying { get; private set; }

    // the skill's SkillPresentation on the user, in place (no combat view): its Trigger (e.g. PowerUp),
    // its Cast effect and its Cast sound; waits for the animation to come back to Idle
    private IEnumerator SelfSkillShow(SkillPresentation p)
    {
        SelfSkillShowPlaying = true;
        bool hasTrigger = false;
        Animator anim = GetComponentInChildren<Animator>();
        if (anim != null && !string.IsNullOrEmpty(p.attackTrigger))
            foreach (AnimatorControllerParameter par in anim.parameters)
                if (par.name == p.attackTrigger && par.type == AnimatorControllerParameterType.Trigger) { hasTrigger = true; break; }
        if (hasTrigger) visual?.TriggerAttack(p);
        else if (anim != null) Debug.LogWarning("[SelfSkill] the Animator of " + name + " has no trigger '" + p.attackTrigger + "'", this);

        GameObject fx = null;
        if (p.castVfx != null)
            fx = SkillPresentation.PlayVfx(p.castVfx, SkillPresentation.AnchorPoint(transform, p.castVfxAnchor), transform.rotation, p.castVfxScale);
        if (p.castSound != null)
        {
            Camera cam = Camera.main;
            AudioManager.PlayAt(p.castSound, cam != null ? cam.transform.position : transform.position, p.castSoundVolume, AudioCategory.SFX, 0f);
        }

        if (hasTrigger && visual != null) yield return visual.WaitForTriggeredAnimation(6f);
        else yield return new WaitForSeconds(0.8f);
        // a looping aura (e.g. Hovl's 'Buff') stops with the animation; its last particles fade out
        if (fx != null)
            foreach (ParticleSystem ps in fx.GetComponentsInChildren<ParticleSystem>())
                ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        SelfSkillShowPlaying = false;
    }

    private void TickCooldowns()
    {
        if (cooldowns.Count == 0) return;

        foreach (AbilityData key in new List<AbilityData>(cooldowns.Keys))
        {
            cooldowns[key]--;
            if (cooldowns[key] <= 0) cooldowns.Remove(key);
        }
    }
    public GridTile CurrentTile => currentTile;
    public GridTile EffectiveTile => previewTile != null ? previewTile : currentTile;
    public bool IsPreviewingMove => previewTile != null;

    public bool HasMoved => hasMoved;
    public bool HasActed => hasActed;
    public bool CanMove => !hasMoved && (statusController == null || (!statusController.IsRooted && !statusController.IsStunned));
    public bool CanAct => !hasActed && (statusController == null || !statusController.IsStunned);
    public bool IsAlive => currentHP > 0;
    public bool TurnFinished => hasMoved && hasActed;
    public bool CanBeSelected => !TurnFinished;
    public bool IsPlayerControlled => team == UnitTeam.Player;

    // Player and Ally fight together against Enemy.
    // A captive (a hostage on the field) is nobody's friend or foe until freed: it can't be targeted, healed or buffed.
    public bool IsAlliedWith(Unit other)
    {
        if (other == null) return false;
        if (other == this) return true;
        if (IsCaptive || other.IsCaptive) return false;
        if (team == other.team) return true;
        return team != UnitTeam.Enemy && other.team != UnitTeam.Enemy;
    }

    public bool IsHostileTo(Unit other)
    {
        return other != null && !IsCaptive && !other.IsCaptive && !IsAlliedWith(other);
    }

    // ---- Captive (hostage) ---------------------------------------------------------------------------------------
    /// <summary>On the field but out of the battle: not in the turn order, can't act, can't be targeted. Set by the
    /// spawn point (SpawnPoint.captive) before the unit's Start; Free() puts it in the battle.</summary>
    public bool IsCaptive { get; private set; }

    public void SetCaptive(bool captive)
    {
        IsCaptive = captive;
        if (captive) InitiativeOrderSystem.Instance?.Unregister(this);   // Awake already put it in the turn order
    }

    /// <summary>The captive joins the battle on the given side (it plays from the next round on).</summary>
    /// <summary>Changes the unit's side (e.g. a party member whose battle prefab was made for a guest role).</summary>
    public void SetTeam(UnitTeam t) { team = t; }

    public void Free(UnitTeam joinAs)
    {
        IsCaptive = false;
        team = joinAs;
        InitiativeOrderSystem.Instance?.Register(this);
    }

    // ---- Fleeing ----------------------------------------------------------------------------------------------------
    /// <summary>Left the battlefield alive (e.g. an enemy leader who runs away): not a kill, no death.</summary>
    public bool HasFled { get; private set; }

    /// <summary>The unit leaves the field alive: it fades out and is taken out of the battle (no death, no EXP).</summary>
    public IEnumerator FleeRoutine(float fadeSeconds = 1f)
    {
        if (HasFled) yield break;
        HasFled = true;
        if (TurnManager.Instance != null && TurnManager.Instance.CurrentUnit == this) TurnManager.Instance.EndTurn(this);
        if (currentTile != null && currentTile.Occupant == this) currentTile.ClearOccupant();
        UnitManager.Instance?.RemoveUnit(this);
        InitiativeOrderSystem.Instance?.Unregister(this);
        yield return DeathAftermath.FadeBody(this, fadeSeconds);
        currentHP = 0;            // out of any turn order already built (it only counts as "not alive" from here on)
        Destroy(gameObject);
    }
    public bool IsMainCharacter => data != null && data.IsMainCharacter;

    public event Action<Unit> OnTurnStateChanged;
    public event Action<Unit> OnMoved;
    public event Action<Unit> OnDied;

    private void Awake()
    {
        if (data != null)
        {
            currentHP = data.MaxHP;
            currentSP = data.MaxSP;
        }
        
        // Auto-added so enemy prefabs don't need UnitVisual attached by hand;
        // it auto-detects the renderers and animator on its own.
        visual = GetComponent<UnitVisual>();
        if (visual == null)
        {
            visual = gameObject.AddComponent<UnitVisual>();
        }
        statusController = GetComponent<UnitStatusController>();
        if (statusController == null)
        {
            statusController = gameObject.AddComponent<UnitStatusController>();
        }

        // Row of buff/debuff icons over the unit (nothing to set up).
        if (GetComponent<UnitStatusIcons>() == null)
            gameObject.AddComponent<UnitStatusIcons>();

        if (!IsCaptive) InitiativeOrderSystem.Instance?.Register(this);   // a captive joins only once freed
    }

    public void Initialize(UnitData newData)
    {
        data = newData;
        if (data != null)
        {
            currentHP = data.MaxHP;
            currentSP = data.MaxSP;
        }
    }

    private void OnDestroy()
    {
        InitiativeOrderSystem.Instance?.Unregister(this);
        ReleaseTurnHold();              // safety: a body removed early never leaves the turn waiting
    }

    // the turn flow waits while this unit's death (animation + blood) is shown
    private bool holdingTurn;

    private void HoldTurn()
    {
        if (holdingTurn || TurnManager.Instance == null) return;
        holdingTurn = true;
        TurnManager.Instance.HoldForDeath();
    }

    private void ReleaseTurnHold()
    {
        if (!holdingTurn) return;
        holdingTurn = false;
        if (TurnManager.Instance != null) TurnManager.Instance.ReleaseDeath();
    }

    public void SetCurrentTile(GridTile tile)
    {
        currentTile = tile;
    }

    public void SetTile(GridTile tile)
    {
        currentTile = tile;
        tile.SetOccupant(this);
    }

    // --- GERENCIAMENTO DO TERRENO ---
    public void SetTerrainModifier(CombatModifier newTerrainMod)
    {
        // Remove o modificador do terreno anterior
        if (currentTerrainModifier != null)
        {
            ActiveModifiers.Remove(currentTerrainModifier);
        }

        currentTerrainModifier = newTerrainMod;

        // Adiciona o novo modificador (se não for um terreno nulo)
        if (currentTerrainModifier != null)
        {
            ActiveModifiers.Add(currentTerrainModifier);
        }
    }
    // --------------------------------

    // Called when this unit's turn begins
    public void ResetTurn()
    {
        hasMoved = false;
        hasActed = false;
        usedSelfSkillThisTurn = false;

        // Regeneração de SP a cada início de turno (+2 SP até o MaxSP)
        if (data != null)
        {
            currentSP = Mathf.Min(currentSP + 2, data.MaxSP);
        }

        TickCooldowns();

        // Processa efeitos contínuos de status (DoTs, Stun, expiração de buffs/debuffs)
        statusController?.ProcessTurnStart();

        RefreshVisualState();
    }

    public bool ConsumeSP(int amount)
    {
        if (currentSP >= amount)
        {
            currentSP -= amount;
            return true;
        }
        return false;
    }

    public void RestoreSP(int amount)
    {
        if (data != null)
        {
            currentSP = Mathf.Min(currentSP + amount, data.MaxSP);
        }
    }

    /// <summary>Raised when an attack misses this unit.</summary>
    public static event Action<Unit> AnyMissed;
    public static void RaiseMiss(Unit target) { if (target != null) AnyMissed?.Invoke(target); }

    /// <summary>Raised when a unit is healed (amount actually restored).</summary>
    public static event Action<Unit, int> AnyHealed;

    public void Heal(int amount)
    {
        if (data == null || amount <= 0 || !IsAlive) return;
        int before = currentHP;
        currentHP = Mathf.Min(currentHP + amount, data.MaxHP);
        AnyHealed?.Invoke(this, currentHP - before);
    }

    public void RestoreAPAmount(int amount)
    {
        int ap = CurrentAP;                     // makes sure AP is initialised
        currentAP = Mathf.Min(ap + Mathf.Max(0, amount), MaxAP);
    }

    public void MoveUsed()
    {
        hasMoved = true;
        RefreshVisualState();
    }

    /// <summary>EXPERIMENT Finishing Blow: the action comes back once (it can only be the Execute).</summary>
    public void GrantBonusAction()
    {
        hasActed = false;
        RefreshVisualState();
        OnTurnStateChanged?.Invoke(this);
    }

    public void ActionUsed()
    {
        hasActed = true;
        RefreshVisualState();
    }

    // Ends turn manually
    public void FinishTurn()
    {
        hasMoved = true;
        hasActed = true;

        RefreshVisualState();
        OnTurnStateChanged?.Invoke(this);
    }

    private void RefreshVisualState()
    {
        IsExhaustedLook = TurnFinished;
        visual?.SetExhausted(IsExhaustedLook);
    }

    /// <summary>Quick-resume: puts back the saved state (tile, facing, HP / SP / AP, what it already did this round).</summary>
    public void ApplySavedState(GridTile tile, float facingY, int hp, int sp, int ap, bool moved, bool acted)
    {
        if (tile != null)
        {
            if (currentTile != null && currentTile.Occupant == this) currentTile.ClearOccupant();
            currentTile = tile;
            tile.SetOccupant(this);
            transform.position = tile.WorldPosition;
        }
        transform.rotation = Quaternion.Euler(0f, facingY, 0f);
        if (data != null) { currentHP = Mathf.Clamp(hp, 1, data.MaxHP); currentSP = Mathf.Clamp(sp, 0, data.MaxSP); }
        currentAP = Mathf.Max(0, ap); apInitialized = true;
        hasMoved = moved; hasActed = acted;
        RefreshVisualState();
    }

    /// <summary>Quick-resume: a unit that was already gone when the battle was saved leaves without dying again
    /// (no death animation, no death events).</summary>
    public void RemoveSilently()
    {
        if (currentTile != null && currentTile.Occupant == this) currentTile.ClearOccupant();
        currentHP = 0;
        Destroy(gameObject);
    }

    /// <summary>True while the unit shows the "finished its turn" look (greyed). Hover previews skip it.</summary>
    public bool IsExhaustedLook { get; private set; }

    /// <summary>New round: the unit looks ready again (its actions come back when its own turn starts).</summary>
    public void ClearExhaustedLook()
    {
        IsExhaustedLook = false;
        visual?.SetExhausted(false);
    }

    public void SetActiveTurn(bool value)
    {
        visual?.SetActiveTurn(value);
    }

    public void Select()
    {
        visual?.Select();
    }

    public void Deselect()
    {
        visual?.Deselect();
    }

    public void MoveTo(GridTile targetTile)
    {
        if (!CanMove) return;
        if (targetTile.Occupant != null && targetTile.Occupant != this) return;

        if (currentTile != null) currentTile.ClearOccupant();
        transform.position = targetTile.WorldPosition;
        currentTile = targetTile;
        targetTile.SetOccupant(this);
        MoveUsed();
        OnMoved?.Invoke(this);
    }

    /// <summary>
    /// Called by UnitMovementController after the walk animation finishes.
    /// The unit's transform is ALREADY at the destination — this only updates
    /// the logical tile state (occupancy, hasMoved flag, event).
    /// </summary>
    public void CommitMove(GridTile destination)
    {
        if (currentTile != null)
            currentTile.ClearOccupant();

        currentTile = destination;
        destination.SetOccupant(this);
        ClearPreviewTile();

        MoveUsed();

        Debug.Log($"{name} committed move to ({destination.X},{destination.Y})");
        OnMoved?.Invoke(this);
    }

    public void MoveAlongPath(List<GridTile> path, Action onCompleted)
    {
        if (!CanMove)
        {
            Debug.Log($"{name} already moved this turn.");
            return;
        }

        GridTile targetTile = path[path.Count - 1];

        if (targetTile.Occupant != null && targetTile.Occupant != this)
        {
            Debug.Log("Tile occupied.");
            return;
        }

        if (currentTile != null)
        {
            currentTile.ClearOccupant();
        }

        targetTile.SetOccupant(this);
        MoveUsed();

        StartCoroutine(AnimateMovementRoutine(path, targetTile, onCompleted));
    }

    [Header("Movement (AI/Pathing)")]
    [Tooltip("Tiles per second when this unit moves automatically.")]
    [SerializeField] private float moveSpeed = 3f;
    [SerializeField] private float rotateSpeed = 10f;

    [Tooltip("How much of a bigger grid cell the walking speed follows (moveSpeed was tuned for 1 m tiles). " +
             "0 = same m/s on any grid, 1 = same tiles/s. 0.35 on 1.4 m tiles = about 14% faster than on 1 m.")]
    [Range(0f, 1f)] [SerializeField] private float speedFollowsCellSize = 0.35f;

    public float MoveSpeed
    {
        get
        {
            float cell = GridManager.Instance != null ? GridManager.Instance.CellSize : 1f;
            return moveSpeed * (1f + (cell - 1f) * speedFollowsCellSize);
        }
    }

    private IEnumerator AnimateMovementRoutine(List<GridTile> path, GridTile finalTile, Action onCompleted)
    {
        visual?.SetWalking(true);

        GridTile currentStepTile = currentTile;

        foreach (var nextTile in path)
        {
            if (nextTile == currentStepTile) continue;

            // --- AOO CHECK ---
            List<Unit> threateningEnemies = GetThreateningEnemies(currentStepTile);
            if (threateningEnemies.Count > 0)
            {
                Debug.Log($"[AoO] {name} está saindo do tile ({currentStepTile.X},{currentStepTile.Y}) que é ameaçado por {threateningEnemies.Count} inimigo(s). Próximo tile: ({nextTile.X},{nextTile.Y})");
            }

            foreach (Unit enemy in threateningEnemies)
            {
                bool nextTileThreatened = Threatens(enemy, nextTile);
                Debug.Log($"[AoO] Inimigo {enemy.name} ameaça o próximo tile? {nextTileThreatened}");

                if (!nextTileThreatened)
                {
                    Debug.Log($"[AoO] TRIGGER! {name} saiu do alcance de {enemy.name}!");
                    visual?.SetWalking(false);
                    yield return CombatSystem.Instance.ExecuteAoORoutine(enemy, this);
                    if (!IsAlive) break;
                    visual?.SetWalking(true);
                }
            }

            if (!IsAlive) break;

            Vector3 targetPos = nextTile.WorldPosition;
            
            while (Vector3.Distance(transform.position, targetPos) > 0.01f)
            {
                transform.position = Vector3.MoveTowards(transform.position, targetPos, MoveSpeed * Time.deltaTime);
                
                // turn on the ground plane only: going up / down stairs must not tilt the body
                Vector3 moveDir = targetPos - transform.position;
                moveDir.y = 0f;
                if (moveDir.sqrMagnitude > 0.0001f)
                {
                    moveDir.Normalize();
                    Quaternion targetRot = Quaternion.LookRotation(moveDir);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotateSpeed * Time.deltaTime);
                }

                yield return null;
            }
            transform.position = targetPos;
            currentStepTile = nextTile;
        }

        visual?.SetWalking(false);

        if (IsAlive)
        {
            currentTile = finalTile;
            FaceClosestEnemy();
            Debug.Log($"{name} moved to ({finalTile.X},{finalTile.Y})");
            OnMoved?.Invoke(this);
            onCompleted?.Invoke();
        }
        else
        {
            onCompleted?.Invoke();
        }
    }

    public void FaceClosestEnemy()
    {
        if (UnitManager.Instance == null) return;
        
        float minDistance = float.MaxValue;
        Unit closestEnemy = null;
        
        foreach (Unit u in UnitManager.Instance.Units)
        {
            if (u.IsAlive && IsHostileTo(u))
            {
                float dist = Vector3.Distance(transform.position, u.transform.position);
                if (dist < minDistance)
                {
                    minDistance = dist;
                    closestEnemy = u;
                }
            }
        }

        if (closestEnemy != null)
        {
            Vector3 dir = (closestEnemy.transform.position - transform.position).normalized;
            dir.y = 0;
            if (dir.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(dir);
            }
        }
    }

    public List<Unit> GetThreateningEnemies(GridTile tile)
    {
        List<Unit> enemies = new List<Unit>();
        if (UnitManager.Instance == null) return enemies;

        foreach (Unit u in UnitManager.Instance.Units)
        {
            if (u.IsAlive && IsHostileTo(u) && Threatens(u, tile))
            {
                enemies.Add(u);
            }
        }
        return enemies;
    }

    public bool Threatens(Unit enemy, GridTile tile)
    {
        if (enemy.CurrentTile == null || tile == null || enemy.Data == null) return false;
        // Opportunity attacks are close-quarter only: ranged units (archers,
        // mages...) never threaten a tile for this purpose.
        if (!enemy.Data.IsMelee) return false;

        int dist = Mathf.Abs(enemy.CurrentTile.X - tile.X) + Mathf.Abs(enemy.CurrentTile.Y - tile.Y);
        return dist == 1 && !Elevation.MeleeBlocked(enemy.CurrentTile, tile);   // not up / down a cliff
    }

    public void SetPreviewTile(GridTile tile)
    {
        previewTile = tile;
    }

    public void ClearPreviewTile()
    {
        previewTile = null;
    }

    // Raised whenever any unit takes damage (used by the floating damage numbers).
    public static event Action<Unit, int, bool> AnyDamaged;

    public void TakeDamage(int amount, bool isCrit = false)
    {
        currentHP -= amount;
        currentHP = Mathf.Max(currentHP, 0);

        AnyDamaged?.Invoke(this, amount, isCrit);

        Debug.Log($"{name} HP: {currentHP}/{data.MaxHP}");

        if(currentHP <= 0)
        {
            // a unit that can't fall in this battle (BattleManager > Units That Can't Fall): it rallies instead
            if (BattleManager.Instance != null && BattleManager.Instance.CantFall(this))
            {
                currentHP = 1;
                if (!rallying) StartCoroutine(LastStandRoutine());
                return;
            }
            Die();
        }
    }

    // ---- last stand: shout, the healing effect, all HP back (the number and the HP bar show it)
    private bool rallying;
    public bool Rallying => rallying;

    private IEnumerator LastStandRoutine()
    {
        rallying = true;
        HoldTurn();                                     // the turn waits for it, like for a death
        yield return new WaitForSeconds(0.6f);          // the blow's hit reaction first

        Animator a = GetComponentInChildren<Animator>();
        string state = BattleManager.Instance != null ? BattleManager.Instance.lastStandState : "";
        float clip = 1.5f;
        if (a != null && !string.IsNullOrEmpty(state) && a.HasState(0, Animator.StringToHash(state)))
        {
            a.CrossFadeInFixedTime(state, 0.15f, 0);
            yield return null; yield return null;
            clip = Mathf.Clamp(a.GetNextAnimatorStateInfo(0).length > 0f ? a.GetNextAnimatorStateInfo(0).length : a.GetCurrentAnimatorStateInfo(0).length, 0.8f, 4f);
        }
        yield return new WaitForSeconds(clip * 0.35f);  // the shout rises...

        // ...the healing effect and all the HP back
        var fx = Resources.Load<GameObject>("Effects/HealPotion/HealPotion_Red");
        if (fx != null) Destroy(Instantiate(fx, transform.position + Vector3.up * 0.02f, Quaternion.identity), 3f);
        MiniHPBarsUI.ShowFor(this);
        Heal(data != null ? data.MaxHP : 0);
        MiniHPBarsUI.HideSoon();

        yield return new WaitForSeconds(clip * 0.65f);
        ReleaseTurnHold();
        rallying = false;
    }

    private void Die()
    {
        Debug.Log($"{name} died");

        // the death is shown first: the turn / phase does not move on (no banner, no dialogue) until it is
        HoldTurn();

        if (currentTile != null)
        {
            currentTile.ClearOccupant();
        }

        // Se a unidade que morreu era a selecionada ou a do turno atual,
        // fecha o menu de ação imediatamente e encerra o turno para o jogo não travar
        if (UnitActionController.Instance != null && UnitActionController.Instance.SelectedUnit == this)
        {
            ActionMenuController.Instance?.Hide();
        }

        if (TurnManager.Instance != null && TurnManager.Instance.CurrentUnit == this)
        {
            ActionMenuController.Instance?.Hide();
            TurnManager.Instance.EndTurn(this);
        }

        // Fire the event immediately so AI and turn managers know it's dead
        OnDied?.Invoke(this);
        BattleStats.RecordFall(this, GameDifficulty.DefeatIsWithdraw(this));   // the victory scene: knocked out or dead
        
        StartCoroutine(DieRoutine());
    }

    private IEnumerator DieRoutine()
    {
        // a playable character on Rookie (or in a battle where nobody dies): no death animation, no blood,
        // it just withdraws in a fade after the hit reaction
        if (GameDifficulty.DefeatIsWithdraw(this))
        {
            yield return new WaitForSeconds(0.7f);
            yield return DeathAftermath.FadeBody(this, 1.2f);
            BattleManager.Instance?.CheckBattleEnd();
            ReleaseTurnHold();
            Destroy(gameObject);
            yield break;
        }

        // 1) the death animation, right away (nothing else moves on meanwhile)
        visual?.TriggerDeath();
        yield return new WaitForSeconds(1.5f);
        // on stairs / a slope the body follows the steps instead of going into them (once the fall has ended)
        Animator deathAnim = GetComponentInChildren<Animator>();
        float waited = 1.5f;
        while (waited < 3.6f && deathAnim != null &&
               (deathAnim.IsInTransition(0) || deathAnim.GetCurrentAnimatorStateInfo(0).normalizedTime < 0.98f))
        { waited += Time.deltaTime; yield return null; }
        yield return DeathAftermath.LayOnSlope(this, 0.35f);
        if (waited < 2.15f) yield return new WaitForSeconds(2.15f - waited);

        // 2) the body lies on the ground: blood spreads under it (the stain stays; the tile was freed in Die())
        const float bloodSeconds = 1.4f;
        DeathAftermath.SpreadBlood(this, bloodSeconds);
        yield return new WaitForSeconds(bloodSeconds * 0.8f);

        // 3) the death has been shown: the battle may end, the turn moves on, a death dialogue may start
        BattleManager.Instance?.CheckBattleEnd();
        ReleaseTurnHold();

        // a death event (dialogue) of the BattleScenarioDirector is playing: the body stays in its blood until it ends
        yield return null;
        var director = FindFirstObjectByType<BattleScenarioDirector>();
        float hold = 0f;
        while (director != null && director.IsPlaying && hold < 120f) { hold += Time.deltaTime; yield return null; }

        // 4) the body fades out; the stain stays
        yield return DeathAftermath.FadeBody(this, 1f);
        Destroy(gameObject);
    }
}

public enum UnitTeam
{
    Player,
    Enemy,
    // AI-controlled unit fighting on the player's side.
    Ally
}