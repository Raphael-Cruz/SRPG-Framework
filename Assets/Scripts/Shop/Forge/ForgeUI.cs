using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The blacksmith's FORGE window. Once a blacksmith's forge is open (ShopData > Forge: its unlock quest is completed),
/// talking to him first asks BUY / FORGE / LEAVE (the Services box); FORGE opens the work window:
///   left   - the party's weapons, armors, helms and shields (worn and in the bags), with their tier;
///   middle - two tabs: REFORGE (the piece's next tier: Pig-Iron -> Carbon Steel) and WORKSHOP (one upgrade per piece);
///   right  - the preview: stats now -> after (green better, red worse), the cost (have / need), CONFIRM.
/// The rules are in BlacksmithService; costs and upgrades in Resources/Forge/ForgeCatalog.
/// Controls: W/S choose, A/D tab, E confirm (on a piece: REFORGE asks to reforge, WORKSHOP goes to the upgrade list),
/// Q back. The mouse can click everything.
///
/// The look is the prefab Resources/UI/Forge/ForgeUI (made by BuildHierarchy; edit it freely - parts are found by name,
/// see Bind()).
/// </summary>
public class ForgeUI : MonoBehaviour
{
    public Sprite rowActive, rowIdle, tabActive, tabIdle, coinIcon;
    public Color textOn = new Color(0.96f, 0.89f, 0.72f, 1f);
    public Color textOff = new Color(0.68f, 0.64f, 0.58f, 1f);
    public Color better = new Color(0.55f, 0.88f, 0.45f, 1f);
    public Color worse = new Color(0.94f, 0.42f, 0.36f, 1f);
    [Tooltip("Played when a job is done (anvil / hammer). Empty = the menu confirm sound.")]
    public AudioClip anvilClip;
    [Range(0f, 1.5f)] public float anvilVolume = 1f;
    public float fadeSeconds = 0.15f;

    static readonly LocalizedText TBuy = new LocalizedText("BUY", "COMPRAR");
    static readonly LocalizedText TForge = new LocalizedText("FORGE", "FORJA");
    static readonly LocalizedText TLeave = new LocalizedText("LEAVE", "SAIR");
    static readonly LocalizedText THeader = new LocalizedText("FORGE", "FORJA");
    static readonly LocalizedText TPieces = new LocalizedText("EQUIPMENT", "EQUIPAMENTOS");
    static readonly LocalizedText TReforge = new LocalizedText("REFORGE", "REFORJAR");
    static readonly LocalizedText TWorkshop = new LocalizedText("WORKSHOP", "OFICINA");
    static readonly LocalizedText TPreview = new LocalizedText("PREVIEW", "PRÉVIA");
    static readonly LocalizedText TCost = new LocalizedText("COST", "CUSTO");
    static readonly LocalizedText TConfirm = new LocalizedText("CONFIRM", "CONFIRMAR");
    static readonly LocalizedText TBack = new LocalizedText("BACK", "VOLTAR");
    static readonly LocalizedText TWorn = new LocalizedText("{0} - equipped", "{0} - equipado");
    static readonly LocalizedText TBag = new LocalizedText("{0} - bag", "{0} - bolsa");
    static readonly LocalizedText TNone = new LocalizedText("The party has no equipment to work on.", "O grupo não tem equipamento para trabalhar.");
    static readonly LocalizedText TTierOf = new LocalizedText("Tier {0} - {1}", "Tier {0} - {1}");
    static readonly LocalizedText TNoTier = new LocalizedText("No tier", "Sem tier");
    static readonly LocalizedText TInstalled = new LocalizedText("Installed: {0}", "Instalada: {0}");
    static readonly LocalizedText TNothingInstalled = new LocalizedText("Installed: none (one upgrade per piece)", "Instalada: nenhuma (uma melhoria por peça)");
    static readonly LocalizedText TNoUpgrades = new LocalizedText("No upgrade of this blacksmith fits this piece.", "Nenhuma melhoria deste ferreiro serve nesta peça.");
    static readonly LocalizedText TKeepsUpgrade = new LocalizedText("The installed upgrade stays on the reforged piece.", "A melhoria instalada continua na peça reforjada.");
    static readonly LocalizedText TWrit = new LocalizedText("The blacksmith's writ pays this reforge.", "A ordem do ferreiro paga esta reforja.");
    static readonly LocalizedText TAskReforge = new LocalizedText("Reforge {0} into {1}?", "Reforjar {0} em {1}?");
    static readonly LocalizedText TAskUpgrade = new LocalizedText("Fit {0} on {1}?", "Instalar {0} em {1}?");
    static readonly LocalizedText TAskReplace = new LocalizedText("Fit {0} on {1}?\n{2} will be removed and lost.", "Instalar {0} em {1}?\n{2} será removida e perdida.");
    static readonly LocalizedText TFitted = new LocalizedText("(installed)", "(instalada)");
    static readonly LocalizedText TDone = new LocalizedText("Done! {0}", "Pronto! {0}");
    static readonly LocalizedText TGold = new LocalizedText("{0} Gold", "{0} de Ouro");
    static readonly LocalizedText THintKeys = new LocalizedText("[W/S] Choose   [A/D] Tab   [E] Confirm   [Q] Back", "[W/S] Escolher   [A/D] Aba   [E] Confirmar   [Q] Voltar");
    static readonly LocalizedText THintPad = new LocalizedText("[D-Pad] Choose / Tab   [A] Confirm   [B] Back", "[D-Pad] Escolher / Aba   [A] Confirmar   [B] Voltar");

