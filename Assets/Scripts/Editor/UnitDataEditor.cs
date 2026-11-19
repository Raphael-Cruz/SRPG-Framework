using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The character sheet's Inspector: the normal fields, plus "Skills at this level" at the bottom - what the character
/// has in battle right now (class skills + its own Bonus Abilities, each by its "Unlocked At Level") and what comes later.
/// Changing Level, Class, Bonus Abilities or a skill's Unlocked At Level updates it at once.
/// </summary>
[CustomEditor(typeof(UnitData))]
public class UnitDataEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        var data = (UnitData)target;
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Skills at this level (Lv " + data.Level + ")", EditorStyles.boldLabel);

        // every skill the character can ever get: the class's and its own, sorted by unlock level
        var all = new List<(AbilityData skill, string from)>();
        if (data.CharacterClass != null && data.CharacterClass.Abilities != null)
            foreach (AbilityData a in data.CharacterClass.Abilities)
                if (a != null) all.Add((a, "class " + data.CharacterClass.name));
        if (data.BonusAbilities != null)
            foreach (AbilityData a in data.BonusAbilities)
                if (a != null && !all.Exists(x => x.skill == a)) all.Add((a, "own"));
        all.Sort((x, y) => x.skill.UnlockedAtLevel.CompareTo(y.skill.UnlockedAtLevel));

        if (all.Count == 0)
        {
            EditorGUILayout.HelpBox("No skills. Set a Character Class or drag skills into Bonus Abilities.", MessageType.Info);
            return;
        }

        List<AbilityData> now = data.GetAbilities();
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            foreach (var (skill, from) in all)
            {
                bool has = now.Contains(skill);
                using (new EditorGUILayout.HorizontalScope())
                {
                    var style = new GUIStyle(EditorStyles.label);
                    if (!has) style.normal.textColor = Color.gray;
                    string mark = has ? "✓ " : "    ";
                    string kind = skill.SkillType == AbilityType.Active ? "" : " (" + skill.SkillType + ")";
                    EditorGUILayout.LabelField(mark + skill.GetDisplayName() + kind, style);
                    EditorGUILayout.LabelField("Lv " + skill.UnlockedAtLevel + "  ·  " + from, style, GUILayout.Width(170));
                    if (GUILayout.Button("Edit", EditorStyles.miniButton, GUILayout.Width(40))) Selection.activeObject = skill;
                }
            }
        }
        EditorGUILayout.HelpBox("A skill shows in battle when it is in the class or in Bonus Abilities AND its Unlocked At " +
                                "Level <= this character's Level. Only Active skills appear in the Skills window.", MessageType.None);
    }
}
