using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The quest codex: every quest the party has, filtered by tab (All / Main / Side), and for the chosen one its
/// story, the current objectives, the days left and the rewards. The same window is used by the War Room's
/// planning table ("PLANNING") and by the in-game menu's CODEX tab ("QUESTS").
///
/// QuestCodexUI.Open(title). Controls:
///   up / down     choose a quest (the list scrolls; the diamond on the divider shows where you are)
///   left / right  move between the quest list and the buttons (CLOSE, and DEPLOY in the War Room)
///   LB / RB       (keyboard Z / C) change tab
///   confirm       on CLOSE: close; on DEPLOY: "Deploy the party?" -> the quest's battle map          back: close
/// Tabs: ALL / MAIN / SIDE = quests in progress; FINISHED = completed and failed ones.
/// The mouse can click the tabs, the rows and CLOSE, and scroll the list.
///
/// The look is the prefab Resources/UI/Codex/QuestCodex (made by Tools > SRPG > UI > Build Quest Codex from the art
/// in Resources/UI/Codex; edit it freely - parts are found by name: Panel/Header, Panel/Tabs/All|Main|Side (+Label),
/// Panel/DayBadge/Day, Panel/List (ScrollRect) / Content (+ RowTemplate: Diamond, Title, State), Panel/Divider/Handle,
/// Panel/Empty, Panel/Detail/Title, Panel/Detail/StatusRibbon/Status, Panel/Detail/Description,
/// Panel/Detail/ObjectivesHeader, Panel/Detail/Objectives (+ ObjectiveTemplate: Pin, Text), Panel/Detail/RewardsHeader,
/// Panel/Detail/Rewards (+ RewardTemplate: Icon, Amount), Panel/Hint, Panel/Close/Label).
/// </summary>
public class QuestCodexUI : MonoBehaviour
{
    [Header("Art (from Resources/UI/Codex)")]
    public Sprite rowActive;
    public Sprite rowIdle;
    public Sprite pinOpen;
    public Sprite pinDone;
    public Sprite goldIcon;

    [Header("Keys to change tab (controller: LB / RB)")]
    public Key previousTabKey = Key.Z;
    public Key nextTabKey = Key.C;

    [Header("Colours")]
    public Color titleActive = new Color(0.96f, 0.87f, 0.62f, 1f);
    public Color titleIdle = new Color(0.62f, 0.60f, 0.56f, 1f);
    public Color stateColor = new Color(0.90f, 0.80f, 0.58f, 1f);
    public Color doneText = new Color(0.55f, 0.53f, 0.48f, 1f);
    public Color tabActive = new Color(0.96f, 0.87f, 0.62f, 1f);
    public Color tabIdle = new Color(0.70f, 0.68f, 0.64f, 1f);
    public Color closeFocused = new Color(1f, 0.92f, 0.70f, 1f);
    public Color closeIdle = new Color(0.86f, 0.80f, 0.68f, 1f);
    public float fadeSeconds = 0.15f;

