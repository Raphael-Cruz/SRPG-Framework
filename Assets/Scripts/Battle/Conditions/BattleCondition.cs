using UnityEngine;

public abstract class BattleCondition : ScriptableObject
{
    [Tooltip("What the player reads in Battle menu > Conditions (EN / PT). Empty = the condition's default text.")]
    public LocalizedText description;

    /// <summary>The text shown in the battle menu's Conditions panel.</summary>
    public string Describe()
    {
        string custom = description.Current;
        return !string.IsNullOrEmpty(custom) ? custom : DefaultDescription.Current;
    }

    /// <summary>Default text of this kind of condition.</summary>
    protected virtual LocalizedText DefaultDescription => new LocalizedText(name, name);

    /// <summary>
    /// Verifica se a condição foi atendida no estado atual da batalha.
    /// </summary>
    /// <param name="manager">O BattleManager contendo todas as unidades e estado da batalha.</param>
    /// <returns>Verdadeiro se a condição foi atingida.</returns>
    public abstract bool IsConditionMet(BattleManager manager);
}
