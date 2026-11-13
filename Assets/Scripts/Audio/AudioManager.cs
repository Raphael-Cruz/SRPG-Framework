using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

public enum AudioCategory { Music, SFX, Ambience, Voice }

/// <summary>
/// The game's audio structure, alive in EVERY scene (created before the first scene loads, never destroyed):
///  - the GameMixer (Resources/Audio): Master > Music / SFX / Ambience / Voice; the Settings volumes drive its exposed
///    parameters, so each slider affects its kind of sound everywhere;
///  - the MusicManager (Resources/Audio/MusicManager prefab, with the scene playlist): exists from the title screen on,
///    so every scene - battles included - gets its track;
///  - routing: every AudioSource ends up in a mixer group. Code that makes sources calls Route(); sources placed in
///    scenes are routed when their scene loads (music players -> Music, narration -> Voice, looping world sounds ->
///    Ambience, everything else -> SFX). A source that already has a group is left alone.
/// Build the assets once with Tools > Audio > Build Audio Setup.
/// </summary>
public static class AudioManager
{
    static AudioMixer _mixer;
    static readonly Dictionary<AudioCategory, AudioMixerGroup> _groups = new Dictionary<AudioCategory, AudioMixerGroup>();

    public static AudioMixer Mixer => _mixer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _mixer = null; _groups.Clear(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        _mixer = Resources.Load<AudioMixer>("Audio/GameMixer");
        if (_mixer == null) { Debug.LogWarning("[Audio] Resources/Audio/GameMixer missing: run Tools > Audio > Build Audio Setup."); return; }
        foreach (AudioCategory c in System.Enum.GetValues(typeof(AudioCategory)))
        {
            var g = _mixer.FindMatchingGroups(c.ToString());
            if (g != null && g.Length > 0) _groups[c] = g[0];
        }

        // the music player, for every scene
        MusicManager.Get();

        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        var helper = new GameObject("AudioManager");
        helper.hideFlags = HideFlags.HideInHierarchy;
        Object.DontDestroyOnLoad(helper);
        helper.AddComponent<AudioManagerTicker>();
    }

    /// <summary>Applies the Settings volumes to the mixer (0..1 -> decibels).</summary>
    public static void ApplyVolumes()
    {
        if (_mixer == null) return;
        _mixer.SetFloat("MasterVolume", ToDb(GameSettings.MasterVolume));
        _mixer.SetFloat("MusicVolume", ToDb(GameSettings.MusicVolume));
        _mixer.SetFloat("SFXVolume", ToDb(GameSettings.SfxVolume * _effectsDuck));
        _mixer.SetFloat("AmbienceVolume", ToDb(GameSettings.AmbienceVolume * _effectsDuck));
        _mixer.SetFloat("VoiceVolume", 0f);                  // never ducked: the chapel narration track carries the music
    }

    static float _effectsDuck = 1f;

    /// <summary>Lowers SFX and ambience only (0..1, 1 = normal); music and voice/narration are never touched. Use this instead of AudioListener.volume,
    /// which also lowers the music now that it goes through the mixer.</summary>
    public static void SetEffectsDuck(float level)
    {
        _effectsDuck = Mathf.Clamp01(level);
        ApplyVolumes();
    }

    static float ToDb(float v) => v <= 0.0001f ? -80f : Mathf.Log10(v) * 20f;

    public static AudioMixerGroup Group(AudioCategory c) => _groups.TryGetValue(c, out var g) ? g : null;

    /// <summary>Sends a source to its mixer group (call it for every AudioSource made in code).</summary>
    public static AudioSource Route(AudioSource src, AudioCategory c)
    {
        if (src != null) src.outputAudioMixerGroup = Group(c);
        return src;
    }

    /// <summary>One-shot sound at a point, routed (use instead of AudioSource.PlayClipAtPoint).</summary>
    public static void PlayAt(AudioClip clip, Vector3 at, float volume = 1f, AudioCategory c = AudioCategory.SFX, float spatial = 1f)
    {
        if (clip == null) return;
        var go = new GameObject("OneShot_" + clip.name);
        go.transform.position = at;
        var src = go.AddComponent<AudioSource>();
        Route(src, c);
        src.spatialBlend = spatial; src.volume = volume;
        src.clip = clip; src.Play();
        Object.Destroy(go, clip.length + 0.1f);
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => RouteScene(scene);

    /// <summary>Puts every unrouted AudioSource of a scene in a group, by what it is.</summary>
    public static void RouteScene(Scene scene)
    {
        if (_mixer == null || !scene.IsValid()) return;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var src in root.GetComponentsInChildren<AudioSource>(true))
                if (src.outputAudioMixerGroup == null) Route(src, Guess(src));
    }

    internal static void RouteLoose()
    {
        if (_mixer == null) return;
        foreach (var src in Object.FindObjectsByType<AudioSource>())
            if (src.outputAudioMixerGroup == null) Route(src, Guess(src));
    }

    static AudioCategory Guess(AudioSource s)
    {
        if (s.GetComponent<MusicManager>() != null) return AudioCategory.Music;
        string n = (s.name + " " + (s.clip != null ? s.clip.name : "")).ToLowerInvariant();
        foreach (var mb in s.GetComponents<MonoBehaviour>())
        {
            if (mb == null) continue;
            string t = mb.GetType().Name;
            if (t == "IntroAudio") return AudioCategory.Music;
            if (t == "NarrationPlayer") return AudioCategory.Voice;
        }
        if (n.Contains("music") || n.Contains("ost") || n.Contains("theme")) return AudioCategory.Music;
        if (n.Contains("voice") || n.Contains("narration") || n.Contains("dialog")) return AudioCategory.Voice;
        if (n.Contains("ambien") || n.Contains("wind") || n.Contains("rain") || n.Contains("crowd") || n.Contains("birds")
            || n.Contains("water") || n.Contains("river") || n.Contains("fire") || n.Contains("torch") || n.Contains("forest")
            || (s.loop && s.playOnAwake && s.spatialBlend > 0.5f)) return AudioCategory.Ambience;
        return AudioCategory.SFX;
    }
}
