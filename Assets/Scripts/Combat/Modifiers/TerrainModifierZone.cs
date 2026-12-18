using System.Collections.Generic;
using UnityEngine;

// Puts a combat modifier on an AREA of the terrain.
//
// Setup: create an empty object in the scene, add this script (it adds a BoxCollider by itself) and resize the
// BoxCollider over the area. Every tile whose CENTER is inside the box (seen from above, the height of the box
// doesn't matter; rotation and scale are respected) gets the modifier. Tiles outside it are not affected.
// A unit that finishes its move on such a tile receives the modifier until it moves again.
// The terrain info panel (TerrainInfoUI) shows the name, description and modifier of the zone under the cursor.
[RequireComponent(typeof(BoxCollider))]
[DisallowMultipleComponent]
public class TerrainModifierZone : MonoBehaviour
{
    [Header("Modifier")]
    [SerializeField] private CombatModifierType type = CombatModifierType.Avoid;
    [Tooltip("Valor do bônus (negativo = penalidade). Ex.: 10 = +10.")]
    [SerializeField] private float value = 10f;

    [Header("Movimento")]
    [Tooltip("Efeito no movimento: -1 = entrar num tile deste terreno custa 1 de movimento a mais (aparece como 'Mov -1'). 0 = nenhum.")]
    [SerializeField] private int movement = 0;

    [Header("Tipo de terreno (ícone do terrain info)")]
    [Tooltip("O tipo deste terreno: escolhe o ícone da folha de ícones (Resources/UI/TerrainIcons). Unknown = adivinhado pelo nome em inglês (Forest, Dense Forest, Grassland...).")]
    [SerializeField] private TerrainKind kind = TerrainKind.Unknown;
    [Tooltip("Opcional: um ícone próprio, no lugar do ícone do tipo.")]
    [SerializeField] private Sprite icon;

    [Header("Textos mostrados na interface (terrain info)")]
    [Tooltip("Nome do terreno na bandeira (ex.: Forest / Floresta). Também é o nome da fonte do modifier.")]
    [SerializeField] private LocalizedText displayName = new LocalizedText("Terrain", "Terreno");
    [Tooltip("(Não aparece mais no painel: o Description mostra os efeitos reais, ex.: Avoid +15%, Mov -1.) Nota livre sobre o terreno.")]
    [SerializeField] private LocalizedText description;

    private static readonly List<TerrainModifierZone> Zones = new List<TerrainModifierZone>();

    private BoxCollider box;

    public string TerrainName => displayName.Current;
    public string TerrainDescription => description.Current;
    public CombatModifierType ModifierType => type;
    public float ModifierValue => value;
    public int Movement => movement;
    /// <summary>The terrain's kind: the one set, or guessed from its English name.</summary>
    public TerrainKind Kind => kind != TerrainKind.Unknown ? kind : TerrainIcons.Guess(displayName.en);
    /// <summary>Its own icon if it has one, else the icon of its kind.</summary>
    public Sprite Icon => icon != null ? icon : TerrainIcons.Get(Kind);

    /// <summary>Extra movement cost to ENTER a tile of this terrain (0 = normal).</summary>
    public int ExtraMoveCost => Mathf.Max(0, -movement);

    private void Reset()
    {
        // A fresh zone gets a trigger box so it doesn't push anything around.
        BoxCollider c = GetComponent<BoxCollider>();
        if (c != null) c.isTrigger = true;
    }

    private void Awake()
    {
        box = GetComponent<BoxCollider>();
    }

    private void OnEnable()
    {
        if (!Zones.Contains(this)) Zones.Add(this);
    }

    private void OnDisable()
    {
        Zones.Remove(this);
    }

    // The zone whose box contains the tile, or null (neutral terrain).
    public static TerrainModifierZone Find(GridTile tile)
    {
        if (tile == null) return null;

        // Tiles are placed by their CORNER (the tile at x,y covers x*cell .. (x+1)*cell): its centre is half a
        // cell from its transform.
        float cell = GridManager.Instance != null ? GridManager.Instance.CellSize : 1f;
        Vector3 center = tile.transform.position + new Vector3(cell * 0.5f, 0f, cell * 0.5f);

        foreach (TerrainModifierZone zone in Zones)
        {
            if (zone != null && zone.Contains(center)) return zone;
        }

        return null;
    }

    // The modifier a unit standing on `tile` gets, or null when no zone covers it.
    public static CombatModifier For(GridTile tile)
    {
        TerrainModifierZone zone = Find(tile);
        return zone != null ? zone.Build() : null;
    }

    // Inside the box on the ground plane (the box's height is ignored).
    private bool Contains(Vector3 worldPoint)
    {
        if (box == null) box = GetComponent<BoxCollider>();
        if (box == null) return false;

        Vector3 local = transform.InverseTransformPoint(worldPoint) - box.center;
        return Mathf.Abs(local.x) <= box.size.x * 0.5f &&
               Mathf.Abs(local.z) <= box.size.z * 0.5f;
    }

    private CombatModifier Build()
    {
        return new ConfigurableTerrainModifier(type, value, displayName.Current);
    }

    private class ConfigurableTerrainModifier : CombatModifier
    {
        public ConfigurableTerrainModifier(CombatModifierType type, float value, string source)
            : base(type, value, source)
        {
        }

        public override int GetContextualValue(CombatContext context)
        {
            return Mathf.RoundToInt(Value);
        }
    }
}
