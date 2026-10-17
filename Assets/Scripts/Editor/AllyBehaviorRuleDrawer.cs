using UnityEditor;
using UnityEngine;

// Draws each Behavior Rule with a plain-language explanation underneath,
// so you don't have to remember what "Always" or "RoundAtMost" mean.
[CustomPropertyDrawer(typeof(AllyBehaviorRule))]
public class AllyBehaviorRuleDrawer : PropertyDrawer
{
    private const float Line = 18f;
    private const float Gap = 2f;

    private static string DescribeCondition(BehaviorCondition c, float v)
    {
        switch (c)
        {
            case BehaviorCondition.Always:
                return "SEMPRE: a regra vale em todo turno. Use como última regra (fallback), pois as regras abaixo dela nunca serão lidas.";
            case BehaviorCondition.RoundAtMost:
                return $"ATÉ O ROUND: vale enquanto o round atual for menor ou igual a {v}. (Value = número do round)";
            case BehaviorCondition.RoundAtLeast:
                return $"A PARTIR DO ROUND: vale quando o round atual for maior ou igual a {v}. (Value = número do round)";
            case BehaviorCondition.MainCharacterHpBelowPercent:
                return $"HP DO PERSONAGEM PRINCIPAL ABAIXO DE: vale quando o HP do main character estiver abaixo de {v}%. (Value = porcentagem de 0 a 100)";
            case BehaviorCondition.SelfHpBelowPercent:
                return $"HP DESTA UNIDADE ABAIXO DE: vale quando o HP desta unidade estiver abaixo de {v}%. (Value = porcentagem de 0 a 100)";
            case BehaviorCondition.EnemyWithinTiles:
                return $"INIMIGO PERTO: vale quando algum inimigo estiver a {v} tiles ou menos desta unidade. (Value = distância em tiles)";
            case BehaviorCondition.EnemyLeaderDefeated:
                return "LÍDER INIMIGO MORTO: vale quando não existe mais nenhum inimigo marcado como Is Leader vivo. (Value não é usado)";
        }
        return "";
    }

    private static string DescribeAction(BehaviorAction a)
    {
        switch (a)
        {
            case BehaviorAction.Wait:
                return "ESPERAR: a unidade pula o turno (não anda nem ataca).";
            case BehaviorAction.UseProfile:
                return "USAR PERFIL: troca a personalidade da IA pelo perfil do campo Profile enquanto a regra valer.";
            case BehaviorAction.ChaseEnemyLeader:
                return "PERSEGUIR O LÍDER: anda em direção ao inimigo marcado como Is Leader e prioriza atacá-lo. Profile é opcional (vazio = mantém a personalidade normal). Sem líder vivo, age como o perfil normal.";
        }
        return "";
    }

    private static string Describe(SerializedProperty property)
    {
        var condition = (BehaviorCondition)property.FindPropertyRelative("Condition").enumValueIndex;
        var action = (BehaviorAction)property.FindPropertyRelative("Action").enumValueIndex;
        float value = property.FindPropertyRelative("Value").floatValue;

        return "SE " + DescribeCondition(condition, value)
             + "\n\nENTÃO " + DescribeAction(action)
             + "\n\nAs regras são lidas de cima para baixo; a primeira que valer é a usada.";
    }

    private static float HelpHeight(SerializedProperty property, float width)
    {
        return EditorStyles.helpBox.CalcHeight(new GUIContent(Describe(property)), width);
    }

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        float width = EditorGUIUtility.currentViewWidth - 40f;
        return (Line + Gap) * 5 + HelpHeight(property, width) + 8f;
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);

        Rect r = new Rect(position.x, position.y, position.width, Line);

        string[] names = { "Label", "Condition", "Value", "Action", "Profile" };
        foreach (string n in names)
        {
            EditorGUI.PropertyField(r, property.FindPropertyRelative(n));
            r.y += Line + Gap;
        }

        r.height = HelpHeight(property, position.width);
        EditorGUI.HelpBox(r, Describe(property), MessageType.Info);

        EditorGUI.EndProperty();
    }
}
