using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The War Room's chest: what the party CARRIES (left) and what is in the CHEST (right). StorageChestUI.Open().
/// Controls: W/S choose an item, A/D change side, confirm = move one to the other side, X / controller Y = move the
/// whole stack, back = close. The mouse: click a row to move one.
///
/// The look is the prefab Resources/UI/Codex/StorageChest (made from the quest codex by Tools > SRPG > UI > Build
/// Storage Chest; edit it freely - parts are found by name: Panel/Header, Panel/Carried (Title, List/Content +
/// RowTemplate with Icon, Name, Count; Empty), Panel/Chest (same), Panel/Hint, Panel/Close/Label).
/// </summary>
public class StorageChestUI : MonoBehaviour
{
    public Sprite rowActive, rowIdle;
    public Color nameColor = new Color(0.94f, 0.88f, 0.74f, 1f);
    public Color nameIdle = new Color(0.70f, 0.67f, 0.62f, 1f);
    public float fadeSeconds = 0.15f;

    static readonly LocalizedText THeader = new LocalizedText("CHEST", "BAÚ");
    static readonly LocalizedText TCarried = new LocalizedText("CARRIED", "COM O GRUPO");
    static readonly LocalizedText TBagOf = new LocalizedText("{0}'S BAG ({1}/{2})", "BOLSA DE {0} ({1}/{2})");
    static readonly LocalizedText TChest = new LocalizedText("IN THE CHEST", "NO BAÚ");
    static readonly LocalizedText TCarriedEmpty = new LocalizedText("Nothing in this bag.", "Nada nesta bolsa.");
    static readonly LocalizedText TChestEmpty = new LocalizedText("The chest is empty.", "O baú está vazio.");
    static readonly LocalizedText TClose = new LocalizedText("CLOSE", "FECHAR");
    static readonly LocalizedText THintKeys = new LocalizedText("[1/2] Character   [W/S] Choose   [A/D] Side   [E] Move 1   [X] Move all   [Q] Back", "[1/2] Personagem   [W/S] Escolher   [A/D] Lado   [E] Mover 1   [X] Mover tudo   [Q] Voltar");
    static readonly LocalizedText THintPad = new LocalizedText("[LB/RB] Character   [D-Pad] Choose / Side   [A] Move 1   [Y] Move all   [B] Back", "[LB/RB] Personagem   [D-Pad] Escolher / Lado   [A] Mover 1   [Y] Mover tudo   [B] Voltar");

    static StorageChestUI _inst;

    class Side
    {
        public RectTransform list; public GameObject template; public TMP_Text title, empty; public ScrollRect scroll;
        public readonly List<GameObject> rows = new List<GameObject>();
        public readonly List<PartyInventory.Entry> items = new List<PartyInventory.Entry>();
    }

    CanvasGroup _group;
    TMP_Text _header, _hint, _closeLabel;
    readonly Side[] _sides = { new Side(), new Side() };   // 0 = carried, 1 = chest
    int _side, _sel, _openFrame;
    int _who;                    // whose bag is on the left (index in PartyJoin.Members)

    // the portrait roulette in the top bar (Panel/Roulette/Slot0..4: Top, Portrait, Bottom): the centre slot is the
    // character whose bag is open; LB / RB turn it (a big party never needs room for every portrait)
    readonly List<RectTransform> _slots = new List<RectTransform>();
    readonly List<Vector2> _slotHome = new List<Vector2>();
    float _spin;                 // slide offset in slots (-1..1) easing back to 0 after a turn
    const float SpinSeconds = 0.18f;

    UnitData Who() { var m = PartyJoin.Members(); if (m.Count == 0) return null; _who = (_who % m.Count + m.Count) % m.Count; return m[_who]; }
    string Owner() { UnitData u = Who(); return u != null ? PartyInventory.Key(u) : PartyInventory.DefaultOwner; }
    bool _open;

    public static bool IsOpen => _inst != null && _inst._open;

