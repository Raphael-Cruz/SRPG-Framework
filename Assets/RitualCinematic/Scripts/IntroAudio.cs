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
        [Range(0f, 1f)] public float flashVolumeMultiplier = 1f;    // 1 = the music does not dip in the alley
        public float flashBlendSeconds = 0.4f;

        [Header("During the bishop's voice (Per Luminus / Per Sanguinem)")]
        [Tooltip("Music volume multiplier while the bishop's voice plays, so the voice stands out (1 = no change).")]
        [Range(0f, 1f)] public float voiceVolumeMultiplier = 0.2f;
        public float voiceBlendSeconds = 0.6f;

        /// <summary>The music survives scene loads (logo scene -> chapel), so only one copy ever exists.</summary>
        public static IntroAudio Instance { get; private set; }

        float _clock;
        int _frames;
        bool _started;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }   // another scene already started the music
            Instance = this;
            if (transform.parent == null) DontDestroyOnLoad(gameObject);
            // this object only decides WHEN the music starts: the MusicManager is the one that plays it
            var own = GetComponent<AudioSource>();
            if (own != null) { own.playOnAwake = false; own.Stop(); own.enabled = false; }
        }

        void Start() { TryStart(); }

        bool ShouldStart()
        {
            if (startWithFinalFade && LogoIntroSequence.FinalFadeStart >= 0f) return _clock >= LogoIntroSequence.FinalFadeStart;
            return _clock >= startAtSeconds;
        }

        void TryStart()
        {
            if (_started || ostClip == null || !ShouldStart()) return;
            _started = true;
            MusicManager.Get().Play(ostClip, ostVolume, fadeInSeconds, 0f, loop);
            Debug.Log("[IntroAudio] PLAY '" + ostClip.name + "' through the MusicManager, clock=" + _clock.ToString("F1"));
        }

        void Update()
        {
            if (_started) return;
            _frames++; _clock += LogoIntroSequence.SafeDelta(_frames);      // same clock as the logo
            TryStart();
        }

        /// <summary>Called by the alley flash. The music no longer dips (kept so old calls still compile).</summary>
        public void SetFlash(bool on) { }

        /// <summary>Called during the bishop's voice. The music no longer dips (kept so old calls still compile).</summary>
        public void SetVoice(bool on) { }

        /// <summary>Ends the intro music (the next scene has its own): fades it out, then removes this object.</summary>
        public void FadeOutAndStop(float seconds)
        {
            var m = MusicManager.instance;
            if (m != null && ostClip != null && m.CurrentClip == ostClip) m.Stop(Mathf.Max(0.01f, seconds));
            if (Instance == this) Instance = null;
            Destroy(gameObject);
        }
    }
}
