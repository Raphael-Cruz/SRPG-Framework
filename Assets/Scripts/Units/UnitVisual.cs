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
    private readonly System.Collections.Generic.List<Color> baseColors = new System.Collections.Generic.List<Color>();

    [Header("Exhausted Look")]
    [Tooltip("0 = no change, 1 = fully grayscale and darkened.")]
    [Range(0f, 1f)]
    [SerializeField] private float exhaustedStrength = 0.6f;

    [Tooltip("Multiplies brightness when exhausted (1 = no darkening).")]
    [Range(0f, 1f)]
    [SerializeField] private float exhaustedBrightness = 0.6f;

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

    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private Color baseColor;
    private bool isSelected;
    private bool isExhausted;
    private bool isActiveTurn;

    [Header("Animation")]
    [SerializeField] private Animator animator;
    [SerializeField] private string attackTriggerName = "Attack";
    [SerializeField] private string deathTriggerName = "Death1";


    private void Awake()
    {
        if (targetRenderer != null)
        {
            baseColor = targetRenderer.material.color;
            AddRenderer(targetRenderer);
        }
        else
        {
            // No explicit renderer assigned: tint every mesh on the unit
            // (body, weapon, etc.) instead of only the first one found,
            // which was often just a held item.
            foreach (Renderer r in GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer)
                    continue;
                AddRenderer(r);
            }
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
            animator.SetTrigger(attackTriggerName);
        }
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
            animator.ResetTrigger(deathTriggerName);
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


    public void TriggerDeath()
    {
        if (animator != null)
        {
            animator.SetTrigger(deathTriggerName);
        }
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
        baseColors.Add(r.material.color);
    }

    private void UpdateVisual()
    {
        for (int i = 0; i < renderers.Count; i++)
        {
            if (renderers[i] != null)
                ApplyVisual(renderers[i], baseColors[i]);
        }
    }

    // True while the combat stage (Battlefloor) is showing: all tint/glow
    // effects are turned off so they don't break the scene's composition.
    private bool effectsSuppressed;

    public void SetEffectsSuppressed(bool value)
    {
        effectsSuppressed = value;
        UpdateVisual();
    }

    private void ApplyVisual(Renderer rend, Color baseColor)
    {
        if (effectsSuppressed)
        {
            Material plain = rend.material;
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
        Material mat = rend.material;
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
