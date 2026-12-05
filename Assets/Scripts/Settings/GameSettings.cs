using UnityEngine;

/// <summary>
/// The player's options, saved in PlayerPrefs and applied at startup.
/// Volumes are 0..1. Master volume drives AudioListener.volume; the others are read by whatever plays that kind of
/// sound (GameSettings.MusicVolume etc.). Video options are applied directly to Screen / QualitySettings.
/// </summary>
public static class GameSettings
{
    const string P = "SRPG_Set_";

    // volumes: applied to the GameMixer groups (AudioManager), so they affect every sound of their kind
    public static float MasterVolume { get => Get("Master", 0.8f); set { Set("Master", value); AudioManager.ApplyVolumes(); } }
    public static float MusicVolume { get => Get("Music", 0.7f); set { Set("Music", value); AudioManager.ApplyVolumes(); } }
    public static float SfxVolume { get => Get("Sfx", 0.8f); set { Set("Sfx", value); AudioManager.ApplyVolumes(); } }
    public static float AmbienceVolume { get => Get("Ambience", 0.7f); set { Set("Ambience", value); AudioManager.ApplyVolumes(); } }
    public static bool MuteOnFocusLoss { get => GetB("MuteFocus", false); set => SetB("MuteFocus", value); }
    public static bool Subtitles { get => GetB("Subtitles", true); set => SetB("Subtitles", value); }
    public static bool ShowDamageNumbers { get => GetB("DamageNumbers", true); set => SetB("DamageNumbers", value); }
    /// <summary>The exploration minimap (MinimapUI) in the top corner.</summary>
    public static bool Minimap { get => GetB("Minimap", true); set => SetB("Minimap", value); }
    /// <summary>0 slow, 1 normal, 2 fast.</summary>
    public static int TextSpeed { get => PlayerPrefs.GetInt(P + "TextSpeed", 1); set { PlayerPrefs.SetInt(P + "TextSpeed", value); PlayerPrefs.Save(); } }
    public static float CameraSensitivity { get => Get("CamSens", 0.5f); set => Set("CamSens", value); }
    public static bool InvertY { get => GetB("InvertY", false); set => SetB("InvertY", value); }

    public static bool Fullscreen { get => Screen.fullScreen; set => Screen.fullScreen = value; }
    public static bool VSync { get => QualitySettings.vSyncCount > 0; set { QualitySettings.vSyncCount = value ? 1 : 0; SetB("VSync", value); } }

    /// <summary>Graphics preset: 0 Low, 1 Medium, 2 High (each a Quality level with its own URP asset:
    /// Fast / Good / Fantastic). Saved; the V-Sync choice is kept when it changes.</summary>
    public static int Quality
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(P + "Quality", 1), 0, 2);
        set { PlayerPrefs.SetInt(P + "Quality", Mathf.Clamp(value, 0, 2)); PlayerPrefs.Save(); ApplyQuality(); }
    }
    static readonly int[] QualityLevels = { 1, 3, 5 };

    static void ApplyQuality()
    {
        int level = QualityLevels[Quality];
        if (level < QualitySettings.names.Length && QualitySettings.GetQualityLevel() != level) QualitySettings.SetQualityLevel(level, true);
        if (PlayerPrefs.HasKey(P + "VSync")) QualitySettings.vSyncCount = GetB("VSync", true) ? 1 : 0;   // the level's own value does not win
    }

    static float Get(string k, float d) => PlayerPrefs.GetFloat(P + k, d);
    static void Set(string k, float v) { PlayerPrefs.SetFloat(P + k, Mathf.Clamp01(v)); PlayerPrefs.Save(); }
    static bool GetB(string k, bool d) => PlayerPrefs.GetInt(P + k, d ? 1 : 0) == 1;
    static void SetB(string k, bool v) { PlayerPrefs.SetInt(P + k, v ? 1 : 0); PlayerPrefs.Save(); }

    public static void Apply()
    {
        AudioListener.volume = 1f;                       // the master volume is the mixer's Master group now
        AudioManager.ApplyVolumes();
        ApplyQuality();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        Apply();
        var go = new GameObject("GameSettings (focus)");
        go.hideFlags = HideFlags.HideInHierarchy;
        Object.DontDestroyOnLoad(go);
        go.AddComponent<GameSettingsFocus>();
    }
}
