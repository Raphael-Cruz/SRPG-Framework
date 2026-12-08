using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Hovering a unit (any side: yours, allies, enemies) while nothing is selected shows its threat range:
///   blue = the tiles it can move to, red = the tiles it can attack after moving (weapon range from every tile
///   it can reach, and from where it stands). A unit that already moved shows only what it can attack from where it is.
/// </summary>
public class HoverMovementPreview : MonoBehaviour
{
    [SerializeField] private MouseSelector mouseSelector;
    [SerializeField] private MovementRangeCalculator movementRange;

    private Unit hoveredUnit;
    private readonly List<GridTile> attackTiles = new List<GridTile>();
    private readonly HashSet<GridTile> reach = new HashSet<GridTile>();
    private bool subscribedSelection;

    private void OnEnable()
    {
        mouseSelector.HoveredTileChanged += HandleHoverChanged;
        SubscribeSelection();
    }

    private void Start() { SubscribeSelection(); }

    private void OnDisable()
    {
        if (mouseSelector != null)
            mouseSelector.HoveredTileChanged -= HandleHoverChanged;
        if (subscribedSelection && SelectionManager.Instance != null)
        {
            SelectionManager.Instance.OnUnitSelected -= HandleUnitSelected;
            SelectionManager.Instance.OnUnitDeselected -= HandleUnitDeselected;
        }
        subscribedSelection = false;
    }

    private void SubscribeSelection()
    {
        if (subscribedSelection || SelectionManager.Instance == null) return;
        SelectionManager.Instance.OnUnitSelected += HandleUnitSelected;
        SelectionManager.Instance.OnUnitDeselected += HandleUnitDeselected;
        subscribedSelection = true;
    }

    // Let go of a unit: show the preview again for whatever the cursor is on (next frame, once the selection is cleared).
    private void HandleUnitDeselected() { StartCoroutine(RefreshNextFrame()); }

    private System.Collections.IEnumerator RefreshNextFrame()
    {
        yield return null;
        if (mouseSelector != null) HandleHoverChanged(mouseSelector.CurrentTile);
    }

    // Selecting a unit shows its real move range (same calculator); only the red preview must go.
    private void HandleUnitSelected(Unit unit) { ClearAttackPreview(); hoveredUnit = null; }

    private void HandleHoverChanged(GridTile tile)
    {
        if (SelectionManager.Instance != null && SelectionManager.Instance.SelectedUnit != null)
            return;

        ClearPreview();

        if (tile == null) return;
        Unit unit = tile.Occupant;
        if (unit == null || unit.CurrentTile == null) return;
        if (unit.IsExhaustedLook) return;                 // finished its turn: no move / attack preview
        if (BattleFog.Hides(unit)) return;                // Fog of Intent: its reach is unknown

        hoveredUnit = unit;
        bool enemy = unit.Team == UnitTeam.Enemy;          // enemies: green move / purple attack
        attackIsEnemy = enemy;

        // blue (green for enemies): where it can go
        reach.Clear();
        reach.Add(unit.CurrentTile);
        if (unit.CanMove)
        {
            var moves = movementRange.CalculateRange(unit).costs.Keys;
            if (enemy)
            {
                foreach (var t in moves) { t.SetEnemyMovementRange(true); enemyMoveTiles.Add(t); }
            }
            else movementRange.ShowMovementRange(unit);
            foreach (var t in moves) reach.Add(t);
        }

        // red: what it can hit from any of those tiles (not over the blue ones, nor its own tile)
        int min = unit.Data != null ? unit.Data.MinAttackRange : 1;
        int max = unit.Data != null ? unit.Data.MaxAttackRange : 1;
        if (max <= 0 || GridManager.Instance == null) return;

        var marked = new HashSet<GridTile>();
        int radius = Elevation.SearchRadius(max);
        foreach (var from in reach)
            for (int dx = -radius; dx <= radius; dx++)
                for (int dy = -radius; dy <= radius; dy++)
                {
                    GridTile t = GridManager.Instance.GetTile(from.X + dx, from.Y + dy);
                    if (t == null || !Elevation.InReach(from, t, min, max)) continue;   // height rules (Elevation)
                    if (reach.Contains(t) || !marked.Add(t)) continue;
                    if (enemy) t.SetEnemyAttackRange(true); else t.SetAttackRange(true);
                    attackTiles.Add(t);
                }
    }

    private readonly List<GridTile> enemyMoveTiles = new List<GridTile>();
    private bool attackIsEnemy;

    private void ClearAttackPreview()
    {
        foreach (var t in attackTiles)
            if (t != null) { if (attackIsEnemy) t.SetEnemyAttackRange(false); else t.SetAttackRange(false); }
        attackTiles.Clear();
        foreach (var t in enemyMoveTiles) if (t != null) t.SetEnemyMovementRange(false);
        enemyMoveTiles.Clear();
    }

    private void ClearPreview()
    {
        ClearAttackPreview();
        movementRange.ClearMovementRange();
        hoveredUnit = null;
    }
}
