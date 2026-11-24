using System.Collections;
using UnityEngine;

// A cultist (or any NPC) that bows when someone passes close by and STAYS bowed (never stands back up).
//
// Needs an Animator whose controller has:
//   - a "Stand" state (default) and a "Bow" state that plays the bow clip,
//   - a Trigger parameter named "Bow" that goes Stand -> Bow.
// (Cultist_Bow.controller already has this.)
//
// The bow plays until the upper body reaches its deepest point (detected from the humanoid bones) and the
// animator is frozen there. Without humanoid bones, "Hold At" (0..1 of the clip) is used instead.
// It only reacts while the priest is actually WALKING, and ignores the first second of the scene.
public class BowWhenPassing : MonoBehaviour
{
    [Tooltip("Quem faz o cultista reverenciar ao passar perto (o padre). Vazio = o personagem do jogador.")]
    [SerializeField] private Transform target;

    public enum TriggerMode
    {
        [InspectorName("Passes by (the priest walks past this cultist)")] PassesBy,
        [InspectorName("Distance (the priest comes close)")] Distance
    }

    [Tooltip("PassesBy: reverencia quando o padre, andando, chega a altura do cultista (bom para fileiras/bancos longe do corredor). " +
             "Distance: reverencia quando o padre chega perto.")]
    [SerializeField] private TriggerMode triggerMode = TriggerMode.PassesBy;

    [Tooltip("Distancia (no chao): o padre andando a menos disso do cultista tambem o faz reverenciar (nos dois modos).")]
    [SerializeField] private float triggerDistance = 2.5f;

    [Tooltip("PassesBy: o padre precisa passar a no maximo esta distancia para o lado do cultista.")]
    [SerializeField] private float maxSideDistance = 10f;

    [Tooltip("PassesBy: antecipa (metros) — o cultista comeca a reverenciar um pouco antes do padre chegar na altura dele.")]
    [SerializeField] private float anticipation = 1f;

    [Tooltip("LIGADO: ao iniciar, o cultista desce/sobe ate o chao logo abaixo dele. Necessario com Humanoid: a animacao " +
             "poe os pes no ponto de origem do objeto, e cultistas posicionados com a origem no meio do corpo flutuariam.")]
    [SerializeField] private bool snapFeetToGround = true;

    private Vector3 lastTargetPosition;
    private Vector3 walkDirection;
    private bool hasLastPosition;
    private float previousAhead;
    private bool hasPreviousAhead;

    [Tooltip("Atraso aleatorio (segundos) para os cultistas nao reverenciarem todos no mesmo frame.")]
    [SerializeField] private Vector2 randomDelay = new Vector2(0f, 0.3f);

    [Tooltip("Ponto da animacao (0 a 1) em que a reverencia para e fica parada. Preenchido pela ferramenta de setup " +
             "com o ponto mais baixo da reverencia; ajuste se quiser mais ou menos inclinado.")]
    [Range(0f, 1f)]
    [SerializeField] private float holdAt = 0.5f;

    [Tooltip("Nome do Trigger e do estado no Animator.")]
    [SerializeField] private string bowTrigger = "Bow";
    [SerializeField] private string bowState = "Bow";

    private Animator animator;
    private bool started;
    private bool holding;
    private bool bowTriggered;
    private int standStateHash;
    private float standingBend, deepestBend;

    [Header("Deteccao do padre andando")]
    [Tooltip("Segundos no inicio da cena em que ninguem reverencia (a Timeline posiciona o padre nesse momento).")]
    [SerializeField] private float startDelay = 1f;
    [Tooltip("Velocidade minima (m/s) para considerar que o padre esta andando.")]
    [SerializeField] private float minWalkSpeed = 0.3f;
    [Tooltip("Um salto maior que isso num frame e um corte/teleporte, nao uma caminhada.")]
    [SerializeField] private float teleportDistance = 1.5f;

    public bool IsBowing => started;

    private static readonly System.Collections.Generic.List<BowWhenPassing> All = new System.Collections.Generic.List<BowWhenPassing>();

    private void Awake()
    {
        animator = GetComponentInChildren<Animator>();
    }