    public static void Open()
    {
        if (_inst == null)
        {
            var prefab = Resources.Load<GameObject>("UI/Codex/StorageChest");
            if (prefab == null) { Debug.LogWarning("[StorageChestUI] Resources/UI/Codex/StorageChest is missing (Tools > SRPG > UI > Build Storage Chest)."); return; }
            GameObject go = Instantiate(prefab);
            go.name = "StorageChest";
            DontDestroyOnLoad(go);
            _inst = go.GetComponent<StorageChestUI>();
            _inst.Bind();
        }
        _inst.Show();
    }

    public static void Close() { if (_inst != null) _inst.Hide(); }

    T Part<T>(string path) where T : Component { Transform t = transform.Find(path); return t != null ? t.GetComponent<T>() : null; }

    void Bind()
    {
        TextFit.All(gameObject);   // every text fits its box (long titles, translations)
        _group = GetComponent<CanvasGroup>();
        _header = Part<TMP_Text>("Panel/Header");
        _hint = Part<TMP_Text>("Panel/Hint");
        Button close = Part<Button>("Panel/Close");
        if (close != null) { close.onClick.AddListener(Hide); _closeLabel = close.GetComponentInChildren<TMP_Text>(); }
        string[] names = { "Carried", "Chest" };
        for (int i = 0; i < 2; i++)
        {
            Side s = _sides[i];
            s.title = Part<TMP_Text>("Panel/" + names[i] + "/Title");
            s.empty = Part<TMP_Text>("Panel/" + names[i] + "/Empty");
            s.scroll = Part<ScrollRect>("Panel/" + names[i] + "/List");
            s.list = Part<RectTransform>("Panel/" + names[i] + "/List/Content");
            Transform tpl = s.list != null ? s.list.Find("RowTemplate") : null;
            if (tpl != null) { s.template = tpl.gameObject; s.template.SetActive(false); }
        }
        Transform roul = transform.Find("Panel/Roulette");
        if (roul != null)
            for (int i = 0; i < roul.childCount; i++)
            {
                var rt = (RectTransform)roul.GetChild(i);
                _slots.Add(rt); _slotHome.Add(rt.anchoredPosition);
                int offset = i - roul.childCount / 2;
                rt.GetComponent<Button>()?.onClick.AddListener(() => { if (offset != 0) Turn(offset); });
            }
        PartyInventory.Changed += OnItemsChanged;
        PartyStorage.Changed += OnItemsChanged;
        if (_group != null) { _group.alpha = 0f; _group.blocksRaycasts = false; _group.interactable = false; }
    }

    void OnDestroy() { PartyInventory.Changed -= OnItemsChanged; PartyStorage.Changed -= OnItemsChanged; }
    void OnItemsChanged() { if (_open) Rebuild(); }

    void Show()
    {
        if (_open) return;
        _open = true; _openFrame = Time.frameCount;
        UIFocus.Push(this);
        if (_header != null) _header.text = THeader.Current;
        if (_closeLabel != null) _closeLabel.text = TClose.Current;
        bool pad = Gamepad.current != null && Gamepad.current.lastUpdateTime > (Keyboard.current != null ? Keyboard.current.lastUpdateTime : 0);
        if (_hint != null) _hint.text = pad ? THintPad.Current : THintKeys.Current;
        _who = 0;
        if (_sides[1].title != null) _sides[1].title.text = TChest.Current;
        _side = 0; _sel = 0;
        Rebuild();
        if (_group != null) { _group.blocksRaycasts = true; _group.interactable = true; }
        StopAllCoroutines(); StartCoroutine(Fade(1f));
    }

    void Hide()
    {
        if (!_open) return;
        _open = false;
        UIFocus.Pop(this);
        UiSounds.Cancel();
        if (_group != null) { _group.blocksRaycasts = false; _group.interactable = false; }
        StopAllCoroutines(); StartCoroutine(Fade(0f));
    }

