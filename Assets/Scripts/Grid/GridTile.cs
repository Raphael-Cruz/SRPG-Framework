using UnityEngine;

public class GridTile : MonoBehaviour
{
    public int X { get; private set; }
    public int Y { get; private set; }

    public Vector3 WorldPosition => transform.position;


    private Renderer tileRenderer;
    private Color defaultColor;

    private Unit occupant;
    public Unit Occupant => occupant;

    public bool IsWalkable => !isBlocked && occupant == null;

    // True for tiles under an obstacle (rock, wall...). Units can't enter them.
    public bool IsBlocked => isBlocked;


    // While true, NO tile highlight is drawn (move range, attack range, selected tile).
    // The highlight state is kept, so everything comes back when it turns false.
    // Used by the BattleScenarioDirector during cutscenes.
    private static bool highlightsSuppressed;
    private static event System.Action SuppressionChanged;

    public static bool HighlightsSuppressed
    {
        get => highlightsSuppressed;
        set
        {
            if (highlightsSuppressed == value) return;
            highlightsSuppressed = value;
            SuppressionChanged?.Invoke();
        }
    }

    private void OnEnable()
    {
        SuppressionChanged += UpdateColor;
    }

    private void OnDisable()
    {
        SuppressionChanged -= UpdateColor;
    }

    // Highlight states
    private bool isSelected;
    private bool isMovementRange;
    private bool isAttackRange;
    private bool isHealingRange;
    private bool isBlocked;
    // an ENEMY unit's ranges (hover preview): their own colors, so they never read as yours
    private bool isEnemyMovementRange;
    private bool isEnemyAttackRange;
    // the area an area skill will hit (orange), while aiming it
    private bool isAreaTarget;
    public static readonly Color AreaTargetColor = new Color(1f, 0.5f, 0.1f, 0.6f);   // orange

    public void SetAreaTarget(bool value)
    {
        isAreaTarget = value;
        UpdateColor();
    }

    public static readonly Color EnemyMoveColor = new Color(0.15f, 0.8f, 0.3f, 0.5f);     // green
    public static readonly Color EnemyAttackColor = new Color(0.62f, 0.18f, 0.95f, 0.5f); // purple


    private void Awake()
    {
        tileRenderer = GetComponent<Renderer>();

        if (tileRenderer != null)
        {
            defaultColor = tileRenderer.material.color;
        }

        // Shrink slightly to create the gap effect between tiles (like Fire Emblem)
        // If your tile is 1x1, scaling it to 0.95 gives a 5% margin around it.
        transform.localScale = new Vector3(0.9f, transform.localScale.y, 0.9f);
    }


    public void Initialize(int x, int y)
    {
        X = x;
        Y = y;

        gameObject.name = $"Tile ({X}, {Y})";

        // Garante que o tile comece invisível, mostrando apenas o terreno
        ClearHighlights();
    }



    // ==========================
    // Highlight System
    // ==========================

    public void SetSelected(bool value)
    {
        isSelected = value;
        UpdateColor();
    }


    public void SetMovementRange(bool value)
    {
        isMovementRange = value;
        UpdateColor();
    }


    public void SetAttackRange(bool value)
    {
        isAttackRange = value;
        UpdateColor();
    }


    public void SetEnemyMovementRange(bool value)
    {
        isEnemyMovementRange = value;
        UpdateColor();
    }


    public void SetEnemyAttackRange(bool value)
    {
        isEnemyAttackRange = value;
        UpdateColor();
    }


    public void SetHealingRange(bool value)
    {
        isHealingRange = value;
        UpdateColor();
    }


    public void SetBlocked(bool value)
    {
        isBlocked = value;
        UpdateColor();
    }


    public void ClearHighlights()
    {
        isAreaTarget = false;
        isSelected = false;
        isMovementRange = false;
        isAttackRange = false;
        isHealingRange = false;
        // (isBlocked is the tile's state, not a highlight: clearing the colours must not free a blocked tile)
        isEnemyMovementRange = false;
        isEnemyAttackRange = false;

        UpdateColor();
    }


    private const float SelectedPulseSpeed = 6f;
    private const float SelectedMinAlpha = 0.35f;
    private const float SelectedMaxAlpha = 0.95f;

    // Pulsing yellow glow for the tile picked as the move destination,
    // kept until the move is confirmed or cancelled.
    private Color GetSelectedPulseColor()
    {
        float pulse = (Mathf.Sin(Time.time * SelectedPulseSpeed) + 1f) * 0.5f;
        float alpha = Mathf.Lerp(SelectedMinAlpha, SelectedMaxAlpha, pulse);
        Color c = Color.Lerp(new Color(1f, 0.85f, 0f), Color.white, pulse * 0.35f);
        c.a = alpha;
        return c;
    }

