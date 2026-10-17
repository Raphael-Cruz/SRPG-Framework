using UnityEngine;

public class ArrowController : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 20f;

    [Header("Height")]
    [Tooltip("Height of the arrow above the grid tile's surface.")]
    [SerializeField] private float heightAboveTile = 2.0f;

    [Header("Float")]
    [SerializeField] private float floatAmplitude = 0.15f;
    [SerializeField] private float floatSpeed = 3f;

    private Vector3 targetPosition;

    public static ArrowController Instance { get; private set; }

    private Unit currentTargetUnit;

    private void Awake()
    {
        Instance = this;
        targetPosition = transform.position;
    }

    private void Update()
    {
        // Se não tiver um alvo forçado, tentar seguir a unidade do turno
        Unit unitToFollow = currentTargetUnit;
        if (unitToFollow == null && TurnManager.Instance != null)
        {
            unitToFollow = TurnManager.Instance.CurrentUnit;
        }

        if (unitToFollow != null)
        {
            UpdateTargetPosition(unitToFollow);
        }

        Move();
    }

    public void ForceTarget(Unit unit)
    {
        currentTargetUnit = unit;
    }

    public void ClearForcedTarget()
    {
        currentTargetUnit = null;
    }

    private void UpdateTargetPosition(Unit unit)
    {
        GridTile tile = unit.EffectiveTile;
        if (tile == null)
            return;

        // Preview de movimento (jogador): vai para o tile de destino escolhido.
        // Caso contrário (inclusive inimigos, que não escolhem tile), segue a
        // posição real da unidade, assim a seta acompanha o inimigo andando em
        // vez de ficar parada no tile inicial.
        Vector3 pos = unit.IsPreviewingMove ? tile.WorldPosition : unit.transform.position;

        // Altura baseada no tile do grid, não no tamanho do personagem.
        targetPosition = new Vector3(pos.x, tile.WorldPosition.y + heightAboveTile, pos.z);
    }

    private void Move()
    {
        Vector3 pos = Vector3.Lerp(
            transform.position,
            targetPosition,
            moveSpeed * Time.deltaTime);

        pos.y += Mathf.Sin(Time.time * floatSpeed) * floatAmplitude;

        transform.position = pos;
    }
}