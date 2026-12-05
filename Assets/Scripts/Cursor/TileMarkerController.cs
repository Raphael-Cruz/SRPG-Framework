using UnityEngine;

/// <summary>
/// The tile selector on the battle grid: glides to the hovered / cursor tile and breathes. Its look is the child
/// "Selector" (a flat quad with Art/Battle/Cursor/TileSelector.png on an unlit material: gold corner brackets with a
/// dark edge, so it reads on any ground and in shadow). The brackets pulse in size and brightness.
/// </summary>
public class TileMarkerController : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 20f;
    [SerializeField] private float heightOffset = 0.02f;

    [Header("Pulse")]
    [SerializeField] private float pulseSpeed = 2f;
    [SerializeField] private float pulseAmount = 0.02f;

    [Header("Look")]
    [Tooltip("The selector's renderer (empty = the child named Selector).")]
    [SerializeField] private Renderer selector;
    [SerializeField] private Color color = new Color(1f, 0.93f, 0.75f, 1f);
    [Tooltip("Brightness at the low point of the pulse (1 = no brightness pulse).")]
    [Range(0f, 1f)] [SerializeField] private float pulseMinBrightness = 0.7f;
    [Tooltip("The selector is sized to the grid: its brackets meet the edge of the blue / red tile highlights " +
             "(drawn at 0.9 of the cell). 1 = exactly that size.")]
    [SerializeField] private float sizeOfHighlight = 1f;
    [Tooltip("Empty margin of TileSelector.png around the brackets, per side (0.035 = 3.5% of the picture).")]
    [SerializeField] private float pictureMargin = 0.035f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private Vector3 targetPosition;
    private Vector3 baseScale;
    private MaterialPropertyBlock block;
    private float fittedCell = -1f;

    private void Awake()
    {
        baseScale = transform.localScale;
        targetPosition = transform.position;
        if (selector == null) { Transform s = transform.Find("Selector"); if (s != null) selector = s.GetComponent<Renderer>(); }
        block = new MaterialPropertyBlock();
    }

    private void Update()
    {
        FitToGrid();
        Move();
        AnimatePulse();
    }

    // the grid's cell size is known once its GridManager exists: the selector matches the tile highlights
    private void FitToGrid()
    {
        if (selector == null || GridManager.Instance == null) return;
        float cell = GridManager.Instance.CellSize;
        if (Mathf.Approximately(cell, fittedCell)) return;
        fittedCell = cell;
        float size = cell * 0.9f * sizeOfHighlight / Mathf.Max(0.5f, 1f - 2f * pictureMargin);
        selector.transform.localScale = new Vector3(size, size, 1f);
    }

    public void SetTarget(GridTile tile)
    {
        targetPosition = tile.WorldPosition + Vector3.up * heightOffset;
    }

    private void Move()
    {
        transform.position = Vector3.Lerp(
            transform.position,
            targetPosition,
            moveSpeed * Time.deltaTime);
    }

    private void AnimatePulse()
    {
        float wave = Mathf.Sin(Time.time * pulseSpeed);
        transform.localScale = baseScale * (1f + wave * pulseAmount);

        if (selector == null) return;
        float k = Mathf.Lerp(pulseMinBrightness, 1f, wave * 0.5f + 0.5f);
        selector.GetPropertyBlock(block);
        block.SetColor(BaseColorId, new Color(color.r * k, color.g * k, color.b * k, color.a));
        selector.SetPropertyBlock(block);
    }
}