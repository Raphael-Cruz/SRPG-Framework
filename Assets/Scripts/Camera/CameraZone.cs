using UnityEngine;

// A box in the map that changes the exploration camera while the player is inside it.
//
// Setup: create an empty object, add this script (it adds a BoxCollider, set as trigger) and size the box over
// the area. Fill the camera configuration. When the player walks in, the camera blends to it; when the player
// leaves, it goes back to the previous zone (or to the camera's default preset). If zones overlap, the last one
// entered wins. The player needs a collider and a Rigidbody (it has both) so the trigger fires.
//
// ENTRY SIDES: turn on "Use Entry Sides" and two points appear in the Scene view, a GREEN one and a RED one,
// that you drag wherever you want (any place, any height). The RED camera is only used when the player enters
// through the red point (inside its radius sphere); entering anywhere else uses the GREEN (default) camera.
[RequireComponent(typeof(BoxCollider))]
public class CameraZone : MonoBehaviour
{
    public enum ZoneMode
    {
        [InspectorName("Follow Player (side view preset)")] FollowPlayer,
        [InspectorName("Fixed Point (Resident Evil style)")] FixedPoint,
        [InspectorName("Third Person (behind the player's back)")] ThirdPerson
    }

    // Third person camera: close behind the player's back, following him until the next camera change.
    [System.Serializable]
    public class ThirdPersonSettings
    {
        [Tooltip("Distancia da camera atras do personagem. Valor NEGATIVO coloca a camera NA FRENTE dele, olhando de volta.")]
        public float distance = 3f;
        [Tooltip("Altura da camera a partir dos pes do personagem.")]
        public float height = 1.8f;
        [Tooltip("Deslocamento lateral da camera (+ = para a direita do personagem, 'por cima do ombro').")]
        public float lateral = 0f;
        [Tooltip("Altura (a partir dos pes) do ponto que a camera mira.")]
        public float lookAtHeight = 1.5f;
        [Tooltip("Suavidade do seguimento em segundos (menor = mais colada).")]
        public float followSmoothTime = 0.12f;
        [Tooltip("DESLIGADO: a camera fica atras do personagem no momento em que ele entra e mantem essa direcao enquanto o segue " +
                 "(sem rodar junto, evita o personagem andar em circulos). LIGADO: ela gira junto com o personagem.")]
        public bool rotateWithPlayer = false;
        [Tooltip("Graus por segundo com que a camera acompanha o giro do personagem (so com Rotate With Player).")]
        public float turnSpeed = 90f;
        [Tooltip("LIGADO: a camera continua assim mesmo depois que o personagem sai da zona, ate ele entrar em OUTRA zona de camera.")]
        public bool stayAfterExit = true;
        [Tooltip("LIGADO: quando o personagem inverte a direcao (anda de volta, de frente para a camera), a camera gira e passa para as costas dele de novo. " +
                 "Curvas pequenas nao mexem na camera. Assim a mesma zona serve para os dois sentidos, sem configurar saidas.")]
        public bool turnAroundWithPlayer = true;
        [Tooltip("Quanto (graus) a direcao em que ele anda precisa estar contra a camera para contar como 'inverteu'.")]
        [Range(90f, 180f)] public float turnAroundAngle = 125f;
        [Tooltip("Por quanto tempo (s) ele precisa andar no sentido contrario antes da camera girar (evita girar num passo para tras).")]
        public float turnAroundDelay = 0.35f;
        [Tooltip("Duracao (s) do giro da camera para as costas dele.")]
        public float turnAroundTime = 0.6f;
    }
    // One complete camera configuration.
    [System.Serializable]
    public class ZoneView
    {
        [Tooltip("FollowPlayer: camera lateral que segue o personagem com o preset. " +
                 "FixedPoint: a camera fica PARADA num ponto da cena enquanto o personagem esta na zona.")]
        public ZoneMode mode = ZoneMode.FollowPlayer;
        [Tooltip("Usado no modo Third Person.")]
        public ThirdPersonSettings thirdPerson = new ThirdPersonSettings();
        [Tooltip("Objeto vazio com a posicao/rotacao da camera (modo Fixed Point). Vazio = o proprio objeto da zona.")]
        public Transform fixedPoint;
        [Tooltip("LIGADO: a camera fica no ponto mas gira para acompanhar o personagem (Resident Evil). DESLIGADO: mantem a rotacao do ponto.")]
        public bool lookAtPlayer = true;
        [Tooltip("Altura (a partir dos pes) do ponto que a camera mira no personagem.")]
        public float lookAtHeight = 1.4f;
        [Tooltip("Rapidez com que a camera gira para acompanhar o personagem (maior = mais colada).")]
        public float trackingSpeed = 6f;
        [Tooltip("Yaw, pitch, distancia, altura... O FOV e o tempo de transicao valem nos dois modos.")]
        public ThirdPersonOrbitCamBasic.SideViewPreset preset = new ThirdPersonOrbitCamBasic.SideViewPreset();
    }

