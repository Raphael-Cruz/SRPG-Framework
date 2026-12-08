using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Plays the characters' battle voice lines (see BattleVoiceSet). Called by TurnManager (turn start),
/// CombatSystem (critical / dodge / kill), BattleManager (victory).
/// Every unit has its own voice: a new line of the same unit cuts its previous one. All voices go to the
/// Voice mixer group, 2D.
/// </summary>
public static class BattleVoices
{
    const string EnemyVoicesPath = "Audio/BattleVoices/EnemyVoices";

    static BattleVoiceSet _enemyDefault;
    static bool _enemyLoaded;
    static Runner _runner;
    static readonly HashSet<Unit> _spokeBattleStart = new HashSet<Unit>();
    static readonly Dictionary<Unit, AudioSource> _sources = new Dictionary<Unit, AudioSource>();
    static readonly HashSet<Unit> _critSaid = new HashSet<Unit>();   // the critical line already played with the banner
    static bool _hooked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        _enemyDefault = null; _enemyLoaded = false; _runner = null; _hooked = false;
        _spokeBattleStart.Clear(); _sources.Clear(); _critSaid.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook()
    {
        if (_hooked) return;
        _hooked = true;
    }

    // ------------------------------------------------------------------ who speaks with what

    public static BattleVoiceSet SetFor(Unit u)
    {
        if (u == null || u.Data == null) return null;
        if (u.Data.BattleVoices != null) return u.Data.BattleVoices;
        if (u.Team == UnitTeam.Enemy)
        {
            if (!_enemyLoaded) { _enemyDefault = Resources.Load<BattleVoiceSet>(EnemyVoicesPath); _enemyLoaded = true; }
            return _enemyDefault;
        }
        return null;
    }

    static bool IsParty(Unit u) => u != null && u.Team != UnitTeam.Enemy;

    // ------------------------------------------------------------------ events

    /// <summary>A new battle: everyone may say their battle-start line again.</summary>
    public static void OnBattleStarted() { _spokeBattleStart.Clear(); Muted = false; }

    /// <summary>No character line plays while this is on (the victory scene at a party member's tomb: nobody celebrates).</summary>
    public static bool Muted { get; set; }

    /// <summary>TurnManager: a unit's turn started. Round 1 only: its battle-start line (once per battle).
    /// A unit listed in the scene's BattleVoiceRules (Battle Start On First Move) says it only when it first moves.</summary>
    public static void OnTurnStarted(Unit unit, int round)
    {
        if (round != 1 || unit == null || _spokeBattleStart.Contains(unit)) return;
        _spokeBattleStart.Add(unit);
        var set = SetFor(unit);
        if (set == null || !BattleVoiceSet.Has(set.battleStart)) return;
        if (BattleVoiceRules.WaitsForFirstMove(unit)) { Run(FirstMoveRoutine(unit, set)); return; }
        Run(BattleStartRoutine(unit, BattleVoiceSet.Pick(set.battleStart), set.volume));
    }

    // a unit that stays put for a while (e.g. Mads watching until round 5): its battle-start line when it starts walking
    static IEnumerator FirstMoveRoutine(Unit unit, BattleVoiceSet set)
    {
        if (unit == null) yield break;
        Vector3 start = unit.transform.position;
        while (unit != null && unit.IsAlive)
        {
            Vector3 d = unit.transform.position - start; d.y = 0f;
            if (d.sqrMagnitude > 0.09f) { Say(unit, BattleVoiceSet.Pick(set.battleStart), set.volume); yield break; }
            yield return null;
        }
    }

    static IEnumerator BattleStartRoutine(Unit unit, AudioClip clip, float vol)
    {
        // never over a dialogue, a tip or the TO ARMS banner: wait for the screen to be free (max 20 s)
        float t = 0f;
        while (t < 20f && Busy()) { t += Time.unscaledDeltaTime; yield return null; }
        yield return new WaitForSeconds(0.25f);
        if (unit != null && unit.IsAlive && TurnManager.Instance != null && TurnManager.Instance.CurrentUnit == unit)
            Say(unit, clip, vol);
    }

