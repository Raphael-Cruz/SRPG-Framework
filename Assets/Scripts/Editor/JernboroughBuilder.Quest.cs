using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Quest helpers shared by the Jernborough builders: talk assets, speakers, quest conditions, talk zones.
/// </summary>
public static partial class JernboroughBuilder
{
    const string QuestPath = "Assets/Data/Quests/The Missing Shipment.asset";
    const string QDlgDir = "Assets/Data/Dialogues/Quests/The Missing Shipment/";

    static QuestData _quest;

    /// <summary>The quest asset (made on 2026-12-03, edited since). Its investigation: JernboroughV2.Case.cs.</summary>
    static void EnsureQuestAssets()
    {
        _quest = AssetDatabase.LoadAssetAtPath<QuestData>(QuestPath);
        if (_quest == null) Debug.LogError("[Jernborough] quest asset not found: " + QuestPath);
    }

    static QuestStage Stage(string en, string pt, params QuestObjective[] objs) =>
        new QuestStage { title = new LocalizedText(en, pt), objectives = new List<QuestObjective>(objs) };

    static QuestObjective Obj(string id, string en, string pt) => new QuestObjective { id = id, text = new LocalizedText(en, pt) };

    /// <summary>A talk asset, made only if it does not exist yet (yours to edit afterwards).</summary>
    static DialogueSequence Dlg(string name, params DialogueLine[] lines)
    {
        string path = QDlgDir + name + ".asset";
        var d = AssetDatabase.LoadAssetAtPath<DialogueSequence>(path);
        if (d != null) return d;
        d = ScriptableObject.CreateInstance<DialogueSequence>();
        d.firstTimeLines = new List<DialogueLine>(lines);
        d.randomRepeatedLines = new List<DialogueLine>();
        AssetDatabase.CreateAsset(d, path);
        return d;
    }

    static DialogueSequence D(string name) => AssetDatabase.LoadAssetAtPath<DialogueSequence>(QDlgDir + name + ".asset");

    static readonly Dictionary<string, DialogueLine> _speakers = new Dictionary<string, DialogueLine>();

    /// <summary>A line; the speaker's name, portrait and player flag are copied from the party's existing quest talks.</summary>
    static DialogueLine Ln(string who, string en, string pt)
    {
        var l = new DialogueLine { speakerID = who, displayTime = 3f, voiceVolume = 1f, localizedText = new LocalizedText(en, pt) };
        DialogueLine src = SpeakerFrom(who);
        if (src != null)
        {
            l.speakerName = src.speakerName; l.isPlayer = src.isPlayer; l.portrait = src.portrait;
            l.localizedSpeakerName = string.IsNullOrEmpty(src.localizedSpeakerName.en) ? new LocalizedText(src.speakerName, src.speakerName) : src.localizedSpeakerName;
        }
        else
        {
            switch (who)
            {
                case "Guard":
                    l.speakerName = "Guard"; l.localizedSpeakerName = new LocalizedText("Guard", "Guarda");
                    l.portrait = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Portraits/soldat.png"); break;
                case "Mayor":
                    l.speakerName = "Mayor Halvard"; l.localizedSpeakerName = new LocalizedText("Mayor Halvard", "Prefeito Halvard"); break;
                case "Conductor":
                    l.speakerName = "Conductor"; l.localizedSpeakerName = new LocalizedText("Conductor", "Condutor"); break;
                case "Gate Guard":
                    l.speakerName = "Gate Guard"; l.localizedSpeakerName = new LocalizedText("Gate Guard", "Guarda do Portão"); break;
                default:   // the Supervisor (no name and no portrait yet)
                    l.speakerName = who; l.localizedSpeakerName = new LocalizedText("Supervisor", "Supervisor"); break;
            }
        }
        return l;
    }

