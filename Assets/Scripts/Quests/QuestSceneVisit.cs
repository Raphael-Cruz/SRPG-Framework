using UnityEngine;

/// <summary>
/// A quest step that is a trip to a cutscene place: once 'Quest' reaches 'Stage' (e.g. right after Mads said "come
/// with me") and no talk is on screen, the SceneVisit to 'Scene' starts. Back on 'Return Point', 'After Talk' plays
/// (optional) and then 'Objective' is completed.
/// Put it on an object of the city scene that stays on (e.g. QuestWorld).
/// </summary>
public class QuestSceneVisit : MonoBehaviour
{
    public QuestData quest;
    [Tooltip("The stage during which the trip happens (0 = the first stage).")]
    public int stage = 1;
    [Tooltip("Scene loaded for the trip (in the Build Profile), with a VisitCutscene in it.")]
    public string scene = "";
    [Tooltip("Name of the VisitCutscene to play when the scene has several (empty = the first one).")]
    public string cutscene = "";
    [Tooltip("Where the player stands when he is back.")]
    public Transform returnPoint;
    [Tooltip("Optional talk once back (e.g. Mads saying what comes next).")]
    public DialogueSequence afterTalk;
    [Tooltip("Objective completed at the end (it should end the stage).")]
    public string objective = "";
    [Tooltip("Seconds after the stage begins before the trip starts (the screen settles after the talk).")]
    public float delay = 0.6f;

    float _readySince = -1f;
    bool _running;

    void Update()
    {
        if (_running || quest == null || SceneVisit.Busy) return;
        bool ready = QuestLog.StageOf(quest) == stage && !QuestLog.IsDone(quest, objective)
                     && (DialogueManager.Instance == null || !DialogueManager.Instance.IsDialogueActive)
                     && !SceneFader.IsCovering && !LoadingScreen.IsShowing;
        if (!ready) { _readySince = -1f; return; }
        if (_readySince < 0f) _readySince = Time.unscaledTime;
        if (Time.unscaledTime - _readySince < delay) return;
        _running = true;
        SceneVisit.Go(scene, returnPoint, Back, cutscene);
    }

    void Back()
    {
        if (afterTalk != null && afterTalk.firstTimeLines != null && afterTalk.firstTimeLines.Count > 0 && DialogueManager.Instance != null)
            DialogueManager.Instance.StartInteractiveDialogue(afterTalk.firstTimeLines, Finish);
        else Finish();
    }

    void Finish()
    {
        if (!string.IsNullOrEmpty(objective)) QuestLog.Complete(quest, objective);
        _running = false;
    }
}
