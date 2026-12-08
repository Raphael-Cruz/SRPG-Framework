using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// A place in the War Room the player walks up to and uses with the action button (the planning table...).
/// Setup: a trigger collider sized to where the player can use it, an InteractPrompt (the "[E] PLAN" label) and
/// what it does: Open Planning Board (the quest codex with DEPLOY), Open Diary (save / load), Open Chest (the party's storage), or Custom (the On Use event).
/// </summary>
[RequireComponent(typeof(Collider))]
public class WarRoomSpot : MonoBehaviour
{
    public enum SpotAction { OpenPlanningBoard, OpenDiary, Custom, OpenChest }

    public SpotAction action = SpotAction.OpenPlanningBoard;
    [Tooltip("The floating label of this spot.")]
    public InteractPrompt prompt;
    [Tooltip("Custom: what happens when it is used.")]
    public UnityEvent onUse = new UnityEvent();

    bool _inside;

    void Reset() { GetComponent<Collider>().isTrigger = true; }

    void OnTriggerEnter(Collider other) { if (IsPlayer(other)) _inside = true; }
    void OnTriggerExit(Collider other) { if (IsPlayer(other)) _inside = false; }
    static bool IsPlayer(Collider c) => c.GetComponentInParent<PlayerController>() != null;

    static bool Talking => DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive;

    void OnDisable() { _inside = false; }

    void Update()
    {
        bool busy = UIFocus.AnyOpen || Talking || SceneFader.IsCovering;
        if (prompt != null) { prompt.SetHidden(busy); prompt.SetActive(_inside && !busy); }
        if (!_inside || busy || UIFocus.Blocked || !InteractPrompt.PressedFor(prompt)) return;
        Use();
    }

    /// <summary>Does the spot's action (also callable from a button / another script).</summary>
    public void Use()
    {
        UiSounds.Confirm();
        if (action == SpotAction.OpenPlanningBoard) QuestCodexUI.Open(null, true);   // "PLANNING", with DEPLOY
        else if (action == SpotAction.OpenDiary) SaveDiaryUI.Open(true);              // save and load
        else if (action == SpotAction.OpenChest) StorageChestUI.Open();                // the party's chest
        else onUse.Invoke();
    }
}
