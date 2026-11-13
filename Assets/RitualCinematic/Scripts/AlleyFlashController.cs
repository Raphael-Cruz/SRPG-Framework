using System.Collections;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace Ritual
{
    /// <summary>
    /// Cuts away from the church sequence to the alley flash and comes back to exactly where it left off.
    ///
    /// IN : the church keeps playing while the picture dips to black and its sound ducks; the church Timeline is
    ///      then paused, the alley world is switched on (own lighting/fog) and its Timeline plays once, opening
    ///      from black on its own fade.
    /// OUT: when the alley Timeline ends (on black) the alley is switched off, the church is restored and resumed
    ///      from the same time, and the picture and sound ease back in.
    /// Call PlayFlash() from a Timeline signal. Everything uses unscaled time, so it is not affected by pausing.
    /// </summary>
    public class AlleyFlashController : MonoBehaviour
    {
        [Header("Church")]
        public PlayableDirector churchDirector;
        public Light churchSun;

        [Header("Alley flash")]
        public GameObject flashRoot;               // the whole alley world (kept inactive until needed)
        public PlayableDirector flashDirector;
        public Camera flashCamera;
        public Light flashSun;

        [Header("Music (optional)")]
        public IntroAudio introAudio;              // background music: dips a little while the flash plays

        [Header("Transition")]
        public CanvasGroup overlay;               // full-screen black, drawn above everything
        public float fadeOutTime = 0.30f;          // church -> black
        [Tooltip("The church never fades to black faster than this (seconds).")]
        public float minFadeOutTime = 0.8f;
        [Tooltip("Seconds the screen stays fully black before the alley appears, and after it appears before our black lifts.")]
        public float holdBlack = 0.3f;
        public float fadeInTime = 0.80f;           // black -> church
        [Range(0f, 1f)] public float duckedVolume = 0.10f;
        public float duckTime = 0.35f;
        public float restoreVolumeTime = 1.0f;

        [Header("Alley render settings (applied only during the flash)")]
        public AmbientMode flashAmbientMode = AmbientMode.Flat;
        public Color flashAmbient = new Color(0.035f, 0.045f, 0.080f, 1f);
        public bool flashFog = true;
        public FogMode flashFogMode = FogMode.ExponentialSquared;
        public Color flashFogColor = new Color(0.030f, 0.040f, 0.070f, 1f);
        public float flashFogDensity = 0.022f;

        // church settings captured when the flash starts, restored when it ends
        AmbientMode _ambientMode; Color _ambient; Material _skybox; bool _fog; FogMode _fogMode; Color _fogColor; float _fogDensity; Light _sun;
        bool _running, _flashEnded;

        /// <summary>True while the church is paused for the flash (the narration listens to this).</summary>
        public static bool Active { get; private set; }
        void OnDestroy() { if (Active) { Active = false; AudioManager.SetEffectsDuck(1f); } }   // never leave the sound ducked

        public void PlayFlash()
        {
            if (_running || flashDirector == null) return;
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            _running = true; _flashEnded = false;
            MakeOverlayCoverEverything();

            // Freeze the church NOW. While the picture darkens the church Timeline used to keep running, and its own next
            // step (a camera cut, a section change) showed up before the screen was fully black.
            if (churchDirector != null) churchDirector.Pause();
            Debug.Log($"[AlleyFlash] Fade to black starts (church frozen at {(churchDirector != null ? churchDirector.time : 0):0.00}s).", this);

            // 1) church dips to black and its sound ducks (the church keeps moving meanwhile)
            float v0 = 1f;   // the duck goes through the mixer (AudioManager.SetEffectsDuck): the music is never lowered
            float outTime = Mathf.Max(fadeOutTime, minFadeOutTime);
            for (float t = 0f; t < outTime; t += Time.unscaledDeltaTime)
            {
                float k = Smooth(t / outTime);
                SetOverlay(k); AudioManager.SetEffectsDuck(Mathf.Lerp(v0, duckedVolume, Mathf.Clamp01(t / duckTime)));
                yield return null;
            }
            SetOverlay(1f); AudioManager.SetEffectsDuck(duckedVolume);
            yield return new WaitForEndOfFrame();                           // the black is really on screen...
            yield return new WaitForEndOfFrame();
            yield return new WaitForSecondsRealtime(holdBlack);              // ...and stays for a moment, only then the cut

            Debug.Log($"[AlleyFlash] Screen fully black (overlay alpha {(overlay != null ? overlay.alpha : -1):0.00}); switching to the alley.", this);

            // 2) switch worlds while the screen is black
            _ambientMode = RenderSettings.ambientMode; _ambient = RenderSettings.ambientLight; _skybox = RenderSettings.skybox;
            _fog = RenderSettings.fog; _fogMode = RenderSettings.fogMode; _fogColor = RenderSettings.fogColor; _fogDensity = RenderSettings.fogDensity; _sun = RenderSettings.sun;

            Active = true;
            if (churchDirector != null) churchDirector.Pause();
            if (churchSun != null) churchSun.enabled = false;
            var music = introAudio != null ? introAudio : IntroAudio.Instance;
            if (music != null) music.SetFlash(true);

            flashRoot.SetActive(true);
            if (flashSun != null) flashSun.enabled = true;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = flashAmbientMode; RenderSettings.ambientLight = flashAmbient;
            RenderSettings.fog = flashFog; RenderSettings.fogMode = flashFogMode; RenderSettings.fogColor = flashFogColor; RenderSettings.fogDensity = flashFogDensity;
            if (flashSun != null) RenderSettings.sun = flashSun;
            if (flashCamera != null) flashCamera.enabled = true;
            foreach (var cg in flashRoot.GetComponentsInChildren<CanvasGroup>(true)) if (cg.name == "FadeCanvas") cg.alpha = 1f;   // the alley opens from black

            flashDirector.stopped += OnFlashStopped;
            flashDirector.time = 0;
            flashDirector.Play();
            yield return null;
            // keep our black a little longer, then lift it (the alley also opens from its own black)
            yield return new WaitForSecondsRealtime(holdBlack);
            for (float t = 0f; t < 0.4f; t += Time.unscaledDeltaTime) { SetOverlay(1f - Smooth(t / 0.4f)); yield return null; }
            SetOverlay(0f);

            // 3) alley plays; wait for it to end
            while (!_flashEnded) yield return null;

            // 4) back to the church, from black
            SetOverlay(1f);
            if (flashCamera != null) flashCamera.enabled = false;
            flashRoot.SetActive(false);
            RenderSettings.skybox = _skybox; RenderSettings.ambientMode = _ambientMode; RenderSettings.ambientLight = _ambient;
            RenderSettings.fog = _fog; RenderSettings.fogMode = _fogMode; RenderSettings.fogColor = _fogColor; RenderSettings.fogDensity = _fogDensity; RenderSettings.sun = _sun;
            if (churchSun != null) churchSun.enabled = true;
            if (churchDirector != null) churchDirector.Resume();
            if (music != null) music.SetFlash(false);
            Active = false;

            float dur = Mathf.Max(fadeInTime, restoreVolumeTime);
            for (float t = 0f; t < dur; t += Time.unscaledDeltaTime)
            {
                SetOverlay(1f - Smooth(t / fadeInTime));
                AudioManager.SetEffectsDuck(Mathf.Lerp(duckedVolume, v0, Smooth(t / restoreVolumeTime)));
                yield return null;
            }
            SetOverlay(0f); AudioManager.SetEffectsDuck(v0);
            _running = false;
        }

        void OnFlashStopped(PlayableDirector d)
        {
            flashDirector.stopped -= OnFlashStopped;
            _flashEnded = true;
        }

        // The black overlay must cover every camera (the alley has its own camera): screen-space overlay, on top.
        void MakeOverlayCoverEverything()
        {
            if (overlay == null)
            {
                // No black overlay assigned: make one, so the fade to black always exists.
                var go = new GameObject("AlleyBlackOverlay", typeof(Canvas));
                var canvas = go.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 32000;
                overlay = go.AddComponent<CanvasGroup>();
                overlay.alpha = 0f; overlay.blocksRaycasts = false; overlay.interactable = false;
                var img = new GameObject("Black", typeof(RectTransform)).AddComponent<UnityEngine.UI.Image>();
                img.transform.SetParent(go.transform, false);
                img.color = Color.black; img.raycastTarget = false;
                img.rectTransform.anchorMin = Vector2.zero; img.rectTransform.anchorMax = Vector2.one;
                img.rectTransform.offsetMin = Vector2.zero; img.rectTransform.offsetMax = Vector2.zero;
                Debug.LogWarning("[AlleyFlashController] No Overlay assigned: a black overlay was created.", this);
            }
            Canvas c = overlay.GetComponentInParent<Canvas>();
            if (c == null) return;
            c = c.rootCanvas;
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 32000;
        }

        void SetOverlay(float a) { if (overlay != null) overlay.alpha = Mathf.Clamp01(a); }
        static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    }
}
