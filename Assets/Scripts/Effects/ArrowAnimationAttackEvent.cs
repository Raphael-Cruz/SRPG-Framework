using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// Shoots an arrow from animation events.
//
// Setup:
//  1. Put this script on the SAME GameObject as the Animator (animation events
//     only reach scripts on that object).
//  2. Put the arrow model as a child of the hand/quiver bone and assign it to
//     "Arrow Object". Leave it DISABLED - it is only a template.
//  3. In the attack animation add two Animation Events:
//       - ShowArrow  at the frame the hand touches the quiver
//       - FireArrow  at the frame she releases
//
// ShowArrow spawns a copy of the template in the hand. FireArrow detaches that
// copy and flies it straight at the enemy; the copy is destroyed when it touches
// the enemy. The template stays untouched, so every attack gets a new arrow.
public class ArrowAnimationAttackEvent : MonoBehaviour
{
    [Header("Arrow")]
    [Tooltip("Arrow model, child of the hand/quiver. Leave DISABLED - used as a template.")]
    [SerializeField] private GameObject arrowObject;

    [Header("Flight")]
    [Tooltip("Units per second.")]
    [SerializeField] private float speed = 25f;

    [Tooltip("Safety: the arrow disappears after this many seconds even if it hits nothing.")]
    [SerializeField] private float maxFlightTime = 2f;

    [Tooltip("The arrow counts as touching when it gets this close to the enemy's body.")]
    [SerializeField] private float hitPadding = 0.1f;

    [Tooltip("ON: the arrow's tip axis is detected from the model's shape (its longest axis).")]
    [SerializeField] private bool autoDetectTipAxis = true;

    [Tooltip("Used when Auto Detect is OFF: the arrow-model axis that points out of the tip.")]
    [SerializeField] private TipAxis tipAxis = TipAxis.PlusZ;

    [Tooltip("The detected/selected tip is the wrong end: flip it.")]
    [SerializeField] private bool flipTip = false;

    public enum TipAxis { PlusX, MinusX, PlusY, MinusY, PlusZ, MinusZ }

    [Header("Hit")]
    [Tooltip("ON: the hit (damage, enemy reaction, camera shake) happens at the moment the arrow touches the enemy, " +
             "instead of at an OnHit event in the attack animation. OnHit events of this character are ignored.")]
    [SerializeField] private bool hitOnArrowTouch = true;
    [Tooltip("Strength of the hit when the arrow lands (1 = full).")]
    [SerializeField] private float hitIntensity = 1f;

    // True when this character's hit comes from the arrow touching the enemy.
    public bool DrivesHit => hitOnArrowTouch;

    [Header("Events")]
    [SerializeField] private UnityEvent onArrowShown;
    [SerializeField] private UnityEvent onArrowFired;
    [Tooltip("Called when the arrow touches the enemy (play a hit sound/effect here).")]
    [SerializeField] private UnityEvent onArrowHit;

    private GameObject heldArrow;
    private GameObject flyingArrow;
    private Coroutine flight;

    private void Awake()
    {
        if (arrowObject != null)
            arrowObject.SetActive(false); // template always starts hidden
    }

    private void OnDisable()
    {
        CleanUp();
    }

    // ------------------------------------------------------------------
    // Animation events
    // ------------------------------------------------------------------

    // Hand reaches the quiver: an arrow appears in the hand.
    public void ShowArrow()
    {
        if (arrowObject == null)
        {
            Debug.LogWarning("[ArrowAnimationAttackEvent] No Arrow Object assigned.", this);
            return;
        }

        if (heldArrow != null) Destroy(heldArrow); // a previous arrow that was never fired

        heldArrow = Instantiate(arrowObject, arrowObject.transform.parent);
        heldArrow.name = arrowObject.name + " (held)";
        heldArrow.transform.localPosition = arrowObject.transform.localPosition;
        heldArrow.transform.localRotation = arrowObject.transform.localRotation;
        heldArrow.transform.localScale = arrowObject.transform.localScale;
        heldArrow.SetActive(true);

        onArrowShown?.Invoke();
    }

    // Release frame: the arrow leaves the hand and flies straight at the enemy.
    public void FireArrow()
    {
        if (heldArrow == null)
        {
            // Event order mistake or missing ShowArrow: still shoot something.
            ShowArrow();
            if (heldArrow == null) return;
        }

        flyingArrow = heldArrow;
        heldArrow = null;
        flyingArrow.transform.SetParent(null, true); // leave the character, keep world pose

        Transform target = ResolveTarget();
        Vector3 direction;

        if (target != null)
        {
            Vector3 aim = GetBounds(target).center;
            direction = (aim - flyingArrow.transform.position).normalized;
        }
        else
        {
            direction = transform.forward; // no target found: fly where she looks
        }

        if (direction.sqrMagnitude > 0.0001f)
        {
            // Turn the arrow so its TIP axis points exactly along the flight.
            Vector3 tipLocal = GetTipAxisLocal(flyingArrow.transform);
            flyingArrow.transform.rotation = Quaternion.FromToRotation(tipLocal, direction);
        }

        onArrowFired?.Invoke();

        if (flight != null) StopCoroutine(flight);
        flight = StartCoroutine(Fly(flyingArrow, direction, target));
    }

