using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Representa um cartão individual na esteira de turnos (Portrait + Frame/Overlay).
/// </summary>
public class TurnOrderCardUI : MonoBehaviour
{
    [Header("Componentes Visuais")]
    [Tooltip("Imagem do Portrait do personagem.")]
    [SerializeField] private Image portraitImage;

    [Tooltip("Imagem do Overlay / Frame do cartão.")]
    [SerializeField] private Image overlayImage;

    [Tooltip("Biblioteca com os portraits de Art/Portraits/TurnOrder (gerada em Assets/Data/TurnOrderPortraitLibrary).")]
    [SerializeField] private TurnOrderPortraitLibrary portraitLibrary;

    [Tooltip("CanvasGroup opcional para controlar transparência (ex: esmaecer turnos passados).")]
    [SerializeField] private CanvasGroup canvasGroup;

    public Unit BoundUnit { get; private set; }

    Color _portraitColor = Color.white;
    bool _colorKept;

    /// <summary>
    /// Configura o cartão com a unidade informada. Se unit for null, o cartão se oculta.
    /// </summary>
    public void SetUnit(Unit unit)
    {
        BoundUnit = unit;

        if (unit == null || unit.Data == null)
        {
            gameObject.SetActive(false);
            return;
        }

        gameObject.SetActive(true);

        if (portraitImage != null)
        {
            // 1) library by Portrait Id, 2) library by Unit Name,
            // 3) sprite assigned on the UnitData, 4) the normal portrait.
            Sprite spriteToUse = null;
            if (portraitLibrary != null)
            {
                spriteToUse = portraitLibrary.Get(unit.Data.PortraitId);
                if (spriteToUse == null)
                    spriteToUse = portraitLibrary.Get(unit.Data.UnitName);
                if (spriteToUse == null)
                    spriteToUse = portraitLibrary.GetByObjectName(unit.name);
            }

            if (spriteToUse == null)
            {
                spriteToUse = unit.Data.TurnOrderRoulettePortrait != null
                    ? unit.Data.TurnOrderRoulettePortrait
                    : unit.Data.Portrait;
            }

            portraitImage.sprite = spriteToUse;
            portraitImage.enabled = (spriteToUse != null);

            // Fog of Intent: an enemy that has not acted this round is a dark silhouette
            if (!_colorKept) { _portraitColor = portraitImage.color; _colorKept = true; }
            portraitImage.color = BattleFog.Hides(unit) ? new Color(0.07f, 0.07f, 0.09f, _portraitColor.a) : _portraitColor;
        }

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
        }
    }

    /// <summary>
    /// Ajusta a opacidade ou destaque do cartão (ex: centro com alpha 1.0, laterais com alpha 0.6).
    /// </summary>
    public void SetAlpha(float alpha)
    {
        if (canvasGroup != null)
        {
            canvasGroup.alpha = alpha;
        }
    }

    /// <summary>
    /// Ajusta a escala do cartão (ex: centro maior 1.15x, laterais 0.85x).
    /// </summary>
    public void SetScale(float scale)
    {
        transform.localScale = Vector3.one * scale;
    }
}