    static readonly LocalizedText TPlanning = new LocalizedText("PLANNING", "PLANEJAMENTO");
    static readonly LocalizedText TAll = new LocalizedText("ALL", "TODAS");
    static readonly LocalizedText TMainTab = new LocalizedText("MAIN", "PRINCIPAL");
    static readonly LocalizedText TSideTab = new LocalizedText("SIDE", "SECUNDÁRIAS");
    static readonly LocalizedText TEmpty = new LocalizedText("No quests here yet.", "Nenhuma missão aqui ainda.");
    static readonly LocalizedText TActive = new LocalizedText("In progress", "Em andamento");
    static readonly LocalizedText TDone = new LocalizedText("Completed", "Concluída");
    static readonly LocalizedText TFailed = new LocalizedText("Failed", "Falhou");
    static readonly LocalizedText TExpired = new LocalizedText("Expired", "Expirada");
    static readonly LocalizedText TAvailable = new LocalizedText("Available", "Disponível");
    static readonly LocalizedText TMain = new LocalizedText("Main quest", "Missão principal");
    static readonly LocalizedText TSide = new LocalizedText("Side quest", "Missão secundária");
    static readonly LocalizedText TDaysLeft = new LocalizedText("{0} days left", "Restam {0} dias");
    static readonly LocalizedText TLastDay = new LocalizedText("Last day!", "Último dia!");
    static readonly LocalizedText TObjectives = new LocalizedText("OBJECTIVES", "OBJETIVOS");
    static readonly LocalizedText TRewards = new LocalizedText("REWARDS", "RECOMPENSAS");
    static readonly LocalizedText THintPad = new LocalizedText("[D-Pad] Choose   [LB/RB] Tabs   [B] Back", "[D-Pad] Escolher   [LB/RB] Abas   [B] Voltar");
    static readonly LocalizedText THintKeys = new LocalizedText("[W/S] Choose   [Z/C] Tabs   [Q] Back", "[W/S] Escolher   [Z/C] Abas   [Q] Voltar");
    static readonly LocalizedText TClose = new LocalizedText("CLOSE", "FECHAR");
    static readonly LocalizedText TDoneTab = new LocalizedText("FINISHED", "ENCERRADAS");
    static readonly LocalizedText TMemTab = new LocalizedText("MEMORIES", "MEMÓRIAS");
    static readonly LocalizedText TNoMemories = new LocalizedText("Nothing worth remembering yet.", "Nada digno de lembrar ainda.");
    static readonly LocalizedText TMemory = new LocalizedText("Memory", "Memória");
    static readonly LocalizedText TDeploy = new LocalizedText("DEPLOY", "PARTIR");
    static readonly LocalizedText TDeployAsk = new LocalizedText(
        "\"{0}\"\nThe party will be away from the city for {1}. Unfinished matters, opportunities and other events may happen while you are gone. This cannot be undone.",
        "\"{0}\"\nO grupo ficará {1} fora da cidade. Assuntos inacabados, oportunidades e outros acontecimentos podem ocorrer enquanto vocês estiverem fora. Esta ação é irreversível.");
    static readonly LocalizedText TOneDay = new LocalizedText("1 day", "1 dia");
    static readonly LocalizedText TDays = new LocalizedText("{0} days", "{0} dias");
    static readonly LocalizedText TDeployYes = new LocalizedText("Deploy", "Partir");
    static readonly LocalizedText TDeployNo = new LocalizedText("Not now", "Agora não");
    static readonly LocalizedText THintMenuKeys = new LocalizedText("[W/S] Choose   [1-5] Tabs   [Z/C] Menu   [Q] Back", "[W/S] Escolher   [1-5] Abas   [Z/C] Menu   [Q] Voltar");
    static readonly LocalizedText THintMenuPad = new LocalizedText("[D-Pad] Choose   [LT/RT] Tabs   [LB/RB] Menu   [B] Back", "[D-Pad] Escolher   [LT/RT] Abas   [LB/RB] Menu   [B] Voltar");

    static QuestCodexUI _inst;
    static int _closedFrame = -10;

    enum Focus { List, Close, Deploy }

    CanvasGroup _group;
    TMP_Text _header, _day, _empty, _title, _status, _description, _objHeader, _rewardsHeader, _hint, _closeLabel, _deployLabel;
    RectTransform _list, _objectives, _rewards, _handle, _divider;
    ScrollRect _scroll;
    Image _closeImage, _deployImage;
    Button _closeButton, _deployButton;
    GameObject _rowTemplate, _objTemplate, _rewardTemplate, _detail;
    readonly List<GameObject> _rows = new List<GameObject>();
    readonly List<GameObject> _spawned = new List<GameObject>();
    readonly (string name, LocalizedText text)[] _tabs = { ("All", TAll), ("Main", TMainTab), ("Side", TSideTab), ("Done", TDoneTab), ("Memories", TMemTab) };
    const int MemoriesTab = 4;
    List<MemoryEntry> _mems = new List<MemoryEntry>();
    bool MemTab => _tab == MemoriesTab;
    List<QuestData> _quests = new List<QuestData>();
    int _tab, _selected, _openFrame;
    bool _open, _allowDeploy, _menuMode;
    System.Action<int> _onMenuTab;
    System.Action _onBack;
    Focus _focus = Focus.List;

    public static bool IsOpen => _inst != null && _inst._open;
    /// <summary>True on the frame the codex was closed (so the window under it does not also react to that Back).</summary>
    public static bool JustClosed => Time.frameCount - _closedFrame <= 1;