    static ForgeUI _inst;

    ShopUI _shopUI;
    ShopData _shop;
    CanvasGroup _group;
    GameObject _services, _forge;
    readonly Button[] _svc = new Button[3];
    readonly TMP_Text[] _svcLabel = new TMP_Text[3];
    TMP_Text _svcTitle, _header, _gold, _piecesTitle, _hint, _previewTitle, _costTitle, _diff, _message, _confirmLabel, _backLabel;
    TMP_Text _fromName, _fromDetail, _toName, _toDetail, _arrow, _reforgeNote, _installed, _workshopNote, _empty;
    Image _fromIcon, _toIcon;
    GameObject _reforgePane, _workshopPane;
    Button _tabReforge, _tabWorkshop, _confirmBtn, _backBtn;
    TMP_Text _tabReforgeLabel, _tabWorkshopLabel;
    RectTransform _pieceList, _upgList, _costList;
    ScrollRect _pieceScroll, _upgScroll;
    GameObject _pieceTpl, _upgTpl, _costTpl;
    readonly List<GameObject> _pieceRows = new List<GameObject>(), _upgRows = new List<GameObject>(), _costRows = new List<GameObject>();

    List<BlacksmithService.Piece> _pieces = new List<BlacksmithService.Piece>();
    List<ForgeCatalog.WorkshopUpgrade> _upgs = new List<ForgeCatalog.WorkshopUpgrade>();
    bool _open, _inForge;
    int _svcSel, _sel, _tab, _upgSel, _focus, _openFrame;   // _focus: 0 = pieces, 1 = upgrade list
    string _flash;

    public static bool IsOpen => _inst != null && _inst._open;

    // ------------------------------------------------------------------ entry

    /// <summary>Called by ShopUI.Open for a shop whose forge is open: shows BUY / FORGE / LEAVE. False = no window
    /// (then the shop opens as usual).</summary>
    public static bool OfferServices(ShopUI shopUI, ShopData shop)
    {
        if (_inst == null)
        {
            var prefab = Resources.Load<GameObject>("UI/Forge/ForgeUI");
            if (prefab == null) { Debug.LogWarning("[ForgeUI] Resources/UI/Forge/ForgeUI is missing."); return false; }
            GameObject go = Instantiate(prefab);
            go.name = "ForgeUI";
            DontDestroyOnLoad(go);
            _inst = go.GetComponent<ForgeUI>();
            _inst.Bind();
        }
        _inst._shopUI = shopUI; _inst._shop = shop;
        _inst.ShowServices();
        return true;
    }

    T Part<T>(string path) where T : Component { Transform t = transform.Find(path); return t != null ? t.GetComponent<T>() : null; }

