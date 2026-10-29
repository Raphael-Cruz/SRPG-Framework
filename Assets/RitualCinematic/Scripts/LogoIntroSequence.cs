using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Ritual
{
    /// <summary>
    /// Studio intro: black screen, the Iron Grid logo fades in, its grid pulses (blue tiles three times, then the
    /// red ones three times), it fades out; then the author's emblem fades in, holds and fades out; then the next scene
    /// (the church, which itself opens from black) is loaded.
    /// The total length is matched to the narration: the emblem holds for whatever time is left, so the church begins
    /// exactly when the narration ends. Every duration is a plain field.
    /// </summary>
    public class LogoIntroSequence : MonoBehaviour
    {
        [Header("Logo 1 - Iron Grid Studios")]
        public CanvasGroup logo;
        [Tooltip("Tiles that pulse in blue.")] public Image[] blueTiles;
        [Tooltip("Tiles that pulse in red.")] public Image[] redTiles;
        public Color blue = new Color(0.18f, 0.55f, 1f, 1f);
        public Color red = new Color(1f, 0.12f, 0.08f, 1f);
        [Range(0f, 1f)] public float peak = 0.9f;
        [Tooltip("How many times each colour pulses.")] public int pulsesPerColor = 3;
        [Tooltip("Length of one pulse (rise and fall).")] public float pulseSeconds = 1.0f;

        [Header("Logo 1 timing (seconds)")]
        [Tooltip("Black screen before anything appears.")] public float startBlack = 1.0f;
        public float fadeIn = 2.5f;
        [Tooltip("Pause between the blue and the red pulses.")] public float gap = 0.5f;
        public float hold = 1.0f;
        public float fadeOut = 2.5f;

        [Header("Logo 2 - author's emblem")]
        public CanvasGroup logo2;
        [Tooltip("Black between the two logos.")] public float betweenLogosBlack = 0.5f;
        public float logo2FadeIn = 2.5f;
        public float logo2FadeOut = 2.5f;
        [Tooltip("The emblem never holds for less than this.")] public float minLogo2Hold = 3f;

        [Header("Total length")]
        [Tooltip("Make the whole intro as long as the narration (its start time + its audio length).")] public bool matchNarrationLength = true;
        [Tooltip("Used when no narration audio is assigned.")] public float fallbackTotalSeconds = 38f;
        [Tooltip("Black screen kept after the last fade out, before the next scene loads.")] public float endBlack = 0.5f;

        [Header("Background (behind both logos, fullscreen)")]
        [Tooltip("Image shown fullscreen behind the logos (it covers the screen keeping its proportions). " +
                 "Empty in the Editor = RitualCinematic/logo/background.png.")]
        public Texture2D background;
        [Tooltip("ON: the background fades in and out together with each logo (black at the start, between the logos " +
                 "and at the end stays black). OFF: it stays visible for the whole intro.")]
        public bool backgroundFollowsLogos = true;

        [Header("After the intro")]
        public string nextScene = "ChapelScene";
        public bool loadNextScene = true;

        [Header("Read-only")]
        public float totalSecondsNow;
        public float logo2HoldNow;

        float _t;
        int _frames;
        bool _done;

        /// <summary>Second of the intro at which the last fade (emblem to the church) begins; -1 when no intro is running.</summary>
        public static float FinalFadeStart = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { FinalFadeStart = -1f; }

        /// <summary>Time step that ignores the load hitch of the first frames, so the black start and the fade in are never skipped.</summary>
        public static float SafeDelta(int framesSinceStart)
        {
            if (framesSinceStart < 3) return 0f;
            return Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        }

        float PulseBlock { get { return Mathf.Max(1, pulsesPerColor) * pulseSeconds; } }
        float Logo1Length { get { return fadeIn + PulseBlock + gap + PulseBlock + hold + fadeOut; } }

        float TargetTotal()
        {
            var n = NarrationPlayer.Instance;
            if (matchNarrationLength && n != null && n.narrationClip != null) return n.startTime + n.narrationClip.length;
            return fallbackTotalSeconds;
        }

        RawImage _bg;

        // Builds the fullscreen background behind the logos (first child of their canvas = drawn first, at the back).
        void BuildBackground()
        {
#if UNITY_EDITOR
            if (background == null)
                background = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/RitualCinematic/logo/background.png");
#endif
            if (background == null) return;

            Canvas canvas = null;
            if (logo != null) canvas = logo.GetComponentInParent<Canvas>();
            if (canvas == null && logo2 != null) canvas = logo2.GetComponentInParent<Canvas>();
            if (canvas == null) { Debug.LogWarning("[LogoIntroSequence] No Canvas found for the background.", this); return; }
            canvas = canvas.rootCanvas;

            // Full-screen frame...
            var frame = new GameObject("Background", typeof(RectTransform)).GetComponent<RectTransform>();
            frame.SetParent(canvas.transform, false);
            frame.SetAsFirstSibling();
            frame.anchorMin = Vector2.zero; frame.anchorMax = Vector2.one;
            frame.offsetMin = Vector2.zero; frame.offsetMax = Vector2.zero;
            frame.gameObject.AddComponent<RectMask2D>();

            // ...with the image covering it, keeping its proportions (no stretching).
            _bg = new GameObject("Image", typeof(RectTransform)).AddComponent<RawImage>();
            _bg.rectTransform.SetParent(frame, false);
            _bg.texture = background;
            _bg.raycastTarget = false;
            var fit = _bg.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = background.width / (float)Mathf.Max(1, background.height);
            _bg.color = new Color(1f, 1f, 1f, backgroundFollowsLogos ? 0f : 1f);
        }

        void Awake()
        {
            BuildBackground();
            if (logo != null) logo.alpha = 0f;
            if (logo2 != null) logo2.alpha = 0f;
            Clear(blueTiles); Clear(redTiles);
        }

        void Update()
        {
            if (_done) return;
            _frames++;
            _t += SafeDelta(_frames);

            float fixedPart = startBlack + Logo1Length + betweenLogosBlack + logo2FadeIn + logo2FadeOut + endBlack;
            float hold2 = Mathf.Max(minLogo2Hold, TargetTotal() - fixedPart);
            float total = fixedPart + hold2;
            totalSecondsNow = total; logo2HoldNow = hold2;
            FinalFadeStart = total - endBlack - logo2FadeOut;      // the music begins here, as the last fade starts

            // logo 1
            float t1 = _t - startBlack;
            float l1 = Logo1Length;
            if (logo != null) logo.alpha = (t1 < 0f || t1 > l1) ? 0f : Smooth(t1 / fadeIn) * (1f - Smooth((t1 - (l1 - fadeOut)) / fadeOut));
            float blueStart = fadeIn, redStart = fadeIn + PulseBlock + gap;
            Drive(blueTiles, blue, t1 - blueStart);
            Drive(redTiles, red, t1 - redStart);

            // logo 2
            float t2 = _t - (startBlack + l1 + betweenLogosBlack);
            float l2 = logo2FadeIn + hold2 + logo2FadeOut;
            if (logo2 != null) logo2.alpha = (t2 < 0f || t2 > l2) ? 0f : Smooth(t2 / logo2FadeIn) * (1f - Smooth((t2 - (l2 - logo2FadeOut)) / logo2FadeOut));

            if (_bg != null && backgroundFollowsLogos)
                _bg.color = new Color(1f, 1f, 1f, Mathf.Max(logo != null ? logo.alpha : 0f, logo2 != null ? logo2.alpha : 0f));

            if (_t >= total) Finish();
        }

        // each colour pulses together, "pulsesPerColor" times; a pulse starts and ends dark
        void Drive(Image[] tiles, Color color, float t)
        {
            if (tiles == null) return;
            float a = 0f;
            if (t >= 0f && t <= PulseBlock) a = peak * (0.5f - 0.5f * Mathf.Cos(t / pulseSeconds * Mathf.PI * 2f));
            for (int i = 0; i < tiles.Length; i++)
            {
                if (tiles[i] == null) continue;
                var c = color; c.a = a; tiles[i].color = c;
            }
        }

        static void Clear(Image[] tiles)
        {
            if (tiles == null) return;
            foreach (var im in tiles) if (im != null) { var c = im.color; c.a = 0f; im.color = c; }
        }

        void Finish()
        {
            _done = true;
            if (logo != null) logo.alpha = 0f;
            if (logo2 != null) logo2.alpha = 0f;
            if (_bg != null && backgroundFollowsLogos) _bg.color = new Color(1f, 1f, 1f, 0f);
            Clear(blueTiles); Clear(redTiles);
            if (loadNextScene && !string.IsNullOrEmpty(nextScene) && Application.CanStreamedLevelBeLoaded(nextScene)) SceneManager.LoadScene(nextScene);
            else Debug.Log("LogoIntroSequence finished (next scene '" + nextScene + "' not loaded).");
        }

        static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    }
}
