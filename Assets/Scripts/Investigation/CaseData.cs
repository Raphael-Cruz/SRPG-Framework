using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// An investigation:
///   - Clues: every journal entry of the case.
///   - Connections: a testimony (a) and a piece of evidence (b) that belong together. Gunnar writes a NOTE about them,
///     they raise a QUESTION and the player picks one of two interpretations. Neither is "wrong". Both entries are used
///     up by it, so an entry belongs to ONE connection only.
///   - Near Misses / No Match Notes: what Gunnar writes when the two entries do not belong together.
///   - Findings: conclusions that write themselves once some connections have been interpreted.
///   - Routes: the final hypotheses. Each opens when ALL its required entries were found (no score, no counting).
///     Choosing one ends the investigation (CaseLog.ChooseRoute).
/// Put case assets in Resources/Investigation so the game finds them (CaseLog).
/// </summary>
[CreateAssetMenu(menuName = "SRPG/Investigation/Case", fileName = "Case - ")]
public class CaseData : ScriptableObject
{
    [Serializable]
    public class Interpretation
    {
        public LocalizedText title = new LocalizedText("", "");
        public LocalizedText text = new LocalizedText("", "");
    }

    [Serializable]
    public class Connection
    {
        public string id;
        public ClueData a, b;
        [Tooltip("What Gunnar writes in his notes when the two are put together (short: about 150 letters).")]
        public LocalizedText note = new LocalizedText("", "");
        public LocalizedText question = new LocalizedText("", "");
        public Interpretation optionA = new Interpretation(), optionB = new Interpretation();
        public Interpretation Option(int i) => i == 0 ? optionA : optionB;
    }

    /// <summary>Two entries that seem to fit but do not make a connection: Gunnar's note says what is missing.</summary>
    [Serializable]
    public class NearMiss
    {
        public ClueData a, b;
        public LocalizedText note = new LocalizedText("", "");
    }

    [Serializable]
    public class Finding
    {
        public string id;
        [Tooltip("Ids of the connections that must have been interpreted (either way).")]
        public List<string> connections = new List<string>();
        public LocalizedText title = new LocalizedText("", "");
        public LocalizedText text = new LocalizedText("", "");
    }

    [Serializable]
    public class Route
    {
        [Tooltip("e.g. west, east.")]
        public string id;
        public LocalizedText title = new LocalizedText("", "");
        public LocalizedText approach = new LocalizedText("", "");
        public LocalizedText text = new LocalizedText("", "");
        [Tooltip("ALL of them must be in the journal.")]
        public List<ClueData> requires = new List<ClueData>();
    }

    public string id;
    public LocalizedText title = new LocalizedText("", "");
    [Tooltip("What is being investigated (top of the journal).")]
    public LocalizedText summary = new LocalizedText("", "");

    [Header("Quest")]
    public QuestData quest;
    [Tooltip("Objective completed when the player chooses a route.")]
    public string routeObjective;
    [Tooltip("Optional objectives, one per place (Warehouse, Guard Station, Workshop, Street): done when every evidence and object of that place was found.")]
    public List<string> placeObjectives = new List<string>();

    public List<ClueData> clues = new List<ClueData>();
    public List<Connection> connections = new List<Connection>();
    public List<NearMiss> nearMisses = new List<NearMiss>();
    [Tooltip("Gunnar's notes for any other two entries that have nothing to do with each other.")]
    public List<LocalizedText> noMatchNotes = new List<LocalizedText>();
    public List<Finding> findings = new List<Finding>();
    public List<Route> routes = new List<Route>();

    // WorldMemory keys (all saved with the game)
    public string ConnectionKey(string connectionId) => "connection:" + id + ":" + connectionId;
    public string InterpretationKey(string connectionId, int option) => ConnectionKey(connectionId) + (option == 0 ? ":A" : ":B");
    public string FindingKey(string findingId) => "finding:" + id + ":" + findingId;
    public string RouteOpenKey(string routeId) => "route_open:" + id + ":" + routeId;
    public string AllRoutesOpenKey => "route_open:" + id + ":all";
    public string RouteChosenKey(string routeId) => "route:" + id + ":" + routeId;
    public string SolvedKey => "case_solved:" + id;

    public Connection ConnectionOf(string connectionId) => connections.Find(c => c.id == connectionId);
}
