using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The diary: the 12 save slots. In the War Room (the desk with the wall map) it SAVES and LOADS; on the title
/// screen (CONTINUE) it only LOADS. SaveDiaryUI.Open(allowSave).
/// Controls: W/A/S/D choose a slot (two columns; right of the last column = CLOSE), LB/RB (keyboard Z/C) switch
/// SAVE / LOAD, confirm = save here (asks before overwriting) / load (asks first), X / controller Y = delete (asks),
/// back = close. The mouse can click the tabs, the slots and CLOSE.
///
/// The look is the prefab Resources/UI/Codex/SaveDiary (made by Tools > SRPG > UI > Build Save Diary; edit it freely
/// - parts are found by name: Panel/Header, Panel/Tabs/Save|Load (+Label), Panel/DayBadge/Day, Panel/Slots/Slot01..12
/// (each: Number, Picture/Art, Title, Info, Date, Empty), Panel/Hint, Panel/Close/Label). The slots sit on the open
/// book (Panel/Book): a filled slot is ink on the page, an empty one a dark plate, the chosen one the lit plate.
/// </summary>
public class SaveDiaryUI : MonoBehaviour
{
    public Sprite slotActive, slotIdle;
    [Tooltip("The picture in a filled slot (until each save has its own).")]
    public Sprite slotPicture;
    public Color textFocused = new Color(1f, 0.92f, 0.70f, 1f);
    public Color textIdle = new Color(0.86f, 0.80f, 0.68f, 1f);
    public Color textEmpty = new Color(0.55f, 0.53f, 0.48f, 1f);
    [Tooltip("A filled slot not chosen: ink on the book's page.")]
    public Color ink = new Color(0.22f, 0.13f, 0.06f, 1f);
    public Color inkFaint = new Color(0.36f, 0.25f, 0.14f, 1f);
    [Tooltip("A filled slot while chosen: the ink wash on the page behind it (only when there is no Slot Filled art).")]
    public Color pageFocus = new Color(0.36f, 0.20f, 0.05f, 0.30f);
    [Header("Slots on the book")]
    [Tooltip("A filled slot's frame (slot_save). Its picture and sketch keep their shape; the paper between stretches.")]
    public Sprite slotFilled;
    [Tooltip("A filled slot not chosen: its frame is tinted with this (a little dim).")]
    public Color filledIdleTint = new Color(0.86f, 0.84f, 0.80f, 1f);
    public Color badgeText = new Color(0.94f, 0.80f, 0.50f, 1f);
    [Tooltip("Height of a filled slot / an empty slot / the gap between slots (a page with many filled slots shrinks them to fit).")]
    public float filledHeight = 118f, emptyHeight = 46f, rowGap = 6f;
    [Tooltip("The empty plate's slicing (bigger = thinner rim and a fuller plate).")]
    public float plateMultiplier = 5f;
    public float fadeSeconds = 0.15f;

