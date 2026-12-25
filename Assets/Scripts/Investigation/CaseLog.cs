using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The rules of the investigation, with no screen in them: what was found, how the player read each connection, which
/// routes are open and which one was chosen. The screens (JournalPanelUI, AnalysisPageUI, ClueCardUI) only show this and
/// call it. Everything is kept in WorldMemory, so it is saved with the game.
/// </summary>
public static class CaseLog
{
    public static event Action<ClueData> ClueFound;
    public static event Action<CaseData, CaseData.Connection, int> Interpreted;
    public static event Action<CaseData, CaseData.Finding> FindingMade;
    public static event Action<CaseData, CaseData.Route> RouteOpened;
    public static event Action<CaseData, CaseData.Route> RouteChosen;

    static readonly LocalizedText HFinding = new LocalizedText("NEW CONCLUSION", "NOVA CONCLUSÃO");
    static readonly LocalizedText HRoute = new LocalizedText("A TRAIL TO FOLLOW", "UM RASTRO A SEGUIR");
    static readonly LocalizedText TRoute = new LocalizedText("{0}\nTell Mads when you are ready to decide.", "{0}\nFale com Mads quando quiser decidir.");

    static List<CaseData> _cases;

    public static List<CaseData> Cases
    {
        get
        {
            if (_cases == null) _cases = new List<CaseData>(Resources.LoadAll<CaseData>("Investigation"));
            _cases.RemoveAll(c => c == null);
            return _cases;
        }
    }

    // ------------------------------------------------------------------ what is known

    public static bool Has(ClueData c) => c != null && WorldMemory.Has(c.Key);
    public static bool IsSolved(CaseData cs) => cs != null && WorldMemory.Has(cs.SolvedKey);

    public static List<ClueData> Found(CaseData cs)
    {
        var l = new List<ClueData>();
        if (cs != null) foreach (ClueData c in cs.clues) if (Has(c)) l.Add(c);
        return l;
    }

    /// <summary>The interpretation chosen for a connection: 0 = A, 1 = B, -1 = none yet.</summary>
    public static int InterpretationOf(CaseData cs, CaseData.Connection c)
    {
        if (cs == null || c == null || !WorldMemory.Has(cs.ConnectionKey(c.id))) return -1;
        // the player may change their mind: the last choice is the one that counts
        return WorldMemory.Has(cs.InterpretationKey(c.id, 1)) ? 1 : 0;
    }

    public static bool HasFinding(CaseData cs, CaseData.Finding f) => cs != null && f != null && WorldMemory.Has(cs.FindingKey(f.id));

    public static bool IsOpen(CaseData.Route r)
    {
        if (r == null || r.requires.Count == 0) return false;
        foreach (ClueData c in r.requires) if (!Has(c)) return false;
        return true;
    }

    /// <summary>The route the player chose (null = not decided yet). The battle reads this: Chosen(...)?.id == "west".</summary>
    public static CaseData.Route Chosen(CaseData cs)
    {
        if (cs != null) foreach (var r in cs.routes) if (WorldMemory.Has(cs.RouteChosenKey(r.id))) return r;
        return null;
    }

    /// <summary>The case the journal shows: the first undecided one that was started, else the last one touched.</summary>
    public static CaseData Active
    {
        get
        {
            CaseData any = null;
            foreach (CaseData cs in Cases)
            {
                if (Found(cs).Count == 0) continue;
                if (!IsSolved(cs)) return cs;
                any = cs;
            }
            return any;
        }
    }

    public static CaseData CaseOf(ClueData c)
    {
        foreach (CaseData cs in Cases) if (cs.clues.Contains(c)) return cs;
        return null;
    }

    // ------------------------------------------------------------------ finding

    /// <summary>The entry goes to the journal (true the first time). Opens routes and completes place objectives.</summary>
    public static bool Find(ClueData c)
    {
        if (c == null || Has(c)) return false;
        WorldMemory.Set(c.Key);
        ClueFound?.Invoke(c);
        CaseData cs = CaseOf(c);
        if (cs == null) return true;
        CheckPlace(cs, c.place);
        int open = 0;
        foreach (var r in cs.routes)
        {
            if (!IsOpen(r)) continue;
            open++;
            string key = cs.RouteOpenKey(r.id);
            if (WorldMemory.Has(key)) continue;
            WorldMemory.Set(key);
            QuestLog.Notify(HRoute.Current, string.Format(TRoute.Current, r.title.Current));
            RouteOpened?.Invoke(cs, r);
        }
        if (cs.routes.Count > 0 && open == cs.routes.Count) WorldMemory.Set(cs.AllRoutesOpenKey);
        return true;
    }

