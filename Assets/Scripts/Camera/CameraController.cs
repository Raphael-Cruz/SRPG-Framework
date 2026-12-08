using UnityEngine;

// Battle camera (isometric, "Fire Emblem: Three Houses" style).
//
// The camera ORBITS a focus point that follows the grid cursor (selected unit or any tile):
//  - Left / Right arrows (or right stick left/right) rotate the camera around the focus point
//    in fixed steps (default 30 degrees, 12 angles = 360 degrees).
//  - Up / Down arrows (or right stick up/down) tilt the camera CONTINUOUSLY while held, moving it along
//    an arc around the focus point at a constant distance (pitch limits 25 - 90 degrees).
//  - No zoom, no free movement: the mouse never moves the camera.
//
// The camera starts behind the main player character (yaw 0 = that character's own forward direction).
public class CameraController : MonoBehaviour
{
    public static CameraController Instance { get; private set; }

    [Header("Orbit")]
    [Tooltip("Tamanho de cada giro lateral (setas esquerda/direita). 30 = 12 ângulos em 360°.")]
    [SerializeField] private float yawStep = 30f;


    [Tooltip("Inclinação inicial da câmera (eixo X).")]
    [SerializeField] private float startPitch = 10f;
    [SerializeField] private float minPitch = 5f;
    [SerializeField] private float maxPitch = 45f;

    [Tooltip("Velocidade (graus por segundo) da inclinação contínua (setas cima/baixo).")]
    [SerializeField] private float pitchSpeed = 60f;

    [Tooltip("Distância da câmera até o ponto de foco. 0 = calcula sozinho a partir da posição atual da câmera.")]
    [SerializeField] private float distance = 1f;

    [Header("Smoothing")]
    [Tooltip("Tempo (segundos) que o foco leva para alcançar o cursor. Menor = mais colado.")]
    [SerializeField] private float followSmoothTime = 0.12f;
    [Tooltip("Turno de inimigo / aliado que JÁ ESTÁ na tela: tempo (s) do deslize suave da câmera na direção dele.")]
    [SerializeField] private float aiVisibleSmoothTime = 0.8f;
    [Tooltip("Turno de inimigo / aliado que já está na tela: quanto do caminho até ele a câmera anda (0 = nada, 1 = centraliza).")]
    [Range(0f, 1f)] [SerializeField] private float aiVisiblePull = 0.5f;
    [Tooltip("Margem da tela (0-0.5) para considerar uma unidade 'dentro do quadro'.")]
    [Range(0f, 0.4f)] [SerializeField] private float onScreenMargin = 0.12f;
    [Tooltip("Tempo (segundos) do giro lateral entre dois ângulos.")]
    [SerializeField] private float yawSmoothTime = 0.15f;

    [Header("Battlefield Bounds")]
    [Tooltip("Collider (ex.: o 'Battlefield bounds') usado só como medida do mapa. O ponto de foco nunca sai da área dele.")]
    [SerializeField] private Collider battlefieldBounds;
    /// <summary>The box the camera stays inside (a volume, not a wall).</summary>
    public Collider BattlefieldBounds => battlefieldBounds;

    [Tooltip("Folga extra (em unidades) para dentro da borda do bounds.")]
    [SerializeField] private float boundsPadding = 0f;

    [Header("Start")]
    [Tooltip("Ao iniciar, a câmera fica atrás do personagem principal (yaw 0 = a direção Y dele). Sem ele, usa o Y atual da câmera.")]
    [SerializeField] private bool startBehindMainCharacter = true;

    // Where the camera wants to be.
    // The camera starts one step (-30) turned from the base direction.
    private const int StartYawSteps = -1;

    private Vector3 targetFocus;
    private float targetYaw;
    private float baseYaw;
    private int yawIndex;

    // Where the camera is right now (smoothed).
    private Vector3 focus;
    private Vector3 focusVelocity;
    private float yaw;
    private float yawVelocity;
    private float pitch;