    static readonly LocalizedText THeader = new LocalizedText("DIARY", "DIÁRIO");
    static readonly LocalizedText TSave = new LocalizedText("SAVE", "SALVAR");
    static readonly LocalizedText TLoad = new LocalizedText("LOAD", "CARREGAR");
    static readonly LocalizedText TClose = new LocalizedText("CLOSE", "FECHAR");
    static readonly LocalizedText TEmpty = new LocalizedText("- Empty -", "- Vazio -");
    static readonly LocalizedText TAuto = new LocalizedText("AUTO", "AUTO");
    static readonly LocalizedText TNoChapter = new LocalizedText("Kirkestrand", "Kirkestrand");
    static readonly LocalizedText TInfo = new LocalizedText("{0}  ·  {1} Lv {2}  ·  {3}", "{0}  ·  {1} Nv {2}  ·  {3}");
    static readonly LocalizedText TAskOverwrite = new LocalizedText("Overwrite slot {0}?", "Sobrescrever o espaço {0}?");
    static readonly LocalizedText TAskLoad = new LocalizedText("Load slot {0}? Progress not saved will be lost.", "Carregar o espaço {0}? O progresso não salvo será perdido.");
    static readonly LocalizedText TAskDelete = new LocalizedText("Delete slot {0}? This cannot be undone.", "Apagar o espaço {0}? Isso não pode ser desfeito.");
    static readonly LocalizedText TSaved = new LocalizedText("GAME SAVED", "JOGO SALVO");
    static readonly LocalizedText TSlot = new LocalizedText("Slot {0}", "Espaço {0}");
    static readonly LocalizedText TYes = new LocalizedText("Yes", "Sim");
    static readonly LocalizedText TNo = new LocalizedText("No", "Não");
    static readonly LocalizedText THintKeys = new LocalizedText("[WASD] Choose   [Z/C] Save / Load   [X] Delete   [Q] Back", "[WASD] Escolher   [Z/C] Salvar / Carregar   [X] Apagar   [Q] Voltar");
    static readonly LocalizedText THintPad = new LocalizedText("[D-Pad] Choose   [LB/RB] Save / Load   [Y] Delete   [B] Back", "[D-Pad] Escolher   [LB/RB] Salvar / Carregar   [Y] Apagar   [B] Voltar");

    static SaveDiaryUI _inst;
    static int _closedFrame = -10;

    CanvasGroup _group;
    TMP_Text _header, _day, _hint, _closeLabel;
    Image _closeImage;
    Button _closeButton;
    readonly List<Transform> _slots = new List<Transform>();
    bool _open, _allowSave, _saveMode, _onClose;
    int _sel, _openFrame;
    System.Action _onClosed;

    public static bool IsOpen => _inst != null && _inst._open;
    public static bool JustClosed => Time.frameCount - _closedFrame <= 1;

    /// <summary>Opens the diary. allowSave = the War Room (SAVE and LOAD); false = the title screen (LOAD only).</summary>
    public static void Open(bool allowSave, System.Action onClosed = null)
    {
        if (_inst == null)
        {
            var prefab = Resources.Load<GameObject>("UI/Codex/SaveDiary");
            if (prefab == null) { Debug.LogWarning("[SaveDiaryUI] Resources/UI/Codex/SaveDiary is missing (Tools > SRPG > UI > Build Save Diary)."); return; }
            GameObject go = Instantiate(prefab);
            go.name = "SaveDiary";
            DontDestroyOnLoad(go);
            _inst = go.GetComponent<SaveDiaryUI>();
            _inst.Bind();
        }
        _inst.Show(allowSave, onClosed);
    }

    public static void Close() { if (_inst != null) _inst.Hide(); }

    T Part<T>(string path) where T : Component { Transform t = transform.Find(path); return t != null ? t.GetComponent<T>() : null; }

    void Bind()
    {
        TextFit.All(gameObject);   // every text fits its box (long titles, translations)
        _group = GetComponent<CanvasGroup>();
        _header = Part<TMP_Text>("Panel/Header");
        _day = Part<TMP_Text>("Panel/DayBadge/Day");
        _hint = Part<TMP_Text>("Panel/Hint");
        _closeButton = Part<Button>("Panel/Close");
        if (_closeButton != null)
        {
            _closeButton.onClick.AddListener(Hide);
            _closeLabel = _closeButton.GetComponentInChildren<TMP_Text>();
            _closeImage = _closeButton.GetComponent<Image>();
        }
        Transform slots = transform.Find("Panel/Slots");
        for (int i = 0; i < SaveSystem.SlotCount; i++)
        {
            Transform s = slots != null ? slots.Find("Slot" + (i + 1).ToString("00")) : null;
            _slots.Add(s);
            if (s == null) continue;
            int index = i;
            Button b = s.GetComponent<Button>();
            if (b != null) b.onClick.AddListener(() => { _onClose = false; _sel = index; Paint(); Act(); });
        }
        Button bs = Part<Button>("Panel/Tabs/Save"), bl = Part<Button>("Panel/Tabs/Load");
        if (bs != null) bs.onClick.AddListener(() => { if (_allowSave) { SetMode(true); UiSounds.UpDown(); } });
        if (bl != null) bl.onClick.AddListener(() => { SetMode(false); UiSounds.UpDown(); });
        SaveSystem.SlotChanged += _ => { if (_open) Refresh(); };
        if (_group != null) { _group.alpha = 0f; _group.blocksRaycasts = false; _group.interactable = false; }
    }

