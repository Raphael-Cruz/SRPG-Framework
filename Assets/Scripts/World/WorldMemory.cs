using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What the world remembers for the whole game session: an NPC's first-time talk already heard, an ambient
/// conversation already played, a one-shot trigger already used... Each fact is a key made from the scene and the
/// object's place in it (WorldMemory.KeyOf), so it survives even if the scene is loaded again.
/// (The exploration scenes are kept alive - deactivated, never destroyed - so their objects remember by themselves;
/// this is the safety net for a scene that does get reloaded, and the place a save system will read from.)
/// </summary>
public static class WorldMemory
{
    static readonly HashSet<string> _flags = new HashSet<string>();

    public static bool Has(string key) => !string.IsNullOrEmpty(key) && _flags.Contains(key);

    public static void Set(string key) { if (!string.IsNullOrEmpty(key) && _flags.Add(key)) Changed?.Invoke(); }

    /// <summary>No longer true (e.g. the player changed their mind about a conclusion).</summary>
    public static void Forget(string key) { if (!string.IsNullOrEmpty(key) && _flags.Remove(key)) Changed?.Invoke(); }

    /// <summary>Something new was remembered (or a save was loaded): e.g. QuestPresence checks its flag again.</summary>
    public static event System.Action Changed;

    /// <summary>"Scene/Path/To/Object:what" - stable while the object keeps its name and place.</summary>
    public static string KeyOf(Component c, string what)
    {
        if (c == null) return null;
        var parts = new List<string>();
        for (Transform t = c.transform; t != null; t = t.parent) parts.Insert(0, t.name);
        return c.gameObject.scene.name + "/" + string.Join("/", parts) + ":" + what;
    }

    /// <summary>Everything remembered (for a future save file).</summary>
    public static IEnumerable<string> All => _flags;

    public static void Load(IEnumerable<string> keys) { _flags.Clear(); if (keys != null) foreach (string k in keys) _flags.Add(k); Changed?.Invoke(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _flags.Clear(); Changed = null; }
}
