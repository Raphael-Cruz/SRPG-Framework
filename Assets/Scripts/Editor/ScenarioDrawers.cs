using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Shows only the fields that matter for the chosen trigger / action type,
// plus a short plain-language hint, so the director is easy to fill in.
public static class ScenarioDrawerUtil
{
    public const float Line = 18f;
    public const float Gap = 2f;

    public static float Height(SerializedProperty p, string[] names)
    {
        float h = 0f;
        foreach (string n in names)
            h += EditorGUI.GetPropertyHeight(p.FindPropertyRelative(n), true) + Gap;
        return h;
    }

    public static Rect Draw(Rect r, SerializedProperty p, string[] names)
    {
        foreach (string n in names)
        {
            SerializedProperty child = p.FindPropertyRelative(n);
            r.height = EditorGUI.GetPropertyHeight(child, true);
            EditorGUI.PropertyField(r, child, true);
            r.y += r.height + Gap;
        }
        return r;
    }
}

[CustomPropertyDrawer(typeof(ScenarioAction))]
public class ScenarioActionDrawer : PropertyDrawer
{
    private static string[] Fields(ScenarioActionType t)
    {
        switch (t)
        {
            case ScenarioActionType.PlayDialogue:      return new[] { "type", "dialogue" };
            case ScenarioActionType.ShowPhaseBanner:   return new[] { "type", "useCurrentPhase", "bannerPhase", "bannerDuration" };
            case ScenarioActionType.PlayBGM:           return new[] { "type", "music" };
            case ScenarioActionType.TriggerUnityEvent: return new[] { "type", "unityEvent" };
            case ScenarioActionType.FocusCamera:       return new[] { "type", "cameraTarget", "cameraInstant" };
            case ScenarioActionType.PlaySFX:           return new[] { "type", "sfx", "sfxVolume", "duckMusic", "duckLevel" };
            case ScenarioActionType.ShowBattleStart:   return new[] { "type", "battleStartHold" };
            case ScenarioActionType.ShowTip:           return new[] { "type", "tip" };
            case ScenarioActionType.FocusPosition:     return new[] { "type", "cameraPoint", "cameraInstant" };
            case ScenarioActionType.CameraShot:        return new[] { "type", "cameraPoint", "shotFieldOfView", "shotBlend" };
            default:                                   return new[] { "type", "delaySeconds" };
        }
    }

    private static string[] Active(SerializedProperty p)
    {
        var type = (ScenarioActionType)p.FindPropertyRelative("type").enumValueIndex;
        string[] f = Fields(type);

        // With "Use Current Phase" the Banner Phase choice is ignored.
        if (type == ScenarioActionType.ShowPhaseBanner && p.FindPropertyRelative("useCurrentPhase").boolValue)
            f = new[] { "type", "useCurrentPhase", "bannerDuration" };
        else if (type == ScenarioActionType.ShowPhaseBanner)
            f = new[] { "type", "useCurrentPhase", "bannerPhase", "bannerDuration" };

        // "Run With Next" is available on every action, right under the type.
        var withFlag = new System.Collections.Generic.List<string>(f);
        withFlag.Insert(1, "runWithNext");
        withFlag.Insert(2, "runOnce");
        return withFlag.ToArray();
    }

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        return ScenarioDrawerUtil.Height(property, Active(property)) + 6f;
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);
        EditorGUI.DrawRect(new Rect(position.x - 2, position.y, 2, position.height - 4f), new Color(0.3f, 0.6f, 1f, 0.6f));
        ScenarioDrawerUtil.Draw(new Rect(position.x + 6, position.y + 2, position.width - 6, 0), property, Active(property));
        EditorGUI.EndProperty();
    }
}

[CustomPropertyDrawer(typeof(ScenarioEvent))]
public class ScenarioEventDrawer : PropertyDrawer
{
    private static string Hint(ScenarioTriggerType t)
    {
        switch (t)
        {
            case ScenarioTriggerType.OnBattleStart:     return "Dispara assim que a batalha começa, antes do primeiro turno.";
            case ScenarioTriggerType.OnRoundStart:      return "Dispara no início do round indicado (Round).";
            case ScenarioTriggerType.OnPhaseChange:     return "Dispara quando o turno passa para outro lado (Player / Ally / Enemy). 'Any' = qualquer mudança.";
            case ScenarioTriggerType.OnUnitHealthBelow: return "Dispara quando a unidade (UnitData) fica com menos de X% de HP.";
            case ScenarioTriggerType.OnUnitDeath:       return "Dispara quando a unidade (UnitData) é derrotada. Fall: Any = qualquer queda; Knocked Out = só nocaute (volta depois da batalha); Died = só morte de vez.";
            default:                                    return "Só dispara por código ou UnityEvent: director.TriggerEvent(\"nome\").";
        }
    }

    private static string[] Fields(SerializedProperty p)
    {
        var t = (ScenarioTriggerType)p.FindPropertyRelative("trigger").enumValueIndex;
        var list = new List<string> { "eventName", "trigger" };

        switch (t)
        {
            case ScenarioTriggerType.OnRoundStart:      list.Add("round"); break;
            case ScenarioTriggerType.OnPhaseChange:     list.Add("phase"); break;
            case ScenarioTriggerType.OnUnitHealthBelow: list.Add("targetUnit"); list.Add("healthPercent"); break;
            case ScenarioTriggerType.OnUnitDeath:       list.Add("targetUnit"); list.Add("fall"); break;
        }

        list.Add("requiresAlive");
        list.Add("oneShot");
        list.Add("actions");
        return list.ToArray();
    }

    private float HintHeight(SerializedProperty p, float width)
    {
        var t = (ScenarioTriggerType)p.FindPropertyRelative("trigger").enumValueIndex;
        return EditorStyles.helpBox.CalcHeight(new GUIContent(Hint(t)), width);
    }

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        float width = EditorGUIUtility.currentViewWidth - 50f;
        return ScenarioDrawerUtil.Height(property, Fields(property)) + HintHeight(property, width) + 12f;
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);

        Rect box = new Rect(position.x - 4, position.y, position.width + 8, position.height - 4f);
        EditorGUI.DrawRect(box, new Color(0f, 0f, 0f, 0.12f));

        Rect r = new Rect(position.x + 4, position.y + 4, position.width - 8, 0);

        // Fields up to and including the trigger-specific ones, then the hint.
        string[] fields = Fields(property);
        string[] head = new string[fields.Length - 3];
        System.Array.Copy(fields, 0, head, 0, head.Length);
        string[] tail = { "requiresAlive", "oneShot", "actions" };

        r = ScenarioDrawerUtil.Draw(r, property, head);
        r.height = HintHeight(property, r.width);
        EditorGUI.HelpBox(r, Hint((ScenarioTriggerType)property.FindPropertyRelative("trigger").enumValueIndex), MessageType.Info);
        r.y += r.height + ScenarioDrawerUtil.Gap;
        ScenarioDrawerUtil.Draw(r, property, tail);

        EditorGUI.EndProperty();
    }
}
