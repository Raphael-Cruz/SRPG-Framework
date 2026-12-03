using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// A short talk played on the battle map itself AFTER the victory screen (EXP, items) and before the party goes home -
/// e.g. BattleMap2: the party on one side of the campfire, the freed hostage on the other.
///
/// Put it on an object of the battle scene (one per battle) and set it up:
///   - Camera Point: where the camera stands (position + rotation; the blue arrow looks at the scene);
///   - Party Spots: where the party members stand, the main character on the first one (they face the Guest);
///   - Guest / Guest Spot: the other side of the talk (e.g. Einer), facing the party;
///   - Dialogue: the parts of the talk in order. A part can ask for a World Memory flag to be set (or NOT set), e.g. a
///     line only if the enemy leader fled. Lines of a party member who DIED in the battle are left out.
/// It starts under the victory screen's black LOADING screen (the battle UI, grid and cursors are put away), fades in,
/// plays the talk and goes back to black; then the battle ends as usual (BattleManager).
/// A party member knocked out in the battle stands there anyway (a script-less copy of the model, VictoryPoses).
/// </summary>
public class PostVictoryScene : MonoBehaviour
{
    [System.Serializable]
    public class Part
    {
        public DialogueSequence dialogue;
        [Tooltip("Played only if this World Memory flag is set (empty = always).")]
        public string onlyIfFlag = "";
        [Tooltip("Played only if this World Memory flag is NOT set (empty = always).")]
        public string onlyIfNotFlag = "";
    }

    [Header("Camera")]
    public Transform cameraPoint;
    [Range(15f, 70f)] public float fieldOfView = 38f;

    [Header("Who stands where")]
    [Tooltip("The party, the main character on the first spot; more members than spots = the rest are left out.")]
    public List<Transform> partySpots = new List<Transform>();
    [Tooltip("The other side of the talk (e.g. the freed hostage). Empty = only the party.")]
    public UnitData guest;
    public Transform guestSpot;

    [Header("The talk")]
    public List<Part> dialogue = new List<Part>();

    [Header("If the guest was a hostage never freed")]
    [Tooltip("The guest's hostage rescue: if he was never freed he is gone after the battle (only the ropes stay), " +
             "the Stand-In takes his spot and the talk is 'Dialogue If Gone'. Empty = the guest is always there.")]
    public HostageRescue guestHostage;
    [Tooltip("The party member who stands on the Guest Spot instead (e.g. Mads).")]
    public UnitData standInIfGone;
    public List<Part> dialogueIfGone = new List<Part>();

    [Header("Look")]
    [Tooltip("Everything held in the hands (weapons, shields) is put away for the talk.")]
    public bool hideWeapons = true;
    [Tooltip("Optional music while it plays (empty = silence, the battle music already stopped).")]
    public AudioClip music;
    [Range(0f, 1f)] public float musicVolume = 0.6f;
    [Tooltip("Animator state played on everyone (a calm idle, not the battle stance); missing = their 'Idle'.")]
    public string idleState = "Calm Idle";

    public static PostVictoryScene Find() => FindFirstObjectByType<PostVictoryScene>();

    readonly List<GameObject> _spawned = new List<GameObject>();

    /// <summary>Plays the scene (started under a black screen, ends under a black screen).</summary>
    bool GuestGone => guestHostage != null && !guestHostage.Freed;

    public IEnumerator Play()
    {
        var lines = Lines(GuestGone ? dialogueIfGone : dialogue);
        if (lines.Count == 0 || cameraPoint == null) yield break;

        if (InputManager.Instance != null) InputManager.Instance.GameplayBlocked = true;
        HideBattleUI();
        Camera cam = MakeCamera();
        Stage();

        yield return new WaitForSecondsRealtime(0.4f);              // the animators settle in their idle
        if (music != null && MusicManager.Get() != null) MusicManager.Get().Play(music, musicVolume, 1.5f, 0f, true);
        LoadingScreen.Hide();
        for (float t = 0f; t < 3f && LoadingScreen.IsShowing; t += Time.unscaledDeltaTime) yield return null;
        yield return new WaitForSeconds(0.8f);

        bool finished = false;
        if (DialogueManager.Instance != null) DialogueManager.Instance.StartInteractiveDialogue(lines, () => finished = true);
        else finished = true;
        while (!finished) yield return null;

        yield return new WaitForSeconds(0.6f);
        if (MusicManager.Get() != null) MusicManager.Get().Stop(0.8f);
        yield return LoadingScreen.ShowRoutine();
        if (cam != null) Destroy(cam.gameObject);
        foreach (GameObject g in _spawned) if (g != null) Destroy(g);
    }

