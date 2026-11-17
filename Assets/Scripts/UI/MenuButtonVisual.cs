using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// <summary>
/// Controla a troca de sprite de um único botão entre o estado normal e o com brilho (glow),
/// funcionando perfeitamente tanto com Mouse (hover) quanto Joystick/Teclado (seleção).
/// </summary>
[RequireComponent(typeof(Image))]
public class MenuButtonVisual : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    [Header("Sprites do Botão")]
    [Tooltip("Sprite do botão sem brilho (estado normal).")]
    [SerializeField] private Sprite normalSprite;

    [Tooltip("Sprite do botão com brilho / glow (estado selecionado ou hover).")]
    [SerializeField] private Sprite highlightedSprite;

    [Tooltip("Sprite opcional quando o botão estiver desativado/não-interativo.")]
    [SerializeField] private Sprite disabledSprite;

    [Tooltip("Size of the button while it is highlighted (1 = no change).")]
    [SerializeField] private float highlightScale = 1.08f;

    private Image targetImage;
    private Vector3 baseScale = Vector3.one;
    private bool baseCaptured;          // SetFocused can come before Awake (button still inactive): never lose the real size
    private bool isFocused = false;     // set by code (e.g. the shop's keyboard focus), without the EventSystem
    private Button button;

    private bool isHovered = false;
    private bool isSelected = false;

    private void Awake()
    {
        targetImage = GetComponent<Image>();
        button = GetComponent<Button>();
        CaptureBase();

        if (normalSprite == null && targetImage != null)
        {
            normalSprite = targetImage.sprite;
        }

        UpdateVisual();
    }

    private void OnEnable()
    {
        isHovered = false;
        isSelected = false;

        // Se reabriu o menu e este botão já for o focado pelo joystick
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject)
        {
            isSelected = true;
        }

        UpdateVisual();
    }

    private void OnDisable()
    {
        isHovered = false;
        isSelected = false;
        isFocused = false;
        ApplySprite(normalSprite);
        if (baseCaptured) transform.localScale = baseScale;
    }

    // --- MOUSE HOVER ---
    public void OnPointerEnter(PointerEventData eventData)
    {
        if (button != null && !button.interactable) return;

        isHovered = true;
        UpdateVisual();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovered = false;

        // Ao tirar o cursor do mouse de cima do botão, se o foco do EventSystem estiver nele
        // apenas por causa do mouse, nós limpamos para o brilho desligar imediatamente.
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject)
        {
            EventSystem.current.SetSelectedGameObject(null);
            isSelected = false;
        }

        UpdateVisual();
    }

    // --- JOYSTICK / TECLADO SELEÇÃO ---
    public void OnSelect(BaseEventData eventData)
    {
        if (button != null && !button.interactable) return;

        isSelected = true;
        UpdateVisual();
    }

    public void OnDeselect(BaseEventData eventData)
    {
        isSelected = false;
        UpdateVisual();
    }

    /// <summary>Sets the normal / glow pictures from code (for buttons made at runtime).</summary>
    public void SetSprites(Sprite normal, Sprite glow)
    {
        normalSprite = normal; highlightedSprite = glow;
        if (targetImage == null) targetImage = GetComponent<Image>();
        if (button == null) button = GetComponent<Button>();
        UpdateVisual();
    }

    // the button can be switched off by code while it is lit (e.g. Item after using an item): redraw when that happens
    private bool lastInteractable = true;
    private void LateUpdate()
    {
        bool now = button == null || button.interactable;
        if (now == lastInteractable) return;
        lastInteractable = now;
        if (!now) { isHovered = false; isSelected = false; isFocused = false; }   // a disabled button holds no focus
        UpdateVisual();
    }

    /// <summary>Highlights the button from code (glow sprite + a little bigger), like a joystick selection.</summary>
    public void SetFocused(bool on)
    {
        isFocused = on;
        UpdateVisual();
    }

    private void CaptureBase()
    {
        if (baseCaptured) return;
        baseCaptured = true;
        baseScale = transform.localScale;
    }

    private void UpdateVisual()
    {
        CaptureBase();
        bool lit = (isHovered || isSelected || isFocused) && (button == null || button.interactable);
        transform.localScale = baseScale * (lit ? highlightScale : 1f);
        if (targetImage == null) return;

        // Se o botão não estiver interativo (desabilitado)
        if (button != null && !button.interactable)
        {
            if (disabledSprite != null)
            {
                ApplySprite(disabledSprite);
            }
            else
            {
                ApplySprite(normalSprite);
            }
            return;
        }

        // Se estiver com mouse em cima OU selecionado pelo joystick
        if (isHovered || isSelected || isFocused)
        {
            ApplySprite(highlightedSprite != null ? highlightedSprite : normalSprite);
        }
        else
        {
            ApplySprite(normalSprite);
        }
    }

    private void ApplySprite(Sprite sprite)
    {
        if (targetImage != null && sprite != null)
        {
            targetImage.sprite = sprite;
        }
    }
}