    static void CheckPlace(CaseData cs, ClueData.Place place)
    {
        int i = (int)place;
        if (cs.quest == null || i >= cs.placeObjectives.Count || string.IsNullOrEmpty(cs.placeObjectives[i])) return;
        foreach (ClueData c in cs.clues)
            if (c != null && c.place == place && c.category != ClueData.Category.Context && !Has(c)) return;
        QuestLog.Complete(cs.quest, cs.placeObjectives[i]);
    }

    // ------------------------------------------------------------------ connecting

    /// <summary>The connection these two entries make (null = they do not belong together).</summary>
    public static CaseData.Connection Match(CaseData cs, ClueData x, ClueData y)
    {
        if (cs == null || x == null || y == null || x == y) return null;
        foreach (var c in cs.connections)
            if ((c.a == x && c.b == y) || (c.a == y && c.b == x)) return c;
        return null;
    }

    /// <summary>True when the entry was already used in a connection the player interpreted.</summary>
    public static bool IsUsed(CaseData cs, ClueData x)
    {
        if (cs != null && x != null)
            foreach (var c in cs.connections) if ((c.a == x || c.b == x) && InterpretationOf(cs, c) >= 0) return true;
        return false;
    }

    /// <summary>What Gunnar writes about two entries put together (they may or may not make a connection).</summary>
    public static string NoteOf(CaseData cs, ClueData x, ClueData y)
    {
        var m = Match(cs, x, y);
        if (m != null) return m.note.Current;
        if (cs == null || x == null || y == null) return "";
        foreach (var n in cs.nearMisses) if ((n.a == x && n.b == y) || (n.a == y && n.b == x)) return n.note.Current;
        if (cs.noMatchNotes.Count == 0) return "";
        return cs.noMatchNotes[(cs.clues.IndexOf(x) + cs.clues.IndexOf(y)) % cs.noMatchNotes.Count].Current;   // always the same one for the same two
    }

    /// <summary>Records how the player reads a connection (0 = A, 1 = B); its two entries are used up (IsUsed).</summary>
    public static bool Interpret(CaseData cs, CaseData.Connection c, int option)
    {
        if (cs == null || c == null || IsSolved(cs) || !Has(c.a) || !Has(c.b)) return false;
        WorldMemory.Forget(cs.InterpretationKey(c.id, 1 - option));
        WorldMemory.Set(cs.InterpretationKey(c.id, option));
        WorldMemory.Set(cs.ConnectionKey(c.id));
        Interpreted?.Invoke(cs, c, option);
        foreach (var f in cs.findings)
        {
            if (HasFinding(cs, f) || f.connections.Count == 0) continue;
            bool all = true;
            foreach (string id in f.connections) if (!WorldMemory.Has(cs.ConnectionKey(id))) { all = false; break; }
            if (!all) continue;
            WorldMemory.Set(cs.FindingKey(f.id));
            QuestLog.Notify(HFinding.Current, f.title.Current);
            FindingMade?.Invoke(cs, f);
        }
        return true;
    }

    // ------------------------------------------------------------------ the decision

    /// <summary>The player follows this route: the investigation is over and the quest goes on.</summary>
    public static bool ChooseRoute(CaseData cs, CaseData.Route r)
    {
        if (cs == null || r == null || IsSolved(cs) || !IsOpen(r)) return false;
        WorldMemory.Set(cs.RouteChosenKey(r.id));
        WorldMemory.Set(cs.SolvedKey);
        RouteChosen?.Invoke(cs, r);
        if (cs.quest != null && !string.IsNullOrEmpty(cs.routeObjective)) QuestLog.Complete(cs.quest, cs.routeObjective);
        return true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _cases = null; ClueFound = null; Interpreted = null; FindingMade = null; RouteOpened = null; RouteChosen = null; }
}