    /// <summary>Opens the codex with this title (empty = "PLANNING"). allowDeploy: the DEPLOY button is there (only
    /// the War Room sends the party out; the in-game menu's codex is only for reading).</summary>
    public static void Open(string title = null, bool allowDeploy = false)
    {
        if (_inst == null)
        {
            var prefab = Resources.Load<GameObject>("UI/Codex/QuestCodex");
            if (prefab == null) { Debug.LogWarning("[QuestCodexUI] Resources/UI/Codex/QuestCodex is missing (Tools > SRPG > UI > Build Quest Codex)."); return; }
            GameObject go = Instantiate(prefab);
            go.name = "QuestCodex";
            DontDestroyOnLoad(go);
            _inst = go.GetComponent<QuestCodexUI>();
            _inst.Bind();
        }
        _inst._allowDeploy = allowDeploy;
        _inst._menuMode = false; _inst._onMenuTab = null; _inst._onBack = null;
        _inst.Show(string.IsNullOrEmpty(title) ? TPlanning.Current : title);
    }

    /// <summary>The in-game menu's CODEX page (read only). LB/RB (keys Z/C) belong to the MENU there: they call
    /// onMenuTab(-1 / +1) after the codex closes; its own tabs move to LT/RT (keys 1-4). Back / CLOSE close the codex
    /// and call onBack (the menu closes too).</summary>
    public static void OpenFromMenu(string title, System.Action<int> onMenuTab, System.Action onBack)
    {
        Open(title, false);
        if (_inst == null) return;
        _inst._menuMode = true; _inst._onMenuTab = onMenuTab; _inst._onBack = onBack;
        InputGlyphs.Bind(_inst._hint, () => InputGlyphs.Pick(THintMenuKeys, THintMenuPad));   // keyboard or controller, live
    }

    public static void Close() { if (_inst != null) _inst.Hide(); }

    Transform Find(string path) => transform.Find(path);
    T Part<T>(string path) where T : Component { Transform t = Find(path); return t != null ? t.GetComponent<T>() : null; }

    static GameObject Template(RectTransform parent, string name)
    {
        Transform t = parent != null ? parent.Find(name) : null;
        if (t == null) return null;
        t.gameObject.SetActive(false);
        return t.gameObject;
    }

    void Bind()
    {
        TextFit.All(gameObject);   // every text fits its box (long titles, translations)
        _group = GetComponent<CanvasGroup>();
        _header = Part<TMP_Text>("Panel/Header");
        _day = Part<TMP_Text>("Panel/DayBadge/Day");
        _empty = Part<TMP_Text>("Panel/Empty");
        _scroll = Part<ScrollRect>("Panel/List");
        _list = Part<RectTransform>("Panel/List/Content");
        if (_list == null) _list = Part<RectTransform>("Panel/List");
        _rowTemplate = Template(_list, "RowTemplate");
        _divider = Part<RectTransform>("Panel/Divider");
        _handle = Part<RectTransform>("Panel/Divider/Handle");
        Transform d = Find("Panel/Detail"); _detail = d != null ? d.gameObject : null;
        _title = Part<TMP_Text>("Panel/Detail/Title");
        _status = Part<TMP_Text>("Panel/Detail/StatusRibbon/Status");
        _description = Part<TMP_Text>("Panel/Detail/Description");
        _objHeader = Part<TMP_Text>("Panel/Detail/ObjectivesHeader");
        _objectives = Part<RectTransform>("Panel/Detail/Objectives");
        _objTemplate = Template(_objectives, "ObjectiveTemplate");
        _rewardsHeader = Part<TMP_Text>("Panel/Detail/RewardsHeader");
        _rewards = Part<RectTransform>("Panel/Detail/Rewards");
        _rewardTemplate = Template(_rewards, "RewardTemplate");
        _hint = Part<TMP_Text>("Panel/Hint");
        _closeButton = Part<Button>("Panel/Close");
        if (_closeButton != null)
        {
            _closeButton.onClick.AddListener(CloseClicked);
            _closeLabel = _closeButton.GetComponentInChildren<TMP_Text>();
            _closeImage = _closeButton.GetComponent<Image>();
            OnHover(_closeButton, Focus.Close);
        }
        _deployButton = Part<Button>("Panel/Deploy");
        if (_deployButton != null)
        {
            _deployButton.onClick.AddListener(AskDeploy);
            _deployLabel = _deployButton.GetComponentInChildren<TMP_Text>();
            _deployImage = _deployButton.GetComponent<Image>();
            OnHover(_deployButton, Focus.Deploy);
        }
        for (int i = 0; i < _tabs.Length; i++)
        {
            int index = i;
            Button b = Part<Button>("Panel/Tabs/" + _tabs[i].name);
            if (b != null) b.onClick.AddListener(() => { SetTab(index); UiSounds.UpDown(); });
        }
        if (_scroll != null) _scroll.onValueChanged.AddListener(_ => PlaceHandle());
        if (_group != null) { _group.alpha = 0f; _group.blocksRaycasts = false; _group.interactable = false; }
    }