    void Bind()
    {
        _group = GetComponent<CanvasGroup>();
        _services = transform.Find("Services")?.gameObject;
        _forge = transform.Find("Forge")?.gameObject;
        _svcTitle = Part<TMP_Text>("Services/Title");
        string[] svc = { "Buy", "Forge", "Leave" };
        for (int i = 0; i < 3; i++)
        {
            _svc[i] = Part<Button>("Services/" + svc[i]);
            _svcLabel[i] = Part<TMP_Text>("Services/" + svc[i] + "/Label");
            int k = i; if (_svc[i] != null) _svc[i].onClick.AddListener(() => { _svcSel = k; PickService(); });
        }
        _header = Part<TMP_Text>("Forge/Header");
        _gold = Part<TMP_Text>("Forge/Gold");
        _hint = Part<TMP_Text>("Forge/Hint");
        _piecesTitle = Part<TMP_Text>("Forge/Pieces/Title");
        _empty = Part<TMP_Text>("Forge/Pieces/Empty");
        _pieceScroll = Part<ScrollRect>("Forge/Pieces/List");
        _pieceList = Part<RectTransform>("Forge/Pieces/List/Viewport/Content");
        _pieceTpl = _pieceList != null ? _pieceList.Find("RowTemplate")?.gameObject : null;
        _tabReforge = Part<Button>("Forge/Work/TabReforge"); _tabReforgeLabel = Part<TMP_Text>("Forge/Work/TabReforge/Label");
        _tabWorkshop = Part<Button>("Forge/Work/TabWorkshop"); _tabWorkshopLabel = Part<TMP_Text>("Forge/Work/TabWorkshop/Label");
        if (_tabReforge != null) _tabReforge.onClick.AddListener(() => SetTab(0));
        if (_tabWorkshop != null) _tabWorkshop.onClick.AddListener(() => SetTab(1));
        _reforgePane = transform.Find("Forge/Work/Reforge")?.gameObject;
        _fromIcon = Part<Image>("Forge/Work/Reforge/From/Icon"); _fromName = Part<TMP_Text>("Forge/Work/Reforge/From/Name"); _fromDetail = Part<TMP_Text>("Forge/Work/Reforge/From/Detail");
        _toIcon = Part<Image>("Forge/Work/Reforge/To/Icon"); _toName = Part<TMP_Text>("Forge/Work/Reforge/To/Name"); _toDetail = Part<TMP_Text>("Forge/Work/Reforge/To/Detail");
        _arrow = Part<TMP_Text>("Forge/Work/Reforge/Arrow");
        _reforgeNote = Part<TMP_Text>("Forge/Work/Reforge/Note");
        _workshopPane = transform.Find("Forge/Work/Workshop")?.gameObject;
        _installed = Part<TMP_Text>("Forge/Work/Workshop/Installed");
        _workshopNote = Part<TMP_Text>("Forge/Work/Workshop/Note");
        _upgScroll = Part<ScrollRect>("Forge/Work/Workshop/List");
        _upgList = Part<RectTransform>("Forge/Work/Workshop/List/Viewport/Content");
        _upgTpl = _upgList != null ? _upgList.Find("RowTemplate")?.gameObject : null;
        _previewTitle = Part<TMP_Text>("Forge/Preview/Title");
        _diff = Part<TMP_Text>("Forge/Preview/Diff");
        _costTitle = Part<TMP_Text>("Forge/Preview/CostTitle");
        _costList = Part<RectTransform>("Forge/Preview/Costs");
        _costTpl = _costList != null ? _costList.Find("CostTemplate")?.gameObject : null;
        _message = Part<TMP_Text>("Forge/Preview/Message");
        _confirmBtn = Part<Button>("Forge/Preview/Confirm"); _confirmLabel = Part<TMP_Text>("Forge/Preview/Confirm/Label");
        _backBtn = Part<Button>("Forge/Preview/Back"); _backLabel = Part<TMP_Text>("Forge/Preview/Back/Label");
        if (_confirmBtn != null) _confirmBtn.onClick.AddListener(ConfirmJob);
        if (_backBtn != null) _backBtn.onClick.AddListener(Back);
        foreach (var t in new[] { _pieceTpl, _upgTpl, _costTpl }) if (t != null) t.SetActive(false);
        if (_group != null) { _group.alpha = 0f; _group.blocksRaycasts = false; _group.interactable = false; }
        PlayerWallet.OnChanged += OnMoney;
    }

    void OnDestroy() { PlayerWallet.OnChanged -= OnMoney; }
    void OnMoney(int m) { if (_open && _inForge) Paint(); }

    // ------------------------------------------------------------------ the services box

    void ShowServices()
    {
        if (!_open) { _open = true; UIFocus.Push(this); StopAllCoroutines(); StartCoroutine(Fade(1f)); }
        _openFrame = Time.frameCount;
        _inForge = false; _svcSel = 1;
        if (_services != null) _services.SetActive(true);
        if (_forge != null) _forge.SetActive(false);
        if (_svcTitle != null) _svcTitle.text = _shop != null ? _shop.title.Current : "";
        LocalizedText[] words = { TBuy, TForge, TLeave };
        for (int i = 0; i < 3; i++) if (_svcLabel[i] != null) _svcLabel[i].text = words[i].Current;
        if (_group != null) { _group.blocksRaycasts = true; _group.interactable = true; }
        PaintServices();
    }

