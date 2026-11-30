
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class CombatPresentationController : MonoBehaviour
{
    public static CombatPresentationController Instance { get; private set; }

    [Header("Battlefloor (combat stage)")]
    [Tooltip("OFF (default): every attack plays on the grid, with the real units. ON: normal attacks open the " +
             "Battlefloor stage (e.g. a boss battle). A skill can also open it on its own (AbilityData > Use Battlefloor).")]
    [SerializeField] private bool useBattlefloor = false;
    public bool UseBattlefloor => useBattlefloor;

    [Header("Grid fights")]
    [Tooltip("Seconds to wait after the animations of a grid attack before the game goes on.")]
    [SerializeField] private float gridHoldAfterAnimations = 0.3f;
    [Tooltip("Seconds the death animation is watched before the game goes on (the unit is removed by itself later).")]
    [SerializeField] private float gridDeathWatch = 1.2f;
    [Tooltip("Strength of the camera shake on grid hits (1 = same feel as the old combat stage; 0 = no shake).")]
    [SerializeField] private float gridShakeStrength = 1f;
    [Tooltip("Seconds the defender takes to turn and face the attacker.")]
    [SerializeField] private float gridFaceTurnTime = 0.15f;

    private bool isGridFight;
    /// <summary>True while an attack is being shown, on the stage or on the grid.</summary>
    private bool IsPresenting => isInCombatView || isGridFight;
    /// <summary>An attack is being shown right now (on the grid or at the Battlefloor).</summary>
    public bool IsShowingAttack => IsPresenting;

    [Header("Setups")]
    [SerializeField] private GameObject tacticalSetup;
    [SerializeField] private GameObject combatSetup;

    [Header("Cameras")]
    [SerializeField] private Camera tacticalCamera;
    [SerializeField] private Camera combatCamera;

    [Header("Fade")]
    [SerializeField] private Image fadeImage;
    [SerializeField] private float fadeDuration = 0.25f;

    private bool isInCombatView;
    public bool IsInCombatView => isInCombatView;

    [Header("UI escondida no Battlefloor")]
    [Tooltip("Objetos de UI que somem enquanto o Battlefloor esta aberto (ex.: Turn Order Roulette, Terrain Info). " +
             "So os que estavam LIGADOS sao desligados, e so esses voltam ao sair.")]
    [SerializeField] private GameObject[] hideDuringCombat;

    private readonly System.Collections.Generic.List<GameObject> hiddenByCombat = new System.Collections.Generic.List<GameObject>();

    private void HideCombatUI()
    {
        hiddenByCombat.Clear();
        if (hideDuringCombat == null) return;

        foreach (GameObject go in hideDuringCombat)
        {
            if (go == null || !go.activeSelf) continue;
            go.SetActive(false);
            hiddenByCombat.Add(go);
        }
    }

    private void RestoreCombatUI()
    {
        foreach (GameObject go in hiddenByCombat)
            if (go != null) go.SetActive(true);
        hiddenByCombat.Clear();
    }

    [Header("Combat Stage Points")]
    [SerializeField] private Transform attackerSpawn;
    [SerializeField] private Transform defenderSpawn;

    // Real data references for your future UI
    public Unit ActiveAttacker { get; private set; }
    public Unit ActiveDefender { get; private set; }

    // The defender's CLONE standing on the combat stage (null outside combat view).
    // Projectiles and effects aim at this, not at the real unit on the grid.
    public Transform DefenderStageTransform =>
        clonedDefenderVisual != null ? clonedDefenderVisual.transform : null;

    // Cloned visual references to play animations
    private UnitVisual clonedAttackerVisual;
    private UnitVisual clonedDefenderVisual;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        // the black fade is only a picture: its canvas must never take a click meant for the map
        if (fadeImage != null)
        {
            fadeImage.raycastTarget = false;
            Canvas fadeCanvas = fadeImage.canvas;
            var gr = fadeCanvas != null ? fadeCanvas.GetComponent<UnityEngine.UI.GraphicRaycaster>() : null;
            bool clickable = false;
            if (gr != null)
                foreach (var g in fadeCanvas.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
                    if (g.raycastTarget) { clickable = true; break; }
            if (gr != null && !clickable) gr.enabled = false;   // nothing on the fade's canvas is meant to be clicked
        }

        Debug.Log("[CombatPresentationController] Awake -> Iniciando SetTacticalViewImmediate");
        SetTacticalViewImmediate();
    }

    public IEnumerator EnterCombatViewRoutine(Unit attacker, Unit defender)
    {
        Debug.Log("[CombatPresentationController] EnterCombatViewRoutine chamado!");
        if (isInCombatView)
            yield break;

        ActiveAttacker = attacker;
        ActiveDefender = defender;

        isInCombatView = true;

        // 1. Fade to black
        Debug.Log("[CombatPresentationController] Iniciando Fade Out (para preto)...");
        yield return Fade(1f);
        Debug.Log("[CombatPresentationController] Fade Out concluído!");

        HideCombatUI();

        // Turn off glow/tint effects BEFORE cloning, so the clones copy the
        // plain materials instead of a frozen mid-pulse tint.
        SetUnitEffectsSuppressed(true);

        // 2. Setup the Clones in the dark
        Debug.Log("[CombatPresentationController] Spawnando Clones...");
        try { SpawnClones(); } catch (System.Exception e) { Debug.LogError("Erro no SpawnClones: " + e); }

        // 3. Switch setups and cameras
        Debug.Log("[CombatPresentationController] Trocando Setups e Câmeras...");
        if (tacticalSetup != null) tacticalSetup.SetActive(false);
        if (combatSetup != null) combatSetup.SetActive(true);
        if (tacticalCamera != null) tacticalCamera.gameObject.SetActive(false);
        if (combatCamera != null) combatCamera.gameObject.SetActive(true);

        // 4. Fade back in
        Debug.Log("[CombatPresentationController] Iniciando Fade In (voltando para transparente)...");
        yield return Fade(0f);
        Debug.Log("[CombatPresentationController] Fade In concluído! Palco revelado.");
    }

    public IEnumerator ExitCombatViewRoutine()
    {
        Debug.Log("[CombatPresentationController] ExitCombatViewRoutine chamado!");
        if (!isInCombatView)
            yield break;

        // 1. Fade to black
        yield return Fade(1f);

        // 2. Switch setups and cameras back
        if (combatSetup != null) combatSetup.SetActive(false);
        if (tacticalSetup != null) tacticalSetup.SetActive(true);
        if (combatCamera != null) combatCamera.gameObject.SetActive(false);
        if (tacticalCamera != null) tacticalCamera.gameObject.SetActive(true);

        // 3. Destroy clones, bring the tactical glow/tint effects back and clear data
        DestroyClones();
        SetUnitEffectsSuppressed(false);
        RestoreCombatUI();
        ActiveAttacker = null;
        ActiveDefender = null;

        // 4. Fade back in
        yield return Fade(0f);

        isInCombatView = false;
    }

    // --- Helpers to trigger animations from CombatSystem ---
    public void TriggerAttackerAnimation()
    {
        if (clonedAttackerVisual != null)
            clonedAttackerVisual.TriggerAttack(currentPresentation);
            PlayCastVfx(clonedAttackerVisual.transform);
    }

    [Header("Hit Impact")]
    [Tooltip("Used when the attacker's UnitData has no Impact Profile.")]
    [SerializeField] private ImpactProfile defaultImpact;

    private bool pendingCrit;
    private int hitCount;

    // The attacker's CLONE on the combat stage.
    public Transform AttackerStageTransform =>
        clonedAttackerVisual != null ? clonedAttackerVisual.transform : null;

    // The SkillPresentation of the attack being shown: the skill's own, or the
    // attacker's standard attack. Null = legacy behavior (ImpactProfile only).
    private SkillPresentation currentPresentation;

    // Call right before the attack animation starts.
    public void PrepareImpact(bool isCrit, AbilityData ability = null)
    {
        pendingCrit = isCrit;
        hitCount = 0;

        currentPresentation = null;
        if (ability != null && ability.Presentation != null)
            currentPresentation = ability.Presentation;
        else if (ActiveAttacker != null && ActiveAttacker.Data != null && ActiveAttacker.Data.StandardAttack != null)
            currentPresentation = ActiveAttacker.Data.StandardAttack;

        // Does the attacker's animation define its own hits? If so, those are the
        // ONLY hits: no automatic default impact is added on top of them.
        attackerHasHitEvents = clonedAttackerVisual != null &&
                               (clonedAttackerVisual.ClipsHaveEvent("OnHit", "OnHitWithIntensity") || ArrowDrivesHit(clonedAttackerVisual));

        // a skill projectile thrown by a unit WITHOUT its own arrow events: the hit lands when it arrives
        // (the clip's OnHit events are ignored then)
        ProjectileDrivesHit = currentPresentation != null && currentPresentation.projectile != null &&
                              !(clonedAttackerVisual != null && ArrowDrivesHit(clonedAttackerVisual));
        if (ProjectileDrivesHit) attackerHasHitEvents = true;
    }

    private bool attackerHasHitEvents;

    /// <summary>The SkillPresentation of the attack being shown (null = none).</summary>
    public SkillPresentation CurrentPresentation => currentPresentation;
    /// <summary>The attack being shown misses (projectiles fly past the target).</summary>
    public bool PendingMiss => pendingMiss;
    /// <summary>The hit comes from the skill's projectile arriving (not from the clip's OnHit events).</summary>
    public bool ProjectileDrivesHit { get; private set; }

    // An archer whose hit is the arrow touching the enemy (needs a FireArrow event in its clips).
    private static bool ArrowDrivesHit(UnitVisual visual)
    {
        if (visual == null) return false;
        ArrowAnimationAttackEvent arrow = visual.GetComponentInChildren<ArrowAnimationAttackEvent>(true);
        return arrow != null && arrow.DrivesHit && visual.ClipsHaveEvent("FireArrow");
    }

    // Impact feel: the presentation's profile, else the unit's, else the default.
    private ImpactProfile CurrentProfile()
    {
        if (currentPresentation != null && currentPresentation.impactProfile != null)
            return currentPresentation.impactProfile;

        if (ActiveAttacker != null && ActiveAttacker.Data != null && ActiveAttacker.Data.ImpactProfile != null)
            return ActiveAttacker.Data.ImpactProfile;

        return defaultImpact;
    }

    // Where the attacker should run to and how it returns. False = the attacker
    // does not move at all. RANGED units never approach, whatever the asset says.
    private bool TryGetApproach(out float stopDistance, out float runSpeed, out float walkBackSpeed, out ReturnMode returnMode)
    {
        stopDistance = 0f;
        runSpeed = 6f;
        walkBackSpeed = 2.5f;
        returnMode = ReturnMode.WalkBack;

        if (ActiveAttacker == null || ActiveAttacker.Data == null || !ActiveAttacker.Data.IsMelee)
            return false; // ranged: attacks from where it stands

        if (currentPresentation != null)
        {
            if (currentPresentation.approach == ApproachMode.None) return false;

            stopDistance = currentPresentation.stopDistance;
            runSpeed = currentPresentation.runSpeed;
            walkBackSpeed = currentPresentation.walkBackSpeed;
            returnMode = currentPresentation.returnMode;
            return stopDistance > 0f;
        }

        // Legacy: units without a Standard Attack use the ImpactProfile's approach fields.
        ImpactProfile legacy = CurrentProfile();
        if (legacy == null) return false;

        stopDistance = legacy.approachStopDistance;
        runSpeed = legacy.runSpeed;
        walkBackSpeed = legacy.walkBackSpeed;
        return stopDistance > 0f;
    }

    // Before the attack animation: a melee attacker RUNS to the enemy (running
    // animation) until it is stopDistance away. Does nothing for ranged units or
    // when the presentation says Approach = None.
    public IEnumerator ApproachRoutine()
    {
        if (!isInCombatView) yield break;

        if (!TryGetApproach(out float stop, out float run, out _, out _)) yield break;

        Transform attacker = AttackerStageTransform;
        Transform defender = DefenderStageTransform;
        if (attacker == null || defender == null || clonedAttackerVisual == null) yield break;

        Vector3 toDefender = defender.position - attacker.position;
        toDefender.y = 0f;
        float distance = toDefender.magnitude;
        if (distance <= stop + 0.05f || distance < 0.0001f) yield break;

        Vector3 target = attacker.position + toDefender.normalized * (distance - stop);
        yield return GetHitEvent(clonedAttackerVisual).RunToRoutine(target, run);
    }

    // The per-character stage script (lunge, backstep, glow). Normally already on
    // the Animator object; added here if the prefab doesn't have it.
    private static AttackHitEvent GetHitEvent(UnitVisual visual)
    {
        AttackHitEvent ev = visual.GetComponentInChildren<AttackHitEvent>(true);
        if (ev == null) ev = visual.gameObject.AddComponent<AttackHitEvent>();
        return ev;
    }

    // Waits for the first hit event of the attack (the damage lands on it).
    // With no hit events in the animation, waits fallbackSeconds like before.
    public IEnumerator WaitForFirstHitRoutine(float fallbackSeconds, float timeout = 8f)   // safety only: long draws (Ingrid fires at 3.1 s)
    {
        if (!attackerHasHitEvents)
        {
            yield return new WaitForSeconds(fallbackSeconds);
            yield break;
        }

        float t = 0f;
        while (hitCount == 0 && t < timeout)
        {
            t += Time.deltaTime;
            yield return null;
        }
    }

    // Called by each "OnHit" / "OnHitWithIntensity" Animation Event (AttackHitEvent).
    // An attack can have several hits; each one plays its own impact.
    // intensity: 1 = full hit, lower = lighter (see ImpactProfile thresholds).
    public void NotifyHit(float intensity = 1f)
    {
        if (!IsPresenting) return;

        hitCount++;
        PlayImpact(intensity);
    }

    // Safety net: if the attack clip has no hit event at all, one full impact
    // still happens when damage is applied.
    public void EnsureImpactPlayed()
    {
        if (IsPresenting && hitCount == 0 && !attackerHasHitEvents)
        {
            hitCount++;
            PlayImpact(1f);
        }
    }

    private bool pendingMiss;
    private bool missSoundPlayed;

    [Header("Miss")]
    [Tooltip("Played when ANY attack misses (the weapon / arrow cutting the air).")]
    [SerializeField] private AudioClip missSound;
    [Range(0f, 1f)] [SerializeField] private float missSoundVolume = 1f;

    /// <summary>The coming attack misses: the hit events do not make the defender react.</summary>
    public void SetMiss(bool miss) { pendingMiss = miss; missSoundPlayed = false; }

    // 2D, at the camera that is showing the fight
    private void PlaySfx(AudioClip clip, float volume)
    {
        if (clip == null) return;
        Camera cam = isInCombatView ? combatCamera : Camera.main;
        Vector3 at = cam != null ? cam.transform.position : Vector3.zero;
        AudioManager.PlayAt(clip, at, volume, AudioCategory.SFX, 0f);
    }

    // ---- SkillPresentation effects ----

    // the effect on the target where the blow lands (each hit)
    private void PlayHitVfx()
    {
        SkillPresentation p = currentPresentation;
        if (p == null || p.hitVfx == null) return;
        Transform target = DefenderStageTransform;
        if (target == null) return;
        Transform from = AttackerStageTransform;
        Vector3 dir = from != null ? target.position - from.position : target.forward;
        dir.y = 0f;
        Quaternion rot = dir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(-dir.normalized) : Quaternion.identity;  // facing the attacker
        SkillPresentation.PlayVfx(p.hitVfx, SkillPresentation.AnchorPoint(target, p.hitVfxAnchor), rot, p.hitVfxScale);
    }

    // the effect and sound on the user when the skill's animation starts (and its projectile, for non-archers)
    private void PlayCastVfx(Transform caster)
    {
        SkillPresentation p = currentPresentation;
        if (p == null || caster == null) return;
        if (ProjectileDrivesHit) StartCoroutine(LaunchProjectileRoutine(caster, p));
        Unit casterUnit = caster.GetComponentInParent<Unit>();
        if (casterUnit != null) SkillChargeEffect.Begin(casterUnit, p, DefenderStageTransform);   // charge-and-release aura
        if (p.castVfx != null)
            SkillPresentation.PlayVfx(p.castVfx, SkillPresentation.AnchorPoint(caster, p.castVfxAnchor), caster.rotation, p.castVfxScale);
        if (p.castSound != null) PlaySfx(p.castSound, p.castSoundVolume);
    }

    private IEnumerator LaunchProjectileRoutine(Transform caster, SkillPresentation p)
    {
        if (p.projectileLaunchDelay > 0f) yield return new WaitForSeconds(p.projectileLaunchDelay);
        Transform target = DefenderStageTransform;
        if (caster == null || target == null) { NotifyHit(1f); yield break; }
        Vector3 from = SkillPresentation.AnchorPoint(caster, p.projectileLaunchAnchor) + caster.forward * 0.4f;
        GameObject proj = Instantiate(p.projectile, from, Quaternion.LookRotation(caster.forward));
        proj.transform.localScale = p.projectile.transform.localScale * p.projectileScale;
        ProjectileFlight.Launch(proj, target, p.projectileSpeed, p.projectileArc, pendingMiss, p.projectileTipAxis,
                                () => NotifyHit(1f));
    }

    private void PlayImpact(float intensity)
    {
        if (pendingMiss)                    // missed: no flinch, no shake; only the swoosh (once per attack)
        {
            if (!missSoundPlayed)
            {
                missSoundPlayed = true;
                PlaySfx(missSound, missSoundVolume);
                if (clonedDefenderVisual != null) clonedDefenderVisual.TriggerDodge();   // the defender dodges the blow
                if (currentPresentation != null && currentPresentation.hitVfxOnMiss) PlayHitVfx();
            }
            return;
        }
        ImpactProfile profile = CurrentProfile();

        if (profile == null) return;

        float k = intensity * (pendingCrit ? profile.critMultiplier : 1f);

        // Defender: hit animation, backstep and flash (after an optional delay)
        StartCoroutine(DefenderReactionRoutine(profile, intensity, k));

        // 2) Screen shake: the combat camera on the stage; on the grid, the tactical camera's own shake
        //    (CameraController adds it on top of its movement, so they never fight)
        if (isInCombatView && combatCamera != null)
        {
            CameraShake shake = combatCamera.GetComponent<CameraShake>();
            if (shake == null) shake = combatCamera.gameObject.AddComponent<CameraShake>();
            shake.Shake(profile.shakeAmplitude * k, profile.shakeDuration, profile.shakeFrequency);
        }
        else if (isGridFight && CameraController.Instance != null)
        {
            CameraController.Instance.Shake(profile.shakeAmplitude * k * gridShakeStrength, profile.shakeDuration, profile.shakeFrequency);
        }

        // the skill's effect where the blow lands (SkillPresentation > Impact)
        PlayHitVfx();

        // 3) Sound: the skill's own hit sounds, else the attacker's own (all together: weapon + flesh),
        //    else its damage type's, else the profile's
        UnitData data = ActiveAttacker != null ? ActiveAttacker.Data : null;
        bool own = false;
        if (currentPresentation != null && currentPresentation.hitSounds != null)
            foreach (AudioClip clip in currentPresentation.hitSounds)
                if (clip != null) { PlaySfx(clip, currentPresentation.hitSoundVolume); own = true; }
        if (!own && data != null && data.HitSounds != null)
            foreach (AudioClip clip in data.HitSounds)
                if (clip != null) { PlaySfx(clip, data.HitSoundVolume); own = true; }
        // no sounds of its own: the default of its damage type (Resources/Audio/HitSounds), else the profile's
        if (!own && data != null)
        {
            AudioClip[] byType = HitSounds.For(data.AttackDamageType, out float typeVolume);
            if (byType != null)
                foreach (AudioClip clip in byType)
                    if (clip != null) { PlaySfx(clip, typeVolume); own = true; }
        }
        if (!own) PlaySfx(profile.hitSound, profile.hitSoundVolume);
    }

    // When the DEFENDER feels the hit. Starts profile.defenderReactionDelay
    // seconds after the attacker's hit frame (0 = same instant).
    private IEnumerator DefenderReactionRoutine(ImpactProfile profile, float intensity, float k)
    {
        if (profile.defenderReactionDelay > 0f)
            yield return new WaitForSeconds(profile.defenderReactionDelay);

        if (!IsPresenting) yield break;

        // Reaction animation (Impact clip) only on hits strong enough
        if (profile.playHitAnimation && intensity >= profile.hitAnimMinIntensity && clonedDefenderVisual != null)
            clonedDefenderVisual.TriggerHit();

        Transform defender = DefenderStageTransform;
        Transform attacker = AttackerStageTransform;
        if (defender == null) yield break;

        Vector3 away = attacker != null ? defender.position - attacker.position : -defender.forward;
        away.y = 0f;

        // Backstep only on hits strong enough; the flash always plays.
        GetHitEvent(clonedDefenderVisual).React(profile, away, k, intensity >= profile.backstepMinIntensity);
    }

    [Header("End of Combat")]
    [Tooltip("Seconds to wait AFTER the last animation finishes before returning to the tactical floor.")]
    [SerializeField] private float holdAfterAnimations = 1f;

    // Waits for the attacker's attack and the defender's death (if triggered)
    // to really finish, then holds a little longer before leaving the stage.
    public IEnumerator WaitForAnimationsRoutine()
    {
        if (clonedAttackerVisual != null)
            yield return clonedAttackerVisual.WaitForTriggeredAnimation();

        // If the attacker ran forward, walk it back to its spot.
        if (clonedAttackerVisual != null)
        {
            AttackHitEvent mover = clonedAttackerVisual.GetComponentInChildren<AttackHitEvent>(true);
            if (mover != null && mover.IsDisplaced)
            {
                TryGetApproach(out _, out _, out float walkBack, out ReturnMode returnMode);

                if (returnMode == ReturnMode.WalkBack)
                    yield return mover.WalkBackRoutine(walkBack);
                else if (returnMode == ReturnMode.Instant)
                    mover.SnapBack();
                // ReturnMode.Stay: leaves it where it ended
            }
        }

        if (clonedDefenderVisual != null)
            yield return clonedDefenderVisual.WaitForTriggeredAnimation();

        yield return new WaitForSeconds(holdAfterAnimations);
    }

    // ------------------------------------------------------------------ grid fights

    // The attack clip has played to its end (or the Animator is back in a looping state such as Idle).
    private static bool AttackClipOver(Animator anim)
    {
        if (anim == null) return true;
        if (anim.IsInTransition(0)) return false;
        AnimatorStateInfo st = anim.GetCurrentAnimatorStateInfo(0);
        return st.loop || st.normalizedTime >= 1f;
    }

    // Moves a unit to 'spot' on the grid while it keeps facing 'face': going AWAY from it with the walking-back
    // animation (IsWalkingBack), going TOWARD it with the move animation; a glide if the controller has neither.
    private IEnumerator StepTo(Unit unit, Vector3 spot, Transform face, float speed)
    {
        if (unit == null) yield break;
        Transform body = unit.transform;
        UnitVisual visual = unit.Visual;
        Vector3 move = spot - body.position; move.y = 0f;
        if (move.sqrMagnitude < 0.0004f) { body.position = spot; yield break; }

        bool backwards = face != null && Vector3.Dot(move, face.position - body.position) < 0f;
        bool walkBackAnim = false;
        Animator anim = unit.GetComponentInChildren<Animator>();
        int restHash = anim != null ? anim.GetCurrentAnimatorStateInfo(0).shortNameHash : 0;   // Idle: where it comes back to
        if (visual != null)
        {
            if (backwards) walkBackAnim = visual.SetWalkingBack(true);
            else visual.SetRunning(true);
        }

        float t = 0f, timeout = 3f;
        while (t < timeout && (spot - body.position).sqrMagnitude > 0.0004f && unit != null)
        {
            t += Time.deltaTime;
            body.position = Vector3.MoveTowards(body.position, spot, speed * Time.deltaTime);
            if (face != null)
            {
                Vector3 look = face.position - body.position; look.y = 0f;
                if (look.sqrMagnitude > 0.0001f) body.rotation = Quaternion.LookRotation(look.normalized);
            }
            yield return null;
        }
        if (unit == null) yield break;
        body.position = spot;

        if (visual != null)
        {
            if (backwards) { if (walkBackAnim) visual.SetWalkingBack(false); }
            else visual.SetRunning(false);
            yield return visual.WaitUntilAnimatorSettled();
            // fully back in Idle before what comes next (the attack remembers the state it leaves and returns to it)
            for (float w = 0f; anim != null && w < 1f && (anim.IsInTransition(0) || anim.GetCurrentAnimatorStateInfo(0).shortNameHash != restHash); w += Time.deltaTime)
                yield return null;
        }
    }

    /// <summary>
    /// Shows an attack ON THE GRID with the real units (no stage, no clones), using the same presentation as the
    /// Battlefloor: the attacker's attack animation (its SkillPresentation / trigger), the damage landing on the
    /// animation's hit event, the defender's hit reaction and flash, the impact sound. applyDamage is called at the
    /// hit (damage / MISS numbers appear over the real unit); a unit that dies plays its own death animation.
    /// </summary>
    public IEnumerator GridAttackRoutine(Unit attacker, Unit defender, bool isCrit, bool isMiss, AbilityData ability, System.Action applyDamage, int hits = 1)
    {
        if (attacker == null || defender == null) { applyDamage?.Invoke(); yield break; }

        ActiveAttacker = attacker;
        ActiveDefender = defender;
        clonedAttackerVisual = attacker.Visual;          // the real units play the parts
        clonedDefenderVisual = defender.Visual;
        isGridFight = true;
        MiniHPBarsUI.Show(attacker, defender);           // the two mini HP bars (player side / enemy side)

        // both turn to face each other (the defender stays facing the attacker afterwards).
        // Facing has no combat rule (no attack-from-behind bonus), so this is only visual.
        Vector3 dir = defender.transform.position - attacker.transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f)
        {
            Quaternion aFrom = attacker.transform.rotation, aTo = Quaternion.LookRotation(dir.normalized);
            Quaternion dFrom = defender.transform.rotation, dTo = Quaternion.LookRotation(-dir.normalized);
            for (float t = 0f; t < gridFaceTurnTime; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / gridFaceTurnTime);
                if (attacker != null) attacker.transform.rotation = Quaternion.Slerp(aFrom, aTo, k);
                if (defender != null) defender.transform.rotation = Quaternion.Slerp(dFrom, dTo, k);
                yield return null;
            }
            if (attacker != null) attacker.transform.rotation = aTo;
            if (defender != null) defender.transform.rotation = dTo;
        }

        PrepareImpact(isCrit, ability);
        SetMiss(isMiss);

        // a lunging clip needs room: step back to the presentation's strike distance first (SkillPresentation > Spacing)
        Vector3 tilePosition = attacker.transform.position;
        bool spaced = false;
        if (currentPresentation != null && currentPresentation.strikeDistance > 0f && attacker.Visual != null)
        {
            Vector3 away = attacker.transform.position - defender.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude > 0.0001f && away.magnitude < currentPresentation.strikeDistance - 0.05f)
            {
                Vector3 spot = defender.transform.position + away.normalized * currentPresentation.strikeDistance;
                spot.y = tilePosition.y;
                yield return StepTo(attacker, spot, defender.transform, currentPresentation.strikeStepBackSpeed);
                spaced = true;
            }
        }

        if (attacker.Visual != null)
        {
            attacker.Visual.AttackTarget = defender.transform;   // archers: where the arrow flies
            attacker.Visual.TriggerAttack(currentPresentation);
            PlayCastVfx(attacker.transform);
        }

        // the damage lands on the animation's first hit (or after 0.5 s when the clip has no hit event)
        yield return WaitForFirstHitRoutine(0.5f);
        EnsureImpactPlayed();
        applyDamage?.Invoke();

        // a multi-hit skill (AbilityData.Hits): each further hit lands on the clip's next hit event (OnHit /
        // OnHitWithIntensity); hits the clip has no event for land when it ends. A miss misses them all; a target
        // that dies takes no more.
        if (!isMiss)
        {
            Animator attackerAnim = attacker != null ? attacker.GetComponentInChildren<Animator>() : null;
            for (int landed = 1; landed < hits; landed++)
            {
                float waited = 0f;
                while (hitCount <= landed && waited < 6f && !AttackClipOver(attackerAnim))
                {
                    waited += Time.deltaTime;
                    yield return null;
                }
                if (defender == null || !defender.IsAlive) break;
                if (hitCount <= landed) { hitCount++; PlayImpact(1f); }          // no event left for it: its own impact
                applyDamage?.Invoke();
            }
        }

        // let the attack finish (a lunge walks back to the tile)
        if (attacker != null && attacker.Visual != null)
        {
            yield return attacker.Visual.WaitForTriggeredAnimation();
            AttackHitEvent mover = attacker.Visual.GetComponentInChildren<AttackHitEvent>(true);
            if (mover != null && mover.IsDisplaced) mover.SnapBack();

            // stepped back for room: back onto its tile
            if (spaced && attacker != null)
            {
                // in its own turn the clip holds its last frame (the Animator leaves attacks only with isActiveTurn
                // off): back to Idle first, so the move animation can play while it walks onto the tile
                if (attacker.IsAlive && attacker.Visual != null)
                {
                    yield return attacker.Visual.ReturnToIdleKeepingTurn();
                    yield return new WaitForSeconds(0.2f);
                }
                if (attacker != null && attacker.IsAlive && currentPresentation != null)
                    yield return StepTo(attacker, tilePosition, defender != null ? defender.transform : null, currentPresentation.strikeReturnSpeed);
                if (attacker != null) attacker.transform.position = tilePosition;
            }

            // its turn goes on (it may still move): out of the attack's last frame, back to Idle
            if (attacker.IsAlive && TurnManager.Instance != null && TurnManager.Instance.CurrentUnit == attacker)
                StartCoroutine(attacker.Visual.ReturnToIdleKeepingTurn());
        }

        if (defender != null && defender.IsAlive && defender.Visual != null)
            yield return defender.Visual.WaitForTriggeredAnimation();
        else if (defender == null || !defender.IsAlive)
            yield return new WaitForSeconds(gridDeathWatch);     // watch the fall (the unit removes itself)

        yield return new WaitForSeconds(gridHoldAfterAnimations);

        clonedAttackerVisual = null;
        clonedDefenderVisual = null;
        ActiveAttacker = null;
        ActiveDefender = null;
        MiniHPBarsUI.HideSoon();
        isGridFight = false;
    }

    public void TriggerDefenderDeathAnimation()
    {
        if (clonedDefenderVisual != null && !GameDifficulty.DefeatIsWithdraw(ActiveDefender))
            clonedDefenderVisual.TriggerDeath();
    }

    private void SetUnitEffectsSuppressed(bool value)
    {
        ActiveAttacker?.Visual?.SetEffectsSuppressed(value);
        ActiveDefender?.Visual?.SetEffectsSuppressed(value);
    }

    private void SpawnClones()
    {
        if (ActiveAttacker != null && ActiveAttacker.Visual != null && attackerSpawn != null)
        {
            clonedAttackerVisual = Instantiate(ActiveAttacker.Visual, attackerSpawn.position, attackerSpawn.rotation, combatSetup.transform);
        }

        if (ActiveDefender != null && ActiveDefender.Visual != null && defenderSpawn != null)
        {
            clonedDefenderVisual = Instantiate(ActiveDefender.Visual, defenderSpawn.position, defenderSpawn.rotation, combatSetup.transform);
        }
    }

    private void DestroyClones()
    {
        if (clonedAttackerVisual != null) Destroy(clonedAttackerVisual.gameObject);
        if (clonedDefenderVisual != null) Destroy(clonedDefenderVisual.gameObject);
    }

    private IEnumerator Fade(float targetAlpha)
    {
        if (fadeImage == null)
            yield break;

        Color color = fadeImage.color;
        float startAlpha = color.a;
        float elapsed = 0f;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;

            float t = elapsed / fadeDuration;
            t = Mathf.SmoothStep(0f, 1f, t);

            color.a = Mathf.Lerp(startAlpha, targetAlpha, t);
            fadeImage.color = color;

            yield return null;
        }

        color.a = targetAlpha;
        fadeImage.color = color;
    }

    private void SetTacticalViewImmediate()
    {
        Debug.Log("[CombatPresentationController] SetTacticalViewImmediate: Ligando Tático, desligando Combat, Fade alpha 0");
        isInCombatView = false;

        if (tacticalSetup != null)
            tacticalSetup.SetActive(true);

        if (combatSetup != null)
            combatSetup.SetActive(false);

        if (tacticalCamera != null)
            tacticalCamera.gameObject.SetActive(true);

        if (combatCamera != null)
            combatCamera.gameObject.SetActive(false);

        if (fadeImage != null)
        {
            fadeImage.raycastTarget = false; // EVITA QUE A IMAGEM INVISÍVEL ROUBE OS CLIQUES DO MOUSE!
            Color color = fadeImage.color;
            color.a = 0f;
            fadeImage.color = color;
        }
    }
}
