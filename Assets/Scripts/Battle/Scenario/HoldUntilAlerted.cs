using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A group of enemies that stays in place (their AI turns pass without moving or attacking) until the group is
/// ALERTED - then they all act normally for the rest of the battle. Alerted by any of:
///   - an enemy unit dies (any enemy, not only one of the group);
///   - the hostage is freed (HostageRescue in the scene);
///   - a player character comes within 'Alert Distance' tiles (grid steps) of any unit of the group.
/// Put it on any object of the battle scene and drag the group's SpawnPoints into 'Spawn Points'.
/// </summary>
public class HoldUntilAlerted : MonoBehaviour
{
    [Tooltip("The spawn points of the units that wait.")]
    public List<SpawnPoint> spawnPoints = new List<SpawnPoint>();
    [Tooltip("A player character this close (grid steps) to any unit of the group alerts it.")]
    [Min(1)] public int alertDistance = 10;
    public bool alertOnEnemyDeath = true;
    public bool alertOnHostageFreed = true;
    [Tooltip("Manual event of the BattleScenarioDirector played the moment the group is alerted (e.g. the leader's " +
             "taunt). Empty = none.")]
    public string alertEvent = "Leader - Alerted";

    static readonly HashSet<Unit> Held = new HashSet<Unit>();
    readonly List<Unit> _mine = new List<Unit>();
    bool _alerted, _hooked;
    HostageRescue _hostage;

    /// <summary>Does this unit still wait in place?</summary>
    public static bool IsHeld(Unit u) => u != null && Held.Contains(u);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Held.Clear(); }

    void OnDestroy()
    {
        foreach (Unit u in _mine) Held.Remove(u);
        if (_hooked && UnitManager.Instance != null) UnitManager.Instance.OnUnitDied -= OnDied;
    }

    void Update()
    {
        if (_alerted) return;

        // the units appear when the spawner runs: pick them up once
        if (_mine.Count == 0)
        {
            foreach (SpawnPoint p in spawnPoints)
                if (p != null && p.SpawnedUnit != null) { _mine.Add(p.SpawnedUnit); Held.Add(p.SpawnedUnit); }
            if (_mine.Count == 0) return;
            if (UnitManager.Instance != null) { UnitManager.Instance.OnUnitDied += OnDied; _hooked = true; }
            _hostage = FindFirstObjectByType<HostageRescue>();
            Debug.Log($"[HoldUntilAlerted] {_mine.Count} unit(s) wait in place until alerted.", this);
        }

        if (alertOnHostageFreed && _hostage != null && _hostage.Freed) { Alert("the hostage was freed"); return; }

        if (UnitManager.Instance == null) return;
        foreach (Unit p in UnitManager.Instance.Units)
        {
            if (p == null || !p.IsPlayerControlled || !p.IsAlive || p.CurrentTile == null) continue;
            foreach (Unit m in _mine)
            {
                if (m == null || !m.IsAlive || m.CurrentTile == null) continue;
                int steps = Mathf.Abs(p.CurrentTile.X - m.CurrentTile.X) + Mathf.Abs(p.CurrentTile.Y - m.CurrentTile.Y);
                if (steps <= alertDistance) { Alert(p.name + " came within " + steps + " tiles of " + m.name); return; }
            }
        }
    }

    void OnDied(Unit u)
    {
        if (_alerted || !alertOnEnemyDeath || u == null || u.Team != UnitTeam.Enemy) return;
        // the alert's talk waits for the blow, the death and the killer's line - the turn waits meanwhile
        _alerted = true;
        foreach (Unit m in _mine) Held.Remove(m);
        Debug.Log($"[HoldUntilAlerted] Group alerted: {u.name} died.", this);
        if (!string.IsNullOrEmpty(alertEvent)) StartCoroutine(AlertEventAfterDeath());
    }

    System.Collections.IEnumerator AlertEventAfterDeath()
    {
        TurnManager tm = TurnManager.Instance;
        if (tm != null) tm.HoldForDeath();
        try
        {
            float t = 0f;
            while (t < 10f && CombatPresentationController.Instance != null &&
                   (CombatPresentationController.Instance.IsShowingAttack || CombatPresentationController.Instance.IsInCombatView))
            { t += Time.deltaTime; yield return null; }
            // the death animation (the dying unit holds the turn too: ours is counted, so wait for 1 left)
            yield return new WaitForSeconds(0.3f);
            t = 0f;
            while (t < 10f && tm != null && tm.DeathHolds > 1) { t += Time.deltaTime; yield return null; }
            // the killer's line (BattleVoices says it ~0.6 s after the blow)
            yield return new WaitForSeconds(0.7f);
            t = 0f;
            while (t < 8f && BattleVoices.IsSpeaking) { t += Time.deltaTime; yield return null; }
            yield return new WaitForSeconds(0.35f);
            BattleScenarioDirector.WithEvent(alertEvent)?.TriggerEvent(alertEvent);   // pauses the turn itself
        }
        finally
        {
            if (tm != null) tm.ReleaseDeath();
        }
    }

    /// <summary>The group starts acting (also callable from a UnitEvent / director event).</summary>
    public void Alert(string why = "")
    {
        if (_alerted) return;
        _alerted = true;
        foreach (Unit u in _mine) Held.Remove(u);
        Debug.Log($"[HoldUntilAlerted] Group alerted: {why}.", this);
        if (!string.IsNullOrEmpty(alertEvent)) BattleScenarioDirector.WithEvent(alertEvent)?.TriggerEvent(alertEvent);
    }
}
