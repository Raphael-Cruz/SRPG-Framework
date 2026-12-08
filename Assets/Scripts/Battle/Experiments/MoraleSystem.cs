using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// EXPERIMENT (BattleExperiments.morale). The enemy side reacts to what happens to it:
///   - its LEADER falls (UnitData.IsLeader): every enemy left loses heart - accuracy and defence down for a few turns;
///   - half of its side has fallen (once per battle): the rest waver - accuracy down for a couple of turns.
/// Uses the normal status effects (AccDown / DefDown), so the icons and the combat maths already know them.
/// </summary>
public static class MoraleSystem
{
    static readonly LocalizedText HBroken = new LocalizedText("MORALE BROKEN", "MORAL QUEBRADA");
    static readonly LocalizedText TBroken = new LocalizedText("{0} has fallen. The enemy loses heart.", "{0} caiu. O inimigo perde a coragem.");
    static readonly LocalizedText HWaver = new LocalizedText("THE ENEMY WAVERS", "O INIMIGO VACILA");
    static readonly LocalizedText TWaver = new LocalizedText("Half of their side is down. Their aim falters.", "Metade deles caiu. A mira deles vacila.");

    static readonly HashSet<Unit> _watched = new HashSet<Unit>();
    static BattleManager _battle;
    static bool _wavered;
    static int _startCount;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _watched.Clear(); _battle = null; _wavered = false; _startCount = 0; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        var go = new GameObject("MoraleWatcher");
        Object.DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideInHierarchy;
        go.AddComponent<Watcher>();
    }

    class Watcher : MonoBehaviour
    {
        float _next;
        void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.5f;
            if (BattleManager.Instance == null) { if (_battle != null) ResetStatics(); return; }
            if (_battle != BattleManager.Instance) { ResetStatics(); _battle = BattleManager.Instance; }
            if (InitiativeOrderSystem.Instance == null) return;
            int enemies = 0;
            foreach (Unit u in InitiativeOrderSystem.Instance.AllUnits)
            {
                if (u == null || u.Team != UnitTeam.Enemy) continue;
                enemies++;
                if (_watched.Add(u)) u.OnDied += OnDied;
            }
            _startCount = Mathf.Max(_startCount, enemies);
        }
    }

    static void OnDied(Unit dead)
    {
        if (!BattleExperiments.Get().morale || BattleManager.Instance == null || dead == null || dead.Team != UnitTeam.Enemy) return;
        var x = BattleExperiments.Get();
        List<Unit> left = new List<Unit>();
        foreach (Unit u in InitiativeOrderSystem.Instance.AllUnits)
            if (u != null && u != dead && u.IsAlive && u.Team == UnitTeam.Enemy && !u.IsCaptive) left.Add(u);
        if (left.Count == 0) return;

        if (dead.Data != null && dead.Data.IsLeader)
        {
            foreach (Unit u in left)
            {
                if (u.Status == null) continue;
                u.Status.ApplyEffect("Morale Broken", StatusEffectType.AccDown, x.leaderTurns, x.leaderAccDown);
                u.Status.ApplyEffect("Morale Broken", StatusEffectType.DefDown, x.leaderTurns, x.leaderDefDown);
            }
            QuestLog.Notify(HBroken.Current, string.Format(TBroken.Current, dead.Data.UnitName));
            return;
        }

        if (!_wavered && _startCount >= 4 && left.Count * 2 <= _startCount)
        {
            _wavered = true;
            foreach (Unit u in left)
                if (u.Status != null) u.Status.ApplyEffect("Wavering", StatusEffectType.AccDown, x.waverTurns, x.waverAccDown);
            QuestLog.Notify(HWaver.Current, TWaver.Current);
        }
    }
}
