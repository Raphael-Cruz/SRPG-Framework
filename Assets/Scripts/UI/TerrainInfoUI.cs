using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Terrain info panel: shows the terrain under the cursor.
//   - Flag (horizontal): the terrain name. Tiles with no TerrainModifierZone are "Grassland".
//   - Description: what the terrain really does, e.g. "Avoid +15%" and "Mov -1" (neutral terrain: "No effects").
//   - Terrain icon (the image TerrainIcon): the zone's Icon; Grassland uses Neutral Icon. No icon = the image's own sprite.
//   - Mini flag (old layout, optional): the same effect text.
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

    [Header("Terrain icon")]
    [Tooltip("The image that shows the terrain's icon. Empty = finds a child named TerrainIcon.")]
    [SerializeField] private Image terrainIcon;
    [Tooltip("Icon for neutral terrain (Grassland, no zone). Empty = the image's own sprite.")]
    [SerializeField] private Sprite neutralIcon;

    [Header("Mini flag (modifier) - old layout, optional")]
    [SerializeField] private GameObject miniFlagRoot;
    [SerializeField] private TMP_Text miniFlagText;

    private static readonly LocalizedText NeutralName = new LocalizedText("Grassland", "Grama");
    private static readonly LocalizedText NeutralDescription = new LocalizedText("No effects", "Sem efeitos");
    private static readonly LocalizedText MovLabel = new LocalizedText("Mov", "Mov");
    private Sprite defaultIcon;
    private bool iconResolved;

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
        ResolveIcon();

        if (zone == null)
        {
            SetText(flagTitle, NeutralName.Current);
            SetText(bannerText, NeutralDescription.Current);
            SetIcon(neutralIcon);
            if (miniFlagText != null && miniFlagRoot != null) miniFlagRoot.SetActive(false);
            return;
        }

        string effects = DescribeEffects(zone);
        SetText(flagTitle, zone.TerrainName);
        SetText(bannerText, string.IsNullOrEmpty(effects) ? NeutralDescription.Current : effects);
        SetIcon(zone.Icon);
        if (miniFlagText != null)
        {
            if (miniFlagRoot != null) miniFlagRoot.SetActive(true);
            SetText(miniFlagText, effects);
        }
    }

    // the TerrainIcon image (field, or a child with that name) and the sprite it has in the UI
    private void ResolveIcon()
    {
        if (iconResolved) return;
        iconResolved = true;
        if (terrainIcon == null)
        {
            Transform root = panel != null ? panel.transform : transform;
            foreach (var img in root.GetComponentsInChildren<Image>(true))
                if (img.name.Replace(" ", "").ToLowerInvariant() == "terrainicon") { terrainIcon = img; break; }
        }
        // the old layout used the icon object as the mini flag: it must stay on now
        if (terrainIcon != null && miniFlagRoot == terrainIcon.gameObject) miniFlagRoot = null;
        if (terrainIcon != null) { defaultIcon = terrainIcon.sprite; terrainIcon.gameObject.SetActive(true); }
    }

    private void SetIcon(Sprite sprite)
    {
        if (terrainIcon == null) return;
        terrainIcon.sprite = sprite != null ? sprite : defaultIcon;
        terrainIcon.enabled = terrainIcon.sprite != null;
    }

    // every effect of the terrain, one per line: "Avoid +15%", "Mov -1"
    private static string DescribeEffects(TerrainModifierZone zone)
    {
        var lines = new System.Collections.Generic.List<string>();
        if (!Mathf.Approximately(zone.ModifierValue, 0f))
            lines.Add(DescribeModifier(zone));
        if (zone.Movement != 0)
            lines.Add(MovLabel.Current + " " + Signed(zone.Movement, false));
        return string.Join("\n", lines);
    }

    private static void SetText(TMP_Text text, string value)
    {
        if (text != null) text.text = value;
    }

    // "Avoid +15%"
    private static string DescribeModifier(TerrainModifierZone zone)
    {
        string label = Label(zone.ModifierType, out bool percent).Current;
        string text = label + " " + Signed(zone.ModifierValue, percent);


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