    void Update()
    {
        if (_spin != 0f) { _spin = Mathf.MoveTowards(_spin, 0f, Time.unscaledDeltaTime / SpinSeconds); PlaceRoulette(); }
        if (!_open || Time.frameCount == _openFrame) return;
        if (GameInput.TakeBack()) { Hide(); return; }
        Vector2Int step = GameInput.NavStep;
        if (step.x != 0)
        {
            int to = Mathf.Clamp(_side + step.x, 0, 1);
            if (to != _side) { _side = to; _sel = Mathf.Clamp(_sel, 0, Mathf.Max(0, _sides[_side].items.Count - 1)); UiSounds.UpDown(); Paint(); }
        }
        else if (step.y != 0 && _sides[_side].items.Count > 0)
        {
            int to = Mathf.Clamp(_sel - step.y, 0, _sides[_side].items.Count - 1);
            if (to != _sel) { _sel = to; UiSounds.UpDown(); Paint(); }
        }
        Keyboard kb = Keyboard.current; Gamepad pad = Gamepad.current;
        // 1 / 2 (Z / C, LB / RB): whose bag is on the left
        bool prevWho = (kb != null && (kb.digit1Key.wasPressedThisFrame || kb.zKey.wasPressedThisFrame)) || (pad != null && pad.leftShoulder.wasPressedThisFrame);
        bool nextWho = (kb != null && (kb.digit2Key.wasPressedThisFrame || kb.cKey.wasPressedThisFrame)) || (pad != null && pad.rightShoulder.wasPressedThisFrame);
        if (prevWho || nextWho) { Turn(nextWho ? 1 : -1); return; }
        bool all = (kb != null && kb.xKey.wasPressedThisFrame) || (pad != null && pad.buttonNorth.wasPressedThisFrame);
        if (all) { Move(true); return; }
        if (GameInput.TakeConfirm()) Move(false);
    }

    // the chosen item goes to the other side (one, or the whole stack)
    void Move(bool whole)
    {
        Side s = _sides[_side];
        if (_sel < 0 || _sel >= s.items.Count) { UiSounds.Cancel(); return; }
        PartyInventory.Entry e = s.items[_sel];
        int amount = whole ? e.quantity : 1;
        // for now the carried side is the main character's bag (the chest gets its own character choice next)
        string owner = Owner();
        int moved = _side == 0 ? PartyStorage.Deposit(owner, e.itemName, amount) : PartyStorage.Withdraw(owner, e.itemName, amount);
        if (moved > 0) UiSounds.Confirm(); else UiSounds.Cancel();
    }

    void Rebuild()
    {
        UnitData who = Who();
        if (_sides[0].title != null)
            _sides[0].title.text = who != null ? string.Format(TBagOf.Current, who.UnitName.ToUpperInvariant(), PartyInventory.SlotsUsed(Owner()), PartyInventory.Capacity) : TCarried.Current;
        PaintRoulette();
        var src = new IReadOnlyList<PartyInventory.Entry>[] { PartyInventory.ItemsOf(Owner()), PartyStorage.Items };
        for (int i = 0; i < 2; i++)
        {
            Side s = _sides[i];
            foreach (var r in s.rows) if (r != null) { r.SetActive(false); Destroy(r); }
            s.rows.Clear(); s.items.Clear();
            foreach (var e in src[i]) if (e != null && e.quantity > 0) s.items.Add(e);
            if (s.empty != null) { s.empty.gameObject.SetActive(s.items.Count == 0); s.empty.text = i == 0 ? TCarriedEmpty.Current : TChestEmpty.Current; }
            if (s.template == null) continue;
            for (int k = 0; k < s.items.Count; k++)
            {
                var e = s.items[k];
                GameObject row = Instantiate(s.template, s.list);
                row.name = "Row " + k; row.SetActive(true);
                DbItem db = ItemDatabase.Fallback != null ? ItemDatabase.Find(ItemDatabase.Fallback, e.itemName) : null;
                var icon = row.transform.Find("Icon")?.GetComponent<Image>(); if (icon != null) { var sp = db != null ? ItemIcons.Get(db) : null; if (sp == null) sp = Icon(e.itemName); icon.sprite = sp; icon.enabled = sp != null; }
                var n = row.transform.Find("Name")?.GetComponent<TMP_Text>(); if (n != null) n.text = db != null ? db.DisplayName : e.itemName;
                var c = row.transform.Find("Count")?.GetComponent<TMP_Text>(); if (c != null) c.text = "x" + e.quantity;
                int side = i, index = k;
                var b = row.GetComponent<Button>(); if (b != null) b.onClick.AddListener(() => { _side = side; _sel = index; Move(false); });
                s.rows.Add(row);
            }
        }
        _sel = Mathf.Clamp(_sel, 0, Mathf.Max(0, _sides[_side].items.Count - 1));
        Paint();
    }

