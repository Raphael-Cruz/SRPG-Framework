using System;
using UnityEngine;

/// <summary>
/// The in-game day. Day 1 is the first day in Kirkestrand. Time only moves when the party SLEEPS in the War Room
/// (+1 day, RestBed) or is AWAY on a deployed operation (+the quest's Days Away, QuestDeploy). Walking, talking and
/// menus take no time.
///
/// AdvanceTime(days, rested) runs the DAILY part once per day, in order (so several days at once still happen in
/// chronological order): the day number, quests out of time expire, quests become available, then DayChanged (the
/// world reacts: QuestPresence...). The REST part (Rested: recovery, night talks) runs once at the end, and only when
/// the party slept - an operation of 5 days does not bring 5 nights of events.
/// Saved by SaveSystem (Day / Load).
/// </summary>
public static class GameCalendar
{
    static int _day = 1;
    static bool _advancing;

    public static int Day => _day;
    /// <summary>True while days are being processed (a second request is ignored).</summary>
    public static bool Advancing => _advancing;

    /// <summary>A new day began (the new day's number). Raised once per day, also when several days pass at once.</summary>
    public static event Action<int> DayChanged;
    /// <summary>The party slept (after the day changed): recovery, night events.</summary>
    public static event Action Rested;

    static readonly LocalizedText DayWord = new LocalizedText("DAY", "DIA");

    /// <summary>"DAY 3" / "DIA 3".</summary>
    public static string Label(int day) => DayWord.Current + " " + day;

    /// <summary>The night passes in the War Room: one day, with rest.</summary>
    public static void EndDay() => AdvanceTime(1, true);

    /// <summary>Moves the calendar on by some days, one day at a time. rested = the party slept (the rest part runs
    /// once, at the end).</summary>
    public static void AdvanceTime(int days, bool rested)
    {
        if (days <= 0 || _advancing) return;
        _advancing = true;
        try
        {
            for (int i = 0; i < days; i++)
            {
                _day++;
                QuestLog.OnNewDay();
                DayChanged?.Invoke(_day);
            }
        }
        finally { _advancing = false; }
        if (rested) Rested?.Invoke();
    }

    /// <summary>A saved game: puts the day back (nothing is processed again).</summary>
    public static void Load(int day) { _day = Mathf.Max(1, day); DayChanged?.Invoke(_day); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _day = 1; _advancing = false; DayChanged = null; Rested = null; }

    /// <summary>A new game / a game being loaded starts from day 1 again (events stay connected).</summary>
    public static void ResetDay() { _day = 1; }
}
