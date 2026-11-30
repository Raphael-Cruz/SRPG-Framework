using System.Collections;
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

    Unit _unit;
    bool _freed, _subscribed;

    public bool Freed => _freed;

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
        if (dir != null) dir.TriggerEvent(freedEvent);
    }

    void OnVictory()
    {
        if (!_freed && !string.IsNullOrEmpty(notFreedFlag)) WorldMemory.Set(notFreedFlag);
    }
}
