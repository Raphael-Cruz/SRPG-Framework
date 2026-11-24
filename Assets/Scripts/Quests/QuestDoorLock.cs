using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Keeps a SceneDoor closed until a quest gets somewhere (e.g. the door to the Industrial District opens once
/// Mads has gone to the crime scene). While it is closed, the door's SceneDoor is off and trying the door plays a
/// talk instead: the QuestDialogue on this object (its entry for the current stage), or Locked Dialogue.
/// </summary>
[RequireComponent(typeof(SceneDoor))]
public class QuestDoorLock : MonoBehaviour
{
    [Tooltip("The door works while this is met (e.g. A Day of Rest, stages 2..999). No quest = always open.")]
    public QuestCondition openWhen = new QuestCondition();
    [Tooltip("Said when the player tries the closed door, if no QuestDialogue entry on this object fits.")]
    public DialogueSequence lockedDialogue;

    SceneDoor _door;
    QuestDialogue _questDialogue;
    bool _inside;
    float _cooldown;

    public bool IsOpen => openWhen.quest == null || openWhen.Met();

    void Awake()
    {
        _door = GetComponent<SceneDoor>();
        _questDialogue = GetComponent<QuestDialogue>();
        Apply();
    }

    void OnEnable() { QuestLog.Changed += OnQuestChanged; Apply(); }
    void OnDisable() { QuestLog.Changed -= OnQuestChanged; }
    void OnQuestChanged(QuestData q) { Apply(); }
    void Apply() { if (_door != null) _door.enabled = IsOpen; }

    void OnTriggerEnter(Collider other) { if (other.GetComponentInParent<PlayerController>() != null && other.CompareTag("Player")) _inside = true; }
    void OnTriggerExit(Collider other) { if (other.GetComponentInParent<PlayerController>() != null && other.CompareTag("Player")) _inside = false; }

    void Update()
    {
        if (_cooldown > 0f) _cooldown -= Time.deltaTime;
        if (_door != null && _door.enabled != IsOpen) Apply();
        if (IsOpen || !_inside || _cooldown > 0f) return;
        if (DialogueManager.Instance == null || DialogueManager.Instance.IsDialogueActive) return;
        if (UIFocus.Blocked || !GameInput.InteractDown) return;
        Talk();
    }

    void Talk()
    {
        QuestDialogue.Entry entry = _questDialogue != null ? _questDialogue.Current() : null;
        List<DialogueLine> lines = entry != null ? _questDialogue.LinesOf(entry) : LinesOf(lockedDialogue);
        if (lines == null || lines.Count == 0) return;
        DialogueManager.Instance.StartInteractiveDialogue(lines, () =>
        {
            _cooldown = 1f;
            if (entry != null) _questDialogue.Finished(entry);
        });
    }

    static List<DialogueLine> LinesOf(DialogueSequence d)
    {
        var lines = new List<DialogueLine>();
        if (d == null) return lines;
        if (d.randomRepeatedLines != null && d.randomRepeatedLines.Count > 0) lines.Add(d.randomRepeatedLines[Random.Range(0, d.randomRepeatedLines.Count)]);
        else if (d.firstTimeLines != null) lines.AddRange(d.firstTimeLines);
        return lines;
    }
}