    void Show(string title)
    {
        if (_open) return;
        _open = true; _openFrame = Time.frameCount;
        UIFocus.Push(this);
        if (_header != null) _header.text = title;
        if (_day != null) _day.text = GameCalendar.Label(GameCalendar.Day);
        InputGlyphs.Bind(_hint, () => InputGlyphs.Pick(THintKeys, THintPad));   // keyboard or controller, live
        if (_closeLabel != null) _closeLabel.text = TClose.Current;
        if (_deployLabel != null) _deployLabel.text = TDeploy.Current;
        if (_deployButton != null) _deployButton.gameObject.SetActive(_allowDeploy);
        if (_objHeader != null) _objHeader.text = TObjectives.Current;
        if (_rewardsHeader != null) _rewardsHeader.text = TRewards.Current;
        for (int i = 0; i < _tabs.Length; i++) { var l = Part<TMP_Text>("Panel/Tabs/" + _tabs[i].name + "/Label"); if (l != null) l.text = _tabs[i].text.Current; }
        SetTab(_tab);
        if (_group != null) { _group.blocksRaycasts = true; _group.interactable = true; }
        StopAllCoroutines(); StartCoroutine(Fade(1f));
    }

    void CloseClicked()
    {
        var back = _menuMode ? _onBack : null;
        Hide();
        back?.Invoke();
    }

    void Hide() => Hide(false);

    void Hide(bool quiet)
    {
        if (!_open) return;
        _open = false; _closedFrame = Time.frameCount;
        UIFocus.Pop(this);
        if (!quiet) UiSounds.Cancel();
        if (_group != null) { _group.blocksRaycasts = false; _group.interactable = false; }
        StopAllCoroutines(); StartCoroutine(Fade(0f));
    }

