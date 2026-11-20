using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A character's level and EXP (UnitData.Level / UnitData.Exp). In the EDITOR the changes made in play mode are put
/// back when play mode ends, so testing battles does not level up the character sheets for good (a save system will
/// keep the real progress). In a build they simply stay for the session.
/// </summary>
public static class UnitProgress
{
    static readonly Dictionary<UnitData, (int level, int exp)> _original = new Dictionary<UnitData, (int, int)>();

    public static int GetExp(UnitData d) => d != null ? d.Exp : 0;

    public static void Set(UnitData d, int level, int exp)
    {
        if (d == null) return;
        if (!_original.ContainsKey(d)) _original[d] = (d.Level, d.Exp);
        d.Level = Mathf.Max(1, level);
        d.Exp = Mathf.Max(0, exp);
    }

#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
    static void Hook()
    {
        UnityEditor.EditorApplication.playModeStateChanged += s =>
        {
            if (s != UnityEditor.PlayModeStateChange.ExitingPlayMode) return;
            foreach (var kv in _original)
                if (kv.Key != null) { kv.Key.Level = kv.Value.level; kv.Key.Exp = kv.Value.exp; }
            _original.Clear();
        };
    }
#endif
}
