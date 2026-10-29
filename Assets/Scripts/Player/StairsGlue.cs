using UnityEngine;

// Keeps the player glued to the surface of a StairsRamp, up and down. Added to the player automatically by
// StairsRamp (no setup needed).
//
// Every physics step, if the ground right below the player is a StairsRamp, the player's height is set to that
// surface (moved quickly but smoothly) and the vertical speed is cancelled. So walking down never turns into
// a fall, and walking up isn't slowed by the collider. Jumping is left alone.
[DefaultExecutionOrder(100)]
public class StairsGlue : MonoBehaviour
{
    [Tooltip("Ate onde acima dos pes o chao e procurado (cobre degraus que sobem de repente).")]
    [SerializeField] private float searchUp = 0.6f;

    [Tooltip("Ate onde abaixo dos pes o chao e procurado. Maior = cola em descidas mais ingremes.")]
    [SerializeField] private float searchDown = 0.9f;

    [Tooltip("Velocidade maxima (unidades por segundo) com que a altura se ajusta a rampa.")]
    [SerializeField] private float snapSpeed = 14f;

    private static readonly int JumpHash = Animator.StringToHash("Jump");

    private BasicBehaviour behaviour;
    private Rigidbody body;

    private void Awake()
    {
        behaviour = GetComponent<BasicBehaviour>();
        body = GetComponent<Rigidbody>();
    }

    private void FixedUpdate()
    {
        if (body == null) return;

        // Don't fight a jump.
        if (behaviour != null && behaviour.GetAnim != null && behaviour.GetAnim.GetBool(JumpHash)) return;
        if (body.linearVelocity.y > 2f) return;

        Vector3 origin = body.position + Vector3.up * searchUp;
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, searchUp + searchDown, ~0, QueryTriggerInteraction.Ignore);

        // Closest surface that is a stairs ramp and not the player himself.
        float bestDistance = float.MaxValue;
        RaycastHit best = default;
        bool found = false;

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.IsChildOf(transform)) continue;

            if (hit.distance < bestDistance)
            {
                bestDistance = hit.distance;
                best = hit;
                found = true;
            }
        }

        // The nearest thing below must be the ramp: anything else (a floor, a rock) means we are not on it.
        if (!found || best.collider.GetComponentInParent<StairsRamp>() == null) return;

        Vector3 position = body.position;
        position.y = Mathf.MoveTowards(position.y, best.point.y, snapSpeed * Time.fixedDeltaTime);
        body.position = position;

        Vector3 velocity = body.linearVelocity;
        if (velocity.y < 0f || Mathf.Abs(best.point.y - position.y) < 0.05f) velocity.y = 0f;
        body.linearVelocity = velocity;
    }
}
