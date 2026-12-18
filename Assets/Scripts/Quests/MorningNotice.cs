using UnityEngine;

/// <summary>
/// At the start of a new day, if a main quest now keeps the days from passing because someone waits for the party
/// (QuestStage.restLockAfterDays / QuestData.interludeRestLockAfterDays - e.g. Mads after two days off), the player
/// is told right away: "MADS IS WAITING FOR YOU" (the stage's Rest Lock Notice / the quest's Interlude Rest Lock
/// Notice) with the lock text under it. The quest toast waits for the black screen and the DAY card to go.
/// </summary>
public static class MorningNotice
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        GameCalendar.DayChanged -= OnDay;
        GameCalendar.DayChanged += OnDay;
    }

    static void OnDay(int day)
    {
        if (!GameCalendar.Advancing) return;   // a saved game being loaded: not a new morning
        foreach (QuestData q in QuestLog.All())
        {
            if (q == null || q.kind != QuestKind.Main || !QuestLog.IsActive(q)) continue;
            QuestStage st = q.StageAt(QuestLog.StageOf(q));
            if (st == null || st.restLockAfterDays <= 0 || QuestLog.DaysInStage(q) < st.restLockAfterDays) continue;
            if (!string.IsNullOrEmpty(st.restLockNotice.en)) QuestLog.Notify(st.restLockNotice.Current, st.restLockText.Current);
            return;
        }
        QuestData w = RestBed.InterludeExpecting();
        if (w != null && !string.IsNullOrEmpty(w.interludeRestLockNotice.en))
            QuestLog.Notify(w.interludeRestLockNotice.Current, w.interludeRestLockText.Current);
    }
}
