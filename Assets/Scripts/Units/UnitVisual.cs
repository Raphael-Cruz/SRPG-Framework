using System.Collections;
using UnityEngine;

// Handles a unit's on-model visual feedback: selection highlight and the
// "already spent this turn" dimmed/desaturated look.


public class UnitVisual : MonoBehaviour
{
    [Header("Rendering")]
    [SerializeField] private Renderer targetRenderer;

    [Tooltip("Optional extra renderers (e.g. weapon, cape, second mesh). Empty or null entries are ignored.")]
    [SerializeField] private Renderer[] additionalRenderers;

    private readonly System.Collections.Generic.List<Renderer> renderers = new System.Collections.Generic.List<Renderer>();
    // every material of every tinted renderer (a mesh can have several), with its original color
    private readonly System.Collections.Generic.List<Material> materials = new System.Collections.Generic.List<Material>();
    private readonly System.Collections.Generic.List<Color> baseColors = new System.Collections.Generic.List<Color>();

    [Header("Exhausted Look")]
    [Tooltip("0 = no change, 1 = fully grayscale and darkened.")]
    [Range(0f, 1f)]
    [SerializeField] private float exhaustedStrength = 0.6f;

    [Tooltip("Multiplies brightness when exhausted (1 = no darkening).")]
    [Range(0f, 1f)]
    [SerializeField] private float exhaustedBrightness = 0.6f;

    [Tooltip("Color cast of the exhausted look (a cold grey reads as 'out of action').")]
    [SerializeField] private Color exhaustedTint = new Color(0.78f, 0.84f, 1f);

    [Header("Selected Look")]
    [SerializeField] private Color selectionColor = Color.yellow;

    [Tooltip("Pulses between these two tint strengths while selected.")]
    [Range(0f, 1f)]
    [SerializeField] private float selectionMinStrength = 0.1f;

    [Range(0f, 1f)]
    [SerializeField] private float selectionMaxStrength = 0.6f;

    [Tooltip("Pulses per second-ish (radians/sec of the sine wave).")]
    [SerializeField] private float selectionPulseSpeed = 7f;

    [Tooltip("Emission intensity at the peak of the pulse (needs a material with _EmissionColor).")]
    [SerializeField] private float selectionEmissionPeak = 0.25f;

    [Header("Hovered Target Look")]
    [Tooltip("Pulse color when this unit is hovered as an enemy target.")]
    [SerializeField]
    private Color hoverTargetColor = Color.red;

    [Tooltip("Pulse color when this unit is hovered as an ally target (e.g. healing).")]
    [SerializeField]
    private Color hoverAllyColor = Color.green;

    private bool isHoveredTarget;
    private bool hoverIsAlly;


    [Tooltip("Pulses between min and max tint strength while hovered as a target.")]
    [Range(0f, 1f)]
    [SerializeField]
    private float hoverTargetMinStrength = 0.1f;

    [Range(0f, 1f)]
    [SerializeField]
    private float hoverTargetStrength = 0.6f;

    [Tooltip("Pulse speed while hovered as a target (radians/sec of the sine wave).")]
    [SerializeField]
    private float hoverPulseSpeed = 7f;

    [Tooltip("Emission intensity at the peak of the hover pulse (needs a material with _EmissionColor).")]
    [SerializeField]
    private float hoverEmissionPeak = 0.25f;

    // Who this unit is attacking right now on the tactical grid.
    // Set by CombatSystem; read by projectile scripts (ArrowAnimationAttackEvent).
    public Transform AttackTarget { get; set; }

    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private Color baseColor;
    private bool isSelected;
    private bool isExhausted;
    private bool isActiveTurn;

    [Header("Animation")]
    [SerializeField] private Animator animator;
    [SerializeField] private string attackTriggerName = "Attack";
    [SerializeField] private string deathTriggerName = "Death1";
    [Tooltip("Animator Trigger parameter that plays the 'got hit' animation. Must exist in the controller; if it doesn't, nothing happens.")]
    [SerializeField] private string hitTriggerName = "Impact";
    [Tooltip("Animator Trigger parameter that plays the dodge when an attack MISSES this unit (state 'Dodge'). Missing = nothing.")]
    [SerializeField] private string dodgeTriggerName = "Dodge";