    // ------------------------------------------------------------------ the talk

    List<DialogueLine> Lines(List<Part> parts)
    {
        var list = new List<DialogueLine>();
        foreach (Part p in parts)
        {
            if (p == null || p.dialogue == null || p.dialogue.firstTimeLines == null) continue;
            if (!string.IsNullOrEmpty(p.onlyIfFlag) && !WorldMemory.Has(p.onlyIfFlag)) continue;
            if (!string.IsNullOrEmpty(p.onlyIfNotFlag) && WorldMemory.Has(p.onlyIfNotFlag)) continue;
            foreach (DialogueLine l in p.dialogue.firstTimeLines)
                if (l != null && !Died(l.speakerID)) list.Add(l);
        }
        return list;
    }

    static bool Died(string speakerId)
    {
        foreach (BattleStats.Entry e in BattleStats.All)
            if (e != null && e.data != null && e.died && e.data.name == speakerId) return true;
        return false;
    }

    // ------------------------------------------------------------------ the people

    void Stage()
    {
        // who is there: the party that started the battle (the main character first), minus the dead
        var party = new List<UnitData>(BattleStats.Party);
        party.Sort((a, b) => (b != null && b.IsMainCharacter).CompareTo(a != null && a.IsMainCharacter));
        Vector3 guestPos = guestSpot != null ? guestSpot.position : transform.position;

        bool gone = GuestGone;
        UnitData onGuestSpot = gone ? standInIfGone : guest;
        if (gone && guestHostage.hostage != null)
            foreach (HostageBinding b in FindObjectsByType<HostageBinding>(FindObjectsSortMode.None)) if (b.hostage == guestHostage.hostage) b.Vanish();

        var placed = new List<Vector3>();
        int spot = 0;
        foreach (UnitData d in party)
        {
            if (d == null || d == guest || d == onGuestSpot || spot >= partySpots.Count || partySpots[spot] == null) continue;
            BattleStats.Entry e = BattleStats.For(d);
            if (e != null && e.died) continue;
            Vector3 p = Ground(partySpots[spot].position);
            Place(d, e != null ? e.unit : null, p, guestPos);
            placed.Add(p);
            spot++;
        }

        if (onGuestSpot != null && guestSpot != null)
        {
            Vector3 centre = guestPos + Vector3.forward;
            if (placed.Count > 0) { centre = Vector3.zero; foreach (Vector3 p in placed) centre += p; centre /= placed.Count; }
            Unit g = null;
            if (UnitManager.Instance != null)
                foreach (Unit u in UnitManager.Instance.Units) if (u != null && u.Data == onGuestSpot && u.IsAlive) { g = u; break; }
            BattleStats.Entry ge = BattleStats.For(onGuestSpot);
            if (g == null && ge != null && ge.died) { }                 // (the stand-in died: the spot stays empty)
            else Place(onGuestSpot, g, Ground(guestPos), centre);
        }
    }

    void Place(UnitData d, Unit u, Vector3 pos, Vector3 lookAt)
    {
        Vector3 dir = lookAt - pos; dir.y = 0f;
        Quaternion rot = dir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(dir.normalized) : Quaternion.identity;
        GameObject body;
        if (u != null && u.IsAlive)
        {
            body = u.gameObject;
            // the victory scene hid everyone outside its shot (e.g. a hostage freed this battle, still an Ally then)
            foreach (Renderer r in body.GetComponentsInChildren<Renderer>(true))
                if (r is SkinnedMeshRenderer || r is MeshRenderer) r.enabled = true;
        }
        else
        {
            body = VictoryPoses.SpawnModel(d, pos, rot);                // knocked out in the battle: stands here anyway
            if (body == null) return;
            _spawned.Add(body);
        }
        body.transform.SetPositionAndRotation(pos, rot);
        foreach (Animator a in body.GetComponentsInChildren<Animator>())
        {
            foreach (AnimatorControllerParameter p in a.parameters)
                if (p.type == AnimatorControllerParameterType.Bool) a.SetBool(p.name, false);   // no walking, no active-turn stance
            int calm = Animator.StringToHash(idleState), idle = Animator.StringToHash("Idle");
            if (!string.IsNullOrEmpty(idleState) && a.HasState(0, calm)) a.Play(calm, 0, Random.value);
            else if (a.HasState(0, idle)) a.Play(idle, 0, Random.value);
        }
        if (hideWeapons) HideHeld(body);
    }

