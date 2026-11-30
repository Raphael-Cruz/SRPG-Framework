using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// BattleMap2 only: once Einer is free, the first player character who carries the staff from the chest (the
/// 'Staff Item') and stands within Einer's movement range (MOV tiles) talks with him: Einer notices the staff, the
/// character gives it to him (the answer depends on who it is), and Einer equips it - his staff model shows
/// (EquippedWeaponVisual) and his healing gets the staff's bonus (SupportSkills).
/// The talk plays through the BattleScenarioDirector (same pause, camera on Einer, UI hidden).
/// </summary>
public class StaffHandover : MonoBehaviour
{
    public UnitData einer;
    [Tooltip("Item name in the database (the one in the battle chest).")]
    public string staffItem = "Staff of Healing";
    [Tooltip("Dialogues of this battle where the speakers appear: their portraits and names are taken from there.")]
    public List<DialogueSequence> portraitSources = new List<DialogueSequence>();

    bool _done;
    Unit _einer;
    BattleScenarioDirector _director;

    static readonly LocalizedText E1 = new LocalizedText("Wait... that staff. Blessed ashwood, a prayer carved into the grip. That's a healer's staff.",
                                                         "Espere... esse cajado. Freixo abençoado, uma prece entalhada no punho. É um cajado de curandeiro.");
    static readonly LocalizedText E2 = new LocalizedText("In my hands it would carry my prayers much further. My healing would be far stronger with it.",
                                                         "Nas minhas mãos ele levaria minhas preces bem mais longe. Minha cura ficaria muito mais forte com ele.");
    static readonly LocalizedText E3 = new LocalizedText("Thank you. I won't let it go to waste.", "Obrigado. Não vou desperdiçá-lo.");

    static readonly Dictionary<string, LocalizedText> Answers = new Dictionary<string, LocalizedText>
    {
        { "Ivar",   new LocalizedText("Then it's yours. Keep us on our feet.", "Então é seu. Mantenha a gente de pé.") },
        { "Gunnar", new LocalizedText("Ha! Better in your hands than mine. I'd only break it on someone's skull.",
                                      "Ha! Melhor nas suas mãos que nas minhas. Eu só ia quebrar isso na cabeça de alguém.") },
        { "Ingrid", new LocalizedText("Take it. I'll stick to my bow.", "Pode ficar. Eu fico com meu arco.") },
        { "Mads",   new LocalizedText("Take it, priest. Make every prayer count.", "Pegue, sacerdote. Faça cada prece valer.") },
    };

    void Update()
    {
        if (_done) return;
        if (_einer == null)
        {
            if (UnitManager.Instance == null) return;
            foreach (Unit u in UnitManager.Instance.Units) if (u != null && u.Data == einer) { _einer = u; break; }
            if (_einer == null) return;
        }
        if (!_einer.IsAlive || _einer.IsCaptive || _einer.CurrentTile == null) return;
        if (_director == null) _director = FindFirstObjectByType<BattleScenarioDirector>();
        if (!Quiet()) return;

        Unit giver = TurnManager.Instance != null ? TurnManager.Instance.CurrentUnit : null;
        if (giver == null || !giver.IsPlayerControlled || !giver.IsAlive || giver.CurrentTile == null || giver.Data == null) return;
        if (PartyInventory.Count(PartyInventory.Key(giver.Data), staffItem) <= 0) return;
        int steps = Mathf.Abs(giver.CurrentTile.X - _einer.CurrentTile.X) + Mathf.Abs(giver.CurrentTile.Y - _einer.CurrentTile.Y);
        if (steps > Mathf.Max(1, _einer.Data.MovementRange)) return;

        _done = true;
        Play(giver);
    }

    // nothing else is on screen or running: the player is choosing what to do next
    bool Quiet()
    {
        if (_director != null && _director.IsPlaying) return false;
        if (ConfirmPopupUI.IsOpen || LootWindowUI.IsOpen || UIFocus.AnyOpen) return false;
        if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive) return false;
        if (InputManager.Instance != null && InputManager.Instance.GameplayBlocked) return false;
        var uac = UnitActionController.Instance;
        return uac != null && (uac.State == UnitActionState.SelectingAction || uac.State == UnitActionState.Selected);
    }

    void Play(Unit giver)
    {
        string who = giver.Data.name;
        var seq = ScriptableObject.CreateInstance<DialogueSequence>();
        seq.name = "Staff Handover (runtime)";
        seq.firstTimeLines = new List<DialogueLine>
        {
            Line("Einer", E1),
            Line("Einer", E2),
            Line(who, Answers.TryGetValue(who, out var a) ? a : Answers["Ivar"]),
            Line("Einer", E3),
        };
        seq.randomRepeatedLines = new List<DialogueLine>();

        var give = new UnityEngine.Events.UnityEvent();
        give.AddListener(() => Give(giver));
        var e = new ScenarioEvent
        {
            eventName = "Staff Handover",
            trigger = ScenarioTriggerType.Manual,
            actions = new List<ScenarioAction>
            {
                new ScenarioAction { type = ScenarioActionType.FocusCamera, cameraTarget = einer },
                new ScenarioAction { type = ScenarioActionType.PlayDialogue, dialogue = seq },
                new ScenarioAction { type = ScenarioActionType.TriggerUnityEvent, unityEvent = give },
            },
        };
        Debug.Log($"[StaffHandover] {giver.name} carries the {staffItem} near Einer: the talk starts.");
        if (_director != null) _director.PlayRuntimeEvent(e);
        else Give(giver);
    }

    // the staff leaves the giver's bag and Einer wears it
    void Give(Unit giver)
    {
        string bag = PartyInventory.Key(giver.Data), hisBag = PartyInventory.Key(einer);
        if (!PartyInventory.Remove(bag, staffItem)) return;
        PartyInventory.ForceAdd(hisBag, staffItem);
        if (!PartyEquipment.Equip(einer, staffItem))
            Debug.LogWarning($"[StaffHandover] Einer could not equip the {staffItem} (is it an equippable Weapon in the item database?)", this);
        foreach (var v in _einer.GetComponentsInChildren<EquippedWeaponVisual>(true)) v.Refresh();
        Debug.Log($"[StaffHandover] Einer now holds the {staffItem}: heal {einer.HealPower:+0;-0} HP, magic reach +{einer.SpellRangeBonus}.");
    }

    DialogueLine Line(string speakerId, LocalizedText text)
    {
        var line = new DialogueLine { speakerID = speakerId, speakerName = speakerId, localizedText = text, text = text.en, displayTime = 3f };
        foreach (DialogueSequence s in portraitSources)
        {
            if (s == null || s.firstTimeLines == null) continue;
            DialogueLine src = s.firstTimeLines.Find(l => l != null && l.speakerID == speakerId);
            if (src == null) continue;
            line.portrait = src.portrait; line.speakerName = src.speakerName; line.localizedSpeakerName = src.localizedSpeakerName; line.isPlayer = src.isPlayer;
            break;
        }
        return line;
    }
}
