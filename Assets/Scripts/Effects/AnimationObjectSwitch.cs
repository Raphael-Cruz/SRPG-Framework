using System.Collections;
using UnityEngine;

// Turns objects on/off. Two ways to trigger it (use one or both):
//
// 1) ANIMATION EVENT - example: the blacksmith hits the anvil and sparks appear.
//    - Put this script on the SAME GameObject as the Animator (animation events only reach scripts there).
//    - Drag the object (the sparks) into "Target". In the animation add an Animation Event and pick:
//        Pulse   - turns the objects ON, then OFF by itself after "Active Seconds" (sparks / flashes).
//        Toggle  - flips them: on the first pass they turn on, on the next they turn off, and so on.
//        Show / Hide - turn them on / off explicitly (two events: one to show, one to hide).
//
// 2) TRIGGER - example: walking through a door turns off all the houses (to save performance), walking
//    through it again turns them back on.
//    - Put this script on an object with a Collider set as Trigger (e.g. a box in the doorway).
//    - Put all the houses under one parent and drag that parent into "Target" (more objects: "More Targets").
//    - Turn on "Use Trigger", pick the "Trigger Mode", and untick "Start Hidden" if they should start visible.
//    - Only the PLAYER activates it.
public class AnimationObjectSwitch : MonoBehaviour
{
    public enum TriggerMode
    {
        [InspectorName("Toggle on every entry (off, on, off...)")] ToggleOnEnter,
        [InspectorName("Hide on enter, show on exit")] HideOnEnterShowOnExit,
        [InspectorName("Show on enter, hide on exit")] ShowOnEnterHideOnExit,
        [InspectorName("Only hide on enter")] HideOnEnter,
        [InspectorName("Only show on enter")] ShowOnEnter
    }

    [Header("Objects")]
    [Tooltip("The object to turn on/off (the sparks, or the parent that holds all the houses).")]
    [SerializeField] private GameObject target;

    [Tooltip("More objects that follow the same rule as Target.")]
    [SerializeField] private GameObject[] moreTargets;

    [Header("Animation event")]
    [Tooltip("Pulse: how long the objects stay on before turning off by themselves.")]
    [SerializeField] private float activeSeconds = 0.4f;

    [Tooltip("ON: the objects start turned off when the scene begins. For houses that should start VISIBLE, untick it.")]
    [SerializeField] private bool startHidden = true;

    [Header("Trigger (player walks into a trigger collider)")]
    [SerializeField] private bool useTrigger = false;
    [SerializeField] private TriggerMode triggerMode = TriggerMode.ToggleOnEnter;

    private Coroutine pulse;

    private void Awake()
    {
        if (startHidden) SetAll(false);
    }

    private void Start()
    {
        if (useTrigger && GetComponent<Collider>() == null)
            Debug.LogWarning("[AnimationObjectSwitch] Use Trigger is on but there is no Collider on this object. " +
                             "Add a Collider and tick 'Is Trigger'.", this);
    }

    // ------------------------------------------------------------------
    // Trigger
    // ------------------------------------------------------------------

    private static bool IsPlayer(Collider other)
    {
        return other.GetComponentInParent<BasicBehaviour>() != null;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!useTrigger || !IsPlayer(other)) return;

        switch (triggerMode)
        {
            case TriggerMode.ToggleOnEnter: Toggle(); break;
            case TriggerMode.HideOnEnterShowOnExit:
            case TriggerMode.HideOnEnter: Hide(); break;
            case TriggerMode.ShowOnEnterHideOnExit:
            case TriggerMode.ShowOnEnter: Show(); break;
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (!useTrigger || !IsPlayer(other)) return;

        switch (triggerMode)
        {
            case TriggerMode.HideOnEnterShowOnExit: Show(); break;
            case TriggerMode.ShowOnEnterHideOnExit: Hide(); break;
        }
    }

    // ------------------------------------------------------------------
    // Targets
    // ------------------------------------------------------------------

    private void SetAll(bool active)
    {
        if (target != null) target.SetActive(active);

        if (moreTargets == null) return;
        foreach (GameObject go in moreTargets)
            if (go != null) go.SetActive(active);
    }

    private bool HasTargets()
    {
        if (target != null) return true;

        if (moreTargets != null)
            foreach (GameObject go in moreTargets)
                if (go != null) return true;

        return false;
    }

    // The first target decides what "toggle" means.
    private bool AnyActive()
    {
        if (target != null) return target.activeSelf;

        if (moreTargets != null)
            foreach (GameObject go in moreTargets)
                if (go != null) return go.activeSelf;

        return false;
    }

    private void StopPulse()
    {
        if (pulse != null) { StopCoroutine(pulse); pulse = null; }
    }

    // ------------------------------------------------------------------
    // Animation Events (also used by the trigger)
    // ------------------------------------------------------------------

    // Animation Event: on for "Active Seconds", then off. Restarts if it is still on.
    public void Pulse()
    {
        if (!HasTargets()) return;

        StopPulse();

        SetAll(false); // off then on, so particle effects restart from the beginning
        SetAll(true);
        RestartParticles();

        pulse = StartCoroutine(TurnOffAfter(activeSeconds));
    }

    // Animation Event / trigger: flips the objects (on -> off -> on ...).
    public void Toggle()
    {
        if (!HasTargets()) return;

        StopPulse();

        bool turnOn = !AnyActive();
        SetAll(turnOn);
        if (turnOn) RestartParticles();
    }

    // Animation Event / trigger: on.
    public void Show()
    {
        if (!HasTargets()) return;

        StopPulse();

        SetAll(true);
        RestartParticles();
    }

    // Animation Event / trigger: off.
    public void Hide()
    {
        if (!HasTargets()) return;

        StopPulse();
        SetAll(false);
    }

    private IEnumerator TurnOffAfter(float seconds)
    {
        yield return new WaitForSeconds(Mathf.Max(0f, seconds));

        SetAll(false);
        pulse = null;
    }

    private void RestartParticles()
    {
        RestartParticlesOf(target);

        if (moreTargets == null) return;
        foreach (GameObject go in moreTargets) RestartParticlesOf(go);
    }

    private static void RestartParticlesOf(GameObject go)
    {
        if (go == null) return;

        foreach (ParticleSystem ps in go.GetComponentsInChildren<ParticleSystem>(true))
        {
            ps.Clear(true);
            ps.Play(true);
        }
    }

    private void OnDisable()
    {
        StopPulse();
    }
}
