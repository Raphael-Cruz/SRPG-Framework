using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using InGameMenu.Data;

namespace InGameMenu.UI
{
    /// <summary>
    /// The inventory grid, inside the inventory's ScrollRect:
    ///   - every cell is a "Background" prefab (MenuItemSlotBackground);
    ///   - a cell with an item gets the "Item" prefab (slotItem: icon + quantity) inside it - one cell per KIND of item,
    ///     10 potions = one potion cell showing 10;
    ///   - a cell without an item gets the "Empty" prefab (slotDefault);
    ///   - there are always at least 'Default Slots' cells (35); with more kinds of items than that, one cell more per item.
    /// The cells fill the rows left to right (horizontal), with a GridLayoutGroup on the ScrollRect's Content
    /// (added with 'Columns' columns if the Content has none).
    /// </summary>
    public class InventoryGridUI : MonoBehaviour
    {
        [Header("Where")]
        [Tooltip("The inventory's ScrollRect. Empty = found on this object or above/below it.")]
        public ScrollRect scroll;
        [Tooltip("Where the cells go. Empty = the ScrollRect's Content (or this object).")]
        public RectTransform content;

        [Header("Prefabs")]
        [Tooltip("MenuItemSlotBackground: every cell.")]
        public GameObject backgroundPrefab;
        [Tooltip("slotItem: put inside a cell that holds an item (icon + quantity).")]
        public InventorySlotUI itemPrefab;
        [Tooltip("slotDefault: put inside a cell that holds nothing.")]
        public GameObject emptyPrefab;

        [Header("Size")]
        public int defaultSlots = 35;
        [Tooltip("Columns of the grid (used only when the Content has no GridLayoutGroup of its own).")]
        public int columns = 5;
        public float cellSpacing = 6f;
        public TMPro.TMP_Text capacityText;

        [Header("Tooltip")]
        public ItemTooltipUI tooltip;

        private readonly List<InventoryCell> _cells = new List<InventoryCell>();

        /// <summary>The cells of the grid, in order (for keyboard navigation).</summary>
        public IReadOnlyList<InventoryCell> Slots => _cells;

        /// <summary>A cell holding an item was clicked.</summary>
        public System.Action<InventoryStack> onSlotClick;

        // where the cells go: the assigned Content, else the Content of the inventory's ScrollRect
        // (the ScrollRect inside this panel first; its "Content" child when the ScrollRect's field is empty)
        RectTransform Content()
        {
            if (content != null) return content;
            if (scroll == null) scroll = GetComponentInChildren<ScrollRect>(true);
            if (scroll == null) scroll = GetComponentInParent<ScrollRect>();
            if (scroll != null)
            {
                content = scroll.content;
                if (content == null)
                    foreach (RectTransform t in scroll.GetComponentsInChildren<RectTransform>(true))
                        if (t.name == "Content") { content = t; break; }
                if (content != null && scroll.content == null) scroll.content = content;
            }
            if (content == null)
            {
                Debug.LogWarning("[Inventory] No ScrollRect / Content found for the inventory grid: the cells go on " + name + ". " +
                                 "Drag the ScrollRect's Content into the 'Content' field of InventoryGridUI.", this);
                content = (RectTransform)transform;
            }
            return content;
        }

        public void Populate(List<InventoryStack> stacks)
        {
            RectTransform box = Content();
            foreach (var c in _cells) if (c != null) { c.gameObject.SetActive(false); Destroy(c.gameObject); }   // out of the layout now
            if (_cells.Count == 0)
                foreach (Transform t in box) if (t.GetComponent<InventoryCell>() == null) t.gameObject.SetActive(false);   // cells placed by hand: hidden
            _cells.Clear();
            if (backgroundPrefab == null) { Debug.LogWarning("[Inventory] Give the InventoryGridUI its Background Prefab (MenuItemSlotBackground).", this); return; }
            EnsureGrid(box);

            int count = Mathf.Max(defaultSlots, stacks.Count);
            for (int i = 0; i < count; i++)
            {
                GameObject bg = Instantiate(backgroundPrefab, box);
                bg.SetActive(true);
                var cell = bg.AddComponent<InventoryCell>();
                InventoryStack stack = i < stacks.Count ? stacks[i] : null;
                cell.Stack = stack;

                if (stack != null && stack.item != null && itemPrefab != null)
                {
                    InventorySlotUI item = Instantiate(itemPrefab, bg.transform);
                    Fill(item.transform);
                    item.SetStack(stack);                                    // icon + quantity (shown when more than 1)
                    item.onHoverEnter = (st, src) => { if (tooltip != null) tooltip.Show(st.item, src.transform as RectTransform); };
                    item.onHoverExit = () => { if (tooltip != null) tooltip.Hide(); };
                    item.onClick = st => onSlotClick?.Invoke(st);
                }
                else if (emptyPrefab != null)
                {
                    Fill(Instantiate(emptyPrefab, bg.transform).transform);
                }
                _cells.Add(cell);
            }

            if (capacityText != null) capacityText.text = $"{stacks.Count} / {count}";
        }

        // the item / empty picture covers its cell
        static void Fill(Transform t)
        {
            var rt = t as RectTransform; if (rt == null) return;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            rt.localScale = Vector3.one;
        }

        // rows filled left to right; the Content grows downwards so the ScrollRect can scroll
        void EnsureGrid(RectTransform box)
        {
            var grid = box.GetComponent<GridLayoutGroup>();
            if (grid == null)
            {
                grid = box.gameObject.AddComponent<GridLayoutGroup>();
                var size = ((RectTransform)backgroundPrefab.transform).rect.size;
                grid.cellSize = size.x > 1f && size.y > 1f ? size : new Vector2(76f, 76f);
                grid.spacing = new Vector2(cellSpacing, cellSpacing);
                grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                grid.constraintCount = Mathf.Max(1, columns);
                grid.childAlignment = TextAnchor.UpperCenter;
            }
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            if (box.GetComponent<ContentSizeFitter>() == null && scroll != null && box == scroll.content)
                box.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        /// <summary>Scrolls so that the cell is visible (keyboard navigation).</summary>
        public void EnsureVisible(int index)
        {
            if (scroll == null || scroll.viewport == null || index < 0 || index >= _cells.Count) return;
            Canvas.ForceUpdateCanvases();
            var cell = (RectTransform)_cells[index].transform;
            RectTransform view = scroll.viewport, box = Content();
            Vector3[] c = new Vector3[4], v = new Vector3[4];
            cell.GetWorldCorners(c); view.GetWorldCorners(v);
            float shift = 0f;
            if (c[1].y > v[1].y) shift = c[1].y - v[1].y;            // above the window: move the content down
            else if (c[0].y < v[0].y) shift = c[0].y - v[0].y;       // below: move it up
            if (Mathf.Abs(shift) > 0.01f)
                box.position -= new Vector3(0f, shift, 0f);
        }
    }
}
