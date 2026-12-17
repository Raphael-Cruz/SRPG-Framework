using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InGameMenu.UI
{
    /// <summary>
    /// The in-game menu's BAG tab (BOLSA): the party's KEY ITEMS (KeyItemBag) - quest items and collectibles that are
    /// never used, worn or taken into battle. Left: the categories (All, Quest Items, Collectibles); middle: the items of
    /// the chosen category as a grid of icons; right: the selected item's picture, name, kind and description.
    /// Keys: W/S choose a category, E / D enter the grid, W/A/S/D move in it, A at the left edge or Q back.
    /// The look is the prefab Resources/UI/Menu/BagPanel (SRPG/UI/Build Bag Panel, made from the SYSTEM panel)
    /// placed in the menu; parts are found by name (see Bind).
    /// </summary>
    public class BagPanelUI : MonoBehaviour
    {
        public Sprite rowActive, rowIdle;
        public Color textOn = new Color(0.96f, 0.89f, 0.72f, 1f);
        public Color textOff = new Color(0.70f, 0.66f, 0.58f, 1f);
        public Color kindColor = new Color(0.80f, 0.60f, 0.33f, 1f);
        [Tooltip("Icons per row in the middle grid.")]
        public int columns = 4;

        static readonly LocalizedText TBag = new LocalizedText("BAG", "BOLSA");
        static readonly LocalizedText TDetails = new LocalizedText("DETAILS", "DETALHES");
        static readonly LocalizedText[] TCats =
        {
            new LocalizedText("ALL", "TODOS"),
            new LocalizedText("QUEST ITEMS", "ITENS DE MISSÃO"),
            new LocalizedText("COLLECTIBLES", "COLECIONÁVEIS"),
        };
        static readonly LocalizedText TKindQuest = new LocalizedText("Quest item", "Item de missão");
        static readonly LocalizedText TKindCollectible = new LocalizedText("Collectible", "Colecionável");
        static readonly LocalizedText TEmpty = new LocalizedText("Nothing here yet.", "Nada aqui ainda.");
        static readonly LocalizedText TEmptyDesc = new LocalizedText("Key items are kept here: things for quests, for people in the city, and curiosities found along the way. They cannot be used or equipped.",
                                                                     "Aqui ficam os itens-chave: coisas para missões, para pessoas da cidade e curiosidades achadas pelo caminho. Não podem ser usados nem equipados.");
        static readonly LocalizedText THint = new LocalizedText("[W/S] Category   [E] Look   [W/A/S/D] Move   [Q] Back", "[W/S] Categoria   [E] Ver   [W/A/S/D] Mover   [Q] Voltar");
        static readonly LocalizedText THintPad = new LocalizedText("[D-Pad] Choose / Move   [A] Look   [B] Back", "[D-Pad] Escolher / Mover   [A] Ver   [B] Voltar");

        readonly List<GameObject> _catRows = new List<GameObject>();
        readonly List<GameObject> _cells = new List<GameObject>();
        readonly List<KeyItemData> _shown = new List<KeyItemData>();
        readonly List<int> _qty = new List<int>();
        RectTransform _catList, _grid; ScrollRect _scroll;
        GameObject _catTpl, _cellTpl;
        TMP_Text _leftTitle, _midTitle, _rightTitle, _name, _kind, _desc, _hint, _empty;
        Image _bigIcon;
        int _cat, _sel = -1;
        bool _inGrid, _bound;

        T Part<T>(string path) where T : Component { Transform t = transform.Find(path); return t != null ? t.GetComponent<T>() : null; }

        void Bind()
        {
            if (_bound) return;
            _bound = true;
            _leftTitle = Part<TMP_Text>("Left/Title"); _midTitle = Part<TMP_Text>("Middle/Title"); _rightTitle = Part<TMP_Text>("Right/Title");
            _name = Part<TMP_Text>("Right/Name"); _kind = Part<TMP_Text>("Right/Kind"); _desc = Part<TMP_Text>("Right/Description");
            _hint = Part<TMP_Text>("Right/Hint"); _empty = Part<TMP_Text>("Middle/Empty");
            _bigIcon = Part<Image>("Right/Icon");
            _catList = Part<RectTransform>("Left/Categories");
            _scroll = Part<ScrollRect>("Middle/Items");
            _grid = Part<RectTransform>("Middle/Items/Viewport/Content");
            _catTpl = _catList != null ? _catList.Find("CategoryTemplate")?.gameObject : null;
            _cellTpl = _grid != null ? _grid.Find("CellTemplate")?.gameObject : null;
            foreach (var t in new[] { _catTpl, _cellTpl }) if (t != null) t.SetActive(false);
            LocalizationManager.OnLanguageChanged += OnLanguage;
            KeyItemBag.Changed += OnBagChanged;
        }

        void OnDestroy() { LocalizationManager.OnLanguageChanged -= OnLanguage; KeyItemBag.Changed -= OnBagChanged; }
        void OnLanguage(GameLanguage l) { if (isActiveAndEnabled) Rebuild(); }
        void OnBagChanged() { if (isActiveAndEnabled) { BuildGrid(); Paint(); } }

        void OnEnable() { Show(); }

        /// <summary>The tab opens on the category list.</summary>
        public void Show()
        {
            Bind();
            _inGrid = false; _sel = -1;
            _cat = Mathf.Clamp(_cat, 0, TCats.Length - 1);
            Rebuild();
        }

        void Rebuild()
        {
            if (_leftTitle != null) _leftTitle.text = TBag.Current;
            if (_rightTitle != null) _rightTitle.text = TDetails.Current;
            InputGlyphs.Bind(_hint, () => InputGlyphs.Pick(THint, THintPad));
            BuildCategories();
            BuildGrid();
            Paint();
        }

        // ------------------------------------------------------------------ building

        void BuildCategories()
        {
            foreach (var r in _catRows) if (r != null) Destroy(r);
            _catRows.Clear();
            if (_catTpl == null) return;
            for (int i = 0; i < TCats.Length; i++)
            {
                GameObject row = Instantiate(_catTpl, _catList);
                row.name = "Category " + i; row.SetActive(true);
                Set(row, "Label", TCats[i].Current);
                var gap = row.transform.Find("Gap"); if (gap != null) gap.gameObject.SetActive(false);
                int k = i;
                var b = row.GetComponent<Button>();
                if (b != null) b.onClick.AddListener(() => { if (_cat == k && !_inGrid) EnterGrid(); else { _cat = k; _inGrid = false; _sel = -1; UiSounds.UpDown(); BuildGrid(); Paint(); } });
                _catRows.Add(row);
            }
        }

        bool InCategory(KeyItemData d)
        {
            if (_cat == 1) return d != null && d.kind == KeyItemKind.Quest;
            if (_cat == 2) return d != null && d.kind == KeyItemKind.Collectible;
            return true;
        }

        void BuildGrid()
        {
            foreach (var c in _cells) if (c != null) Destroy(c);
            _cells.Clear(); _shown.Clear(); _qty.Clear();
            if (_midTitle != null) _midTitle.text = TCats[_cat].Current;
            foreach (KeyItemBag.Entry e in KeyItemBag.Items)
            {
                KeyItemData d = KeyItemBag.Find(e.id);
                if (!InCategory(d)) continue;
                _shown.Add(d); _qty.Add(e.quantity);
                if (_cellTpl == null) continue;
                GameObject cell = Instantiate(_cellTpl, _grid);
                cell.name = "Cell " + (d != null ? d.id : e.id); cell.SetActive(true);
                var icon = cell.transform.Find("Icon")?.GetComponent<Image>();
                if (icon != null) { icon.sprite = d != null ? d.Icon : null; icon.enabled = icon.sprite != null; icon.preserveAspect = true; }
                var count = cell.transform.Find("Count")?.GetComponent<TMP_Text>();
                if (count != null) { count.gameObject.SetActive(e.quantity > 1); count.text = "x" + e.quantity; }
                int k = _cells.Count;
                var b = cell.GetComponent<Button>();
                if (b != null) b.onClick.AddListener(() => { _inGrid = true; if (_sel != k) UiSounds.UpDown(); _sel = k; Paint(); });
                _cells.Add(cell);
            }
            if (_empty != null) { _empty.gameObject.SetActive(_shown.Count == 0); _empty.text = TEmpty.Current; }
            if (_sel >= _shown.Count) _sel = _shown.Count - 1;
            if (_shown.Count == 0) { _inGrid = false; _sel = -1; }
            if (_scroll != null) _scroll.verticalNormalizedPosition = 1f;
        }

        static void Set(GameObject row, string child, string text) { var t = row.transform.Find(child)?.GetComponent<TMP_Text>(); if (t != null) t.text = text; }

        // ------------------------------------------------------------------ painting

        void Paint()
        {
            for (int i = 0; i < _catRows.Count; i++)
            {
                bool on = i == _cat;
                var img = _catRows[i].GetComponent<Image>(); if (img != null && rowActive != null) img.sprite = on ? rowActive : rowIdle;
                var l = _catRows[i].transform.Find("Label")?.GetComponent<TMP_Text>(); if (l != null) l.color = on ? textOn : textOff;
                Glow(_catRows[i].transform, on && !_inGrid);
            }
            for (int i = 0; i < _cells.Count; i++) Glow(_cells[i].transform, _inGrid && i == _sel);

            // the details: the selected item, else the first of the category, else what the Bag is for
            int show = _inGrid && _sel >= 0 ? _sel : (_shown.Count > 0 ? 0 : -1);
            KeyItemData d = show >= 0 && show < _shown.Count ? _shown[show] : null;
            if (_bigIcon != null) { _bigIcon.sprite = d != null ? d.Icon : null; _bigIcon.enabled = _bigIcon.sprite != null; _bigIcon.preserveAspect = true; }
            if (_name != null) _name.text = d != null ? d.Name + (_qty[show] > 1 ? "  x" + _qty[show] : "") : "";
            if (_kind != null) { _kind.text = d == null ? "" : d.kind == KeyItemKind.Quest ? TKindQuest.Current : TKindCollectible.Current; _kind.color = kindColor; }
            if (_desc != null) _desc.text = d != null ? d.Description : TEmptyDesc.Current;
            KeepVisible();
        }

        static void Glow(Transform row, bool on) { var g = row.Find("Glow"); if (g != null && g.gameObject.activeSelf != on) g.gameObject.SetActive(on); }

        void KeepVisible()
        {
            if (_scroll == null || !_inGrid || _sel < 0 || _sel >= _cells.Count) return;
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_scroll.content);
            RectTransform content = _scroll.content, view = _scroll.viewport, cell = (RectTransform)_cells[_sel].transform;
            float overflow = content.rect.height - view.rect.height;
            if (overflow <= 0f) { content.anchoredPosition = new Vector2(content.anchoredPosition.x, 0f); return; }
            float top = -cell.anchoredPosition.y - cell.rect.height * (1f - cell.pivot.y), bottom = top + cell.rect.height;
            float y = content.anchoredPosition.y;
            if (top < y) y = top; else if (bottom > y + view.rect.height) y = bottom - view.rect.height;
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, Mathf.Clamp(y, 0f, overflow));
        }

        // ------------------------------------------------------------------ input (called by the menu)

        /// <summary>One frame of input while the tab is shown (d = W/S/A/D step, confirm = E).</summary>
        public void Tick(Vector2Int d, bool confirm)
        {
            if (!_inGrid)
            {
                if (d.y != 0)
                {
                    int to = Mathf.Clamp(_cat - d.y, 0, TCats.Length - 1);
                    if (to != _cat) { _cat = to; _sel = -1; UiSounds.UpDown(); BuildGrid(); Paint(); }
                }
                if (confirm || d.x > 0) EnterGrid();
                return;
            }
            if (d == Vector2Int.zero) return;
            int cols = Mathf.Max(1, columns);
            if (d.x < 0 && _sel % cols == 0) { Back(); return; }               // A at the left edge: back to the categories
            int next = _sel + d.x - d.y * cols;
            if (next < 0 || next >= _shown.Count) return;
            _sel = next; UiSounds.UpDown(); Paint();
        }

        void EnterGrid()
        {
            if (_shown.Count == 0) return;
            _inGrid = true; _sel = Mathf.Clamp(_sel, 0, _shown.Count - 1);
            UiSounds.Confirm();
            Paint();
        }

        /// <summary>Q / Esc: from the grid back to the categories (true); from the categories it is the menu's (false).</summary>
        public bool Back()
        {
            if (!_inGrid) return false;
            _inGrid = false;
            UiSounds.Cancel();
            Paint();
            return true;
        }
    }
}
