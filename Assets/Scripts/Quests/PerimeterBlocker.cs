using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A solid blocker on a path (e.g. Cutscene_blocker in the Industrial District: the crime scene is closed off).
/// It stays until BOTH: the cutscene was seen AND the day is past Last Day (1 = there on day 1, gone from day 2 -
/// the cutscene plays on day 1, the party rests, and the street is open). Then it switches itself off FOR GOOD.
/// While it is there, bumping into it plays a talk (Blocked Dialogue: the Soldat saying the perimeter is closed to
/// civilians). The talk comes from a trigger zone made around the collider at start (the player stops a little before
/// solid walls, so he never really touches them); it plays again only after the player has stepped away.
/// </summary>
[RequireComponent(typeof(Collider))]
public class PerimeterBlocker : MonoBehaviour
{
    [Tooltip("The cutscene that must have been seen (empty = found in this scene).")]
    public CutsceneTrigger cutscene;
    [Tooltip("The blocker is still there on this day; it goes from the next day on (once the cutscene was seen).")]
    [Min(1)] public int lastDay = 1;
    [Tooltip("Said when the player bumps into the blocker.")]
    public DialogueSequence blockedDialogue;
    [Tooltip("How far around the collider the player counts as 'touching' it (m).")]
    public float touchMargin = 0.6f;

    string GoneKey => WorldMemory.KeyOf(this, "gone");
    bool _inside, _talking;
    float _cooldown;

    void Awake()
    {
        if (cutscene == null)
            foreach (var c in FindObjectsByType<CutsceneTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (c.gameObject.scene == gameObject.scene) { cutscene = c; break; }
        MakeTouchZone();
    }

    void OnEnable()
    {
        GameCalendar.DayChanged += OnDay;
        WorldMemory.Changed += Check;
        Check();
    }

    void OnDisable()
    {
        GameCalendar.DayChanged -= OnDay;
        WorldMemory.Changed -= Check;
    }

    void OnDay(int day) => Check();

    void Check()
    {
        if (WorldMemory.Has(GoneKey)) { gameObject.SetActive(false); return; }
        bool seen = cutscene != null && WorldMemory.Has(cutscene.SeenKey);
        if (seen && GameCalendar.Day > lastDay)
        {
            WorldMemory.Set(GoneKey);          // gone for good
            gameObject.SetActive(false);
        }
    }

    // a trigger a little bigger than the solid collider, on a child (its OnTrigger messages come here)
    void MakeTouchZone()
    {
        var solid = GetComponent<BoxCollider>();
        var zone = new GameObject("TouchZone");
        zone.transform.SetParent(transform, false);
        var box = zone.AddComponent<BoxCollider>();
        box.isTrigger = true;
        zone.AddComponent<TouchRelay>().owner = this;   // trigger messages go to the zone's own object, not to this one
        Vector3 ls = transform.lossyScale;
        Vector3 pad = new Vector3(touchMargin / Mathf.Max(0.001f, Mathf.Abs(ls.x)), touchMargin / Mathf.Max(0.001f, Mathf.Abs(ls.y)),
                                  touchMargin / Mathf.Max(0.001f, Mathf.Abs(ls.z))) * 2f;
        if (solid != null) { box.center = solid.center; box.size = solid.size + pad; }
        else
        {
            Bounds b = GetComponent<Collider>().bounds;
            box.center = transform.InverseTransformPoint(b.center);
            box.size = Vector3.Scale(b.size, new Vector3(1f / Mathf.Max(0.001f, Mathf.Abs(ls.x)), 1f / Mathf.Max(0.001f, Mathf.Abs(ls.y)), 1f / Mathf.Max(0.001f, Mathf.Abs(ls.z)))) + pad;
        }
    }

    /// <summary>Passes the touch zone's trigger messages on to the blocker.</summary>
    class TouchRelay : MonoBehaviour
    {
        public PerimeterBlocker owner;
        void OnTriggerEnter(Collider other) { if (owner != null) owner.Enter(other); }
        void OnTriggerExit(Collider other) { if (owner != null) owner.Exit(other); }
    }

    void Enter(Collider other)
    {
        if (other.GetComponentInParent<PlayerController>() == null) return;
        _inside = true;
        TryTalk();
    }

    void Exit(Collider other)
    {
        if (other.GetComponentInParent<PlayerController>() == null) return;
        _inside = false;
    }

    void Update()
    {
        if (_cooldown > 0f) _cooldown -= Time.deltaTime;
    }

    void TryTalk()
    {
        if (_talking || _cooldown > 0f || blockedDialogue == null) return;
        if (DialogueManager.Instance == null || DialogueManager.Instance.IsDialogueActive || UIFocus.Blocked) return;
        var lines = new List<DialogueLine>();
        if (blockedDialogue.firstTimeLines != null) lines.AddRange(blockedDialogue.firstTimeLines);
        if (lines.Count == 0) return;
        _talking = true;
        DialogueManager.Instance.StartInteractiveDialogue(lines, () => { _talking = false; _cooldown = 1.5f; });
    }
}