    // Settings > Controls > Camera Sensitivity: 50% = the speeds tuned here, 0% = half, 100% = 1.5x
    private static float Sensitivity => Mathf.Lerp(0.5f, 1.5f, GameSettings.CameraSensitivity);

    private bool initialized;
    private bool startPlaced;
    private float startTime = -1f;   // own clock: Time.timeSinceLevelLoad is wrong when the battle loads additively

    // Guarda qual foi o último time que jogou para só mover quando o time MUDAR
    private UnitTeam? lastActiveTeam = null;

    // True while the focus point is still sliding to its target.
    public bool IsFocusing => initialized && (focus - targetFocus).sqrMagnitude > 0.0025f;

    // While true the player cannot rotate or tilt the camera (scripted moments such as
    // BattleScenarioDirector events). FocusOnUnit/FocusOnPosition still work.
    public bool ManualControlLocked { get; set; }

    // Camera facing flattened onto the ground (used to make WASD camera-relative).
    public Vector3 PlanarForward
    {
        get
        {
            Vector3 f = transform.forward;
            f.y = 0f;
            return f.sqrMagnitude < 0.0001f ? Vector3.forward : f.normalized;
        }
    }

    public Vector3 PlanarRight
    {
        get
        {
            Vector3 f = PlanarForward;
            return new Vector3(f.z, 0f, -f.x);
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        // trees between this camera and a unit disappear while they are in the way
        if (GetComponent<BattleTreeFader>() == null) gameObject.AddComponent<BattleTreeFader>();
    }

    private void Start()
    {
        pitch = Mathf.Clamp(startPitch, minPitch, maxPitch);
        baseYaw = transform.eulerAngles.y;
        yawIndex = StartYawSteps;
        yaw = targetYaw = baseYaw + StartYawSteps * yawStep;

        // Point the camera is looking at right now (ground below the screen center).
        Vector3 f = transform.forward;
        float groundY = battlefieldBounds != null ? battlefieldBounds.bounds.center.y : 0f;

        if (f.y < -0.01f)
        {
            float d = (transform.position.y - groundY) / -f.y;
            focus = transform.position + f * d;
            if (distance <= 0f) distance = d;
        }
        else
        {
            focus = transform.position + PlanarForward * 10f;
            focus.y = groundY;
            if (distance <= 0f) distance = 12f;
        }

        targetFocus = focus;
        initialized = true;

        // a focus asked for before this Start (the battle's opening event fires in the same frame the battle
        // starts): it used to be overwritten by the starting view above, so the first unit shown was skipped
        if (pendingFocus.HasValue) { SetFocusImmediate(pendingFocus.Value); pendingFocus = null; scriptedStartFocus = true; }

        if (TurnManager.Instance != null)
            TurnManager.Instance.OnUnitTurnStarted += HandleUnitTurnStarted;

        if (SelectionManager.Instance != null)
            SelectionManager.Instance.OnUnitSelected += HandleUnitSelected;

        ApplyTransform();
    }

    // Selecting a character (mouse or cursor) centers the camera on it.
    private void HandleUnitSelected(Unit unit)
    {
        if (unit != null) FocusOnUnit(unit);
    }

    private void OnDestroy()
    {
        if (SelectionManager.Instance != null)
            SelectionManager.Instance.OnUnitSelected -= HandleUnitSelected;

        if (TurnManager.Instance != null)
            TurnManager.Instance.OnUnitTurnStarted -= HandleUnitTurnStarted;
    }

    private void HandleUnitTurnStarted(Unit unit)
    {
        if (unit == null) return;

        // The turn's focus is done by MouseSelector (cursor + FocusOnTurnUnit) once the screen is free of dialogues,
        // banners and tips; here only the team is remembered.
        lastActiveTeam = unit.Team;
    }

    // The first frame the battle has units: put the camera behind the main character.
    private void PlaceBehindMainCharacter()
    {
        if (startTime < 0f) startTime = Time.time;
        if (!startBehindMainCharacter || Time.time - startTime > 3f) { startPlaced = true; return; }

        Unit main = null;
        foreach (Unit u in FindObjectsOfType<Unit>())
            if (u != null && u.IsPlayerControlled && u.IsMainCharacter) { main = u; break; }
        if (main == null) return;                           // units not spawned yet

        // the battle-start dialogue's first speaker, if there is one; otherwise the main character
        Unit target = BattleScenarioDirector.FindFirstSpeakerUnit() ?? main;

        startPlaced = true;
        baseYaw = main.transform.eulerAngles.y;
        yawIndex = StartYawSteps;
        yaw = targetYaw = baseYaw + StartYawSteps * yawStep;
        // the battle's opening already pointed the camera at someone (FocusCamera): keep that, only the angle is set
        if (!scriptedStartFocus) SetFocusImmediate(target.transform.position);
        lastActiveTeam = target.Team;                       // the first turn of that team does not pull the camera away
    }

    private void Update()
    {
        if (!initialized) return;

        if (!startPlaced) PlaceBehindMainCharacter();

        // while a target is being chosen, the arrows / stick pick the target (MouseSelector), not the camera
        bool aiming = UnitActionController.Instance != null && UnitActionController.Instance.State == UnitActionState.SelectingAttackTarget;
        if (!ManualControlLocked && !aiming && InputManager.Instance != null)
        {
            int step = InputManager.Instance.ConsumeCameraYawStep();
            if (step != 0)
            {
                yawIndex += step;
                targetYaw = baseYaw + yawIndex * yawStep;
            }

            float tilt = InputManager.Instance.CameraPitchAxis;
            if (GameSettings.InvertY) tilt = -tilt;                 // Settings > Controls > Invert Y Axis
            if (Mathf.Abs(tilt) > 0.01f)
            {
                // Up arrow lowers the camera (smaller X), down arrow goes toward top-down (90).
                pitch = Mathf.Clamp(pitch - tilt * pitchSpeed * Sensitivity * Time.unscaledDeltaTime, minPitch, maxPitch);
            }
        }
    }

    // Runs after every other move so nothing can push the focus outside the battlefield.
    private void LateUpdate()
    {
        if (!initialized) return;

        targetFocus = ClampToBounds(targetFocus);

        float smooth = currentSmoothTime > 0f ? currentSmoothTime : followSmoothTime;
        focus = Vector3.SmoothDamp(focus, targetFocus, ref focusVelocity, Mathf.Max(0.001f, smooth),
                                   Mathf.Infinity, Time.unscaledDeltaTime);
        yaw = Mathf.SmoothDampAngle(yaw, targetYaw, ref yawVelocity, Mathf.Max(0.001f, yawSmoothTime / Sensitivity),
                                    Mathf.Infinity, Time.unscaledDeltaTime);

        ApplyTransform();
    }

    private Vector3 ClampToBounds(Vector3 p)
    {
        if (battlefieldBounds == null) return p;

        Bounds b = battlefieldBounds.bounds;
        // a just-loaded map: the collider is not in the physics world yet and its bounds are an empty point,
        // which pinned the camera there (the battle opening's first focus was lost)
        if (b.size.sqrMagnitude < 0.01f)
        {
            Physics.SyncTransforms();
            b = battlefieldBounds.bounds;
            if (b.size.sqrMagnitude < 0.01f) return p;
        }
        p.x = Mathf.Clamp(p.x, b.min.x + boundsPadding, b.max.x - boundsPadding);
        p.z = Mathf.Clamp(p.z, b.min.z + boundsPadding, b.max.z - boundsPadding);
        return p;
    }

    // Camera on a sphere around the focus point: same distance, yaw and pitch decide where it sits.
    private void ApplyTransform()
    {
        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        transform.rotation = rotation;
        transform.position = focus - rotation * Vector3.forward * distance + rotation * ShakeOffset();
    }

    // ------------------------------------------------------------------ hit shake
    // The position is rebuilt from the focus every frame, so the shake is just an extra offset on top:
    // it never drifts and never fights the camera's own movement.
    private float shakeAmplitude, shakeDuration, shakeTimeLeft, shakeFrequency, shakeSeed;

    /// <summary>
    /// Shakes the grid camera. amplitude is for a camera ~4 units away (like the old combat stage camera):
    /// it grows with this camera's distance, so the hit reads the same on screen.
    /// </summary>
    public void Shake(float amplitude, float duration, float frequency)
    {
        if (amplitude <= 0f || duration <= 0f) return;
        float current = shakeTimeLeft > 0f ? shakeAmplitude * Mathf.Clamp01(shakeTimeLeft / shakeDuration) : 0f;
        float amp = amplitude * Mathf.Max(1f, distance / 4f);
        if (amp < current) return;                       // a weaker shake never cuts a stronger one
        shakeAmplitude = amp;
        shakeDuration = duration;
        shakeTimeLeft = duration;
        shakeFrequency = frequency;
        shakeSeed = Random.value * 100f;
    }

    private Vector3 ShakeOffset()
    {
        if (shakeTimeLeft <= 0f) return Vector3.zero;
        shakeTimeLeft -= Time.unscaledDeltaTime;
        float fade = Mathf.Clamp01(shakeTimeLeft / shakeDuration);
        fade *= fade;                                    // strong at first, settles smoothly
        float t = Time.unscaledTime * shakeFrequency;
        return new Vector3((Mathf.PerlinNoise(t, shakeSeed) - 0.5f) * 2f,
                           (Mathf.PerlinNoise(t, shakeSeed + 17f) - 0.5f) * 2f, 0f) * (shakeAmplitude * fade);
    }

    private void SetFocusImmediate(Vector3 worldPosition)
    {
        targetFocus = ClampToBounds(worldPosition);
        focus = targetFocus;
        focusVelocity = Vector3.zero;
    }

    /// <summary>
    /// Centraliza a câmera na unidade (o centro da tela passa a ser a unidade).
    /// </summary>
    public void FocusOnUnit(Unit unit, bool immediate = false)
    {
        if (unit == null) return;
        FocusOnPosition(unit.transform.position, immediate);
    }

    public void FocusOnPosition(Vector3 targetWorldPosition, bool immediate = false)
    {
        if (!initialized)
        {
            focus = targetFocus = targetWorldPosition;
            pendingFocus = targetWorldPosition;      // applied at the end of Start
            return;
        }

        currentSmoothTime = -1f;      // any normal focus (cursor, selection) is quick again
        if (immediate) SetFocusImmediate(targetWorldPosition);
        else targetFocus = ClampToBounds(targetWorldPosition);
    }

    private float currentSmoothTime = -1f;
    private Vector3? pendingFocus;
    private bool scriptedStartFocus;

    /// <summary>The turn passed to this unit. Player units: centred. Enemies / allies: centred only when off screen;
    /// one already in the frame gets a slow, partial slide towards it (no hard focus).</summary>
    public void FocusOnTurnUnit(Unit unit)
    {
        if (unit == null) return;
        Vector3 p = unit.transform.position;
        if (unit.IsPlayerControlled || !IsOnScreen(p)) { FocusOnPosition(p); return; }
        Vector3 soft = Vector3.Lerp(targetFocus, p, aiVisiblePull);
        targetFocus = ClampToBounds(soft);
        currentSmoothTime = aiVisibleSmoothTime;
    }

    /// <summary>True when the point is inside the camera's frame (with the margin).</summary>
    public bool IsOnScreen(Vector3 worldPosition)
    {
        var cam = GetComponent<Camera>();
        if (cam == null) cam = Camera.main;
        if (cam == null) return false;
        Vector3 v = cam.WorldToViewportPoint(worldPosition + Vector3.up);
        return v.z > 0f && v.x > onScreenMargin && v.x < 1f - onScreenMargin && v.y > onScreenMargin && v.y < 1f - onScreenMargin;
    }

    /// <summary>
    /// Reseta o histórico de time para forçar um foco caso uma nova batalha inicie na mesma cena.
    /// </summary>
    public void ResetTeamTracking()
    {
        lastActiveTeam = null;
    }
}