    void Show(bool allowSave, System.Action onClosed)
    {
        if (_open) return;
        _open = true; _openFrame = Time.frameCount;
        _allowSave = allowSave; _onClosed = onClosed;
        UIFocus.Push(this);
        if (_header != null) _header.text = THeader.Current;
        if (_day != null) { _day.text = GameCalendar.Label(GameCalendar.Day); _day.transform.parent.gameObject.SetActive(allowSave); }
        InputGlyphs.Bind(_hint, () => InputGlyphs.Pick(THintKeys, THintPad));   // keyboard or controller, live
        if (_closeLabel != null) _closeLabel.text = TClose.Current;
        var ls = Part<TMP_Text>("Panel/Tabs/Save/Label"); if (ls != null) ls.text = TSave.Current;
        var ll = Part<TMP_Text>("Panel/Tabs/Load/Label"); if (ll != null) ll.text = TLoad.Current;
        Transform saveTab = transform.Find("Panel/Tabs/Save"); if (saveTab != null) saveTab.gameObject.SetActive(allowSave);
        _onClose = false;
        int recent = SaveSystem.MostRecent;
        _sel = recent >= 0 ? recent : 0;
        SetMode(allowSave);
        if (_group != null) { _group.blocksRaycasts = true; _group.interactable = true; }
        StopAllCoroutines(); StartCoroutine(Fade(1f));
    }

    void Hide()
    {
        if (!_open) return;
        _open = false; _closedFrame = Time.frameCount;
        UIFocus.Pop(this);
        UiSounds.Cancel();
        if (_group != null) { _group.blocksRaycasts = false; _group.interactable = false; }
        StopAllCoroutines(); StartCoroutine(Fade(0f));
        var cb = _onClosed; _onClosed = null; cb?.Invoke();
    }

    void SetMode(bool save)
    {
        _saveMode = save && _allowSave;
        foreach (var (name, on) in new[] { ("Save", _saveMode), ("Load", !_saveMode) })
        {
            Transform t = transform.Find("Panel/Tabs/" + name);
            if (t == null) continue;
            var img = t.GetComponent<Image>(); if (img != null) img.sprite = on ? slotActive : slotIdle;
            var l = t.Find("Label")?.GetComponent<TMP_Text>(); if (l != null) l.color = on ? textFocused : textEmpty;
        }
        Refresh();
    }

    void Update()
    {
        if (!_open || Time.frameCount == _openFrame || ConfirmPopupUI.IsOpen || SaveSystem.Loading) return;
        if (GameInput.TakeBack()) { Hide(); return; }
        Keyboard kb = Keyboard.current; Gamepad pad = Gamepad.current;
        bool tabL = (kb != null && kb.zKey.wasPressedThisFrame) || (pad != null && pad.leftShoulder.wasPressedThisFrame);
        bool tabR = (kb != null && kb.cKey.wasPressedThisFrame) || (pad != null && pad.rightShoulder.wasPressedThisFrame);
        if ((tabL || tabR) && _allowSave) { SetMode(!_saveMode); UiSounds.UpDown(); return; }
        bool del = (kb != null && kb.xKey.wasPressedThisFrame) || (pad != null && pad.buttonNorth.wasPressedThisFrame);
        if (del && !_onClose) { AskDelete(); return; }

        Vector2Int step = GameInput.NavStep;
        if (step != Vector2Int.zero)
        {
            int col = _sel % 2, row = _sel / 2, rows = SaveSystem.SlotCount / 2;
            if (_onClose) { if (step.x < 0 || step.y != 0) _onClose = false; }
            else if (step.x > 0 && col == 1) _onClose = true;                 // right of the right column: CLOSE
            else if (step.x != 0) col = Mathf.Clamp(col + step.x, 0, 1);
            else row = Mathf.Clamp(row - step.y, 0, rows - 1);
            _sel = row * 2 + col;
            UiSounds.UpDown(); Paint();
        }
        if (GameInput.TakeConfirm()) { if (_onClose) Hide(); else Act(); }
    }

