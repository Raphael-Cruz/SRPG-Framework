using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Terrain info panel: shows the terrain under the cursor.
//   - Flag (horizontal): the terrain name. Tiles with no TerrainModifierZone are "Grassland".
//   - Scroll banner: the description. Neutral terrain says "Neutral terrain" and hides the mini flag.
//   - Mini flag: what the modifier does (e.g. "+15% Avoid"), text only. Only for terrain with a modifier.
//     The modifier ICON is shown under the unit's portrait (UnitMiniPreviewUI).
//
// Setup: put this on an always-active object (e.g. the panel itself, or a parent) and fill the fields.
// It updates when the keyboard cursor moves, when the mouse hovers a unit, when a unit is selected and
// when a turn starts.
public class TerrainInfoUI : MonoBehaviour
{
    [Header("Panel")]
    [Tooltip("Opcional: o objeto que contém tudo. Fica escondido até haver um tile para mostrar.")]
    [SerializeField] private GameObject panel;

    [Header("Flag (horizontal)")]
    [SerializeField] private TMP_Text flagTitle;

    [Header("Scroll banner")]
    [SerializeField] private TMP_Text bannerText;

    [Header("Mini flag (modifier)")]
    [SerializeField] private GameObject miniFlagRoot;
    [SerializeField] private TMP_Text miniFlagText;

    private static readonly LocalizedText NeutralName = new LocalizedText("Grassland", "Pradaria");
    private static readonly LocalizedText NeutralDescription = new LocalizedText("Neutral terrain", "Terreno neutro");
    private static readonly LocalizedText NightWord = new LocalizedText("at night", "à noite");

    private GridTile shownTile;
    private MouseSelector mouseSelector;
    private bool subscribed;

    private void OnEnable()
    {
        Subscribe();
    }

    private void Start()
    {
        Subscribe(); // the other systems may not exist yet in OnEnable
        if (panel != null && shownTile == null) panel.SetActive(false);
    }

    private void OnDisable()
    {
        if (!subscribed) return;
        subscribed = false;

        if (mouseSelector != null) mouseSelector.HoveredTileChanged -= Show;
        if (SelectionManager.Instance != null) SelectionManager.Instance.OnUnitSelected -= HandleUnit;
        if (TurnManager.Instance != null) TurnManager.Instance.OnUnitTurnStarted -= HandleUnit;
    }

    private void Subscribe()
    {
        if (subscribed) return;

        mouseSelector = FindObjectOfType<MouseSelector>();
        if (mouseSelector == null && SelectionManager.Instance == null && TurnManager.Instance == null) return;

        subscribed = true;

        if (mouseSelector != null) mouseSelector.HoveredTileChanged += Show;
        if (SelectionManager.Instance != null) SelectionManager.Instance.OnUnitSelected += HandleUnit;
        if (TurnManager.Instance != null) TurnManager.Instance.OnUnitTurnStarted += HandleUnit;
    }

    // the battle preview takes the screen: the terrain panel hides while it is up and comes back after
    private CombatPreviewUI[] previews;
    private void LateUpdate()
    {
        if (panel == null) return;
        if (previews == null || previews.Length == 0) previews = FindObjectsByType<CombatPreviewUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        bool previewUp = false;
        foreach (var p in previews) if (p != null && p.PanelVisible) { previewUp = true; break; }
        bool want = !previewUp && shownTile != null;
        if (panel.activeSelf != want) panel.SetActive(want);
    }

    private void HandleUnit(Unit unit)
    {
        if (unit != null) Show(unit.CurrentTile);
    }

    public void Show(GridTile tile)
    {
        if (tile == null) return;
        shownTile = tile;

        // (the panel itself is switched on in LateUpdate, unless the battle preview is up)

        TerrainModifierZone zone = TerrainModifierZone.Find(tile);

        if (zone == null)
        {
            // Neutral terrain: no mini flag.
            SetText(flagTitle, NeutralName.Current);
            SetText(bannerText, NeutralDescription.Current);
            if (miniFlagRoot != null) miniFlagRoot.SetActive(false);
            return;
        }

        SetText(flagTitle, zone.TerrainName);
        SetText(bannerText, zone.TerrainDescription);

        if (miniFlagRoot != null) miniFlagRoot.SetActive(true);

        SetText(miniFlagText, DescribeModifier(zone));
    }

    private static void SetText(TMP_Text text, string value)
    {
        if (text != null) text.text = value;
    }

    // "+15% Avoid" / "+10% Avoid (+15% at night)"
    private static string DescribeModifier(TerrainModifierZone zone)
    {
        string label = Label(zone.ModifierType, out bool percent).Current;
        string text = Signed(zone.ModifierValue, percent) + " " + label;

        if (!Mathf.Approximately(zone.NightBonus, 0f))
            text += $" ({Signed(zone.NightBonus, percent)} {NightWord.Current})";

        return text;
    }

    private static string Signed(float value, bool percent)
    {
        int v = Mathf.RoundToInt(value);
        return (v > 0 ? "+" : "") + v + (percent ? "%" : "");
    }

    private static LocalizedText Label(CombatModifierType type, out bool percent)
    {
        percent = false;

        switch (type)
        {
            case CombatModifierType.Avoid:
                percent = true; return new LocalizedText("Avoid", "Esquiva");
            case CombatModifierType.AvoidBonus:
                percent = true; return new LocalizedText("Avoid", "Esquiva");
            case CombatModifierType.Accuracy:
                percent = true; return new LocalizedText("Accuracy", "Precisão");
            case CombatModifierType.HitChance:
                percent = true; return new LocalizedText("Hit Chance", "Chance de Acerto");
            case CombatModifierType.CriticalChance:
                percent = true; return new LocalizedText("Critical Chance", "Chance Crítica");
            case CombatModifierType.Defense:
                return new LocalizedText("Defense", "Defesa");
            case CombatModifierType.Attack:
                return new LocalizedText("Attack", "Ataque");
            case CombatModifierType.Damage:
                return new LocalizedText("Damage", "Dano");
            case CombatModifierType.Range:
                return new LocalizedText("Range", "Alcance");
            default:
                return new LocalizedText(type.ToString(), type.ToString());
        }
    }
}
