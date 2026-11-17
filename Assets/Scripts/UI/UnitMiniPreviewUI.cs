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

    [Tooltip("Biblioteca com os portraits de Art/Portraits/MiniPreview (Assets/Data/MiniPreviewPortraitLibrary).")]
    [SerializeField] private TurnOrderPortraitLibrary portraitLibrary;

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

    [Header("Modifiers ativos (icones abaixo do portrait)")]
    [Tooltip("Um Image modelo (DESLIGADO) dentro de um container abaixo do portrait. Para cada modifier ativo da unidade " +
             "(terreno, buffs, debuffs) uma copia aparece com o icone do modifier. Sem modifier ativo, nada aparece.")]
    [SerializeField] private Image modifierIconTemplate;
    [Tooltip("Quantidade maxima de icones mostrados.")]
    [SerializeField] private int maxModifierIcons = 6;

    private readonly System.Collections.Generic.List<GameObject> modifierIcons = new System.Collections.Generic.List<GameObject>();
    private float nextModifierRefresh;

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
        // Modifiers change while the preview is open (a move, a buff expiring).
        if (currentTargetUnit != null && Time.unscaledTime >= nextModifierRefresh)
        {
            nextModifierRefresh = Time.unscaledTime + 0.25f;
            RefreshModifierIcons(currentTargetUnit);
        }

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
        // the fight's mini HP bars sit on this spot: never over them during an attack, and they leave first after it
        if (MiniHPBarsUI.DuringAttack) { Hide(); return; }
        MiniHPBarsUI.HideNow();
        if (unit == null || unit.Data == null || IsAnyBlockingUIActive())
        {
            Hide();
            return;
        }

        currentTargetUnit = unit;

        // 1. Portrait
        if (portraitImage != null)
        {
            // Library by Portrait Id, then by Unit Name, then the UnitData portrait.
            Sprite portrait = null;
            if (portraitLibrary != null)
            {
                portrait = portraitLibrary.Get(unit.Data.PortraitId);
                if (portrait == null)
                    portrait = portraitLibrary.Get(unit.Data.UnitName);
                if (portrait == null)
                    portrait = portraitLibrary.GetByObjectName(unit.name);
            }
            if (portrait == null)
                portrait = unit.Data.Portrait;

            portraitImage.sprite = portrait;
            portraitImage.enabled = (portrait != null);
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

        RefreshModifierIcons(unit);

        if (panelRoot != null && !panelRoot.activeSelf)
        {
            panelRoot.SetActive(true);
        }
    }

    // One icon per kind of active modifier, below the portrait. None active = no icons.
    private void RefreshModifierIcons(Unit unit)
    {
        foreach (GameObject go in modifierIcons)
            if (go != null) Destroy(go);
        modifierIcons.Clear();

        if (modifierIconTemplate == null || unit == null) return;
        modifierIconTemplate.gameObject.SetActive(false); // the template itself is never shown

        GameIconLibrary icons = GameIconLibrary.Instance;
        if (icons == null || unit.ActiveModifiers == null) return;

        var shown = new System.Collections.Generic.HashSet<CombatModifierType>();

        foreach (CombatModifier m in unit.ActiveModifiers)
        {
            if (m == null || m.Value == 0f || shown.Contains(m.Type)) continue;
            if (modifierIcons.Count >= maxModifierIcons) break;

            Sprite sprite = icons.Get(m.Type);
            if (sprite == null) continue;

            shown.Add(m.Type);

            Image copy = Instantiate(modifierIconTemplate, modifierIconTemplate.transform.parent);
            copy.gameObject.SetActive(true);
            copy.sprite = sprite;
            copy.enabled = true;
            modifierIcons.Add(copy.gameObject);
        }
    }

    public void Hide()
    {
        currentTargetUnit = null;
        foreach (GameObject go in modifierIcons)
            if (go != null) Destroy(go);
        modifierIcons.Clear();
        if (panelRoot != null && panelRoot.activeSelf)
        {
            panelRoot.SetActive(false);
        }
    }
}
