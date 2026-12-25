using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A clue in the scenery. Up close the investigator sees "[E] EXAMINE"; examining it adds the clue to the notebook
/// (CaseLog) and shows the clue card. While Gunnar's Instinct is held, a marker pulses over it (seen through walls
/// within Instinct Range). Only the investigator (PlayerAvatarSwap.IsInvestigator) can examine clues.
/// </summary>
public class ClueSpot : MonoBehaviour
{
    public ClueData clue;
    [Tooltip("Only while this quest condition is met (empty quest = always).")]
    public QuestCondition when = new QuestCondition();
    [Tooltip("Optional World Memory flag. Empty = ignored.")]
    public string worldFlag = "";
    public bool flagMustBeSet = true;
    [Tooltip("How close the player must be (metres, on the ground).")]
    public float radius = 1.9f;
    [Tooltip("Where the prompt and the marker float (local).")]
    public Vector3 promptOffset = new Vector3(0f, 0.5f, 0f);
    [Tooltip("Optional: Gunnar says this before the clue card (e.g. reading a letter aloud).")]
    public DialogueSequence talk;
    [Tooltip("Instinct marker visible within this distance.")]
    public float instinctRange = 16f;

    static readonly LocalizedText Label = new LocalizedText("EXAMINE", "EXAMINAR");
    static readonly List<ClueSpot> _all = new List<ClueSpot>();
    public static IReadOnlyList<ClueSpot> All => _all;

    Transform _player;
    InstinctMarker _marker;
    bool _busy;

    public Vector3 PromptPoint => transform.TransformPoint(promptOffset);
    public bool Available
    {
        get
        {
            if (clue == null || !when.Met()) return false;
            return string.IsNullOrEmpty(worldFlag) || WorldMemory.Has(worldFlag) == flagMustBeSet;
        }
    }

    void OnEnable() { if (!_all.Contains(this)) _all.Add(this); InvestigationRuntime.Ensure(); }
    void OnDisable() { _all.Remove(this); if (_marker != null) _marker.Set(0f, false); }

    void Update()
    {
        if (!Application.isPlaying) return;
        bool avail = Available && PlayerAvatarSwap.IsInvestigator;
        UpdateMarker(avail);
        if (!avail || _busy) return;
        if (_player == null)
        {
            var pc = FindAnyObjectByType<PlayerController>();
            if (pc == null) return;
            _player = pc.transform;
        }
        if (!Close()) return;
        bool blocked = UIFocus.AnyOpen || SceneFader.IsCovering || (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive);
        if (blocked) return;
        KeyItemPromptUI.Track(PromptPoint, Label);
        if (!UIFocus.Blocked && GameInput.InteractDown) Examine();
    }

    bool Close()
    {
        Vector3 d = _player.position - transform.position;
        if (Mathf.Abs(d.y) > 2.6f) return false;
        d.y = 0f;
        return d.magnitude <= radius;
    }

    void UpdateMarker(bool avail)
    {
        float k = avail ? InvestigationRuntime.InstinctLevel : 0f;
        if (k > 0f && _player != null && Vector3.Distance(_player.position, transform.position) > instinctRange) k = 0f;
        if (k > 0f && _marker == null)
        {
            var prefab = Resources.Load<InstinctMarker>("Investigation/InstinctMarker");
            if (prefab != null) { _marker = Instantiate(prefab, transform); _marker.transform.position = PromptPoint; }
        }
        if (_marker != null) _marker.Set(k, CaseLog.Has(clue));
    }

    /// <summary>Examines the clue (also callable from a UnityEvent).</summary>
    public void Examine()
    {
        if (_busy || clue == null) return;
        _busy = true;
        if (talk != null && talk.firstTimeLines != null && talk.firstTimeLines.Count > 0 && DialogueManager.Instance != null)
            DialogueManager.Instance.StartInteractiveDialogue(new List<DialogueLine>(talk.firstTimeLines), Card);
        else Card();
    }

    void Card()
    {
        bool isNew = CaseLog.Find(clue);
        ClueCardUI.Show(clue, isNew, () => _busy = false);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, radius);
        Gizmos.DrawSphere(PromptPoint, 0.08f);
    }
}
