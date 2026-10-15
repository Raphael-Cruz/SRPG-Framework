using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Mini-Preview que exibe Portrait, Nível, barras de HP e SP da unidade sob o cursor/hover.
/// Ativa apenas quando o cursor do mouse (ou grid cursor do joystick) está sobre um personagem.
/// </summary>
public class UnitMiniPreviewUI : MonoBehaviour
{
    [Header("Painel Principal")]
    [Tooltip("Objeto raiz do preview (Frame, Overlay, etc.) que é ligado/desligado.")]
    [SerializeField] private GameObject panelRoot;

    [Header("Visual do Personagem")]
    [Tooltip("Imagem do Portrait do personagem.")]
    [SerializeField] private Image portraitImage;

    [Tooltip("Texto opcional para exibir o Level (ex: 'Lv. 5' ou '5').")]
    [SerializeField] private TextMeshProUGUI levelText;

    [Header("Barra de HP")]
    [SerializeField] private Slider hpSlider;
    [SerializeField] private TextMeshProUGUI hpText;

    [Header("Barra de SP")]
    [SerializeField] private Slider spSlider;
    [SerializeField] private TextMeshProUGUI spText;
    [Tooltip("Container opcional do SP para ocultar caso a unidade não use SP.")]
    [SerializeField] private GameObject spContainer;

    private Unit currentTargetUnit;

    private void Awake()
    {
        if (panelRoot == null) panelRoot = gameObject;
        Hide();
    }

    private void Start()
    {
        MouseSelector mouseSelector = FindObjectOfType<MouseSelector>();
        if (mouseSelector != null)
        {
            mouseSelector.HoveredTileChanged += HandleHoveredTileChanged;
        }
    }

    private void OnDestroy()
    {
        MouseSelector mouseSelector = FindObjectOfType<MouseSelector>();
        if (mouseSelector != null)
        {
            mouseSelector.HoveredTileChanged -= HandleHoveredTileChanged;
        }
    }

    private void Update()
    {
        // Se a qualquer momento o battle preview, palco de combate ou side menu abrirem,
        // força o fechamento imediato do mini-preview.
        if (panelRoot != null && panelRoot.activeSelf)
        {
            if (IsAnyBlockingUIActive())
            {
                Hide();
            }
        }
    }

    private bool IsAnyBlockingUIActive()
    {
        // 1. Battle Preview ativo
        if (CombatPreviewController.Instance != null && CombatPreviewController.Instance.CurrentPrediction != null)
            return true;

        // 2. Battle Stage / Palco de Combate ativo
        if (CombatPresentationController.Instance != null && CombatPresentationController.Instance.IsInCombatView)
            return true;

        // 3. Side Action Menu ativo
        if (ActionMenuUI.Instance != null && ActionMenuUI.Instance.IsOpen)
            return true;

        return false;
    }

    private void HandleHoveredTileChanged(GridTile tile)
    {
        if (tile == null)
        {
            Hide();
            return;
        }

        // Se alguma UI bloqueante estiver ativa, não mostra
        if (IsAnyBlockingUIActive())
        {
            Hide();
            return;
        }

        Unit unit = tile.Occupant;

        // Só exibe se houver uma unidade viva naquele tile
        if (unit != null && unit.IsAlive)
        {
            Show(unit);
        }
        else
        {
            Hide();
        }
    }

    public void Show(Unit unit)
    {
        if (unit == null || unit.Data == null || IsAnyBlockingUIActive())
        {
            Hide();
            return;
        }

        currentTargetUnit = unit;

        // 1. Portrait
        if (portraitImage != null)
        {
            portraitImage.sprite = unit.Data.Portrait;
            portraitImage.enabled = (unit.Data.Portrait != null);
        }

        // 2. Level
     if (levelText != null)
{
    levelText.text = $"{unit.Data.Level:00}";
}

        // 3. Barra de HP
        int maxHp = unit.Data.MaxHP;
        int currentHp = unit.CurrentHP;

        if (hpSlider != null)
        {
            hpSlider.minValue = 0;
            hpSlider.maxValue = maxHp;
            hpSlider.value = Mathf.Clamp(currentHp, 0, maxHp);
        }

        if (hpText != null)
        {
            hpText.text = $"{currentHp} / {maxHp}";
        }

        // 4. Barra de SP
        int maxSp = unit.Data.MaxSP;
        int currentSp = unit.CurrentSP;

        if (maxSp > 0)
        {
            if (spContainer != null) spContainer.SetActive(true);
            else if (spSlider != null) spSlider.gameObject.SetActive(true);

            if (spSlider != null)
            {
                spSlider.minValue = 0;
                spSlider.maxValue = maxSp;
                spSlider.value = Mathf.Clamp(currentSp, 0, maxSp);
            }

            if (spText != null)
            {
                spText.text = $"{currentSp} / {maxSp}";
            }
        }
        else
        {
            // Unidade sem SP: esconde o container/slider de SP
            if (spContainer != null) spContainer.SetActive(false);
            else if (spSlider != null) spSlider.gameObject.SetActive(false);
        }

        if (panelRoot != null && !panelRoot.activeSelf)
        {
            panelRoot.SetActive(true);
        }
    }

    public void Hide()
    {
        currentTargetUnit = null;
        if (panelRoot != null && panelRoot.activeSelf)
        {
            panelRoot.SetActive(false);
        }
    }
}
