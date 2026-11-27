using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The BATTLE MENU: opens when the player clicks (or confirms the cursor on) an EMPTY tile during the player's turn.
///   Retreat    - the battle starts again from the beginning (asks first)
///   Conditions - shows the victory and defeat conditions of the battle
///   Options    - the game's Settings screen (the same as the title screen's)
///   Quick-Save - saves this moment and goes to the title screen, where QUICK-RESUME brings it back (asks first)
///   End Turn   - the player's remaining units of this phase pass; the turn goes to the enemy / ally (asks first)
/// Built in code with the Settings screen's frame, font and glow (Resources/UI/SettingsMenu), so it looks like it.
/// Keys: Up/Down (W/S, stick, D-pad) move, E / Enter / A choose, Q / Esc / B back. The mouse works too.
/// </summary>
public class BattleMenuUI : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    static BattleMenuUI _instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { IsOpen = false; _instance = null; }

    // ------------------------------------------------------------------ texts

    static readonly LocalizedText TitleText = new LocalizedText("BATTLE", "BATALHA");
    static readonly LocalizedText[] Options =
    {
        new LocalizedText("Retreat", "Recuar"),
        new LocalizedText("Conditions", "Condições"),
        new LocalizedText("Options", "Opções"),
        new LocalizedText("Quick-Save", "Salvamento Rápido"),
        new LocalizedText("End Turn", "Encerrar Turno"),
    };
    static readonly LocalizedText[] Descriptions =
    {
        new LocalizedText("Restart this battle from the beginning.", "Recomeça esta batalha do início."),
        new LocalizedText("See how this battle is won or lost.", "Veja como esta batalha é vencida ou perdida."),
        new LocalizedText("Sound, display and game settings.", "Configurações de som, imagem e jogo."),
        new LocalizedText("Save this moment and return to the title screen.", "Salva este momento e volta para a tela inicial."),
        new LocalizedText("Your remaining units wait; the turn passes on.", "Suas unidades restantes aguardam; o turno passa."),
    };
    static readonly LocalizedText AskRetreat = new LocalizedText("Restart the battle from the beginning?", "Recomeçar a batalha do início?");
    static readonly LocalizedText AskQuickSave = new LocalizedText("Save and return to the title screen?", "Salvar e voltar para a tela inicial?");
    static readonly LocalizedText AskEndTurn = new LocalizedText("End your turn?", "Encerrar seu turno?");
    static readonly LocalizedText Yes = new LocalizedText("Yes", "Sim");
    static readonly LocalizedText No = new LocalizedText("No", "Não");
    static readonly LocalizedText VictoryHeader = new LocalizedText("VICTORY", "VITÓRIA");
    static readonly LocalizedText DefeatHeader = new LocalizedText("DEFEAT", "DERROTA");
    static readonly LocalizedText NoConditions = new LocalizedText("(none)", "(nenhuma)");
    static readonly LocalizedText OptionalHeader = new LocalizedText("OPTIONAL", "OPCIONAL");
    static readonly LocalizedText SaveFailed = new LocalizedText("The game could not be saved.", "Não foi possível salvar o jogo.");

    const string TitleScene = "PressStartScene";

    // ------------------------------------------------------------------ open

    /// <summary>Opens the menu (only during the player's turn, with nothing else on screen).</summary>
    public static void Open()
    {
        if (IsOpen || !CanOpen()) return;
        if (_instance == null)
        {
            // the piece of the BattleScene prefab (editable in the editor); built in code only if it is missing
            _instance = FindFirstObjectByType<BattleMenuUI>(FindObjectsInactive.Include);
            if (_instance == null)
            {
                var go = new GameObject("BattleMenuUI", typeof(RectTransform));
                _instance = go.AddComponent<BattleMenuUI>();
                _instance.BuildHierarchy();
                DontDestroyOnLoad(go);
            }
        }
        _instance.Bind();       // once (it remembers)
        _instance.Show();
    }

    public static bool CanOpen()
    {
        var tm = TurnManager.Instance;
        if (tm == null || tm.IsPaused || tm.CurrentUnit == null || !tm.CurrentUnit.IsPlayerControlled) return false;
        if (BattleManager.Instance == null || BattleManager.Instance.State != BattleState.Fighting) return false;
        if (UnitActionController.Instance != null && !UnitActionController.Instance.IsIdle) return false;
        if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive) return false;
        if (TipsUI.IsOpen) return false;
        var dir = FindFirstObjectByType<BattleScenarioDirector>();
        if (dir != null && dir.IsPlaying) return false;
        return true;
    }

    // ------------------------------------------------------------------ state

    enum Mode { Menu, Conditions, Confirm, Options, Busy }
    Mode _mode;
    int _sel;
    int _confirmSel;            // 0 = Yes, 1 = No
    Action _onYes;
    float _inputAt;
    bool _blockedBefore;

    Title.SettingsMenu _settingsPrefab, _settings;
    TMP_FontAsset _font;
    CanvasGroup _group, _menuGroup, _condGroup, _askGroup;
    readonly List<TMP_Text> _rows = new List<TMP_Text>();
    RectTransform _glow;
    readonly List<Image> _plates = new List<Image>();
    readonly List<Vector3> _plateBaseScale = new List<Vector3>();
    [Tooltip("Plate of an option that is NOT selected.")]
    public Sprite plateSprite;
    [Tooltip("Plate of the SELECTED option (glowing).")]
    public Sprite selectedPlateSprite;
    [Tooltip("Scale of the selected option's plate.")]
    public float selectedScale = 1.06f;
    [Tooltip("Colour of the selected option's glowing plate (white = the image as drawn; gold by default).")]
    public Color selectedTint = new Color(1f, 0.78f, 0.38f, 1f);
    bool _bound;
    TMP_Text _title, _desc, _condText, _askText, _yes, _no;
    RectTransform _askGlow;

    static readonly Color TextColor = new Color(0.86f, 0.80f, 0.68f, 1f);
    static readonly Color SelectedColor = new Color(1f, 0.93f, 0.78f, 1f);
    static readonly Color HeaderColor = new Color(0.90f, 0.82f, 0.66f, 1f);
    static readonly Color Gold = new Color(0.80f, 0.60f, 0.33f, 1f);
    static readonly Color GlowColor = new Color(1f, 0.62f, 0.28f, 0.85f);

    // the menu may be saved ACTIVE in the prefab (while being edited): at play it starts hidden and never blocks clicks
    void Awake()
    {
        if (!Application.isPlaying || IsOpen) return;
        if (_instance == null) _instance = this;
        var g = GetComponent<CanvasGroup>();
        if (g != null) { g.alpha = 0f; g.blocksRaycasts = false; g.interactable = false; }
        gameObject.SetActive(false);
    }

    void Show()
    {
        IsOpen = true;
        if (_group != null) { _group.blocksRaycasts = true; _group.interactable = true; }
        _mode = Mode.Menu;
        _sel = 0;
        _inputAt = Time.unscaledTime + 0.15f;     // the click that opened the menu must not choose an option
        if (InputManager.Instance != null) { _blockedBefore = InputManager.Instance.GameplayBlocked; InputManager.Instance.GameplayBlocked = true; }
        gameObject.SetActive(true);
        PlaceLikeSideMenu();
        Relabel();
        // always back to the options list (it was hidden if the menu closed from a question, e.g. End Turn > Yes)
        _menuGroup.gameObject.SetActive(true);
        _menuGroup.alpha = 1f; _condGroup.alpha = 0f; _askGroup.alpha = 0f;
        _condGroup.gameObject.SetActive(false); _askGroup.gameObject.SetActive(false);
        RefreshRows(true);
        StopAllCoroutines();
        StartCoroutine(Fade(_group, 0f, 1f, 0.2f));
        UiSounds.Confirm();
    }

    void Close(bool sound = true)
    {
        if (sound) UiSounds.Cancel();
        StopAllCoroutines();
        StartCoroutine(CloseRoutine());
    }

    IEnumerator CloseRoutine()
    {
        _mode = Mode.Busy;
        yield return Fade(_group, _group.alpha, 0f, 0.15f);
        Hide();
    }

    void Hide()
    {
        IsOpen = false;
        if (_group != null) { _group.blocksRaycasts = false; _group.interactable = false; }
        if (InputManager.Instance != null) InputManager.Instance.GameplayBlocked = _blockedBefore;
        gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ input

    void Update()
    {
        if (!IsOpen || Time.unscaledTime < _inputAt) { if (IsOpen) { GameInput.TakeConfirm(); GameInput.TakeBack(); } return; }
        // the battle moved on under the menu (e.g. a scenario event): close it
        if (_mode == Mode.Menu && (TurnManager.Instance == null || TurnManager.Instance.CurrentUnit == null || !TurnManager.Instance.CurrentUnit.IsPlayerControlled))
        { Close(false); return; }

        switch (_mode)
        {
            case Mode.Menu: MenuInput(); break;
            case Mode.Conditions:
                if (GameInput.TakeConfirm() || GameInput.TakeBack() || MouseClicked()) { UiSounds.Cancel(); StartCoroutine(Swap(_condGroup, _menuGroup, Mode.Menu)); }
                break;
            case Mode.Confirm: ConfirmInput(); break;
        }
    }

    void MenuInput()
    {
        int v = GameInput.MenuVertical;
        if (v != 0) { _sel = (_sel + v + _rows.Count) % _rows.Count; UiSounds.UpDown(); }

        // mouse: hovering a row selects it, a click chooses it
        int hover = RowUnderMouse(_rows);
        if (hover >= 0 && hover != _sel && MouseMoved()) { _sel = hover; UiSounds.UpDown(); }
        bool click = MouseClicked() && hover >= 0;
        if (MouseClicked() && hover < 0 && !OverFrame()) { Close(); return; }

        RefreshRows(false);
        if (GameInput.TakeConfirm() || click) Choose(_sel);
        else if (GameInput.TakeBack()) Close();
    }

    void Choose(int i)
    {
        UiSounds.Confirm();
        switch (i)
        {
            case 0: Ask(AskRetreat, 1, Retreat); break;
            case 1: ShowConditions(); break;
            case 2: OpenOptions(); break;
            case 3: Ask(AskQuickSave, 1, QuickSaveAndLeave); break;
            case 4: Ask(AskEndTurn, 0, EndTurn); break;
        }
    }

    void ConfirmInput()
    {
        int h = GameInput.MenuHorizontal, v = GameInput.MenuVertical;
        if (h != 0 || v != 0) { _confirmSel = 1 - _confirmSel; UiSounds.UpDown(); }
        var opts = new List<TMP_Text> { _yes, _no };
        int hover = RowUnderMouse(opts);
        if (hover >= 0 && hover != _confirmSel && MouseMoved()) { _confirmSel = hover; UiSounds.UpDown(); }
        RefreshAsk(false);
        bool click = MouseClicked() && hover >= 0;
        if (GameInput.TakeConfirm() || click)
        {
            if (_confirmSel == 0) { UiSounds.Confirm(); var a = _onYes; _onYes = null; a?.Invoke(); }
            else { UiSounds.Cancel(); StartCoroutine(Swap(_askGroup, _menuGroup, Mode.Menu)); }
        }
        else if (GameInput.TakeBack()) { UiSounds.Cancel(); StartCoroutine(Swap(_askGroup, _menuGroup, Mode.Menu)); }
    }

    // ------------------------------------------------------------------ actions

    void Ask(LocalizedText question, int defaultChoice, Action onYes)
    {
        _askText.text = question.Current;
        _confirmSel = defaultChoice;
        _onYes = onYes;
        RefreshAsk(true);
        StartCoroutine(Swap(_menuGroup, _askGroup, Mode.Confirm));
    }

    void Retreat()
    {
        _mode = Mode.Busy;
        Hide();
        QuickSave.RestoreBattleStart();
        GameManager.Ensure().RestartBattle();
    }

    void EndTurn()
    {
        _mode = Mode.Busy;
        Hide();
        TurnManager.Instance?.EndPlayerPhase();
    }

    void QuickSaveAndLeave()
    {
        if (!QuickSave.SaveBattle())
        {
            _askText.text = SaveFailed.Current;
            StartCoroutine(Swap(_askGroup, _menuGroup, Mode.Menu, 1.2f));
            return;
        }
        _mode = Mode.Busy;
        Hide();
        GameManager.Instance?.AbandonAdditiveBattle();
        MusicManager.Get().Stop(0.6f);
        LoadingScreen.ShowNow();
        LoadingScreen.Load(TitleScene);
    }

    void ShowConditions()
    {
        var bm = BattleManager.Instance;
        var sb = new System.Text.StringBuilder();
        sb.Append("<color=#" + ColorUtility.ToHtmlStringRGB(Gold) + ">").Append(VictoryHeader.Current).Append("</color>\n");
        AppendConditions(sb, bm != null ? bm.winConditions : null);
        sb.Append("\n<color=#" + ColorUtility.ToHtmlStringRGB(Gold) + ">").Append(DefeatHeader.Current).Append("</color>\n");
        AppendConditions(sb, bm != null ? bm.lossConditions : null);
        if (bm != null && bm.optionalObjectives != null)
        {
            bool header = false;
            foreach (var o in bm.optionalObjectives)
            {
                string t = o.Current;
                if (string.IsNullOrEmpty(t)) continue;
                if (!header) { sb.Append("\n<color=#" + ColorUtility.ToHtmlStringRGB(Gold) + ">").Append(OptionalHeader.Current).Append("</color>\n"); header = true; }
                sb.Append("•  ").Append(t).Append('\n');
            }
        }
        _condText.text = sb.ToString();
        StartCoroutine(Swap(_menuGroup, _condGroup, Mode.Conditions));
    }

    static void AppendConditions(System.Text.StringBuilder sb, List<BattleCondition> list)
    {
        int n = 0;
        if (list != null)
            foreach (var c in list)
                if (c != null) { sb.Append("•  ").Append(c.Describe()).Append('\n'); n++; }
        if (n == 0) sb.Append(NoConditions.Current).Append('\n');
    }

    void OpenOptions()
    {
        if (_settings == null)
        {
            if (_settingsPrefab == null) { Debug.LogWarning("[BattleMenu] Resources/UI/SettingsMenu is missing."); return; }
            _settings = Instantiate(_settingsPrefab);
            _settings.name = "BattleSettingsMenu";
        }
        _mode = Mode.Options;
        StartCoroutine(OptionsRoutine());
    }

    IEnumerator OptionsRoutine()
    {
        yield return Fade(_group, _group.alpha, 0f, 0.15f);
        _settings.Open(() =>
        {
            _inputAt = Time.unscaledTime + 0.2f;
            _mode = Mode.Menu;
            StartCoroutine(Fade(_group, 0f, 1f, 0.2f));
        });
    }

    // ------------------------------------------------------------------ helpers

    IEnumerator Swap(CanvasGroup from, CanvasGroup to, Mode mode, float wait = 0f)
    {
        _mode = Mode.Busy;
        if (wait > 0f) yield return new WaitForSecondsRealtime(wait);
        yield return Fade(from, from.alpha, 0f, 0.12f);
        from.gameObject.SetActive(false);
        to.gameObject.SetActive(true);
        yield return Fade(to, 0f, 1f, 0.15f);
        _inputAt = Time.unscaledTime + 0.05f;
        _mode = mode;
    }

    static IEnumerator Fade(CanvasGroup g, float a, float b, float s)
    {
        for (float t = 0f; t < s; t += Time.unscaledDeltaTime) { g.alpha = Mathf.Lerp(a, b, t / s); yield return null; }
        g.alpha = b;
    }

    void RefreshRows(bool snap)
    {
        float k = snap ? 1f : 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime);
        for (int i = 0; i < _rows.Count; i++)
        {
            bool on = i == _sel;
            _rows[i].color = Color.Lerp(_rows[i].color, on ? SelectedColor : TextColor * new Color(0.85f, 0.85f, 0.85f, 1f), k);
            var plate = _plates[i];
            var want = on ? selectedPlateSprite : plateSprite;
            if (want != null && plate.sprite != want) plate.sprite = want;
            plate.color = on ? selectedTint : Color.white;      // the glow of the selected plate in gold
            // the highlight multiplies the plate's OWN scale (whatever was set in the prefab), never replaces it
            Vector3 baseScale = i < _plateBaseScale.Count ? _plateBaseScale[i] : Vector3.one;
            float cur = baseScale.x != 0f ? plate.rectTransform.localScale.x / baseScale.x : 1f;
            float sc = Mathf.Lerp(cur, on ? selectedScale : 1f, k);
            plate.rectTransform.localScale = baseScale * sc;
        }
        if (_sel >= 0 && _sel < _rows.Count) _desc.text = Descriptions[_sel].Current;
    }

    void RefreshAsk(bool snap)
    {
        float k = snap ? 1f : 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime);
        var target = _confirmSel == 0 ? _yes : _no;
        _askGlow.anchoredPosition = Vector2.Lerp(_askGlow.anchoredPosition, target.rectTransform.anchoredPosition, k);
        _yes.color = _confirmSel == 0 ? SelectedColor : TextColor;
        _no.color = _confirmSel == 1 ? SelectedColor : TextColor;
    }

    Vector2 _lastMouse;
    bool MouseMoved()
    {
        if (Mouse.current == null) return false;
        Vector2 p = Mouse.current.position.ReadValue();
        bool moved = (p - _lastMouse).sqrMagnitude > 1f;
        _lastMouse = p;
        return moved;
    }

    static bool MouseClicked() => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;

    static int RowUnderMouse(List<TMP_Text> rows)
    {
        if (Mouse.current == null) return -1;
        Vector2 p = Mouse.current.position.ReadValue();
        for (int i = 0; i < rows.Count; i++)
            if (rows[i] != null && RectTransformUtility.RectangleContainsScreenPoint(rows[i].rectTransform, p, null)) return i;
        return -1;
    }

    RectTransform _frame;
    bool OverFrame()
    {
        if (Mouse.current == null || _frame == null) return false;
        return RectTransformUtility.RectangleContainsScreenPoint(_frame, Mouse.current.position.ReadValue(), null);
    }

    void Relabel()
    {
        _title.text = TitleText.Current;
        for (int i = 0; i < _rows.Count; i++) _rows[i].text = Options[i].Current;
        _yes.text = Yes.Current; _no.text = No.Current;
    }

    // the frame's centre goes where the side action menu's panel is (default: left side of the screen)
    void PlaceLikeSideMenu()
    {
        var side = ActionMenuUI.Instance != null ? ActionMenuUI.Instance.SideMenuRect : null;
        if (side == null || _frame == null) return;
        var sideCanvas = side.GetComponentInParent<Canvas>(true);
        Camera cam = sideCanvas != null && sideCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? sideCanvas.worldCamera : null;
        var corners = new Vector3[4];
        side.GetWorldCorners(corners);
        Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
        Vector2 b = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
        Vector2 center = (a + b) * 0.5f;
        var parent = (RectTransform)_frame.parent;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, center, null, out Vector2 local))
        {
            // keep the whole panel (with its brush shadow edges) inside the screen
            Vector2 half = parent.rect.size * 0.5f;
            float hx = _frame.sizeDelta.x * 0.5f + 30f, hy = _frame.sizeDelta.y * 0.5f + 40f;
            local.x = Mathf.Clamp(local.x, -half.x + hx, half.x - hx);
            local.y = Mathf.Clamp(local.y, -half.y + hy, half.y - hy);
            _frame.anchorMin = _frame.anchorMax = new Vector2(0.5f, 0.5f);
            _frame.anchoredPosition = local;
        }
    }

    // ------------------------------------------------------------------ build

    const string Art = "UI/BatlleOptionsMenu/";

    /// <summary>Finds the parts of the menu by name (the prefab in BattleScene, or the code-built fallback).</summary>
    public void Bind()
    {
        if (_bound) return;
        _bound = true;
        // the battle's own Settings look (Resources/UI/BattleSettingsMenu: the BatlleOptionsMenu frames), else the title's
        var prefab = Resources.Load<GameObject>("UI/BattleSettingsMenu");
        if (prefab == null) prefab = Resources.Load<GameObject>("UI/SettingsMenu");
        _settingsPrefab = prefab != null ? prefab.GetComponent<Title.SettingsMenu>() : null;

        _group = GetComponent<CanvasGroup>();
        _menuGroup = Find<CanvasGroup>("Menu");
        _frame = Find<RectTransform>("Menu/Panel");
        _title = Find<TMP_Text>("Menu/Panel/Title");
        _glow = Find<RectTransform>("Menu/Panel/Glow", false);
        _plates.Clear(); _rows.Clear(); _plateBaseScale.Clear();
        for (int i = 0; ; i++)
        {
            var plate = Find<Image>("Menu/Panel/Plate_" + i, false);
            if (plate == null) break;
            _plates.Add(plate);
            _plateBaseScale.Add(plate.rectTransform.localScale);
            _rows.Add(plate.GetComponentInChildren<TMP_Text>(true));
        }
        _desc = Find<TMP_Text>("Menu/Description");
        _condGroup = Find<CanvasGroup>("Conditions");
        _condText = Find<TMP_Text>("Conditions/Frame/Text");
        _askGroup = Find<CanvasGroup>("Confirm");
        _askText = Find<TMP_Text>("Confirm/Frame/Question");
        _askGlow = Find<RectTransform>("Confirm/Frame/Glow");
        _yes = Find<TMP_Text>("Confirm/Frame/Yes");
        _no = Find<TMP_Text>("Confirm/Frame/No");
        if (plateSprite == null && _plates.Count > 0) plateSprite = _plates[0].sprite;
        FitOptions();
        LocalizationManager.OnLanguageChanged += OnLanguage;
        if (_rows.Count != Options.Length) Debug.LogWarning("[BattleMenu] The prefab has " + _rows.Count + " option plates (Plate_0..), the menu has " + Options.Length + " options.");
    }

    [Tooltip("Gap between option plates as a fraction of a plate's height, when the prefab has only one plate to measure.")]
    public float plateGap = 0.18f;

    /// <summary>
    /// Fits the option plates INSIDE the frame's body (the 'OptionsArea' child of Menu/Panel; without it, the body
    /// of Menu_frame), keeping the size and the spacing set in the prefab and shrinking them all evenly only when they
    /// do not fit. A plate's scale is turned into its real width / height so its text is never stretched, and every
    /// option text shrinks to fit its plate.
    /// </summary>
    void FitOptions()
    {
        if (_plates.Count == 0 || _frame == null) return;
        int n = _plates.Count;

        // the size of a plate as set in the prefab (scale baked into width / height)
        var r0 = _plates[0].rectTransform;
        float w = Mathf.Abs(r0.sizeDelta.x * r0.localScale.x), h = Mathf.Abs(r0.sizeDelta.y * r0.localScale.y);
        // the spacing set in the prefab: distance between the first and the last plate
        float gap = h * plateGap;
        if (n > 1)
        {
            float span = Mathf.Abs(_plates[0].rectTransform.anchoredPosition.y - _plates[n - 1].rectTransform.anchoredPosition.y) / (n - 1);
            if (span > h) gap = span - h;
        }

        // the area to fill
        Rect area;
        var areaRt = _frame.Find("OptionsArea") as RectTransform;
        if (areaRt != null)
        {
            Vector2 c = areaRt.anchoredPosition; Vector2 sz = areaRt.rect.size;
            area = new Rect(c.x - sz.x * 0.5f, c.y - sz.y * 0.5f, sz.x, sz.y);
        }
        else
        {
            float k = _frame.rect.height / 1536f;                       // Menu_frame.png body: x 250..785, y 410..1120
            area = Rect.MinMaxRect((250f - 512f) * k, (768f - 1120f) * k, (785f - 512f) * k, (768f - 410f) * k);
        }

        float total = n * h + (n - 1) * gap;
        float fit = Mathf.Min(1f, area.height / Mathf.Max(1f, total), area.width / Mathf.Max(1f, w * selectedScale));
        w *= fit; h *= fit; gap *= fit; total *= fit;

        float y = area.center.y + total * 0.5f - h * 0.5f;
        _plateBaseScale.Clear();
        for (int i = 0; i < n; i++)
        {
            var r = _plates[i].rectTransform;
            // the plate drawing fills the whole button (sliced keeps its gold corners; preserve-aspect would draw it
            // narrower than the button and the text would spill out of it)
            var img = _plates[i];
            img.preserveAspect = false;
            if (img.sprite != null && img.sprite.border.sqrMagnitude > 0f) img.type = Image.Type.Sliced;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.localScale = Vector3.one;
            r.sizeDelta = new Vector2(w, h);
            r.anchoredPosition = new Vector2(area.center.x, y);
            y -= h + gap;
            _plateBaseScale.Add(Vector3.one);

            var t = i < _rows.Count ? _rows[i] : null;
            if (t == null) continue;
            var tr = t.rectTransform;
            tr.localScale = Vector3.one;
            tr.anchorMin = new Vector2(0.08f, 0.1f); tr.anchorMax = new Vector2(0.92f, 0.9f);
            tr.offsetMin = tr.offsetMax = Vector2.zero;
            float max = t.enableAutoSizing ? t.fontSizeMax : t.fontSize;
            t.enableAutoSizing = true; t.fontSizeMax = max; t.fontSizeMin = Mathf.Max(8f, Mathf.Round(max * 0.35f));
            t.textWrappingMode = TextWrappingModes.NoWrap;
        }
    }

    T Find<T>(string path, bool warn = true) where T : Component
    {
        var t = transform.Find(path);
        var c = t != null ? t.GetComponent<T>() : null;
        if (c == null && warn) Debug.LogWarning("[BattleMenu] Missing '" + path + "' (" + typeof(T).Name + ") in " + name, this);
        return c;
    }

    /// <summary>Builds the whole menu under this object (used once to make the prefab; also the fallback at runtime).
    /// Everything is an asset (sprites in Resources/UI/BatlleOptionsMenu), so the result can be saved as a prefab.</summary>
    public void BuildHierarchy()
    {
        var prefab = Resources.Load<GameObject>("UI/SettingsMenu");
        var settings = prefab != null ? prefab.GetComponent<Title.SettingsMenu>() : null;
        // the battle's option frame (Option_Frame: its dark panel is 84% x 63% of the image, 4.6% below its centre)
        Texture2D rightFrame = Resources.Load<Texture2D>(Art + "Option_Frame");
        if (rightFrame == null && settings != null) rightFrame = settings.rightFrame;
        _font = settings != null ? settings.font : null;
        plateSprite = Resources.Load<Sprite>(Art + "Button");
        selectedPlateSprite = Resources.Load<Sprite>(Art + "Button_Glow");

        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 30000;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 1f;
        gameObject.AddComponent<GraphicRaycaster>();
        var group = gameObject.AddComponent<CanvasGroup>();
        var root = (RectTransform)transform;
        Stretch(root);

        var dim = NewImage("Dim", root, new Color(0f, 0f, 0f, 0.35f));
        Stretch(dim.rectTransform);
        dim.raycastTarget = true;

        // ---- the menu: the Menu_frame art (red cloth, gems), a title in its top box, one plate per option in its body
        var menu = NewGroup("Menu", root);
        var panel = NewRect("Panel", (RectTransform)menu.transform);
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
        const float fh = 700f, k = fh / 1536f;                         // Menu_frame.png is 1024 x 1536
        panel.sizeDelta = new Vector2(1024f * k, fh);
        panel.anchoredPosition = new Vector2(560f, 0f);

        var frame = NewImage("Frame", panel, Color.white);
        frame.sprite = Resources.Load<Sprite>(Art + "Menu_frame");
        frame.preserveAspect = true;
        Stretch(frame.rectTransform);

        // title box of the frame: x 240..795, y 245..350 (image pixels, top-left origin)
        var title = NewText("Title", panel, 38, HeaderColor, TextAlignmentOptions.Center);
        PlacePx(title.rectTransform, new Rect(250, 245, 525, 105), k);
        title.characterSpacing = 14f;

        // the body area the option plates are fitted into (FitOptions): editable in the prefab
        var optionsArea = NewRect("OptionsArea", panel);
        PlacePx(optionsArea, new Rect(250, 410, 535, 710), k);

        // option plates in the body box (x 240..795, y 400..1130)

        for (int i = 0; i < Options.Length; i++)
        {
            var plate = NewImage("Plate_" + i, panel, Color.white);
            plate.sprite = plateSprite; plate.type = Image.Type.Sliced; plate.pixelsPerUnitMultiplier = 1.6f;
            PlacePx(plate.rectTransform, new Rect(262, 450 + i * 140, 500, 118), k);
            var t = NewText("Option_" + i, plate.rectTransform, 28, TextColor, TextAlignmentOptions.Center);
            Fill(t.rectTransform, 0.08f, 0.08f, 0.92f, 0.92f);
        }

        var desc = NewText("Description", root, 26, TextColor, TextAlignmentOptions.Center);
        desc.rectTransform.SetParent(menu.transform, false);
        var drt = desc.rectTransform;
        drt.anchorMin = drt.anchorMax = new Vector2(0.5f, 0f);
        drt.sizeDelta = new Vector2(1400f, 50f); drt.anchoredPosition = new Vector2(0f, 70f);
        desc.fontStyle = FontStyles.Italic;

        // ---- conditions: the Settings screen's right frame
        var cond = NewGroup("Conditions", root);
        var cf = NewRaw("Frame", (RectTransform)cond.transform, rightFrame, Color.white).rectTransform;
        float ch = 620f, cw = ch * (rightFrame != null ? rightFrame.width / (float)rightFrame.height : 1f);
        cf.sizeDelta = new Vector2(cw, ch);
        var condText = NewText("Text", cf, 30, TextColor, TextAlignmentOptions.TopLeft);
        Place(condText.rectTransform, new Vector2(0f, -0.046f * ch), new Vector2(cw * 0.84f * 0.86f, ch * 0.63f * 0.86f));
        condText.textWrappingMode = TextWrappingModes.Normal;
        condText.lineSpacing = 8f;

        // ---- confirm prompt
        var ask = NewGroup("Confirm", root);
        var af = NewRaw("Frame", (RectTransform)ask.transform, rightFrame, Color.white).rectTransform;
        float ah = 440f, aw = ah * (rightFrame != null ? rightFrame.width / (float)rightFrame.height : 1f);
        af.sizeDelta = new Vector2(aw, ah);
        float acy = -0.046f * ah, pw = aw * 0.84f, ph = ah * 0.63f;          // the frame's dark panel
        var q = NewText("Question", af, 32, HeaderColor, TextAlignmentOptions.Center);
        Place(q.rectTransform, new Vector2(0f, acy + ph * 0.2f), new Vector2(pw * 0.88f, ph * 0.42f));
        q.textWrappingMode = TextWrappingModes.Normal;
        var askGlow = NewImage("Glow", af, GlowColor); askGlow.sprite = Resources.Load<Sprite>(Art + "Glow");
        askGlow.rectTransform.sizeDelta = new Vector2(pw * 0.44f, 60f);
        var yes = NewText("Yes", af, 32, TextColor, TextAlignmentOptions.Center);
        Place(yes.rectTransform, new Vector2(-pw * 0.24f, acy - ph * 0.25f), new Vector2(pw * 0.4f, 56f));
        var no = NewText("No", af, 32, TextColor, TextAlignmentOptions.Center);
        Place(no.rectTransform, new Vector2(pw * 0.24f, acy - ph * 0.25f), new Vector2(pw * 0.4f, 56f));
        cond.gameObject.SetActive(false); ask.gameObject.SetActive(false);

        group.alpha = 0f;
        gameObject.SetActive(false);
    }

    // a rect given in Menu_frame.png pixels (top-left origin) -> inside the Panel (centre origin)
    static void PlacePx(RectTransform r, Rect px, float k)
    {
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.sizeDelta = new Vector2(px.width, px.height) * k;
        r.anchoredPosition = new Vector2(px.center.x - 512f, 768f - px.center.y) * k;
    }

    void OnDestroy() { LocalizationManager.OnLanguageChanged -= OnLanguage; if (_instance == this) { _instance = null; IsOpen = false; } }
    void OnLanguage(GameLanguage _) { if (_title != null) Relabel(); }

    CanvasGroup NewGroup(string name, RectTransform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Stretch((RectTransform)go.transform);
        return go.AddComponent<CanvasGroup>();
    }

    static RectTransform NewRect(string name, RectTransform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static void Fill(RectTransform r, float x0, float y0, float x1, float y1)
    {
        r.anchorMin = new Vector2(x0, y0); r.anchorMax = new Vector2(x1, y1); r.offsetMin = r.offsetMax = Vector2.zero;
    }

    static Image NewImage(string name, RectTransform parent, Color c)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>(); img.color = c; img.raycastTarget = false;
        return img;
    }

    static RawImage NewRaw(string name, RectTransform parent, Texture tex, Color c)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<RawImage>(); img.texture = tex; img.color = c; img.raycastTarget = false;
        return img;
    }

    TMP_Text NewText(string name, RectTransform parent, float size, Color c, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        if (_font != null) t.font = _font;
        t.fontSize = size; t.color = c; t.alignment = align; t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.outlineWidth = 0.12f; t.outlineColor = new Color32(0, 0, 0, 180); TextFit.Auto(t);
        return t;
    }

    static void Stretch(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; }
    static void Place(RectTransform rt, Vector2 pos, Vector2 size) { rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.sizeDelta = size; rt.anchoredPosition = pos; }

}
