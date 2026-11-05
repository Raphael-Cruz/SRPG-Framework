
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class CombatPresentationController : MonoBehaviour
{
    public static CombatPresentationController Instance { get; private set; }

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
    }

    [Header("Hit Impact")]
    [Tooltip("Used when the attacker's UnitData has no Impact Profile.")]
    [SerializeField] private ImpactProfile defaultImpact;

    private bool pendingCrit;
    private int hitCount;

    // The attacker's CLONE on the combat stage.
    public Transform AttackerStageTransform =>
        clonedAttackerVisual != null ? clonedAttackerVisual.transform : null;

    // The AttackPresentation of the attack being shown: the skill's own, or the
    // attacker's standard attack. Null = legacy behavior (ImpactProfile only).
    private AttackPresentation currentPresentation;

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
    }

    private bool attackerHasHitEvents;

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
    public IEnumerator WaitForFirstHitRoutine(float fallbackSeconds, float timeout = 3f)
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
        if (!isInCombatView) return;

        hitCount++;
        PlayImpact(intensity);
    }

    // Safety net: if the attack clip has no hit event at all, one full impact
    // still happens when damage is applied.
    public void EnsureImpactPlayed()
    {
        if (isInCombatView && hitCount == 0 && !attackerHasHitEvents)
        {
            hitCount++;
            PlayImpact(1f);
        }
    }

    private bool pendingMiss;

    /// <summary>The coming attack misses: the hit events do not make the defender react.</summary>
    public void SetMiss(bool miss) { pendingMiss = miss; }

    private void PlayImpact(float intensity)
    {
        if (pendingMiss) return;            // missed: no flinch, no shake, no hit sound
        ImpactProfile profile = CurrentProfile();

        if (profile == null) return;

        float k = intensity * (pendingCrit ? profile.critMultiplier : 1f);

        // Defender: hit animation, backstep and flash (after an optional delay)
        StartCoroutine(DefenderReactionRoutine(profile, intensity, k));

        // 2) Screen shake on the combat camera
        if (combatCamera != null)
        {
            CameraShake shake = combatCamera.GetComponent<CameraShake>();
            if (shake == null) shake = combatCamera.gameObject.AddComponent<CameraShake>();
            shake.Shake(profile.shakeAmplitude * k, profile.shakeDuration, profile.shakeFrequency);
        }

        // 3) Sound
        if (profile.hitSound != null)
        {
            Vector3 at = combatCamera != null ? combatCamera.transform.position : Vector3.zero;
            AudioSource.PlayClipAtPoint(profile.hitSound, at, profile.hitSoundVolume);
        }
    }

    // When the DEFENDER feels the hit. Starts profile.defenderReactionDelay
    // seconds after the attacker's hit frame (0 = same instant).
    private IEnumerator DefenderReactionRoutine(ImpactProfile profile, float intensity, float k)
    {
        if (profile.defenderReactionDelay > 0f)
            yield return new WaitForSeconds(profile.defenderReactionDelay);

        if (!isInCombatView) yield break;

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

    public void TriggerDefenderDeathAnimation()
    {
        if (clonedDefenderVisual != null)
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
