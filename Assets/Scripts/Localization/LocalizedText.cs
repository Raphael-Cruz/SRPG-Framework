using System;
using UnityEngine;

public enum GameLanguage
{
    English,
    Portuguese
}

/// <summary>
/// Estrutura para armazenar textos traduzidos em Inglês e Português.
/// </summary>
[Serializable]
public struct LocalizedText
{
    [TextArea(1, 3)]
    public string en;

    [TextArea(2, 5)]
    public string pt;

    public LocalizedText(string english, string portuguese)
    {
        en = english;
        pt = portuguese;
    }

    public string Get(GameLanguage language)
    {
        if (language == GameLanguage.Portuguese && !string.IsNullOrEmpty(pt))
            return pt;

        if (!string.IsNullOrEmpty(en))
            return en;

        return !string.IsNullOrEmpty(pt) ? pt : "";
    }

    public string Current => Get(LocalizationManager.CurrentLanguage);

    public override string ToString() => Current;
}