    [Header("Configuracao padrao (lado VERDE)")]
    [SerializeField] private ZoneMode mode = ZoneMode.FollowPlayer;
    [Tooltip("Usado no modo Third Person.")]
    [SerializeField] private ThirdPersonSettings thirdPerson = new ThirdPersonSettings();
    [Tooltip("Objeto vazio que marca onde a camera fica e para onde olha (modo Fixed Point). Vazio = o proprio objeto da zona.")]
    [SerializeField] private Transform fixedPoint;
    [SerializeField] private bool lookAtPlayer = true;
    [SerializeField] private float lookAtHeight = 1.4f;
    [SerializeField] private float trackingSpeed = 6f;
    [SerializeField] private ThirdPersonOrbitCamBasic.SideViewPreset preset = new ThirdPersonOrbitCamBasic.SideViewPreset();

    [Header("Alinhar com o caminho")]
    [Tooltip("LIGADO (camera Follow Player): a camera fica 'no esquadro' com a direcao da RoadBounds onde o personagem esta " +
             "(de lado ou ao longo dela, o que ficar mais perto do Yaw desta zona), para andar reto apertando uma direcao. " +
             "Sem RoadBounds com direcao ali, usa o Yaw da zona.")]
    [SerializeField] private bool alignWithRoad = true;
    public bool AlignWithRoad => alignWithRoad;

    [Header("Lados de entrada (opcional)")]
    [Tooltip("LIGADO: aparecem dois pontos na Scene, um VERDE e um VERMELHO. Entrando mais perto do verde vale a " +
             "configuracao padrao; entrando mais perto do vermelho vale 'Red Side'.")]
    [SerializeField] private bool useEntrySides = false;
    [Tooltip("Posicao do ponto verde, relativa ao objeto. Arraste na Scene.")]
    [SerializeField] private Vector3 greenPoint = new Vector3(0f, 0f, -2f);
    [Tooltip("Posicao do ponto vermelho, relativa ao objeto. Arraste na Scene.")]
    [SerializeField] private Vector3 redPoint = new Vector3(0f, 0f, 2f);
    [Tooltip("O vermelho so vale se o personagem entrar DENTRO deste raio ao redor do ponto vermelho (a esfera vermelha na Scene). " +
             "Entrando em qualquer outro lugar da zona, vale o verde.")]
    [SerializeField] private float redRadius = 1.5f;
    [Tooltip("Configuracao de camera para quem entra pelo lado do ponto VERMELHO.")]
    [SerializeField] private ZoneView redSide = new ZoneView();

    private ThirdPersonOrbitCamBasic cam;

    // Set when the player enters: true = he came in closer to the red point.
    private bool enteredRed;

    private ZoneView Current => (useEntrySides && enteredRed) ? redSide : null;

    public ThirdPersonOrbitCamBasic.SideViewPreset Preset => Current != null ? Current.preset : preset;
    [Tooltip("Normalmente as zonas sao ignoradas onde a camera e livre (Kirkestrand, Industrial). Marque para esta zona valer mesmo la (um angulo especial).")]
    [SerializeField] private bool useInFreeCamera = false;
    public bool UseInFreeCamera => useInFreeCamera;
    public bool IsFixed => (Current != null ? Current.mode : mode) == ZoneMode.FixedPoint;
    public bool IsThirdPerson => (Current != null ? Current.mode : mode) == ZoneMode.ThirdPerson;
    public ThirdPersonSettings ThirdPerson => Current != null ? Current.thirdPerson : thirdPerson;
    // Third person views keep control after the player leaves, until the next camera zone is entered.
    public bool StaysAfterExit => IsThirdPerson && ThirdPerson.stayAfterExit;
    public Transform FixedPoint
    {
        get
        {
            Transform p = Current != null ? Current.fixedPoint : fixedPoint;
            return p != null ? p : transform;
        }
    }
    public bool LookAtPlayer => Current != null ? Current.lookAtPlayer : lookAtPlayer;
    public float LookAtHeight => Current != null ? Current.lookAtHeight : lookAtHeight;
    public float TrackingSpeed => Current != null ? Current.trackingSpeed : trackingSpeed;