    private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    private void OnDisable() { All.Remove(this); }

    // Every cultist stands up and never bows again in this scene.
    public static void StandUpAll()
    {
        foreach (BowWhenPassing b in All.ToArray())
            if (b != null) b.StandUp();
    }

    [Tooltip("Segundos para levantar da reverencia.")]
    [SerializeField] private float standUpTime = 0.8f;

    // Stops bowing: rises smoothly back to the standing pose and stays there.
    public void StandUp()
    {
        StopAllCoroutines();
        bool wasBowing = bowTriggered;
        started = true;      // never bows again
        holding = true;      // the hold logic stops
        if (animator == null || !wasBowing) return;

        animator.speed = 1f;
        animator.ResetTrigger(bowTrigger);
        animator.CrossFadeInFixedTime(standStateHash, standUpTime, 0, 0f);
    }

    private void Start()
    {
        if (snapFeetToGround) SnapToGround();

        if (target == null) target = FindPriest();

        CheckSetup();
    }

    // No target set: the priest of the ritual (who the congregation looks at / the walking rig / an object named
    // PriestRig or Priest), else the player.
    private static Transform FindPriest()
    {
        Ritual.CongregationController congregation = FindAnyObjectByType<Ritual.CongregationController>();
        if (congregation != null && congregation.lookTarget != null) return congregation.lookTarget;

        Ritual.PriestWalkBob walk = FindAnyObjectByType<Ritual.PriestWalkBob>();
        if (walk != null && walk.walkRig != null) return walk.walkRig;

        GameObject named = GameObject.Find("PriestRig");
        if (named == null) named = GameObject.Find("Priest");
        if (named != null) return named.transform;

        PlayerController player = FindAnyObjectByType<PlayerController>();
        return player != null ? player.transform : null;
    }

    // Tells in the Console why a cultist would never bow.
    private void CheckSetup()
    {
        if (animator == null) { Debug.LogWarning($"[BowWhenPassing] {name}: no Animator.", this); return; }
        if (animator.runtimeAnimatorController == null) Debug.LogWarning($"[BowWhenPassing] {name}: the Animator has no Controller (use Cultist_Bow.controller).", this);
        if (animator.avatar == null || !animator.avatar.isHuman) Debug.LogWarning($"[BowWhenPassing] {name}: the Animator has no HUMANOID Avatar (set the FBX Rig to Humanoid and assign its Avatar).", this);
        if (target == null) Debug.LogWarning($"[BowWhenPassing] {name}: no Target (the priest) found - drag the priest into 'Target'.", this);

        bool hasTrigger = false;
        foreach (AnimatorControllerParameter p in animator.parameters)
            if (p.name == bowTrigger && p.type == AnimatorControllerParameterType.Trigger) hasTrigger = true;
        if (animator.runtimeAnimatorController != null && !hasTrigger)
            Debug.LogWarning($"[BowWhenPassing] {name}: the controller has no Trigger named '{bowTrigger}'.", this);
    }

    private void Update()
    {
        if (animator == null) return;

        if (!started)
        {
            if (target == null) return;

            if (ShouldBow()) BowNow();
            return;
        }

        if (holding || !bowTriggered) return;

        // Freeze at the deepest point of the bow, found by watching the body itself: the moment the upper body
        // stops bending forward and starts to come back up, the animator is frozen. This doesn't depend on
        // state names or on a fixed time in the clip.
        if (animator.isHuman)
        {
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);

            if (hips != null && head != null)
            {
                float bend = Vector3.Angle(Vector3.up, head.position - hips.position);

                if (bend > deepestBend) deepestBend = bend;
                else if (deepestBend - standingBend > 8f && bend < deepestBend - 0.5f) { Freeze(); return; }
            }
        }

        // Fallback: the state the trigger led to (any state other than the starting one).
        if (animator.IsInTransition(0)) return;
        AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
        if (info.fullPathHash == standStateHash && !info.IsName(bowState)) return;

