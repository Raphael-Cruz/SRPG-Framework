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
    static readonly LocalizedText SaveFailed = new LocalizedText("The game could not be saved.", "Não foi possível salvar o jogo.");

    const string TitleScene = "PressStartScene";

    // ------------------------------------------------------------------ open

    /// <summary>Opens the menu (only during the player's turn, with nothing else on screen).</summary>
    public static void Open()
    {
        if (IsOpen || !CanOpen()) return;
        if (_instance == null)
        {
            var go = new GameObject("BattleMenuUI");
            _instance = go.AddComponent<BattleMenuUI>();
            _instance.Build();
        }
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
    TMP_Text _title, _desc, _condText, _askText, _yes, _no;
    RectTransform _askGlow;

    static readonly Color TextColor = new Color(0.86f, 0.80f, 0.68f, 1f);
    static readonly Color SelectedColor = new Color(1f, 0.93f, 0.78f, 1f);
    static readonly Color HeaderColor = new Color(0.90f, 0.82f, 0.66f, 1f);
    static readonly Color Gold = new Color(0.80f, 0.60f, 0.33f, 1f);
    static readonly Color GlowColor = new Color(1f, 0.62f, 0.28f, 0.85f);

    void Show()
    {
        IsOpen = true;
        _mode = Mode.Menu;
        _sel = 0;
        _inputAt = Time.unscaledTime + 0.15f;     // the click that opened the menu must not choose an option
        if (InputManager.Instance != null) { _blockedBefore = InputManager.Instance.GameplayBlocked; InputManager.Instance.GameplayBlocked = true; }
        gameObject.SetActive(true);
        PlaceLikeSideMenu();
        Relabel();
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
            float s = Mathf.Lerp(_rows[i].rectTransform.localScale.x, on ? 1.1f : 1f, k);
            _rows[i].rectTransform.localScale = Vector3.one * s;
        }
        if (_sel >= 0 && _sel < _rows.Count)
        {
            _glow.anchoredPosition = Vector2.Lerp(_glow.anchoredPosition, _rows[_sel].rectTransform.anchoredPosition, k);
            _desc.text = Descriptions[_sel].Current;
        }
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
            _frame.anchorMin = _frame.anchorMax = new Vector2(0.5f, 0.5f);
            _frame.anchoredPosition = local;
        }
    }

    // ------------------------------------------------------------------ build

    void Build()
    {
        var prefab = Resources.Load<GameObject>("UI/SettingsMenu");
        _settingsPrefab = prefab != null ? prefab.GetComponent<Title.SettingsMenu>() : null;
        Texture2D leftFrame = _settingsPrefab != null ? _settingsPrefab.leftFrame : null;
        Texture2D rightFrame = _settingsPrefab != null ? _settingsPrefab.rightFrame : null;
        _font = _settingsPrefab != null ? _settingsPrefab.font : null;

        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 30000;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 1f;
        gameObject.AddComponent<GraphicRaycaster>();
        _group = gameObject.AddComponent<CanvasGroup>();
        var root = (RectTransform)transform;

        // dim behind (also keeps clicks off the battlefield while the menu is open)
        var dim = NewImage("Dim", root, new Color(0f, 0f, 0f, 0.35f));
        Stretch(dim.rectTransform);
        dim.raycastTarget = true;

        // ---- the menu: the Settings screen's left frame
        _menuGroup = NewGroup("Menu", root);
        float fh = 700f, fw = fh * (leftFrame != null ? leftFrame.width / (float)leftFrame.height : 0.49f);
        var frame = NewRaw("Frame", (RectTransform)_menuGroup.transform, leftFrame, Color.white);
        _frame = frame.rectTransform;
        _frame.anchorMin = _frame.anchorMax = new Vector2(0f, 0.5f);
        _frame.sizeDelta = new Vector2(fw, fh); _frame.anchoredPosition = new Vector2(460f, 0f);
        float cx = fw * 0.035f;     // the panel drawn in the texture sits a little right of its centre

        _title = NewText("Title", _frame, 34, HeaderColor, TextAlignmentOptions.Center);
        Place(_title.rectTransform, new Vector2(cx, fh * 0.262f), new Vector2(fw * 0.6f, 50f));

        _glow = NewRaw("Glow", _frame, GlowTexture(), GlowColor).rectTransform;
        _glow.sizeDelta = new Vector2(fw * 0.62f, 64f);

        for (int i = 0; i < Options.Length; i++)
        {
            var t = NewText("Option_" + i, _frame, 30, TextColor, TextAlignmentOptions.Center);
            Place(t.rectTransform, new Vector2(cx, fh * 0.15f - i * 64f), new Vector2(fw * 0.62f, 56f));
            t.enableAutoSizing = true; t.fontSizeMin = 18; t.fontSizeMax = 30;
            _rows.Add(t);
        }

        _desc = NewText("Description", root, 26, TextColor, TextAlignmentOptions.Center);
        _desc.rectTransform.SetParent(_menuGroup.transform, false);
        var drt = _desc.rectTransform;
        drt.anchorMin = drt.anchorMax = new Vector2(0.5f, 0f);
        drt.sizeDelta = new Vector2(1400f, 50f); drt.anchoredPosition = new Vector2(0f, 70f);
        _desc.fontStyle = FontStyles.Italic;

        // ---- conditions: the right frame
        _condGroup = NewGroup("Conditions", root);
        var cf = NewRaw("Frame", (RectTransform)_condGroup.transform, rightFrame, Color.white).rectTransform;
        float ch = 620f, cw = ch * (rightFrame != null ? rightFrame.width / (float)rightFrame.height : 1.4f);
        cf.sizeDelta = new Vector2(cw, ch);
        _condText = NewText("Text", cf, 30, TextColor, TextAlignmentOptions.TopLeft);
        Place(_condText.rectTransform, new Vector2(0f, -10f), new Vector2(cw * 0.66f, ch * 0.6f));
        _condText.textWrappingMode = TextWrappingModes.Normal;
        _condText.lineSpacing = 8f;

        // ---- confirm prompt
        _askGroup = NewGroup("Confirm", root);
        var af = NewRaw("Frame", (RectTransform)_askGroup.transform, rightFrame, Color.white).rectTransform;
        float ah = 380f, aw = ah * (rightFrame != null ? rightFrame.width / (float)rightFrame.height : 1.4f);
        af.sizeDelta = new Vector2(aw, ah);
        _askText = NewText("Question", af, 32, HeaderColor, TextAlignmentOptions.Center);
        Place(_askText.rectTransform, new Vector2(0f, 40f), new Vector2(aw * 0.7f, 110f));
        _askText.textWrappingMode = TextWrappingModes.Normal;
        _askGlow = NewRaw("Glow", af, GlowTexture(), GlowColor).rectTransform;
        _askGlow.sizeDelta = new Vector2(220f, 64f);
        _yes = NewText("Yes", af, 32, TextColor, TextAlignmentOptions.Center);
        Place(_yes.rectTransform, new Vector2(-130f, -60f), new Vector2(200f, 56f));
        _no = NewText("No", af, 32, TextColor, TextAlignmentOptions.Center);
        Place(_no.rectTransform, new Vector2(130f, -60f), new Vector2(200f, 56f));

        _group.alpha = 0f;
        LocalizationManager.OnLanguageChanged += OnLanguage;
        DontDestroyOnLoad(gameObject);   // never left behind by a scene change mid-menu; hidden when not used
        gameObject.SetActive(false);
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

    static Texture2D _glowTex;
    static Texture2D GlowTexture()
    {
        if (_glowTex != null) return _glowTex;
        const int w = 128, h = 32;
        _glowTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (x - w * 0.5f) / (w * 0.5f), dy = (y - h * 0.5f) / (h * 0.5f);
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx * 0.9f + dy * dy));
                _glowTex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
        _glowTex.Apply();
        return _glowTex;
    }
}
