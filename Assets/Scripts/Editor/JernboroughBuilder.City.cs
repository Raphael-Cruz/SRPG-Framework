using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// "The Missing Shipment" outside Jernborough (phase 4):
///   - Kirkestrand: two days into "A Day Off", Mads says the mayor sent for them (ends A Day Off; its follow-up, this
///     quest, starts); stage 0 = the trip to the mayor's office (QuestSceneVisit), Mads' "see you in the War Room" after;
///   - MayorOffice: a second cutscene, "Cutscene - The Missing Shipment" (the mayor's briefing);
///   - the quest travels: DEPART in the War Room's codex takes the train to Jernborough (ExpeditionTrip), the conductor
///     by the train takes the party home.
/// Everything is made only if it is missing: edit the talks, the cutscene and the quest fields freely afterwards.
/// </summary>
public static partial class JernboroughBuilder
{
    const string DayOffPath = "Assets/Data/Quests/A Day Off.asset";
    const string CityVisitName = "The Missing Shipment - Visit";
    const string MayorCutsceneName = "Cutscene - The Missing Shipment";

    [MenuItem("Tools/SRPG/Jernborough/Wire City and Mayor (quest start, trip)")]
    public static void WireCity()
    {
        EnsureQuestAssets();
        EnsureTripAssets();
        WireMayorOffice();
        WireKirkestrand();
    }

    /// <summary>City talks, the mayor's briefing, the conductor; the quest's travel fields; A Day Off leads to it.</summary>
    static void EnsureTripAssets()
    {
        Dlg("Mads - The Mayor Is Ready",
            Ln("Mads", "Ivar, there you are. The mayor has sent for us.", "Ivar, aí está você. O prefeito mandou nos chamar."),
            Ln("Ivar", "Already? I was starting to like the days off.", "Já? Eu estava começando a gostar das folgas."),
            Ln("Mads", "So was I. Something is wrong with the supply train. Come, he's waiting for us at the Town Hall.", "Eu também. Há algo errado com o trem de suprimentos. Venha, ele está nos esperando na Prefeitura."));
        Dlg("Office - The Missing Shipment",
            Ln("Mayor", "Mads, Ivar. Thank you for coming. I'm afraid your rest is over sooner than I hoped.", "Mads, Ivar. Obrigado por virem. Receio que o descanso de vocês tenha acabado antes do que eu esperava."),
            Ln("Mads", "What happened?", "O que aconteceu?"),
            Ln("Mayor", "Part of the supplies meant for us never arrived on the last train. Jernborough sent far less than was promised.", "Parte dos suprimentos destinados a nós não chegou no último trem. Jernborough enviou muito menos do que o prometido."),
            Ln("Mads", "Delays happen.", "Atrasos acontecem."),
            Ln("Mayor", "Not like this. The train and the Jernrail are the only safe supply route between this city and the outposts and villages beyond it.", "Não assim. O trem e a Jernrail são a única rota segura de suprimentos entre esta cidade e os postos e vilas além dela."),
            Ln("Ivar", "Can't the merchants bring what's missing?", "Os comerciantes não podem trazer o que falta?"),
            Ln("Mayor", "Some try, with their own wagons. But those roads are far too dangerous, and too many of them never arrive. That is why the train must keep running, and running well.", "Alguns tentam, com suas próprias carroças. Mas essas estradas são perigosas demais, e muitos nunca chegam. Por isso o trem precisa continuar funcionando, e funcionando bem."),
            Ln("Mayor", "I want you to go to Jernborough. Find out what happened to the supplies, and whether anything threatens the railway itself.", "Quero que vocês vão a Jernborough. Descubram o que aconteceu com os suprimentos e se existe alguma ameaça à própria ferrovia."),
            Ln("Mayor", "The supervisor in charge of the loading there keeps the cargo and the shipping records. I have written to him. He will cooperate with you.", "O supervisor responsável pelo carregamento de lá cuida das cargas e dos registros de embarque. Já escrevi para ele. Ele vai cooperar com vocês."),
            Ln("Mads", "We'll take the next train out.", "Pegaremos o próximo trem."),
            Ln("Mayor", "Good. And be careful, Captain. Whoever dares to touch the Jernrail will not hesitate to touch you.", "Ótimo. E tenha cuidado, capitão. Quem ousa mexer com a Jernrail não vai hesitar em mexer com vocês."));
        Dlg("Mads - Before the Train",
            Ln("Mads", "You heard him. Get your things in order and say your goodbyes, if you have any to say.", "Você ouviu. Arrume suas coisas e se despeça de quem precisar."),
            Ln("Mads", "When you're ready, come to the War Room. We'll plan the trip there and take the train to Jernborough.", "Quando estiver pronto, venha ao War Room. Planejamos a viagem lá e pegamos o trem para Jernborough."));
        Dlg("Mads - To the War Room",
            Ln("Mads", "The War Room, Ivar. We plan the trip there, then it's the train to Jernborough.", "O War Room, Ivar. Planejamos a viagem lá, e depois é o trem para Jernborough."));
        Dlg("Conductor - Train Home",
            Ln("Conductor", "The train back to Kirkestrand is waiting on Track 1. Say the word and we leave.", "O trem de volta para Kirkestrand está esperando na Linha 1. É só dizer e partimos."));

        if (string.IsNullOrEmpty(_quest.travelScene))
        {
            _quest.deployable = true;
            _quest.deployFromStage = 1;
            _quest.deployObjectives = new List<string> { "board_train" };
            _quest.travelScene = "Jernborough";
            _quest.travelSpawn = "SpawnPoint";
            _quest.daysAway = 2;
            EditorUtility.SetDirty(_quest);
        }
        var dayOff = AssetDatabase.LoadAssetAtPath<QuestData>(DayOffPath);
        if (dayOff != null && dayOff.followUp == null)
        {
            dayOff.followUp = _quest;                                     // Mads' call ends it: the mission starts
            if (dayOff.stages.Count > 0) dayOff.stages[0].endsWith = "wait_mads";   // only Mads' call ends it (exploring / side quests are optional)
            EditorUtility.SetDirty(dayOff);
        }
        AssetDatabase.SaveAssets();
    }

