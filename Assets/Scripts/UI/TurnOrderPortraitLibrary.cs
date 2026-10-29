using System;
using System.Collections.Generic;
using UnityEngine;

// Maps a portrait ID to its sprite in Assets/Art/Portraits/TurnOrder.
// The ID is the file name without extension (Gunnar.png -> "Gunnar").
// Filled automatically by the editor (SRPG > Sync Turn Order Portraits, and
// whenever files in that folder are imported), so you never fill it by hand.
[CreateAssetMenu(fileName = "TurnOrderPortraitLibrary", menuName = "SRPG/UI/Turn Order Portrait Library")]
public class TurnOrderPortraitLibrary : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public string id;
        public Sprite sprite;
    }

    public List<Entry> entries = new List<Entry>();

    public Sprite Get(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;

        foreach (Entry e in entries)
        {
            if (e != null && e.sprite != null &&
                string.Equals(e.id, id, StringComparison.OrdinalIgnoreCase))
                return e.sprite;
        }
        return null;
    }

    // Looks up a spawned unit by its GameObject name, tolerating small naming
    // differences between prefab and portrait file, e.g.
    //   "Bandit_Knight_Mace2(Clone)"  ->  "Knight_with_Mace2"
    //   "Bandit_Knight_Shield"        ->  "Knight_with_shield"
    // Exact IDs (Get) always win; this is only a last-resort fallback.
    public Sprite GetByObjectName(string objectName)
    {
        string key = Normalize(objectName);
        if (key.Length == 0) return null;

        foreach (Entry e in entries)
        {
            if (e != null && e.sprite != null && Normalize(e.id) == key)
                return e.sprite;
        }
        return null;
    }

    private static string Normalize(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";

        s = s.ToLowerInvariant().Replace("(clone)", "");
        s = s.Replace("bandit", "").Replace("with", "");

        var sb = new System.Text.StringBuilder();
        foreach (char c in s)
            if (char.IsLetterOrDigit(c)) sb.Append(c);
        return sb.ToString();
    }
}