    static DialogueLine SpeakerFrom(string id)
    {
        if (id != "Mads" && id != "Ivar" && id != "Ingrid" && id != "Gunnar" && id != "Mayor") return null;
        if (_speakers.TryGetValue(id, out DialogueLine l)) return l;
        foreach (string g in AssetDatabase.FindAssets("t:DialogueSequence", new[] { "Assets/Data/Dialogues/Quests" }))
        {
            var d = AssetDatabase.LoadAssetAtPath<DialogueSequence>(AssetDatabase.GUIDToAssetPath(g));
            if (d == null || d.firstTimeLines == null) continue;
            foreach (DialogueLine x in d.firstTimeLines)
                if (x != null && x.speakerID == id && x.portrait != null && (id == "Ivar" ? x.isPlayer : !x.isPlayer)) { _speakers[id] = x; return x; }
        }
        return null;
    }

    // ---------------------------------------------------------------------------------------------------- scene side

    static QuestCondition QC(int from, int to) => new QuestCondition { quest = _quest, fromStage = from, toStage = to };

    static QuestDialogue.Entry QE(int from, int to, string dialogue, QuestDialogue.Action action = QuestDialogue.Action.None, string objective = "", MemoryEntry learn = null) =>
        new QuestDialogue.Entry { when = QC(from, to), alsoWhen = new QuestCondition(), dialogue = D(dialogue), action = action, objectiveId = objective, learn = learn };

    /// <summary>A talk zone on an NPC (child "Talk": trigger sphere + NPCDialogueTrigger + QuestDialogue), radius in metres.</summary>
    static void Talk(GameObject npc, float radius, params QuestDialogue.Entry[] entries)
    {
        if (npc == null) return;
        var t = new GameObject("Talk");
        t.transform.SetParent(npc.transform, false);
        float s = Mathf.Max(0.0001f, npc.transform.lossyScale.x);
        t.transform.localScale = Vector3.one / s;
        var sc = t.AddComponent<SphereCollider>(); sc.isTrigger = true; sc.radius = radius; sc.center = new Vector3(0f, 1f, 0f);
        t.AddComponent<NPCDialogueTrigger>();
        t.AddComponent<QuestDialogue>().entries = new List<QuestDialogue.Entry>(entries);
    }

    /// <summary>The investigation spots: walk in, [E] examine - the party talks about what they see.</summary>
    static void BuildInvestigationSpots(Transform g)
    {
        Spot(g, "Examine - Emptied Racks (A)", new Vector3(86f, 1.5f, 100.5f), new Vector3(22f, 3f, 3.6f),
             QE(3, 3, "Spot - Storage Warehouse", QuestDialogue.Action.CompleteObjective, "inspect_storage"),
             QE(3, 999, "Spot - Storage Warehouse (Again)"));
        Spot(g, "Examine - Wrecked Crane (B)", new Vector3(131.3f, 1.5f, 34f), new Vector3(16f, 3f, 9f),
             QE(3, 3, "Spot - Loading Dock", QuestDialogue.Action.CompleteObjective, "inspect_platform"),
             QE(3, 999, "Spot - Loading Dock (Again)"));
    }

    static void Spot(Transform g, string name, Vector3 centre, Vector3 size, params QuestDialogue.Entry[] entries)
    {
        var go = new GameObject(name);
        go.transform.SetParent(g, false);
        go.transform.localPosition = centre;
        var box = go.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = size;
        go.AddComponent<NPCDialogueTrigger>();
        go.AddComponent<QuestDialogue>().entries = new List<QuestDialogue.Entry>(entries);
    }

    /// <summary>Objects hidden from stage 5 on (the east gate and its barricade open for the party).</summary>
    static void OpensAtStage5(Transform parent, string name, params GameObject[] targets)
    {
        var p = new GameObject(name).AddComponent<QuestPresence>();
        p.transform.SetParent(parent, false);
        p.when = QC(5, 999);
        p.alsoWhen = new QuestCondition();
        p.hideWhileMet = true;
        p.targets = new List<GameObject>(targets);
    }
}
