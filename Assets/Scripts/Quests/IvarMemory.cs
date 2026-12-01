using System.Collections.Generic;

/// <summary>
/// What the main character has learned (MemoryEntry assets): rumors bought from the errand boy, clues, names...
/// Kept as World Memory flags ("memory:&lt;id&gt;"), so it is saved with the game. Learning something new shows a
/// "NEW MEMORY" note; the codex lists everything in its MEMORIES tab, the newest first.
/// </summary>
public static class IvarMemory
{
    static readonly LocalizedText HNew = new LocalizedText("NEW MEMORY", "NOVA MEMÓRIA");
    static string Key(MemoryEntry m) => "memory:" + (string.IsNullOrEmpty(m.id) ? m.name : m.id);

    public static bool Knows(MemoryEntry m) => m != null && WorldMemory.Has(Key(m));

    public static bool Knows(string id)
    {
        foreach (MemoryEntry m in GameDatabase.Memories) if (m != null && (m.id == id || m.name == id)) return Knows(m);
        return false;
    }

    /// <summary>Ivar learns it (nothing happens if he already knew).</summary>
    public static void Learn(MemoryEntry m)
    {
        if (m == null || Knows(m)) return;
        WorldMemory.Set(Key(m));
        QuestLog.Notify(HNew.Current, m.title.Current);
    }

    /// <summary>Everything he knows, the newest first (the order the flags were learned in).</summary>
    public static List<MemoryEntry> Known()
    {
        var order = new List<string>(WorldMemory.All);
        var list = new List<MemoryEntry>();
        foreach (MemoryEntry m in GameDatabase.Memories) if (m != null && Knows(m)) list.Add(m);
        list.Sort((a, b) => order.IndexOf(Key(b)).CompareTo(order.IndexOf(Key(a))));
        return list;
    }
}