    private void Awake()
    {
        if (targetRenderer != null)
        {
            baseColor = targetRenderer.material.color;
            AddRenderer(targetRenderer);
        }

        // Tint every mesh on the unit (body, weapon, shield...), not only the main one, so the
        // exhausted / selected looks cover the whole character. Effects, sprites and world texts are left alone.
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer || r is SpriteRenderer)
                continue;
            if (r.GetComponent<TMPro.TMP_Text>() != null || r.GetComponentInParent<Canvas>() != null)
                continue;
            if (!renderers.Contains(r))
                AddRenderer(r);
        }

        if (additionalRenderers != null)
        {
            foreach (Renderer r in additionalRenderers)
            {
                if (r != null && !renderers.Contains(r))
                    AddRenderer(r);
            }
        }

        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }
        
        if (animator != null)
        {
            animator.applyRootMotion = false;

            // Receiver for the "OnHit" Animation Event (impact frame of attack clips).
            if (animator.GetComponent<AttackHitEvent>() == null)
                animator.gameObject.AddComponent<AttackHitEvent>();
        }
    }

    public void SetWalking(bool isWalking)
    {
        if (animator == null)
        {
            Debug.LogError($"[UnitVisual] animator is NULL on '{gameObject.name}'");
            return;
        }
        animator.SetBool("IsWalking", isWalking);
    }

    public void TriggerAttack()
    {
        if (animator != null)
        {
            // the standard attack is AttackId 0: a skill's id (e.g. Sneak Attack = 1) must not stay behind
            foreach (AnimatorControllerParameter p in animator.parameters)
                if (p.name == "AttackId" && p.type == AnimatorControllerParameterType.Int) { animator.SetInteger("AttackId", 0); break; }
            RememberStateBeforeTrigger();
            animator.SetTrigger(attackTriggerName);
        }
    }

    /// <summary>A spell (a heal, a blessing): the Animator's "Spell" trigger when it has one (e.g. Einer: his normal
    /// attack is a staff blow, his spells the casting clip); without it the attack as before.</summary>
    public void TriggerSpell()
    {
        if (animator != null)
            foreach (AnimatorControllerParameter p in animator.parameters)
                if (p.name == "Spell" && p.type == AnimatorControllerParameterType.Trigger)
                {
                    lastAttackTrigger = "Spell";
                    RememberStateBeforeTrigger();
                    animator.SetTrigger("Spell");
                    return;
                }
        TriggerAttack();
    }

    // ---- Stage locomotion bools (run to the enemy / walk back) ----
    [Header("Stage Movement")]
    [Tooltip("Animator Bool for the run toward the enemy. If missing, IsWalking is used.")]
    [SerializeField] private string runningBoolName = "IsRunning";
    [Tooltip("Animator Bool for walking backwards to the starting spot.")]
    [SerializeField] private string walkingBackBoolName = "IsWalkingBack";

    private bool SetBoolIfExists(string paramName, bool value)
    {
        if (animator == null || string.IsNullOrEmpty(paramName)) return false;

        foreach (AnimatorControllerParameter p in animator.parameters)
        {
            if (p.name == paramName && p.type == AnimatorControllerParameterType.Bool)
            {
                animator.SetBool(paramName, value);
                return true;
            }
        }
        return false;
    }

    public void SetRunning(bool value)
    {
        if (!SetBoolIfExists(runningBoolName, value))
            SetBoolIfExists("IsWalking", value);
    }

    // Returns false when the controller has no such bool (caller then falls back to a glide).
    public bool SetWalkingBack(bool value)
    {
        return SetBoolIfExists(walkingBackBoolName, value);
    }

    // True if any clip of this unit's Animator has an Animation Event with one
    // of these function names (e.g. "OnHit").
    public bool ClipsHaveEvent(params string[] functionNames)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return false;

        foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
        {
            foreach (AnimationEvent ev in clip.events)
            {
                foreach (string name in functionNames)
                    if (ev.functionName == name) return true;
            }
        }
        return false;
    }

    // Plays the "got hit" reaction (Impact clip) on this unit. Safe to call when
    // the controller has no such trigger: it simply does nothing.
    public void TriggerHit()
    {
        if (isDead) return;                 // the killing blow: the death animation plays, not the hit reaction
        if (animator == null || string.IsNullOrEmpty(hitTriggerName)) return;

        foreach (AnimatorControllerParameter p in animator.parameters)
        {
            if (p.name == hitTriggerName && p.type == AnimatorControllerParameterType.Trigger)
            {
                RememberStateBeforeTrigger();
                animator.SetTrigger(hitTriggerName);
                return;
            }
        }
    }

    // Plays the dodge (an attack missed this unit). Safe when the controller has no such trigger.
    public void TriggerDodge()
    {
        if (isDead) return;
        if (animator == null || string.IsNullOrEmpty(dodgeTriggerName)) return;
        foreach (AnimatorControllerParameter p in animator.parameters)
            if (p.name == dodgeTriggerName && p.type == AnimatorControllerParameterType.Trigger)
            {
                animator.ResetTrigger(hitTriggerName);
                animator.SetTrigger(dodgeTriggerName);
                return;
            }
    }

    private string lastAttackTrigger;

    // Starts an attack described by an SkillPresentation: writes the Animator int
    // AttackId (if the controller has it) and fires the presentation's trigger.
    public void TriggerAttack(SkillPresentation presentation)
    {
        if (presentation == null)
        {
            TriggerAttack();
            return;
        }

        if (animator == null) return;

        foreach (AnimatorControllerParameter p in animator.parameters)
        {
            if (p.name == "AttackId" && p.type == AnimatorControllerParameterType.Int)
            {
                animator.SetInteger("AttackId", presentation.attackId);
                break;
            }
        }

        string trigger = string.IsNullOrEmpty(presentation.attackTrigger) ? attackTriggerName : presentation.attackTrigger;
        lastAttackTrigger = trigger;

        RememberStateBeforeTrigger();
        animator.SetTrigger(trigger);
    }

    // ---- Waiting for a triggered animation to finish ----
    private int stateBeforeTrigger;
    private bool animationPending;
    private float triggeredAt;

    private void RememberStateBeforeTrigger()
    {
        stateBeforeTrigger = animator.GetCurrentAnimatorStateInfo(0).shortNameHash;
        animationPending = true;
        triggeredAt = Time.time;
    }

    // Waits until the animation started by TriggerAttack/TriggerDeath is over:
    // an attack is over when the Animator is back in the state it left (Idle);
    // a death is over when the (non-looping) death state reaches its end.
    // Returns immediately if nothing was triggered.
    public IEnumerator WaitForTriggeredAnimation(float timeout = 10f)
    {
        if (animator == null || !animationPending) yield break;

        float t = 0f;

        // 1) Let the Animator leave the state it was in.
        while (t < 0.5f &&
               animator.GetCurrentAnimatorStateInfo(0).shortNameHash == stateBeforeTrigger &&
               !animator.IsInTransition(0))
        {
            t += Time.deltaTime;
            yield return null;
        }

        // 2) Wait for it to finish.
        bool sawOneShot = false; // we have been inside a non-looping clip (the attack/death/hit itself)
        while (t < timeout)
        {
            AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
            bool settled = !animator.IsInTransition(0);

            if (settled && !info.loop) sawOneShot = true;

            if (settled && info.shortNameHash == stateBeforeTrigger) break;       // back to the state it left
            if (settled && !info.loop && info.normalizedTime >= 1f) break;        // clip reached its end
            if (settled && info.loop && sawOneShot) break;                        // back to ANY looping state (idle, idle2...)
            // the reaction played and ended BEFORE this wait started (e.g. hit in Idle2, back in Idle while the
            // attacker was still walking back): a looping state other than the one it left, a while after the trigger
            if (settled && info.loop && info.shortNameHash != stateBeforeTrigger && Time.time - triggeredAt > 0.3f) break;

            t += Time.deltaTime;
            yield return null;
        }

        animationPending = false;
    }

    // Waits until the Animator is done blending between states (e.g. Run -> Idle),
    // so the next trigger starts from a clean state. Short timeout, never blocks.
    public IEnumerator WaitUntilAnimatorSettled(float maxSeconds = 0.6f)
    {
        if (animator == null) yield break;

        yield return null; // let the bool change start its transition

        float t = 0f;
        while (t < maxSeconds && animator.IsInTransition(0))
        {
            t += Time.deltaTime;
            yield return null;
        }
    }

    /// <summary>
    /// After an attack while the unit's turn goes on (it can still move): the battle controllers only leave the attack
    /// state with "isActiveTurn" off, checked once at the clip's exit time - so the unit stayed frozen on the attack's
    /// last frame (and slid without walking). Once the one-shot has ended, this cross-fades it back to the state it was
    /// in before the attack (its idle), whatever the controller calls it.
    /// </summary>
    public IEnumerator ReturnToIdleKeepingTurn(float maxWait = 2f)
    {
        if (animator == null || stateBeforeTrigger == 0) yield break;
        float t = 0f;
        while (t < maxWait)
        {
            AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
            if (!animator.IsInTransition(0) && (info.loop || info.normalizedTime >= 0.98f)) break;
            t += Time.deltaTime;
            yield return null;
        }
        if (animator == null) yield break;
        AnimatorStateInfo cur = animator.GetCurrentAnimatorStateInfo(0);
        if (animator.IsInTransition(0) || cur.loop) yield break;       // already back in a looping state (idle / walk)
        animator.CrossFadeInFixedTime(stateBeforeTrigger, 0.2f, 0);
    }

    public void ForceAnimatorBool(string paramName, bool value)
    {
        if (animator != null)
        {
            foreach (var p in animator.parameters)
            {
                if (p.name == paramName && p.type == AnimatorControllerParameterType.Bool)
                {
                    animator.SetBool(paramName, value);
                    break;
                }
            }
        }
    }

    public void ClearPendingTriggers()
    {
        if (animator != null)
        {
            animator.ResetTrigger(attackTriggerName);
            if (!string.IsNullOrEmpty(lastAttackTrigger) && lastAttackTrigger != attackTriggerName)
                animator.ResetTrigger(lastAttackTrigger);
            animator.ResetTrigger(deathTriggerName);

            foreach (AnimatorControllerParameter p in animator.parameters)
            {
                if (p.name == hitTriggerName && p.type == AnimatorControllerParameterType.Trigger)
                    animator.ResetTrigger(hitTriggerName);
            }
        }
    }

    public void Select()
    {
        isSelected = true;
        UpdateVisual();
    }


    public void Deselect()
    {
        isSelected = false;
        UpdateVisual();
    }


    private bool isDead;
    public bool IsDead => isDead;

    // Plays the death animation and keeps it: the hit reaction of the same blow (and any other trigger) is
    // dropped, because "Impact" is also an Any State transition and would interrupt the fall back to Idle.
    public void TriggerDeath()
    {
        isDead = true;
        if (animator == null) return;

        ClearPendingTriggers();
        RememberStateBeforeTrigger();
        bool hasTrigger = false;
        foreach (AnimatorControllerParameter p in animator.parameters)
            if (p.name == deathTriggerName && p.type == AnimatorControllerParameterType.Trigger) { hasTrigger = true; break; }

        if (hasTrigger)
        {
            animator.SetTrigger(deathTriggerName);
            StartCoroutine(EnsureDeathPlays());     // safety net: a state that holds the trigger can't keep it standing
            return;
        }

        // a controller without the Death1 trigger: go straight to its death state
        if (!CrossFadeToDeathState())
            Debug.LogWarning($"[UnitVisual] '{name}' has no '{deathTriggerName}' trigger nor a Death state.", this);
    }

    [Tooltip("Name of the death state in the Animator, used when the Death1 trigger does not start it. Empty = tries Death, death, Sword And Shield Death, Death1, Die.")]
    [SerializeField] private string deathStateName = "";

    private bool CrossFadeToDeathState()
    {
        var names = string.IsNullOrEmpty(deathStateName)
            ? new[] { "Death", "death", "Sword And Shield Death", "Death1", "Die" }
            : new[] { deathStateName };
        foreach (string state in names)
        {
            int hash = Animator.StringToHash(state);
            if (animator.HasState(0, hash)) { animator.CrossFadeInFixedTime(hash, 0.15f, 0); return true; }
        }
        return false;
    }

    // 0.35 s after the trigger the body must be falling: if it is still in a looping state (idle / walk) and not
    // on its way somewhere, it goes straight into the death state.
    private IEnumerator EnsureDeathPlays()
    {
        yield return new WaitForSeconds(0.35f);
        if (animator == null || animator.IsInTransition(0)) yield break;
        if (!animator.GetCurrentAnimatorStateInfo(0).loop) yield break;     // the fall (or the hit reaction) is playing
        animator.ResetTrigger(deathTriggerName);
        CrossFadeToDeathState();
    }

    // Called once when the unit spends its movement/action this turn, and
    // again with false when the turn system resets it for its next turn.
    public void SetExhausted(bool value)
    {
        isExhausted = value;
        UpdateVisual();
    }


    // Called by TurnManager (via Unit.SetActiveTurn) when this unit becomes
    // or stops being the current unit in the turn order. Independent of
    // Select()/Deselect() - a unit is "whose turn it is" the moment its
    // turn starts, even before the player has clicked it.
    public void SetActiveTurn(bool value)
    {
        isActiveTurn = value;
        if (animator != null)
        {
            // By passing this bool, the animator can use it as a condition
            // to prevent Idle2 and Idle3 from playing during the unit's turn
            // Parameter name should match the animator parameter (e.g. "isActiveTurn")
            // Unity usually ignores if the parameter doesn't exist, but it's safe to set.
            foreach (var p in animator.parameters)
            {
                if (p.name == "isActiveTurn" && p.type == AnimatorControllerParameterType.Bool)
                {
                    animator.SetBool("isActiveTurn", value);
                    break;
                }
            }
        }
        UpdateVisual();
    }


    // Builds the final color by layering each active state on top of the
    // base color, rather than one state overriding another. This is what
    // lets exhausted + selected (and future states like hovered/poisoned/
    // buffed) combine instead of clobbering each other as more states get
    // added later.
    private void AddRenderer(Renderer r)
    {
        renderers.Add(r);
        foreach (Material m in r.materials)          // instances: tinting one unit never changes another
        {
            if (m == null) continue;
            materials.Add(m);
            baseColors.Add(m.color);
        }
    }

    private void UpdateVisual()
    {
        for (int i = 0; i < materials.Count; i++)
        {
            if (materials[i] != null)
                ApplyVisual(materials[i], baseColors[i]);
        }
    }

    // True while the combat stage (Battlefloor) is showing: all tint/glow
    // effects are turned off so they don't break the scene's composition.
    private bool effectsSuppressed;

    public bool EffectsSuppressed => effectsSuppressed;

    public void SetEffectsSuppressed(bool value)
    {
        effectsSuppressed = value;
        UpdateVisual();
    }

    private void ApplyVisual(Material mat, Color baseColor)
    {
        if (effectsSuppressed)
        {
            Material plain = mat;
            plain.color = baseColor;
            if (plain.HasProperty(EmissionColorId))
                plain.SetColor(EmissionColorId, Color.black);
            return;
        }

        Color color = baseColor;

        if (isExhausted)
        {
            color = GetExhaustedColor(color);
        }

        if (isSelected)
        {
            color = Color.Lerp(color, selectionColor, Mathf.Lerp(selectionMinStrength, selectionMaxStrength, GetPulse(selectionPulseSpeed)));
        }
        
        if(isHoveredTarget)
        {
            color = Color.Lerp(
                color,
                HoverColor,
                Mathf.Lerp(hoverTargetMinStrength, hoverTargetStrength, GetPulse(hoverPulseSpeed))
            );
}
        mat.color = color;

        if (mat.HasProperty(EmissionColorId))
        {
            if (isHoveredTarget)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor(EmissionColorId, HoverColor * (hoverEmissionPeak * GetPulse(hoverPulseSpeed)));
            }
            else if (isSelected)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor(EmissionColorId, selectionColor * (selectionEmissionPeak * GetPulse(selectionPulseSpeed)));
            }
            else
            {
                mat.SetColor(EmissionColorId, Color.black);
            }
        }
    }

    // 0..1 sine wave driving the selection glow.
    private float GetPulse(float speed)
    {
        return (Mathf.Sin(Time.time * speed) + 1f) * 0.5f;
    }

    private void Update()
    {
        if (!effectsSuppressed && (isSelected || isHoveredTarget))
        {
            UpdateVisual();
        }
    }


    private Color GetExhaustedColor(Color color)
    {
        float gray = color.grayscale;
        Color desaturated = new Color(gray, gray, gray, color.a);

        Color blended = Color.Lerp(color, desaturated, exhaustedStrength);
        blended *= exhaustedBrightness;
        blended *= exhaustedTint;
        blended.a = color.a;

        return blended;
    }

    private Color HoverColor => hoverIsAlly ? hoverAllyColor : hoverTargetColor;

    // isAlly: true when the hovering unit is on the same team (heal/buff
    // target -> green), false for an enemy target (red).
    public void SetHoveredTarget(bool value, bool isAlly = false)
{
    isHoveredTarget = value;
    hoverIsAlly = isAlly;
    if (value)
        Debug.Log($"[UnitVisual] Hover on '{name}' - {renderers.Count} renderer(s) tinted.", this);
    UpdateVisual();
}
}
