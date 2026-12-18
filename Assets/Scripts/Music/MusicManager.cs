using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// THE music player of the game: the only AudioSource that plays music. It is created at boot (before the first
/// scene, so it already exists on the Press Start screen), lives on its own root object and is never destroyed.
/// Every scene / cutscene asks it for music instead of playing its own:
///
///   MusicManager.Get().Play(clip, volume, fadeIn, startTime)   - crossfades to that track (same track = just adjusts)
///   MusicManager.Get().SetVolume(volume, seconds)              - fades the current track's level
///   MusicManager.Get().Stop(seconds)                           - fades out and stops
///   CurrentClip / CurrentTime                                  - to resume a track later (e.g. after a battle)
///   DuckStart / DuckEnd                                        - lowers it while a dialogue or sound plays
///
/// Scenes listed in the playlist start their track automatically when they load / become active.
/// Final volume = track level (given by whoever plays it; playlist tracks use the prefab's volume) x duck. The Settings slider is the mixer's Music group.
/// </summary>
public class MusicManager : MonoBehaviour
{
    public static MusicManager instance;

    [Header("Settings")]
    public AudioSource audioSource;
    [Tooltip("Speed of the automatic scene-to-scene crossfade (volume per second).")]
    public float fadeSpeed = 0.5f;

    [System.Serializable]
    public class SceneTrack
    {
        public string sceneName;
        public AudioClip track;
        [Tooltip("Where the track starts when the player walks in (s): skips a quiet intro. Loops go back to 0.")]
        public float startAt;
    }

    public List<SceneTrack> playlist;

