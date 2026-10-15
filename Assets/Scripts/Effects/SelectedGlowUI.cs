using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public class SelectedGlowUI : MonoBehaviour
{
    [Header("Glow Settings")]
    [SerializeField] private Color goldColor = new Color(1f, 0.72f, 0.18f, 1f);
    [SerializeField] [Range(0f, 5f)] private float intensity = 2f;
    [SerializeField] [Range(0f, 10f)] private float pulseSpeed = 2f;
    [SerializeField] [Range(0.001f, 0.2f)] private float glowWidth = 0.06f;

    [Header("Selection")]
    [SerializeField] private bool selected;

    private Image image;
    private Material materialInstance;

    private static readonly int GoldColorID = Shader.PropertyToID("_GoldColor");
    private static readonly int IntensityID = Shader.PropertyToID("_Intensity");
    private static readonly int PulseSpeedID = Shader.PropertyToID("_PulseSpeed");
    private static readonly int GlowWidthID = Shader.PropertyToID("_GlowWidth");

    private void Awake()
    {
        image = GetComponent<Image>();

        materialInstance = new Material(image.material);
        image.material = materialInstance;

        ApplySettings();
        SetSelected(selected);
    }

    private void ApplySettings()
    {
        if (materialInstance == null)
            return;

        materialInstance.SetColor(GoldColorID, goldColor);
        materialInstance.SetFloat(PulseSpeedID, pulseSpeed);
        materialInstance.SetFloat(GlowWidthID, glowWidth);
    }

    public void SetSelected(bool value)
    {
        selected = value;

        if (materialInstance == null)
            return;

        materialInstance.SetFloat(
            IntensityID,
            selected ? intensity : 0f
        );
    }

    public bool IsSelected()
    {
        return selected;
    }
}