using UnityEngine;

namespace Ritual
{
    /// <summary>
    /// Background music for the intro. Drop an mp3/wav into "Ost Clip" and press Play: it fades in from the start,
    /// loops, and keeps playing through the alley flash (only dipping a little, so the cut feels deliberate).
    /// The narration is NOT here: drag its mp3 onto the "Narration" track of the church Timeline instead.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class IntroAudio : MonoBehaviour
    {
        [Header("Background music (OST)")]
        [Tooltip("Drag the music file here.")]
        public AudioClip ostClip;
        [Range(0f, 1f)] public float ostVolume = 0.6f;
        [Tooltip("Seconds to fade in at the start of the scene.")]
        public float fadeInSeconds = 3f;
        public bool loop = true;

        [Tooltip("Start the music when the last fade (emblem to church) begins, whatever the intro length. Off = use Start At Seconds.")]
        public bool startWithFinalFade = true;

        [Tooltip("Second of the intro (counted from the black screen at the start of the logo scene) when the music begins. 29 = the moment the church scene starts.")]
        public float startAtSeconds = 29f;

        [Header("During the alley flash")]
        [Tooltip("Music volume multiplier while the alley flash plays (1 = no change).")]
        [Range(0f, 1f)] public float flashVolumeMultiplier = 0.5f;
        public float flashBlendSeconds = 0.4f;

        [Header("During the bishop's voice (Per Luminus / Per Sanguinem)")]
        [Tooltip("Music volume multiplier while the bishop's voice plays, so the voice stands out (1 = no change).")]
        [Range(0f, 1f)] public float voiceVolumeMultiplier = 0.2f;
        public float voiceBlendSeconds = 0.6f;

        /// <summary>The music survives scene loads (logo scene -> chapel), so only one copy ever exists.</summary>
        public static IntroAudio Instance { get; private set; }

        AudioSource _src;
        float _t, _flashMul = 1f, _flashTarget = 1f, _voiceMul = 1f, _voiceTarget = 1f;
        bool _started;
        float _clock;
        int _frames;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        void Awake()
        {
            if (Instance != null && Instance != this) { Debug.Log("[IntroAudio] duplicate '" + name + "' in scene '" + gameObject.scene.name + "' destroyed @" + Time.realtimeSinceStartup.ToString("F1")); Destroy(gameObject); return; }   // another scene already started the music
            Debug.Log("[IntroAudio] active '" + name + "' in scene '" + gameObject.scene.name + "', clip=" + (ostClip ? ostClip.name : "NULL") + ", starts at " + startAtSeconds + "s");
            Instance = this;
            if (transform.parent == null) DontDestroyOnLoad(gameObject);
            _src = GetComponent<AudioSource>();
            if (_src.outputAudioMixerGroup == null) AudioManager.Route(_src, AudioCategory.Music);
            _src.playOnAwake = false; _src.loop = loop; _src.spatialBlend = 0f;
            _src.ignoreListenerVolume = true;      // the church ducks the listener during the flash; the music handles itself
        }

        void Start() { TryStart(); }

        bool ShouldStart()
        {
            if (startWithFinalFade && LogoIntroSequence.FinalFadeStart >= 0f) return _clock >= LogoIntroSequence.FinalFadeStart;
            return _clock >= startAtSeconds;
        }

        void TryStart()
        {
            if (_src == null || ostClip == null || _src.isPlaying || _started || !ShouldStart()) return;
            _src.clip = ostClip; _src.volume = fadeInSeconds > 0f ? 0f : ostVolume; _src.Play();
            _started = true; _t = 0f;
            Debug.Log("[IntroAudio] PLAY '" + ostClip.name + "' clock=" + _clock.ToString("F1") + " realtime=" + Time.realtimeSinceStartup.ToString("F1"));
        }

        void Update()
        {
            if (!_started)
            {
                _frames++; _clock += LogoIntroSequence.SafeDelta(_frames);      // same clock as the logo, so the music lands exactly when the church begins
                TryStart(); return;
            }
            if (_src == null || _src.clip == null) return;
            _t += Time.unscaledDeltaTime;
            float fade = fadeInSeconds > 0f ? Mathf.Clamp01(_t / fadeInSeconds) : 1f;
            _flashMul = Mathf.MoveTowards(_flashMul, _flashTarget, Time.unscaledDeltaTime / Mathf.Max(0.01f, flashBlendSeconds) * Mathf.Abs(1f - flashVolumeMultiplier));
            _voiceMul = Mathf.MoveTowards(_voiceMul, _voiceTarget, Time.unscaledDeltaTime / Mathf.Max(0.01f, voiceBlendSeconds));
            _src.volume = ostVolume * fade * _flashMul * _voiceMul;
        }

        /// <summary>Called by the flash controller.</summary>
        public void SetFlash(bool on) { _flashTarget = on ? flashVolumeMultiplier : 1f; }

        /// <summary>Lowers the music while the bishop's voice plays so the voice stands out.</summary>
        public void SetVoice(bool on) { _voiceTarget = on ? voiceVolumeMultiplier : 1f; }

        /// <summary>Ends the intro music (the next scene has its own): fades it out, then removes this object.</summary>
        public void FadeOutAndStop(float seconds)
        {
            if (_stopping) return;
            _stopping = true;
            StartCoroutine(FadeOutRoutine(Mathf.Max(0.01f, seconds)));
        }

        bool _stopping;
        System.Collections.IEnumerator FadeOutRoutine(float seconds)
        {
            enabled = false;                       // Update would push the volume back up
            float from = _src != null ? _src.volume : 0f;
            for (float t = 0f; t < seconds && _src != null; t += Time.unscaledDeltaTime)
            {
                _src.volume = Mathf.Lerp(from, 0f, t / seconds);
                yield return null;
            }
            if (_src != null) _src.Stop();
            if (Instance == this) Instance = null;
            Destroy(gameObject);
        }
    }
}
