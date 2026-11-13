using UnityEngine;

namespace Ritual
{
    /// <summary>
    /// Plays the narration at a time you choose, counted from the moment the intro begins (the black screen at the
    /// start of the logo scene). Drop the mp3 in "Narration Clip" and type the second it starts in "Start Time".
    /// It survives the scene change (logo -> church), so it keeps playing through the cut, and it pauses while the
    /// alley flash plays and carries on afterwards.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class NarrationPlayer : MonoBehaviour
    {
        public static NarrationPlayer Instance { get; private set; }

        [Tooltip("Drag the narration mp3 here.")]
        public AudioClip narrationClip;
        [Tooltip("Seconds after the intro begins (the logo scene opens on black) when the narration starts. The logo takes about 20 s, then the church begins.")]
        public float startTime = 5f;
        [Range(0f, 1f)] public float volume = 1f;
        [Tooltip("Pause the voice while the alley flash plays.")]
        public bool pauseDuringFlash = true;

        [Header("Read-only (watch it while Play is running)")]
        public float introClock;

        /// <summary>True while the voice is paused because the alley flash is playing.</summary>
        public bool IsPausedByFlash { get { return _pausedByFlash; } }

        AudioSource _src;
        bool _started, _pausedByFlash;
        int _frames;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        void Awake()
        {
            if (Instance != null && Instance != this) { Debug.Log("[Narration] duplicate '" + name + "' in scene '" + gameObject.scene.name + "' destroyed @" + Time.realtimeSinceStartup.ToString("F1")); Destroy(gameObject); return; }
            Debug.Log("[Narration] active '" + name + "' in scene '" + gameObject.scene.name + "', start=" + startTime);
            Instance = this;
            if (transform.parent == null) DontDestroyOnLoad(gameObject);
            _src = GetComponent<AudioSource>();
            _src.playOnAwake = false; _src.loop = false; _src.spatialBlend = 0f;
        }

        /// <summary>The chapel is over: the narration must not follow the player into the next scenes.</summary>
        public void StopAndRemove()
        {
            if (_src != null) _src.Stop();
            if (Instance == this) Instance = null;
            Destroy(gameObject);
        }

        void Update()
        {
            if (_src == null) return;
            _frames++;
            introClock += LogoIntroSequence.SafeDelta(_frames);      // same clock as the logo, so both start together

            if (!_started)
            {
                if (narrationClip != null && introClock >= startTime)
                {
                    _src.clip = narrationClip; _src.volume = volume; _src.Play(); _started = true;
                    Debug.Log("[Narration] PLAY '" + narrationClip.name + "' clock=" + introClock.ToString("F1") + " realtime=" + Time.realtimeSinceStartup.ToString("F1"));
                }
                return;
            }

            if (!pauseDuringFlash) return;
            bool flashing = AlleyFlashController.Active;
            if (flashing && _src.isPlaying) { _src.Pause(); _pausedByFlash = true; }
            else if (!flashing && _pausedByFlash) { _src.UnPause(); _pausedByFlash = false; }
        }
    }
}
