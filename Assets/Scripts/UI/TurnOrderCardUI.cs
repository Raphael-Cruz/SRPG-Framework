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

    /// <summary>Fog of Intent: this card is the whole enemy phase, shown as a "?" (child "Mystery" of the card prefab).</summary>
    public bool IsMystery { get; private set; }
    Transform _mystery, _mark;

    public void SetMystery()
    {
        BoundUnit = null;
        if (_mystery == null) _mystery = transform.Find("Mystery");
        if (_mystery == null) { gameObject.SetActive(false); return; }   // a card prefab without the "?": nothing to show
        if (_mark == null) _mark = _mystery.Find("Mark");
        IsMystery = true;
        gameObject.SetActive(true);
        _mystery.gameObject.SetActive(true);
        if (portraitImage != null) portraitImage.enabled = false;
        if (canvasGroup != null) canvasGroup.alpha = 1f;
    }

    void HideMystery()
    {
        IsMystery = false;
        if (_mystery == null) _mystery = transform.Find("Mystery");
        if (_mystery != null) _mystery.gameObject.SetActive(false);
    }

    // the "?" breathes while it is on screen (it stays in the middle for the whole enemy phase)
    void Update()
    {
        if (!IsMystery || _mark == null) return;
        float k = Mathf.Sin(Time.unscaledTime * 3.2f);
        _mark.localScale = Vector3.one * (1f + 0.08f * k);
        _mark.localEulerAngles = new Vector3(0f, 0f, 4f * Mathf.Sin(Time.unscaledTime * 1.7f));
    }

    Color _portraitColor = Color.white;
    bool _colorKept;

    /// <summary>
    /// Configura o cartão com a unidade informada. Se unit for null, o cartão se oculta.
    /// </summary>
    public void SetUnit(Unit unit)
    {
        HideMystery();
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
