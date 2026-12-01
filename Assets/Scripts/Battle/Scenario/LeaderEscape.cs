using System.Collections;
using UnityEngine;

/// <summary>
/// An enemy leader who runs away when he is the last one standing: once every other enemy has fallen, a hidden
/// count of rounds starts; if he is still alive when 'Rounds To Flee' new rounds have started, the director's Manual
/// event 'Flee Event' plays (his escape dialogue), he leaves the field alive (no kill, no EXP, no bonus) and the
/// World Memory flag is set (saved with the game, for later in the story). With no enemy left, the battle is won.
/// </summary>
public class LeaderEscape : MonoBehaviour
{
    [Tooltip("The leader (his UnitData).")]
    public UnitData leader;
    [Tooltip("New rounds that may start with him alone before he runs (2 = the rest of this round and the next one).")]
    [Min(1)] public int roundsToFlee = 2;
    [Tooltip("Manual event of the BattleScenarioDirector played as he runs (his escape dialogue).")]
    public string fleeEvent = "Leader Flees";
    [Tooltip("World Memory flag set when he escapes.")]
    public string fledFlag = "";
    [Tooltip("World Memory flag set when he is killed (empty = none).")]
    public string killedFlag = "";

    int _aloneSinceRound = -1;
    bool _fled, _subscribed;

    void Start() { StartCoroutine(Hook()); }

    IEnumerator Hook()
    {
        while (TurnManager.Instance == null) yield return null;
        TurnManager.Instance.OnRoundStarted += OnRoundStarted;
        while (UnitManager.Instance == null) yield return null;
        UnitManager.Instance.OnUnitDied += OnDied;
        _subscribed = true;
    }

    void OnDied(Unit u)
    {
        if (u != null && u.Data == leader && !string.IsNullOrEmpty(killedFlag)) WorldMemory.Set(killedFlag);
    }

    void OnDestroy()
    {
        if (_subscribed && TurnManager.Instance != null) TurnManager.Instance.OnRoundStarted -= OnRoundStarted;
        if (_subscribed && UnitManager.Instance != null) UnitManager.Instance.OnUnitDied -= OnDied;
    }

    Unit Leader(out bool othersAlive)
    {
        othersAlive = false;
        Unit found = null;
        if (InitiativeOrderSystem.Instance == null) return null;
        foreach (Unit u in InitiativeOrderSystem.Instance.AllUnits)
        {
            if (u == null || !u.IsAlive || u.Team != UnitTeam.Enemy) continue;
            if (u.Data == leader) found = u; else othersAlive = true;
        }
        return found;
    }

    void Update()
    {
        if (_fled || _aloneSinceRound >= 0 || TurnManager.Instance == null) return;
        if (BattleManager.Instance == null || BattleManager.Instance.State != BattleState.Fighting) return;
        Unit l = Leader(out bool others);
        if (l != null && !others)
        {
            _aloneSinceRound = TurnManager.Instance.RoundNumber;
            Debug.Log($"[LeaderEscape] {l.name} is alone since round {_aloneSinceRound}: runs at round {_aloneSinceRound + roundsToFlee}.");
        }
    }

    void OnRoundStarted(int round)
    {
        if (_fled || _aloneSinceRound < 0 || round < _aloneSinceRound + roundsToFlee) return;
        if (BattleManager.Instance == null || BattleManager.Instance.State != BattleState.Fighting) return;
        Unit l = Leader(out _);
        if (l == null) return;
        _fled = true;
        StartCoroutine(Flee(l));
    }

    IEnumerator Flee(Unit l)
    {
        TurnManager.Instance.PushPause();   // nobody plays while he runs
        try
        {
            var dir = BattleScenarioDirector.WithEvent(fleeEvent);
            if (dir != null)
            {
                dir.TriggerEvent(fleeEvent);
                yield return null;
                while (dir.IsPlaying) yield return null;
            }
            if (!string.IsNullOrEmpty(fledFlag)) WorldMemory.Set(fledFlag);
            Debug.Log($"[LeaderEscape] {l.name} fled.");
            yield return l.FleeRoutine(1.2f);
            // no enemy left: the battle is won before anyone else plays
            if (BattleManager.Instance != null && BattleManager.Instance.State == BattleState.Fighting)
                BattleManager.Instance.CheckBattleEnd();
        }
        finally
        {
            if (TurnManager.Instance != null) TurnManager.Instance.PopPause();
        }
    }
}
