using System;
using System.Collections.Generic;
using UnityEngine;

// Your own artwork for the status icons. Optional: without an icon for a status,
// a colored circle with a short label is drawn instead.
//
// Setup: Create > SRPG > UI > Status Icon Library, name it  StatusIconLibrary
// and put it in any folder called  Resources  (e.g. Assets/Resources/StatusIconLibrary.asset).
// Then drag one sprite per status effect.
[CreateAssetMenu(fileName = "StatusIconLibrary", menuName = "SRPG/UI/Status Icon Library")]
public class StatusIconLibrary : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public StatusEffectType type;
        public Sprite icon;
    }

    public List<Entry> icons = new List<Entry>();

    private static StatusIconLibrary cached;
    private static bool searched;

    public static StatusIconLibrary Instance
    {
        get
        {
            if (!searched)
            {
                cached = Resources.Load<StatusIconLibrary>("StatusIconLibrary");
                searched = true;
            }
            return cached;
        }
    }

    public Sprite Get(StatusEffectType type)
    {
        foreach (Entry e in icons)
            if (e != null && e.type == type && e.icon != null) return e.icon;
        return null;
    }
}
