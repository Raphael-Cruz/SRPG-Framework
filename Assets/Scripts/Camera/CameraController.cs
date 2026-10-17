using System.Collections;
using UnityEngine;

public class CameraController : MonoBehaviour
{
    public static CameraController Instance { get; private set; }

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 10f;

    [Header("Zoom")]
    [SerializeField] private float zoomSpeed = 10f;
    [SerializeField] private float minHeight = 5f;
    [SerializeField] private float maxHeight = 25f;

    [Header("Battlefield Bounds")]
    [Tooltip("Collider (ex.: o 'Battlefield bounds') usado só como medida do mapa. A câmera nunca sai da área dele.")]
    [SerializeField] private Collider battlefieldBounds;

    [Tooltip("Folga extra (em unidades) para dentro da borda do bounds.")]
    [SerializeField] private float boundsPadding = 0f;

    [Header("Team Turn Transition")]
    [Tooltip("Duração da transição suave da câmera ao mudar de time.")]
    [SerializeField] private float transitionDuration = 1.0f;

    private Coroutine focusCoroutine;
    private bool isFocusing = false;

    // True while a smooth focus transition is still running.
    public bool IsFocusing => isFocusing;

    // Guarda qual foi o último time que jogou para só mover quando o time MUDAR
    private UnitTeam? lastActiveTeam = null;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnUnitTurnStarted += HandleUnitTurnStarted;
        }
    }

    private void OnDestroy()
    {
        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnUnitTurnStarted -= HandleUnitTurnStarted;
        }
    }

    private void HandleUnitTurnStarted(Unit unit)
    {
        if (unit == null) return;

        // Só move se for o primeiro turno da batalha OU se houve troca de time (Player -> Enemy ou Enemy -> Player)
        if (lastActiveTeam == null || lastActiveTeam != unit.Team)
        {
            lastActiveTeam = unit.Team;
            FocusOnUnit(unit);
        }
    }

    private void Update()
    {
        Vector2 movement = InputManager.Instance != null ? InputManager.Instance.CameraMovement : Vector2.zero;

        // Se o jogador mover a câmera manualmente, cancela a transição suave imediatamente
        if (movement.sqrMagnitude > 0.001f)
        {
            if (isFocusing)
            {
                StopFocusRoutine();
            }
            MoveCamera(movement);
        }

        ZoomCamera();
    }

    // Runs after every other move (manual, zoom, focus transition) so nothing
    // can push the camera outside the battlefield.
    private void LateUpdate()
    {
        if (battlefieldBounds == null) return;

        Bounds b = battlefieldBounds.bounds;
        Vector3 p = transform.position;

        p.x = Mathf.Clamp(p.x, b.min.x + boundsPadding, b.max.x - boundsPadding);
        p.z = Mathf.Clamp(p.z, b.min.z + boundsPadding, b.max.z - boundsPadding);

        transform.position = p;
    }

    private void MoveCamera(Vector2 movement)
    {
        Vector3 direction = new Vector3(
            movement.x,
            0,
            movement.y
        );

        transform.position += direction * moveSpeed * Time.deltaTime;
    }

    private void ZoomCamera()
    {
        if (InputManager.Instance == null) return;

        float scroll = InputManager.Instance.MouseScroll.y;
        if (Mathf.Abs(scroll) < 0.01f) return;

        Vector3 position = transform.position;
        position.y -= scroll * zoomSpeed * Time.deltaTime;
        position.y = Mathf.Clamp(position.y, minHeight, maxHeight);

        transform.position = position;
    }

    /// <summary>
    /// Centraliza a câmera no personagem matematicamente exato (na mira/centro da tela).
    /// </summary>
    public void FocusOnUnit(Unit unit, bool immediate = false)
    {
        if (unit == null) return;
        FocusOnPosition(unit.transform.position, immediate);
    }

    public void FocusOnPosition(Vector3 targetWorldPosition, bool immediate = false)
    {
        // Cálculo geométrico exato baseado no ângulo de rotação da câmera:
        // Se a câmera está apontada com transform.forward em direção ao chão (ex: 45° ou 60°),
        // o centro exato da tela atinge o chão no ponto (CameraPos + Forward * distance).
        // Logo, para o centro da tela bater EXATAMENTE no personagem:
        // CameraPos = TargetPos - (Forward * distance).
        Vector3 forward = transform.forward;

        // Evita divisão por zero se a câmera estiver olhando perfeitamente na horizontal
        if (Mathf.Abs(forward.y) < 0.001f)
        {
            forward.y = -0.7071f; // assume ~45 graus
        }

        // Mantém a altura atual da câmera (Y) e calcula a distância no raio de visão
        float currentY = Mathf.Clamp(transform.position.y, minHeight, maxHeight);
        float deltaY = currentY - targetWorldPosition.y;

        // Distância ao longo de forward necessária para descer deltaY
        float dist = deltaY / (-forward.y);

        Vector3 targetCameraPos = targetWorldPosition - (forward * dist);
        targetCameraPos.y = currentY;

        if (immediate || transitionDuration <= 0f)
        {
            StopFocusRoutine();
            transform.position = targetCameraPos;
        }
        else
        {
            StopFocusRoutine();
            focusCoroutine = StartCoroutine(SmoothFocusRoutine(targetCameraPos));
        }
    }

    private void StopFocusRoutine()
    {
        if (focusCoroutine != null)
        {
            StopCoroutine(focusCoroutine);
            focusCoroutine = null;
        }
        isFocusing = false;
    }

    private IEnumerator SmoothFocusRoutine(Vector3 targetPosition)
    {
        isFocusing = true;
        Vector3 startPos = transform.position;
        float elapsed = 0f;

        while (elapsed < transitionDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / transitionDuration);
            // Curva suave cinematográfica
            t = Mathf.SmoothStep(0f, 1f, t);

            transform.position = Vector3.Lerp(startPos, targetPosition, t);
            yield return null;
        }

        transform.position = targetPosition;
        isFocusing = false;
        focusCoroutine = null;
    }

    /// <summary>
    /// Reseta o histórico de time para forçar um foco caso uma nova batalha inicie na mesma cena.
    /// </summary>
    public void ResetTeamTracking()
    {
        lastActiveTeam = null;
    }
}