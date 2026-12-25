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
            if (_open && Time.frameCount != _openFrame && JournalPanelUI.Available)
            {
                // J / Select inside the menu: to the journal, or out of it; F / Y in the journal: the analysis page, or back from it
                bool journal = (kb != null && kb.jKey.wasPressedThisFrame) || (pad != null && pad.selectButton.wasPressedThisFrame);
                if (journal && !_trading && (_popup == null || !_popup.IsOpen)) { if (JournalShown) Close(); else GoToTab(manager.FindTab(journalTab)); return; }
                bool connect = (kb != null && kb.fKey.wasPressedThisFrame) || (pad != null && pad.buttonNorth.wasPressedThisFrame);
                if (connect && JournalShown) { journalPanel.ToggleAnalysis(); return; }
            }
            if (!_open || Time.frameCount == _openFrame || _rows.Count == 0) return;

            Vector2Int d = ReadDirection(kb, pad);
            bool confirm = (kb != null && kb.eKey.wasPressedThisFrame) || (pad != null && pad.buttonSouth.wasPressedThisFrame);
            if (SystemShown) { systemPanel.Tick(d, confirm); return; }      // the SYSTEM tab has the keys
            if (BagShown) { bagPanel.Tick(d, confirm); return; }            // the BAG tab has the keys
            if (JournalShown) { journalPanel.Tick(d, confirm); return; }    // the JOURNAL tab has the keys
            if (_popup != null && _popup.IsOpen)
            {
                if (d.y != 0) _popup.Move(-d.y);
                if (confirm && Time.frameCount != _popupFrame) _popup.Confirm();
                return;
            }
            if (_trading) { if (Time.frameCount != _tradeFrame) TradeInput(d, confirm); return; }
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
            if (inventoryGrid != null && inventoryGrid.tooltip != null) inventoryGrid.tooltip.Hide();   // the details field shows the item now
            ShowDetails();
        }

        // ------------------------------------------------------------------ the description field (ItemDetailsUI)

        [Header("SYSTEM tab")]
        [Tooltip("The SYSTEM tab's panel (settings, main menu, quit). Empty = found under the menu.")]
        public SystemPanelUI systemPanel;
        bool SystemShown => systemPanel != null && systemPanel.gameObject.activeInHierarchy;

        [Header("BAG tab")]
        [Tooltip("The BAG tab's panel (key items: quest items, collectibles). Empty = found under the menu.")]
        public BagPanelUI bagPanel;
        bool BagShown => bagPanel != null && bagPanel.gameObject.activeInHierarchy;

        [Header("JOURNAL tab (only while the player is Gunnar in Jernborough)")]
        [Tooltip("Gunnar's investigation journal. Empty = found under the menu.")]
        public JournalPanelUI journalPanel;
        public string journalTab = "JOURNAL";
        [Tooltip("Width of every tab button while the JOURNAL tab is there (one more tab in the same bar).")]
        public float tabWidthWithJournal = 114f;
        bool JournalShown => journalPanel != null && journalPanel.gameObject.activeInHierarchy;

        [Header("Item details (description field in the inventory frame)")]
        [Tooltip("The description field. Empty = found under the menu.")]
        public ItemDetailsUI itemDetails;

        TextAsset Db => Selected != null && Selected.ItemDatabaseFile != null ? Selected.ItemDatabaseFile : itemDatabase;

        // the item under the selector: a bag cell, or a worn slot of the character panel
        void ShowDetails()
        {
            if (itemDetails == null || _trading) return;
            if (_area == Area.Inventory && inventoryGrid != null && _invIndex < inventoryGrid.Slots.Count)
            {
                InventoryStack st = inventoryGrid.Slots[_invIndex].Stack;
                DbItem it = st != null && st.item != null ? ItemDatabase.Find(Db, st.item.itemId) : null;
                if (it != null) { itemDetails.Show(it); return; }
            }
            else if (_area == Area.Character && Selected != null)
            {
                var cols = CharacterColumns();
                if (_charCol < cols.Count && _charRow < cols[_charCol].Count)
                {
                    DbItem worn = PartyEquipment.Get(Selected, cols[_charCol][_charRow]);
                    if (worn != null) { itemDetails.Show(worn, true); return; }
                }
            }
            itemDetails.Clear();
        }

        public void Open()
        {
            if (_open || menuRoot == null) return;
            if (UIFocus.AnyOpen) return;                                                     // the shop is open
            if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive) return;
            if (!MenuAllowed()) return;

            _open = true;
            menuRoot.SetActive(true);
            PlayTransition(true);
            if (inventoryGrid == null) inventoryGrid = menuRoot.GetComponentInChildren<InventoryGridUI>(true);
            if (characterPanel == null) characterPanel = menuRoot.GetComponentInChildren<CharacterPanelUI>(true);
            if (itemDetails == null) itemDetails = menuRoot.GetComponentInChildren<ItemDetailsUI>(true);
            if (systemPanel == null) systemPanel = menuRoot.GetComponentInChildren<SystemPanelUI>(true);
            if (bagPanel == null) bagPanel = menuRoot.GetComponentInChildren<BagPanelUI>(true);
            if (journalPanel == null) journalPanel = menuRoot.GetComponentInChildren<JournalPanelUI>(true);
            _trading = false;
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
            LocalizeTabs();
            LocalizationManager.OnLanguageChanged -= OnLanguage; LocalizationManager.OnLanguageChanged += OnLanguage;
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

        /// <summary>Opens the menu straight on Gunnar's journal (J / Select), on this evidence if one is given.
        /// False when it cannot open now (not Gunnar in Jernborough, a dialogue, a black screen...).</summary>
        public static bool OpenJournal(ClueData on = null)
        {
            if (!JournalPanelUI.Available) return false;
            var c = Object.FindAnyObjectByType<InGameMenuController>();
            int tab = c != null && c.manager != null ? c.manager.FindTab(c.journalTab) : -1;
            if (tab < 0) return false;
            c.Open();
            if (!c._open) return false;
            c.GoToTab(tab);
            if (on != null && c.journalPanel != null) c.journalPanel.Show(on);
            return true;
        }

        /// <summary>The menu opens only while the player walks freely in an exploration district (the city's districts,
        /// the War Room): not in a battle, a cutscene, a scene visit (the mayor's office), a black / loading screen.</summary>
        public static bool MenuAllowed()
        {
            if (BattleManager.Instance != null) return false;                                  // a battle is loaded
            if (SceneVisit.Busy || SceneFader.IsCovering || LoadingScreen.IsShowing) return false;
            if (QuestCodexUI.IsOpen) return false;
            ExplorationDistrict d = ExplorationDistrict.Current;
            if (d == null || !d.isActiveAndEnabled) return false;                              // not in an exploration map
            PlayerController player = Object.FindAnyObjectByType<PlayerController>();
            return player != null && player.isActiveAndEnabled;                                // cutscenes freeze the player
        }

        public void Close()
        {
            if (!_open) return;
            _open = false;
            PartyInventory.Changed -= RefreshInventory;
            PlayerWallet.OnChanged -= OnGold;
            PartyJoin.Changed -= OnPartyChanged;
            LocalizationManager.OnLanguageChanged -= OnLanguage;
            if (characterPanel != null) characterPanel.SlotClicked -= OnSlotClick;
            if (InputManager.Instance != null) InputManager.Instance.CancelPressed -= OnCancel;
            ClosePopup();
            if (_trading) EndTrade();
            if (inventoryGrid != null && inventoryGrid.tooltip != null) inventoryGrid.tooltip.Hide();
            if (_focusGlow != null) { _focusGlow.transform.SetParent(transform, false); _focusGlow.enabled = false; }
            if (menuRoot != null) { if (isActiveAndEnabled && animateOpenClose) PlayTransition(false); else menuRoot.SetActive(false); }
            UIFocus.Pop(this);
        }

        void OnDisable() { if (_open) Close(); if (_transition != null) { _transition = null; if (menuRoot != null && !_open) menuRoot.SetActive(false); } }

        // ------------------------------------------------------------------ open / close transition
        // Fade + a small scale/slide (eased), in real time. Untick 'Animate Open Close' to get the old instant on/off.

        [Header("Open / close transition")]
        public bool animateOpenClose = true;
        [Min(0.01f)] public float openSeconds = 0.22f;
        [Min(0.01f)] public float closeSeconds = 0.16f;
        [Tooltip("Scale the menu starts from when opening (and goes to when closing).")]
        [Range(0.8f, 1f)] public float fromScale = 0.965f;
        [Tooltip("Pixels the menu rises while opening.")]
        public float slide = 18f;

        Coroutine _transition;
        Vector3 _rootScale = Vector3.one;
        Vector2 _rootPos;
        bool _rootCaptured;

        void PlayTransition(bool opening)
        {
            if (menuRoot == null) return;
            var rt = menuRoot.transform as RectTransform;
            if (!_rootCaptured && rt != null) { _rootScale = rt.localScale; _rootPos = rt.anchoredPosition; _rootCaptured = true; }
            if (_transition != null) { StopCoroutine(_transition); _transition = null; }
            var group = menuRoot.GetComponent<CanvasGroup>();
            if (!animateOpenClose || !isActiveAndEnabled)
            {
                if (group != null) group.alpha = 1f;
                if (rt != null) { rt.localScale = _rootScale; rt.anchoredPosition = _rootPos; }
                if (!opening) menuRoot.SetActive(false);
                return;
            }
            if (group == null) group = menuRoot.AddComponent<CanvasGroup>();
            _transition = StartCoroutine(Transition(opening, group, rt));
        }

        System.Collections.IEnumerator Transition(bool opening, CanvasGroup group, RectTransform rt)
        {
            float dur = opening ? openSeconds : closeSeconds;
            float from = group.alpha;                              // a close in the middle of an open starts from where it is
            if (opening && from >= 0.999f) from = 0f;
            float k0 = opening ? from : 1f - from;
            for (float t = k0 * dur; t < dur; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(t / dur);
                float e = opening ? 1f - Mathf.Pow(1f - k, 3f) : k * k;          // ease-out in, ease-in out
                float a = opening ? e : 1f - e;
                group.alpha = a;
                if (rt != null)
                {
                    rt.localScale = _rootScale * Mathf.Lerp(fromScale, 1f, a);
                    rt.anchoredPosition = _rootPos + new Vector2(0f, -slide * (1f - a));
                }
                yield return null;
            }
            group.alpha = opening ? 1f : 0f;
            if (rt != null) { rt.localScale = _rootScale; rt.anchoredPosition = _rootPos; }
            if (!opening) { menuRoot.SetActive(false); group.alpha = 1f; }
            _transition = null;
        }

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
            // the place names fit their boxes on one line (long district names, translations)
            foreach (var t in new[] { locationTitle, locationSubtitle })
                if (t != null) { TextFit.Auto(t, 0.4f); t.textWrappingMode = TMPro.TextWrappingModes.NoWrap; t.overflowMode = TMPro.TextOverflowModes.Ellipsis; }
        }

        // the tab names in the current language
        static readonly Dictionary<string, LocalizedText> TabNames = new Dictionary<string, LocalizedText>(System.StringComparer.OrdinalIgnoreCase)
        {
            { "CLASS", new LocalizedText("CLASS", "CLASSE") }, { "SQUAD", new LocalizedText("SQUAD", "GRUPO") },
            { "INVENTORY", new LocalizedText("INVENTORY", "INVENTÁRIO") }, { "CODEX", new LocalizedText("CODEX", "CÓDICE") },
            { "SYSTEM", new LocalizedText("SYSTEM", "SISTEMA") }, { "MAP", new LocalizedText("MAP", "MAPA") },
            { "BAG", new LocalizedText("BAG", "BOLSA") }, { "JOURNAL", new LocalizedText("JOURNAL", "DIÁRIO") },
        };

        // the language was changed in the SYSTEM tab: the header and the tab names follow at once
        void OnLanguage(GameLanguage l) { if (_open) { RefreshHeader(); LocalizeTabs(); } }

        void LocalizeTabs()
        {
            if (manager == null) return;
            foreach (var tab in manager.tabs)
            {
                if (tab == null || tab.tabButton == null || !TabNames.TryGetValue(tab.tabName.Trim(), out LocalizedText n)) continue;
                var l = tab.tabButton.GetComponentInChildren<TMPro.TMP_Text>(true);
                if (l != null) { l.text = n.Current; TextFit.Auto(l, 0.5f); l.textWrappingMode = TMPro.TextWrappingModes.NoWrap; }
            }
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
            if (_trading) { if (_tradeIndex == i) DoTrade(); else { _tradeIndex = i; PaintTrade(); } return; }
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
        static readonly LocalizedText TradeWord = new LocalizedText("Trade", "Trocar");
        static readonly LocalizedText StoreWord = new LocalizedText("Store", "Guardar");
        static readonly LocalizedText HintEquip = new LocalizedText("Wear it now", "Usar agora");
        static readonly LocalizedText HintTrade = new LocalizedText("Give it to another character", "Dar a outro personagem");
        static readonly LocalizedText HintStore = new LocalizedText("Send it to the War Room chest", "Enviar ao baú do War Room");
        static readonly LocalizedText HintUnequip = new LocalizedText("Back to {0}'s bag", "Volta para a bolsa de {0}");
        static readonly LocalizedText TradeTo = new LocalizedText("Give it to: {0}", "Dar para: {0}");
        static readonly LocalizedText TradeHow = new LocalizedText("Choose who gets it.", "Escolha quem vai receber.");
        static readonly LocalizedText TradeSelf = new LocalizedText("(choose another character)", "(escolha outro personagem)");
        static readonly LocalizedText Traded = new LocalizedText("{0} given to {1}.", "{0} entregue a {1}.");
        static readonly LocalizedText TradeFull = new LocalizedText("{0}'s bag is full.", "A bolsa de {0} está cheia.");
        static readonly LocalizedText Stored = new LocalizedText("{0} sent to the War Room chest.", "{0} enviado ao baú do War Room.");
        static readonly LocalizedText EquippedMsg = new LocalizedText("{0} equipped.", "{0} equipado.");
        static readonly LocalizedText UnequippedMsg = new LocalizedText("{0} back in the bag.", "{0} de volta na bolsa.");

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
        public List<string> usableTabs = new List<string> { "INVENTORY", "BAG", "CODEX", "SYSTEM" };
        [Tooltip("Name of the tab that shows the quest codex.")]
        public string codexTab = "CODEX";
        static readonly LocalizedText CodexTitle = new LocalizedText("QUESTS", "MISSÕES");
        Button _codexButton;

        bool Usable(int i) => manager != null && i >= 0 && i < manager.tabs.Count && (i != manager.FindTab(journalTab) || JournalPanelUI.Available) && usableTabs.Exists(n => string.Equals(n, manager.tabs[i].tabName, System.StringComparison.OrdinalIgnoreCase));

        void ApplyUsableTabs()
        {
            for (int i = 0; i < manager.tabs.Count; i++)
                if (manager.tabs[i].tabButton != null) manager.tabs[i].tabButton.interactable = Usable(i);
            ShowJournalTab(JournalPanelUI.Available);
            int c = manager.FindTab(codexTab);
            if (c >= 0 && manager.tabs[c].tabButton != null && _codexButton != manager.tabs[c].tabButton)
            {
                _codexButton = manager.tabs[c].tabButton;
                _codexButton.onClick.AddListener(OpenCodex);
            }
        }

        // The JOURNAL tab is there only while the player is Gunnar in Jernborough; the other buttons get narrower to
        // make room for it, and their own width back when it goes.
        readonly Dictionary<RectTransform, float> _tabWidths = new Dictionary<RectTransform, float>();
        void ShowJournalTab(bool on)
        {
            int j = manager.FindTab(journalTab);
            if (j < 0 || manager.tabs[j].tabButton == null) return;
            GameObject button = manager.tabs[j].tabButton.gameObject;
            if (button.activeSelf != on) button.SetActive(on);
            foreach (var tab in manager.tabs)
            {
                if (tab.tabButton == null) continue;
                var r = (RectTransform)tab.tabButton.transform;
                if (!_tabWidths.TryGetValue(r, out float own)) _tabWidths[r] = own = r.sizeDelta.x;
                float w = on ? Mathf.Min(own, tabWidthWithJournal) : own;
                if (!Mathf.Approximately(r.sizeDelta.x, w)) r.sizeDelta = new Vector2(w, r.sizeDelta.y);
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
            if (_trading) { UiSounds.Cancel(); EndTrade(); return; }
            if (SystemShown && systemPanel.Back()) return;                  // options -> categories
            if (BagShown && bagPanel.Back()) return;                        // grid -> categories
            if (JournalShown && journalPanel.Back()) return;                // picture -> list
            Close();
        }

        void ClosePopup()
        {
            if (_popup != null) _popup.Close();
            if (PartyEquipmentPreviewOn) { PartyEquipment.EndPreview(); PartyEquipmentPreviewOn = false; if (characterPanel != null && Selected != null) characterPanel.Display(Selected); }
        }
        bool PartyEquipmentPreviewOn;

        // E / click on an inventory item: Equip (with a preview of the stats) / Trade / Store / Cancel
        void OnInventoryClick(InventoryStack stack)
        {
            if (stack == null || stack.item == null || Selected == null) return;
            DbItem item = ItemDatabase.Find(Db, stack.item.itemId);
            if (item == null) return;
            RectTransform anchor = CellRect(stack);
            UnitData unit = Selected;
            var notes = new List<string>();
            var options = new List<ItemActionPopup.Option>();

            if (PartyEquipment.TryGetSlot(item, out _))
            {
                // the note: what comes off, and how the weapon changes
                foreach (DbItem off in PartyEquipment.WouldRemove(unit, item.name)) notes.Add(ReplacesWord.Current + " " + off.DisplayName);
                int dMin0 = unit.WeaponDamageMin, dMax0 = unit.WeaponDamageMax, rMin0 = unit.MinAttackRange, rMax0 = unit.MaxAttackRange;
                var before = CharacterPanelUI.Stats.Of(unit);
                PartyEquipment.PreviewEquip(unit, item.name); PartyEquipmentPreviewOn = true;
                if (characterPanel != null) characterPanel.DisplayCompare(unit, before);
                if (unit.WeaponDamageMin != dMin0 || unit.WeaponDamageMax != dMax0)
                    notes.Add(DamageWord.Current + " " + dMin0 + "~" + dMax0 + " → " + unit.WeaponDamageMin + "~" + unit.WeaponDamageMax);
                if (unit.MinAttackRange != rMin0 || unit.MaxAttackRange != rMax0)
                    notes.Add(ReachWord.Current + " " + Reach(rMin0, rMax0) + " → " + Reach(unit.MinAttackRange, unit.MaxAttackRange));
                options.Add(new ItemActionPopup.Option { label = EquipWord.Current, hint = HintEquip.Current, enabled = PartyEquipment.CanEquip(unit, item), action = () =>
                    {
                        EndEquipPreview();
                        if (PartyEquipment.Equip(unit, item.name)) { RefreshAfterEquip(); if (itemDetails != null) itemDetails.Message(string.Format(EquippedMsg.Current, item.DisplayName)); }
                    } });
            }
            else if (item.IsUsable) notes.Add(BattleOnly.Current);

            options.Add(new ItemActionPopup.Option { label = TradeWord.Current, hint = HintTrade.Current, enabled = _rows.Count > 1, action = () => { EndEquipPreview(); StartTrade(item, unit); } });
            options.Add(new ItemActionPopup.Option { label = StoreWord.Current, hint = HintStore.Current, enabled = true, action = () => { EndEquipPreview(); Store(item, unit); } });
            options.Add(new ItemActionPopup.Option { label = CancelWord.Current, enabled = true, action = ClosePopup });
            OpenPopup(anchor, null, null, options);   // only the buttons (the character panel shows the stat change)
        }

        void EndEquipPreview()
        {
            if (!PartyEquipmentPreviewOn) return;
            PartyEquipment.EndPreview(); PartyEquipmentPreviewOn = false;
            if (characterPanel != null && Selected != null) characterPanel.Display(Selected);
        }

        // E / click on a slot of the character: Unequip / Cancel (the item stays in its slot until Unequip is chosen)
        void OnSlotClick(EquipSlot slot)
        {
            UnitData unit = Selected;
            DbItem worn = unit != null ? PartyEquipment.Get(unit, slot) : null;
            if (worn == null) return;
            RectTransform anchor = characterPanel != null && characterPanel.SlotRects.TryGetValue(slot, out RectTransform r) ? r : null;
            OpenPopup(anchor, null, null, new List<ItemActionPopup.Option>
            {
                new ItemActionPopup.Option { label = UnequipWord.Current, hint = string.Format(HintUnequip.Current, unit.UnitName), enabled = true, action = () =>
                    {
                        if (PartyEquipment.Unequip(unit, slot)) { RefreshAfterEquip(); if (itemDetails != null) itemDetails.Message(string.Format(UnequippedMsg.Current, worn.DisplayName)); }
                        else { UiSounds.Cancel(); if (itemDetails != null) itemDetails.Message(BagFull.Current, false); }
                    } },
                new ItemActionPopup.Option { label = CancelWord.Current, enabled = true, action = ClosePopup },
            });
        }

        // ------------------------------------------------------------------ store: the item goes to the War Room chest

        void Store(DbItem item, UnitData from)
        {
            string owner = PartyInventory.Key(from);
            int n = PartyStorage.Deposit(owner, item.name, PartyInventory.Count(owner, item.name));
            if (n > 0) { if (itemDetails != null) itemDetails.Message(string.Format(Stored.Current, (n > 1 ? n + "x " : "") + item.DisplayName)); }
            else UiSounds.Cancel();
            ClampInventoryFocus();
        }

        // ------------------------------------------------------------------ trade: the selector goes to the squad list

        bool _trading;
        int _tradeIndex, _tradeFrame;
        DbItem _tradeItem;
        UnitData _tradeFrom;

        void StartTrade(DbItem item, UnitData from)
        {
            if (_rows.Count < 2) return;
            _trading = true; _tradeItem = item; _tradeFrom = from; _tradeFrame = Time.frameCount;
            _tradeIndex = (_squadIndex + 1) % _rows.Count;
            if (_focusGlow != null) _focusGlow.enabled = false;
            PaintTrade();
        }

        void PaintTrade()
        {
            for (int k = 0; k < _rows.Count; k++) _rows[k].SetSelected(k == _tradeIndex);
            UnitData to = _tradeIndex < _rowUnits.Count ? _rowUnits[_tradeIndex] : null;
            string who = to == null ? "" : to == _tradeFrom ? TradeSelf.Current : to.UnitName;
            if (itemDetails != null) { itemDetails.Show(_tradeItem, false, string.Format(TradeTo.Current, who)); itemDetails.Prompt(TradeHow.Current); }
        }

        void TradeInput(Vector2Int d, bool confirm)
        {
            if (d.y != 0)
            {
                int to = Mathf.Clamp(_tradeIndex - d.y, 0, _rows.Count - 1);
                if (to != _tradeIndex) { _tradeIndex = to; UiSounds.UpDown(); PaintTrade(); }
            }
            if (confirm) DoTrade();
        }

        void DoTrade()
        {
            UnitData to = _tradeIndex < _rowUnits.Count ? _rowUnits[_tradeIndex] : null;
            if (to == null || to == _tradeFrom) { UiSounds.Cancel(); return; }
            string from = PartyInventory.Key(_tradeFrom), dest = PartyInventory.Key(to);
            int n = Mathf.Min(PartyInventory.Count(from, _tradeItem.name), PartyInventory.RoomFor(dest, _tradeItem.name));
            if (n <= 0) { UiSounds.Cancel(); if (itemDetails != null) itemDetails.Message(string.Format(TradeFull.Current, to.UnitName), false); return; }
            DbItem item = _tradeItem;
            _trading = false;   // the bag change below refreshes the menu: no trade view any more
            PartyInventory.Remove(from, item.name, n);
            PartyInventory.TryAdd(dest, item.name, n);
            UiSounds.Confirm();
            EndTrade();
            if (itemDetails != null) itemDetails.Message(string.Format(Traded.Current, (n > 1 ? n + "x " : "") + item.DisplayName, to.UnitName));
        }

        void EndTrade()
        {
            _trading = false; _tradeItem = null;
            if (itemDetails != null) itemDetails.Prompt("");
            for (int k = 0; k < _rows.Count; k++) _rows[k].SetSelected(k == _squadIndex);
            ClampInventoryFocus();
        }

        void ClampInventoryFocus()
        {
            int count = inventoryGrid != null ? inventoryGrid.Slots.Count : 0;
            _invIndex = Mathf.Clamp(_invIndex, 0, Mathf.Max(0, count - 1));
            UpdateFocusVisual();
        }

        void OpenPopup(RectTransform anchor, string title, string note, List<ItemActionPopup.Option> options)
        {
            _popupFrame = Time.frameCount;                       // the E that opened it does not also confirm
            if (inventoryGrid != null && inventoryGrid.tooltip != null) inventoryGrid.tooltip.Hide();
            Popup().Open(anchor, title, note, options);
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
            ShowDetails();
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
            item.displayName = db != null ? db.DisplayName : itemName;
            item.description = db != null ? db.DisplayDescription : "";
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