    // ------------------------------------------------------------------ actions

    void Act()
    {
        int n = _sel + 1;
        if (_saveMode)
        {
            if (SaveSystem.Exists(_sel)) Ask(string.Format(TAskOverwrite.Current, n), DoSave);
            else DoSave();
        }
        else
        {
            if (!SaveSystem.Exists(_sel)) { UiSounds.Cancel(); return; }
            Ask(string.Format(TAskLoad.Current, n), DoLoad);
        }
    }

    void DoSave()
    {
        if (SaveSystem.Save(_sel))
        {
            UiSounds.Confirm();
            QuestLog.Notify(TSaved.Current, string.Format(TSlot.Current, _sel + 1));
        }
        Refresh();
    }

    void DoLoad()
    {
        int slot = _sel;
        Hide();
        SaveSystem.Load(slot);
    }

    void AskDelete()
    {
        if (!SaveSystem.Exists(_sel)) { UiSounds.Cancel(); return; }
        Ask(string.Format(TAskDelete.Current, _sel + 1), () => { SaveSystem.Delete(_sel); Refresh(); });
    }

    static void Ask(string question, System.Action yes) =>
        ConfirmPopupUI.Ask(question, ok => { if (ok) yes(); }, TYes.Current, TNo.Current);

    // ------------------------------------------------------------------ slots

    void Refresh()
    {
        for (int i = 0; i < _slots.Count; i++)
        {
            Transform s = _slots[i];
            if (s == null) continue;
            SaveSystem.Data d = SaveSystem.Peek(i);
            Set(s, "Number", (i + 1).ToString("00"));
            bool has = d != null;
            Show(s, "Empty", !has); Show(s, "Title", has); Show(s, "Info", has); Show(s, "Date", has);
            if (has)
            {
                string chapter = LocalizationManager.CurrentLanguage == GameLanguage.Portuguese ? d.chapterPt : d.chapterEn;
                Set(s, "Title", string.IsNullOrEmpty(chapter) ? TNoChapter.Current : chapter);
                Set(s, "Info", string.Format(TInfo.Current, GameCalendar.Label(d.day), d.leaderName, d.leaderLevel, PlayTime.Format(d.playSeconds)));
                Set(s, "Date", d.auto ? TAuto.Current + "  " + d.savedAt : d.savedAt);
                var art = s.Find("Picture/Art")?.GetComponent<Image>();
                if (art != null) { art.sprite = slotPicture; art.enabled = slotPicture != null; }
            }
            else Set(s, "Empty", TEmpty.Current);
        }
        Layout();
        Paint();
    }

    /// <summary>
    /// Stacks each page's six slots from the top: a filled slot is filledHeight tall, an empty one emptyHeight. If a
    /// page has too many filled slots to fit, its filled slots shrink (never below emptyHeight). The slots' x and width
    /// are the prefab's.
    /// </summary>
    void Layout()
    {
        var area = transform.Find("Panel/Slots") as RectTransform;
        if (area == null || slotFilled == null) return;
        float room = area.rect.height;
        for (int col = 0; col < 2; col++)
        {
            int filled = 0, count = 0;
            for (int i = col; i < _slots.Count; i += 2) { if (_slots[i] == null) continue; count++; if (SaveSystem.Exists(i)) filled++; }
            if (count == 0) continue;
            float tall = filledHeight;
            float need = filled * filledHeight + (count - filled) * emptyHeight + (count - 1) * rowGap;
            if (need > room && filled > 0) tall = Mathf.Max(emptyHeight, (room - (count - filled) * emptyHeight - (count - 1) * rowGap) / filled);
            float y = 0f;
            for (int i = col; i < _slots.Count; i += 2)
            {
                var r = _slots[i] as RectTransform;
                if (r == null) continue;
                float h = SaveSystem.Exists(i) ? tall : emptyHeight;
                r.anchoredPosition = new Vector2(r.anchoredPosition.x, -y);
                r.sizeDelta = new Vector2(r.sizeDelta.x, h);
                y += h + rowGap;
            }
        }
    }

