using UnityEngine;

/// <summary>
/// Plays the voice clip of a dialogue line (DialogueLine.voiceClip) on one 2D source in the Voice mixer group.
/// A new line cuts the previous one. Used by the DialogueManager (boxes) and the speech bubbles.
/// </summary>
public static class DialogueVoice
{
    static AudioSource _source;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _source = null; }

    public static void Play(DialogueLine line)
    {
        if (line == null) { Stop(); return; }
        Play(line.voiceClip, line.voiceVolume);
    }

    public static void Play(AudioClip clip, float volume = 1f)
    {
        Stop();
        if (clip == null) return;
        if (_source == null)
        {
            var go = new GameObject("DialogueVoice");
            Object.DontDestroyOnLoad(go);
            _source = go.AddComponent<AudioSource>();
            _source.playOnAwake = false; _source.spatialBlend = 0f;
            AudioManager.Route(_source, AudioCategory.Voice);
        }
        _source.clip = clip;
        _source.volume = volume;
        _source.Play();
    }

    /// <summary>A dialogue voice line is playing.</summary>
    public static bool IsPlaying => _source != null && _source.isPlaying;

    public static void Stop()
    {
        if (_source != null && _source.isPlaying) _source.Stop();
    }

    /// <summary>Length of the line's voice in seconds (0 = no voice).</summary>
    public static float Length(DialogueLine line) => line != null && line.voiceClip != null ? line.voiceClip.length : 0f;
}
