using UnityEngine;
using UnityEngine.SceneManagement; 
using System.Collections;        
using System.Collections.Generic; 

public class MusicManager : MonoBehaviour
{
    public static MusicManager instance;

    [Header("Settings")]
    public AudioSource audioSource;
    public float fadeSpeed = 0.5f;

    [System.Serializable]
    public class SceneTrack {
        public string sceneName;
        public AudioClip track;
    }

private Coroutine fadeCoroutine;

    public List<SceneTrack> playlist;

    void Awake() {
        // Singleton pattern to prevent duplicates
        if (instance == null) {
            instance = this;
            if (transform.parent != null) transform.SetParent(null, true);      // DontDestroyOnLoad only works on a root object
            DontDestroyOnLoad(gameObject);
            if (audioSource != null)
            {
                baseVolume = audioSource.volume;                                // the mix level; the Settings slider is the mixer's Music group
                if (audioSource.outputAudioMixerGroup == null) AudioManager.Route(audioSource, AudioCategory.Music);
            }
        } else {
            Destroy(gameObject);
            return;
        }
    }

    void OnEnable() {
        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneManager.activeSceneChanged += OnActiveSceneChanged;
    }

    void OnDisable() {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.activeSceneChanged -= OnActiveSceneChanged;
    }

    float baseVolume = 1f;

    AudioClip TrackFor(string sceneName) {
        if (playlist == null) return null;
        foreach (var item in playlist) if (item.sceneName == sceneName) return item.track;
        return null;
    }

    // A battle loaded on top of another scene becomes the ACTIVE scene; when it is unloaded the scene below is active
    // again: play its track, or let the battle music fade out if it has none (a cutscene playing its own music).
    void OnActiveSceneChanged(Scene oldScene, Scene newScene) {
        if (this != instance) return;
        var t = TrackFor(newScene.name);
        if (t != null) PlayTrack(t);
        else if (audioSource != null && audioSource.isPlaying && TrackFor(oldScene.name) == audioSource.clip) StopMusic();
    }

    /// <summary>Fades the current track out and stops it.</summary>
    public void StopMusic(float seconds = 1.5f) {
        if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
        fadeCoroutine = StartCoroutine(FadeOutRoutine(seconds));
    }

    IEnumerator FadeOutRoutine(float seconds) {
        float from = audioSource.volume;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) { audioSource.volume = Mathf.Lerp(from, 0f, t / seconds); yield return null; }
        audioSource.Stop(); audioSource.clip = null; audioSource.volume = baseVolume;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode) {
        if (this != instance) return;
        // Find the track for the current scene
        foreach (var item in playlist) {
            if (item.sceneName == scene.name) {
                PlayTrack(item.track);
                break;
            }
        }
    }

    // ---- Ducking: lower the current soundtrack while a sound effect plays ----
    private int duckRequests;
    private float volumeBeforeDuck;
    private Coroutine duckCoroutine;

    // Lowers the music to `percentOfNormal` (0-1) of its current volume.
    // Calls stack: the music comes back only after every DuckEnd.
    public void DuckStart(float percentOfNormal, float fadeTime = 0.25f)
    {
        if (audioSource == null) return;

        if (duckRequests == 0)
            volumeBeforeDuck = audioSource.volume;

        duckRequests++;
        FadeVolumeTo(volumeBeforeDuck * Mathf.Clamp01(percentOfNormal), fadeTime);
    }

    // Brings the music back to its volume from before DuckStart.
    public void DuckEnd(float fadeTime = 0.5f)
    {
        if (audioSource == null || duckRequests == 0) return;

        duckRequests--;
        if (duckRequests == 0)
            FadeVolumeTo(volumeBeforeDuck, fadeTime);
    }

    private void FadeVolumeTo(float target, float fadeTime)
    {
        if (duckCoroutine != null)
            StopCoroutine(duckCoroutine);

        duckCoroutine = StartCoroutine(FadeVolumeRoutine(target, fadeTime));
    }

    private IEnumerator FadeVolumeRoutine(float target, float fadeTime)
    {
        float start = audioSource.volume;
        for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
        {
            audioSource.volume = Mathf.Lerp(start, target, t / fadeTime);
            yield return null;
        }

        audioSource.volume = target;
        duckCoroutine = null;
    }

public void PlayTrack(AudioClip newTrack, float startTime = 0f)
{
    if (audioSource.clip == newTrack)
        return;

    if (fadeCoroutine != null)
        StopCoroutine(fadeCoroutine);

    fadeCoroutine = StartCoroutine(Crossfade(newTrack, startTime));
}

private IEnumerator Crossfade(AudioClip newTrack, float startTime = 0f)
{
    float startVolume = duckRequests > 0 ? volumeBeforeDuck : baseVolume;

    // Fade OUT
    while (audioSource.volume > 0f)
    {
        audioSource.volume -= Time.deltaTime * fadeSpeed;
        yield return null;
    }

    audioSource.volume = 0f;

    audioSource.clip = newTrack;
    audioSource.time = Mathf.Clamp(startTime, 0f, Mathf.Max(0f, newTrack.length - 0.1f));
    audioSource.Play();

    // Fade IN
    while (audioSource.volume < startVolume)
    {
        audioSource.volume += Time.deltaTime * fadeSpeed;
        yield return null;
    }

    audioSource.volume = startVolume;
}


}