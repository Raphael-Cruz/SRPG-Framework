using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// The talk played in a place visited by SceneVisit (e.g. the mayor's office). Set up in its scene:
///   - Camera Point (position + rotation) and field of view;
///   - Actors: party members brought in for the scene (a script-less copy of their model, in a calm idle, weapons
///     put away) on their spots, facing their Look At;
///   - Dialogue: the parts in order; a part can ask for a World Memory flag (e.g. the bandit leader fled).
/// People who live there (the mayor) are ordinary objects of the scene.
/// Starts and ends on a black screen (SceneVisit's fade).
/// </summary>
public class VisitCutscene : MonoBehaviour
{
    [System.Serializable]
    public class Actor
    {
        public UnitData who;
        public Transform spot;
        [Tooltip("Optional: what the actor faces (empty = the spot's own direction).")]
        public Transform lookAt;
    }

    public Transform cameraPoint;
    [Range(15f, 80f)] public float fieldOfView = 45f;
    public List<Actor> actors = new List<Actor>();
    public List<PostVictoryScene.Part> dialogue = new List<PostVictoryScene.Part>();
    [Tooltip("Animator state the actors play (missing = their 'Idle').")]
    public string idleState = "Calm Idle";
    [Tooltip("Optional music while it plays.")]
    public AudioClip music;
    [Range(0f, 1f)] public float musicVolume = 0.5f;

    readonly List<GameObject> _spawned = new List<GameObject>();

    public IEnumerator Play()
    {
        foreach (Actor a in actors) Spawn(a);
        Camera cam = MakeCamera();
        yield return new WaitForSecondsRealtime(0.4f);

        AudioClip before = null; float beforeTime = 0f, beforeLevel = 1f;
        MusicManager mm = MusicManager.Get();
        if (music != null && mm != null) { before = mm.CurrentClip; beforeTime = mm.CurrentTime; beforeLevel = mm.CurrentLevel; mm.Play(music, musicVolume, 1.2f, 0f, true); }

        yield return SceneFader.Fade(0f, 1f, Color.clear);
        yield return new WaitForSeconds(0.5f);

        var lines = new List<DialogueLine>();
        foreach (PostVictoryScene.Part p in dialogue)
        {
            if (p == null || p.dialogue == null || p.dialogue.firstTimeLines == null) continue;
            if (!string.IsNullOrEmpty(p.onlyIfFlag) && !WorldMemory.Has(p.onlyIfFlag)) continue;
            if (!string.IsNullOrEmpty(p.onlyIfNotFlag) && WorldMemory.Has(p.onlyIfNotFlag)) continue;
            foreach (DialogueLine l in p.dialogue.firstTimeLines) if (l != null) lines.Add(l);
        }
        if (lines.Count > 0 && DialogueManager.Instance != null)
        {
            bool done = false;
            DialogueManager.Instance.StartInteractiveDialogue(lines, () => done = true);
            while (!done) yield return null;
        }

        yield return new WaitForSeconds(0.5f);
        yield return SceneFader.Fade(1f, 0.9f, Color.black);
        if (music != null && mm != null) { if (before != null) mm.Play(before, beforeLevel, 1f, beforeTime, true); else mm.Stop(0.5f); }
        if (cam != null) Destroy(cam.gameObject);
        if (_main != null) _main.enabled = true;
        foreach (GameObject g in _spawned) if (g != null) Destroy(g);
        _spawned.Clear();
    }

    void Spawn(Actor a)
    {
        if (a == null || a.who == null || a.spot == null) return;
        Vector3 pos = a.spot.position;
        Quaternion rot = a.spot.rotation;
        if (a.lookAt != null) { Vector3 d = a.lookAt.position - pos; d.y = 0f; if (d.sqrMagnitude > 0.001f) rot = Quaternion.LookRotation(d.normalized); }
        GameObject body = VictoryPoses.SpawnModel(a.who, pos, rot);
        if (body == null) return;
        body.transform.SetPositionAndRotation(pos, rot);
        _spawned.Add(body);
        foreach (Animator an in body.GetComponentsInChildren<Animator>())
        {
            int calm = Animator.StringToHash(idleState), idle = Animator.StringToHash("Idle");
            if (!string.IsNullOrEmpty(idleState) && an.HasState(0, calm)) an.Play(calm, 0, Random.value);
            else if (an.HasState(0, idle)) an.Play(idle, 0, Random.value);
        }
        PostVictoryScene.HideHeld(body);
    }

    Camera _main;

    Camera MakeCamera()
    {
        if (cameraPoint == null) return null;
        _main = Camera.main;
        var go = new GameObject("Visit Camera");
        go.transform.SetParent(transform, false);
        Camera cam = go.AddComponent<Camera>();
        if (_main != null)
        {
            cam.CopyFrom(_main);
            var from = _main.GetUniversalAdditionalCameraData(); var to = cam.GetUniversalAdditionalCameraData();
            if (from != null && to != null) { to.renderPostProcessing = from.renderPostProcessing; to.antialiasing = from.antialiasing; }
            _main.enabled = false;
        }
        cam.targetTexture = null;
        cam.cullingMask = ~0;
        cam.fieldOfView = fieldOfView;
        cam.nearClipPlane = 0.05f;
        cam.depth = 50f;
        go.transform.SetPositionAndRotation(cameraPoint.position, cameraPoint.rotation);
        return cam;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.8f);
        foreach (Actor a in actors) if (a != null && a.spot != null) Gizmos.DrawWireSphere(a.spot.position + Vector3.up * 0.9f, 0.3f);
        if (cameraPoint != null) { Gizmos.color = Color.cyan; Gizmos.DrawLine(cameraPoint.position, cameraPoint.position + cameraPoint.forward * 3f); }
    }
}