    void PaintServices()
    {
        for (int i = 0; i < 3; i++)
        {
            if (_svc[i] == null) continue;
            var img = _svc[i].GetComponent<Image>(); if (img != null && rowActive != null) img.sprite = i == _svcSel ? rowActive : rowIdle;
            Glow(_svc[i].transform, i == _svcSel);
            if (_svcLabel[i] != null) _svcLabel[i].color = i == _svcSel ? textOn : textOff;
        }
    }

    void PickService()
    {
        UiSounds.Confirm();
        if (_svcSel == 0) { ShopUI ui = _shopUI; ShopData s = _shop; Close(); if (ui != null) ui.OpenStore(s); }
        else if (_svcSel == 1) ShowForge();
        else Close();
    }

    void Close()
    {
        if (!_open) return;
        _open = false; _inForge = false;
        UIFocus.Pop(this);
        if (_group != null) { _group.blocksRaycasts = false; _group.interactable = false; }
        StopAllCoroutines(); StartCoroutine(Fade(0f));
    }

    // ------------------------------------------------------------------ the forge

    void ShowForge()
    {
        _inForge = true; _openFrame = Time.frameCount;
        if (_services != null) _services.SetActive(false);
        if (_forge != null) _forge.SetActive(true);
        if (_header != null) _header.text = THeader.Current;
        if (_piecesTitle != null) _piecesTitle.text = TPieces.Current;
        if (_tabReforgeLabel != null) _tabReforgeLabel.text = TReforge.Current;
        if (_tabWorkshopLabel != null) _tabWorkshopLabel.text = TWorkshop.Current;
        if (_previewTitle != null) _previewTitle.text = TPreview.Current;
        if (_costTitle != null) _costTitle.text = TCost.Current;
        if (_confirmLabel != null) _confirmLabel.text = TConfirm.Current;
        if (_backLabel != null) _backLabel.text = TBack.Current;
        bool pad = Gamepad.current != null && Gamepad.current.lastUpdateTime > (Keyboard.current != null ? Keyboard.current.lastUpdateTime : 0);
        if (_hint != null) _hint.text = pad ? THintPad.Current : THintKeys.Current;
        _sel = 0; _tab = 0; _focus = 0; _upgSel = 0; _flash = null;
        RebuildPieces(null);
    }

    void RebuildPieces(BlacksmithService.Piece keep)
    {
        if (_shop != null && _shop.itemDatabase != null && ItemDatabase.Fallback == null) ItemDatabase.Fallback = _shop.itemDatabase;
        _pieces = BlacksmithService.Pieces(_shop);
        if (keep != null)
        {
            int at = _pieces.FindIndex(p => p.owner == keep.owner && p.worn == keep.worn && p.slot == keep.slot && p.key == keep.key);
            if (at >= 0) _sel = at;
        }
        _sel = Mathf.Clamp(_sel, 0, Mathf.Max(0, _pieces.Count - 1));
        foreach (var r in _pieceRows) if (r != null) Destroy(r);
        _pieceRows.Clear();
        if (_empty != null) { _empty.gameObject.SetActive(_pieces.Count == 0); _empty.text = TNone.Current; }
        if (_pieceTpl != null)
            for (int i = 0; i < _pieces.Count; i++)
            {
                var p = _pieces[i];
                GameObject row = Instantiate(_pieceTpl, _pieceList);
                row.name = "Row " + i; row.SetActive(true);
                Set(row, "Name", p.item.DisplayName);
                Set(row, "Owner", string.Format(p.worn ? TWorn.Current : TBag.Current, p.owner.UnitName));
                Set(row, "Tier", p.item.tier > 0 ? "T" + p.item.tier : "-");
                Set(row, "Upgrade", string.IsNullOrEmpty(p.item.upgradeId) ? "" : "+");
                var icon = row.transform.Find("Icon")?.GetComponent<Image>(); if (icon != null) { var sp = ItemIcons.Get(p.item); icon.sprite = sp; icon.enabled = sp != null; }
                int k = i;
                var b = row.GetComponent<Button>(); if (b != null) b.onClick.AddListener(() => { if (_sel == k && _focus == 0) OnConfirm(); else { _sel = k; _focus = 0; _flash = null; UiSounds.UpDown(); Paint(); } });
                _pieceRows.Add(row);
            }
        Paint();
    }