    void Paint()
    {
        for (int i = 0; i < _slots.Count; i++)
        {
            Transform s = _slots[i];
            if (s == null) continue;
            bool focus = !_onClose && i == _sel;
            bool has = SaveSystem.Exists(i);
            // a filled slot: the slot_save frame (lit when chosen, a little dim when not); an empty one: the dark
            // plate (lit when chosen; in LOAD it stays dim, an empty slot cannot be loaded)
            bool framed = has && slotFilled != null;
            var img = s.GetComponent<Image>();
            if (img != null)
            {
                if (framed)
                {
                    img.sprite = slotFilled; img.type = Image.Type.Sliced;
                    float h = ((RectTransform)s).rect.height;
                    img.pixelsPerUnitMultiplier = h > 1f ? slotFilled.rect.height / h : 1f;   // the picture keeps its shape
                    img.color = focus ? Color.white : filledIdleTint;
                }
                else
                {
                    img.sprite = has ? null : (focus ? slotActive : slotIdle); img.type = Image.Type.Sliced;
                    img.pixelsPerUnitMultiplier = plateMultiplier;
                    img.color = has ? (focus ? pageFocus : Color.clear) : new Color(1f, 1f, 1f, !_saveMode ? 0.5f : 1f);
                }
            }
            foreach (string part in new[] { "Title" }) { var t = s.Find(part)?.GetComponent<TMP_Text>(); if (t != null) t.color = ink; }
            foreach (string part in new[] { "Info", "Date" }) { var t = s.Find(part)?.GetComponent<TMP_Text>(); if (t != null) t.color = inkFaint; }
            var empty = s.Find("Empty")?.GetComponent<TMP_Text>(); if (empty != null) empty.color = focus ? textFocused : textEmpty;
            // the number: on its badge (filled) or inside the plate's left end (empty)
            var num = s.Find("Number")?.GetComponent<TMP_Text>();
            var badge = s.Find("Badge") as RectTransform;
            if (badge != null) badge.gameObject.SetActive(framed);
            if (num != null)
            {
                var nr = num.rectTransform;
                if (framed && badge != null) { nr.anchorMin = badge.anchorMin; nr.anchorMax = badge.anchorMax; }
                else { nr.anchorMin = new Vector2(0.07f, 0f); nr.anchorMax = new Vector2(0.17f, 1f); }   // clear of the plate's end ornament
                nr.offsetMin = nr.offsetMax = Vector2.zero;
                num.color = framed ? badgeText : (has ? ink : (focus ? textFocused : textEmpty));
            }
            var pic = s.Find("Picture"); if (pic != null) pic.gameObject.SetActive(has);
        }
        if (_closeImage != null) _closeImage.sprite = _onClose ? slotActive : slotIdle;
        if (_closeLabel != null) _closeLabel.color = _onClose ? textFocused : textIdle;
    }

    static void Set(Transform s, string part, string text) { var t = s.Find(part)?.GetComponent<TMP_Text>(); if (t != null) t.text = text; }
    static void Show(Transform s, string part, bool on) { var t = s.Find(part); if (t != null) t.gameObject.SetActive(on); }

    IEnumerator Fade(float to)
    {
        if (_group == null) yield break;
        float from = _group.alpha;
        for (float t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime) { _group.alpha = Mathf.Lerp(from, to, t / fadeSeconds); yield return null; }
        _group.alpha = to;
    }
}
