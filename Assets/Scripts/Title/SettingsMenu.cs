using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Title
{
    /// <summary>
    /// SETTINGS screen (left: the categories in the gothic left frame with the selector; right: the options of the
    /// chosen category in the big frame, with sliders, check boxes and choices, and a description line at the bottom).
    /// Built in code from the three Art/MainMenu textures. Open() shows it, the callback runs when the player backs out.
    /// Keys: Up/Down (W/S, stick) move, E / Enter / Space select, Left/Right (A/D) change a value, Q / Esc go back.
    /// Every value is saved at once (GameSettings / LocalizationManager).
    /// </summary>
    public class SettingsMenu : MonoBehaviour
    {
        [Header("Art (Assets/Art/MainMenu)")]
        public Texture2D leftFrame;
        public Texture2D rightFrame;
        public Texture2D selector;
        public TMP_FontAsset font;
        public TMP_FontAsset titleFont;

        [Header("Sounds (OST/Sounds)")]
        [Tooltip("Confirm (E / Enter): entering a category, ticking a box, BACK.")]
        public AudioClip pressSound;
        [Tooltip("Going back (Q / Esc).")]
        public AudioClip backSound;

        [Header("Colours")]
        public Color textColor = new Color(0.86f, 0.80f, 0.68f, 1f);
        public Color selectedColor = new Color(1f, 0.93f, 0.78f, 1f);
        public Color headerColor = new Color(0.90f, 0.82f, 0.66f, 1f);
        public Color gold = new Color(0.80f, 0.60f, 0.33f, 1f);
        public Color dimColor = new Color(0.55f, 0.50f, 0.42f, 1f);
        public Color glowColor = new Color(1f, 0.62f, 0.28f, 0.85f);
        [Tooltip("Where the drawn panel's centre is inside each frame image (fraction of its width from the centre).")]
        public float leftContentCenterX = 0.035f;
        public float rightContentCenterX = -0.021f;
        [Range(1f, 1.3f)] public float selectedScale = 1.1f;

        [Header("Layout inside the frames (fractions of the frame's height from its centre, + = up)")]
        [Tooltip("Left frame: the title in its top box.")]
        public float leftTitleY = 0.262f;
        [Tooltip("Left frame: the first category.")]
        public float leftTabsTopY = 0.17f;
        [Tooltip("Left frame: gap between categories, in pixels of an 800-high frame.")]
        public float leftTabStep = 58f;
        [Tooltip("Left frame: BACK.")]
        public float leftBackY = -0.305f;
        [Tooltip("Left frame: width of the title / category texts (fraction of the frame's width).")]
        public float leftTextWidth = 0.56f;
        [Tooltip("Right frame: top of the options list.")]
        public float rightTopY = 0.25f;
        [Tooltip("Right frame: the description line at the bottom.")]
        public float rightDescY = -0.335f;
        [Tooltip("Right frame: width of the option rows (fraction of the frame's width).")]
        public float rightRowWidth = 0.78f;
        [Tooltip("Where the two frames sit on a 1920x1080 screen (left frame from the screen's left edge, right frame from the centre).")]
        public Vector2 leftFramePosition = new Vector2(500f, -10f);
        public Vector2 rightFramePosition = new Vector2(250f, -10f);

        public bool IsOpen { get; private set; }

        enum Kind { Slider, Toggle, Choice, Header, Info }

        class Row
        {
            public Kind kind;
            public LocalizedText label, desc;
            public Func<float> getF; public Action<float> setF;
            public Func<bool> getB; public Action<bool> setB;
            public Func<int> getI; public Action<int> setI; public Func<string[]> options;
            // ui
            public RectTransform rt; public TMP_Text labelText, valueText; public RectTransform fill, handle; public Image box, check;
            public bool Selectable => kind != Kind.Header && kind != Kind.Info;
        }

        class Tab { public LocalizedText name; public List<Row> rows = new List<Row>(); public RectTransform content; public TMP_Text text; }

        readonly List<Tab> _tabs = new List<Tab>();
        int _tab = 1, _row = -1;
        bool _inPanel;
        Action _onClose;
        CanvasGroup _group;
        RectTransform _selector;
        Image _rowHighlight;
        TMP_Text _desc, _title, _back, _hintSelect, _hintBack;
        float _repeat, _axisCool;
        int _hDir;

        // ------------------------------------------------------------------ open / close

        public void Open(Action onClose)
        {
            if (_group == null) Build();
            _onClose = onClose;
            _inPanel = false; _row = -1;
            IsOpen = true;
            gameObject.SetActive(true);
            Relabel();
            ShowTab(_tab, true);
            StopAllCoroutines();
            StartCoroutine(Fade(0f, 1f, 0.3f));
        }

        void Close()
        {
            IsOpen = false;
            StopAllCoroutines();
            StartCoroutine(CloseRoutine());
        }

        System.Collections.IEnumerator CloseRoutine()
        {
            yield return Fade(1f, 0f, 0.25f);
            _onClose?.Invoke();
        }

        System.Collections.IEnumerator Fade(float a, float b, float s)
        {
            for (float t = 0f; t < s; t += Time.unscaledDeltaTime) { _group.alpha = Mathf.Lerp(a, b, t / s); yield return null; }
            _group.alpha = b;
        }

        // ------------------------------------------------------------------ input

        void Update()
        {
            if (!IsOpen || _group == null || _group.alpha < 0.5f) return;
            // keyboard and controller through GameInput (D-pad / stick, A = select, B = back)
            int v = GameInput.MenuVertical;
            int h = GameInput.MenuHorizontal;
            bool select = GameInput.TakeConfirm();
            bool back = GameInput.TakeBack();

            if (!_inPanel)
            {
                // categories + BACK (index = tabs.Count)
                if (v != 0) { _tab = (_tab + v + _tabs.Count + 1) % (_tabs.Count + 1); UiSounds.UpDown(); if (_tab < _tabs.Count) ShowTab(_tab, false); }
                if (select || h > 0)
                {
                    if (_tab == _tabs.Count) { if (select) { PlayUi(backSound); Close(); } }
                    else { int first = NextRow(-1, 1); if (first >= 0) { _inPanel = true; _row = first; if (select) PlayUi(pressSound); } }
                }
                else if (back) { PlayUi(backSound); Close(); }
            }
            else
            {
                var rows = _tabs[_tab].rows;
                if (v != 0) { int n = NextRow(_row, v); if (n >= 0 && n != _row) { _row = n; UiSounds.UpDown(); } }
                var r = rows[_row];
                if (h != 0) Change(r, h);
                if (select && (r.kind == Kind.Toggle)) { PlayUi(pressSound); Change(r, 1); }
                else if (select) PlayUi(pressSound);
                if (back) { PlayUi(backSound); _inPanel = false; _row = -1; }
            }
            Refresh();
        }

        // 2D UI sound, scaled by Settings > SFX Volume
        AudioSource _ui;
        void PlayUi(AudioClip c, float vol = 1f)
        {
            if (c == null) return;
            if (_ui == null) { _ui = AudioManager.Route(gameObject.AddComponent<AudioSource>(), AudioCategory.SFX); _ui.playOnAwake = false; _ui.spatialBlend = 0f; _ui.ignoreListenerPause = true; }
            _ui.PlayOneShot(c, vol);
        }

        int NextRow(int from, int dir)
        {
            var rows = _tabs[_tab].rows;
            for (int i = 1; i <= rows.Count; i++)
            {
                int n = from + dir * i;
                if (from < 0) n = dir > 0 ? i - 1 : rows.Count - i;
                n = (n % rows.Count + rows.Count) % rows.Count;
                if (rows[n].Selectable) return n;
            }
            return -1;
        }

        int VerticalInput()
        {
            int v = 0;
            if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) v = -1;
            if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) v = 1;
            float ax = 0f;
            bool keys = Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.S);
            if (!keys) try { ax = Input.GetAxisRaw("Vertical"); } catch (Exception) { }    // the keys drive this axis too
            _axisCool -= Time.unscaledDeltaTime;
            if (v == 0 && Mathf.Abs(ax) > 0.6f && _axisCool <= 0f) { v = ax > 0 ? -1 : 1; _axisCool = 0.22f; }
            if (Mathf.Abs(ax) < 0.3f && v == 0) _axisCool = 0f;
            return v;
        }

        /// <summary>Left/Right with hold-to-repeat (for the sliders).</summary>
        int HorizontalInput()
        {
            int held = 0;
            if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)) held = -1;
            if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)) held = 1;
            float ax = 0f; try { ax = Input.GetAxisRaw("Horizontal"); } catch (Exception) { }
            if (held == 0 && Mathf.Abs(ax) > 0.6f) held = ax > 0 ? 1 : -1;
            if (held == 0) { _hDir = 0; return 0; }
            if (held != _hDir) { _hDir = held; _repeat = 0.38f; return held; }
            _repeat -= Time.unscaledDeltaTime;
            if (_repeat <= 0f) { _repeat = 0.06f; return held; }
            return 0;
        }

        void Change(Row r, int dir)
        {
            switch (r.kind)
            {
                case Kind.Slider: r.setF(Mathf.Clamp01(Mathf.Round((r.getF() + dir * 0.05f) * 20f) / 20f)); break;
                case Kind.Toggle: r.setB(!r.getB()); break;
                case Kind.Choice:
                    int n = r.options().Length; if (n == 0) break;
                    r.setI(((r.getI() + dir) % n + n) % n); break;
            }
            Relabel();
        }

        // ------------------------------------------------------------------ build

        void Build()
        {
            DefineTabs();
            var cgo = new GameObject("SettingsUI");
            cgo.transform.SetParent(transform, false);
            var canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 30500;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 1f;
            _group = cgo.AddComponent<CanvasGroup>(); _group.alpha = 0f; _group.blocksRaycasts = false;
            var root = (RectTransform)cgo.transform;

            // dim the scene behind a little
            var dim = Img("Dim", root, null, new Color(0, 0, 0, 0.35f));
            Stretch(dim.rectTransform);

            // ---- left: categories
            var left = Raw("LeftFrame", root, leftFrame, new Vector2(405f, 1020f * 0.86f * 0.49f * 2f / 2f));
            var lrt = left.rectTransform;
            lrt.anchorMin = lrt.anchorMax = new Vector2(0f, 0.5f);
            float lh = 800f, lw = lh * (leftFrame != null ? leftFrame.width / (float)leftFrame.height : 0.49f);
            lrt.sizeDelta = new Vector2(lw, lh); lrt.anchoredPosition = leftFramePosition;
            float lx = lw * leftContentCenterX;      // the panel drawn in leftFrame.png is right of the png's centre

            _title = Text("Title", lrt, font, 44,          // EB Garamond: the title font has no Ç / Õ for "CONFIGURAÇÕES"
                 headerColor, TextAlignmentOptions.Center);
            Place(_title.rectTransform, new Vector2(lx, lh * leftTitleY), new Vector2(lw * (leftTextWidth + 0.04f), 54f));
            _title.enableAutoSizing = true; _title.fontSizeMin = 24; _title.fontSizeMax = 36;

            var glow = Raw("Glow", lrt, GlowTexture(), glowColor);
            _selector = glow.rectTransform;
            _selector.sizeDelta = new Vector2(lw * 0.66f, 60f);

            float y0 = lh * leftTabsTopY, step = leftTabStep;
            for (int i = 0; i < _tabs.Count; i++)
            {
                var t = Text("Tab_" + i, lrt, font, 30, textColor, TextAlignmentOptions.Center);
                t.enableAutoSizing = true; t.fontSizeMin = 16; t.fontSizeMax = 30;
                t.characterSpacing = 6f;
                Place(t.rectTransform, new Vector2(lx, y0 - i * step), new Vector2(lw * leftTextWidth, 50f));
                _tabs[i].text = t;
            }
            _back = Text("Back", lrt, font, 32, textColor, TextAlignmentOptions.Center);
            _back.enableAutoSizing = true; _back.fontSizeMin = 16; _back.fontSizeMax = 32;
            _back.characterSpacing = 6f;
            Place(_back.rectTransform, new Vector2(lx, lh * leftBackY), new Vector2(lw * leftTextWidth, 56f));

            // ---- right: options
            var right = Raw("RightFrame", root, rightFrame, Color.white).rectTransform;
            right.anchorMin = right.anchorMax = new Vector2(0.5f, 0.5f);
            float rh = 800f, rw = rh * (rightFrame != null ? rightFrame.width / (float)rightFrame.height : 1.22f);
            right.sizeDelta = new Vector2(rw, rh); right.anchoredPosition = rightFramePosition;

            _rowHighlight = Img("RowHighlight", right, null, new Color(gold.r, gold.g, gold.b, 0.13f));
            _rowHighlight.rectTransform.sizeDelta = new Vector2(rw * rightRowWidth, 36f);
            float rx = rw * rightContentCenterX;

            float cx = 0f, top = rh * rightTopY, rowH = 38f;
            foreach (var tab in _tabs)
            {
                var content = new GameObject("Content_" + tab.name.en, typeof(RectTransform)).GetComponent<RectTransform>();
                content.SetParent(right, false); content.sizeDelta = new Vector2(rw * 0.8f, rh * 0.7f); content.anchoredPosition = new Vector2(rx, 0f);
                tab.content = content;
                float y = top;
                foreach (var r in tab.rows)
                {
                    var rrt = new GameObject("Row", typeof(RectTransform)).GetComponent<RectTransform>();
                    rrt.SetParent(content, false);
                    float h = r.kind == Kind.Header ? 46f : rowH;
                    y -= h * 0.5f;
                    rrt.anchoredPosition = new Vector2(cx, y); rrt.sizeDelta = new Vector2(rw * rightRowWidth, h);
                    y -= h * 0.5f;
                    r.rt = rrt;
                    BuildRow(r, rrt, rw * rightRowWidth);
                }
            }

            _desc = Text("Description", right, font, 24, dimColor, TextAlignmentOptions.Center);
            Place(_desc.rectTransform, new Vector2(rx, rh * rightDescY), new Vector2(rw * (rightRowWidth - 0.04f), 40f));
            _desc.enableAutoSizing = true; _desc.fontSizeMin = 14; _desc.fontSizeMax = 24;
            _desc.fontStyle = FontStyles.Italic;

            // footer hints
            _hintSelect = Text("HintSelect", root, font, 26, textColor, TextAlignmentOptions.Right);
            _hintBack = Text("HintBack", root, font, 26, textColor, TextAlignmentOptions.Right);
            foreach (var (t, x) in new[] { (_hintSelect, -230f), (_hintBack, -60f) })
            {
                var rt = t.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f); rt.pivot = new Vector2(1f, 0f);
                rt.anchoredPosition = new Vector2(x, 34f); rt.sizeDelta = new Vector2(190f, 44f);
            }
        }

        void BuildRow(Row r, RectTransform rt, float w)
        {
            if (r.kind == Kind.Header)
            {
                var d = Diamond(rt, new Vector2(-w * 0.5f + 16f, 0f), 15f);
                r.labelText = Text("Header", rt, font, 30, headerColor, TextAlignmentOptions.Left);
                r.labelText.characterSpacing = 6f;
                r.labelText.enableAutoSizing = true; r.labelText.fontSizeMin = 16; r.labelText.fontSizeMax = 30;
                Place(r.labelText.rectTransform, new Vector2(40f, 0f), new Vector2(w - 40f, 50f));
                var line = Img("Line", rt, null, new Color(gold.r, gold.g, gold.b, 0.35f));
                line.rectTransform.sizeDelta = new Vector2(w, 2f); line.rectTransform.anchoredPosition = new Vector2(0f, -19f);
                return;
            }
            r.labelText = Text("Label", rt, font, 27, textColor, TextAlignmentOptions.Left);
            float lEnd = r.kind == Kind.Slider ? -0.1f * w : r.kind == Kind.Info ? w * 0.5f - 30f : -0.07f * w, lStart = -w * 0.5f + 30f;
            Place(r.labelText.rectTransform, new Vector2((lStart + lEnd) * 0.5f, 0f), new Vector2(lEnd - lStart, 44f));
            r.labelText.enableAutoSizing = true; r.labelText.fontSizeMin = 15; r.labelText.fontSizeMax = 27;
            if (r.kind == Kind.Info) { r.labelText.color = dimColor; r.labelText.alignment = TextAlignmentOptions.Center; return; }

            if (r.kind == Kind.Slider)
            {
                float tx = w * 0.12f, tw = w * 0.38f;
                var track = Img("Track", rt, null, new Color(0.08f, 0.06f, 0.04f, 0.9f));
                track.rectTransform.anchoredPosition = new Vector2(tx, 0f); track.rectTransform.sizeDelta = new Vector2(tw, 9f);
                var edge = track.gameObject.AddComponent<Outline>(); edge.effectColor = new Color(gold.r, gold.g, gold.b, 0.6f); edge.effectDistance = new Vector2(1f, -1f);
                var fill = Img("Fill", track.rectTransform, null, gold);
                r.fill = fill.rectTransform; r.fill.anchorMin = new Vector2(0f, 0.5f); r.fill.anchorMax = new Vector2(0f, 0.5f); r.fill.pivot = new Vector2(0f, 0.5f);
                r.fill.anchoredPosition = Vector2.zero; r.fill.sizeDelta = new Vector2(0f, 7f);
                r.handle = Diamond(track.rectTransform, Vector2.zero, 22f).rectTransform;
                r.handle.anchorMin = r.handle.anchorMax = new Vector2(0f, 0.5f);
                r.valueText = Text("Value", rt, font, 27, textColor, TextAlignmentOptions.Right);
                Place(r.valueText.rectTransform, new Vector2(w * 0.5f - 70f, 0f), new Vector2(110f, 44f));
            }
            else if (r.kind == Kind.Toggle)
            {
                r.box = Img("Box", rt, null, new Color(0.06f, 0.05f, 0.04f, 0.9f));
                r.box.rectTransform.anchoredPosition = new Vector2(w * 0.05f, 0f); r.box.rectTransform.sizeDelta = new Vector2(28f, 28f);
                var o = r.box.gameObject.AddComponent<Outline>(); o.effectColor = gold; o.effectDistance = new Vector2(1.5f, -1.5f);
                r.check = Img("Check", r.box.rectTransform, null, gold);
                r.check.rectTransform.sizeDelta = new Vector2(16f, 16f); r.check.rectTransform.localRotation = Quaternion.Euler(0, 0, 45f);
            }
            else if (r.kind == Kind.Choice)
            {
                r.valueText = Text("Value", rt, font, 27, textColor, TextAlignmentOptions.Center);
                r.valueText.enableAutoSizing = true; r.valueText.fontSizeMin = 15; r.valueText.fontSizeMax = 27;
                Place(r.valueText.rectTransform, new Vector2(w * 0.16f, 0f), new Vector2(w * 0.4f, 44f));
            }
        }

        // ------------------------------------------------------------------ the options

        static LocalizedText T(string en, string pt) => new LocalizedText(en, pt);

        void DefineTabs()
        {
            _tabs.Clear();
            var gameplay = new Tab { name = T("GAMEPLAY", "JOGABILIDADE") };
            gameplay.rows.Add(Header(T("DISPLAY", "EXIBIÇÃO")));
            gameplay.rows.Add(Toggle(T("Subtitles", "Legendas"), T("Show subtitles during dialogue and cutscenes.", "Mostra legendas nos diálogos e cenas."), () => GameSettings.Subtitles, b => GameSettings.Subtitles = b));
            gameplay.rows.Add(Toggle(T("Show Damage Numbers", "Mostrar Números de Dano"), T("Show the damage dealt above the units in battle.", "Mostra o dano causado acima das unidades em batalha."), () => GameSettings.ShowDamageNumbers, b => GameSettings.ShowDamageNumbers = b));
            gameplay.rows.Add(Choice(T("Text Speed", "Velocidade do Texto"), T("How fast dialogue text appears.", "A velocidade com que o texto dos diálogos aparece."),
                () => new[] { T("Slow", "Lenta").Current, T("Normal", "Normal").Current, T("Fast", "Rápida").Current }, () => GameSettings.TextSpeed, i => GameSettings.TextSpeed = i));

            var audio = new Tab { name = T("AUDIO", "ÁUDIO") };
            audio.rows.Add(Header(T("VOLUME", "VOLUME")));
            audio.rows.Add(Slider(T("Master Volume", "Volume Geral"), T("Adjust the overall volume of the game.", "Ajusta o volume geral do jogo."), () => GameSettings.MasterVolume, f => GameSettings.MasterVolume = f));
            audio.rows.Add(Slider(T("Music Volume", "Volume da Música"), T("Adjust the game's music volume.", "Ajusta o volume da música do jogo."), () => GameSettings.MusicVolume, f => GameSettings.MusicVolume = f));
            audio.rows.Add(Slider(T("SFX Volume", "Volume dos Efeitos"), T("Adjust the volume of sound effects.", "Ajusta o volume dos efeitos sonoros."), () => GameSettings.SfxVolume, f => GameSettings.SfxVolume = f));
            audio.rows.Add(Slider(T("Ambience Volume", "Volume do Ambiente"), T("Adjust the volume of ambient sounds.", "Ajusta o volume dos sons de ambiente."), () => GameSettings.AmbienceVolume, f => GameSettings.AmbienceVolume = f));
            audio.rows.Add(Header(T("OPTIONS", "OPÇÕES")));
            audio.rows.Add(Toggle(T("Mute on Focus Loss", "Silenciar Fora de Foco"), T("Mute the game when its window is not focused.", "Silencia o jogo quando a janela não está em foco."), () => GameSettings.MuteOnFocusLoss, b => GameSettings.MuteOnFocusLoss = b));
            audio.rows.Add(Toggle(T("Subtitles", "Legendas"), T("Show subtitles during dialogue and cutscenes.", "Mostra legendas nos diálogos e cenas."), () => GameSettings.Subtitles, b => GameSettings.Subtitles = b));
            audio.rows.Add(Toggle(T("Show Damage Numbers", "Mostrar Números de Dano"), T("Show the damage dealt above the units in battle.", "Mostra o dano causado acima das unidades em batalha."), () => GameSettings.ShowDamageNumbers, b => GameSettings.ShowDamageNumbers = b));

            var video = new Tab { name = T("VIDEO", "VÍDEO") };
            video.rows.Add(Header(T("DISPLAY", "TELA")));
            video.rows.Add(Toggle(T("Fullscreen", "Tela Cheia"), T("Play in fullscreen or in a window.", "Joga em tela cheia ou em janela."), () => GameSettings.Fullscreen, b => GameSettings.Fullscreen = b));
            video.rows.Add(Choice(T("Resolution", "Resolução"), T("Screen resolution.", "Resolução da tela."), Resolutions, CurrentResolution, SetResolution));
            video.rows.Add(Toggle(T("V-Sync", "Sincronia Vertical"), T("Lock the frame rate to the monitor to avoid tearing.", "Trava a taxa de quadros no monitor para evitar cortes na imagem."), () => GameSettings.VSync, b => GameSettings.VSync = b));
            video.rows.Add(Header(T("GRAPHICS", "GRÁFICOS")));
            video.rows.Add(Choice(T("Quality", "Qualidade"), T("Overall graphics quality.", "Qualidade geral dos gráficos."), () => QualitySettings.names, QualitySettings.GetQualityLevel, i => QualitySettings.SetQualityLevel(i, true)));

            var controls = new Tab { name = T("CONTROLS", "CONTROLES") };
            controls.rows.Add(Header(T("BATTLE CAMERA", "CÂMERA DE BATALHA")));
            controls.rows.Add(Slider(T("Camera Sensitivity", "Sensibilidade da Câmera"), T("How fast the battle camera turns and tilts.", "A velocidade com que a câmera da batalha gira e inclina."), () => GameSettings.CameraSensitivity, f => GameSettings.CameraSensitivity = f));
            controls.rows.Add(Toggle(T("Invert Y Axis", "Inverter Eixo Y"), T("Invert the battle camera tilt (Up / Down).", "Inverte a inclinação da câmera da batalha (Cima / Baixo)."), () => GameSettings.InvertY, b => GameSettings.InvertY = b));


            var lang = new Tab { name = T("LANGUAGE", "IDIOMA") };
            lang.rows.Add(Header(T("LANGUAGE", "IDIOMA")));
            lang.rows.Add(Choice(T("Language", "Idioma"), T("Language of the texts and subtitles.", "Idioma dos textos e legendas."),
                () => new[] { "English", "Português" }, () => (int)LocalizationManager.CurrentLanguage, i => LocalizationManager.SetLanguage((GameLanguage)i)));

            _tabs.AddRange(new[] { gameplay, audio, video, controls, lang });
        }

        static Row Header(LocalizedText l) => new Row { kind = Kind.Header, label = l, desc = new LocalizedText("", "") };
        static Row Slider(LocalizedText l, LocalizedText d, Func<float> g, Action<float> s) => new Row { kind = Kind.Slider, label = l, desc = d, getF = g, setF = s };
        static Row Toggle(LocalizedText l, LocalizedText d, Func<bool> g, Action<bool> s) => new Row { kind = Kind.Toggle, label = l, desc = d, getB = g, setB = s };
        static Row Choice(LocalizedText l, LocalizedText d, Func<string[]> o, Func<int> g, Action<int> s) => new Row { kind = Kind.Choice, label = l, desc = d, options = o, getI = g, setI = s };

        static Resolution[] UniqueResolutions() =>
            Screen.resolutions.GroupBy(r => (r.width, r.height)).Select(g => g.Last()).OrderBy(r => r.width * r.height).ToArray();
        static string[] Resolutions() { var r = UniqueResolutions(); return r.Length == 0 ? new[] { Screen.width + " x " + Screen.height } : r.Select(x => x.width + " x " + x.height).ToArray(); }
        static int CurrentResolution()
        {
            var r = UniqueResolutions();
            for (int i = 0; i < r.Length; i++) if (r[i].width == Screen.width && r[i].height == Screen.height) return i;
            return Mathf.Max(0, r.Length - 1);
        }
        static void SetResolution(int i)
        {
            var r = UniqueResolutions(); if (i < 0 || i >= r.Length) return;
            Screen.SetResolution(r[i].width, r[i].height, Screen.fullScreenMode);
        }

        // ------------------------------------------------------------------ refresh

        void Relabel()
        {
            if (_title == null) return;
            _title.text = T("SETTINGS", "CONFIGURAÇÕES").Current;
            _back.text = T("BACK", "VOLTAR").Current;
            _hintSelect.text = "<b>[E]</b>  " + T("Select", "Selecionar").Current;
            _hintBack.text = "<b>[Q]</b>  " + T("Back", "Voltar").Current;
            foreach (var tab in _tabs)
            {
                tab.text.text = tab.name.Current;
                foreach (var r in tab.rows)
                {
                    if (r.labelText != null) r.labelText.text = r.label.Current;
                    if (r.kind == Kind.Slider) r.valueText.text = Mathf.RoundToInt(r.getF() * 100f) + "%";
                    if (r.kind == Kind.Choice)
                    {
                        var o = r.options(); int i = Mathf.Clamp(r.getI(), 0, Mathf.Max(0, o.Length - 1));
                        r.valueText.text = o.Length > 0 ? "‹   " + o[i] + "   ›" : "-";
                    }
                }
            }
        }

        void ShowTab(int i, bool snap)
        {
            for (int t = 0; t < _tabs.Count; t++) _tabs[t].content.gameObject.SetActive(t == i);
            Refresh(snap);
        }

        void Refresh(bool snap = false)
        {
            float k = snap ? 1f : 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime);
            // selector behind the current category (or BACK)
            Vector2 target = _tab < _tabs.Count ? _tabs[_tab].text.rectTransform.anchoredPosition : _back.rectTransform.anchoredPosition;
            _selector.anchoredPosition = Vector2.Lerp(_selector.anchoredPosition, target, k);
            var selImg = _selector.GetComponent<RawImage>();
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 2.4f);
            selImg.color = new Color(glowColor.r, glowColor.g, glowColor.b, glowColor.a * pulse * (_inPanel ? 0.5f : 1f));
            for (int t = 0; t <= _tabs.Count; t++)
            {
                var txt = t < _tabs.Count ? _tabs[t].text : _back;
                bool on = t == _tab;
                txt.color = on ? selectedColor : textColor;
                float s = Mathf.Lerp(txt.rectTransform.localScale.x, on ? selectedScale : 1f, k);
                txt.rectTransform.localScale = new Vector3(s, s, 1f);
            }

            if (_tab >= _tabs.Count) { _rowHighlight.enabled = false; _desc.text = T("Return to the title screen.", "Volta para a tela inicial.").Current; return; }
            var tab = _tabs[_tab];
            foreach (var r in tab.rows)
            {
                if (r.kind == Kind.Slider)
                {
                    float w = ((RectTransform)r.fill.parent).sizeDelta.x, f = r.getF();
                    r.fill.sizeDelta = new Vector2(w * f, r.fill.sizeDelta.y);
                    r.handle.anchoredPosition = new Vector2(w * f, 0f);
                }
                if (r.kind == Kind.Toggle) r.check.enabled = r.getB();
                if (r.labelText != null && r.kind != Kind.Header && r.kind != Kind.Info)
                    r.labelText.color = _inPanel && tab.rows.IndexOf(r) == _row ? selectedColor : textColor;
            }
            bool showRow = _inPanel && _row >= 0;
            _rowHighlight.enabled = showRow;
            if (showRow)
            {
                var rr = tab.rows[_row];
                Vector2 p = (Vector2)rr.rt.anchoredPosition + tab.content.anchoredPosition;
                _rowHighlight.rectTransform.anchoredPosition = snap ? p : Vector2.Lerp(_rowHighlight.rectTransform.anchoredPosition, p, k);
                _desc.text = rr.desc.Current;
            }
            else _desc.text = T("Choose a category.", "Escolha uma categoria.").Current;
        }

        // ------------------------------------------------------------------ ui helpers

        TMP_Text Text(string name, Transform parent, TMP_FontAsset f, float size, Color color, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            if (f != null) t.font = f;
            t.fontSize = size; t.color = color; t.alignment = align; t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.outlineWidth = 0.1f; t.outlineColor = new Color32(0, 0, 0, 160); TextFit.Auto(t);
            return t;
        }

        static void Place(RectTransform rt, Vector2 pos, Vector2 size) { rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.anchoredPosition = pos; rt.sizeDelta = size; }
        static void Stretch(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; }

        static Image Img(string name, Transform parent, Sprite s, Color c)
        {
            var i = new GameObject(name).AddComponent<Image>();
            i.transform.SetParent(parent, false); i.sprite = s; i.color = c; i.raycastTarget = false;
            return i;
        }

        static RawImage Raw(string name, Transform parent, Texture tex, Color c)
        {
            var i = new GameObject(name).AddComponent<RawImage>();
            i.transform.SetParent(parent, false); i.texture = tex; i.color = c; i.raycastTarget = false;
            return i;
        }

        RawImage Raw(string name, Transform parent, Texture tex, Vector2 _) => Raw(name, parent, tex, Color.white);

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

        Image Diamond(Transform parent, Vector2 pos, float size)
        {
            var d = Img("Diamond", parent, null, gold);
            d.rectTransform.anchoredPosition = pos; d.rectTransform.sizeDelta = new Vector2(size, size);
            d.rectTransform.localRotation = Quaternion.Euler(0, 0, 45f);
            var inner = Img("Inner", d.rectTransform, null, new Color(0.12f, 0.08f, 0.05f, 1f));
            inner.rectTransform.sizeDelta = new Vector2(size * 0.45f, size * 0.45f);
            return d;
        }
    }
}
