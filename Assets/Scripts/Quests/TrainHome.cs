using UnityEngine;

/// <summary>
/// The way home from a trip (ExpeditionTrip), e.g. the conductor by the train in Jernborough. Put it next to an
/// NPCDialogueTrigger + QuestDialogue: when one of its quest talks ends, the player is asked "Take the train back to
/// Kirkestrand?" and, on yes, the party goes home (the trip's Days Away pass, the player wakes up in the War Room).
/// Outside a trip (the scene tested on its own) it only says so in the Console.
/// </summary>
[RequireComponent(typeof(QuestDialogue))]
public class TrainHome : MonoBehaviour
{
    public LocalizedText question = new LocalizedText(
        "Take the train back to Kirkestrand?\nThe investigation can go on later: the party can come back from the War Room.",
        "Pegar o trem de volta para Kirkestrand?\nA investigação pode continuar depois: o grupo pode voltar a partir do War Room.");
    public LocalizedText yes = new LocalizedText("Board", "Embarcar");
    public LocalizedText no = new LocalizedText("Not yet", "Ainda não");

    QuestDialogue _talk;

    void OnEnable() { _talk = GetComponent<QuestDialogue>(); if (_talk != null) _talk.Ended += Ask; }
    void OnDisable() { if (_talk != null) _talk.Ended -= Ask; }

    void Ask(QuestDialogue.Entry e)
    {
        if (ExpeditionTrip.Current == null) { Debug.Log("[TrainHome] not on a trip (scene played on its own): nothing to go back to."); return; }
        ConfirmPopupUI.Ask(question.Current, ok => { if (ok) ExpeditionTrip.Return(); }, yes.Current, no.Current);
    }
}