    // whatever hangs from the hand bones (sword, shield, bow and arrow, axe, staff) stops being drawn
    public static void HideHeld(GameObject body)
    {
        foreach (Animator a in body.GetComponentsInChildren<Animator>())
        {
            if (!a.isHuman) continue;
            foreach (HumanBodyBones hand in new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand })
            {
                Transform h = a.GetBoneTransform(hand);
                if (h == null) continue;
                foreach (Renderer r in h.GetComponentsInChildren<Renderer>(true))
                    if (!(r is SkinnedMeshRenderer)) r.enabled = false;
            }
        }
    }

    static Vector3 Ground(Vector3 p) => DeathAftermath.GroundY(p, out float y) ? new Vector3(p.x, y, p.z) : p;

    // ------------------------------------------------------------------ camera and UI

    Camera MakeCamera()
    {
        Camera main = Camera.main;
        var go = new GameObject("Post-Victory Camera");
        Camera cam = go.AddComponent<Camera>();
        if (main != null)
        {
            cam.CopyFrom(main);
            var from = main.GetUniversalAdditionalCameraData();
            var to = cam.GetUniversalAdditionalCameraData();
            if (from != null && to != null) { to.renderPostProcessing = from.renderPostProcessing; to.antialiasing = from.antialiasing; }
            main.enabled = false;
        }
        cam.targetTexture = null;
        cam.fieldOfView = fieldOfView;
        cam.depth = 50f;
        go.transform.SetPositionAndRotation(cameraPoint.position, cameraPoint.rotation);
        return cam;
    }

    void HideBattleUI()
    {
        GridTile.HighlightsSuppressed = true;
        if (ArrowController.Instance != null) ArrowController.Instance.gameObject.SetActive(false);
        var marker = FindFirstObjectByType<TileMarkerController>(FindObjectsInactive.Include); if (marker != null) marker.gameObject.SetActive(false);
        var path = FindFirstObjectByType<PathRenderer>(FindObjectsInactive.Include); if (path != null) path.gameObject.SetActive(false);
        MiniHPBarsUI.HideNow();

        // every canvas of the battle goes, except the dialogue boxes (if they share a canvas, its other parts go)
        var keep = new List<Transform>();
        if (DialogueManager.Instance != null) foreach (GameObject b in DialogueManager.Instance.BoxRoots) if (b != null) keep.Add(b.transform);
        foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (c == null || !c.isRootCanvas || c.gameObject.scene != gameObject.scene) continue;
            bool holdsBox = false;
            foreach (Transform k in keep) if (k.IsChildOf(c.transform)) { holdsBox = true; break; }
            if (!holdsBox) { c.enabled = false; continue; }
            c.enabled = true;                         // (the victory screen switched every canvas off, the boxes' one too)
            foreach (Transform child in c.transform)
            {
                bool needed = false;
                foreach (Transform k in keep) if (k == child || k.IsChildOf(child)) { needed = true; break; }
                if (!needed) child.gameObject.SetActive(false);
            }
        }
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.8f);
        foreach (Transform s in partySpots) if (s != null) Gizmos.DrawWireSphere(s.position + Vector3.up * 0.9f, 0.35f);
        Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.8f);
        if (guestSpot != null) Gizmos.DrawWireSphere(guestSpot.position + Vector3.up * 0.9f, 0.35f);
        if (cameraPoint != null) { Gizmos.color = Color.cyan; Gizmos.DrawLine(cameraPoint.position, cameraPoint.position + cameraPoint.forward * 3f); }
    }
}
