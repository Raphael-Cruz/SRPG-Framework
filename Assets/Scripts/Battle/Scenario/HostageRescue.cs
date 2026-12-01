using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A hostage on the battlefield (its SpawnPoint has 'Captive' on). When a player unit ends a move next to it, it is
/// freed: it joins the battle on the 'Join As' side (it plays from the next round on), the director's Manual event
/// 'Freed Event' plays (camera + dialogue), and the World Memory flag is set (saved with the game).
/// If the hostage is never freed, the 'Not Freed Flag' is set when the battle is won.
/// </summary>
public class HostageRescue : MonoBehaviour
{
    [Tooltip("The hostage (its UnitData, the same as on its SpawnPoint).")]
    public UnitData hostage;
    [Tooltip("The side it fights on once freed.")]
    public UnitTeam joinAs = UnitTeam.Ally;
    [Tooltip("Manual event of the BattleScenarioDirector played when it is freed (e.g. focus camera + dialogue).")]
    public string freedEvent = "Hostage Freed";
    [Tooltip("World Memory flag set when it is freed (empty = none).")]
    public string freedFlag = "";
    [Tooltip("World Memory flag set when the battle is won without freeing it (empty = none).")]
    public string notFreedFlag = "";
    [Tooltip("How close (in tiles, grid steps) a player unit must stop to free it.")]
    [Min(1)] public int reach = 1;
    [Tooltip("ON = once freed its SP skills cost nothing for the rest of this battle (a guest healer: no SP to manage).")]
    public bool freeSP = true;

    [Header("Who answers in the freed talk")]
    [Tooltip("Lines of the Freed Event's dialogue said by this speaker ID are said by whoever freed the hostage " +
             "(their name and portrait). Empty = the dialogue is played as written.")]
    public string rescuerSpeakerId = "Ivar";
    [Tooltip("Dialogues of this battle where the party speaks: the rescuer's name and portrait are taken from there.")]
    public List<DialogueSequence> portraitSources = new List<DialogueSequence>();

    Unit _unit;
    bool _freed, _subscribed;

    public bool Freed => _freed;

    /// <summary>This character is a hostage of the battle that was never freed (he does not join after the victory).</summary>
    public static bool IsUnfreedHostage(UnitData d)
    {
        if (d == null) return false;
        foreach (HostageRescue h in FindObjectsByType<HostageRescue>(FindObjectsSortMode.None))
            if (h.hostage == d && !h.Freed) return true;
        return false;
    }

    void Start() { StartCoroutine(Hook()); }

    IEnumerator Hook()
    {
        while (UnitManager.Instance == null || BattleManager.Instance == null) yield return null;
        UnitManager.Instance.OnUnitMoved += OnMoved;
        BattleManager.Instance.OnVictory += OnVictory;
        _subscribed = true;
    }

    void OnDestroy()
    {
        if (!_subscribed) return;
        if (UnitManager.Instance != null) UnitManager.Instance.OnUnitMoved -= OnMoved;
        if (BattleManager.Instance != null) BattleManager.Instance.OnVictory -= OnVictory;
    }

    Unit Hostage()
    {
        if (_unit != null) return _unit;
        if (UnitManager.Instance == null) return null;
        foreach (Unit u in UnitManager.Instance.Units) if (u != null && u.Data == hostage) return _unit = u;
        return null;
    }

    void OnMoved(Unit mover)
    {
        if (_freed || mover == null || !mover.IsPlayerControlled || !mover.IsAlive) return;
        Unit h = Hostage();
        if (h == null || !h.IsCaptive || h.CurrentTile == null || mover.CurrentTile == null) return;
        int d = Mathf.Abs(h.CurrentTile.X - mover.CurrentTile.X) + Mathf.Abs(h.CurrentTile.Y - mover.CurrentTile.Y);
        if (d > reach) return;

        _freed = true;
        h.Free(joinAs);
        if (freeSP) h.FreeSP = true;
        if (!string.IsNullOrEmpty(freedFlag)) WorldMemory.Set(freedFlag);
        Debug.Log($"[HostageRescue] {h.name} freed by {mover.name}: joins as {joinAs}.");
        var dir = BattleScenarioDirector.WithEvent(freedEvent);
        if (dir == null) return;
        ScenarioEvent e = dir.FindManual(freedEvent);
        if (e == null || e.executed || string.IsNullOrEmpty(rescuerSpeakerId) || mover.Data == null || mover.Data.name == rescuerSpeakerId)
        { dir.TriggerEvent(freedEvent); return; }
        e.executed = true;                                   // the written one is replaced by the rescuer's version
        dir.PlayRuntimeEvent(WithRescuer(e, mover.Data));
    }

    // a copy of the event whose rescuer lines are said by the unit that freed the hostage
    ScenarioEvent WithRescuer(ScenarioEvent src, UnitData rescuer)
    {
        var copy = new ScenarioEvent { eventName = src.eventName, trigger = ScenarioTriggerType.Manual, actions = new List<ScenarioAction>() };
        foreach (ScenarioAction a in src.actions)
        {
            if (a == null || a.dialogue == null) { copy.actions.Add(a); continue; }
            ScenarioAction b = Clone(a);
            DialogueSequence seq = Instantiate(a.dialogue);
            seq.name = a.dialogue.name + " (" + rescuer.name + ")";
            seq.firstTimeLines = Swap(a.dialogue.firstTimeLines, rescuer);
            seq.randomRepeatedLines = Swap(a.dialogue.randomRepeatedLines, rescuer);
            b.dialogue = seq;
            copy.actions.Add(b);
        }
        return copy;
    }

    // a shallow copy (same sprites, clips and texts)
    static T Clone<T>(T o) where T : class =>
        (T)typeof(object).GetMethod("MemberwiseClone", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(o, null);

    List<DialogueLine> Swap(List<DialogueLine> lines, UnitData rescuer)
    {
        var list = new List<DialogueLine>();
        if (lines == null) return list;
        string id = rescuer.name;
        DialogueLine look = null;
        foreach (DialogueSequence s in portraitSources)
        {
            if (s == null || s.firstTimeLines == null) continue;
            look = s.firstTimeLines.Find(l => l != null && l.speakerID == id);
            if (look != null) break;
        }
        foreach (DialogueLine l in lines)
        {
            if (l == null || l.speakerID != rescuerSpeakerId) { list.Add(l); continue; }
            DialogueLine n = Clone(l);
            n.speakerID = id;
            n.speakerName = look != null ? look.speakerName : id;
            n.localizedSpeakerName = look != null ? look.localizedSpeakerName : n.localizedSpeakerName;
            n.portrait = look != null ? look.portrait : rescuer.Portrait;
            n.isPlayer = look != null ? look.isPlayer : false;
            list.Add(n);
        }
        return list;
    }

    void OnVictory()
    {
        if (!_freed && !string.IsNullOrEmpty(notFreedFlag)) WorldMemory.Set(notFreedFlag);
    }
}
