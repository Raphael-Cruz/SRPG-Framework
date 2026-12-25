// Jernborough - the investigation of "The Missing Shipment" (user's Mission Design Document, 2026-12-22): journal
// entries, interviews, connections, routes and talks, EN + PT. Everything becomes ASSETS (Assets/Resources/Investigation
// and Assets/Data/Dialogues/Quests/The Missing Shipment). The menu only makes what is missing: assets edited by hand stay.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static partial class JernboroughBuilder
{
    const string CaseDir = "Assets/Resources/Investigation";
    const string ClueDir = CaseDir + "/Clues";
    const string InterviewDir = CaseDir + "/Interviews";
    const string CasePath = CaseDir + "/Case - The Jernborough Raid.asset";
    const string CaseId = "jernborough";

    static bool _mOverwrite;

    [MenuItem("Tools/SRPG/Jernborough v2/Mission/1. Content (makes only what is missing)")]
    public static void MissionContentMenu() { Debug.Log("[Jernborough] " + MissionContent(false)); }

    /// <summary>overwrite = write every text again (loses edits made by hand in the assets).</summary>
    public static string MissionContent(bool overwrite)
    {
        _mOverwrite = overwrite;
        foreach (string d in new[] { ClueDir, InterviewDir, QDlgDir }) Directory.CreateDirectory(d);
        AssetDatabase.Refresh();
        EnsureQuestAssets();
        _speakers.Clear();
        MClues();
        MCase();
        AnalysisContent();
        MWarehouse(); MGuards(); MWorkshop(); MStreet(); MParty(); MAftermath();
        AssetDatabase.SaveAssets();
        GameDatabaseUpdater.Refresh();
        return "mission content: " + AssetDatabase.FindAssets("t:ClueData", new[] { ClueDir }).Length + " entries, " +
               AssetDatabase.FindAssets("t:InterviewData", new[] { InterviewDir }).Length + " interviews";
    }

    // =====================================================================================================  helpers

    static LocalizedText Tx(string en, string pt) => new LocalizedText(en, pt);

    static T MAsset<T>(string path, out bool write) where T : ScriptableObject
    {
        var a = AssetDatabase.LoadAssetAtPath<T>(path);
        write = a == null || _mOverwrite;
        if (a == null) { a = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(a, path); }
        if (write) EditorUtility.SetDirty(a);
        return a;
    }

    static ClueData V2ClueAsset(string id) => AssetDatabase.LoadAssetAtPath<ClueData>(ClueDir + "/Clue - " + id + ".asset");

    static void C(string id, ClueData.Category cat, ClueData.Place place, string tEn, string tPt, string srcEn, string srcPt, string en, string pt, string gEn = "", string gPt = "")
    {
        var c = MAsset<ClueData>(ClueDir + "/Clue - " + id + ".asset", out bool write);
        if (!write) return;
        c.id = id; c.category = cat; c.place = place;
        c.title = Tx(tEn, tPt); c.source = Tx(srcEn, srcPt); c.text = Tx(en, pt); c.thought = Tx(gEn, gPt);
    }

    // who speaks: id -> name (EN, PT). The id is also the NPC's object name in the scene.
    static readonly Dictionary<string, LocalizedText> MNames = new Dictionary<string, LocalizedText>
    {
        ["Warehouse Supervisor"] = Tx("Warehouse Supervisor", "Encarregado do Armazém"),
        ["Eirik"] = Tx("Eirik", "Eirik"),
        ["Voss"] = Tx("Torvald Voss", "Torvald Voss"),
        ["Cedric"] = Tx("Cedric", "Cedric"),
        ["Station Watchman"] = Tx("Guard", "Guarda"),
        ["Foreman"] = Tx("Workshop Foreman", "Mestre da Oficina"),
        ["Mayinar"] = Tx("Mayinar", "Mayinar"),
        ["Apprentice"] = Tx("Apprentice", "Aprendiz"),
        ["Senior Mechanic"] = Tx("Senior Mechanic", "Mecânico Veterano"),
        ["Liv"] = Tx("Liv", "Liv"),
        ["Haldor"] = Tx("Haldor", "Haldor"),
        ["Solveig"] = Tx("Solveig", "Solveig"),
        ["Raider"] = Tx("Raider", "Invasor"),
    };

    static DialogueLine N(string who, string en, string pt)
    {
        var name = MNames[who];
        return new DialogueLine { speakerID = who, speakerName = name.en, localizedSpeakerName = name, displayTime = 3f, voiceVolume = 1f, localizedText = Tx(en, pt) };
    }

    /// <summary>Gunnar while the PLAYER is Gunnar: his line goes in the player's box.</summary>
    static DialogueLine G(string en, string pt) { var l = Ln("Gunnar", en, pt); l.isPlayer = true; return l; }

    static List<DialogueLine> Lines(params DialogueLine[] l) => new List<DialogueLine>(l);

    static DialogueSequence MTalk(string name, List<DialogueLine> first, params DialogueLine[] again)
    {
        var d = MAsset<DialogueSequence>(QDlgDir + name + ".asset", out bool write);
        if (write) { d.firstTimeLines = first; d.randomRepeatedLines = new List<DialogueLine>(again); }
        return d;
    }

    static InterviewData.Question Q(string en, string pt, params DialogueLine[] answer)
    {
        var q = new InterviewData.Question { label = Tx(en, pt) };
        q.lines.Add(G(en, pt));
        q.lines.AddRange(answer);
        return q;
    }

    static InterviewData.Subject Sub(string id, string clue, InterviewData.Question first, params InterviewData.Question[] follow) =>
        new InterviewData.Subject { id = id, clue = string.IsNullOrEmpty(clue) ? null : V2ClueAsset(clue), first = first, followUps = new List<InterviewData.Question>(follow) };

    static void MInterview(string id, string who, params InterviewData.Subject[] subjects)
    {
        var v = MAsset<InterviewData>(InterviewDir + "/Interview - " + who + ".asset", out bool write);
        if (!write) return;
        v.id = id; v.witness = MNames[who]; v.subjects = new List<InterviewData.Subject>(subjects);
    }

    // =====================================================================================================  journal entries

    static void MClues()
    {
        const ClueData.Category E = ClueData.Category.Testimony, X = ClueData.Category.Context, O = ClueData.Category.Evidence;
        const ClueData.Place W = ClueData.Place.Warehouse, S = ClueData.Place.GuardStation, R = ClueData.Place.Workshop, D = ClueData.Place.Street;
        const string sEn = "Warehouse Supervisor", sPt = "Encarregado do Armazém", fEn = "Workshop Foreman", fPt = "Mestre da Oficina";
        const string hereEn = "Examined on site", herePt = "Examinado no local";

        // ---- A. warehouse
        C("missing_supplies", E, W, "The Missing Supplies", "Os Suprimentos Roubados", sEn, sPt,
          "The raiders took food, medical supplies and lamp oil, and left other valuable goods behind.",
          "Os invasores levaram comida, remédios e óleo de lamparina, e deixaram para trás outras mercadorias de valor.",
          "Whoever did this wasn't thinking about what it would sell for.", "Quem fez isso não estava pensando em revender.");
        C("untouched_cargo", E, W, "The Untouched Cargo", "A Carga Ignorada", sEn, sPt,
          "Weapons, iron fittings and mechanical parts were left in the warehouse, even though the raiders could reach them.",
          "Armas, ferragens e peças mecânicas ficaram no armazém, mesmo estando ao alcance dos invasores.",
          "You don't walk past a crate of weapons by accident.", "Ninguém passa por um caixote de armas sem querer.");
        C("controlled_access", E, W, "Controlled Access", "Acesso Restrito", sEn, sPt,
          "The warehouse was always locked after the last shift. Several employees and the station office have keys.",
          "O armazém era sempre trancado depois do último turno. Vários funcionários e o escritório da estação têm a chave.",
          "Plenty of keys. That proves nothing on its own.", "É chave demais por aí. Mas isso, sozinho, não prova nada.");
        C("unobserved_intrusion", E, W, "An Unobserved Intrusion", "Uma Invasão Sem Testemunhas", sEn, sPt,
          "The warehouse was found open the next morning. Nobody reported seeing the break-in, and every railway worker knew the loading schedule.",
          "O armazém foi encontrado aberto na manhã seguinte. Ninguém disse ter visto a invasão, e qualquer funcionário da ferrovia conhecia os horários de carga.",
          "Either they watched this place for days, or they talked to someone who works here.", "Ou vigiaram o lugar por dias, ou conversaram com alguém daqui.");
        C("eirik_inventory", X, W, "Eirik: The Inventory", "Eirik: O Estoque", "Eirik", "Eirik",
          "Food, medicine and oil were kept in different sections. Whoever took them had to know where to look.",
          "Comida, remédio e óleo ficavam em seções diferentes. Quem levou tinha que saber onde procurar.");
        C("eirik_cargo", X, W, "Eirik: What Was Left", "Eirik: O Que Sobrou", "Eirik", "Eirik",
          "Some of the crates left behind were worth more than the provisions that were taken.",
          "Alguns caixotes que ficaram valiam mais do que os mantimentos que levaram.");
        C("eirik_doors", X, W, "Eirik: The Side Doors", "Eirik: As Portas Laterais", "Eirik", "Eirik",
          "The supervisor checks the main entrance, but the loading crew closes the side doors.",
          "O encarregado confere a entrada principal, mas quem fecha as portas laterais é a equipe de carga.");
        C("empty_shelves", O, W, "The Empty Shelves", "As Prateleiras Vazias", hereEn, herePt,
          "Several sections were emptied. The missing crates belonged to different categories, but the rest of the stock was barely disturbed.",
          "Várias seções foram esvaziadas. Os caixotes que faltam eram de categorias diferentes, mas o resto do estoque quase não foi mexido.",
          "No mess. They weren't searching.", "Nada revirado. Não estavam procurando.");
        C("untouched_crates", O, W, "The Untouched Crates", "Os Caixotes Intactos", hereEn, herePt,
          "Crates of weapons, iron fittings and mechanical parts, still sealed, within arm's reach of the stolen provisions.",
          "Caixotes de armas, ferragens e peças mecânicas, ainda lacrados, a um braço de distância dos mantimentos roubados.",
          "They were standing right here.", "Eles estiveram bem aqui, do lado.");
        C("cut_padlock", O, W, "The Cut Padlock", "O Cadeado Cortado", hereEn, herePt,
          "The warehouse padlock was cut clean through. There are no signs of force on the door itself.",
          "O cadeado do armazém foi cortado de uma vez só. A porta em si não tem marcas de arrombamento.",
          "The right tool, and a steady hand.", "Ferramenta certa e mão firme.");

        // ---- B. guard station
        C("delayed_response", E, S, "A Delayed Response", "Uma Resposta Atrasada", "Torvald Voss", "Torvald Voss",
          "The guards did not all respond to the alarm at once. By the time they reached the warehouse, the raiders were already leaving.",
          "Os guardas não reagiram ao alarme ao mesmo tempo. Quando chegaram ao armazém, os invasores já estavam indo embora.",
          "Slow, and every man for himself.", "Devagar, e cada um por si.");
        C("unverified_positions", E, S, "Unverified Positions", "Posições Não Confirmadas", "Torvald Voss", "Torvald Voss",
          "Voss says there were guards assigned to the eastern exit, but he can't confirm that all of them stayed at their posts.",
          "Voss diz que havia guardas escalados para a saída leste, mas não consegue confirmar se todos ficaram nos seus postos.",
          "He chose his words carefully there.", "Ele escolheu bem as palavras nessa hora.");
        C("familiar_movement", E, S, "Familiar Movement", "Como Quem Conhece o Lugar", "Torvald Voss", "Torvald Voss",
          "The raiders crossed the rail yard without hesitating and avoided fighting the guards.",
          "Os invasores atravessaram o pátio sem hesitar e evitaram o confronto com os guardas.",
          "In the dark, across all those tracks. I nearly tripped twice in daylight.", "No escuro, no meio de tanto trilho. Eu quase tropecei duas vezes só de andar por aí.");
        C("security_routine", E, S, "Known Security Routine", "Uma Rotina Conhecida", "Torvald Voss", "Torvald Voss",
          "The guards follow a written roster, and any change goes through the station office.",
          "Os guardas seguem uma escala por escrito, e qualquer mudança passa pelo escritório da estação.",
          "So half the station could know who stands where.", "Ou seja, meia estação podia saber quem fica onde.");
        C("cedric_alarm", X, S, "Cedric: The Alarm", "Cedric: O Alarme", "Cedric", "Cedric",
          "Cedric never heard the alarm from his post. He heard shouting first, and everyone moved on their own.",
          "Cedric não ouviu o alarme de onde estava. Primeiro ouviu gritos, e cada um foi para um lado.");
        C("cedric_exit", X, S, "Cedric: The Eastern Exit", "Cedric: A Saída Leste", "Cedric", "Cedric",
          "One of the guards from the eastern exit came running to the warehouse. Cedric can't say where the other one was.",
          "Um dos guardas da saída leste correu para o armazém. Cedric não sabe dizer onde estava o outro.");
        C("cedric_raiders", X, S, "Cedric: The Raiders", "Cedric: Os Invasores", "Cedric", "Cedric",
          "They didn't look lost. Either they knew the yard or they had planned the way out.",
          "Eles não pareciam perdidos. Ou conheciam o pátio, ou já tinham planejado a saída.");
        C("guard_worker", X, S, "Guard: Someone in Workshop Clothes", "Guarda: Alguém com Roupa de Oficina", "Station guard", "Guarda da estação",
          "Earlier that evening, a guard saw someone in workshop clothes near the eastern road. It may have been ordinary work.",
          "No começo daquela noite, um guarda viu alguém com roupa de oficina perto da estrada leste. Pode ter sido só trabalho.");
        C("duty_roster", O, S, "The Duty Roster", "A Escala de Serviço", hereEn, herePt,
          "The roster shows who was at each post on the night of the attack. Two men were assigned to the eastern exit.",
          "A escala mostra quem estava em cada posto na noite do ataque. Dois homens foram designados para a saída leste.",
          "Two names on paper. Paper doesn't stand guard.", "Dois nomes no papel. Papel não monta guarda.");
        C("alarm_bell", O, S, "The Alarm Bell", "O Sino de Alarme", hereEn, herePt,
          "The bell works and nobody tampered with it, but it can't be heard clearly from every part of the station.",
          "O sino funciona e ninguém mexeu nele, mas não dá para ouvir direito em toda a estação.",
          "With a locomotive running, you'd hear nothing at all.", "Com uma locomotiva ligada, não se ouve nada.");
        C("incident_log", O, S, "The Incident Log", "O Livro de Ocorrências", hereEn, herePt,
          "The log records the alarm and the response, but not when each guard left his post.",
          "O livro registra o alarme e a resposta, mas não diz a que horas cada guarda saiu do posto.",
          "The one thing I wanted to read is the one thing nobody wrote.", "Justo o que eu queria ler, ninguém escreveu.");

        // ---- C. workshop
        C("damaged_machinery", E, R, "The Damaged Machinery", "As Máquinas Danificadas", fEn, fPt,
          "The loading crane was put out of action, along with a few smaller mechanisms. The foreman doubts the crane was an accident.",
          "O guindaste de carga foi inutilizado, junto com alguns mecanismos menores. O mestre da oficina duvida que o guindaste tenha sido acidente.",
          "Just enough trouble to stop the work.", "Só o estrago necessário para parar o serviço.");
        C("crane_inspection", E, R, "The Crane's Last Inspection", "A Última Inspeção do Guindaste", fEn, fPt,
          "Mayinar was assigned to the crane earlier that day. Nobody reported a fault before his shift ended.",
          "Mayinar foi designado para o guindaste mais cedo naquele dia. Ninguém relatou defeito antes do fim do turno dele.",
          "Last man on the machine. That makes him unlucky or useful.", "O último a mexer na máquina. Ou é azar, ou é coisa pior.");
        C("workshop_access", E, R, "Workshop Access", "Acesso à Oficina", fEn, fPt,
          "Several employees and the station office have keys. The foreman wasn't the last to leave and can't say who locked up.",
          "Vários funcionários e o escritório da estação têm a chave. O mestre não foi o último a sair e não sabe quem trancou.",
          "Another door, and another long list of keys.", "Mais uma porta, mais uma lista enorme de chaves.");
        C("selective_interference", E, R, "Selective Mechanical Interference", "Sabotagem Seletiva", fEn, fPt,
          "The crane can be stopped by tampering with one small part. Doing it without wrecking the machine takes some knowledge.",
          "Dá para parar o guindaste mexendo em uma única peça pequena. Fazer isso sem destruir a máquina exige algum conhecimento.",
          "They wanted it stopped, not broken.", "Queriam parar a máquina, não quebrar.");
        C("mayinar_statement", X, R, "Mayinar's Statement", "O Depoimento de Mayinar", "Mayinar", "Mayinar",
          "Mayinar inspected the crane that day. He says it was working when he left and that he doesn't remember coming back.",
          "Mayinar inspecionou o guindaste naquele dia. Diz que estava funcionando quando saiu e que não se lembra de ter voltado.");
        C("apprentice_account", X, R, "The Apprentice's Account", "O Relato do Aprendiz", "Apprentice", "Aprendiz",
          "People were working late, and loading crews use the workshop entrance. He saw Mayinar by the crane earlier, and nothing after that.",
          "Tinha gente trabalhando até tarde, e as equipes de carga usam a entrada da oficina. Ele viu Mayinar perto do guindaste mais cedo e depois não viu mais nada.");
        C("mechanic_opinion", X, R, "The Senior Mechanic's Opinion", "A Opinião do Mecânico Veterano", "Senior Mechanic", "Mecânico Veterano",
          "Anyone can smash a machine. Stopping it cleanly takes someone who knows which parts matter.",
          "Quebrar, qualquer um quebra. Parar uma máquina sem estragar é para quem sabe quais peças importam.");
        C("disabled_crane", O, R, "The Disabled Crane", "O Guindaste Inutilizado", hereEn, herePt,
          "The loading crane is out of service. Its frame is intact, but someone tampered with the locking mechanism.",
          "O guindaste de carga está parado. A estrutura está inteira, mas alguém mexeu no mecanismo de trava.",
          "Not a dent on it.", "Nem um amassado.");
        C("displaced_components", O, R, "Displaced Components", "Peças Fora do Lugar", hereEn, herePt,
          "Several mechanical parts were removed or moved. It looks deliberate, but there's no telling exactly when it happened.",
          "Várias peças foram retiradas ou trocadas de lugar. Parece proposital, mas não dá para saber exatamente quando aconteceu.",
          "Laid out, not thrown.", "Colocadas de lado, não jogadas.");
        C("maintenance_record", O, R, "The Maintenance Record", "O Registro de Manutenção", hereEn, herePt,
          "The book records the crane's last inspection, assigned to Mayinar. There is no mention of a fault before the attack.",
          "O livro registra a última inspeção do guindaste, a cargo de Mayinar. Não há nenhum defeito anotado antes do ataque.",
          "Anyone who opens this book knows who touches what, and when.", "Quem abre este livro fica sabendo quem mexe em quê, e quando.");

        // ---- D. street
        C("unidentified_passersby", E, D, "Unidentified Passersby", "Gente Desconhecida na Rua", "Liv", "Liv",
          "Liv heard noises from the station and saw people going down the street. She couldn't see their faces or tell whether they had anything to do with the attack.",
          "Liv ouviu barulho vindo da estação e viu gente passando na rua. Não conseguiu ver os rostos nem sabe se tinham a ver com o ataque.",
          "She saw somebody. That's all she saw.", "Ela viu alguém. E só.");
        C("haldor_account", X, D, "Haldor: An Ordinary Night", "Haldor: Uma Noite Comum", "Haldor", "Haldor",
          "Half the railway lives on these streets. People walking home at night are nothing unusual.",
          "Metade da ferrovia mora por aqui. Gente voltando para casa à noite é a coisa mais normal do mundo.");
        C("solveig_account", X, D, "Solveig: The Late Shift", "Solveig: O Turno da Noite", "Solveig", "Solveig",
          "Solveig heard footsteps and some noise near the station. Her husband told her it was the late shift.",
          "Solveig ouviu passos e algum barulho perto da estação. O marido disse que era o turno da noite.");
        C("livs_window", O, D, "Liv's Window", "A Janela de Liv", hereEn, herePt,
          "The window shows only part of the street. Between the distance and the poor light, nobody could recognize a face from here.",
          "Da janela só se vê uma parte da rua. Com a distância e a pouca luz, ninguém reconheceria um rosto daqui.",
          "She told me the truth. There just isn't much of it.", "Ela falou a verdade. Só que a verdade dela é curta.");
        C("street_lamp", O, D, "The Street Lamp", "O Poste da Rua", hereEn, herePt,
          "The lamp lights only part of the street. Some stretches stay almost completely dark at night.",
          "O poste ilumina só um pedaço da rua. Alguns trechos ficam quase no breu durante a noite.",
          "Keep to that side and you're nobody.", "Andando por aquele lado, você não é ninguém.");
    }

    // =====================================================================================================  connections, routes

    static CaseData.Connection Con(string id, string a, string b, string qEn, string qPt, string aEn, string aPt, string axEn, string axPt, string bEn, string bPt, string bxEn, string bxPt) =>
        new CaseData.Connection
        {
            id = id, a = V2ClueAsset(a), b = V2ClueAsset(b), question = Tx(qEn, qPt),
            optionA = new CaseData.Interpretation { title = Tx(aEn, aPt), text = Tx(axEn, axPt) },
            optionB = new CaseData.Interpretation { title = Tx(bEn, bPt), text = Tx(bxEn, bxPt) }
        };

    static CaseData MCase()
    {
        var cs = MAsset<CaseData>(CasePath, out bool write);
        if (!write) return cs;
        cs.id = CaseId;
        cs.title = Tx("The Jernborough Raid", "O Ataque a Jernborough");
        cs.summary = Tx("Someone raided the station and took part of Kirkestrand's supplies. What did they want, and which way did they go?",
                       "Alguém atacou a estação e levou parte dos suprimentos de Kirkestrand. O que queriam, e para onde foram?");
        cs.quest = _quest;
        cs.routeObjective = "choose_route";
        cs.placeObjectives = new List<string> { "look_warehouse", "look_guards", "look_workshop", "look_street" };
        cs.clues = new List<ClueData>();
        foreach (string id in new[] {
            "missing_supplies", "untouched_cargo", "controlled_access", "unobserved_intrusion", "empty_shelves", "untouched_crates", "cut_padlock", "eirik_inventory", "eirik_cargo", "eirik_doors",
            "delayed_response", "unverified_positions", "familiar_movement", "security_routine", "duty_roster", "alarm_bell", "incident_log", "cedric_alarm", "cedric_exit", "cedric_raiders", "guard_worker",
            "damaged_machinery", "crane_inspection", "workshop_access", "selective_interference", "disabled_crane", "displaced_components", "maintenance_record", "mayinar_statement", "apprentice_account", "mechanic_opinion",
            "unidentified_passersby", "livs_window", "street_lamp", "haldor_account", "solveig_account" }) cs.clues.Add(V2ClueAsset(id));

        cs.connections = new List<CaseData.Connection>
        {
            Con("warehouse_a", "missing_supplies", "empty_shelves", "What does the choice of supplies tell you?", "O que a escolha dos suprimentos diz?",
                "They Knew What They Needed", "Sabiam do Que Precisavam", "The raiders picked supplies for a specific purpose. This was no ordinary robbery.", "Os invasores escolheram os suprimentos com um propósito. Não foi um roubo qualquer.",
                "They Took What They Could Carry", "Levaram o Que Dava para Carregar", "They may simply have gone for practical goods that were easy to move. That doesn't have to mean a bigger plan.", "Talvez só tenham pegado o que era útil e fácil de levar. Isso não significa que exista um plano maior."),
            Con("warehouse_b", "untouched_cargo", "untouched_crates", "What does the cargo they left behind suggest?", "O que a carga deixada para trás sugere?",
                "Profit Was Not Their Priority", "Não Era por Dinheiro", "They weren't after goods to sell. They needed specific things.", "Não vieram atrás de mercadoria para vender. Precisavam de coisas específicas.",
                "They Had Limited Transport", "Faltou Espaço para Levar", "They may have left the heavier cargo because they could only carry so much.", "Podem ter deixado a carga mais pesada porque não tinham como levar tudo."),
            Con("warehouse_c", "controlled_access", "cut_padlock", "How did they get in?", "Como eles entraram?",
                "Someone Knew the Warehouse", "Alguém Conhecia o Armazém", "They knew which entrance to use and how to get through it. Someone familiar with the place may have told them.", "Sabiam qual entrada usar e como passar por ela. Alguém que conhece o lugar pode ter contado.",
                "They Forced Their Way In", "Entraram à Força", "They may just have brought the right tool and cut the lock. Nothing proves they had help from inside.", "Podem só ter trazido a ferramenta certa e cortado o cadeado. Nada prova que tiveram ajuda de dentro."),
            Con("guards_a", "delayed_response", "alarm_bell", "What delayed the response?", "O que atrasou a resposta?",
                "The Alarm Was Not Enough", "O Alarme Não Dava Conta", "The raiders gained time because the bell can't warn the whole station.", "Os invasores ganharam tempo porque o sino não consegue avisar a estação inteira.",
                "The Guards Were Not Coordinated", "Os Guardas Não se Organizaram", "The alarm did its job. The guards are the ones who failed to act together.", "O alarme cumpriu o papel dele. Quem falhou em agir junto foram os guardas."),
            Con("guards_b", "unverified_positions", "duty_roster", "What happened at the eastern exit?", "O que aconteceu na saída leste?",
                "The Eastern Exit Was Left Exposed", "A Saída Leste Ficou Desprotegida", "At least one of the two guards may have left his post, leaving the exit without enough protection.", "Pelo menos um dos dois guardas pode ter saído do posto e deixado a passagem sem proteção suficiente.",
                "Voss Cannot Account for His Men", "Voss Não Sabe Onde Estavam os Homens Dele", "Nothing proves the exit was unguarded. Voss just can't say where both guards were.", "Nada prova que a saída ficou sem guarda. Voss só não sabe dizer onde os dois estavam."),
            Con("guards_c", "familiar_movement", "duty_roster", "How did the raiders know the station?", "Como os invasores conheciam a estação?",
                "They Had Prior Knowledge", "Tinham Informação de Antes", "They may have studied the station's routine, or someone told them how the guard works.", "Podem ter estudado a rotina da estação, ou alguém contou como a guarda funciona.",
                "They Were Simply Well Prepared", "Só Estavam Bem Preparados", "They may have scouted the yard beforehand without knowing anything about the guards' roster.", "Podem ter observado o pátio antes, sem saber nada sobre a escala dos guardas."),
            Con("workshop_c1", "mayinar_statement", "disabled_crane", "Did Mayinar know more than he admitted?", "Mayinar sabia mais do que contou?",
                "Mayinar May Be Hiding Something", "Mayinar Pode Estar Escondendo Algo", "His story deserves a closer look. He may know more about the crane than he said.", "A história dele merece atenção. Talvez saiba mais sobre o guindaste do que disse.",
                "It Happened After He Left", "Aconteceu Depois Que Ele Saiu", "The crane may really have been working when Mayinar left. Someone got to it later.", "O guindaste podia mesmo estar funcionando quando Mayinar saiu. Alguém mexeu nele depois."),
            Con("workshop_c2", "selective_interference", "displaced_components", "Was the damage deliberate?", "O dano foi proposital?",
                "The Damage Was Deliberate", "O Dano Foi Proposital", "It's far too precise to be an accident.", "É preciso demais para ter sido acidente.",
                "It May Have Been a Bad Repair", "Pode Ter Sido um Conserto Malfeito", "Someone may have tried to fix the machine and made it worse.", "Alguém pode ter tentado consertar a máquina e só piorou."),
            Con("workshop_c3", "workshop_access", "maintenance_record", "Could the raiders have learned about the equipment?", "Os invasores podiam ter informação sobre as máquinas?",
                "They May Have Had Inside Information", "Podem Ter Tido Informação de Dentro", "Someone with access may have told them about the equipment and its maintenance.", "Alguém com acesso pode ter contado sobre as máquinas e a manutenção.",
                "Only the Workshop Had It", "Só a Oficina Tinha Essa Informação", "The book shows routine access. It doesn't prove that anyone outside ever saw it.", "O livro mostra um acesso de rotina. Não prova que alguém de fora chegou a ver."),
            Con("street", "unidentified_passersby", "livs_window", "Could the people Liv saw have been part of the attack?", "As pessoas que Liv viu podiam ter a ver com o ataque?",
                "The Witness Could Not Identify Them", "A Testemunha Não Tinha Como Reconhecer", "Liv was in no position to recognize anyone. She confirms that people went by, not who they were.", "Liv não tinha como reconhecer ninguém dali. Ela confirma que passou gente, não quem era.",
                "The Raiders Could Have Passed Unnoticed", "Os Invasores Podem Ter Passado Despercebidos", "Strangers could walk down this street without drawing attention, just like any worker going home.", "Dava para desconhecidos passarem por esta rua sem chamar atenção, como qualquer trabalhador voltando para casa."),
        };
        cs.findings = new List<CaseData.Finding>
        {
            new CaseData.Finding
            {
                id = "railway_disrupted", connections = new List<string> { "workshop_c1", "workshop_c2" },
                title = Tx("The Railway Was Deliberately Disrupted", "A Ferrovia Foi Parada de Propósito"),
                text = Tx("The crane was stopped before the supplies were taken. While the station dealt with the machinery, nobody was watching the warehouse.",
                         "O guindaste parou antes de os suprimentos serem levados. Enquanto a estação cuidava das máquinas, ninguém estava de olho no armazém.")
            }
        };
        cs.routes = new List<CaseData.Route>
        {
            new CaseData.Route
            {
                id = "west", title = Tx("Western Route", "Rota Oeste"), approach = Tx("Through the Forest", "Pela Floresta"),
                text = Tx("They may have left through Workers' Street, where nobody could tell who was passing. The trail goes on through the forest. On that side, they'll see us coming.",
                         "Eles podem ter saído pela Rua dos Trabalhadores, onde ninguém saberia dizer quem passou. O rastro segue pela floresta. Por ali, vão ver a gente chegando."),
                requires = new List<ClueData> { V2ClueAsset("missing_supplies"), V2ClueAsset("unidentified_passersby"), V2ClueAsset("livs_window") }
            },
            new CaseData.Route
            {
                id = "east", title = Tx("Eastern Route", "Rota Leste"), approach = Tx("Behind the Ridge", "Por Trás da Encosta"),
                text = Tx("They may have used the confusion at the eastern gate. A narrow path climbs the ridge and comes out behind the old camp. With luck, they won't expect us.",
                         "Eles podem ter aproveitado a confusão no portão leste. Uma trilha estreita sobe a encosta e sai atrás do velho acampamento. Com sorte, não vão esperar a gente."),
                requires = new List<ClueData> { V2ClueAsset("unverified_positions"), V2ClueAsset("duty_roster"), V2ClueAsset("delayed_response") }
            },
        };
        return cs;
    }

    // =====================================================================================================  A. warehouse

    static void MWarehouse()
    {
        const string S = "Warehouse Supervisor", K = "Eirik";
        MTalk("Warehouse Supervisor - Greeting", Lines(
            N(S, "You're one of the mercenaries from Kirkestrand?", "Você é um dos mercenários que vieram de Kirkestrand?"),
            G("That's right. We're looking into the missing shipment.", "Sou. Estamos investigando a carga que sumiu."),
            N(S, "Then I hope you find something useful. I've already spent enough time answering questions about it.", "Então tomara que ache alguma coisa que preste. Já perdi tempo demais respondendo pergunta sobre isso."),
            G("Perhaps the right questions haven't been asked yet.", "Talvez ainda não tenham feito as perguntas certas."),
            N(S, "Perhaps. What do you want to know?", "Pode ser. O que você quer saber?")),
            N(S, "Back again? Make it quick.", "De novo? Seja rápido."), N(S, "What is it now?", "O que foi agora?"));
        MInterview("warehouse_supervisor", S,
            Sub("supplies", "missing_supplies",
                Q("What's missing from the inventory?", "O que está faltando no estoque?",
                  N(S, "Food, medical supplies, lamp oil... several crates of general provisions. Enough to cause us considerable trouble.", "Comida, remédios, óleo de lamparina... vários caixotes de mantimentos. O bastante para nos dar uma bela dor de cabeça.")),
                Q("How much did they take?", "Quanto eles levaram?",
                  N(S, "More than a few men could carry. They must have brought transport. We haven't recovered any of it.", "Mais do que meia dúzia de homens daria conta de carregar. Devem ter trazido transporte. Não recuperamos nada até agora.")),
                Q("Was anything particularly valuable taken?", "Levaram alguma coisa de muito valor?",
                  N(S, "Not really. There were tools, spare parts and other goods worth a fair amount. Most of those were left untouched.", "Na verdade, não. Tinha ferramenta, peça de reposição e outras coisas que valem um bom dinheiro. Quase tudo ficou aí."))),
            Sub("cargo", "untouched_cargo",
                Q("What did they leave behind?", "O que eles deixaram para trás?",
                  N(S, "More than you'd expect. Some of the more expensive cargo was untouched. Even a few crates of weapons remained.", "Mais do que você imagina. Tem carga cara que nem foi tocada. Até uns caixotes de armas ficaram.")),
                Q("Why would they leave weapons behind?", "Por que deixariam armas para trás?",
                  N(S, "Your guess is as good as mine. Perhaps they didn't have room. Perhaps they weren't interested. I don't pretend to understand thieves.", "Sei tanto quanto você. Vai ver faltou espaço. Vai ver não interessava. Eu é que não vou tentar entender ladrão.")),
                Q("Was there anything else they avoided?", "Teve mais alguma coisa que eles ignoraram?",
                  N(S, "Several crates of iron fittings and mechanical components. They were stored close to the provisions, so it wasn't a matter of not finding them.", "Vários caixotes de ferragens e peças mecânicas. Ficavam do lado dos mantimentos, então não foi por não terem achado."))),
            Sub("access", "controlled_access",
                Q("How did they get inside?", "Como eles entraram?",
                  N(S, "Through the loading entrance. The lock was damaged, and the door was left open.", "Pela entrada de carga. Estragaram o cadeado e largaram a porta aberta.")),
                Q("Was the door normally locked at night?", "A porta costuma ficar trancada à noite?",
                  N(S, "Always. We don't leave the storage yard open after the last shift.", "Sempre. Depois do último turno, isto aqui não fica aberto.")),
                Q("Who had access to the keys?", "Quem tem acesso às chaves?",
                  N(S, "Me, the senior loaders, and the station office. There are a few spare keys, but they're accounted for.", "Eu, os carregadores mais antigos e o escritório da estação. Tem umas cópias, mas sei onde está cada uma."))),
            Sub("attack", "unobserved_intrusion",
                Q("When did you find out about the robbery?", "Quando vocês descobriram o roubo?",
                  N(S, "Early the following morning. One of the loaders found the entrance open and reported it to me.", "Na manhã seguinte, bem cedo. Um dos carregadores achou a entrada aberta e veio me avisar.")),
                Q("Did anyone hear or report anything during the night?", "Alguém ouviu ou avisou alguma coisa durante a noite?",
                  N(S, "Not to me. By the time I arrived, the guards were already looking into it.", "Para mim, não. Quando cheguei, os guardas já estavam cuidando disso.")),
                Q("Could they have known when the place would be empty?", "Eles podiam saber quando o lugar ficaria vazio?",
                  N(S, "They could have watched the place for days, I suppose. The loading schedule isn't exactly a secret to anyone working here.", "Podem ter vigiado o lugar por dias, imagino. O horário de carga não é segredo para ninguém que trabalha aqui."))));

        MTalk("Eirik - Greeting", Lines(
            N(K, "You're here about the stolen cargo?", "Veio por causa da carga roubada?"),
            G("That's right. You work here?", "Isso mesmo. Você trabalha aqui?"),
            N(K, "Loading crew. Or what's left of it, anyway.", "Na equipe de carga. Ou no que sobrou dela."),
            G("You were here when it happened?", "Estava aqui quando aconteceu?"),
            N(K, "No. I was on the previous shift.", "Não. Peguei o turno anterior.")),
            N(K, "Need something else?", "Precisa de mais alguma coisa?"));
        MInterview("eirik", K,
            Sub("inventory", "eirik_inventory", Q("Did you notice anything unusual about the missing cargo?", "Notou alguma coisa estranha na carga que sumiu?",
                N(K, "Not until the supervisor started complaining. But I helped move some of those crates a few days before the attack.", "Só quando o encarregado começou a reclamar. Mas eu ajudei a mudar uns caixotes daqueles de lugar, uns dias antes do ataque."),
                G("And?", "E?"),
                N(K, "Some of them weren't usually stored together. Food, medicine, oil... different sections. Someone had to know where to find them.", "Eles não ficavam juntos. Comida, remédio, óleo... cada um numa seção. Quem pegou tinha que saber onde estava."))),
            Sub("cargo", "eirik_cargo", Q("The supervisor says they left weapons and machine parts.", "O encarregado disse que deixaram armas e peças para trás.",
                N(K, "That's true. I helped count what was left. Some of those crates were worth more than the provisions they took.", "É verdade. Eu ajudei a contar o que sobrou. Tem caixote ali que vale mais que toda a comida que levaram."),
                G("Strange choice.", "Escolha estranha."),
                N(K, "Tell me about it. If they wanted money, they made a poor job of stealing.", "Nem me fale. Se era por dinheiro, são péssimos ladrões."))),
            Sub("doors", "eirik_doors", Q("Who usually closes the warehouse?", "Quem costuma fechar o armazém?",
                N(K, "Depends on the shift. The supervisor checks the main entrance, but the loading crew handles the side doors.", "Depende do turno. O encarregado confere a entrada principal, mas as portas laterais são com a equipe de carga."),
                G("Could someone leave one of them unlocked?", "Alguém poderia deixar uma delas destrancada?"),
                N(K, "Not without someone noticing. At least, that's how it's supposed to work.", "Não sem alguém perceber. Pelo menos, é assim que deveria funcionar."))));
    }

    // =====================================================================================================  B. guard station

    static void MGuards()
    {
        const string V = "Voss", C2 = "Cedric", U = "Station Watchman";
        MTalk("Voss - Greeting", Lines(
            N(V, "You're one of the mercenaries from Kirkestrand?", "Você é um dos mercenários de Kirkestrand?"),
            G("That's right. We're looking into the attack.", "Sou. Estamos investigando o ataque."),
            N(V, "Then I suppose you've already read the official report.", "Então imagino que já tenha lido o relatório oficial."),
            G("I prefer hearing things from the people who were actually here.", "Prefiro ouvir de quem estava aqui."),
            N(V, "Fine. Ask what you need to ask, but don't expect me to repeat the whole report.", "Está bem. Pergunte o que precisar, mas não espere que eu repita o relatório inteiro.")),
            N(V, "I've told you what I know.", "Já disse o que sei."), N(V, "Is there something else?", "Mais alguma coisa?"));
        MInterview("voss", V,
            Sub("night", "delayed_response",
                Q("What happened when the attack began?", "O que aconteceu quando o ataque começou?",
                  N(V, "An alarm was raised near the warehouse. The guards moved to investigate, but by the time we reached the yard, the attackers were already leaving.", "Soou o alarme perto do armazém. Os guardas foram ver o que era, mas, quando chegamos ao pátio, eles já estavam indo embora.")),
                Q("How long did it take the guards to respond?", "Quanto tempo os guardas levaram para reagir?",
                  N(V, "Longer than it should have. The alarm came from the loading area, and not every guard heard it immediately.", "Mais do que deviam. O alarme veio da área de carga, e nem todos ouviram na hora.")),
                Q("Did you see the attackers yourself?", "Você chegou a ver os invasores?",
                  N(V, "Briefly. A handful of men moving away from the warehouse. I couldn't get a clear look at their faces.", "De relance. Um punhado de homens se afastando do armazém. Não deu para ver os rostos."))),
            Sub("exit", "unverified_positions",
                Q("Who was responsible for the eastern exit?", "Quem era o responsável pela saída leste?",
                  N(V, "That post falls under my supervision. Guards are assigned according to the duty roster.", "Aquele posto é responsabilidade minha. Os guardas são designados conforme a escala.")),
                Q("Was the exit properly guarded that night?", "A saída estava bem guardada naquela noite?",
                  N(V, "It should have been. The assigned men were expected to remain at their positions.", "Era para estar. Os homens designados tinham ordem de ficar nos postos.")),
                Q("Did anyone report leaving their post?", "Alguém avisou que tinha saído do posto?",
                  N(V, "Not to me. But I wasn't keeping track of every man's movements once the alarm was raised.", "Para mim, não. Mas, depois que o alarme tocou, eu não estava vigiando cada passo de cada homem."))),
            Sub("attackers", "familiar_movement",
                Q("Did you recognize any of the attackers?", "Você reconheceu algum dos invasores?",
                  N(V, "No. Their faces were covered. I doubt anyone here could identify them.", "Não. Estavam de rosto coberto. Duvido que alguém aqui consiga identificar algum deles.")),
                Q("Did they try to fight the guards?", "Eles tentaram enfrentar os guardas?",
                  N(V, "Not particularly. They avoided direct confrontation whenever possible.", "Não muito. Sempre que podiam, evitavam o confronto.")),
                Q("Did they seem to know the station?", "Pareciam conhecer a estação?",
                  N(V, "They moved through the yard without much hesitation. Whether they knew the place or simply had a plan, I couldn't tell you.", "Atravessaram o pátio sem hesitar. Se conheciam o lugar ou só tinham um plano, aí eu já não sei dizer."))),
            Sub("rotation", "security_routine",
                Q("How are the guards assigned to their posts?", "Como vocês decidem quem fica em cada posto?",
                  N(V, "According to the station's duty roster. Positions are assigned before each shift.", "Pela escala de serviço da estação. Os postos são definidos antes de cada turno.")),
                Q("Are those assignments changed often?", "A escala muda com frequência?",
                  N(V, "Only when necessary. Illness, absence, additional workload. Nothing unusual about that.", "Só quando precisa. Doença, falta, excesso de serviço. Nada fora do normal.")),
                Q("Who is informed when a post changes?", "Quem fica sabendo quando muda?",
                  N(V, "The station office receives the updated roster. The guards are informed before taking their positions.", "O escritório da estação recebe a escala nova. Os guardas são avisados antes de assumir os postos."))));

        MTalk("Cedric - Greeting", Lines(
            N(C2, "You're here about the attack?", "Veio por causa do ataque?"),
            G("That's right. You were on duty?", "Isso. Você estava de serviço?"),
            N(C2, "Yes. I was one of the first to reach the warehouse.", "Estava. Fui um dos primeiros a chegar ao armazém."),
            G("Then perhaps you can help me understand what happened.", "Então talvez possa me ajudar a entender o que aconteceu."),
            N(C2, "I'll tell you what I remember. That's all.", "Eu conto o que lembro. Só isso.")),
            N(C2, "I've told you what I remember.", "Já contei o que eu lembro."));
        MInterview("cedric", C2,
            Sub("alarm", "cedric_alarm", Q("Was the alarm heard throughout the station?", "Deu para ouvir o alarme na estação inteira?",
                N(C2, "No. Not from where I was standing. I heard someone shouting before I even realized what was happening.", "Não. De onde eu estava, não. Ouvi alguém gritando antes de entender o que estava acontecendo."),
                G("So there was no clear signal?", "Então não houve um sinal claro?"),
                N(C2, "Not that I heard. Everyone seemed to be moving on their own.", "Que eu tenha ouvido, não. Parecia que cada um estava agindo por conta própria."))),
            Sub("exit", "cedric_exit", Q("Did you see the guards from the eastern exit?", "Você viu os guardas da saída leste?",
                N(C2, "One of them came toward the warehouse after the alarm. I can't say where the other was.", "Um deles veio para o armazém depois do alarme. O outro, não sei dizer onde estava."),
                G("Was that unusual?", "Isso é estranho?"),
                N(C2, "Not necessarily. We were all trying to figure out what was happening.", "Não necessariamente. Estava todo mundo tentando entender o que acontecia."))),
            Sub("attackers", "cedric_raiders", Q("Did the attackers seem to know the yard?", "Os invasores pareciam conhecer o pátio?",
                N(C2, "They didn't seem lost, if that's what you mean. They weren't running around looking for a way out.", "Perdidos eles não pareciam, se é isso que quer saber. Não ficaram correndo de um lado para o outro atrás de uma saída."),
                G("Then they knew where they were going.", "Então sabiam para onde estavam indo."),
                N(C2, "Or they had planned it beforehand.", "Ou já tinham planejado antes."))));

        MTalk("Station Watchman - Testimony", Lines(
            G("You were on duty the night of the attack?", "Você estava de serviço na noite do ataque?"),
            N(U, "Yes. Though I doubt I can tell you anything useful.", "Estava. Mas duvido que eu tenha algo útil para contar."),
            G("Try me.", "Tente."),
            N(U, "I was stationed near the western side. When the alarm sounded, everyone started moving toward the warehouse.", "Eu estava no lado oeste. Quando o alarme tocou, todo mundo começou a ir para o armazém."),
            G("Did you notice anything unusual before that?", "Notou alguma coisa estranha antes disso?"),
            N(U, "Nothing I can swear to. But I remember seeing one of the maintenance workers near the eastern road earlier that evening.", "Nada que eu possa jurar. Mas lembro de ter visto alguém da manutenção perto da estrada leste, no começo da noite."),
            G("Do you remember who?", "Lembra quem era?"),
            N(U, "No. Just someone wearing workshop clothes.", "Não. Só alguém com roupa de oficina.")),
            N(U, "Someone in workshop clothes. That's all I saw.", "Alguém com roupa de oficina. Foi só o que eu vi."));
    }

    // =====================================================================================================  C. workshop

    static void MWorkshop()
    {
        const string F = "Foreman", M = "Mayinar", A = "Apprentice", Z = "Senior Mechanic";
        MTalk("Foreman - Greeting", Lines(
            N(F, "You're one of the mercenaries from Kirkestrand, then?", "Então você é um dos mercenários de Kirkestrand?"),
            G("That's right. We're looking into the incident.", "Sou. Estamos investigando o que aconteceu."),
            N(F, "Well, you've come to the right place. Though I doubt you'll find much here that hasn't already been inspected.", "Bom, veio ao lugar certo. Só duvido que ache alguma coisa que já não tenham revistado."),
            G("That depends on what people have been willing to tell us.", "Isso depende do que as pessoas quiserem contar."),
            N(F, "Fair enough. Ask your questions.", "Justo. Pode perguntar.")),
            N(F, "Go on. The work won't wait.", "Fale. O serviço não espera."));
        MInterview("foreman", F,
            Sub("damage", "damaged_machinery",
                Q("What exactly was damaged?", "O que foi danificado, exatamente?",
                  N(F, "One of the loading cranes was rendered useless. A few smaller mechanisms were also tampered with. Nothing beyond repair, but enough to cause delays.", "Um dos guindastes de carga ficou inutilizado. Mexeram também em uns mecanismos menores. Tudo tem conserto, mas foi o bastante para atrasar o serviço.")),
                Q("Was the damage extensive?", "O estrago foi grande?",
                  N(F, "No. That's what makes it frustrating. Whoever did it caused just enough trouble to disrupt our work without destroying anything permanently.", "Não. É isso que dá raiva. Fizeram o suficiente para atrapalhar o nosso trabalho, sem destruir nada de vez.")),
                Q("Could it have been an accident?", "Pode ter sido acidente?",
                  N(F, "The crane? Unlikely. Its locking mechanism doesn't just jam on its own. The other issues... I'd need to inspect them more closely.", "O guindaste? Difícil. Aquela trava não emperra sozinha. O resto... eu teria que olhar com mais calma."))),
            Sub("crane", "crane_inspection",
                Q("Who was working near the crane that night?", "Quem estava trabalhando perto do guindaste naquela noite?",
                  N(F, "Several men passed through the workshop during the evening. Mayinar was assigned to the crane earlier that day, though I can't tell you how long he stayed.", "Passou bastante gente pela oficina no começo da noite. Mayinar ficou com o guindaste mais cedo, mas não sei dizer até que horas.")),
                Q("Did Mayinar report any problems with it?", "Mayinar relatou algum problema?",
                  N(F, "No. Nothing unusual was reported before the end of his shift.", "Não. Até o fim do turno dele, ninguém relatou nada de errado.")),
                Q("Was anyone else assigned to inspect it?", "Mais alguém foi designado para inspecionar?",
                  N(F, "Not officially. Once a machine is assigned to a mechanic, he's expected to report anything that needs attention.", "Oficialmente, não. Quando a máquina fica com um mecânico, é ele quem avisa se tiver algum problema."))),
            Sub("access", "workshop_access",
                Q("Could anyone walk in here after hours?", "Qualquer um pode entrar aqui depois do expediente?",
                  N(F, "Not exactly. The main doors are usually secured, but this is a railway workshop. People come and go throughout the day. There are employees with access to the keys.", "Não é bem assim. As portas principais costumam ficar trancadas, mas isto é uma oficina de ferrovia. Entra e sai gente o dia todo. E tem funcionário com acesso às chaves.")),
                Q("Who has access to the workshop keys?", "Quem tem acesso às chaves da oficina?",
                  N(F, "Myself, the senior mechanics, and the station office. That's standard procedure.", "Eu, os mecânicos mais antigos e o escritório da estação. É o procedimento padrão.")),
                Q("Were the doors locked that night?", "As portas estavam trancadas naquela noite?",
                  N(F, "They should have been. I wasn't the last person to leave, though.", "Era para estarem. Mas não fui eu o último a sair."))),
            Sub("repairs", "selective_interference",
                Q("How long until everything works again?", "Quanto tempo até tudo voltar a funcionar?",
                  N(F, "The crane will take the longest. We need replacement components and a proper inspection before putting it back into service.", "O guindaste é o que vai demorar mais. Precisamos de peças novas e de uma inspeção decente antes de voltar a usar.")),
                Q("Could they stop the crane without damaging its frame?", "Dá para parar o guindaste sem danificar a estrutura?",
                  N(F, "Certainly. A machine doesn't need to be destroyed to become useless. Sometimes interfering with one small mechanism is enough.", "Dá, claro. Não precisa destruir uma máquina para ela virar enfeite. Às vezes basta mexer numa peça pequena.")),
                Q("Could someone do that without knowing machines?", "Alguém que não entende de máquina conseguiria?",
                  N(F, "Not easily. You'd need to know what you're touching. Otherwise, you'd probably make a mess of the whole thing.", "Não é fácil. Tem que saber onde está mexendo. Senão, é capaz de estragar tudo."))));

        MTalk("Mayinar - Testimony", Lines(
            G("You were assigned to the loading crane?", "Você ficou com o guindaste de carga?"),
            N(M, "Earlier that day, yes. I finished my inspection and moved on to another task.", "Mais cedo naquele dia, fiquei. Terminei a inspeção e fui cuidar de outra coisa."),
            G("Did you notice anything unusual?", "Notou alguma coisa estranha?"),
            N(M, "No. Everything was working when I left.", "Não. Estava tudo funcionando quando eu saí."),
            G("Did you return later?", "Voltou lá mais tarde?"),
            N(M, "Not that I remember. Why?", "Que eu me lembre, não. Por quê?"),
            G("Just trying to establish who was where.", "Só estou tentando entender quem estava onde."),
            N(M, "Then ask the foreman. He keeps the assignments.", "Então pergunte ao mestre. É ele quem cuida disso.")),
            N(M, "I already told you. It was working when I left.", "Já falei. Estava funcionando quando eu saí."));
        MTalk("Apprentice - Testimony", Lines(
            G("Did you notice anything unusual around the workshop?", "Notou alguma coisa estranha aqui na oficina?"),
            N(A, "Not really. There were people working late, though.", "Acho que não, senhor. Mas tinha gente trabalhando até tarde."),
            G("Who?", "Quem?"),
            N(A, "I don't know everyone who comes through here. Some of the loading crews use the workshop entrance.", "Não conheço todo mundo que passa por aqui. Umas equipes de carga usam a entrada da oficina."),
            G("Did you see anyone near the crane?", "Viu alguém perto do guindaste?"),
            N(A, "I saw Mayinar there earlier. After that, I was helping with the spare parts.", "Vi o Mayinar lá mais cedo. Depois disso, fui ajudar com as peças de reposição.")),
            N(A, "I really didn't see anything else, sir.", "Juro que não vi mais nada, senhor."));
        MTalk("Senior Mechanic - Testimony", Lines(
            G("Could someone disable the crane without leaving much damage?", "Dá para inutilizar o guindaste sem deixar muito estrago?"),
            N(Z, "Of course. You don't need to smash a machine to stop it working.", "Claro que dá. Ninguém precisa arrebentar uma máquina para ela parar."),
            G("Would it take much knowledge?", "Precisa entender muito do assunto?"),
            N(Z, "Enough to know which parts matter. A fool with a hammer can break anything. Making something stop working cleanly is another matter.", "O bastante para saber quais peças importam. Qualquer idiota com um martelo quebra as coisas. Fazer parar sem estragar já é outra história.")),
            N(Z, "If you're done, I've got a railway to get running.", "Se já terminou, eu tenho uma ferrovia para botar para funcionar."));
    }

    // =====================================================================================================  D. street

    static void MStreet()
    {
        const string A = "Liv", H = "Haldor", S = "Solveig";
        MTalk("Liv - Testimony", Lines(
            G("Did you hear anything unusual on the night of the attack?", "Você ouviu alguma coisa estranha na noite do ataque?"),
            N(A, "Some noise coming from the station. Metal striking metal, I think. It didn't last long.", "Um barulho vindo da estação. Metal batendo em metal, eu acho. Não durou muito."),
            G("Did you see anyone?", "Viu alguém?"),
            N(A, "A few people passing through the street. I couldn't see their faces clearly.", "Umas pessoas passando na rua. Não deu para ver direito os rostos."),
            G("Did they look like railway workers?", "Pareciam funcionários da ferrovia?"),
            N(A, "Hard to tell. People come and go around here all the time. I didn't think much of it.", "Difícil dizer. Aqui passa gente o tempo todo. Nem dei importância."),
            G("Did you report any of this to the guards?", "Contou isso aos guardas?"),
            N(A, "They came asking the following morning. I told them what I'd heard. That's all I know.", "Eles vieram perguntar na manhã seguinte. Contei o que ouvi. É tudo o que eu sei."),
            G("Would you mind if I had a look from your window?", "Posso dar uma olhada da sua janela?"),
            N(A, "Go ahead. You won't see much.", "Fique à vontade. Não dá para ver muita coisa.")),
            N(A, "A few people in the dark. I can't tell you more than that.", "Umas pessoas no escuro. Mais do que isso eu não sei dizer."));
        MTalk("Haldor - Testimony", Lines(
            G("You work at the railway?", "Você trabalha na ferrovia?"),
            N(H, "Maintenance crew. Been working there for years.", "Na manutenção. Já faz muitos anos."),
            G("Did you notice anything unusual that night?", "Notou alguma coisa estranha naquela noite?"),
            N(H, "No. I'd finished my shift before anything happened.", "Não. Meu turno acabou antes de tudo acontecer."),
            G("Did you see anyone around here?", "Viu alguém por aqui?"),
            N(H, "People walking home. Nothing unusual. Half the workers live around these streets.", "Gente voltando para casa. Nada de mais. Metade do pessoal mora por aqui.")),
            N(H, "Just people going home. Same as every night.", "Só gente voltando para casa. Como toda noite."));
        MTalk("Solveig - Testimony", Lines(
            G("Did you hear anything during the night?", "Ouviu alguma coisa durante a noite?"),
            N(S, "People walking around, I suppose. There was some noise near the station.", "Gente andando, acho. Teve um barulho lá para os lados da estação."),
            G("Did you see anyone?", "Viu alguém?"),
            N(S, "No. My husband said it was probably the late shift.", "Não. Meu marido disse que devia ser o turno da noite."),
            G("And you believe him?", "E você acredita nele?"),
            N(S, "I believe people have better things to do than sneak around in the middle of the night.", "Acredito que as pessoas têm mais o que fazer do que andar escondidas no meio da madrugada.")),
            N(S, "It was the late shift. What else would it be?", "Era o turno da noite. O que mais seria?"));
    }

    // =====================================================================================================  the party

    static void MParty()
    {
        MTalk("Mads - Gunnar Takes the Lead", Lines(
            Ln("Mads", "Gunnar. You read places like this better than any of us.", "Gunnar. Ninguém aqui lê um lugar como você."),
            G("Places, people. Same thing. Both lie badly when you know where to look.", "Lugar, gente... dá no mesmo. Os dois mentem mal quando você sabe onde olhar."),
            Ln("Mads", "Then look. The warehouse, the guard station, the workshop, the street where the workers live. In whatever order you like.", "Então olhe. O armazém, o posto da guarda, a oficina, a rua onde moram os trabalhadores. Na ordem que quiser."),
            Ln("Mads", "I don't need all the answers. I need to know which way they went.", "Não preciso de todas as respostas. Preciso saber para onde eles foram."),
            G("Give me until the lamps burn down.", "Me dê até as lamparinas apagarem.")));
        MTalk("Mads - Nothing Yet", Lines(
            Ln("Mads", "Anything we can follow?", "Algum rastro que dê para seguir?"),
            G("Not yet. I have pieces, not a trail.", "Ainda não. Tenho pedaços, não um rastro."),
            Ln("Mads", "Then keep at it. If two things belong together, put them together in your journal.", "Então continue. Se duas coisas combinam, junte no seu diário.")),
            Ln("Mads", "Find me a trail, Gunnar.", "Me arranje um rastro, Gunnar."));
        MTalk("Mads - The Western Trail", Lines(
            G("I may have something. A woman in Workers' Street saw people going by that night. From her window you couldn't tell a neighbor from a stranger.", "Talvez eu tenha algo. Uma mulher da Rua dos Trabalhadores viu gente passando naquela noite. Da janela dela não dá para distinguir um vizinho de um estranho."),
            Ln("Mads", "You think it was them?", "Acha que eram eles?"),
            G("I think they had a lot of crates to move, and that street would have let them. I can't prove more than that.", "Acho que tinham muito caixote para levar, e por aquela rua dava para passar. Mais do que isso, não consigo provar."),
            Ln("Mads", "West, then, through the forest. Is that enough for you?", "Oeste, então, pela floresta. Isso basta para você?")),
            Ln("Mads", "The western trail. Are we going?", "O rastro do oeste. Vamos?"));
        MTalk("Mads - The Eastern Trail", Lines(
            G("I may have something. Two men were assigned to the eastern gate, and nobody can tell me where both of them were.", "Talvez eu tenha algo. Dois homens estavam escalados para o portão leste, e ninguém sabe me dizer onde estavam os dois."),
            Ln("Mads", "So the gate was open?", "Então o portão estava livre?"),
            G("I didn't say that. The alarm was slow and everyone ran for the warehouse. Someone could have slipped out. I can't prove more than that.", "Não foi o que eu disse. O alarme demorou e todo mundo correu para o armazém. Dava para alguém escapar por ali. Mais do que isso, não consigo provar."),
            Ln("Mads", "East, then, over the ridge. Is that enough for you?", "Leste, então, pela encosta. Isso basta para você?")),
            Ln("Mads", "The eastern trail. Are we going?", "O rastro do leste. Vamos?"));
        MTalk("Mads - Two Trails", Lines(
            G("The eastern road fits what we know. But Liv's account also leaves the western route open.", "A estrada leste combina com o que sabemos. Mas o que a Liv contou também deixa a rota oeste em aberto."),
            Ln("Mads", "So we have two possible trails and no certainty.", "Então temos dois rastros possíveis e nenhuma certeza."),
            G("That's about the size of it.", "É por aí."),
            Ln("Mads", "We can't stay here trying to prove what may never be proven. Every hour puts them further away.", "Não dá para ficar aqui tentando provar o que talvez nunca se prove. Cada hora que passa, eles ficam mais longe."),
            Ln("Mads", "We'll have to make a choice. Which route gives us the better chance?", "Vamos ter que escolher. Qual caminho nos dá mais chance?")),
            Ln("Mads", "Two trails, Gunnar. Pick one.", "Dois rastros, Gunnar. Escolha um."));
        MTalk("Mads - On the Western Trail", Lines(
            Ln("Mads", "West, through the forest. They'll have the high ground and time to see us coming, so stay close.", "Oeste, pela floresta. Eles vão ter a vantagem e tempo para ver a gente chegando, então fiquem juntos.")));
        MTalk("Mads - On the Eastern Trail", Lines(
            Ln("Mads", "East, over the ridge. If we're quiet, they won't know we're there until it's too late.", "Leste, pela encosta. Se formos em silêncio, só vão perceber a gente quando for tarde demais.")));
        MTalk("Supervisor - While Gunnar Investigates", Lines(
            Ln("Supervisor", "Go wherever you need. The warehouse, the guard station, the workshop, the street. Tell them I sent you.", "Vá aonde precisar. O armazém, o posto da guarda, a oficina, a rua. Diga que fui eu que mandei.")));
        MTalk("Supervisor - Farewell", Lines(
            Ln("Supervisor", "I hope you find them. We can't afford another night like that one.", "Tomara que vocês encontrem essa gente. Não aguentamos outra noite como aquela.")));
        MTalk("Ingrid - While Gunnar Investigates", Lines(
            Ln("Ingrid", "Nobody here agrees on what happened that night. Have you noticed?", "Ninguém aqui conta a mesma história sobre aquela noite. Já reparou?")));
        MTalk("Ivar - While Gunnar Investigates", Lines(
            LnAs("IvarNpc", "Ivar", "Ivar", "Ivar", "They keep saying the attackers were fast. Nobody says how they knew where to go.", "Todo mundo repete que os invasores foram rápidos. Ninguém explica como sabiam para onde ir.")));
    }

    /// <summary>After the battle at the camp: both versions of the interrogation and of the report. The special ones need
    /// the conclusions of C1 and C2 (WorldMemory "finding:jernborough:railway_disrupted"). Wired when the camp exists.</summary>
    static void MAftermath()
    {
        const string B = "Raider";
        // the witnesses once the trail is chosen
        MTalk("Warehouse Supervisor - Afterwards", Lines(N("Warehouse Supervisor", "I'll have the shelves counted again before you're back.", "Vou mandar contar as prateleiras de novo antes de vocês voltarem.")));
        MTalk("Eirik - Afterwards", Lines(N("Eirik", "If you find our flour out there... never mind. Just come back in one piece.", "Se acharem a nossa farinha por lá... deixa pra lá. Só voltem inteiros.")));
        MTalk("Voss - Afterwards", Lines(N("Voss", "My men stay here. Someone has to hold this station.", "Os meus homens ficam aqui. Alguém tem que segurar esta estação.")));
        MTalk("Cedric - Afterwards", Lines(N("Cedric", "Good luck out there. I mean it.", "Boa sorte lá fora. De verdade.")));
        MTalk("Station Watchman - Afterwards", Lines(N("Station Watchman", "I'll keep my eyes open tonight. Both of them.", "Hoje eu fico de olho aberto. Os dois.")));
        MTalk("Foreman - Afterwards", Lines(N("Foreman", "We'll have that crane lifting again. You worry about the rest.", "A gente põe esse guindaste para funcionar. Do resto, cuidam vocês.")));
        MTalk("Mayinar - Afterwards", Lines(N("Mayinar", "Bring back whoever did this, and I'll have a word about how to treat a gearbox.", "Se trouxerem quem fez isso, eu ensino como se trata uma caixa de engrenagens.")));
        MTalk("Apprentice - Afterwards", Lines(N("Apprentice", "Are you really going after them?", "Vocês vão mesmo atrás deles?")));
        MTalk("Senior Mechanic - Afterwards", Lines(N("Senior Mechanic", "Every piece is still here. That's more than I can say for the food.", "As peças estão todas aqui. Já a comida, não posso dizer o mesmo.")));
        MTalk("Liv - Afterwards", Lines(N("Liv", "I'll leave the lamp in the window tonight.", "Hoje eu deixo a luz da janela acesa.")));
        MTalk("Haldor - Afterwards", Lines(N("Haldor", "Walk carefully. The road is worse after dark.", "Vão com cuidado. À noite a estrada é pior.")));
        MTalk("Solveig - Afterwards", Lines(N("Solveig", "People here sleep better knowing somebody's asking questions.", "O pessoal daqui dorme melhor sabendo que tem alguém fazendo perguntas.")));
        MTalk("Interrogation - Workshop Solved", Lines(
            Ln("Gunnar", "The crane. You disabled it before taking the supplies, didn't you?", "O guindaste. Vocês pararam ele antes de levar os suprimentos, não foi?"),
            N(B, "...", "..."),
            Ln("Gunnar", "It wasn't damaged beyond repair. Someone wanted it out of service, not destroyed.", "O estrago tinha conserto. Alguém queria ele parado, não destruído."),
            N(B, "You're asking the wrong questions.", "Você está fazendo as perguntas erradas."),
            Ln("Gunnar", "Then give me the right answers. Why interfere with the railway?", "Então me dê as respostas certas. Por que mexer com a ferrovia?"),
            N(B, "We were told to make sure the loading stopped. That was all.", "Mandaram a gente parar o carregamento. Só isso."),
            Ln("Gunnar", "To buy yourselves time?", "Para ganhar tempo?"),
            N(B, "To keep the station occupied. The longer they spent dealing with the machinery, the less attention they paid to the warehouse.", "Para manter a estação ocupada. Quanto mais tempo perdessem com as máquinas, menos iam prestar atenção no armazém."),
            Ln("Gunnar", "And the crane? You knew how long it would take to repair?", "E o guindaste? Vocês sabiam quanto tempo levaria para consertar?"),
            N(B, "Nobody gave us a deadline. Just told us not to break anything that couldn't be fixed.", "Ninguém falou em prazo. Só mandaram não quebrar nada que não tivesse conserto.")));
        MTalk("Interrogation - Basic", Lines(
            Ln("Gunnar", "Why steal those supplies? There were more valuable things in the warehouse.", "Por que roubar aquilo? Tinha coisa muito mais valiosa no armazém."),
            N(B, "We took what we needed.", "Pegamos o que precisava."),
            Ln("Gunnar", "Needed for what?", "Precisava para quê?"),
            N(B, "That's none of your business.", "Isso não é da sua conta."),
            Ln("Gunnar", "You crippled a railway station just to steal provisions?", "Vocês pararam uma estação inteira só para roubar mantimento?"),
            N(B, "We were told to get the supplies. That's what we did.", "Mandaram buscar os suprimentos. Foi o que a gente fez.")));
        MTalk("Mayor - Report (Basic)", Lines(
            Ln("Mayor", "So the missing supplies have been recovered, and the attackers dealt with?", "Então os suprimentos foram recuperados e o problema dos invasores está resolvido?"),
            Ln("Mads", "Yes. Their camp is no longer a concern.", "Sim. O acampamento deles não é mais problema."),
            Ln("Mayor", "Good. Jernborough cannot afford another disruption to its deliveries.", "Ótimo. Jernborough não pode se dar ao luxo de atrasar mais nenhuma entrega."),
            Ln("Gunnar", "They weren't ordinary thieves. They knew what they wanted.", "Não eram ladrões comuns. Sabiam o que queriam."),
            Ln("Mayor", "Perhaps. But the supplies are back, and the railway can resume its work. For now, that is what matters.", "Pode ser. Mas os suprimentos voltaram, e a ferrovia pode retomar o trabalho. Por enquanto, é isso que importa.")));
        MTalk("Mayor - Report (Workshop Solved)", Lines(
            Ln("Mayor", "So the missing supplies have been recovered, and the attackers dealt with?", "Então os suprimentos foram recuperados e o problema dos invasores está resolvido?"),
            Ln("Mads", "Yes. Their camp is no longer a concern.", "Sim. O acampamento deles não é mais problema."),
            Ln("Mayor", "Good. Jernborough cannot afford another disruption to its deliveries.", "Ótimo. Jernborough não pode se dar ao luxo de atrasar mais nenhuma entrega."),
            Ln("Gunnar", "There's something else. The crane at the rail workshop was sabotaged before the warehouse was hit.", "Tem mais uma coisa. O guindaste da oficina foi sabotado antes do ataque ao armazém."),
            Ln("Mayor", "Sabotaged?", "Sabotado?"),
            Ln("Gunnar", "Deliberately. The mechanism was interfered with, but the equipment wasn't destroyed. It was meant to stop working.", "De propósito. Mexeram no mecanismo, mas não destruíram a máquina. Era só para ela parar."),
            Ln("Mads", "Which delayed the loading operations and kept the station occupied while the supplies were taken.", "Isso atrasou o carregamento e manteve a estação ocupada enquanto levavam os suprimentos."),
            Ln("Mayor", "How long would it take to restore the equipment?", "Quanto tempo levaria para consertar?"),
            Ln("Gunnar", "That depends on the damage. But it wasn't beyond repair. They seemed to know exactly what they needed to disable.", "Depende do estrago. Mas tinha conserto. Parece que sabiam exatamente o que precisavam parar."),
            Ln("Mayor", "Then this was more than a robbery.", "Então isso foi mais do que um roubo."),
            Ln("Mads", "That's what we thought.", "Foi o que pensamos."),
            Ln("Mayor", "Someone wanted to know how much disruption a single piece of machinery could cause... and how quickly the railway could recover.", "Alguém queria saber quanto estrago uma única máquina parada pode causar... e em quanto tempo a ferrovia se recupera."),
            Ln("Gunnar", "You think they were testing it?", "O senhor acha que foi um teste?"),
            Ln("Mayor", "I think we should consider the possibility.", "Acho que devemos considerar a possibilidade."),
            Ln("Mayor", "An isolated incident is one thing. A coordinated effort against railway equipment would be another entirely.", "Um caso isolado é uma coisa. Uma ação coordenada contra a ferrovia seria outra bem diferente."),
            Ln("Mads", "We'll keep our eyes open.", "Vamos ficar de olhos abertos."),
            Ln("Mayor", "Do that. For now, you've done what I asked.", "Façam isso. Por ora, vocês fizeram o que eu pedi.")));
    }

    // =====================================================================================================  lines by someone named on the spot

    static DialogueLine LnAs(string id, string nameEn, string namePt, string portrait, string en, string pt)
    {
        var l = new DialogueLine { speakerID = id, speakerName = nameEn, displayTime = 3f, voiceVolume = 1f, localizedText = new LocalizedText(en, pt), localizedSpeakerName = new LocalizedText(nameEn, namePt) };
        if (!string.IsNullOrEmpty(portrait)) l.portrait = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Portraits/" + portrait + ".png");
        return l;
    }
}
