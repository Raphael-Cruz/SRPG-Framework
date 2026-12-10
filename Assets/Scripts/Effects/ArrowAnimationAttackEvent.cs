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

    /// <summary>The arrow (or the skill's projectile) left the hand (area skills start their strike here).</summary>
    public event System.Action Fired;

    // True when this character's hit comes from the arrow touching the enemy.
    public bool DrivesHit => hitOnArrowTouch;
    /// <summary>How fast its arrow flies (m/s).</summary>
    public float Speed => speed;

    [Header("Events")]
    [SerializeField] private UnityEvent onArrowShown;
    [SerializeField] private UnityEvent onArrowFired;
    [Tooltip("Called when the arrow touches the enemy (play a hit sound/effect here).")]
    [SerializeField] private UnityEvent onArrowHit;

    [Header("Held arrow on the string")]
    [Tooltip("Once the arrow is on the string, it is kept straight from the drawing hand to the bow hand, so it passes " +
             "through the bow (the animation alone leaves it at an angle).")]
    [SerializeField] private bool alignOnString = true;
    [Tooltip("The hands closer than this (metres) = the arrow has been put on the string.")]
    [SerializeField] private float nockDistance = 0.35f;
    [Tooltip("Seconds to straighten it once it is on the string.")]
    [SerializeField] private float alignBlendTime = 0.15f;

    private Animator handsAnimator;
    private bool nocked;
    private float nockedAt;

    private GameObject heldArrow;
    private GameObject flyingArrow;
    private Coroutine flight;

    // The tip axis, worked out ONCE from the template: the arrow's pivot sits in the middle of its shaft, so the
    // "which end sticks out further" test is nearly a tie, and doing it again on every copy (through the moving
    // hand's transforms) made it flip from shot to shot - arrows ended up backwards.
    private bool tipCached;
    private Vector3 cachedTip = Vector3.forward;

    private void Awake()
    {
        if (arrowObject != null)
        {
            arrowObject.SetActive(false); // template always starts hidden
            cachedTip = DetectLongestAxisLocal(arrowObject.transform);
            tipCached = true;
        }
    }

    // the longest axis of the arrow's meshes in its OWN space (no world round trip: stable), toward the end farther
    // from the pivot
    private static Vector3 DetectLongestAxisLocal(Transform root)
    {
        bool has = false;
        Bounds local = default;
        Matrix4x4 toRoot = root.worldToLocalMatrix;
        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            // the mesh's bounds (always available; its vertices are not, in play, unless the mesh is Read/Write)
            Matrix4x4 m = toRoot * mf.transform.localToWorldMatrix;
            Bounds mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                Vector3 p = m.MultiplyPoint3x4(c);
                if (!has) { local = new Bounds(p, Vector3.zero); has = true; } else local.Encapsulate(p);
            }
        }
        if (!has) return Vector3.forward;
        Vector3 size = local.size;
        int axis = 2;
        if (size.x >= size.y && size.x >= size.z) axis = 0;
        else if (size.y >= size.x && size.y >= size.z) axis = 1;
        Vector3 result = Vector3.zero;
        result[axis] = local.center[axis] >= 0f ? 1f : -1f;
        return result;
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
        nocked = false;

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
        CombatPresentationController stage = CombatPresentationController.Instance;
        bool miss = stage != null && stage.PendingMiss;
        Vector3 tipLocal = GetTipAxisLocal(flyingArrow.transform);

        // the skill's own projectile (SkillPresentation > Projectile, e.g. a flame arrow) replaces the normal arrow
        SkillPresentation p = stage != null ? stage.CurrentPresentation : null;
        if (p != null && p.projectile != null)
        {
            GameObject proj = Instantiate(p.projectile, flyingArrow.transform.position, flyingArrow.transform.rotation);
            proj.transform.localScale = p.projectile.transform.localScale * p.projectileScale;
            Destroy(flyingArrow);
            flyingArrow = proj;
            tipLocal = p.projectileTipAxis;
        }

        onArrowFired?.Invoke();
        Fired?.Invoke();

        // hit: lands on the body / miss: flies past the target (the swoosh plays as it goes by)
        float arc = p != null && p.projectile != null ? p.projectileArc : 0f;
        float spd = p != null && p.projectile != null ? p.projectileSpeed : speed;
        if (target == null)
        {
            ProjectileFlight.Launch(flyingArrow, null, spd, arc, false, tipLocal, null);
        }
        else
        {
            ProjectileFlight.Launch(flyingArrow, target, spd, arc, miss, tipLocal, RaiseHit);
        }
        flyingArrow = null;     // the flight owns it now
    }

    /// <summary>Finishers (FinisherStabArrow): the arrow model template and the axis out of its tip, in its own space.</summary>
    public GameObject ArrowTemplate => arrowObject;
    public Vector3 ArrowTipAxis(Transform arrowRoot) => GetTipAxisLocal(arrowRoot);

    // Tip direction in the arrow's own space (before it is rotated for the flight).
    private Vector3 GetTipAxisLocal(Transform arrowRoot)
    {
        Vector3 axis;

        if (autoDetectTipAxis)
        {
            if (!tipCached && arrowObject != null) { cachedTip = DetectLongestAxisLocal(arrowObject.transform); tipCached = true; }
            axis = tipCached ? cachedTip : DetectLongestAxis(arrowRoot);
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

    // After the animation: the arrow on the string goes straight from the drawing hand (right) to the bow hand (left).
    // How far the arrow's tail (nock) is behind its pivot, in its own space (the pivot of Arrow.obj is mid-shaft).
    private float tailLocal = -1f;

    private float TailLocal(Transform arrowRoot, Vector3 tipLocalAxis)
    {
        if (tailLocal >= 0f) return tailLocal;
        float min = 0f; bool has = false;
        Matrix4x4 toRoot = arrowRoot.worldToLocalMatrix;
        foreach (MeshFilter mf in arrowRoot.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            Matrix4x4 m = toRoot * mf.transform.localToWorldMatrix;
            Bounds mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                float d = Vector3.Dot(m.MultiplyPoint3x4(c), tipLocalAxis);
                min = has ? Mathf.Min(min, d) : d; has = true;
            }
        }
        tailLocal = has ? Mathf.Max(0f, -min) : 0f;
        return tailLocal;
    }

    // After the animation: once on the string, the arrow's NOCK sits between the drawing hand's index and middle
    // fingers and the shaft goes straight to the bow hand (the animation alone leaves it off the fingers / at an angle).
    private void LateUpdate()
    {
        if (!alignOnString || heldArrow == null) return;
        if (handsAnimator == null) handsAnimator = GetComponent<Animator>() != null ? GetComponent<Animator>() : GetComponentInParent<Animator>();
        if (handsAnimator == null || !handsAnimator.isHuman) return;
        Transform draw = handsAnimator.GetBoneTransform(HumanBodyBones.RightHand);
        Transform bow = handsAnimator.GetBoneTransform(HumanBodyBones.LeftHand);
        if (draw == null || bow == null) return;

        // it is on the string once the hands come together (after taking it from the quiver)
        if (!nocked && (bow.position - draw.position).magnitude < nockDistance) { nocked = true; nockedAt = Time.time; }
        if (!nocked) return;

        // the string is held between the index and middle fingers; the shaft rests on the bow hand
        Transform idx = handsAnimator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
        Transform mid = handsAnimator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
        Vector3 nock = idx != null && mid != null ? (idx.position + mid.position) * 0.5f : draw.position;
        Transform gripBone = handsAnimator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
        Vector3 grip = gripBone != null ? (bow.position + gripBone.position) * 0.5f : bow.position;

        Vector3 dir = grip - nock;
        if (dir.sqrMagnitude < 0.0001f) return;
        dir.Normalize();

        Vector3 tipLocalAxis = GetTipAxisLocal(heldArrow.transform);
        Vector3 tipNow = heldArrow.transform.rotation * tipLocalAxis;
        Quaternion straight = Quaternion.FromToRotation(tipNow, dir) * heldArrow.transform.rotation;
        float tail = heldArrow.transform.TransformVector(tipLocalAxis * TailLocal(heldArrow.transform, tipLocalAxis)).magnitude;
        Vector3 place = nock + dir * tail;                               // the pivot, so that the tail is at the fingers

        float w = alignBlendTime > 0f ? Mathf.Clamp01((Time.time - nockedAt) / alignBlendTime) : 1f;
        w = Mathf.SmoothStep(0f, 1f, w);
        heldArrow.transform.SetPositionAndRotation(Vector3.Lerp(heldArrow.transform.position, place, w),
                                                   Quaternion.Slerp(heldArrow.transform.rotation, straight, w));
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