    float playlistVolume = 1f;  // the prefab's AudioSource volume: the level of the scene playlist tracks
    float level;                // the current track's level (fades in / out)
    float duckMul = 1f;         // dialogue / sound ducking
    Coroutine fadeCoroutine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance = null; HoldSceneTracks = false; }

    // Created before the first scene loads: it exists on the Press Start screen and in every scene after it.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot() { Get(); }

    /// <summary>The music player (created if it does not exist yet).</summary>
    public static MusicManager Get()
    {
        if (instance != null) return instance;
        var prefab = Resources.Load<GameObject>("Audio/MusicManager");
        var go = prefab != null ? Instantiate(prefab) : new GameObject("MusicManager", typeof(MusicManager));
        go.name = "MusicManager";
        if (instance == null) go.GetComponent<MusicManager>().Setup();
        return instance;
    }

    public AudioClip CurrentClip => audioSource != null ? audioSource.clip : null;
    public float CurrentTime => audioSource != null && audioSource.clip != null ? audioSource.time : 0f;
    /// <summary>The current track's own volume (what Play was given), to resume it at the same level.</summary>
    public float CurrentLevel => level;
    public bool IsPlaying(AudioClip clip) => audioSource != null && clip != null && audioSource.clip == clip && audioSource.isPlaying;

    void Awake() { Setup(); }

    void Setup()
    {
        if (instance == this) return;
        if (instance != null) { Destroy(gameObject); return; }      // a scene copy: the boot one is the only player
        instance = this;
        if (transform.parent != null) transform.SetParent(null, true);  // DontDestroyOnLoad only works on a root object
        DontDestroyOnLoad(gameObject);

        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        playlistVolume = audioSource.volume > 0.01f ? audioSource.volume : 1f;
        audioSource.playOnAwake = false; audioSource.loop = true; audioSource.spatialBlend = 0f;
        audioSource.ignoreListenerVolume = true;
        if (audioSource.outputAudioMixerGroup == null) AudioManager.Route(audioSource, AudioCategory.Music);
        audioSource.volume = 0f;
    }

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneManager.activeSceneChanged += OnActiveSceneChanged;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.activeSceneChanged -= OnActiveSceneChanged;
    }

    void LateUpdate()
    {
        if (audioSource != null) audioSource.volume = level * duckMul;
    }

    // ------------------------------------------------------------------ scene playlist

    float StartFor(string sceneName)
    {
        if (playlist == null) return 0f;
        foreach (var item in playlist) if (item != null && item.sceneName == sceneName) return item.startAt;
        return 0f;
    }

    AudioClip TrackFor(string sceneName)
    {
        if (playlist == null) return null;
        foreach (var item in playlist) if (item != null && item.sceneName == sceneName) return item.track;
        return null;
    }

    /// <summary>While true, loading / switching scenes starts no playlist track (e.g. loading a save: the city loads
    /// first and the player is then moved into the War Room - only the War Room's track must play, once).
    /// Whoever sets it calls PlayActiveSceneTrack() when done.</summary>
    public static bool HoldSceneTracks;

    /// <summary>A door is about to take the player to this scene: if it plays another track, the current one fades
    /// out now, together with the door's fade to black, so the new track starts as soon as the player is there
    /// (instead of fading the old one out only after arriving).</summary>
    public void FadeOutForScene(string sceneName, float seconds)
    {
        if (HoldSceneTracks || audioSource == null || !audioSource.isPlaying) return;
        var t = TrackFor(sceneName);
        if (t == null || IsPlaying(t)) return;
        SetVolume(0f, seconds);
    }

    /// <summary>Plays the playlist track of the active scene (or, for a part of the city with no track of its own,
    /// of the first loaded scene that has one).</summary>
    public void PlayActiveSceneTrack()
    {
        string from = SceneManager.GetActiveScene().name;
        var t = TrackFor(from);
        for (int i = 0; t == null && i < SceneManager.sceneCount; i++)
        {
            var s = SceneManager.GetSceneAt(i);
            if (s.isLoaded && ExplorationDistrict.Of(s) != null) { t = TrackFor(s.name); from = s.name; }
        }
        if (t != null) PlayTrack(t, StartFor(from));
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (this != instance || HoldSceneTracks) return;
        // a part of the city loaded in the background (the War Room, another district): its track waits until the
        // player walks in (it becomes the active scene then)
        if (mode == LoadSceneMode.Additive && SceneManager.GetActiveScene() != scene && ExplorationDistrict.Of(scene) != null) return;
        var t = TrackFor(scene.name);
        if (t != null) PlayTrack(t, StartFor(scene.name));
    }

    // A battle loaded on top of another scene becomes the ACTIVE scene; when it is unloaded the scene below is active
    // again: play its track, or fade the battle track out if it has none (the cutscene below asks for its own music).
    void OnActiveSceneChanged(Scene oldScene, Scene newScene)
    {
        if (this != instance || HoldSceneTracks) return;
        var t = TrackFor(newScene.name);
        if (t != null) PlayTrack(t, StartFor(newScene.name));
        // walking into another part of the city (the War Room, another district) that has no track of its own: the
        // city's music goes on
        else if (ExplorationDistrict.Of(newScene) != null && ExplorationDistrict.Of(oldScene) != null) return;
        else if (audioSource != null && audioSource.isPlaying && TrackFor(oldScene.name) == audioSource.clip) Stop();
    }

    // ------------------------------------------------------------------ playing

    /// <summary>Crossfades to this track (the same track already playing only fades to the new volume).</summary>
    public void Play(AudioClip clip, float volume = 1f, float fadeIn = 1.5f, float startTime = 0f, bool loop = true, float fadeOut = 1f)
    {
        if (clip == null || audioSource == null) return;
        if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
        fadeCoroutine = StartCoroutine(PlayRoutine(clip, Mathf.Clamp01(volume), fadeIn, startTime, loop, fadeOut));
    }

    /// <summary>The scene playlist's way: crossfade at fadeSpeed; nothing happens if that track is already playing.</summary>
    public void PlayTrack(AudioClip newTrack, float startTime = 0f)
    {
        if (newTrack == null || audioSource == null) return;
        if (IsPlaying(newTrack) && fadeCoroutine == null) return;
        float secs = 1f / Mathf.Max(0.05f, fadeSpeed);
        // nothing audible playing (e.g. faded out with a door's fade): the new track comes in quickly
        bool silent = audioSource == null || !audioSource.isPlaying || level < 0.15f * playlistVolume;
        Play(newTrack, playlistVolume, silent ? Mathf.Min(secs, 0.75f) : secs, startTime, true, secs);
    }

    IEnumerator PlayRoutine(AudioClip clip, float volume, float fadeIn, float startTime, bool loop, float fadeOut)
    {
        bool same = IsPlaying(clip);
        // the fade-out takes as long as the level left needs (a track already almost silent, e.g. faded with a door,
        // does not hold the new one back for the whole fade time)
        if (!same && audioSource.isPlaying && level > 0.001f)
            yield return FadeLevel(0f, fadeOut * Mathf.Clamp01(level / Mathf.Max(0.05f, playlistVolume)));
        if (!same)
        {
            audioSource.Stop();
            audioSource.clip = clip;
            audioSource.loop = loop;
            audioSource.time = Mathf.Clamp(startTime, 0f, Mathf.Max(0f, clip.length - 0.1f));
            level = 0f;
            audioSource.Play();
        }
        yield return FadeLevel(volume, fadeIn);
        fadeCoroutine = null;
    }

    /// <summary>Fades the current track to this level (0..1).</summary>
    public void SetVolume(float volume, float seconds = 1f)
    {
        if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
        fadeCoroutine = StartCoroutine(SetVolumeRoutine(Mathf.Clamp01(volume), seconds));
    }

    IEnumerator SetVolumeRoutine(float volume, float seconds)
    {
        yield return FadeLevel(volume, seconds);
        fadeCoroutine = null;
    }

    /// <summary>Fades the current track out and stops it.</summary>
    public void Stop(float seconds = 1.5f)
    {
        if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
        fadeCoroutine = StartCoroutine(StopRoutine(seconds));
    }

    /// <summary>Stops at once, no fade (e.g. a battle restarted: its track must start again from the beginning).</summary>
    public void StopNow()
    {
        if (fadeCoroutine != null) { StopCoroutine(fadeCoroutine); fadeCoroutine = null; }
        if (audioSource != null) { audioSource.Stop(); audioSource.clip = null; }
        level = 0f;
    }

    /// <summary>Same as Stop (older name).</summary>
    public void StopMusic(float seconds = 1.5f) => Stop(seconds);

    IEnumerator StopRoutine(float seconds)
    {
        yield return FadeLevel(0f, seconds);
        audioSource.Stop();
        audioSource.clip = null;
        fadeCoroutine = null;
    }

    IEnumerator FadeLevel(float to, float seconds)
    {
        float from = level;
        if (seconds > 0f)
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) { level = Mathf.Lerp(from, to, t / seconds); yield return null; }
        level = to;
    }

    // ------------------------------------------------------------------ ducking

    private int duckRequests;
    private float duckTarget = 1f;
    private Coroutine duckCoroutine;

    /// <summary>Lowers the music to percentOfNormal (0..1). Calls stack: it comes back only after every DuckEnd.</summary>
    public void DuckStart(float percentOfNormal, float fadeTime = 0.25f)
    {
        duckRequests++;
        float l = Mathf.Clamp01(percentOfNormal);
        duckTarget = duckRequests == 1 ? l : Mathf.Min(duckTarget, l);
        FadeDuckTo(duckTarget, fadeTime);
    }

    /// <summary>Brings the music back once every DuckStart has been ended.</summary>
    public void DuckEnd(float fadeTime = 0.5f)
    {
        if (duckRequests == 0) return;
        duckRequests--;
        if (duckRequests == 0) { duckTarget = 1f; FadeDuckTo(1f, fadeTime); }
    }

    void FadeDuckTo(float target, float fadeTime)
    {
        if (duckCoroutine != null) StopCoroutine(duckCoroutine);
        duckCoroutine = StartCoroutine(FadeDuckRoutine(target, fadeTime));
    }

    IEnumerator FadeDuckRoutine(float target, float fadeTime)
    {
        float start = duckMul;
        for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime) { duckMul = Mathf.Lerp(start, target, t / fadeTime); yield return null; }
        duckMul = target;
        duckCoroutine = null;
    }
}
