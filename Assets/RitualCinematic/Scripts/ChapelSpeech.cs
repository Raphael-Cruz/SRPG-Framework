using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ritual
{
    /// <summary>
    /// The first-person speech of the church ("This is the night..."): it starts as soon as the church scene begins,
    /// on the Voice channel, with its subtitles (SubtitlePlayer on the same object, English + Portuguese).
    ///
    /// It lives in the prefab Resources/Cutscenes/ChapelSpeech and is placed in the church scene by itself when that
    /// scene loads (nothing to set up in the scene). If you prefer it inside the scene, drag the prefab there: then
    /// the automatic copy is not made.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class ChapelSpeech : MonoBehaviour
    {
        const string PrefabPath = "Cutscenes/ChapelSpeech";

        [Tooltip("Scene where the speech plays.")] public string sceneName = "ChapelScene";
        public AudioClip speechClip;
        [Tooltip("The speech starts when this Timeline (PlayableDirector object in the scene) reaches 'Director Time'. " +
                 "Empty or not found = 'Delay' seconds after the scene begins.")]
        public string directorName = "Director";
        [Tooltip("Second of the church Timeline when the speech starts (3.0 = the PriestRig starts walking).")]
        public float directorTime = 3f;
        [Tooltip("Used only when the Timeline is not found: seconds after the church scene begins.")] public float delay = 3f;
        [Range(0f, 1f)] public float volume = 1f;
        [Tooltip("Pause the speech while the alley flash plays (OFF: the speech keeps going over the flashback).")]
        public bool pauseDuringFlash = false;
        [Tooltip("Remove the logo narration when the speech starts (its voice is already over by then; this keeps its last subtitle from overlapping).")]
        public bool stopLogoNarration = true;

        /// <summary>True while the speech is paused because the alley flash is playing.</summary>
        public bool IsPausedByFlash { get; private set; }

        AudioSource _src;
        float _clock;
        bool _started;

        // ------------------------------------------------------------------ automatic placement

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            var prefab = Resources.Load<ChapelSpeech>(PrefabPath);
            if (prefab == null || scene.name != prefab.sceneName) return;
            foreach (var root in scene.GetRootGameObjects())
                if (root.GetComponentInChildren<ChapelSpeech>(true) != null) return;     // already placed in the scene
            var copy = Instantiate(prefab);
            copy.name = prefab.name;
            SceneManager.MoveGameObjectToScene(copy.gameObject, scene);             // it ends with the church scene
        }

        // ------------------------------------------------------------------ playing

        void Awake()
        {
            _src = GetComponent<AudioSource>();
            _src.playOnAwake = false; _src.loop = false; _src.spatialBlend = 0f;
            AudioManager.Route(_src, AudioCategory.Voice);
        }

        bool TimeToStart()
        {
            if (!_directorSearched)
            {
                _directorSearched = true;
                if (!string.IsNullOrEmpty(directorName))
                    foreach (var root in gameObject.scene.GetRootGameObjects())
                    {
                        foreach (var d in root.GetComponentsInChildren<UnityEngine.Playables.PlayableDirector>(true))
                            if (d.name == directorName) { _director = d; break; }
                        if (_director != null) break;
                    }
            }
            if (_director != null) return _director.time >= directorTime;
            return _clock >= delay;
        }

        UnityEngine.Playables.PlayableDirector _director;
        bool _directorSearched;

        void Update()
        {
            if (!_started)
            {
                _clock += Time.unscaledDeltaTime;
                if (speechClip == null || !TimeToStart()) return;
                _started = true;
                if (stopLogoNarration && NarrationPlayer.Instance != null) NarrationPlayer.Instance.StopAndRemove();
                _src.clip = speechClip; _src.volume = volume; _src.Play();
                return;
            }

            if (!pauseDuringFlash) return;
            bool flashing = AlleyFlashController.Active;
            if (flashing && _src.isPlaying) { _src.Pause(); IsPausedByFlash = true; }
            else if (!flashing && IsPausedByFlash) { _src.UnPause(); IsPausedByFlash = false; }
        }
    }
}
