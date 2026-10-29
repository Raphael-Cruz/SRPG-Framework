using System;
using System.Collections.Generic;
using UnityEngine;

// The artwork for modifiers and attributes (the "medallion" icons).
// Filled automatically by SRPG > Setup Modifier Icons; lives in Assets/Resources/GameIconLibrary.asset.
// Status effect icons are in StatusIconLibrary (the same menu fills it).
[CreateAssetMenu(fileName = "GameIconLibrary", menuName = "SRPG/UI/Game Icon Library")]
public class GameIconLibrary : ScriptableObject
{
    [Serializable]
    public class ModifierEntry
    {
        public CombatModifierType type;
        public Sprite icon;
    }

    [Serializable]
    public class AttributeEntry
    {
        [Tooltip("HP, STR, DEX, DEF, RES, MOV, CRIT, RANGE, AP, SP")]
        public string attribute;
        public Sprite icon;
    }

    public List<ModifierEntry> modifiers = new List<ModifierEntry>();
    public List<AttributeEntry> attributes = new List<AttributeEntry>();

    private static GameIconLibrary cached;
    private static bool searched;

    public static GameIconLibrary Instance
    {
        get
        {
            if (!searched)
            {
                cached = Resources.Load<GameIconLibrary>("GameIconLibrary");
                searched = true;
            }
            return cached;
        }
    }

    public Sprite Get(CombatModifierType type)
    {
        foreach (ModifierEntry e in modifiers)
            if (e != null && e.type == type && e.icon != null) return e.icon;
        return null;
    }

    public Sprite Get(string attribute)
    {
        foreach (AttributeEntry e in attributes)
            if (e != null && e.icon != null &&
                string.Equals(e.attribute, attribute, StringComparison.OrdinalIgnoreCase)) return e.icon;
        return null;
    }
}
