using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// THE party: who is in it, in which order. Everything that lists the party (in-game menu, War Room HUD, bags,
/// saves, future tabs such as Class) reads <see cref="Members"/> and listens to <see cref="Changed"/>, so a character
/// who joins shows up everywhere by itself.
///
/// Who counts: the playable characters (GameDatabase.Party, filled from Data/Units/PlayerCharacters) that
///   - start in the party (their battle prefab is on the Player side, so a guest like Mads_Intro does not count), or
///   - join later (UnitData.joinsLater) and have joined: a won battle that lists them in 'Party Joins On Victory'
///     (Mads, Einer), or their 'Joins With Quest' being active / finished.
/// Join(): the character's level becomes the party's highest (EXP 0), once; remembered in WorldMemory
/// ("party_joined:&lt;asset name&gt;"), so it is saved with the game.
/// </summary>
public static class PartyJoin
{
    /// <summary>Someone joined (or the party was reloaded from a save).</summary>
    public static event Action Changed;

    static string Key(UnitData d) => "party_joined:" + d.name;

    public static bool Joined(UnitData d) => d != null && (!d.joinsLater || WorldMemory.Has(Key(d)));

    /// <summary>In the party now.</summary>
    public static bool InParty(UnitData d)
    {
        if (d == null) return false;
        if (IsLost(d)) return false;                       // died for good / left the party
        if (d.joinsLater) { CheckQuestJoin(d); return WorldMemory.Has(Key(d)); }
        return IsPlayerSide(d);
    }

    static string LostKey(UnitData d) => "party_lost:" + d.name;

    /// <summary>The character is gone for good (a permanent death, left the story): no longer in the party, its hero
    /// spawn points stay empty.</summary>
    public static bool IsLost(UnitData d) => d != null && WorldMemory.Has(LostKey(d));

    /// <summary>Marks a character as gone for good (see IsLost).</summary>
    public static void Lose(UnitData d)
    {
        if (d == null || IsLost(d)) return;
        WorldMemory.Set(LostKey(d));
        Debug.Log("[PartyJoin] " + d.name + " is gone from the party for good.");
        Changed?.Invoke();
    }

    public static bool IsPlayerSide(UnitData d)
    {
        var u = d != null && d.Prefab != null ? d.Prefab.GetComponent<Unit>() : null;
        return u == null || u.Team == UnitTeam.Player;
    }

    /// <summary>The party, the main character first, then in the order of the game database.</summary>
    public static List<UnitData> Members()
    {
        var list = new List<UnitData>();
        foreach (UnitData u in GameDatabase.Party)
            if (u != null && !list.Contains(u) && InParty(u)) { if (u.IsMainCharacter) list.Insert(0, u); else list.Add(u); }
        return list;
    }

    /// <summary>The party in a preferred order (e.g. a list set in an inspector); members not in it go after.</summary>
    public static List<UnitData> Members(IList<UnitData> preferredOrder)
    {
        var all = Members();
        if (preferredOrder == null || preferredOrder.Count == 0) return all;
        var list = new List<UnitData>();
        foreach (UnitData u in preferredOrder) if (u != null && all.Contains(u) && !list.Contains(u)) list.Add(u);
        foreach (UnitData u in all) if (!list.Contains(u)) list.Add(u);
        return list;
    }

    /// <summary>The highest level among the party members (1 if none).</summary>
    public static int HighestLevel(UnitData except = null)
    {
        int best = 1;
        foreach (UnitData u in GameDatabase.Party)
            if (u != null && u != except && !u.joinsLater && InParty(u)) best = Mathf.Max(best, u.Level);
        foreach (UnitData u in GameDatabase.Party)
            if (u != null && u != except && u.joinsLater && WorldMemory.Has(Key(u))) best = Mathf.Max(best, u.Level);
        return best;
    }

    public static void Join(UnitData d) => Join(d, true);

    static void Join(UnitData d, bool raiseNow)
    {
        if (d == null || WorldMemory.Has(Key(d))) return;
        int level = HighestLevel(d);
        UnitProgress.Set(d, level, 0);
        WorldMemory.Set(Key(d));
        Debug.Log($"[PartyJoin] {d.UnitName} joined the party at level {level}.");
        if (raiseNow) Changed?.Invoke();
        else RaiseNextFrame();
    }

    // a join found WHILE something lists the party (InParty / Members): telling everyone right then made the menu
    // build its squad list a second time inside the first one (every row twice) - so they are told a frame later
    static void RaiseNextFrame()
    {
        if (_raiser == null)
        {
            var go = new GameObject("PartyJoin (events)") { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(go);
            _raiser = go.AddComponent<Raiser>();
        }
        _raiser.pending = true;
    }

    static Raiser _raiser;
    class Raiser : MonoBehaviour
    {
        public bool pending;
        void Update() { if (!pending) return; pending = false; Changed?.Invoke(); }
    }

    static bool _checking;
    static void CheckQuestJoin(UnitData d)
    {
        if (_checking || d.joinsWithQuest == null || WorldMemory.Has(Key(d))) return;
        if (!QuestLog.IsActive(d.joinsWithQuest) && !QuestLog.IsFinished(d.joinsWithQuest)) return;
        _checking = true;
        try { Join(d, false); } finally { _checking = false; }
    }

    /// <summary>A save was loaded: everything listing the party refreshes.</summary>
    public static void RaiseChanged() => Changed?.Invoke();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Changed = null; }
}