        if (!animator.isHuman)
        {
            if (info.normalizedTime >= holdAt) Freeze();
        }
        else if (info.normalizedTime >= 0.95f)
        {
            // The deepest point was not detected: jump back to "Hold At" of the clip and stay there.
            animator.Play(info.fullPathHash, 0, holdAt);
            animator.Update(0f);
            Freeze();
        }
    }

    private void Freeze()
    {
        animator.speed = 0f;
        holding = true;
    }

    // Puts the object's origin (where the humanoid feet go) on the floor right below it.
    private void SnapToGround()
    {
        Vector3 from = transform.position + Vector3.up * 0.05f;
        RaycastHit[] hits = Physics.RaycastAll(from, Vector3.down, 5f, ~0, QueryTriggerInteraction.Ignore);

        float best = float.MaxValue;
        Vector3 floor = Vector3.zero;
        bool found = false;

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.IsChildOf(transform)) continue; // own colliders
            if (hit.distance < best) { best = hit.distance; floor = hit.point; found = true; }
        }

        if (!found) return;

        Vector3 p = transform.position;
        p.y = floor.y;
        transform.position = p;
    }

    private bool ShouldBow()
    {
        Vector3 toMe = transform.position - target.position;
        toMe.y = 0f;

        if (triggerMode == TriggerMode.Distance)
            return Time.timeSinceLevelLoad >= startDelay && toMe.sqrMagnitude <= triggerDistance * triggerDistance;

        // Track how the priest is walking (direction and speed) from his movement.
        Vector3 position = target.position;
        bool walking = false;

        if (hasLastPosition)
        {
            Vector3 step = position - lastTargetPosition;
            step.y = 0f;
            float speed = step.magnitude / Mathf.Max(Time.deltaTime, 0.0001f);

            if (step.magnitude > teleportDistance)
            {
                // A jump (the Timeline placing him at its start, a cut): not walking. Start measuring again.
                hasPreviousAhead = false;
                walkDirection = Vector3.zero;
            }
            else if (speed >= minWalkSpeed)
            {
                walkDirection = walkDirection == Vector3.zero ? step.normalized : Vector3.Slerp(walkDirection, step.normalized, 0.2f).normalized;
                walking = true;
            }
        }
        lastTargetPosition = position;
        hasLastPosition = true;

        // Nothing happens in the first moments of the scene, nor while the priest is standing still.
        if (Time.timeSinceLevelLoad < startDelay || !walking || walkDirection == Vector3.zero) return false;

        float ahead = Vector3.Dot(toMe, walkDirection);        // > 0: I'm still ahead of the priest
        float side = (toMe - walkDirection * ahead).magnitude; // how far from his path

        // Bow the moment he reaches my row (crosses from "ahead of me" to "beside me")...
        bool crossed = hasPreviousAhead && previousAhead > anticipation && ahead <= anticipation;
        previousAhead = ahead;
        hasPreviousAhead = true;

        // ...or when he walks really close by.
        return (crossed && side <= maxSideDistance) || toMe.sqrMagnitude <= triggerDistance * triggerDistance;
    }

    // Starts the bow now (also usable from events / the Scenario Director).
    public void BowNow()
    {
        if (started || animator == null) return;
        started = true;
        StartCoroutine(BowAfterDelay());
    }

    private IEnumerator BowAfterDelay()
    {
        float delay = Random.Range(Mathf.Min(randomDelay.x, randomDelay.y), Mathf.Max(randomDelay.x, randomDelay.y));
        if (delay > 0f) yield return new WaitForSeconds(delay);

        // Remember the standing pose and state, to measure the bow against them.
        standStateHash = animator.GetCurrentAnimatorStateInfo(0).fullPathHash;
        standingBend = deepestBend = CurrentBend();

        animator.speed = 1f;
        animator.SetTrigger(bowTrigger);
        bowTriggered = true;
    }

    private float CurrentBend()
    {
        if (!animator.isHuman) return 0f;
        Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
        return hips != null && head != null ? Vector3.Angle(Vector3.up, head.position - hips.position) : 0f;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.8f, 0.3f, 1f, 0.8f);
        if (triggerMode == TriggerMode.Distance) Gizmos.DrawWireSphere(transform.position, triggerDistance);
        else Gizmos.DrawWireSphere(transform.position, 0.3f);
    }
}
