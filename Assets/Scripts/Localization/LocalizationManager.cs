using System;
using UnityEngine;

/// <summary>
/// Gerenciador central de idioma do jogo (Inglês e Português).
/// Permite trocar o idioma a qualquer momento e persiste a escolha do jogador.
/// </summary>
public static class LocalizationManager
{
    private const string PrefKey = "SRPG_Language";

    private static GameLanguage currentLanguage = GameLanguage.Portuguese;
    private static bool initialized = false;

    public static event Action<GameLanguage> OnLanguageChanged;

    public static GameLanguage CurrentLanguage
    {
        get
        {
            if (!initialized)
            {
                Initialize();
            }
            return currentLanguage;
        }
        set
        {
            if (currentLanguage != value || !initialized)
            {
                currentLanguage = value;
                initialized = true;
                PlayerPrefs.SetInt(PrefKey, (int)currentLanguage);
                PlayerPrefs.Save();
                Debug.Log($"[LocalizationManager] Idioma alterado para: {currentLanguage}");
                OnLanguageChanged?.Invoke(currentLanguage);
            }
        }
    }

    private static void Initialize()
    {
        initialized = true;

        if (PlayerPrefs.HasKey(PrefKey))
        {
            currentLanguage = (GameLanguage)PlayerPrefs.GetInt(PrefKey, 1); // 1 = Portuguese
        }
        else
        {
            // Detecta idioma do sistema operacional
            currentLanguage = Application.systemLanguage == SystemLanguage.Portuguese ? 
                              GameLanguage.Portuguese : GameLanguage.English;
        }
    }

    public static void SetLanguage(GameLanguage lang)
    {
        CurrentLanguage = lang;
    }

    public static void ToggleLanguage()
    {
        CurrentLanguage = CurrentLanguage == GameLanguage.English ? 
                          GameLanguage.Portuguese : GameLanguage.English;
    }
}
