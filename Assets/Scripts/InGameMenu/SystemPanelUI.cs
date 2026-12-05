using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InGameMenu.UI
{
    /// <summary>
    /// The in-game menu's SYSTEM tab, in the menu's own frames: the categories on the left (Gameplay, Audio, Video,
    /// Controls, Language - the same options as the title screen's Settings, from SettingsOptions - then Main Menu and
    /// Quit Game), the chosen category's options in the middle (sliders, check boxes, choices), the selected thing's
    /// description on the right. Every change is saved at once (GameSettings).
    /// Keys: W/S choose, E / D enter the options, A/D change a value, E ticks a box, Q back. The mouse works too.
    /// The look is the prefab Resources/UI/Menu/SystemPanel (Tools > SRPG > UI > Build System Panel) placed in the
    /// menu; parts are found by name (see Bind).
    /// </summary>
    public class SystemPanelUI : MonoBehaviour
    {
        public Sprite rowActive, rowIdle, checkOn, checkOff;
        public Color textOn = new Color(0.96f, 0.89f, 0.72f, 1f);
        public Color textOff = new Color(0.70f, 0.66f, 0.58f, 1f);
        public Color headerColor = new Color(0.80f, 0.60f, 0.33f, 1f);
        public Color valueColor = new Color(0.93f, 0.78f, 0.47f, 1f);
        public Color quitColor = new Color(0.88f, 0.50f, 0.40f, 1f);

        static readonly LocalizedText TSystem = new LocalizedText("SYSTEM", "SISTEMA");
        static readonly LocalizedText TOptions = new LocalizedText("OPTIONS", "OPÇÕES");
        static readonly LocalizedText TAbout = new LocalizedText("DETAILS", "DETALHES");
        static readonly LocalizedText TMainMenu = new LocalizedText("MAIN MENU", "MENU PRINCIPAL");
        static readonly LocalizedText TQuit = new LocalizedText("QUIT GAME", "SAIR DO JOGO");
        static readonly LocalizedText TMainMenuDesc = new LocalizedText("Return to the title screen. Progress since your last save is lost.", "Volta para a tela inicial. O progresso desde o último salvamento é perdido.");
        static readonly LocalizedText TQuitDesc = new LocalizedText("Close the game and return to the desktop. Progress since your last save is lost.", "Fecha o jogo e volta para a área de trabalho. O progresso desde o último salvamento é perdido.");
        static readonly LocalizedText TAskMainMenu = new LocalizedText("Return to the main menu?\nProgress since your last save will be lost.", "Voltar ao menu principal?\nO progresso desde o último salvamento será perdido.");
        static readonly LocalizedText TAskQuit = new LocalizedText("Quit to the desktop?\nProgress since your last save will be lost.", "Sair para a área de trabalho?\nO progresso desde o último salvamento será perdido.");
        static readonly LocalizedText TCategoryDesc = new LocalizedText("Choose an option with {UP_DOWN}, then {CONFIRM} to change it.", "Escolha uma opção com {UP_DOWN} e aperte {CONFIRM} para alterá-la.");
        static readonly LocalizedText THint = new LocalizedText("[W/S] Choose   [A/D] Change   [E] Select   [Q] Back", "[W/S] Escolher   [A/D] Alterar   [E] Selecionar   [Q] Voltar");
        static readonly LocalizedText THintPad = new LocalizedText("[D-Pad] Choose / Change   [A] Select   [B] Back", "[D-Pad] Escolher / Alterar   [A] Selecionar   [B] Voltar");
        static readonly LocalizedText TOn = new LocalizedText("On", "Sim");
        static readonly LocalizedText TOff = new LocalizedText("Off", "Não");
        const string TitleScene = "PressStartScene";

        List<SettingsOptions.Category> _cats;
        readonly List<GameObject> _catRows = new List<GameObject>();
        readonly List<GameObject> _optRows = new List<GameObject>();
        readonly List<SettingsOptions.Option> _opts = new List<SettingsOptions.Option>();
        RectTransform _catList, _optList; ScrollRect _optScroll;
        GameObject _catTpl, _optTpl, _headTpl;
        TMP_Text _leftTitle, _midTitle, _rightTitle, _desc, _hint;
        int _cat, _opt = -1;
        bool _inOptions, _bound;

        int Count => (_cats != null ? _cats.Count : 0) + 2;          // + Main Menu, Quit Game
        bool IsMainMenu(int i) => _cats != null && i == _cats.Count;
        bool IsQuit(int i) => _cats != null && i == _cats.Count + 1;

        T Part<T>(string path) where T : Component { Transform t = transform.Find(path); return t != null ? t.GetComponent<T>() : null; }

        void Bind()
        {
            if (_bound) return;
            _bound = true;
            TextFit.All(gameObject);
            _leftTitle = Part<TMP_Text>("Left/Title"); _midTitle = Part<TMP_Text>("Middle/Title"); _rightTitle = Part<TMP_Text>("Right/Title");
            _desc = Part<TMP_Text>("Right/Description"); _hint = Part<TMP_Text>("Right/Hint");
            _catList = Part<RectTransform>("Left/Categories");
            _optScroll = Part<ScrollRect>("Middle/Options");
            _optList = Part<RectTransform>("Middle/Options/Viewport/Content");
            _catTpl = _catList != null ? _catList.Find("CategoryTemplate")?.gameObject : null;
            _optTpl = _optList != null ? _optList.Find("OptionTemplate")?.gameObject : null;
            _headTpl = _optList != null ? _optList.Find("HeaderTemplate")?.gameObject : null;
            foreach (var t in new[] { _catTpl, _optTpl, _headTpl }) if (t != null) t.SetActive(false);
            LocalizationManager.OnLanguageChanged += OnLanguage;
        }

        void OnDestroy() { LocalizationManager.OnLanguageChanged -= OnLanguage; }
        void OnLanguage(GameLanguage l) { if (isActiveAndEnabled) { Titles(); BuildCategories(); BuildOptions(); Paint(); } }

        void Titles()
        {
            if (_leftTitle != null) _leftTitle.text = TSystem.Current;
            if (_rightTitle != null) _rightTitle.text = TAbout.Current;
            InputGlyphs.Bind(_hint, () => InputGlyphs.Pick(THint, THintPad));   // keyboard or controller, live
        }

        void OnEnable() { Show(); }

        /// <summary>The tab opens on the category list.</summary>
        public void Show()
        {
            Bind();
            _cats = SettingsOptions.All();
            _inOptions = false; _opt = -1;
            _cat = Mathf.Clamp(_cat, 0, Count - 1);
            if (IsMainMenu(_cat) || IsQuit(_cat)) _cat = 0;
            Titles();
            BuildCategories();
            BuildOptions();
            Paint();
        }

        // ------------------------------------------------------------------ building

        void BuildCategories()
        {
            foreach (var r in _catRows) if (r != null) Destroy(r);
            _catRows.Clear();
            if (_catTpl == null) return;
            for (int i = 0; i < Count; i++)
            {
                GameObject row = Instantiate(_catTpl, _catList);
                row.name = "Category " + i; row.SetActive(true);
                string label = IsMainMenu(i) ? TMainMenu.Current : IsQuit(i) ? TQuit.Current : _cats[i].name.Current;
                Set(row, "Label", label);
                var gap = row.transform.Find("Gap"); if (gap != null) gap.gameObject.SetActive(IsMainMenu(i));   // a space before the quit choices
                int k = i;
                var b = row.GetComponent<Button>();
                if (b != null) b.onClick.AddListener(() => { if (_cat == k && !_inOptions) Choose(); else { _cat = k; _inOptions = false; _opt = -1; UiSounds.UpDown(); BuildOptions(); Paint(); } });
                _catRows.Add(row);
            }
        }

        void BuildOptions()
        {
            foreach (var r in _optRows) if (r != null) Destroy(r);
            _optRows.Clear(); _opts.Clear();
            bool settings = _cats != null && _cat < _cats.Count;
            if (_midTitle != null) _midTitle.text = settings ? _cats[_cat].name.Current : TOptions.Current;
            if (!settings || _optTpl == null) return;
            foreach (SettingsOptions.Option o in _cats[_cat].options)
            {
                bool head = o.kind == SettingsOptions.Kind.Header;
                GameObject tpl = head && _headTpl != null ? _headTpl : _optTpl;
                GameObject row = Instantiate(tpl, _optList);
                row.SetActive(true);
                row.name = (head ? "Header " : "Option ") + o.label.en;
                Set(row, "Label", o.label.Current);
                if (!head)
                {
                    int k = _opts.Count;
                    var b = row.GetComponent<Button>();
                    if (b != null) b.onClick.AddListener(() => { _inOptions = true; if (_opt == k) Activate(0); else { _opt = k; UiSounds.UpDown(); } Paint(); });
                    var less = row.transform.Find("Value/Less")?.GetComponent<Button>(); if (less != null) less.onClick.AddListener(() => { _inOptions = true; _opt = k; Activate(-1); Paint(); });
                    var more = row.transform.Find("Value/More")?.GetComponent<Button>(); if (more != null) more.onClick.AddListener(() => { _inOptions = true; _opt = k; Activate(1); Paint(); });
                }
                _optRows.Add(row);
                _opts.Add(o);
            }
            if (_optScroll != null) _optScroll.verticalNormalizedPosition = 1f;
        }

        static void Set(GameObject row, string child, string text) { var t = row.transform.Find(child)?.GetComponent<TMP_Text>(); if (t != null) t.text = text; }

        // ------------------------------------------------------------------ painting

        void Paint()
        {
            for (int i = 0; i < _catRows.Count; i++)
            {
                bool on = i == _cat;
                var img = _catRows[i].GetComponent<Image>(); if (img != null && rowActive != null) img.sprite = on ? rowActive : rowIdle;
                var l = _catRows[i].transform.Find("Label")?.GetComponent<TMP_Text>();
                if (l != null) l.color = (IsMainMenu(i) || IsQuit(i)) ? (on ? textOn : quitColor) : on ? textOn : textOff;
                Glow(_catRows[i].transform, on && !_inOptions);
            }
            for (int i = 0; i < _optRows.Count; i++)
            {
                SettingsOptions.Option o = _opts[i];
                GameObject row = _optRows[i];
                if (o.kind == SettingsOptions.Kind.Header) { var h = row.transform.Find("Label")?.GetComponent<TMP_Text>(); if (h != null) h.color = headerColor; continue; }
                bool on = _inOptions && i == _opt;
                var l = row.transform.Find("Label")?.GetComponent<TMP_Text>(); if (l != null) l.color = on ? textOn : textOff;
                var bg = row.GetComponent<Image>(); if (bg != null) bg.color = on ? new Color(1f, 1f, 1f, 0.10f) : new Color(1f, 1f, 1f, 0.0f);
                Glow(row.transform, on);
                PaintValue(row, o);
            }
            if (_desc != null) _desc.text = Description();
            KeepVisible();
        }

        void PaintValue(GameObject row, SettingsOptions.Option o)
        {
            Transform bar = row.transform.Find("Value/Bar"), check = row.transform.Find("Value/Check"), choice = row.transform.Find("Value/Choice");
            Transform less = row.transform.Find("Value/Less"), more = row.transform.Find("Value/More");
            if (bar != null) bar.gameObject.SetActive(o.kind == SettingsOptions.Kind.Slider);
            if (check != null) check.gameObject.SetActive(o.kind == SettingsOptions.Kind.Toggle);
            if (choice != null) choice.gameObject.SetActive(o.kind != SettingsOptions.Kind.Toggle);
            if (less != null) less.gameObject.SetActive(o.kind != SettingsOptions.Kind.Toggle);
            if (more != null) more.gameObject.SetActive(o.kind != SettingsOptions.Kind.Toggle);
            var ct = choice != null ? choice.GetComponent<TMP_Text>() : null;
            if (ct != null)
            {
                // a slider's % sits beside its bar; a choice's value fills the room between the arrows
                var cr = ct.rectTransform;
                cr.anchorMin = new Vector2(o.kind == SettingsOptions.Kind.Slider ? 0.64f : 0.14f, 0f);
                cr.anchorMax = new Vector2(0.86f, 1f);
                cr.offsetMin = cr.offsetMax = Vector2.zero;
            }
            switch (o.kind)
            {
                case SettingsOptions.Kind.Slider:
                {
                    float v = Mathf.Clamp01(o.getF());
                    var fill = row.transform.Find("Value/Bar/Fill") as RectTransform;
                    if (fill != null) { fill.anchorMax = new Vector2(v, 1f); }
                    if (ct != null) { ct.text = Mathf.RoundToInt(v * 100f) + "%"; ct.color = valueColor; }
                    break;
                }
                case SettingsOptions.Kind.Toggle:
                {
                    bool b = o.getB();
                    var img = check != null ? check.GetComponent<Image>() : null;
                    if (img != null && checkOn != null) img.sprite = b ? checkOn : checkOff;
                    var tl = row.transform.Find("Value/Check/State")?.GetComponent<TMP_Text>(); if (tl != null) { tl.text = b ? TOn.Current : TOff.Current; tl.color = b ? valueColor : textOff; }
                    break;
                }
                case SettingsOptions.Kind.Choice:
                {
                    string[] names = o.options != null ? o.options() : new string[0];
                    int i = o.getI();
                    if (ct != null) { ct.text = names.Length > 0 ? names[Mathf.Clamp(i, 0, names.Length - 1)] : "-"; ct.color = valueColor; }
                    break;
                }
            }
        }

        static void Glow(Transform row, bool on) { var g = row.Find("Glow"); if (g != null && g.gameObject.activeSelf != on) g.gameObject.SetActive(on); }

        string Description()
        {
            if (_inOptions && _opt >= 0 && _opt < _opts.Count) return _opts[_opt].desc.Current;
            if (IsMainMenu(_cat)) return TMainMenuDesc.Current;
            if (IsQuit(_cat)) return TQuitDesc.Current;
            return InputGlyphs.Resolve(TCategoryDesc.Current);
        }

        void KeepVisible()
        {
            if (_optScroll == null || !_inOptions || _opt < 0 || _opt >= _optRows.Count) return;
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_optScroll.content);
            RectTransform content = _optScroll.content, view = _optScroll.viewport, row = (RectTransform)_optRows[_opt].transform;
            float overflow = content.rect.height - view.rect.height;
            if (overflow <= 0f) { content.anchoredPosition = new Vector2(content.anchoredPosition.x, 0f); return; }
            float top = -row.anchoredPosition.y - row.rect.height * (1f - row.pivot.y), bottom = top + row.rect.height;
            float y = content.anchoredPosition.y;
            if (top < y) y = top; else if (bottom > y + view.rect.height) y = bottom - view.rect.height;
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, Mathf.Clamp(y, 0f, overflow));
        }

        // ------------------------------------------------------------------ input (called by the menu)

        /// <summary>One frame of input while the tab is shown (d = W/S/A/D step, confirm = E).</summary>
        public void Tick(Vector2Int d, bool confirm)
        {
            if (ConfirmPopupUI.IsOpen) return;
            if (!_inOptions)
            {
                if (d.y != 0)
                {
                    int to = Mathf.Clamp(_cat - d.y, 0, Count - 1);
                    if (to != _cat) { _cat = to; UiSounds.UpDown(); BuildOptions(); Paint(); }
                }
                if (confirm || d.x > 0) Choose();
                return;
            }
            if (d.y != 0) MoveOption(-d.y);
            if (d.x != 0) { Activate(d.x); Paint(); }
            if (confirm) { Activate(0); Paint(); }
        }

        /// <summary>Q / Esc: from the options back to the categories (true), from the categories it is the menu's (false).</summary>
        public bool Back()
        {
            if (ConfirmPopupUI.IsOpen) return true;
            if (!_inOptions) return false;
            _inOptions = false; _opt = -1;
            UiSounds.Cancel();
            Paint();
            return true;
        }

        void Choose()
        {
            if (IsMainMenu(_cat))
            {
                UiSounds.Confirm();
                ConfirmPopupUI.Ask(TAskMainMenu.Current, yes => { if (yes) ToMainMenu(); });
                return;
            }
            if (IsQuit(_cat))
            {
                UiSounds.Confirm();
                ConfirmPopupUI.Ask(TAskQuit.Current, yes => { if (yes) QuitGame(); });
                return;
            }
            if (_opts.Count == 0) return;
            _inOptions = true;
            _opt = -1; MoveOption(1);
            UiSounds.Confirm();
        }

        void MoveOption(int dir)
        {
            if (_opts.Count == 0) return;
            int i = _opt;
            for (int k = 0; k < _opts.Count; k++)
            {
                i = Mathf.Clamp(i + dir, 0, _opts.Count - 1);
                if (_opts[i].kind != SettingsOptions.Kind.Header) break;
            }
            if (_opts[i].kind == SettingsOptions.Kind.Header) return;
            if (i != _opt) { _opt = i; UiSounds.UpDown(); }
            Paint();
        }

        // dir: -1 / +1 = A / D, 0 = E
        void Activate(int dir)
        {
            if (_opt < 0 || _opt >= _opts.Count) return;
            SettingsOptions.Option o = _opts[_opt];
            switch (o.kind)
            {
                case SettingsOptions.Kind.Slider:
                    if (dir == 0) return;
                    o.setF(Mathf.Clamp01(Mathf.Round((o.getF() + dir * 0.05f) * 20f) / 20f));
                    UiSounds.UpDown();
                    break;
                case SettingsOptions.Kind.Toggle:
                    o.setB(!o.getB());
                    UiSounds.Confirm();
                    break;
                case SettingsOptions.Kind.Choice:
                {
                    string[] names = o.options != null ? o.options() : new string[0];
                    if (names.Length == 0) return;
                    int step = dir == 0 ? 1 : dir;
                    o.setI(((o.getI() + step) % names.Length + names.Length) % names.Length);
                    UiSounds.UpDown();
                    break;
                }
            }
        }

        // ------------------------------------------------------------------ leaving the game

        void ToMainMenu()
        {
            var menu = FindAnyObjectByType<InGameMenuController>();
            if (menu != null) menu.Close();
            GameManager.Instance?.AbandonAdditiveBattle();
            if (MusicManager.Get() != null) MusicManager.Get().Stop(0.6f);
            LoadingScreen.ShowNow();
            LoadingScreen.Load(TitleScene);
        }

        static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