    static bool Busy()
    {
        if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive) return true;
        if (TipsUI.IsOpen) return true;
        if (Object.FindFirstObjectByType<BattleStartBanner>() != null) return true;
        if (TurnManager.Instance != null && TurnManager.Instance.IsPaused) return true;
        return false;
    }

    /// <summary>CritCutIn: the critical banner comes in - the attacker's Critical line plays with it (not again on the hit).</summary>
    public static void OnCritReveal(Unit attacker)
    {
        var set = SetFor(attacker);
        if (set == null) return;
        var clip = BattleVoiceSet.Pick(set.critical);
        if (clip == null) return;
        Say(attacker, clip, set.volume);
        _critSaid.Add(attacker);
    }

    /// <summary>CombatSystem: the attacker's hit landed (after the damage was applied).
    /// A kill: Enemy Killed (after the death dialogue, if any). A critical: Critical. A normal hit: nothing.</summary>
    public static void OnAttackLanded(Unit attacker, Unit target, bool isCrit)
    {
        if (attacker == null) return;
        var set = SetFor(attacker);
        if (set == null) return;

        bool killed = target != null && target.CurrentHP <= 0;
        bool critSaid = _critSaid.Remove(attacker);
        if (killed && IsParty(attacker) != IsParty(target))
        {
            var clip = BattleVoiceSet.Pick(set.enemyKilled);
            if (clip != null)
            {
                // after the victim's death (and its death dialogue, if the battle has one)
                Run(AfterScreenFree(0.6f, () => { if (attacker != null && attacker.IsAlive) Say(attacker, clip, set.volume); }));
                return;
            }
        }
        if (isCrit && !killed && !critSaid) Say(attacker, BattleVoiceSet.Pick(set.critical), set.volume);
    }

    /// <summary>CombatSystem: the attack missed - the target dodged it.</summary>
    public static void OnDodged(Unit target)
    {
        if (target == null || !target.IsAlive) return;
        var set = SetFor(target);
        if (set != null) Say(target, BattleVoiceSet.Pick(set.dodge), set.volume);
    }

    /// <summary>The victory line of one unit (the battle's MVP, in the victory scene).</summary>
    public static void OnVictory(Unit who)
    {
        if (who == null) return;
        var set = SetFor(who);
        if (set == null || !BattleVoiceSet.Has(set.win)) return;
        LastWinner = who;
        Say(who, BattleVoiceSet.Pick(set.win), set.volume);
    }

    /// <summary>The unit that spoke the victory line (for the future victory screen zoom).</summary>
    public static Unit LastWinner { get; private set; }

    // ------------------------------------------------------------------ playback

    public static void Say(Unit unit, AudioClip clip, float volume)
    {
        if (unit == null || clip == null || Muted) return;
        var src = SourceFor(unit);
        src.Stop();
        // AudioSource.volume clamps at 1; PlayOneShot's scale does not, so volumes above 1 really boost the line.
        src.volume = 1f;
        src.PlayOneShot(clip, volume);
    }

    /// <summary>A battle line is being spoken right now (the victory scene waits for it).</summary>
    public static bool IsSpeaking
    {
        get { foreach (var kv in _sources) if (kv.Value != null && kv.Value.isPlaying) return true; return false; }
    }

    static AudioSource SourceFor(Unit unit)
    {
        if (_sources.TryGetValue(unit, out var s) && s != null) return s;
        EnsureRunner();
        var go = new GameObject("Voice_" + unit.name);
        go.transform.SetParent(_runner.transform, false);
        s = go.AddComponent<AudioSource>();
        s.playOnAwake = false; s.spatialBlend = 0f;
        AudioManager.Route(s, AudioCategory.Voice);
        _sources[unit] = s;
        return s;
    }

    // waits a little, then until no dialogue / tip / banner / scenario pause is on screen (max 30 s)
    static IEnumerator AfterScreenFree(float minDelay, System.Action a)
    {
        yield return new WaitForSeconds(minDelay);
        float t = 0f;
        while (t < 30f && Busy()) { t += Time.unscaledDeltaTime; yield return null; }
        if (t > 0f) yield return new WaitForSeconds(0.2f);
        a?.Invoke();
    }

    static IEnumerator Delayed(float seconds, System.Action a)
    {
        yield return new WaitForSeconds(seconds);
        a?.Invoke();
    }

    static void Run(IEnumerator routine) { EnsureRunner(); _runner.StartCoroutine(routine); }

    /// <summary>The battle is restarted (Retreat): every line being said stops, nothing waits to be said.</summary>
    public static void StopAll()
    {
        if (_runner != null) _runner.StopAllCoroutines();
        foreach (var kv in _sources) if (kv.Value != null) kv.Value.Stop();
        _spokeBattleStart.Clear();
    }

    static void EnsureRunner()
    {
        if (_runner != null) return;
        var go = new GameObject("BattleVoices");
        Object.DontDestroyOnLoad(go);
        _runner = go.AddComponent<Runner>();
    }

    class Runner : MonoBehaviour
    {
        void Update()
        {
            // free the sources of units that are gone, once they finished speaking
            List<Unit> dead = null;
            foreach (var kv in _sources)
                if (kv.Key == null && (kv.Value == null || !kv.Value.isPlaying)) (dead ??= new List<Unit>()).Add(kv.Key);
            if (dead == null) return;
            foreach (var u in dead) { if (_sources[u] != null) Destroy(_sources[u].gameObject); _sources.Remove(u); }
        }
    }
}