    public Vector3 GreenWorld => transform.TransformPoint(greenPoint);
    public Vector3 RedWorld => transform.TransformPoint(redPoint);

    private void Reset()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        if (box != null)
        {
            box.isTrigger = true;
            greenPoint = box.center + new Vector3(0f, 0f, -box.size.z * 0.5f);
            redPoint = box.center + new Vector3(0f, 0f, box.size.z * 0.5f);
        }
    }

    private ThirdPersonOrbitCamBasic Cam()
    {
        if (cam == null) cam = FindObjectOfType<ThirdPersonOrbitCamBasic>();
        return cam;
    }

    private static bool IsPlayer(Collider other)
    {
        return other.GetComponentInParent<PlayerController>() != null;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsPlayer(other)) return;

        // Red only when the player really comes in through the red point (inside its radius).
        // Anywhere else the green (default) camera is used.
        Vector3 position = other.transform.position;
        enteredRed = (position - RedWorld).sqrMagnitude <= redRadius * redRadius;

        if (Cam() != null) Cam().EnterZone(this);
    }

    private void OnTriggerExit(Collider other)
    {
        if (!IsPlayer(other)) return;
        if (Cam() != null) Cam().ExitZone(this);
    }

    private void OnDisable()
    {
        if (cam != null) cam.ExitZone(this);
    }

    // ------------------------------------------------------------------
    // Gizmos (the draggable handles of the points are in Editor/CameraZoneEditor)
    // ------------------------------------------------------------------
    private static readonly Color Green = new Color(0.2f, 1f, 0.3f, 1f);
    private static readonly Color Red = new Color(1f, 0.25f, 0.25f, 1f);

    private void OnDrawGizmos()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        if (box == null) return;

        Matrix4x4 old = Gizmos.matrix;
        Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.9f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(box.center, box.size);
        Gizmos.matrix = old;

        Vector3 center = transform.TransformPoint(box.center);

        if (useEntrySides)
        {
            Gizmos.color = Green;
            Gizmos.DrawSphere(GreenWorld, 0.25f);
            Gizmos.DrawLine(center, GreenWorld);
            DrawView(null, GreenWorld, Green);

            Gizmos.color = Red;
            Gizmos.DrawSphere(RedWorld, 0.25f);
            Gizmos.color = new Color(Red.r, Red.g, Red.b, 0.6f);
            Gizmos.DrawWireSphere(RedWorld, redRadius); // entering inside this sphere = red
            Gizmos.color = Red;
            Gizmos.DrawLine(center, RedWorld);
            DrawView(redSide, RedWorld, Red);
            return;
        }

        DrawView(null, center, new Color(0.2f, 0.6f, 1f, 0.9f));
    }

    // Camera of a view: its fixed point or the direction of the side view (yaw arrow).
    private void DrawView(ZoneView view, Vector3 from, Color color)
    {
        ZoneMode m = view != null ? view.mode : mode;
        Transform fp = view != null ? view.fixedPoint : fixedPoint;
        float yaw = (view != null ? view.preset : preset).yaw;

        Gizmos.color = color;

        if (m == ZoneMode.ThirdPerson)
        {
            // Preview: the camera as it would be with the player standing at this point facing the zone's front.
            ThirdPersonSettings tp = view != null ? view.thirdPerson : thirdPerson;
            Quaternion facing = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            Vector3 camPos = from + facing * new Vector3(tp.lateral, tp.height, -tp.distance);
            Vector3 look = from + Vector3.up * tp.lookAtHeight;
            Gizmos.DrawWireSphere(camPos, 0.25f);
            Gizmos.DrawLine(camPos, look);
            Gizmos.DrawWireSphere(look, 0.1f);
            return;
        }

        if (m == ZoneMode.FixedPoint)
        {
            Transform p = fp != null ? fp : transform;
            Gizmos.DrawWireSphere(p.position, 0.3f);
            Gizmos.DrawRay(p.position, p.forward * 3f);
            Gizmos.DrawLine(from, p.position);
        }
        else
        {
            Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Gizmos.DrawRay(from, dir * 2f);
            Gizmos.DrawSphere(from + dir * 2f, 0.12f);
        }
    }
}
