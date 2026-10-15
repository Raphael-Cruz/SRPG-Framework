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

    private Image targetImage;
    private Button button;

    private bool isHovered = false;
    private bool isSelected = false;

    private void Awake()
    {
        targetImage = GetComponent<Image>();
        button = GetComponent<Button>();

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
        ApplySprite(normalSprite);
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

    private void UpdateVisual()
    {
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
        if (isHovered || isSelected)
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
