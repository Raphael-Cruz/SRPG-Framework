using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The end of an investigation: the player picks one of the OPEN routes of the case (or keeps investigating). Started
/// by a QuestDialogue entry with "Decide Route Of" (Mads) once its talk ends.
/// </summary>
public static class RouteDecision
{
    static readonly LocalizedText Header = new LocalizedText("CHOOSE YOUR APPROACH", "ESCOLHA O CAMINHO");
    static readonly LocalizedText TOne = new LocalizedText("Only one trail holds up so far.", "Por enquanto, só um rastro se sustenta.");
    static readonly LocalizedText TMany = new LocalizedText("Nothing rules out either trail. Someone has to choose.", "Nada descarta nenhum dos dois rastros. Alguém precisa escolher.");
    static readonly LocalizedText Later = new LocalizedText("Keep investigating.", "Continuar investigando.");
    static readonly LocalizedText Sure = new LocalizedText("Follow this trail?\nThe investigation in Jernborough ends here.", "Seguir esse rastro?\nA investigação em Jernborough termina aqui.");
    static readonly LocalizedText Yes = new LocalizedText("Let's go", "Vamos"), No = new LocalizedText("Not yet", "Ainda não");

    public static void Begin(CaseData cs)
    {
        if (cs == null || CaseLog.IsSolved(cs)) return;
        var open = new List<CaseData.Route>();
        foreach (var r in cs.routes) if (CaseLog.IsOpen(r)) open.Add(r);
        if (open.Count == 0) return;
        var options = new List<ChoicePanelUI.Option>();
        foreach (var r in open) options.Add(new ChoicePanelUI.Option(r.title.Current + "  -  " + r.approach.Current, r.text.Current));
        options.Add(new ChoicePanelUI.Option(Later.Current));
        ChoicePanelUI.Show(Header.Current, (open.Count > 1 ? TMany : TOne).Current, options, 0, i =>
        {
            if (i < 0 || i >= open.Count) return;
            ConfirmPopupUI.Ask(Sure.Current, ok => { if (ok) CaseLog.ChooseRoute(cs, open[i]); }, Yes.Current, No.Current);
        });
    }
}
