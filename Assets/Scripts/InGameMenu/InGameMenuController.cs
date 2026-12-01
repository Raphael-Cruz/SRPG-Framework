using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using InGameMenu.Data;

namespace InGameMenu.UI
{
    /// <summary>
    /// Opens / closes the in-game menu and fills it:
    ///   - only the INVENTORY tab exists for now (the other tabs are switched off);
    ///   - the SQUAD list shows every playable character, with the portrait, name, class and level of its UnitData;
    ///   - the inventory grid shows PartyInventory (everything bought in shops), and updates live.
    /// Put it on an object that is ALWAYS active (e.g. the Canvas) and drag the menu panel into "Menu Root".
    /// While the menu is open the rest of the game stops reacting (UIFocus). It does not open over the shop
    /// or over a dialogue.
    /// </summary>
    public class InGameMenuController : MonoBehaviour
    {
        [Header("Menu")]
        [Tooltip("The whole in-game menu panel (switched on/off).")]
        public GameObject menuRoot;
        public InGameMenuManager manager;
        [Tooltip("Name of the only tab that can be used for now.")]
        public string onlyTab = "INVENTORY";

        [Header("Open / close")]
        public Key openKey = Key.Tab;
        public Key altOpenKey = Key.I;

        [Header("Squad list")]
        public Transform squadContainer;
        public SquadListItemUI squadItemPrefab;
        [Tooltip("The playable characters, in list order. Filled automatically from Data/Units/PlayerCharacters.")]
        public List<UnitData> squad = new List<UnitData>();
        [Tooltip("The center panel that shows the selected character.")]
        public CharacterPanelUI characterPanel;

        [Header("Inventory")]
        public InventoryGridUI inventoryGrid;
        [Tooltip("The item database (Assets/Data/items.srpg.json). Filled automatically.")]
        public TextAsset itemDatabase;
        [Tooltip("Picture for items without their own icon (the database has no pictures yet).")]
        public Sprite defaultItemIcon;

        static readonly LocalizedText BattleOnly = new LocalizedText("Can only be used in battle.", "Só pode ser usado em batalha.");

        readonly List<SquadListItemUI> _rows = new List<SquadListItemUI>();
        readonly List<UnitData> _rowUnits = new List<UnitData>();
        readonly Dictionary<string, ItemData> _itemCache = new Dictionary<string, ItemData>();
        bool _open;
        int _squadIndex;
        int _openFrame = -1;

        public bool IsOpen => _open;

        void Start()
        {
            if (itemDatabase != null && ItemDatabase.Fallback == null) ItemDatabase.Fallback = itemDatabase;
            if (manager == null && menuRoot != null) manager = menuRoot.GetComponentInChildren<InGameMenuManager>(true);
            if (menuRoot != null) menuRoot.SetActive(false);
        }

        void Update()
        {
            if (QuestCodexUI.IsOpen || QuestCodexUI.JustClosed) return;      // the codex is on top: it has the keys
            Keyboard kb = Keyboard.current; Gamepad pad = Gamepad.current;
            if (_open && manager != null) ApplyUsableTabs();                // (the menu manager's own Start switches every tab on)
            if (_open && Time.frameCount != _openFrame && (_popup == null || !_popup.IsOpen))
            {
                // LB / RB (keys 1 / 2, or Z / C): the menu's tabs
                bool prev = (kb != null && (kb.digit1Key.wasPressedThisFrame || kb.zKey.wasPressedThisFrame)) || (pad != null && pad.leftShoulder.wasPressedThisFrame);
                bool next = (kb != null && (kb.digit2Key.wasPressedThisFrame || kb.cKey.wasPressedThisFrame)) || (pad != null && pad.rightShoulder.wasPressedThisFrame);
                if (prev || next) { SwitchTab(next ? 1 : -1); return; }
            }
            bool toggle = (kb != null && ((openKey != Key.None && kb[openKey].wasPressedThisFrame) ||
                                          (altOpenKey != Key.None && kb[altOpenKey].wasPressedThisFrame)))
                          || (pad != null && pad.startButton.wasPressedThisFrame);
            if (toggle) { if (_open) Close(); else Open(); return; }
            if (!_open || Time.frameCount == _openFrame || _rows.Count == 0) return;

            Vector2Int d = ReadDirection(kb, pad);
            bool confirm = (kb != null && kb.eKey.wasPressedThisFrame) || (pad != null && pad.buttonSouth.wasPressedThisFrame);
            if (_popup != null && _popup.IsOpen)
            {
                if (d.y != 0) _popup.Move(-d.y);
                if (confirm && Time.frameCount != _popupFrame) _popup.Confirm();
                return;
            }
            if (d != Vector2Int.zero) Move(d);
            if (confirm) Confirm();
        }

