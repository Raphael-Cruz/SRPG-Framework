using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ButtonMaterialHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private Material normalMaterial;
    [SerializeField] private Material hoverMaterial;

    private Image image;

    private void Awake()
    {
        image = GetComponent<Image>();

        if (normalMaterial != null)
        {
            image.material = normalMaterial;
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (hoverMaterial != null)
        {
            image.material = hoverMaterial;
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (normalMaterial != null)
        {
            image.material = normalMaterial;
        }
    }
}