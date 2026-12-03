using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Phase 3 of Jernborough: the main quest "The Missing Shipment" (id missing_shipment).
/// The quest, its talks and Ivar's intelligence summary are ASSETS made once (Assets/Data/Quests, Assets/Data/Dialogues/
/// Quests/The Missing Shipment, Assets/Data/Memories): edit them freely, the builder never overwrites them.
/// The scene side (who says what, the investigation spots, the east gate opening) is built with the parts it belongs to.
///
/// Stages: 0 see_mayor, 1 board_train (both come with the trip, phase 4) - 2 meet_supervisor - 3 inspect_storage,
/// inspect_platform, talk_guards (any order) - 4 report_supervisor - 5 locate_hideout (the east gate opens).
/// </summary>
public static partial class JernboroughBuilder
{
    const string QuestPath = "Assets/Data/Quests/The Missing Shipment.asset";
    const string QDlgDir = "Assets/Data/Dialogues/Quests/The Missing Shipment/";
    const string IntelPath = "Assets/Data/Memories/Clue - The Jernborough Attack.asset";

    static QuestData _quest;
    static MemoryEntry _intel;

    // ---------------------------------------------------------------------------------------------------- assets (made once)

    static void EnsureQuestAssets()
    {
        Directory.CreateDirectory(QDlgDir);
        _quest = AssetDatabase.LoadAssetAtPath<QuestData>(QuestPath);
        if (_quest == null)
        {
            _quest = ScriptableObject.CreateInstance<QuestData>();
            _quest.id = "missing_shipment";
            _quest.kind = QuestKind.Main;
            _quest.title = new LocalizedText("The Missing Shipment", "A Carga Desaparecida");
            _quest.description = new LocalizedText(
                "Part of the supplies meant for Kirkestrand never arrived. The Jernrail is the only safe supply route between the city and the outposts and villages beyond it, so the mayor sends Mads and his squad to Jernborough to find out what happened, and whether the railway itself is under threat.",
                "Parte dos suprimentos destinados a Kirkestrand nunca chegou. A Jernrail é a única rota segura de abastecimento entre a cidade e os postos e vilas além dela, por isso o prefeito envia Mads e seu esquadrão a Jernborough para descobrir o que aconteceu e se a própria ferrovia está ameaçada.");
            _quest.stages = new List<QuestStage>
            {
                Stage("", "", Obj("see_mayor", "Hear the mayor out at the Town Hall.", "Ouça o prefeito na Prefeitura.")),
                Stage("", "", Obj("board_train", "Take the train to Jernborough.", "Pegue o trem para Jernborough.")),
                Stage("", "", Obj("meet_supervisor", "Find the loading supervisor at Jernborough station.", "Encontre o supervisor de carregamento na estação de Jernborough.")),
                Stage("Investigate the Station", "Investigue a Estação",
                      Obj("inspect_storage", "Examine the storage warehouse.", "Examine o depósito de suprimentos."),
                      Obj("inspect_platform", "Examine the damaged loading equipment.", "Examine os equipamentos de carregamento danificados."),
                      Obj("talk_guards", "Talk to the guards at the security post.", "Converse com os guardas do posto de segurança.")),
                Stage("", "", Obj("report_supervisor", "Report your findings to the supervisor.", "Relate ao supervisor o que descobriu.")),
                Stage("", "", Obj("locate_hideout", "Locate the invaders' hideout (the old service road, east of the station).", "Localize o esconderijo dos invasores (a antiga estrada de serviço, a leste da estação).")),
            };
            AssetDatabase.CreateAsset(_quest, QuestPath);
        }

        _intel = AssetDatabase.LoadAssetAtPath<MemoryEntry>(IntelPath);
        if (_intel == null)
        {
            _intel = ScriptableObject.CreateInstance<MemoryEntry>();
            _intel.id = "clue_jernborough_attack";
            _intel.kind = MemoryEntry.Kind.Clue;
            _intel.title = new LocalizedText("The Jernborough Attack", "O Ataque em Jernborough");
            _intel.source = new LocalizedText("Investigation at Jernborough station", "Investigação na estação de Jernborough");
            _intel.notes = "Intelligence summary of The Missing Shipment (user's script, section 6). Learned when Mads reports to the supervisor.";
            _intel.text = new LocalizedText(
                "CONFIRMED FACTS\n" +
                "- The station was attacked by an unknown group of armed men.\n" +
                "- They stole specific industrial materials.\n" +
                "- Those supplies could be used to equip and maintain an armed force.\n" +
                "- They also damaged equipment to stop the loading operations for a while.\n" +
                "- The attack was coordinated, but carried out by a fairly small group.\n" +
                "- They used wagons to take the materials away.\n" +
                "- An old service road leads to abandoned storage buildings that could serve as a hideout.\n\n" +
                "OPEN QUESTIONS\n" +
                "- Who the invaders are.\n" +
                "- Who organised the attack.\n" +
                "- Where they came from.\n" +
                "- What exactly the stolen materials are for.\n" +
                "- Whether more operations against the railway are planned.",
                "FATOS CONFIRMADOS\n" +
                "- A estação foi atacada por um grupo desconhecido de homens armados.\n" +
                "- Eles roubaram materiais industriais específicos.\n" +
                "- Esses suprimentos poderiam equipar e manter uma força armada.\n" +
                "- Também danificaram equipamentos para interromper as operações de carregamento por um tempo.\n" +
                "- O ataque foi coordenado, mas executado por um grupo relativamente pequeno.\n" +
                "- Usaram carroças para levar os materiais.\n" +
                "- Uma antiga estrada de serviço leva a armazéns abandonados que podem servir de esconderijo.\n\n" +
                "PERGUNTAS EM ABERTO\n" +
                "- Quem são os invasores.\n" +
                "- Quem organizou o ataque.\n" +
                "- De onde vieram.\n" +
                "- Qual é a finalidade exata dos materiais roubados.\n" +
                "- Se há outras operações planejadas contra a ferrovia.");
            AssetDatabase.CreateAsset(_intel, IntelPath);
        }

        // ---- the talks (the user's script; PT translations; a few short repeat lines added)
        Dlg("Supervisor - Arrival",
            Ln("Supervisor", "Captain Ræv? The mayor informed me you would be arriving.", "Capitão Ræv? O prefeito me avisou que o senhor chegaria."),
            Ln("Mads", "That's right. He asked us to look into the missing shipment.", "Isso mesmo. Ele nos pediu para investigar a carga desaparecida."),
            Ln("Supervisor", "Then I'm afraid you have quite a mess to deal with. We were attacked a few days ago.", "Então receio que vocês tenham uma bela confusão pela frente. Fomos atacados há alguns dias."),
            Ln("Mads", "Attacked? By whom?", "Atacados? Por quem?"),
            Ln("Supervisor", "We don't know. A group of armed men broke into the storage facilities, took several supplies and damaged part of our loading equipment.", "Não sabemos. Um grupo de homens armados invadiu os depósitos, levou vários suprimentos e danificou parte dos nossos equipamentos de carregamento."),
            Ln("Mads", "How many men?", "Quantos homens?"),
            Ln("Supervisor", "Hard to say. The guards who encountered them couldn't give an exact number. They moved quickly, and they knew where to go.", "Difícil dizer. Os guardas que os enfrentaram não souberam dar um número exato. Eles se moviam rápido e sabiam para onde ir."),
            Ln("Mads", "And the supplies?", "E os suprimentos?"),
            Ln("Supervisor", "Several materials were taken. Enough to disrupt our loading schedule. We managed to resume some operations, but the shipment to Kirkestrand had already been delayed.", "Levaram vários materiais. O bastante para atrapalhar nosso cronograma de carregamento. Conseguimos retomar parte das operações, mas a carga para Kirkestrand já tinha atrasado."),
            Ln("Mads", "Did anyone recognize the attackers?", "Alguém reconheceu os atacantes?"),
            Ln("Supervisor", "No. They were strangers. We have no idea who they were or where they came from.", "Não. Eram desconhecidos. Não fazemos ideia de quem eram nem de onde vieram."),
            Ln("Mads", "Then we'll take a look around. I want to know exactly what they did here.", "Então vamos dar uma olhada por aí. Quero saber exatamente o que fizeram aqui."),
            Ln("Supervisor", "Of course. I'll make sure the workers and guards cooperate.", "Claro. Vou garantir que os trabalhadores e os guardas cooperem."));
        Dlg("Supervisor - Investigating",
            Ln("Supervisor", "The storage warehouse is north of the tracks. The damaged cranes are on the loading dock past the platform, and the guards who fought them are at the east post.", "O depósito fica ao norte dos trilhos. Os guindastes danificados estão na doca de carregamento, depois da plataforma, e os guardas que enfrentaram os invasores estão no posto leste."));
        Dlg("Supervisor - Report",
            Ln("Mads", "Your attackers weren't ordinary thieves. They knew what they wanted, and they knew how to get it.", "Seus atacantes não eram ladrões comuns. Sabiam o que queriam e sabiam como conseguir."),
            Ln("Supervisor", "That's what the guards told me. They barely had time to react.", "Foi o que os guardas me disseram. Mal tiveram tempo de reagir."),
            Ln("Mads", "They left with the supplies using wagons. One of your guards mentioned an old service road.", "Eles fugiram com os suprimentos em carroças. Um dos seus guardas mencionou uma antiga estrada de serviço."),
            Ln("Supervisor", "Yes. There's an old route east of the facilities. It used to serve some storage buildings outside the main complex.", "Sim. Há uma rota antiga a leste das instalações. Ela atendia alguns armazéns fora do complexo principal."),
            Ln("Mads", "Are those buildings still in use?", "Esses armazéns ainda são usados?"),
            Ln("Supervisor", "Not officially. Most of them were abandoned years ago. I couldn't tell you who might be using them now.", "Não oficialmente. A maioria foi abandonada há anos. Não saberia dizer quem pode estar usando agora."),
            Ln("Mads", "Could a group of men hide stolen supplies there?", "Um grupo de homens poderia esconder suprimentos roubados lá?"),
            Ln("Supervisor", "It's possible. The buildings are isolated, and the road is still accessible to wagons.", "É possível. Os armazéns são isolados, e a estrada ainda dá passagem para carroças."),
            Ln("Mads", "Then that's where we'll look.", "Então é lá que vamos procurar."));
        Dlg("Supervisor - The Road East",
            Ln("Supervisor", "The old service road starts at the east gate. I've told the guards to let you through. Be careful out there, Captain.", "A antiga estrada de serviço começa no portão leste. Avisei os guardas para deixarem vocês passarem. Tenha cuidado lá fora, Capitão."));

        Dlg("Spot - Storage Warehouse",
            Ln("Ivar", "They didn't take everything.", "Eles não levaram tudo."),
            Ln("Mads", "No. Whoever did this knew what they were looking for.", "Não. Quem fez isso sabia o que estava procurando."),
            Ln("Ivar", "You think they came here with a list?", "Acha que vieram com uma lista?"),
            Ln("Mads", "Wouldn't surprise me. Take a good look around. I want to know what else is missing.", "Não me surpreenderia. Dê uma boa olhada por aí. Quero saber o que mais está faltando."));
        Dlg("Spot - Storage Warehouse (Again)",
            Ln("Mads", "Tools, metal parts, supplies... enough to equip an armed band and keep it going.", "Ferramentas, peças de metal, suprimentos... o bastante para equipar um bando armado e mantê-lo de pé."));
        Dlg("Spot - Loading Dock",
            Ln("Ingrid", "They could have done a lot more damage if that was what they wanted.", "Eles poderiam ter causado muito mais estrago, se fosse isso que quisessem."),
            Ln("Mads", "Exactly. They damaged what they needed to and left the rest alone.", "Exatamente. Danificaram o que precisavam e deixaram o resto em paz."),
            Ln("Ingrid", "So they weren't trying to bring the whole place down.", "Então não estavam tentando pôr o lugar todo abaixo."),
            Ln("Mads", "No. They wanted to stop the loading operations. Nothing more.", "Não. Queriam parar as operações de carregamento. Nada mais."));
        Dlg("Spot - Loading Dock (Again)",
            Ln("Ingrid", "The rails and the train weren't even touched. Only the cranes.", "Nem tocaram nos trilhos nem no trem. Só nos guindastes."));
        Dlg("Guard - Security Post",
            Ln("Mads", "Tell me what happened when they attacked.", "Me conte o que aconteceu quando atacaram."),
            Ln("Guard", "There weren't many of them, Captain. At least, not from what we could see.", "Não eram muitos, Capitão. Pelo menos, não pelo que conseguimos ver."),
            Ln("Mads", "And yet they managed to get away with the supplies.", "E ainda assim conseguiram fugir com os suprimentos."),
            Ln("Guard", "They knew where to strike. We couldn't cover every entrance, and by the time we realized what they were after, they were already loading the wagons.", "Eles sabiam onde atacar. Não conseguimos cobrir todas as entradas, e quando percebemos o que queriam, já estavam carregando as carroças."),
            Ln("Mads", "Which way did they go?", "Para onde foram?"),
            Ln("Guard", "East, through the old service road. We couldn't pursue them. We had wounded men to tend to, and the loading facilities were still exposed.", "Para o leste, pela antiga estrada de serviço. Não conseguimos persegui-los. Tínhamos feridos para cuidar, e as instalações de carregamento ainda estavam expostas."),
            Ln("Mads", "Did you recognize any of them?", "Reconheceu algum deles?"),
            Ln("Guard", "Not a single one.", "Nem um sequer."));
        Dlg("Guard - Security Post (Again)",
            Ln("Guard", "No symbols, no uniforms. Just men who knew what they were doing.", "Nenhum símbolo, nenhum uniforme. Só homens que sabiam o que estavam fazendo."));
        Dlg("Gate Guard - Closed",
            Ln("Gate Guard", "The gate stays shut. Supervisor's orders, after what happened.", "O portão fica fechado. Ordens do supervisor, depois do que aconteceu."));
        Dlg("Gate Guard - Open",
            Ln("Gate Guard", "The supervisor says you're heading east. Mind the mud, the wagons churned that road to pieces.", "O supervisor disse que vocês vão para o leste. Cuidado com a lama, as carroças deixaram aquela estrada em pedaços."));

        Dlg("Mads - Station",
            Ln("Mads", "The supervisor should be right here, by the station office. Let's hear what he has to say.", "O supervisor deve estar bem aqui, perto do escritório da estação. Vamos ouvir o que ele tem a dizer."));
        Dlg("Mads - Investigation",
            Ln("Mads", "The warehouse, the loading dock and the security post. Let's see what each of them tells us.", "O depósito, a doca de carregamento e o posto de segurança. Vamos ver o que cada um tem a nos dizer."));
        Dlg("Mads - Report",
            Ln("Mads", "We've seen enough. Let's tell the supervisor what we found.", "Já vimos o bastante. Vamos contar ao supervisor o que descobrimos."));
        Dlg("Mads - East",
            Ln("Mads", "East, then. Let's find out where those wagons went.", "Para o leste, então. Vamos descobrir para onde foram aquelas carroças."));
        Dlg("Ingrid - Jernborough",
            Ln("Ingrid", "Keep your eyes open. Whoever did this may still have someone watching the station.", "Fique de olhos abertos. Quem fez isso ainda pode ter alguém de olho na estação."));
        Dlg("Gunnar - Jernborough",
            Ln("Gunnar", "Armed men walk into a rail yard, take what they like, and nobody saw a thing. Lovely.", "Homens armados entram num pátio ferroviário, levam o que querem e ninguém viu nada. Que beleza."));
        AssetDatabase.SaveAssets();
        GameDatabaseUpdater.Refresh();   // the codex and saves find the new quest and memory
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
