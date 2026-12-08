using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Title
{
    /// <summary>
    /// "PRESS START" title screen over the chapel:
    ///  - stays black until the scene has settled (shaders compiled, no loading hitches), then fades in with the music;
    ///  - the camera holds a slow, breathing push-in on the nave (from the "TitleCameraPose" object, movable by hand);
    ///  - the logo fades in, then "PRESS START" (English / Portuguese) pulses between two ornament lines;
    ///  - any key, mouse button or gamepad button: the text flashes, everything fades to black, the next scene loads.
    /// The scene is prepared by Tools > Title > Build Press Start Scene.
    /// </summary>
    public class PressStartScreen : MonoBehaviour
    {
        [Header("Look")]
        public Sprite logo;
        public TMP_FontAsset font;
        public LocalizedText pressStart = new LocalizedText("PRESS START", "PRESSIONE START");
        public Color textColor = new Color(0.93f, 0.85f, 0.68f, 1f);
        public Color ornamentColor = new Color(0.78f, 0.62f, 0.38f, 1f);
        [Tooltip("Logo height as a fraction of the screen height.")]
        [Range(0.2f, 0.8f)] public float logoHeight = 0.5f;
        [Tooltip("Logo centre, from the bottom of the screen (0..1).")]
        [Range(0.3f, 0.9f)] public float logoY = 0.6f;
        [Range(0.05f, 0.4f)] public float pressStartY = 0.19f;
        [Tooltip("Dark edges drawn over the picture so the logo and the text read (0 = none).")]
        [Range(0f, 1f)] public float vignetteStrength = 0.6f;

        [Header("Camera")]
        [Tooltip("Where the camera stands (move this object to frame the shot). Empty = the camera stays where it is.")]
        public Transform cameraPose;
        [Tooltip("Metres the camera slowly moves forward over 'pushSeconds'.")]
        public float pushDistance = 1.2f;
        public float pushSeconds = 40f;
        [Tooltip("Gentle breathing sway of the camera (metres / degrees).")]
        public float sway = 0.04f;

        [Header("Timing")]
        public float startBlackSeconds = 0.5f;
        public float fadeInSeconds = 3f;
        public float logoDelay = 1.2f;
        public float logoFadeSeconds = 2.5f;
        public float pressStartDelay = 1.2f;
        public float maxWaitForReady = 20f;

        [Header("Sound")]
        public AudioClip music;
        [Range(0f, 1f)] public float musicVolume = 0.7f;
        [Tooltip("Played on every confirm (E / Enter): PRESS START, SETTINGS... (OST/Sounds/button-pressmp3)")]
        public AudioClip confirmSound;
        [Tooltip("Played when NEW GAME is chosen (OST/Sounds/new game confirm)")]
        public AudioClip newGameSound;

        [Header("Menu")]
        [Tooltip("Seconds on this screen before any input is accepted.")]
        public float inputLockSeconds = 10f;
        public LocalizedText newGameLabel = new LocalizedText("NEW GAME", "NOVO JOGO");
        public LocalizedText continueLabel = new LocalizedText("CONTINUE", "CONTINUAR");
        public LocalizedText settingsLabel = new LocalizedText("SETTINGS", "CONFIGURAÇÕES");
        [Tooltip("Shown above CONTINUE only when a battle was quick-saved (Battle menu > Quick-Save).")]
        public LocalizedText quickResumeLabel = new LocalizedText("QUICK-RESUME", "RETOMADA RÁPIDA");
        public LocalizedText quitLabel = new LocalizedText("QUIT GAME", "SAIR DO JOGO");

        // the menu's labels by index: 0 CONTINUE, 1 NEW GAME, 2 SETTINGS, 3 QUICK-RESUME (only with a quick-save; drawn
        // on top - hidden otherwise), 4 QUIT GAME (at the bottom)
        LocalizedText[] MenuLabels() => new[] { continueLabel, newGameLabel, settingsLabel, quickResumeLabel, quitLabel };
        // the items from top to bottom on screen (the order the up/down keys walk)
        static readonly int[] ScreenOrder = { 3, 0, 1, 2, 4 };
        [Tooltip("Continue / Settings are shown but cannot be chosen yet.")]
        public bool continueEnabled = false, settingsEnabled = false;
        [Range(1f, 1.3f)] public float selectedScale = 1.1f;
        public Color glowColor = new Color(1f, 0.62f, 0.28f, 0.85f);
        public Color disabledColor = new Color(0.42f, 0.39f, 0.35f, 0.45f);
        [Tooltip("Played when going back from the menu to PRESS START (OST/Sounds/back-pressed).")]
        public AudioClip backSound;
        [Tooltip("The SETTINGS screen (enables the SETTINGS option).")]
        public SettingsMenu settings;

        [Header("Next")]
        [Tooltip("Scene loaded by NEW GAME (the intro).")]
        public string nextScene = "LogoIntro";
        public float fadeOutSeconds = 1.6f;
        [Tooltip("Seconds the screen stays black after the fade, before the next scene loads.")]
        public float blackBeforeNextScene = 1.5f;

        Camera _cam;
        Vector3 _camPos; Quaternion _camRot;
        CanvasGroup _logoGroup, _pressGroup;
        Image _black;
        TMP_Text _press;
        bool _ready, _leaving, _menuOpen;
        float _menuReadyAt;
        CanvasGroup _menuGroup;
        readonly System.Collections.Generic.List<TMP_Text> _items = new System.Collections.Generic.List<TMP_Text>();
        RawImage _glow;
        int _sel;
        float _axisCooldown;
        float _t;

        void Awake()
        {
            BuildUI();
            SetBlack(1f);
        }

        void Start()
        {
            _cam = Camera.main;
            if (_cam != null)
            {
                if (cameraPose != null) _cam.transform.SetPositionAndRotation(cameraPose.position, cameraPose.rotation);
                _camPos = _cam.transform.position; _camRot = _cam.transform.rotation;
                foreach (var b in _cam.GetComponents<MonoBehaviour>())          // nothing else may steer the camera here
                {
                    string ns = b.GetType().Namespace ?? "";
                    if (b.enabled && !ns.StartsWith("UnityEngine.Rendering")) b.enabled = false;
                }
            }
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(startBlackSeconds);
            yield return WaitUntilReady();
            if (music != null) MusicManager.Get().Play(music, musicVolume, fadeInSeconds);   // the game's only music player
            _ready = true;
            yield return Fade(1f, 0f, fadeInSeconds);
            yield return new WaitForSecondsRealtime(logoDelay);
            yield return FadeGroup(_logoGroup, 0f, 1f, logoFadeSeconds);
            yield return new WaitForSecondsRealtime(pressStartDelay);
            _pressGroup.alpha = 0f;
            _pressGroup.gameObject.SetActive(true);
        }

        void Update()
        {
            if (!_ready) return;
            _t += Time.unscaledDeltaTime;

            // camera: slow push-in + breathing
            if (_cam != null)
            {
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_t / Mathf.Max(1f, pushSeconds)));
                Vector3 fwd = _camRot * Vector3.forward;
                Vector3 drift = new Vector3(Mathf.Sin(_t * 0.31f), Mathf.Sin(_t * 0.23f + 1.3f) * 0.6f, 0f) * sway;
                _cam.transform.position = _camPos + fwd * pushDistance * k + _camRot * drift;
                _cam.transform.rotation = _camRot * Quaternion.Euler(Mathf.Sin(_t * 0.19f) * sway * 6f, Mathf.Sin(_t * 0.27f + 0.7f) * sway * 8f, 0f);
            }

            // PRESS START: slow pulse once visible
            if (_pressGroup.gameObject.activeSelf && !_leaving)
                _pressGroup.alpha = Mathf.Lerp(_pressGroup.alpha, 0.55f + 0.45f * (0.5f + 0.5f * Mathf.Sin(_t * 2.2f)), 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime));

            if (_leaving || _t < inputLockSeconds) return;           // every input is blocked for the first seconds
            if (!_menuOpen) { if (_pressGroup.gameObject.activeSelf && Confirm()) StartCoroutine(OpenMenu()); return; }
            if (settings != null && settings.IsOpen) { _menuReadyAt = Time.unscaledTime + 0.6f; return; }
            if (SaveDiaryUI.IsOpen || SaveSystem.Loading) { _menuReadyAt = Time.unscaledTime + 0.3f; return; }   // CONTINUE's diary has the keys
            // Back on the menu itself (not the one that just closed the Settings) -> PRESS START
            if (Time.unscaledTime < _menuReadyAt || _menuGroup.alpha < 0.99f) return;    // the menu takes input only when fully back
            if (GameInput.TakeBack()) { StartCoroutine(BackToPressStart()); return; }
            MenuInput();
        }

        // Start / Enter (keyboard or gamepad)
        // keyboard and controller through GameInput: E / Enter / Space, A, and Start on the PRESS START prompt
        static bool Confirm() => GameInput.TakeConfirm() || GameInput.MenuDown;

        // order on screen: (3 QUICK-RESUME,) 0 CONTINUE, 1 NEW GAME, 2 SETTINGS, 4 QUIT GAME
        bool Enabled(int i) => i == 1 || i == 4 || (i == 0 && (continueEnabled || SaveSystem.AnyExists)) || (i == 2 && (settingsEnabled || settings != null)) || (i == 3 && QuickSave.Exists);

        /// <summary>Back (Q / Esc / B) on the menu: the options fade out and PRESS START comes back.</summary>
        IEnumerator BackToPressStart()
        {
            _menuOpen = false;
            PlayUi(backSound);
            yield return FadeGroup(_menuGroup, _menuGroup.alpha, 0f, 0.25f);
            _menuGroup.gameObject.SetActive(false);
            _press.color = textColor;
            _pressGroup.alpha = 0f;
            _pressGroup.gameObject.SetActive(true);
        }

        IEnumerator OpenMenu()
        {
            _menuOpen = true;
            PlayUi(confirmSound);
            for (float t = 0f; t < 0.3f; t += Time.unscaledDeltaTime)
            {
                float f = Mathf.Abs(Mathf.Sin(t / 0.3f * Mathf.PI * 2f));
                _press.color = Color.Lerp(textColor, Color.white, f);
                yield return null;
            }
            yield return FadeGroup(_pressGroup, _pressGroup.alpha, 0f, 0.35f);
            _pressGroup.gameObject.SetActive(false);
            _sel = QuickSave.Exists ? 3 : 1;
            _menuGroup.gameObject.SetActive(true);
            RefreshMenu(true);
            yield return FadeGroup(_menuGroup, 0f, 1f, 0.45f);
            _menuReadyAt = Time.unscaledTime + 0.15f;
        }

        void MenuInput()
        {
            int dir = GameInput.MenuVertical;
            if (dir != 0)
            {
                int at = System.Array.IndexOf(ScreenOrder, _sel), n = _sel;
                for (int i = 0; i < ScreenOrder.Length; i++)
                {
                    at = (at + dir + ScreenOrder.Length) % ScreenOrder.Length;
                    n = ScreenOrder[at];
                    if (n < _items.Count && Enabled(n)) break;
                }
                if (n != _sel) { _sel = n; UiSounds.UpDown(); }      // the game's up/down sound (Resources/Audio/UiSounds)
            }
            RefreshMenu(false);
            // read the press ONCE (it is used up when read), then act on the selected option
            if (Confirm() && Enabled(_sel))
            {
                if (_sel == 1) StartCoroutine(Leave());
                else if (_sel == 0) { PlayUi(confirmSound); SaveDiaryUI.Open(false); }   // CONTINUE: the diary, load only
                else if (_sel == 3) StartCoroutine(Leave(QuickSave.Resume));
                else if (_sel == 2 && settings != null) { PlayUi(confirmSound); StartCoroutine(OpenSettings()); }
                else if (_sel == 4) StartCoroutine(Leave(QuitGame));
            }
        }

        System.Collections.IEnumerator OpenSettings()
        {
            yield return FadeGroup(_menuGroup, _menuGroup.alpha, 0f, 0.2f);
            yield return FadeGroup(_logoGroup, _logoGroup.alpha, 0f, 0.2f);
            settings.Open(() => StartCoroutine(BackFromSettings()));
        }

        System.Collections.IEnumerator BackFromSettings()
        {
            StartCoroutine(FadeGroup(_logoGroup, 0f, 1f, 0.3f));
            yield return FadeGroup(_menuGroup, 0f, 1f, 0.3f);
            _menuReadyAt = Time.unscaledTime + 0.15f;
        }

        // 2D UI sound, scaled by Settings > SFX Volume
        AudioSource _ui;
        void PlayUi(AudioClip c, float vol = 1f)
        {
            if (c == null) return;
            if (_ui == null) { _ui = AudioManager.Route(gameObject.AddComponent<AudioSource>(), AudioCategory.SFX); _ui.playOnAwake = false; _ui.spatialBlend = 0f; _ui.ignoreListenerPause = true; }
            _ui.PlayOneShot(c, vol);
        }

        void RefreshMenu(bool snap)
        {
            float k = snap ? 1f : 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime);
            for (int i = 0; i < _items.Count; i++)
            {
                var t = _items[i];
                bool on = i == _sel;
                float target = on ? selectedScale : 1f;
                t.rectTransform.localScale = Vector3.one * Mathf.Lerp(t.rectTransform.localScale.x, target, k);
                Color c = !Enabled(i) ? disabledColor : on ? Color.Lerp(textColor, Color.white, 0.35f) : textColor * new Color(0.85f, 0.85f, 0.85f, 1f);
                t.color = Color.Lerp(t.color, c, k);
            }
            if (_glow != null && _sel < _items.Count)
            {
                var g = _glow.rectTransform;
                g.anchoredPosition = Vector2.Lerp(g.anchoredPosition, _items[_sel].rectTransform.anchoredPosition, k);
                float pulse = 0.85f + 0.15f * Mathf.Sin(_t * 2.4f);
                _glow.color = new Color(glowColor.r, glowColor.g, glowColor.b, glowColor.a * pulse);
            }
        }

        IEnumerator Leave(System.Action go = null)
        {
            _leaving = true;
            var clip = newGameSound != null && go != (System.Action)QuitGame ? newGameSound : confirmSound;   // quitting: the plain confirm
            if (clip != null)
            {
                // on its own object that survives the scene change, so the sound plays to the end over the intro
                var sfx = new GameObject("NewGameSfx");
                DontDestroyOnLoad(sfx);
                var src = sfx.AddComponent<AudioSource>();
                src.spatialBlend = 0f; src.ignoreListenerPause = true;
                AudioManager.Route(src, AudioCategory.SFX); src.PlayOneShot(clip, 1f);
                Destroy(sfx, clip.length + 0.2f);
            }
            // quick bright flash of the text, then everything fades
            for (float t = 0f; t < 0.35f; t += Time.unscaledDeltaTime)
            {
                float f = Mathf.Sin(t / 0.35f * Mathf.PI * 3f);
                if (_sel < _items.Count) _items[_sel].color = Color.Lerp(textColor, Color.white, Mathf.Abs(f));
                yield return null;
            }
            if (music != null && MusicManager.Get().CurrentClip == music) MusicManager.Get().Stop(fadeOutSeconds);
            yield return Fade(0f, 1f, fadeOutSeconds);
            yield return new WaitForSecondsRealtime(blackBeforeNextScene);     // a breath of black before the intro starts
            if (go != null) { go(); yield break; }
            if (!string.IsNullOrEmpty(nextScene) && Application.CanStreamedLevelBeLoaded(nextScene)) { LoadingScreen.ShowNow(); LoadingScreen.Load(nextScene); }
            else Debug.LogWarning("[PressStart] Next scene '" + nextScene + "' is not in the Build Settings.");
        }

        IEnumerator WaitUntilReady()
        {
            float waited = 0f; int smooth = 0;
            while (waited < maxWaitForReady)
            {
                bool compiling = false;
#if UNITY_EDITOR
                compiling = UnityEditor.ShaderUtil.anythingCompiling;
#endif
                smooth = (!compiling && Time.unscaledDeltaTime < 0.1f) ? smooth + 1 : 0;
                if (smooth >= 15) break;
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        // ------------------------------------------------------------------ UI

        void BuildUI()
        {
            var cgo = new GameObject("PressStartUI");
            cgo.transform.SetParent(transform, false);
            var canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;          // sized by the screen height: same look on any aspect

            // a soft dark vignette so the logo and the text read over the busy chapel
            var vig = new GameObject("Vignette").AddComponent<RawImage>();
            vig.transform.SetParent(cgo.transform, false);
            Stretch(vig.rectTransform, Vector2.zero, Vector2.one);
            vig.texture = VignetteTexture(); vig.raycastTarget = false;
            vig.color = new Color(0f, 0f, 0f, vignetteStrength);

            // logo
            _logoGroup = Group("Logo", cgo.transform);
            var lrt = (RectTransform)_logoGroup.transform;
            lrt.anchorMin = lrt.anchorMax = new Vector2(0.5f, logoY);
            float h = 1080f * logoHeight;
            float aspect = logo != null ? logo.rect.width / logo.rect.height : 1.3f;
            lrt.sizeDelta = new Vector2(h * aspect, h);
            if (logo != null)
            {
                var img = new GameObject("LogoImage").AddComponent<Image>();
                img.transform.SetParent(lrt, false);
                Stretch(img.rectTransform, Vector2.zero, Vector2.one);
                img.sprite = logo; img.preserveAspect = true; img.raycastTarget = false;
            }
            else
            {
                var t = Text("LogoText", lrt, 120, textColor);
                t.text = "WHEN HEAVEN FALLS";
            }
            _logoGroup.alpha = 0f;

            // PRESS START between two ornament lines
            _pressGroup = Group("PressStart", cgo.transform);
            var prt = (RectTransform)_pressGroup.transform;
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, pressStartY);
            prt.sizeDelta = new Vector2(1100f, 90f);
            _press = Text("Text", prt, 46, textColor);
            _press.characterSpacing = 22f;
            _press.text = pressStart.Current;
            Ornament(prt, -1); Ornament(prt, +1);
            PlaceOrnaments();
            _pressGroup.gameObject.SetActive(false);

            // menu: NEW GAME / CONTINUE / SETTINGS, vertical, with a soft glow behind the selected one
            _menuGroup = Group("Menu", cgo.transform);
            var mrt = (RectTransform)_menuGroup.transform;
            mrt.anchorMin = mrt.anchorMax = new Vector2(0.5f, pressStartY + 0.05f);
            mrt.sizeDelta = new Vector2(900f, 260f);
            _glow = new GameObject("Glow").AddComponent<RawImage>();
            _glow.transform.SetParent(mrt, false);
            _glow.rectTransform.sizeDelta = new Vector2(620f, 92f);
            _glow.texture = GlowTexture(); _glow.raycastTarget = false; _glow.color = glowColor;
            LocalizedText[] labels = MenuLabels();
            for (int i = 0; i < labels.Length; i++)
            {
                var go = new GameObject("Item_" + i, typeof(RectTransform));
                go.transform.SetParent(mrt, false);
                var rt = (RectTransform)go.transform;
                rt.sizeDelta = new Vector2(800f, 70f);
                rt.anchoredPosition = new Vector2(0f, i == 3 ? 160f : i == 4 ? -160f : 80f - i * 80f);   // QUICK-RESUME above CONTINUE, QUIT at the bottom
                var t = go.AddComponent<TextMeshProUGUI>();
                if (font != null) t.font = font;
                t.fontSize = 44; t.alignment = TextAlignmentOptions.Center; t.characterSpacing = 16f;
                t.textWrappingMode = TextWrappingModes.NoWrap; t.raycastTarget = false;
                t.outlineWidth = 0.12f; t.outlineColor = new Color32(0, 0, 0, 180);
                t.text = labels[i].Current; TextFit.Auto(t);
                _items.Add(t);
                // switched off only AFTER the text is set up: a text added to a switched-off object is not ready yet
                // (no material) and setting its outline threw - the title screen froze when there was no quick-save
                if (i == 3 && !QuickSave.Exists) go.SetActive(false);                // no quick-save: no QUICK-RESUME
            }
            _menuGroup.alpha = 0f;
            _menuGroup.gameObject.SetActive(false);

            var fade = new GameObject("Fade").AddComponent<Image>();
            fade.transform.SetParent(cgo.transform, false);
            Stretch(fade.rectTransform, Vector2.zero, Vector2.one);
            fade.raycastTarget = false;
            _black = fade;
        }

        // QUIT GAME: after the fade to black (Leave), the game closes (in the Editor: play mode stops)
        static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void OnEnable() { LocalizationManager.OnLanguageChanged += Relocalize; }
        void OnDisable() { LocalizationManager.OnLanguageChanged -= Relocalize; }
        void Relocalize(GameLanguage _)
        {
            if (_press != null) { _press.text = pressStart.Current; PlaceOrnaments(); }
            LocalizedText[] labels = MenuLabels();
            for (int i = 0; i < _items.Count && i < labels.Length; i++) _items[i].text = labels[i].Current;
        }

        static Texture2D GlowTexture()
        {
            const int W = 128, H = 32;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = x / (W - 1f) * 2f - 1f, v = y / (H - 1f) * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v)); a = a * a * (3f - 2f * a);
                    tex.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            tex.Apply();
            return tex;
        }

        readonly System.Collections.Generic.List<(RectTransform line, RectTransform dia, int side)> _ornaments = new System.Collections.Generic.List<(RectTransform, RectTransform, int)>();

        /// <summary>The ornaments sit just outside the text, whatever its length (PRESSIONE START is longer).</summary>
        void PlaceOrnaments()
        {
            if (_press == null) return;
            float half = Mathf.Max(220f, _press.GetPreferredValues(_press.text).x * 0.5f) + 42f;
            foreach (var o in _ornaments)
            {
                o.dia.anchoredPosition = new Vector2(o.side * half, 0f);
                o.line.anchoredPosition = new Vector2(o.side * (half + 8f), 0f);
            }
        }

        void Ornament(RectTransform parent, int side)
        {
            // thin line fading outwards with a small diamond at the inner end
            var line = new GameObject(side < 0 ? "LineLeft" : "LineRight").AddComponent<RawImage>();
            line.transform.SetParent(parent, false);
            var rt = line.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(side < 0 ? 1f : 0f, 0.5f);
            rt.anchoredPosition = new Vector2(side * 270f, 0f);
            rt.sizeDelta = new Vector2(240f, 3f);
            line.texture = LineTexture(side < 0);
            line.color = ornamentColor; line.raycastTarget = false;

            var dia = new GameObject("Diamond").AddComponent<Image>();
            dia.transform.SetParent(parent, false);
            var drt = dia.rectTransform;
            drt.anchorMin = drt.anchorMax = new Vector2(0.5f, 0.5f);
            drt.anchoredPosition = new Vector2(side * 262f, 0f);
            drt.sizeDelta = new Vector2(11f, 11f);
            drt.localRotation = Quaternion.Euler(0, 0, 45f);
            dia.color = ornamentColor; dia.raycastTarget = false;
            _ornaments.Add((rt, drt, side));
        }

        TMP_Text Text(string name, Transform parent, float size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Stretch((RectTransform)go.transform, Vector2.zero, Vector2.one);
            var t = go.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.fontSize = size; t.color = color; t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap; t.raycastTarget = false;
            t.outlineWidth = 0.12f; t.outlineColor = new Color32(0, 0, 0, 180); TextFit.Auto(t);
            return t;
        }

        static CanvasGroup Group(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var g = go.AddComponent<CanvasGroup>(); g.blocksRaycasts = false; g.interactable = false;
            return g;
        }

        static void Stretch(RectTransform rt, Vector2 min, Vector2 max)
        { rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero; }

        static Texture2D VignetteTexture()
        {
            const int W = 128, H = 72;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = x / (W - 1f) * 2f - 1f, v = y / (H - 1f) * 2f - 1f;
                    float r = Mathf.Sqrt(u * u * 0.8f + v * v);
                    float a = Mathf.SmoothStep(0.55f, 1.35f, r) * 0.9f + Mathf.SmoothStep(0.5f, -1f, v) * 0.25f;   // edges + a bit at the bottom (text area)
                    tex.SetPixel(x, y, new Color(0, 0, 0, Mathf.Clamp01(a)));
                }
            tex.Apply();
            return tex;
        }

        static Texture2D LineTexture(bool fadeLeft)
        {
            const int W = 256;
            var tex = new Texture2D(W, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < W; x++)
            {
                float u = x / (W - 1f);
                float a = fadeLeft ? Mathf.SmoothStep(0f, 1f, u) : Mathf.SmoothStep(1f, 0f, u);
                tex.SetPixel(x, 0, new Color(1, 1, 1, a));
            }
            tex.Apply();
            return tex;
        }

        void SetBlack(float a) { if (_black != null) _black.color = new Color(0, 0, 0, a); }

        IEnumerator Fade(float from, float to, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) { SetBlack(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds))); yield return null; }
            SetBlack(to);
        }

        static IEnumerator FadeGroup(CanvasGroup g, float from, float to, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) { g.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds)); yield return null; }
            g.alpha = to;
        }

    }
}
