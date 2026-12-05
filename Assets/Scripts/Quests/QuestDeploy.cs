using UnityEngine;

/// <summary>
/// Sends the party on a deployable quest (QuestData.deployable): its Deploy Objectives are done (the party left),
/// its battle map is loaded on top of the city (the city sleeps and comes back as it was, the player back in the
/// War Room). When the operation ends - won or lost - the quest's Days Away pass (the party was out of the city;
/// other quests may expire meanwhile, this one does not), and if it was WON its Battle Objectives are done.
/// Used by the War Room's codex (DEPLOY), after the player confirmed.
/// </summary>
public static class QuestDeploy
{
    static readonly LocalizedText HBack = new LocalizedText("BACK IN KIRKESTRAND", "DE VOLTA A KIRKESTRAND");
    static readonly LocalizedText TAway = new LocalizedText("{0} - the party was away for {1} day{2}.", "{0} - o grupo esteve fora por {1} dia{2}.");

    public static bool Go(QuestData q)
    {
        if (q == null || !q.CanDeploy)
        {
            if (q != null && q.deployable && !q.BattleSceneExists) Debug.LogWarning("[QuestDeploy] '" + q.name + "': the battle scene '" + q.battleScene + "' is not in the Build Profile.");
            return false;
        }
        // a trip to a place the party walks around in (Jernborough...): back by its train, see ExpeditionTrip
        if (DemoLock.Locks(q)) { ConfirmPopupUI.Tell(DemoLock.TrainMessage.Current); return false; }   // demo build: the train is closed
        if (RestBed.TripLocked(q)) return false;   // a main quest needs the party today: no side trip of days
        if (q.IsTravel) return ExpeditionTrip.Go(q);
        foreach (string id in q.deployObjectives) if (!string.IsNullOrEmpty(id)) QuestLog.Complete(q, id);
        QuestLog.Deployed = q;
        System.Action<bool> done = won =>
        {
            // the days away pass whatever the result; this quest cannot expire while they are out
            int days = Mathf.Max(0, q.daysAway);
            GameCalendar.AdvanceTime(days, false);
            QuestLog.Deployed = null;
            if (won) foreach (string id in q.battleObjectives) if (!string.IsNullOrEmpty(id)) QuestLog.Complete(q, id);
            // the party slept away from home: the player wakes up by the bed of the room he left from (the War Room)
            if (days > 0) RestBed.InCurrentDistrict()?.WakeUpAfterTrip();
            if (days > 0) QuestLog.Notify(HBack.Current, string.Format(TAway.Current, GameCalendar.Label(GameCalendar.Day), days, days == 1 ? "" : "s"));
        };
        if (ExplorationDistrict.Any) { ExplorationDistrict.GoToBattle(q.battleScene, done); return true; }
        // not in the city (e.g. testing a scene on its own): a plain battle trip
        QuestLog.Deployed = null;
        GameManager.Ensure().GoToBattleScene(q.battleScene);
        return true;
    }
}
