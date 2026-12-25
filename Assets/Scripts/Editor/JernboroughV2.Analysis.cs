// Jernborough - the ANALYSIS page of Gunnar's journal (2026-12-23): one testimony + one piece of evidence. Fills what the
// case asset does not have yet (Gunnar's notes, near misses) and makes sure every entry belongs to one connection only.
// Texts already written in the asset stay.
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static partial class JernboroughBuilder
{
    [MenuItem("Tools/SRPG/Jernborough v2/Mission/1b. Analysis Notes (fills what is missing)")]
    static void AnalysisContentMenu() { Debug.Log("[Jernborough] " + AnalysisContent()); }

    public static string AnalysisContent()
    {
        var cs = AssetDatabase.LoadAssetAtPath<CaseData>(CasePath);
        if (cs == null) return "no case asset";
        int n = 0;

        // the roster was in two connections, and Mayinar's own statement is a context note: other entries take their place
        void Pair(string id, string oldA, string oldB, string a, string b)
        {
            var c = cs.ConnectionOf(id);
            if (c == null || c.a != V2ClueAsset(oldA) || c.b != V2ClueAsset(oldB)) return;
            c.a = V2ClueAsset(a); c.b = V2ClueAsset(b); n++;
        }
        Pair("guards_b", "unverified_positions", "duty_roster", "unverified_positions", "incident_log");
        Pair("workshop_c1", "mayinar_statement", "disabled_crane", "crane_inspection", "disabled_crane");
        var may = cs.ConnectionOf("workshop_c1");
        if (may != null && may.question.en == "Did Mayinar know more than he admitted?")
        {
            may.question = Tx("What does Mayinar have to do with the crane?", "O que Mayinar tem a ver com o guindaste?");
            may.optionA.text = Tx("He was the last one to work on the crane. He may know more than he's telling.", "Ele foi o último a mexer no guindaste. Talvez saiba mais do que está contando.");
        }

        void Note(string id, string en, string pt)
        {
            var c = cs.ConnectionOf(id);
            if (c == null || !string.IsNullOrEmpty(c.note.en)) return;
            c.note = Tx(en, pt); n++;
        }
        Note("warehouse_a", "They left with food, medicine and oil.\n\nThe right shelves were emptied. Nothing else was touched.", "Levaram comida, remédio e óleo.\n\nEsvaziaram as prateleiras certas e não mexeram em mais nada.");
        Note("warehouse_b", "Weapons and parts, all still sealed.\n\nThey stood right next to them and walked away.", "Armas e peças, tudo ainda lacrado.\n\nEstavam bem do lado e foram embora sem levar.");
        Note("warehouse_c", "Locked every night. Too many keys around.\n\nAnd even so, they cut the padlock.", "Trancado toda noite. Chave demais por aí.\n\nMesmo assim, cortaram o cadeado.");
        Note("guards_a", "The guards showed up late, each on his own.\n\nThe bell works. But not everyone can hear it.", "Os guardas chegaram tarde, cada um por si.\n\nO sino funciona. Só que nem todo mundo escuta.");
        Note("guards_b", "Voss won't swear his men stayed at the eastern exit.\n\nAnd the log doesn't say when they left.", "Voss não garante que os homens dele ficaram na saída leste.\n\nE o livro não diz a que horas saíram.");
        Note("guards_c", "They crossed the yard without hesitating.\n\nThe roster on the wall says where every guard stands.", "Cruzaram o pátio sem hesitar.\n\nE a escala na parede diz onde fica cada guarda.");
        Note("workshop_c1", "Mayinar was the last one to work on the crane.\n\nSomeone tampered with the lock. The rest is intact.", "Mayinar foi o último a cuidar do guindaste.\n\nMexeram na trava. O resto está inteiro.");
        Note("workshop_c2", "One small part is enough to stop the crane.\n\nAnd here they are, set aside with care.", "Basta uma peça pequena para parar o guindaste.\n\nE aqui estão elas, separadas com cuidado.");
        Note("workshop_c3", "Half the station has a key to the workshop.\n\nAnd the book is right there, for anyone to read.", "Meia estação tem a chave da oficina.\n\nE o livro fica ali, para quem quiser ler.");
        Note("street", "Liv saw people go by. No faces.\n\nFrom that window, I wouldn't have seen any either.", "Liv viu gente passando. Nenhum rosto.\n\nDaquela janela, eu também não veria.");

        if (cs.nearMisses.Count == 0)
        {
            void Near(string a, string b, string en, string pt) { cs.nearMisses.Add(new CaseData.NearMiss { a = V2ClueAsset(a), b = V2ClueAsset(b), note = Tx(en, pt) }); n++; }
            Near("missing_supplies", "untouched_crates", "These crates are what they left behind.\n\nI need to see what they took.", "Esses caixotes são o que ficou.\n\nPreciso olhar para o que levaram.");
            Near("untouched_cargo", "empty_shelves", "The shelves show what they took.\n\nThis is about what they left behind.", "As prateleiras mostram o que levaram.\n\nA questão aqui é o que ficou para trás.");
            Near("unobserved_intrusion", "cut_padlock", "Nobody saw it, and a padlock doesn't talk.\n\nWho could open that door without cutting anything?", "Ninguém viu, e cadeado não fala.\n\nQuem conseguia abrir aquela porta sem cortar nada?");
            Near("delayed_response", "incident_log", "The log confirms the delay.\n\nIt doesn't explain it. Why did they take so long to hear?", "O livro confirma o atraso.\n\nMas não explica. Por que demoraram tanto para ouvir?");
            Near("unverified_positions", "duty_roster", "The roster says who should have been there.\n\nI need something that says when they left.", "A escala diz quem devia estar lá.\n\nPreciso de algo que diga a que horas saíram.");
            Near("security_routine", "duty_roster", "The routine is on the wall. That much I know.\n\nThe question is who acted as if they had read it.", "A rotina está na parede. Isso eu já sei.\n\nA questão é quem agiu como se tivesse lido.");
            Near("damaged_machinery", "disabled_crane", "It's the same crane, and we know it was no accident.\n\nWho was the last one to touch it?", "É o mesmo guindaste, e acidente não foi.\n\nQuem foi o último a mexer nele?");
            Near("damaged_machinery", "displaced_components", "These parts weren't broken. They were taken out.\n\nThat takes someone who knows what he's doing.", "Essas peças não quebraram. Foram tiradas.\n\nIsso é coisa de quem sabe o que está fazendo.");
            Near("crane_inspection", "maintenance_record", "The book says the same as the foreman.\n\nI'd better look at the crane itself.", "O livro diz o mesmo que o mestre.\n\nMelhor olhar o próprio guindaste.");
            Near("selective_interference", "disabled_crane", "One small part, he said.\n\nThe crane won't tell me which. The parts might.", "Uma peça pequena, ele disse.\n\nO guindaste não me diz qual. As peças talvez digam.");
            Near("unidentified_passersby", "street_lamp", "The dark explains part of it.\n\nBut what could she really see from up there?", "O escuro explica uma parte.\n\nMas o que dava para ver de verdade lá de cima?");
        }
        if (cs.noMatchNotes.Count == 0)
        {
            cs.noMatchNotes = new List<LocalizedText>
            {
                Tx("No.\n\nOne thing has nothing to do with the other.", "Não.\n\nUma coisa não tem nada a ver com a outra."),
                Tx("This makes no sense.\n\nI'm forcing it.", "Isso não faz sentido.\n\nEstou forçando a barra."),
                Tx("I can't find a link between these two.\n\nBetter to look at it another way.", "Não vejo ligação entre as duas coisas.\n\nMelhor olhar por outro lado."),
            };
            n += 3;
        }

        // the rule of the page: a testimony with a piece of evidence, each used once
        var seen = new HashSet<ClueData>(); string bad = "";
        foreach (var c in cs.connections)
            if (c.a == null || c.b == null || c.a.category != ClueData.Category.Testimony || c.b.category != ClueData.Category.Evidence || !seen.Add(c.a) || !seen.Add(c.b)) bad += " " + c.id;
        EditorUtility.SetDirty(cs);
        AssetDatabase.SaveAssets();
        return "analysis: " + n + " texts written" + (bad == "" ? ", every connection is a testimony + an evidence used once" : ", CHECK:" + bad);
    }
}