    /// <summary>The mayor's office gets its second cutscene (a copy of the first one's camera and spots, the briefing).</summary>
    static void WireMayorOffice()
    {
        const string path = "Assets/Scenes/MayorOffice.unity";
        Scene s = SceneManager.GetSceneByPath(path);
        bool opened = !s.isLoaded;
        if (opened) s = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        VisitCutscene first = null, mine = null;
        foreach (GameObject r in s.GetRootGameObjects())
            foreach (VisitCutscene c in r.GetComponentsInChildren<VisitCutscene>(true))
            {
                if (c.name == MayorCutsceneName) mine = c;
                else if (first == null) first = c;
            }
        if (mine == null && first != null)
        {
            GameObject copy = Object.Instantiate(first.gameObject, first.transform.parent);
            copy.name = MayorCutsceneName;
            mine = copy.GetComponent<VisitCutscene>();
            mine.dialogue = new List<PostVictoryScene.Part> { new PostVictoryScene.Part { dialogue = D("Office - The Missing Shipment") } };
            EditorSceneManager.MarkSceneDirty(s);
            Debug.Log("[JernboroughBuilder] MayorOffice: added '" + MayorCutsceneName + "'.");
        }
        if (first == null) Debug.LogWarning("[JernboroughBuilder] MayorOffice has no VisitCutscene to copy (run Tools > SRPG > Mayor's Office > Build Scene).");
        if (opened) { EditorSceneManager.SaveScene(s); EditorSceneManager.CloseScene(s, true); }
    }

    /// <summary>Kirkestrand: Mads' call (A Day Off, two days in) and the trip to the mayor (stage 0).</summary>
    static void WireKirkestrand()
    {
        const string path = "Assets/Scenes/Kirkestrand.unity";
        Scene s = SceneManager.GetSceneByPath(path);
        bool opened = !s.isLoaded;
        if (opened) s = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        var dayOff = AssetDatabase.LoadAssetAtPath<QuestData>(DayOffPath);
        bool changed = false;

        // the Mads who talks during A Day Off (the one with the "Day Off" talks)
        QuestDialogue mads = null; QuestSceneVisit reportVisit = null; Transform questWorld = null;
        foreach (GameObject r in s.GetRootGameObjects())
        {
            if (r.name == "QuestWorld") questWorld = r.transform;
            foreach (QuestDialogue qd in r.GetComponentsInChildren<QuestDialogue>(true))
                foreach (QuestDialogue.Entry e in qd.entries)
                    if (e != null && e.dialogue != null && e.dialogue.name == "Mads - Day Off") mads = qd;
            foreach (QuestSceneVisit v in r.GetComponentsInChildren<QuestSceneVisit>(true))
                if (v.scene == "MayorOffice" && v.name != CityVisitName) reportVisit = v;
        }
        if (mads == null) Debug.LogWarning("[JernboroughBuilder] Kirkestrand: Mads' Day Off talk not found - his call to the mayor was not added.");
        else if (!mads.entries.Exists(e => e != null && e.dialogue != null && e.dialogue.name == "Mads - The Mayor Is Ready"))
        {
            mads.entries.InsertRange(0, new[]
            {
                new QuestDialogue.Entry { when = new QuestCondition { quest = dayOff, fromStage = 0, toStage = 0, afterDays = 2 }, alsoWhen = new QuestCondition(),
                                          dialogue = D("Mads - The Mayor Is Ready"), action = QuestDialogue.Action.CompleteObjective, objectiveId = "wait_mads" },
                new QuestDialogue.Entry { when = QC(1, 1), alsoWhen = new QuestCondition(), dialogue = D("Mads - To the War Room") },
            });
            EditorUtility.SetDirty(mads);
            changed = true;
        }

        if (questWorld != null && questWorld.Find(CityVisitName) == null)
        {
            var go = new GameObject(CityVisitName);
            go.transform.SetParent(questWorld, false);
            var v = go.AddComponent<QuestSceneVisit>();
            v.quest = _quest; v.stage = 0; v.scene = "MayorOffice"; v.cutscene = MayorCutsceneName;
            v.returnPoint = reportVisit != null ? reportVisit.returnPoint : null;
            v.afterTalk = D("Mads - Before the Train");
            v.objective = "see_mayor";
            changed = true;
        }
        if (changed) { EditorSceneManager.MarkSceneDirty(s); Debug.Log("[JernboroughBuilder] Kirkestrand: Mads' call and the mayor's visit added (save the scene)."); }
        if (opened) { EditorSceneManager.SaveScene(s); EditorSceneManager.CloseScene(s, true); }
    }

    /// <summary>Jernborough: the conductor by the train takes the party home (TrainHome).</summary>
    static void BuildTrainHome(Transform g)
    {
        var c = Npc(g, "JB_OldWorker", "Conductor", new Vector3(18.5f, PlatformH, 35.9f), 160f);
        if (c == null) return;
        Talk(c, 2.2f, QE(-1, 999, "Conductor - Train Home"));
        c.transform.Find("Talk").gameObject.AddComponent<TrainHome>();
    }
}