        // ------------------------------------------------------------------ keyboard / joystick focus
        // Squad list  <A/D>  Character panel (left column <A/D> right column)  <A/D>  Inventory grid.
        // W/S move inside a panel (and in the grid's rows); E: in the character panel takes the item off,
        // in the inventory equips the item on the selected character.

        enum Area { Squad, Character, Inventory }
        Area _area = Area.Squad;
        int _charCol, _charRow, _invIndex;
        bool _stickHeld;
        Image _focusGlow;

        [Header("Focus glow (character slots / inventory cells)")]
        public Color focusGlowColor = new Color32(0xE8, 0xB8, 0x5A, 0xFF);
        [Tooltip("How far the glow goes beyond the focused slot, in pixels.")]
        public float focusGlowPad = 10f;

        Vector2Int ReadDirection(Keyboard kb, Gamepad pad)
        {
            int x = 0, y = 0;
            if (kb != null)
            {
                if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) x = -1;
                if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) x = 1;
                if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) y = 1;
                if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) y = -1;
            }
            if (pad != null)
            {
                if (pad.dpad.left.wasPressedThisFrame) x = -1;
                if (pad.dpad.right.wasPressedThisFrame) x = 1;
                if (pad.dpad.up.wasPressedThisFrame) y = 1;
                if (pad.dpad.down.wasPressedThisFrame) y = -1;
                Vector2 st = pad.leftStick.ReadValue();                  // the stick moves one step per push
                bool held = st.magnitude > 0.6f;
                if (held && !_stickHeld)
                {
                    if (Mathf.Abs(st.x) > Mathf.Abs(st.y)) x = st.x > 0 ? 1 : -1; else y = st.y > 0 ? 1 : -1;
                }
                _stickHeld = held;
            }
            return new Vector2Int(x, y);
        }

        // the two columns of the character panel, each from top to bottom (split by their position on screen)
        List<List<EquipSlot>> CharacterColumns()
        {
            var cols = new List<List<EquipSlot>> { new List<EquipSlot>(), new List<EquipSlot>() };
            if (characterPanel == null) return cols;
            var rects = characterPanel.SlotRects;
            if (rects.Count == 0) return cols;
            var panelRt = (RectTransform)characterPanel.transform;
            float mid = panelRt.TransformPoint(panelRt.rect.center).x;
            foreach (var kv in rects) cols[kv.Value.position.x < mid ? 0 : 1].Add(kv.Key);
            foreach (var c in cols) c.Sort((a, b) => rects[b].position.y.CompareTo(rects[a].position.y));
            return cols;
        }

        int InventoryColumns()
        {
            var slots = inventoryGrid != null ? inventoryGrid.Slots : null;
            if (slots == null || slots.Count == 0) return 1;
            // a grid with a fixed column count says it directly
            var grid = inventoryGrid.GetComponent<GridLayoutGroup>();
            if (grid != null && grid.constraint == GridLayoutGroup.Constraint.FixedColumnCount) return Mathf.Max(1, grid.constraintCount);
            // otherwise count the cells of the first row (after the layout has placed them)
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)inventoryGrid.transform);
            float y0 = slots[0].transform.position.y; int n = 0;
            foreach (var sl in slots) { if (Mathf.Abs(sl.transform.position.y - y0) < 1f) n++; else break; }
            return Mathf.Max(1, n);
        }

        void Move(Vector2Int d)
        {
            switch (_area)
            {
                case Area.Squad:
                    if (d.y != 0) SelectSquad(Mathf.Clamp(_squadIndex - d.y, 0, _rows.Count - 1));
                    else if (d.x > 0) { _area = Area.Character; _charCol = 0; _charRow = 0; }
                    break;

                case Area.Character:
                {
                    var cols = CharacterColumns();
                    if (d.y != 0) _charRow -= d.y;
                    else if (d.x < 0) { if (_charCol == 0) _area = Area.Squad; else _charCol = 0; }
                    else if (d.x > 0) { if (_charCol == 1 || cols[1].Count == 0) { _area = Area.Inventory; _invIndex = 0; } else _charCol = 1; }
                    if (_area == Area.Character && cols[_charCol].Count > 0) _charRow = Mathf.Clamp(_charRow, 0, cols[_charCol].Count - 1);
                    break;
                }

                case Area.Inventory:
                {
                    int cols = InventoryColumns(), count = inventoryGrid != null ? inventoryGrid.Slots.Count : 0;
                    if (count == 0) { _area = Area.Character; _charCol = 1; break; }
                    int col = _invIndex % cols;
                    if (d.x < 0 && col == 0) { _area = Area.Character; _charCol = 1; break; }
                    int next = _invIndex + d.x - d.y * cols;
                    if (next >= 0 && next < count) _invIndex = next;
                    inventoryGrid.EnsureVisible(_invIndex);              // the ScrollRect follows the focus
                    break;
                }
            }
            UpdateFocusVisual();
        }

        void Confirm()
        {
            if (_area == Area.Character)
            {
                var cols = CharacterColumns();
                if (_charCol < cols.Count && _charRow < cols[_charCol].Count) OnSlotClick(cols[_charCol][_charRow]);
            }
            else if (_area == Area.Inventory && inventoryGrid != null && _invIndex < inventoryGrid.Slots.Count)
            {
                OnInventoryClick(inventoryGrid.Slots[_invIndex].Stack);
            }
            UpdateFocusVisual();
        }

        RectTransform FocusedRect()
        {
            if (_area == Area.Character)
            {
                var cols = CharacterColumns();
                if (_charCol < cols.Count && _charRow < cols[_charCol].Count) return characterPanel.SlotRects[cols[_charCol][_charRow]];
            }
            else if (_area == Area.Inventory && inventoryGrid != null && _invIndex < inventoryGrid.Slots.Count)
                return (RectTransform)inventoryGrid.Slots[_invIndex].transform;
            return null;
        }

        // the golden glow sits on the focused slot / cell (the squad row has its own glow);
        // in the inventory the focused item also shows its tooltip
        void UpdateFocusVisual()
        {
            RectTransform target = FocusedRect();
            if (_focusGlow == null && target != null)
            {
                var go = new GameObject("MenuFocusGlow", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                go.GetComponent<LayoutElement>().ignoreLayout = true;
                _focusGlow = go.GetComponent<Image>();
                _focusGlow.sprite = SquadListItemUI.SharedGlowSprite; _focusGlow.type = Image.Type.Sliced;
                _focusGlow.raycastTarget = false;
            }
            if (_focusGlow != null)
            {
                _focusGlow.enabled = target != null;
                if (target != null)
                {
                    var rt = _focusGlow.rectTransform;
                    rt.SetParent(target, false);
                    rt.SetAsLastSibling();
                    rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                    rt.offsetMin = new Vector2(-focusGlowPad, -focusGlowPad); rt.offsetMax = new Vector2(focusGlowPad, focusGlowPad);
                    _focusGlow.color = focusGlowColor;
                }
            }
            if (inventoryGrid != null && inventoryGrid.tooltip != null)
            {
                InventoryStack st = _area == Area.Inventory && _invIndex < inventoryGrid.Slots.Count ? inventoryGrid.Slots[_invIndex].Stack : null;
                if (st != null && st.item != null) inventoryGrid.tooltip.Show(st.item, target);
                else inventoryGrid.tooltip.Hide();
            }
        }

        public void Open()
        {
            if (_open || menuRoot == null) return;
            if (UIFocus.AnyOpen) return;                                                     // the shop is open
            if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive) return;

            _open = true;
            menuRoot.SetActive(true);
            if (inventoryGrid == null) inventoryGrid = menuRoot.GetComponentInChildren<InventoryGridUI>(true);
            if (characterPanel == null) characterPanel = menuRoot.GetComponentInChildren<CharacterPanelUI>(true);
            UIFocus.Push(this);
            if (InputManager.Instance != null) { InputManager.Instance.CancelPressed -= OnCancel; InputManager.Instance.CancelPressed += OnCancel; }

            if (manager != null)
            {
                manager.lockedTabIndex = -1;
                ApplyUsableTabs();
                int tab = manager.FindTab(onlyTab);
                if (tab >= 0) manager.SelectTab(tab);
            }
            _openFrame = Time.frameCount;
            RefreshHeader();
            PlayerWallet.OnChanged -= OnGold; PlayerWallet.OnChanged += OnGold;
            PartyJoin.Changed -= OnPartyChanged; PartyJoin.Changed += OnPartyChanged;
            RefreshSquad();
            SelectSquad(0);                       // the menu opens on the first character
            _area = Area.Squad;
            RefreshInventory();
            PartyInventory.Changed -= RefreshInventory;
            PartyInventory.Changed += RefreshInventory;
            if (inventoryGrid != null) inventoryGrid.onSlotClick = OnInventoryClick;
            if (characterPanel != null)
            {
                characterPanel.SlotClicked -= OnSlotClick; characterPanel.SlotClicked += OnSlotClick;
                if (characterPanel.defaultItemIcon == null) characterPanel.defaultItemIcon = defaultItemIcon;
            }
        }

        public void Close()
        {
            if (!_open) return;
            _open = false;
            PartyInventory.Changed -= RefreshInventory;
            PlayerWallet.OnChanged -= OnGold;
            PartyJoin.Changed -= OnPartyChanged;
            if (characterPanel != null) characterPanel.SlotClicked -= OnSlotClick;
            if (InputManager.Instance != null) InputManager.Instance.CancelPressed -= OnCancel;
            ClosePopup();
            if (inventoryGrid != null && inventoryGrid.tooltip != null) inventoryGrid.tooltip.Hide();
            if (_focusGlow != null) { _focusGlow.transform.SetParent(transform, false); _focusGlow.enabled = false; }
            if (menuRoot != null) menuRoot.SetActive(false);
            UIFocus.Pop(this);
        }

        void OnDisable() { if (_open) Close(); }

        // ------------------------------------------------------------------ header: where we are, the party's gold

        [Header("Header")]
        [Tooltip("Big location line (TopBar/LocationLabel). Empty = found by that name.")]
        public TMPro.TMP_Text locationTitle;
        [Tooltip("Small location line under it. Empty = the first text inside the location label.")]
        public TMPro.TMP_Text locationSubtitle;
        [Tooltip("The party's gold (TopBar/GoldLabel/Amount). Empty = found by that name.")]
        public TMPro.TMP_Text goldText;

        static readonly LocalizedText GoldWord = new LocalizedText("GOLD", "OURO");

        void FindHeader()
        {
            if (menuRoot == null) return;
            if (locationTitle == null) locationTitle = menuRoot.transform.Find("TopBar/LocationLabel")?.GetComponent<TMPro.TMP_Text>();
            if (locationSubtitle == null && locationTitle != null)
                foreach (var t in locationTitle.GetComponentsInChildren<TMPro.TMP_Text>(true)) if (t != locationTitle) { locationSubtitle = t; break; }
            if (goldText == null) goldText = menuRoot.transform.Find("TopBar/GoldLabel/Amount")?.GetComponent<TMPro.TMP_Text>();
        }

        // the district the player is in (ExplorationDistrict: Kirkestrand, the Industrial District, the War Room...)
        void RefreshHeader()
        {
            FindHeader();
            ExplorationDistrict d = ExplorationDistrict.Current;
            if (d != null)
            {
                string title = d.locationTitle.Current ?? "";
                string sub = d.locationSubtitle.Current ?? "";
                if (string.IsNullOrEmpty(title)) title = d.gameObject.scene.name.ToUpperInvariant();
                if (locationTitle != null) locationTitle.text = title;
                if (locationSubtitle != null) locationSubtitle.text = sub;
            }
            var goldTitle = goldText != null ? goldText.transform.parent?.GetComponent<TMPro.TMP_Text>() : null;
            if (goldTitle != null) goldTitle.text = GoldWord.Current;
            OnGold(PlayerWallet.Money);
        }

        void OnGold(int amount) { if (goldText != null) goldText.text = amount.ToString("N0"); }

        void OnPartyChanged() { if (_open) { RefreshSquad(); SelectSquad(Mathf.Clamp(_squadIndex, 0, _rows.Count - 1)); } }

        // ------------------------------------------------------------------ squad

        bool _refreshingSquad;
        void RefreshSquad()
        {
            if (squadContainer == null || squadItemPrefab == null || _refreshingSquad) return;
            _refreshingSquad = true;
            try { BuildSquad(); } finally { _refreshingSquad = false; }
        }

        void BuildSquad()
        {
            squadContainer = RowsParent(squadContainer);
            foreach (var r in _rows) if (r != null) Destroy(r.gameObject);
            _rows.Clear(); _rowUnits.Clear();
            // a row placed in the container by hand (used as the template) is hidden, not destroyed
            foreach (Transform child in squadContainer)
                if (child.GetComponent<SquadListItemUI>() != null) child.gameObject.SetActive(false);

            // the party (PartyJoin: anyone who joins shows up by itself), in the order of the inspector list when set
            var shown = PartyJoin.Members(squad);

            foreach (UnitData u in shown)
            {
                if (u == null || !PartyJoin.InParty(u)) continue;   // not joined yet (Mads before the intro ends), or a guest
                SquadListItemUI row = Instantiate(squadItemPrefab, squadContainer);
                row.gameObject.SetActive(true);
                row.Bind(u);
                int index = _rows.Count;
                if (row.selectButton != null) row.selectButton.onClick.AddListener(() => SelectSquad(index));   // a click selects too
                _rows.Add(row); _rowUnits.Add(u);
            }
            PlaceSquadRows();
        }

        [Tooltip("Space between squad rows (can be negative to overlap the frames a little).")]
        public float squadSpacing = 2f;
        [Tooltip("Room inside the container: left/right (the rows stay centered) and top.")]
        public float squadPaddingSides = 12f, squadPaddingTop = 10f;
        [Tooltip("Horizontal position of every squad row (Pos X of its Rect Transform).")]
        public float squadRowX = -41.4f;
        [Tooltip("Height of one squad row. 0 = the height of the row prefab.")]
        public float squadRowHeight = 0f;

        // Stacks the rows top to bottom INSIDE the container, by placing them directly (no layout group is added,
        // so the container keeps its place in the squad panel's own layout). A layout group you put on the
        // container yourself is respected instead.
        // the rows are born inside the panel called "ConteinerPanel" / "ContainerPanel" (searched under the assigned
        // Squad Container, which may be the whole squad panel); if there is none, inside the assigned object itself
        static Transform RowsParent(Transform t)
        {
            if (IsContainerName(t.name)) return t;
            foreach (Transform c in t.GetComponentsInChildren<Transform>(true))
                if (IsContainerName(c.name)) return c;
            return t;
        }
        static bool IsContainerName(string n)
        {
            n = n.Replace(" ", "").ToLowerInvariant();
            return n == "conteinerpanel" || n == "containerpanel";
        }

        void PlaceSquadRows()
        {
            if (squadContainer.GetComponent<UnityEngine.UI.LayoutGroup>() != null) return;
            var box = (RectTransform)squadContainer;
            float room = box.rect.width - 2f * squadPaddingSides;
            float y = -squadPaddingTop;
            foreach (SquadListItemUI row in _rows)
            {
                var rt = (RectTransform)row.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                if (squadRowHeight > 0f) rt.sizeDelta = new Vector2(rt.sizeDelta.x, squadRowHeight);
                Canvas.ForceUpdateCanvases();

                // what the row really draws (its frame, portrait, texts...), which can be bigger or shifted from its own box
                Rect b = DrawnBounds(rt);
                // rows are shown at their own size (1:1:1); the step between rows is the one of a row fitted
                // to the container width (the spacing the user liked)
                float fit = b.width > room && b.width > 1f ? room / b.width : 1f;
                row.SetBaseScale(Vector3.one);
                row.FitGlow(b);
                // centered left/right, its drawn top on the current line
                rt.anchoredPosition = new Vector2(squadRowX, y - b.yMax * fit);
                y -= b.height * fit + squadSpacing;
            }
        }

        // bounds (in the row's own space) of the visible pictures/texts of a row, ignoring the selection glow
        static Rect DrawnBounds(RectTransform row)
        {
            bool any = false; Vector2 min = Vector2.zero, max = Vector2.zero;
            var corners = new Vector3[4];
            foreach (var g in row.GetComponentsInChildren<UnityEngine.UI.Graphic>(false))
            {
                if (!g.enabled || g.name == "SelectedGlow") continue;
                g.rectTransform.GetWorldCorners(corners);
                foreach (Vector3 c in corners)
                {
                    Vector2 p = row.InverseTransformPoint(c);
                    if (!any) { min = max = p; any = true; }
                    else { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
                }
            }
            return any ? Rect.MinMaxRect(min.x, min.y, max.x, max.y) : row.rect;
        }

        void SelectSquad(int i)
        {
            if (i < 0 || i >= _rows.Count) return;
            _squadIndex = i;
            for (int k = 0; k < _rows.Count; k++) _rows[k].SetSelected(k == i);
            if (characterPanel != null) characterPanel.Display(_rowUnits[i]);
            if (_open) RefreshInventory();           // the inventory shows the bag of the character picked
        }

        // ------------------------------------------------------------------ equipment

        UnitData Selected => _squadIndex >= 0 && _squadIndex < _rowUnits.Count ? _rowUnits[_squadIndex] : null;

        // ------------------------------------------------------------------ action popup (Equip / Unequip / Cancel)

        [Header("Action popup (Equip / Unequip)")]
        [Tooltip("Normal picture of the popup buttons (e.g. Art/ShopUI/Button).")]
        public Sprite popupButtonSprite;
        [Tooltip("Glow picture of the popup buttons (e.g. Art/ShopUI/Button_Glow).")]
        public Sprite popupButtonGlowSprite;

        static readonly LocalizedText EquipWord = new LocalizedText("Equip", "Equipar");
        static readonly LocalizedText UnequipWord = new LocalizedText("Unequip", "Desequipar");
        static readonly LocalizedText CancelWord = new LocalizedText("Cancel", "Cancelar");
        static readonly LocalizedText BagFull = new LocalizedText("The bag is full (6 items).", "A bolsa está cheia (6 itens).");
        static readonly LocalizedText ReplacesWord = new LocalizedText("Takes off", "Tira");
        static readonly LocalizedText DamageWord = new LocalizedText("Damage", "Dano");
        static readonly LocalizedText ReachWord = new LocalizedText("Reach", "Alcance");

        ItemActionPopup _popup;
        int _popupFrame;

        ItemActionPopup Popup()
        {
            if (_popup == null)
            {
                _popup = menuRoot.GetComponent<ItemActionPopup>();
                if (_popup == null) _popup = menuRoot.AddComponent<ItemActionPopup>();
            }
            _popup.buttonSprite = popupButtonSprite; _popup.buttonGlowSprite = popupButtonGlowSprite;
            return _popup;
        }

        // ------------------------------------------------------------------ tabs and the codex
        // The menu's tabs: the ones in Usable Tabs can be chosen (click, or LB / RB = keys Z / C); the others stay
        // off until they exist. The CODEX tab shows the quest codex (the same window as the War Room's planning table,
        // read only); from there LB / RB go on to the next tab, Back closes the menu.

        [Header("Tabs")]
        [Tooltip("The tabs that can be used (by name, as in the menu manager). The others are switched off.")]
        public List<string> usableTabs = new List<string> { "INVENTORY", "CODEX" };
        [Tooltip("Name of the tab that shows the quest codex.")]
        public string codexTab = "CODEX";
        static readonly LocalizedText CodexTitle = new LocalizedText("QUESTS", "MISSÕES");
        Button _codexButton;

        bool Usable(int i) => manager != null && i >= 0 && i < manager.tabs.Count && usableTabs.Exists(n => string.Equals(n, manager.tabs[i].tabName, System.StringComparison.OrdinalIgnoreCase));

        void ApplyUsableTabs()
        {
            for (int i = 0; i < manager.tabs.Count; i++)
                if (manager.tabs[i].tabButton != null) manager.tabs[i].tabButton.interactable = Usable(i);
            int c = manager.FindTab(codexTab);
            if (c >= 0 && manager.tabs[c].tabButton != null && _codexButton != manager.tabs[c].tabButton)
            {
                _codexButton = manager.tabs[c].tabButton;
                _codexButton.onClick.AddListener(OpenCodex);
            }
        }

        // the next usable tab to the left (-1) or right (+1) of tab "from", round the bar
        int NextTab(int from, int dir)
        {
            int n = manager.tabs.Count;
            for (int k = 1; k <= n; k++) { int i = ((from + dir * k) % n + n) % n; if (Usable(i)) return i; }
            return from;
        }

        void SwitchTab(int dir)
        {
            if (manager == null) return;
            int now = manager.FindTab(onlyTab);
            for (int i = 0; i < manager.tabs.Count; i++) if (manager.tabs[i].panelRoot != null && manager.tabs[i].panelRoot.activeSelf) now = i;
            GoToTab(NextTab(now, dir));
        }

        void GoToTab(int i)
        {
            if (manager == null || i < 0) return;
            UiSounds.UpDown();
            if (i == manager.FindTab(codexTab)) { OpenCodex(); return; }
            manager.SelectTab(i);
            UpdateFocusVisual();
        }

        public void OpenCodex()
        {
            if (!_open || QuestCodexUI.IsOpen) return;
            if (inventoryGrid != null && inventoryGrid.tooltip != null) inventoryGrid.tooltip.Hide();
            int c = manager != null ? manager.FindTab(codexTab) : -1;
            if (c >= 0) manager.SelectTab(c);
            QuestCodexUI.OpenFromMenu(CodexTitle.Current, dir => GoToTab(NextTab(c, dir)), Close);
        }

        void OnCancel()
        {
            if (QuestCodexUI.IsOpen || QuestCodexUI.JustClosed) return;       // Back belongs to the codex
            if (_popup != null && _popup.IsOpen) { ClosePopup(); return; }   // Cancel closes the popup first
            Close();
        }

        void ClosePopup()
        {
            if (_popup != null) _popup.Close();
            if (PartyEquipmentPreviewOn) { PartyEquipment.EndPreview(); PartyEquipmentPreviewOn = false; if (characterPanel != null && Selected != null) characterPanel.Display(Selected); }
        }
        bool PartyEquipmentPreviewOn;

        // E / click on an inventory item: Equip (with a preview of the stats) / Cancel
        void OnInventoryClick(InventoryStack stack)
        {
            if (stack == null || stack.item == null || Selected == null) return;
            TextAsset db = Selected.ItemDatabaseFile != null ? Selected.ItemDatabaseFile : itemDatabase;
            DbItem item = ItemDatabase.Find(db, stack.item.itemId);
            if (item == null) return;
            RectTransform anchor = CellRect(stack);
            UnitData unit = Selected;

            if (PartyEquipment.TryGetSlot(item, out _))
            {
                // the note: what comes off, and how the weapon changes
                var notes = new List<string>();
                foreach (DbItem off in PartyEquipment.WouldRemove(unit, item.name)) notes.Add(ReplacesWord.Current + " " + off.name);
                int dMin0 = unit.WeaponDamageMin, dMax0 = unit.WeaponDamageMax, rMin0 = unit.MinAttackRange, rMax0 = unit.MaxAttackRange;

                var before = CharacterPanelUI.Stats.Of(unit);
                PartyEquipment.PreviewEquip(unit, item.name); PartyEquipmentPreviewOn = true;
                if (characterPanel != null) characterPanel.DisplayCompare(unit, before);
                if (unit.WeaponDamageMin != dMin0 || unit.WeaponDamageMax != dMax0)
                    notes.Add(DamageWord.Current + " " + dMin0 + "~" + dMax0 + " \u2192 " + unit.WeaponDamageMin + "~" + unit.WeaponDamageMax);
                if (unit.MinAttackRange != rMin0 || unit.MaxAttackRange != rMax0)
                    notes.Add(ReachWord.Current + " " + Reach(rMin0, rMax0) + " \u2192 " + Reach(unit.MinAttackRange, unit.MaxAttackRange));

                OpenPopup(anchor, string.Join("\n", notes), new List<ItemActionPopup.Option>
                {
                    new ItemActionPopup.Option { label = EquipWord.Current, enabled = true, action = () =>
                        { PartyEquipment.EndPreview(); PartyEquipmentPreviewOn = false; if (PartyEquipment.Equip(unit, item.name)) RefreshAfterEquip(); } },
                    new ItemActionPopup.Option { label = CancelWord.Current, enabled = true, action = ClosePopup },
                });
            }
            else if (item.IsUsable)
            {
                OpenPopup(anchor, BattleOnly.Current, new List<ItemActionPopup.Option>
                {
                    new ItemActionPopup.Option { label = CancelWord.Current, enabled = true, action = ClosePopup },
                });
            }
        }

        // E / click on a slot of the character: Unequip (with a preview) / Cancel
        void OnSlotClick(EquipSlot slot)
        {
            UnitData unit = Selected;
            if (unit == null || PartyEquipment.Get(unit, slot) == null) return;
            RectTransform anchor = characterPanel != null && characterPanel.SlotRects.TryGetValue(slot, out RectTransform r) ? r : null;
            var before = CharacterPanelUI.Stats.Of(unit);
            PartyEquipment.PreviewUnequip(unit, slot); PartyEquipmentPreviewOn = true;
            if (characterPanel != null) characterPanel.DisplayCompare(unit, before);
            OpenPopup(anchor, "", new List<ItemActionPopup.Option>
            {
                new ItemActionPopup.Option { label = UnequipWord.Current, enabled = true, action = () =>
                    { PartyEquipment.EndPreview(); PartyEquipmentPreviewOn = false;
                      if (PartyEquipment.Unequip(unit, slot)) RefreshAfterEquip();
                      else { if (characterPanel != null) characterPanel.Display(unit); OpenPopup(anchor, BagFull.Current, new List<ItemActionPopup.Option> { new ItemActionPopup.Option { label = CancelWord.Current, enabled = true, action = ClosePopup } }); } } },
                new ItemActionPopup.Option { label = CancelWord.Current, enabled = true, action = ClosePopup },
            });
        }

        void OpenPopup(RectTransform anchor, string note, List<ItemActionPopup.Option> options)
        {
            _popupFrame = Time.frameCount;                       // the E that opened it does not also confirm
            if (inventoryGrid != null && inventoryGrid.tooltip != null) inventoryGrid.tooltip.Hide();
            Popup().Open(anchor, note, options);
        }

        static string Reach(int a, int b) => a == b ? a.ToString() : a + "~" + b;

        RectTransform CellRect(InventoryStack stack)
        {
            if (inventoryGrid != null)
                foreach (var c in inventoryGrid.Slots) if (c != null && c.Stack == stack) return (RectTransform)c.transform;
            return null;
        }

        void RefreshAfterEquip()
        {
            if (characterPanel != null) characterPanel.Display(Selected);
            if (_squadIndex < _rows.Count)
            {
                SquadListItemUI row = _rows[_squadIndex];
                row.Bind(Selected);                                                  // HP may have changed
                int idx = _squadIndex;
                if (row.selectButton != null) row.selectButton.onClick.AddListener(() => SelectSquad(idx));
                row.SetSelected(true);
            }
            if (inventoryGrid != null && inventoryGrid.tooltip != null) inventoryGrid.tooltip.Hide();
        }

        // ------------------------------------------------------------------ inventory

        void RefreshInventory()
        {
            if (inventoryGrid == null) return;
            // the bag of the character selected on the left (PartyInventory.Capacity slots each)
            var stacks = new List<InventoryStack>();
            if (Selected != null)
                foreach (PartyInventory.Entry e in PartyInventory.ItemsOf(Selected))
                    stacks.Add(new InventoryStack { item = ItemFor(e.itemName), quantity = e.quantity });
            inventoryGrid.defaultSlots = PartyInventory.Capacity;
            inventoryGrid.Populate(stacks);
            if (inventoryGrid.Slots.Count == 0)
                Debug.LogWarning("[InGameMenu] The inventory grid made no cells: give its InventoryGridUI the Background / Item / Empty prefabs and Default Slots > 0.", inventoryGrid);
            if (_open) UpdateFocusVisual();       // the cells were rebuilt: put the glow back on the focused one
        }

        // the grid shows ItemData: one is made (once) for each database item that is in the inventory
        ItemData ItemFor(string itemName)
        {
            if (_itemCache.TryGetValue(itemName, out ItemData cached)) return cached;
            DbItem db = ItemDatabase.Find(itemDatabase, itemName);
            var item = ScriptableObject.CreateInstance<ItemData>();
            item.name = itemName;
            item.itemId = itemName;
            item.displayName = db != null ? db.name : itemName;
            item.description = db != null ? db.description : "";
            item.icon = db != null ? ItemIcons.Get(db, defaultItemIcon) : defaultItemIcon;
            item.category = ItemCategory.Material;
            if (PartyEquipment.TryGetSlot(db, out EquipSlot es))
                item.category = es == EquipSlot.Weapon ? ItemCategory.Weapon : es == EquipSlot.Accessory ? ItemCategory.Accessory : ItemCategory.Armor;
            else if (db != null && db.IsUsable)
            {
                item.category = ItemCategory.Consumable;
                item.description = (item.description ?? "") + "\n\n<i>" + BattleOnly.Current + "</i>";   // cannot be used from this menu
            }
            item.rarity = ItemRarity.Common;
            item.isStackable = true;
            item.maxStack = 999;
            if (db != null)
            {
                item.strBonus = db.bonusAttack; item.magBonus = db.bonusMagic; item.dexBonus = db.bonusDexterity;
                item.defBonus = db.bonusDefense; item.resBonus = db.bonusResistance;
            }
            _itemCache[itemName] = item;
            return item;
        }

        void OnDestroy()
        {
            foreach (var it in _itemCache.Values) if (it != null) Destroy(it);
        }

#if UNITY_EDITOR
        const string DefaultDatabase = "Assets/Data/items.srpg.json";
        const string PlayerFolder = "Assets/Data/Units/PlayerCharacters";

        void Reset() { AutoFill(); }
        void OnValidate() { AutoFill(); }

        void AutoFill()
        {
            if (itemDatabase == null) itemDatabase = UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>(DefaultDatabase);
            if (squad != null && squad.Count == 0 && UnityEditor.AssetDatabase.IsValidFolder(PlayerFolder))
                foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:UnitData", new[] { PlayerFolder }))
                    squad.Add(UnityEditor.AssetDatabase.LoadAssetAtPath<UnitData>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid)));
        }
#endif
    }
}
