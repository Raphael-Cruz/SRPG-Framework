using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Finishing Blow (settings: FinishingBlowSettings). A player unit's hit leaves an enemy alive at critical HP: the enemy
/// drops to its knees, dazed (FinishingBlowKneel: the 'Injured Idle' clip + stars over its head). When the attack is
/// over, and the enemy is in the attacker's weapon range, two buttons show over the enemy (FinishingBlowPrompt) and
/// the side action menu stays closed:
///   Confirm - the Execute: the attacker strikes again at once, a sure and lethal blow.
///   Cancel  - nothing happens: the buttons go, the enemy stays on its knees, and the turn goes back to where it was
///             (the side menu again if the unit can still move; else its turn ends).
/// A kneeling enemy gets back up when its own turn starts (everything back to normal). Once per unit per turn.
/// </summary>
public static class FinishingBlow
{
    public static readonly LocalizedText ReasonExecute = new LocalizedText("Only the Execute now (Attack a kneeling enemy).",
                                                                           "Só a Execução agora (Atacar um inimigo ajoelhado).");

    const float KneelDelay = 0.45f;     // the hit reaction plays before the enemy drops

    static readonly Dictionary<Unit, FinishingBlowKneel> _kneeling = new Dictionary<Unit, FinishingBlowKneel>();
    static readonly HashSet<Unit> _pending = new HashSet<Unit>();      // attackers that knocked someone down this action
    static readonly HashSet<Unit> _usedThisTurn = new HashSet<Unit>();
    static bool _hooked;

    /// <summary>The unit whose action is the Execute right now (null = nobody).</summary>
    public static Unit ExecuteMode { get; private set; }

    static bool On => FinishingBlowSettings.Get().enabled && BattleManager.Instance != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _kneeling.Clear(); _pending.Clear(); _usedThisTurn.Clear(); ExecuteMode = null; _hooked = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook()
    {
        if (_hooked) return;
        _hooked = true;
        Unit.AnyDamaged += OnDamaged;
    }

    public static bool IsKneeling(Unit u) => u != null && u.IsAlive && _kneeling.TryGetValue(u, out var k) && k != null;

    static void OnDamaged(Unit target, int amount, bool crit)
    {
        if (target == null) return;
        // a kneeling enemy struck down: the death animation takes over
        if (_kneeling.TryGetValue(target, out var kneel))
        {
            if (target.CurrentHP <= 0 && !(BattleManager.Instance != null && BattleManager.Instance.CantFall(target)))
            {
                _kneeling.Remove(target);
                if (kneel != null) kneel.Release(true);
            }
            return;
        }
        if (!On || !target.IsAlive || target.CurrentHP <= 0 || target.Team != UnitTeam.Enemy) return;
        if (target.Data == null) return;
        bool critical = target.CurrentHP <= Mathf.CeilToInt(target.Data.MaxHP * FinishingBlowSettings.Get().criticalHpFraction);
        if (!critical) return;
        Unit attacker = TurnManager.Instance != null ? TurnManager.Instance.CurrentUnit : null;
        if (attacker == null || !attacker.IsPlayerControlled || TurnManager.TrailerAutoPlay) return;
        if (BattleManager.Instance.CantFall(target)) return;                 // a unit that can't fall here never kneels
        _kneeling[target] = FinishingBlowKneel.Begin(target, KneelDelay);
        if (!_usedThisTurn.Contains(attacker) && ExecuteMode != attacker) _pending.Add(attacker);
    }

    /// <summary>FinisherCutscene: the kneel lets go (the cutscene's clips take the body over).</summary>
    public static void ReleaseKneel(Unit u)
    {
        if (u == null || !_kneeling.TryGetValue(u, out var k)) return;
        _kneeling.Remove(u);
        if (k != null) k.Release(true);
    }

    static void StandUp(Unit u)
    {
        if (!_kneeling.TryGetValue(u, out var k)) return;
        _kneeling.Remove(u);
        if (k != null) k.Release(false);
    }

    /// <summary>UnitActionController, after the attack is over. If this attack knocked an enemy down within the
    /// attacker's reach: the Execute / Cancel buttons over it (true; the caller waits). 'reach' = is it in weapon
    /// range; 'execute' strikes it; 'resume' runs on Cancel (back to the turn as it was).</summary>
    public static bool Offer(Unit attacker, Func<Unit, bool> reach, Action<Unit> execute, Action resume)
    {
        if (attacker == null || !_pending.Remove(attacker) || !On || !attacker.IsAlive) return false;
        Unit victim = null;
        foreach (var kv in _kneeling)
            if (kv.Key != null && kv.Key.IsAlive && kv.Value != null && (reach == null || reach(kv.Key))) { victim = kv.Key; break; }
        if (victim == null) return false;
        _usedThisTurn.Add(attacker);

        InputManager input = InputManager.Instance;
        bool blockedBefore = input != null && input.GameplayBlocked;
        if (input != null) input.GameplayBlocked = true;               // no map input / side menu while the buttons are up
        FinishingBlowPrompt.Show(victim, yes =>
        {
            if (input != null) input.GameplayBlocked = blockedBefore;
            if (yes && victim != null && victim.IsAlive && attacker != null && attacker.IsAlive)
            {
                ExecuteMode = attacker;
                attacker.GrantBonusAction();
                execute(victim);
            }
            else resume?.Invoke();
        });
        return true;
    }


    /// <summary>AttackTargetSelector: while the Execute is the only action, only kneeling enemies can be picked.</summary>
    public static bool BlocksTarget(Unit attacker, Unit target) => ExecuteMode != null && attacker == ExecuteMode && !IsKneeling(target);

    /// <summary>Skills / items are locked during the Execute action.</summary>
    public static bool LocksSkills(Unit u) => ExecuteMode != null && u == ExecuteMode;

    /// <summary>CombatSystem.Attack: the Execute always hits and takes all the HP left. True = it is an Execute.</summary>
    public static bool TryExecute(Unit attacker, Unit target, ref int damage, ref bool isCrit, ref bool isMiss)
    {
        if (ExecuteMode == null || attacker != ExecuteMode || !IsKneeling(target)) return false;
        damage = Mathf.Max(damage, target.CurrentHP);
        isMiss = false; isCrit = true;
        ExecuteMode = null;
        return true;
    }

    public static void OnTurnStarted(Unit u)
    {
        if (ExecuteMode != null && ExecuteMode != u) ExecuteMode = null;
        _pending.Clear();
        _usedThisTurn.Clear();
        FinishingBlowPrompt.Close();
        if (u != null && _kneeling.ContainsKey(u)) StandUp(u);           // it gets back up on its own turn
        var gone = new List<Unit>();
        foreach (var kv in _kneeling) if (kv.Key == null || !kv.Key.IsAlive || kv.Value == null) gone.Add(kv.Key);
        foreach (Unit g in gone) _kneeling.Remove(g);
    }

    public static void OnTurnEnded(Unit u)
    {
        if (ExecuteMode == u) ExecuteMode = null;
        _pending.Remove(u);
    }
}