    private void Update()
    {
        if (isSelected && tileRenderer != null && !highlightsSuppressed)
        {
            tileRenderer.material.color = GetSelectedPulseColor();
        }
    }

    private void UpdateColor()
    {
        if (tileRenderer == null)
            return;

        // Por padrão, esconde a malha para não cobrir o terreno
        tileRenderer.enabled = false;

        if (highlightsSuppressed)
            return;

        // Priority order
        
        if (isSelected)
        {
            tileRenderer.enabled = true;
            tileRenderer.material.color = GetSelectedPulseColor();
            return;
        }

        if (isAreaTarget)
        {
            tileRenderer.enabled = true;
            tileRenderer.material.color = AreaTargetColor;
            return;
        }

        if (isAttackRange)
        {
            tileRenderer.enabled = true;
            tileRenderer.material.color = new Color(1f, 0f, 0f, 0.5f); // Red with alpha
            return;
        }

        if (isHealingRange)
        {
            tileRenderer.enabled = true;
            tileRenderer.material.color = new Color(0f, 1f, 0f, 0.5f); // Green with alpha
            return;
        }

        if (isMovementRange)
        {
            tileRenderer.enabled = true;
            tileRenderer.material.color = new Color(0f, 0.4f, 1f, 0.5f); // Blue with alpha
            return;
        }

        if (isEnemyAttackRange)
        {
            tileRenderer.enabled = true;
            tileRenderer.material.color = EnemyAttackColor;
            return;
        }

        if (isEnemyMovementRange)
        {
            tileRenderer.enabled = true;
            tileRenderer.material.color = EnemyMoveColor;
            return;
        }

        // isBlocked normalmente não deve ser desenhado permanentemente para não deixar
        // a cena cheia de quadrados cinzas nas árvores. Mas se você quiser ver os bloqueios
        // enquanto depura o jogo, você pode descomentar as linhas abaixo:
        /*
        if (isBlocked)
        {
            tileRenderer.enabled = true;
            tileRenderer.material.color = new Color(0.5f, 0.5f, 0.5f, 0.5f); // Cinza semitransparente
            return;
        }
        */

        // Se chegou aqui, nenhuma cor especial está ativa. 
        // A malha continuará invisível (enabled = false).
    }



    // ==========================
    // Draped highlight
    // ==========================

    /// <summary>The highlight becomes a sheet lying on the ground under the tile (n x n world points, row by row,
    /// from GridManager): on stairs and slopes it follows the steps instead of a flat square sinking into them.
    /// The box collider (mouse picking) is not touched.</summary>
    public void Drape(Vector3[] worldPoints)
    {
        if (worldPoints == null) return;
        int n = Mathf.RoundToInt(Mathf.Sqrt(worldPoints.Length));
        if (n < 2 || n * n != worldPoints.Length) return;
        MeshFilter mf = GetComponent<MeshFilter>();
        if (mf == null) return;

        var verts = new Vector3[n * n];
        var uvs = new Vector2[n * n];
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int k = j * n + i;
                verts[k] = transform.InverseTransformPoint(worldPoints[k]);
                uvs[k] = new Vector2(i / (float)(n - 1), j / (float)(n - 1));
            }

        var tris = new int[(n - 1) * (n - 1) * 6];
        int t = 0;
        for (int j = 0; j < n - 1; j++)
            for (int i = 0; i < n - 1; i++)
            {
                int a = j * n + i, b = a + 1, c = a + n, d = c + 1;
                // facing up (world +Y): a, c, b / b, c, d with x to the right and z forward
                tris[t++] = a; tris[t++] = c; tris[t++] = b;
                tris[t++] = b; tris[t++] = c; tris[t++] = d;
            }

        var mesh = new Mesh { name = "Tile Drape" };
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mf.sharedMesh = mesh;
    }

    // ==========================
    // Unit Occupancy
    // ==========================

    public void SetOccupant(Unit unit)
    {
        occupant = unit;
    }


    public void ClearOccupant()
    {
        occupant = null;
    }



    // ==========================
    // Cursor Position
    // ==========================

    public Vector3 GetCursorPosition(float tileOffset, float unitOffset)
    {
        if (occupant == null)
        {
            return WorldPosition + Vector3.up * tileOffset;
        }


        Renderer renderer =
            occupant.GetComponentInChildren<Renderer>();


        if (renderer != null)
        {
            return new Vector3(
                WorldPosition.x,
                renderer.bounds.max.y + unitOffset,
                WorldPosition.z
            );
        }


        return WorldPosition + Vector3.up * tileOffset;
    }
}