    // the gold glow of a row (its child "Glow"), on the selected one only
    static void Glow(Transform row, bool on) { var g = row.Find("Glow"); if (g != null && g.gameObject.activeSelf != on) g.gameObject.SetActive(on); }

    static void Set(GameObject row, string child, string text) { var t = row.transform.Find(child)?.GetComponent<TMP_Text>(); if (t != null) t.text = text; }

    BlacksmithService.Piece Current => _sel >= 0 && _sel < _pieces.Count ? _pieces[_sel] : null;

    void SetTab(int t)
    {
        if (t == _tab) return;
        _tab = t; _focus = 0; _upgSel = 0; _flash = null;
        UiSounds.UpDown();
        Paint();
    }

    void Paint()
    {
        if (!_inForge) return;
        if (_gold != null) _gold.text = PlayerWallet.Money.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("pt-BR"));   // the coin is drawn next to it
        for (int i = 0; i < _pieceRows.Count; i++)
        {
            bool on = i == _sel;
            var img = _pieceRows[i].GetComponent<Image>(); if (img != null && rowActive != null) img.sprite = on ? rowActive : rowIdle;
            Glow(_pieceRows[i].transform, on);
            var n = _pieceRows[i].transform.Find("Name")?.GetComponent<TMP_Text>(); if (n != null) n.color = on ? textOn : textOff;
        }
        KeepVisible(_pieceScroll, _pieceRows, _sel);
        PaintTab(_tabReforge, _tabReforgeLabel, _tab == 0);
        PaintTab(_tabWorkshop, _tabWorkshopLabel, _tab == 1);
        if (_reforgePane != null) _reforgePane.SetActive(_tab == 0);
        if (_workshopPane != null) _workshopPane.SetActive(_tab == 1);

        BlacksmithService.Piece p = Current;
        string resultKey = null; BlacksmithService.Cost cost = null; string block = null, note = null;
        if (p != null && _tab == 0)
        {
            DbItem next = BlacksmithService.NextTier(p.item, _shop);
            Fill(_fromIcon, _fromName, _fromDetail, p.item);
            if (next != null) { DbItem to = ItemDatabase.Find(ItemDatabase.Fallback, BlacksmithService.ReforgedKey(p, _shop)) ?? next; Fill(_toIcon, _toName, _toDetail, to); }
            else Fill(_toIcon, _toName, _toDetail, null);
            if (_arrow != null) _arrow.gameObject.SetActive(next != null);
            block = BlacksmithService.ReforgeBlock(p, _shop);
            if (block == null) { resultKey = BlacksmithService.ReforgedKey(p, _shop); cost = BlacksmithService.ReforgeCost(p, _shop); }
            if (cost != null && cost.usesWrit) note = TWrit.Current;
            else if (block == null && !string.IsNullOrEmpty(p.item.upgradeId)) note = TKeepsUpgrade.Current;
            if (_reforgeNote != null) _reforgeNote.text = block ?? note ?? "";
        }
        else if (_tab == 0) { Fill(_fromIcon, _fromName, _fromDetail, null); Fill(_toIcon, _toName, _toDetail, null); if (_reforgeNote != null) _reforgeNote.text = ""; }

        if (_tab == 1) PaintWorkshop(p, ref resultKey, ref cost, ref block);

