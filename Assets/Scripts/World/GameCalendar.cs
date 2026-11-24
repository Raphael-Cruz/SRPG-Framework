using System;
using UnityEngine;

/// <summary>
/// The in-game day. Day 1 is the first day in Kirkestrand; every night slept (RestBed) is one more day.
/// Quests use it for time limits (QuestData.timeLimitDays) and for things that happen days later
/// (QuestCondition.afterDays). A save system will store Day / Load(day).
/// </summary>
public static class GameCalendar
{
    static int _day = 1;

    public static int Day => _day;

    /// <summary>A new day began (the new day's number).</summary>
    public static event Action<int> DayChanged;

    static readonly LocalizedText DayWord = new LocalizedText("DAY", "DIA");

    /// <summary>"DAY 3" / "DIA 3".</summary>
    public static string Label(int day) => DayWord.Current + " " + day;

    /// <summary>The night passes: the next day begins (quests out of time fail).</summary>
    public static void EndDay()
    {
        _day++;
        QuestLog.OnNewDay();
        DayChanged?.Invoke(_day);
    }

    public static void Load(int day) { _day = Mathf.Max(1, day); DayChanged?.Invoke(_day); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _day = 1; DayChanged = null; }
}