    void Update()
    {
        if (!_open || Time.frameCount == _openFrame) return;
        if (ConfirmPopupUI.IsOpen) return;                    // "Deploy?" is being asked: it has the keys
        if (GameInput.TakeBack()) { CloseClicked(); return; }

        Keyboard kb = Keyboard.current; Gamepad pad = Gamepad.current;
        if (_menuMode)
        {
            // LB / RB (Z / C): the menu's tabs
            bool menuPrev = (kb != null && kb.zKey.wasPressedThisFrame) || (pad != null && pad.leftShoulder.wasPressedThisFrame);
            bool menuNext = (kb != null && kb.cKey.wasPressedThisFrame) || (pad != null && pad.rightShoulder.wasPressedThisFrame);
            if (menuPrev || menuNext)
            {
                var cb = _onMenuTab;
                Hide(true);
                UiSounds.UpDown();
                cb?.Invoke(menuNext ? 1 : -1);
                return;
            }
            // LT / RT (1-4): the codex's own tabs
            int to = -1;
            if (pad != null && pad.leftTrigger.wasPressedThisFrame) to = (_tab - 1 + _tabs.Length) % _tabs.Length;
            if (pad != null && pad.rightTrigger.wasPressedThisFrame) to = (_tab + 1) % _tabs.Length;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) to = 0;
                if (kb.digit2Key.wasPressedThisFrame) to = 1;
                if (kb.digit3Key.wasPressedThisFrame) to = 2;
                if (kb.digit4Key.wasPressedThisFrame) to = 3;
                if (kb.digit5Key.wasPressedThisFrame) to = 4;
            }
            if (to >= 0 && to < _tabs.Length && to != _tab) { SetTab(to); UiSounds.UpDown(); return; }
        }
        else
        {
        bool prevTab = (kb != null && previousTabKey != Key.None && kb[previousTabKey].wasPressedThisFrame) || (pad != null && pad.leftShoulder.wasPressedThisFrame);
        bool nextTab = (kb != null && nextTabKey != Key.None && kb[nextTabKey].wasPressedThisFrame) || (pad != null && pad.rightShoulder.wasPressedThisFrame);
        if (prevTab || nextTab) { SetTab((_tab + (nextTab ? 1 : -1) + _tabs.Length) % _tabs.Length); UiSounds.UpDown(); return; }
        }

        int h = GameInput.MenuHorizontal;
        if (h != 0)
        {
            // left / right walk through the list and the buttons, in the order they stand on screen
            var order = FocusOrder();
            int at = Mathf.Max(0, order.IndexOf(_focus));
            Focus next = order[Mathf.Clamp(at + h, 0, order.Count - 1)];
            if (next != _focus) { SetFocus(next); UiSounds.UpDown(); }
            return;
        }
        int v = GameInput.MenuVertical;
        if (v != 0 && _focus == Focus.List && _quests.Count > 0) { Select(Mathf.Clamp(_selected + v, 0, _quests.Count - 1)); UiSounds.UpDown(); }
        if (_focus != Focus.List && GameInput.TakeConfirm())
        {
            if (_focus == Focus.Close) CloseClicked(); else AskDeploy();
        }
    }

    void LateUpdate() { if (_open) PlaceHandle(); }

    // ------------------------------------------------------------------ focus: the list, CLOSE, DEPLOY

    List<Focus> FocusOrder()
    {
        var items = new List<(Focus f, float x)>();
        if (_quests.Count > 0) items.Add((Focus.List, _list != null ? _list.position.x : 0f));
        if (_closeButton != null) items.Add((Focus.Close, _closeButton.transform.position.x));
        if (_allowDeploy && _deployButton != null && CanDeploySelected) items.Add((Focus.Deploy, _deployButton.transform.position.x));
        items.Sort((a, b) => a.x.CompareTo(b.x));
        var order = new List<Focus>();
        foreach (var it in items) order.Add(it.f);
        if (order.Count == 0) order.Add(Focus.Close);
        return order;
    }

    void OnHover(Button b, Focus f)
    {
        var trigger = b.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
        var enter = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter };
        enter.callback.AddListener(_ => { if (f != Focus.Deploy || CanDeploySelected) SetFocus(f); });
        trigger.triggers.Add(enter);
    }

    void SetFocus(Focus f)
    {
        _focus = f;
        PaintButtons();
        // the chosen row dims while a button has the focus
        for (int i = 0; i < _rows.Count; i++) PaintRowAt(i, i == _selected, f != Focus.List);
    }

    QuestData SelectedQuest => _selected >= 0 && _selected < _quests.Count ? _quests[_selected] : null;
    bool CanDeploySelected => _allowDeploy && SelectedQuest != null && !IsInterlude(_selected) && SelectedQuest.CanDeploy;

    void PaintButtons()
    {
        if (_closeImage != null) _closeImage.sprite = _focus == Focus.Close ? rowActive : rowIdle;
        if (_closeLabel != null) _closeLabel.color = _focus == Focus.Close ? closeFocused : closeIdle;
        if (_deployButton == null) return;
        bool can = CanDeploySelected;
        _deployButton.interactable = can;
        if (_deployImage != null) { _deployImage.sprite = _focus == Focus.Deploy && can ? rowActive : rowIdle; _deployImage.color = can ? Color.white : new Color(1f, 1f, 1f, 0.45f); }
        if (_deployLabel != null) _deployLabel.color = !can ? new Color(closeIdle.r, closeIdle.g, closeIdle.b, 0.4f) : _focus == Focus.Deploy ? closeFocused : closeIdle;
    }

    // ------------------------------------------------------------------ deploy (War Room only)

    void AskDeploy()
    {
        QuestData q = SelectedQuest;
        if (!CanDeploySelected) { UiSounds.Cancel(); return; }
        if (DemoLock.Locks(q)) { ConfirmPopupUI.Tell(DemoLock.TrainMessage.Current); return; }   // demo: no train yet
        if (RestBed.TripLocked(q)) return;                      // a main quest needs the party today: no days away
        ConfirmPopupUI.Ask(string.Format(TDeployAsk.Current, q.title.Current, q.daysAway == 1 ? TOneDay.Current : string.Format(TDays.Current, Mathf.Max(0, q.daysAway))), yes =>
        {
            if (!yes) return;
            Hide();
            QuestDeploy.Go(q);
        }, TDeployYes.Current, TDeployNo.Current);
    }

    // ------------------------------------------------------------------ tabs and rows

    void SetTab(int tab)
    {
        _tab = tab;
        for (int i = 0; i < _tabs.Length; i++)
        {
            Transform t = Find("Panel/Tabs/" + _tabs[i].name);
            if (t == null) continue;
            var img = t.GetComponent<Image>(); if (img != null) img.sprite = i == tab ? rowActive : rowIdle;
            var l = t.Find("Label")?.GetComponent<TMP_Text>(); if (l != null) l.color = i == tab ? tabActive : tabIdle;
        }
        BuildRows();
        _selected = 0;
        SetFocus(_quests.Count == 0 ? Focus.Close : Focus.List);
        Select(0);
        if (_scroll != null) _scroll.verticalNormalizedPosition = 1f;
    }

    // All / Main / Side: quests in progress. Finished: completed or failed ones (they leave the other tabs).
    bool InTab(QuestData q)
    {
        bool active = QuestLog.IsActive(q) || QuestLog.IsAvailable(q);
        switch (_tab)
        {
            case 0: return active;
            case 1: return active && q.kind == QuestKind.Main;
            case 2: return active && q.kind == QuestKind.Side;
            default: return !active;
        }
    }

    void BuildRows()
    {
        foreach (var r in _rows) if (r != null) { r.SetActive(false); Destroy(r); }
        _rows.Clear();
        _interludeIndex = -1;
        if (MemTab)
        {
            // what Ivar knows: one row per memory (the quest list holds empty places for them)
            _mems = IvarMemory.Known();
            _quests = new List<QuestData>(new QuestData[_mems.Count]);
        }
        else
        {
            _quests = QuestLog.All().FindAll(InTab);
            // between two main quests the main line goes on: its interlude ("prepare for the next mission") on top
            QuestData interlude = _tab <= 1 ? QuestLog.InterludeOf() : null;
            if (interlude != null) { _quests.Insert(0, interlude); _interludeIndex = 0; }
        }
        if (_empty != null) { _empty.gameObject.SetActive(_quests.Count == 0); _empty.text = MemTab ? TNoMemories.Current : TEmpty.Current; }
        if (_detail != null) _detail.SetActive(_quests.Count > 0);
        if (_rowTemplate == null) return;
        for (int i = 0; i < _quests.Count; i++)
        {
            GameObject row = Instantiate(_rowTemplate, _list);
            row.name = "Row " + i;
            row.SetActive(true);
            int index = i;
            Button b = row.GetComponent<Button>();
            if (b != null) b.onClick.AddListener(() => { Select(index); SetFocus(Focus.List); UiSounds.UpDown(); });
            _rows.Add(row);
        }
    }

    string StateText(QuestData q) => QuestLog.IsCompleted(q) ? TDone.Current : QuestLog.IsFailed(q) ? TFailed.Current
        : QuestLog.IsExpired(q) ? TExpired.Current : QuestLog.IsAvailable(q) ? TAvailable.Current : TActive.Current;

    int _interludeIndex = -1;
    bool IsInterlude(int i) => i >= 0 && i == _interludeIndex;

    void PaintRowAt(int i, bool selected, bool dim)
    {
        if (MemTab) { if (i < _mems.Count) PaintMemoryRow(_rows[i], _mems[i], selected, dim); return; }
        PaintRow(_rows[i], _quests[i], selected, dim, IsInterlude(i));
    }

    void PaintMemoryRow(GameObject row, MemoryEntry m, bool selected, bool dim)
    {
        var img = row.GetComponent<Image>(); if (img != null) { img.sprite = selected ? rowActive : rowIdle; img.color = selected && dim ? new Color(1f, 1f, 1f, 0.6f) : Color.white; }
        var diamond = row.transform.Find("Diamond"); if (diamond != null) diamond.gameObject.SetActive(selected);
        var title = row.transform.Find("Title")?.GetComponent<TMP_Text>();
        var state = row.transform.Find("State")?.GetComponent<TMP_Text>();
        if (title != null)
        {
            title.text = m.title.Current;
            title.color = selected ? titleActive : titleIdle;
            title.alignment = selected ? TextAlignmentOptions.BottomLeft : TextAlignmentOptions.Center;
            var rt = title.rectTransform;
            rt.anchorMin = new Vector2(0f, selected ? 0.5f : 0f); rt.anchorMax = new Vector2(1f, 1f);
            rt.offsetMin = new Vector2(selected ? 96f : 64f, 0f); rt.offsetMax = new Vector2(-64f, selected ? -14f : 0f);
        }
        if (state != null) { state.gameObject.SetActive(selected); state.text = MemoryEntry.KindNames[(int)m.kind].Current; state.color = stateColor; }
    }

    void ShowMemory(MemoryEntry m)
    {
        if (_title != null) _title.text = m.title.Current;
        if (_status != null) _status.text = TMemory.Current + " · " + MemoryEntry.KindNames[(int)m.kind].Current + (string.IsNullOrEmpty(m.source.Current) ? "" : " · " + m.source.Current);
        if (_description != null) _description.text = m.text.Current;
        if (_objHeader != null) _objHeader.gameObject.SetActive(false);
        if (_rewardsHeader != null) _rewardsHeader.gameObject.SetActive(false);
        Transform rl = Find("Panel/Detail/RewardsLine"); if (rl != null) rl.gameObject.SetActive(false);
    }

    void PaintRow(GameObject row, QuestData q, bool selected, bool dim = false, bool interlude = false)
    {
        var img = row.GetComponent<Image>(); if (img != null) { img.sprite = selected ? rowActive : rowIdle; img.color = selected && dim ? new Color(1f, 1f, 1f, 0.6f) : Color.white; }
        var diamond = row.transform.Find("Diamond"); if (diamond != null) diamond.gameObject.SetActive(selected);
        var title = row.transform.Find("Title")?.GetComponent<TMP_Text>();
        var state = row.transform.Find("State")?.GetComponent<TMP_Text>();
        if (title != null)
        {
            title.text = interlude ? QuestLog.InterludeTitle(q) : q.title.Current;
            title.color = selected ? titleActive : titleIdle;
            title.alignment = selected ? TextAlignmentOptions.BottomLeft : TextAlignmentOptions.Center;
            var rt = title.rectTransform;
            rt.anchorMin = new Vector2(0f, selected ? 0.5f : 0f); rt.anchorMax = new Vector2(1f, 1f);
            rt.offsetMin = new Vector2(selected ? 96f : 64f, 0f); rt.offsetMax = new Vector2(-64f, selected ? -14f : 0f);
        }
        if (state != null) { state.gameObject.SetActive(selected); state.text = interlude ? TActive.Current : StateText(q); state.color = stateColor; }
    }

    void Select(int index)
    {
        _selected = index;
        for (int i = 0; i < _rows.Count; i++) PaintRowAt(i, i == index, _focus != Focus.List);
        if (_focus == Focus.Deploy && !CanDeploySelected) _focus = Focus.List;
        PaintButtons();
        foreach (var g in _spawned) if (g != null) { g.SetActive(false); Destroy(g); }
        _spawned.Clear();
        if (index < 0 || index >= _quests.Count) return;
        QuestData q = _quests[index];
        KeepVisible(index);
        if (MemTab) { if (index < _mems.Count) ShowMemory(_mems[index]); return; }
        if (IsInterlude(index)) { ShowInterlude(q); return; }

        if (_title != null) _title.text = q.title.Current;
        if (_status != null)
        {
            string s = (q.kind == QuestKind.Main ? TMain.Current : TSide.Current) + " · " + StateText(q);
            int left = QuestLog.DaysLeft(q);
            if (left == 1) s += " · " + TLastDay.Current;
            else if (left > 1) s += " · " + string.Format(TDaysLeft.Current, left);
            _status.text = s;
        }
        if (_description != null) _description.text = q.description.Current;

        // objectives of the current stage
        var objectives = QuestLog.CurrentObjectives(q);
        if (_objHeader != null) _objHeader.gameObject.SetActive(objectives.Count > 0);
        if (_objTemplate != null)
            foreach (var (o, done) in objectives)
            {
                GameObject line = Instantiate(_objTemplate, _objectives);
                line.SetActive(true); _spawned.Add(line);
                var pin = line.transform.Find("Pin")?.GetComponent<Image>(); if (pin != null) pin.sprite = done ? pinDone : pinOpen;
                var t = line.transform.Find("Text")?.GetComponent<TMP_Text>();
                if (t != null) { t.text = done ? "<s>" + o.text.Current + "</s>" : o.text.Current; if (done) t.color = doneText; }
            }

        // rewards: money and items, as icons
        int count = 0;
        if (_rewardTemplate != null)
        {
            if (q.rewardGold > 0) { AddReward(goldIcon, q.rewardGold.ToString()); count++; }
            if (q.rewardItems != null)
                foreach (string item in q.rewardItems)
                    if (!string.IsNullOrEmpty(item)) { AddReward(ItemIcon(item), ""); count++; }
        }
        if (_rewardsHeader != null) _rewardsHeader.gameObject.SetActive(count > 0);
        Transform line2 = Find("Panel/Detail/RewardsLine"); if (line2 != null) line2.gameObject.SetActive(count > 0);
    }

    // the main line between two missions: the interlude of the main quest completed last
    void ShowInterlude(QuestData q)
    {
        if (_title != null) _title.text = QuestLog.InterludeTitle(q);
        if (_status != null) _status.text = TMain.Current + " · " + TActive.Current;
        if (_description != null) _description.text = QuestLog.InterludeDescription(q);
        var objectives = QuestLog.InterludeObjectives(q);
        if (_objHeader != null) _objHeader.gameObject.SetActive(objectives.Count > 0);
        if (_objTemplate != null)
            foreach (string o in objectives)
            {
                GameObject line = Instantiate(_objTemplate, _objectives);
                line.SetActive(true); _spawned.Add(line);
                var pin = line.transform.Find("Pin")?.GetComponent<Image>(); if (pin != null) pin.sprite = pinOpen;
                var t = line.transform.Find("Text")?.GetComponent<TMP_Text>(); if (t != null) t.text = o;
            }
        if (_rewardsHeader != null) _rewardsHeader.gameObject.SetActive(false);
        Transform rl = Find("Panel/Detail/RewardsLine"); if (rl != null) rl.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ scrolling

    // the chosen row is always inside the list's window
    void KeepVisible(int index)
    {
        if (_scroll == null || _scroll.viewport == null || index >= _rows.Count) return;
        Canvas.ForceUpdateCanvases();
        RectTransform content = _scroll.content, view = _scroll.viewport, row = (RectTransform)_rows[index].transform;
        float overflow = content.rect.height - view.rect.height;
        if (overflow <= 0f) { _scroll.verticalNormalizedPosition = 1f; return; }
        float rowTop = -row.anchoredPosition.y - row.rect.height * (1f - row.pivot.y);                 // from the content's top
        float rowBottom = rowTop + row.rect.height;
        float y = content.anchoredPosition.y;                                                    // how far the content is scrolled
        if (rowTop < y) y = rowTop;
        else if (rowBottom > y + view.rect.height) y = rowBottom - view.rect.height;
        content.anchoredPosition = new Vector2(content.anchoredPosition.x, Mathf.Clamp(y, 0f, overflow));
    }

    // the diamond on the divider: in the middle when everything fits, else where the list is scrolled to
    void PlaceHandle()
    {
        if (_handle == null || _divider == null) return;
        float travel = _divider.rect.height * 0.5f - 40f;
        float pos = 0f;
        if (_scroll != null && _scroll.content != null && _scroll.viewport != null && _scroll.content.rect.height > _scroll.viewport.rect.height + 1f)
            pos = Mathf.Lerp(travel, -travel, 1f - _scroll.verticalNormalizedPosition);
        _handle.anchoredPosition = new Vector2(_handle.anchoredPosition.x, pos);
    }

    void AddReward(Sprite icon, string amount)
    {
        GameObject slot = Instantiate(_rewardTemplate, _rewards);
        slot.SetActive(true); _spawned.Add(slot);
        var img = slot.transform.Find("Icon")?.GetComponent<Image>(); if (img != null) { img.sprite = icon; img.enabled = icon != null; }
        var a = slot.transform.Find("Amount")?.GetComponent<TMP_Text>(); if (a != null) a.text = amount;
    }

    static Sprite ItemIcon(string itemName)
    {
        Sprite s = Resources.Load<Sprite>("ItemIcons/" + itemName);
        if (s != null) return s;
        Texture2D t = Resources.Load<Texture2D>("ItemIcons/" + itemName);
        return t != null ? Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f)) : null;
    }

    IEnumerator Fade(float to)
    {
        if (_group == null) yield break;
        float from = _group.alpha;
        for (float t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime) { _group.alpha = Mathf.Lerp(from, to, t / fadeSeconds); yield return null; }
        _group.alpha = to;
    }
}