        // preview + cost
        DbItem after = resultKey != null ? ItemDatabase.Find(ItemDatabase.Fallback, resultKey) : null;
        if (_diff != null) _diff.text = p != null ? Diff(p.item, after) : "";
        PaintCost(cost);
        string pay = cost != null ? BlacksmithService.PayBlock(cost) : null;
        bool can = p != null && block == null && cost != null && pay == null;
        if (_message != null) { _message.text = _flash ?? (_tab == 0 ? pay ?? "" : (block ?? pay ?? "")); _message.color = _flash != null ? better : worse; }
        if (_confirmBtn != null) _confirmBtn.interactable = can;
        if (_confirmLabel != null) _confirmLabel.color = can ? textOn : textOff;
    }

    void PaintWorkshop(BlacksmithService.Piece p, ref string resultKey, ref BlacksmithService.Cost cost, ref string block)
    {
        _upgs = p != null ? BlacksmithService.UpgradesFor(p, _shop) : new List<ForgeCatalog.WorkshopUpgrade>();
        _upgSel = Mathf.Clamp(_upgSel, 0, Mathf.Max(0, _upgs.Count - 1));
        if (_focus == 1 && _upgs.Count == 0) _focus = 0;
        bool pt = LocalizationManager.CurrentLanguage == GameLanguage.Portuguese;
        if (_installed != null)
        {
            var cur = p != null ? Cat(p.item.upgradeId) : null;
            _installed.text = cur != null ? string.Format(TInstalled.Current, cur.name.Current) : TNothingInstalled.Current;
        }
        foreach (var r in _upgRows) if (r != null) Destroy(r);
        _upgRows.Clear();
        if (_upgTpl != null)
            for (int i = 0; i < _upgs.Count; i++)
            {
                var u = _upgs[i];
                GameObject row = Instantiate(_upgTpl, _upgList);
                row.name = "Upgrade " + i; row.SetActive(true);
                bool on = _focus == 1 && i == _upgSel;
                Set(row, "Name", u.name.Current + (p != null && string.Equals(p.item.upgradeId, u.id, System.StringComparison.OrdinalIgnoreCase) ? "  " + TFitted.Current : ""));
                Set(row, "Effect", ForgeCatalog.Summary(u, pt) + (string.IsNullOrEmpty(u.flavor.Current) ? "" : "\n<i>" + u.flavor.Current + "</i>"));
                var img = row.GetComponent<Image>(); if (img != null && rowActive != null) img.sprite = on ? rowActive : rowIdle;
                Glow(row.transform, on);
                var n = row.transform.Find("Name")?.GetComponent<TMP_Text>(); if (n != null) n.color = on ? textOn : textOff;
                int k = i;
                var b = row.GetComponent<Button>(); if (b != null) b.onClick.AddListener(() => { if (_focus == 1 && _upgSel == k) ConfirmJob(); else { _focus = 1; _upgSel = k; _flash = null; UiSounds.UpDown(); Paint(); } });
                _upgRows.Add(row);
            }
        KeepVisible(_upgScroll, _upgRows, _upgSel);
        if (_workshopNote != null) _workshopNote.text = p != null && _upgs.Count == 0 ? TNoUpgrades.Current : "";
        if (p == null || _upgs.Count == 0) { block = p == null ? "" : TNoUpgrades.Current; return; }
        var sel = _upgs[_upgSel];
        block = BlacksmithService.UpgradeBlock(sel, p, _shop);
        cost = BlacksmithService.UpgradeCost(sel, p, _shop);
        if (block == null) resultKey = BlacksmithService.UpgradedKey(sel, p);
        if (_focus == 0) block = block ?? "";   // on the piece list the upgrade is only previewed
    }

    void Fill(Image icon, TMP_Text name, TMP_Text detail, DbItem item)
    {
        if (icon != null) { var sp = item != null ? ItemIcons.Get(item) : null; icon.sprite = sp; icon.enabled = sp != null; }
        if (name != null) name.text = item != null ? item.DisplayName : "";
        if (detail != null)
        {
            if (item == null) detail.text = "";
            else
            {
                DbItem b = item.Base;
                string mat = LocalizationManager.CurrentLanguage == GameLanguage.Portuguese && !string.IsNullOrEmpty(b.materialPT) ? b.materialPT : b.material;
                detail.text = b.tier > 0 ? string.Format(TTierOf.Current, b.tier, string.IsNullOrEmpty(mat) ? "-" : mat) : TNoTier.Current;
            }
        }
    }

    void PaintTab(Button b, TMP_Text label, bool on)
    {
        if (b != null) { var img = b.GetComponent<Image>(); if (img != null && tabActive != null) img.sprite = on ? tabActive : tabIdle; }
        if (label != null) label.color = on ? textOn : textOff;
    }

    void PaintCost(BlacksmithService.Cost c)
    {
        foreach (var r in _costRows) if (r != null) Destroy(r);
        _costRows.Clear();
        if (c == null || _costTpl == null) return;
        if (c.gold > 0)
        {
            GameObject g = Instantiate(_costTpl, _costList); g.SetActive(true); _costRows.Add(g);
            var icon = g.transform.Find("Icon")?.GetComponent<Image>();
            Sprite coin = coinIcon;
            if (icon != null) { icon.sprite = coin; icon.enabled = coin != null; }
            bool ok = PlayerWallet.CanAfford(c.gold);
            Set(g, "Text", "<color=#" + ColorUtility.ToHtmlStringRGB(ok ? textOn : worse) + ">" + string.Format(TGold.Current, c.gold) + "</color>");
        }
        foreach (var kv in c.items)
        {
            DbItem it = ItemDatabase.Find(ItemDatabase.Fallback, kv.Key);
            int have = BlacksmithService.Have(kv.Key);
            GameObject g = Instantiate(_costTpl, _costList); g.SetActive(true); _costRows.Add(g);
            var icon = g.transform.Find("Icon")?.GetComponent<Image>(); if (icon != null) { var sp = it != null ? ItemIcons.Get(it) : null; icon.sprite = sp; icon.enabled = sp != null; }
            string col = ColorUtility.ToHtmlStringRGB(have >= kv.Value ? textOn : worse);
            Set(g, "Text", (it != null ? it.DisplayName : kv.Key) + "  <color=#" + col + ">" + have + " / " + kv.Value + "</color>");
        }
    }

    // "Defense  4 -> 5" lines (green = better, red = worse); only stats either side has
    string Diff(DbItem now, DbItem after)
    {
        bool pt = LocalizationManager.CurrentLanguage == GameLanguage.Portuguese;
        var sb = new System.Text.StringBuilder();
        string on = ColorUtility.ToHtmlStringRGB(textOn), up = ColorUtility.ToHtmlStringRGB(better), down = ColorUtility.ToHtmlStringRGB(worse);
        if (now.damageMax > 0 || (after != null && after.damageMax > 0))
        {
            string a = now.damageMin + "~" + now.damageMax;
            if (after == null) sb.AppendLine((pt ? "Dano" : "Damage") + "  <color=#" + on + ">" + a + "</color>");
            else
            {
                string b = after.damageMin + "~" + after.damageMax;
                int d = (after.damageMin + after.damageMax) - (now.damageMin + now.damageMax);
                sb.AppendLine((pt ? "Dano" : "Damage") + "  " + a + "  →  <color=#" + (d > 0 ? up : d < 0 ? down : on) + ">" + b + "</color>");
            }
        }
        void Line(string en, string ptw, System.Func<DbItem, int> f, string unit = "")
        {
            int a = f(now), b = after != null ? f(after) : a;
            if (a == 0 && b == 0) return;
            string label = pt ? ptw : en;
            if (after == null || a == b) sb.AppendLine(label + "  <color=#" + on + ">" + Signed(a) + unit + "</color>");
            else sb.AppendLine(label + "  " + Signed(a) + unit + "  →  <color=#" + (b > a ? up : down) + ">" + Signed(b) + unit + "</color>");
        }
        Line("Hit", "Acerto", i => i.hitBonus, "%");
        Line("Crit", "Crítico", i => i.bonusCrit, "%");
        Line("Attack", "Ataque", i => i.bonusAttack);
        Line("Magic", "Magia", i => i.bonusMagic);
        Line("Healing", "Cura", i => i.healPower);
        Line("Spell reach", "Alcance mágico", i => i.spellRange);
        Line("Defense", "Defesa", i => i.bonusDefense);
        Line("Resistance", "Resistência", i => i.bonusResistance);
        Line("Evasion", "Esquiva", i => i.bonusEvasion, "%");
        Line("Initiative", "Iniciativa", i => i.bonusInitiative);
        Line("Movement", "Movimento", i => i.bonusMovement);
        Line("HP", "PV", i => i.bonusHP);
        return sb.ToString().TrimEnd();
    }

    static ForgeCatalog.WorkshopUpgrade Cat(string id) { ForgeCatalog c = ForgeCatalog.Instance; return c != null ? c.Upgrade(id) : null; }

    static string Signed(int v) => v > 0 ? "+" + v : v.ToString();

    static void KeepVisible(ScrollRect scroll, List<GameObject> rows, int sel)
    {
        if (scroll == null || scroll.viewport == null || sel < 0 || sel >= rows.Count) return;
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
        RectTransform content = scroll.content, view = scroll.viewport, row = (RectTransform)rows[sel].transform;
        float overflow = content.rect.height - view.rect.height;
        if (overflow <= 0f) { content.anchoredPosition = new Vector2(content.anchoredPosition.x, 0f); return; }
        float top = -row.anchoredPosition.y - row.rect.height * (1f - row.pivot.y), bottom = top + row.rect.height;
        float y = content.anchoredPosition.y;
        if (top < y) y = top; else if (bottom > y + view.rect.height) y = bottom - view.rect.height;
        content.anchoredPosition = new Vector2(content.anchoredPosition.x, Mathf.Clamp(y, 0f, overflow));
    }

    // ------------------------------------------------------------------ input

    void Update()
    {
        if (!_open || Time.frameCount == _openFrame || ConfirmPopupUI.IsOpen) return;
        if (!_inForge)
        {
            if (GameInput.TakeBack()) { UiSounds.Cancel(); Close(); return; }
            int v = GameInput.MenuVertical;
            if (v != 0) { _svcSel = Mathf.Clamp(_svcSel + v, 0, 2); UiSounds.UpDown(); PaintServices(); }
            if (GameInput.TakeConfirm()) PickService();
            return;
        }
        if (GameInput.TakeBack()) { Back(); return; }
        int h = GameInput.MenuHorizontal;
        if (h != 0) { SetTab(Mathf.Clamp(_tab + h, 0, 1)); return; }
        int step = GameInput.MenuVertical;
        if (step != 0)
        {
            if (_focus == 1) { int to = Mathf.Clamp(_upgSel + step, 0, Mathf.Max(0, _upgs.Count - 1)); if (to != _upgSel) { _upgSel = to; _flash = null; UiSounds.UpDown(); Paint(); } }
            else if (_pieces.Count > 0) { int to = Mathf.Clamp(_sel + step, 0, _pieces.Count - 1); if (to != _sel) { _sel = to; _flash = null; UiSounds.UpDown(); Paint(); } }
        }
        if (GameInput.TakeConfirm()) OnConfirm();
    }

    void OnConfirm()
    {
        if (Current == null) { UiSounds.Cancel(); return; }
        if (_tab == 1 && _focus == 0)
        {
            if (_upgs.Count == 0) { UiSounds.Cancel(); return; }
            _focus = 1; _flash = null; UiSounds.Confirm(); Paint(); return;
        }
        ConfirmJob();
    }

    void Back()
    {
        if (_focus == 1) { _focus = 0; _flash = null; UiSounds.Cancel(); Paint(); return; }
        UiSounds.Cancel();
        ShowServices();
    }

    void ConfirmJob()
    {
        BlacksmithService.Piece p = Current;
        if (p == null) { UiSounds.Cancel(); return; }
        if (_tab == 0)
        {
            if (BlacksmithService.ReforgeBlock(p, _shop) != null || !BlacksmithService.CanPay(BlacksmithService.ReforgeCost(p, _shop))) { UiSounds.Cancel(); return; }
            DbItem to = ItemDatabase.Find(ItemDatabase.Fallback, BlacksmithService.ReforgedKey(p, _shop));
            ConfirmPopupUI.Ask(string.Format(TAskReforge.Current, p.item.DisplayName, to != null ? to.DisplayName : "?"), yes =>
            {
                if (!yes) return;
                if (BlacksmithService.Reforge(p, _shop)) Done(p);
            });
            return;
        }
        if (_focus == 0) { OnConfirm(); return; }
        if (_upgSel < 0 || _upgSel >= _upgs.Count) { UiSounds.Cancel(); return; }
        var u = _upgs[_upgSel];
        if (BlacksmithService.UpgradeBlock(u, p, _shop) != null || !BlacksmithService.CanPay(BlacksmithService.UpgradeCost(u, p, _shop))) { UiSounds.Cancel(); return; }
        var old = Cat(p.item.upgradeId);
        string q = old != null ? string.Format(TAskReplace.Current, u.name.Current, p.item.Base.DisplayName, old.name.Current)
                               : string.Format(TAskUpgrade.Current, u.name.Current, p.item.Base.DisplayName);
        ConfirmPopupUI.Ask(q, yes =>
        {
            if (!yes) return;
            if (BlacksmithService.InstallUpgrade(u, p, _shop)) { _focus = 0; Done(p); }
        });
    }

    void Done(BlacksmithService.Piece p)
    {
        if (anvilClip != null) UiSounds.PlayClip(anvilClip, anvilVolume); else UiSounds.Confirm();
        _openFrame = Time.frameCount;   // the popup's confirm press does not reach the list
        RebuildPieces(p);
        _flash = string.Format(TDone.Current, p.item != null ? p.item.DisplayName : "");
        Paint();
    }

    IEnumerator Fade(float to)
    {
        if (_group == null) yield break;
        float from = _group.alpha;
        for (float t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime) { _group.alpha = Mathf.Lerp(from, to, t / fadeSeconds); yield return null; }
        _group.alpha = to;
    }
}
