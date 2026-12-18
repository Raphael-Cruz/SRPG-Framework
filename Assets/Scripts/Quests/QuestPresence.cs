using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Objects that exist only during part of a quest: e.g. Mads at his spot until the party has been told, then a
/// second Mads at the crime scene from the next stage on. Put it on an object that stays on (e.g. "QuestWorld")
/// and list the Targets: they are on while the condition is met, off otherwise.
/// A change is not made in front of the player: an object that is on screen waits until it is not (or until the
/// next black screen: a door, a battle, a loading).
/// </summary>
public class QuestPresence : MonoBehaviour
{
    public QuestCondition when = new QuestCondition();
    [Tooltip("Optional second condition that must ALSO be met. Empty quest = ignored.")]
    public QuestCondition alsoWhen = new QuestCondition();
    [Tooltip("ON: the targets are HIDDEN while the conditions are met (e.g. Ingrid's usual self while she is at the meeting).")]
    public bool hideWhileMet = false;
    [Tooltip("Optional: a fact the world remembers (WorldMemory key, e.g. set by a QuestFlagTrigger). Empty = ignored.")]
    public string worldFlag = "";
    [Tooltip("ON: the conditions count only once the flag is remembered. OFF: only while it is NOT remembered yet.")]
    public bool flagMustBeSet = true;
    public List<GameObject> targets = new List<GameObject>();
    [Tooltip("Wait until the object is off screen before making it appear / disappear.")]
    public bool notInFrontOfThePlayer = true;

    bool _dirty = true;
    bool _first = true;
    bool _justEnabled;

    // switched back on = its district / the city came back, which always happens behind a black screen: the first
    // check after that is not "in front of the player"
    void OnEnable() { QuestLog.Changed += OnQuestChanged; GameCalendar.DayChanged += OnDay; WorldMemory.Changed += OnMemory; _dirty = true; _justEnabled = true; }
    void OnDisable() { QuestLog.Changed -= OnQuestChanged; GameCalendar.DayChanged -= OnDay; WorldMemory.Changed -= OnMemory; }
    void OnDay(int day) { _dirty = true; }
    void OnMemory() { if (!string.IsNullOrEmpty(worldFlag)) _dirty = true; }
    void OnQuestChanged(QuestData q) { if (q == when.quest || (alsoWhen != null && q == alsoWhen.quest)) _dirty = true; }

    // LateUpdate: after everything that switches objects on this frame (a district coming back, a battle ending)
    void LateUpdate()
    {
        if (!_dirty) return;
        bool met = when.Met() && (alsoWhen == null || alsoWhen.Met())
                   && (string.IsNullOrEmpty(worldFlag) || WorldMemory.Has(worldFlag) == flagMustBeSet);
        bool want = hideWhileMet ? !met : met;
        bool pending = false;
        bool unseen = _first || _justEnabled || SceneFader.IsCovering || LoadingScreen.IsShowing;
        foreach (GameObject go in targets)
        {
            if (go == null || go.activeSelf == want) continue;
            if (!want && go.TryGetComponent(out CutsceneTrigger ct) && ct.testMode) continue;   // a cutscene in test mode stays
            if (!unseen && notInFrontOfThePlayer && OnScreen(go, want)) { pending = true; continue; }
            go.SetActive(want);
        }
        _first = false;
        _justEnabled = false;
        _dirty = pending;      // try again next frame for the ones still on screen
    }

    // is the object (going away: its renderers; coming: its place) in front of the camera, close enough to notice?
    static bool OnScreen(GameObject go, bool appearing)
    {
        Camera cam = Camera.main;
        if (cam == null) return false;
        if (!appearing)
        {
            // the GAME camera only (Renderer.isVisible also counts the Editor's Scene view)
            Plane[] planes = GeometryUtility.CalculateFrustumPlanes(cam);
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
                if (r.enabled && Vector3.Distance(cam.transform.position, r.bounds.center) < 60f && GeometryUtility.TestPlanesAABB(planes, r.bounds)) return true;
            return false;
        }
        Vector3 v = cam.WorldToViewportPoint(go.transform.position + Vector3.up);
        return v.z > 0f && v.z < 60f && v.x > -0.1f && v.x < 1.1f && v.y > -0.1f && v.y < 1.1f;
    }
}
