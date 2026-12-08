using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// EXPERIMENT (BattleExperiments.finishingBlow). A player unit's hit leaves an enemy alive at critical HP: the enemy
/// kneels (its Animator's kneel state, or a slump: sinks and bends forward). Once the attack is over the attacker gets
/// ONE bonus action that can only be the Execute: Attack, against a kneeling enemy in range - it always hits and kills.
/// Skills and items are locked for that bonus action; ending the turn throws it away. A kneeling enemy gets back up
/// when its own turn starts. Once per unit per turn.
/// </summary>
public static class FinishingBlow
{
    static readonly LocalizedText HExecute = new LocalizedText("FINISHING BLOW", "GOLPE FINAL");
    static readonly LocalizedText TExecute = new LocalizedText("{0} is on their knees. Attack them again: a sure, lethal strike.",
                                                               "{0} está de joelhos. Ataque de novo: um golpe certeiro e fatal.");
    public static readonly LocalizedText ReasonExecute = new LocalizedText("Only the Execute now (Attack a kneeling enemy).",
                                                                           "Só a Execução agora (Atacar um inimigo ajoelhado).");

    class Kneel { public Transform body; public Vector3 pos; public Quaternion rot; public bool procedural; }

    static readonly Dictionary<Unit, Kneel> _kneeling = new Dictionary<Unit, Kneel>();
    static readonly HashSet<Unit> _pending = new HashSet<Unit>();      // attackers that knocked someone down this action
    static readonly HashSet<Unit> _usedThisTurn = new HashSet<Unit>();
    static bool _hooked;

    /// <summary>The unit whose bonus action is the Execute (null = nobody).</summary>
    public static Unit ExecuteMode { get; private set; }

    static bool On => BattleExperiments.Get().finishingBlow && BattleManager.Instance != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _kneeling.Clear(); _pending.Clear(); _usedThisTurn.Clear(); ExecuteMode = null; _hooked = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook()
    {
        if (_hooked) return;
        _hooked = true;
        Unit.AnyDamaged += OnDamaged;
    }

    public static bool IsKneeling(Unit u) => u != null && _kneeling.ContainsKey(u) && u.IsAlive;

    static void OnDamaged(Unit target, int amount, bool crit)
    {
        if (!On || target == null || !target.IsAlive || target.Team != UnitTeam.Enemy || _kneeling.ContainsKey(target)) return;
        if (target.Data == null || target.CurrentHP > Mathf.CeilToInt(target.Data.MaxHP * BattleExperiments.Get().criticalHpFraction)) return;
        Unit attacker = TurnManager.Instance != null ? TurnManager.Instance.CurrentUnit : null;
        if (attacker == null || !attacker.IsPlayerControlled || TurnManager.TrailerAutoPlay) return;
        if (BattleManager.Instance.CantFall(target)) return;                 // a unit that can't fall here never kneels
        KneelDown(target);
        if (!_usedThisTurn.Contains(attacker) && ExecuteMode != attacker) _pending.Add(attacker);
    }

    static readonly string[] KneelStates = { "Kneel", "Kneeling", "KneelIdle", "Injured", "InjuredIdle", "Wounded" };

    static void KneelDown(Unit u)
    {
        var k = new Kneel();
        Animator a = u.GetComponentInChildren<Animator>();
        bool played = false;
        if (a != null)
            foreach (string s in KneelStates)
                if (a.HasState(0, Animator.StringToHash(s))) { a.CrossFadeInFixedTime(s, 0.2f, 0); played = true; break; }
        if (!played)
        {
            Transform body = a != null ? a.transform : (u.transform.childCount > 0 ? u.transform.GetChild(0) : null);
            if (body != null && body != u.transform)
            {
                k.body = body; k.pos = body.localPosition; k.rot = body.localRotation; k.procedural = true;
                var x = BattleExperiments.Get();
                u.StartCoroutine(Slump(body, k.pos, k.rot, k.pos + Vector3.down * x.kneelSink, k.rot * Quaternion.Euler(x.kneelTilt, 0f, 0f), 0.35f));
            }
        }
        _kneeling[u] = k;
    }

    static System.Collections.IEnumerator Slump(Transform t, Vector3 p0, Quaternion r0, Vector3 p1, Quaternion r1, float secs)
    {
        for (float e = 0f; e < secs && t != null; e += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, e / secs);
            t.localPosition = Vector3.Lerp(p0, p1, k); t.localRotation = Quaternion.Slerp(r0, r1, k);
            yield return null;
        }
        if (t != null) { t.localPosition = p1; t.localRotation = r1; }
    }

    static void StandUp(Unit u)
    {
        if (!_kneeling.TryGetValue(u, out Kneel k)) return;
        _kneeling.Remove(u);
        if (u == null) return;
        if (k.procedural && k.body != null) u.StartCoroutine(Slump(k.body, k.body.localPosition, k.body.localRotation, k.pos, k.rot, 0.3f));
    }

    /// <summary>UnitActionController, after the attack is over: the bonus action, if this attack knocked someone down.</summary>
    public static void GrantIfPending(Unit attacker)
    {
        if (attacker == null || !_pending.Remove(attacker) || !On) return;
        Unit victim = null;
        foreach (var kv in _kneeling) if (kv.Key != null && kv.Key.IsAlive) { victim = kv.Key; break; }
        if (victim == null) return;
        _usedThisTurn.Add(attacker);
        ExecuteMode = attacker;
        attacker.GrantBonusAction();
        UiSounds.Confirm();
        QuestLog.Notify(HExecute.Current, string.Format(TExecute.Current, victim.Data != null ? victim.Data.UnitName : victim.name));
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
        if (u != null && _kneeling.ContainsKey(u)) StandUp(u);           // it gets back up on its own turn
        var gone = new List<Unit>();
        foreach (var kv in _kneeling) if (kv.Key == null || !kv.Key.IsAlive) gone.Add(kv.Key);
        foreach (Unit g in gone) _kneeling.Remove(g);
    }

    public static void OnTurnEnded(Unit u)
    {
        if (ExecuteMode == u) ExecuteMode = null;
        _pending.Remove(u);
    }
}