    // another character's bag: the roulette turns by 'steps' (the slots slide one place and settle)
    void Turn(int steps)
    {
        if (PartyJoin.Members().Count <= 1) return;
        _who += steps; _sel = 0; _side = 0;
        _spin = Mathf.Clamp(steps, -1, 1);
        UiSounds.UpDown();
        Rebuild();
    }

    void PaintRoulette()
    {
        if (_slots.Count == 0) return;
        var members = PartyJoin.Members();
        int mid = _slots.Count / 2;
        for (int i = 0; i < _slots.Count; i++)
        {
            int off = i - mid;
            // a small party does not repeat itself around the wheel
            bool show = members.Count > 0 && Mathf.Abs(off) <= (members.Count - 1) / 2 + (off > 0 && members.Count % 2 == 0 ? 1 : 0);
            _slots[i].gameObject.SetActive(show);
            if (!show) continue;
            UnitData u = members[((_who + off) % members.Count + members.Count) % members.Count];
            var portrait = _slots[i].Find("Portrait")?.GetComponent<Image>();
            if (portrait != null) { Sprite sp = u.TurnOrderRoulettePortrait != null ? u.TurnOrderRoulettePortrait : u.Portrait; portrait.sprite = sp; portrait.enabled = sp != null; }
        }
        PlaceRoulette();
    }

    // the slots at home + the current slide offset (one slot step = the distance between two neighbours)
    void PlaceRoulette()
    {
        if (_slots.Count < 2) return;
        float step = _slotHome[1].x - _slotHome[0].x;
        for (int i = 0; i < _slots.Count; i++)
            _slots[i].anchoredPosition = _slotHome[i] + new Vector2(_spin * step, 0f);
    }

    void Paint()
    {
        for (int i = 0; i < 2; i++)
        {
            Side s = _sides[i];
            for (int k = 0; k < s.rows.Count; k++)
            {
                bool focus = i == _side && k == _sel;
                var img = s.rows[k].GetComponent<Image>(); if (img != null) img.sprite = focus ? rowActive : rowIdle;
                var n = s.rows[k].transform.Find("Name")?.GetComponent<TMP_Text>(); if (n != null) n.color = focus ? nameColor : nameIdle;
            }
            if (s.title != null) s.title.color = i == _side ? nameColor : nameIdle;
        }
        KeepVisible();
    }

    void KeepVisible()
    {
        Side s = _sides[_side];
        if (s.scroll == null || s.scroll.viewport == null || _sel >= s.rows.Count) return;
        Canvas.ForceUpdateCanvases();
        RectTransform content = s.scroll.content, view = s.scroll.viewport, row = (RectTransform)s.rows[_sel].transform;
        float overflow = content.rect.height - view.rect.height;
        if (overflow <= 0f) return;
        float top = -row.anchoredPosition.y - row.rect.height * (1f - row.pivot.y), bottom = top + row.rect.height;
        float y = content.anchoredPosition.y;
        if (top < y) y = top; else if (bottom > y + view.rect.height) y = bottom - view.rect.height;
        content.anchoredPosition = new Vector2(content.anchoredPosition.x, Mathf.Clamp(y, 0f, overflow));
    }

    static Sprite Icon(string itemName)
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