    // Tip direction in the arrow's own space (before it is rotated for the flight).
    private Vector3 GetTipAxisLocal(Transform arrowRoot)
    {
        Vector3 axis;

        if (autoDetectTipAxis)
        {
            axis = DetectLongestAxis(arrowRoot);
        }
        else
        {
            switch (tipAxis)
            {
                case TipAxis.PlusX:  axis = Vector3.right;   break;
                case TipAxis.MinusX: axis = Vector3.left;    break;
                case TipAxis.PlusY:  axis = Vector3.up;      break;
                case TipAxis.MinusY: axis = Vector3.down;    break;
                case TipAxis.MinusZ: axis = Vector3.back;    break;
                default:             axis = Vector3.forward; break;
            }
        }

        return flipTip ? -axis : axis;
    }

    // The arrow is long and thin, so its longest side is the shaft. The tip is
    // the end farther from the pivot (most arrows have the pivot at the tail).
    private static Vector3 DetectLongestAxis(Transform root)
    {
        bool has = false;
        Bounds local = default;

        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;

            Bounds mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3(
                    (i & 1) == 0 ? -1f : 1f,
                    (i & 2) == 0 ? -1f : 1f,
                    (i & 4) == 0 ? -1f : 1f));

                Vector3 inRoot = root.InverseTransformPoint(mf.transform.TransformPoint(corner));
                if (!has) { local = new Bounds(inRoot, Vector3.zero); has = true; }
                else local.Encapsulate(inRoot);
            }
        }

        if (!has) return Vector3.forward;

        Vector3 size = local.size;
        int axis = 2;
        if (size.x >= size.y && size.x >= size.z) axis = 0;
        else if (size.y >= size.x && size.y >= size.z) axis = 1;

        // Sign: toward the side that sticks out farther from the pivot (0,0,0).
        float sign = local.center[axis] >= 0f ? 1f : -1f;

        Vector3 result = Vector3.zero;
        result[axis] = sign;
        return result;
    }

    // Optional: call from an event to drop the held arrow (e.g. an interrupted attack).
    public void HideArrow()
    {
        if (heldArrow != null) Destroy(heldArrow);
        heldArrow = null;
    }

    // ------------------------------------------------------------------
    // Flight
    // ------------------------------------------------------------------

    private IEnumerator Fly(GameObject arrow, Vector3 direction, Transform target)
    {
        float elapsed = 0f;
        bool touched = false;

        while (arrow != null && elapsed < maxFlightTime)
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            arrow.transform.position += direction * speed * dt;

            if (target != null && TouchesTarget(arrow.transform.position, target))
            {
                touched = true;
                RaiseHit();
                break;
            }

            yield return null;
        }

        // Safety: the arrow never reached the enemy's body (a miss in the maths) - the hit still lands,
        // otherwise the attack would wait for it until the timeout.
        if (!touched && arrow != null && target != null) RaiseHit();

        if (arrow != null) Destroy(arrow);
        if (flyingArrow == arrow) flyingArrow = null;
        flight = null;
    }

    private void RaiseHit()
    {
        onArrowHit?.Invoke();

        if (hitOnArrowTouch && CombatPresentationController.Instance != null)
            CombatPresentationController.Instance.NotifyHit(hitIntensity);
    }

    private bool TouchesTarget(Vector3 point, Transform target)
    {
        if (target == null) return false;

        Bounds b = GetBounds(target);
        return b.SqrDistance(point) <= hitPadding * hitPadding;
    }

    // ------------------------------------------------------------------
    // Target lookup
    // ------------------------------------------------------------------

    // On the combat stage the target is the cloned defender; on the tactical
    // grid it is whoever CombatSystem told this unit's visual to attack.
    private Transform ResolveTarget()
    {
        CombatPresentationController stage = CombatPresentationController.Instance;
        if (stage != null && stage.IsInCombatView && stage.DefenderStageTransform != null)
            return stage.DefenderStageTransform;

        UnitVisual visual = GetComponentInParent<UnitVisual>();
        return visual != null ? visual.AttackTarget : null;
    }

    // Body bounds of the target, from its renderers (fallback: a point at its feet + 1m).
    private static Bounds GetBounds(Transform target)
    {
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>();
        Bounds bounds = default;
        bool has = false;

        foreach (Renderer r in renderers)
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;

            if (!has) { bounds = r.bounds; has = true; }
            else bounds.Encapsulate(r.bounds);
        }

        if (!has)
            bounds = new Bounds(target.position + Vector3.up, Vector3.one * 0.5f);

        return bounds;
    }

    private void CleanUp()
    {
        if (flight != null) StopCoroutine(flight);
        flight = null;

        if (heldArrow != null) Destroy(heldArrow);
        if (flyingArrow != null) Destroy(flyingArrow);
        heldArrow = null;
        flyingArrow = null;
    }
}
