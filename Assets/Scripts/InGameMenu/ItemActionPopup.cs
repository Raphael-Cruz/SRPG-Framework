using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InGameMenu.UI
{
    /// <summary>
    /// The small action menu that opens next to an inventory item or an equipment slot (Equip / Trade / Store /
    /// Unequip / Cancel). W/S choose, E confirms, a click works too. The InGameMenuController drives it.
    /// The look is the prefab Resources/UI/Menu/ItemActionMenu (Tools > SRPG > UI > Build Menu Item Parts) - edit it
    /// freely; parts found by name: Panel, Panel/Title, Panel/Note, Panel/Option (template: Label, Hint).
    /// Without the prefab a plain panel is built in code.
    /// </summary>
    public class ItemActionPopup : MonoBehaviour
    {
        public struct Option { public string label; public string hint; public bool enabled; public Action action; }

        public Sprite buttonSprite, buttonGlowSprite;   // (kept for the old menu fields; the prefab has its own art)
        public Color textOn = new Color(1f, 0.92f, 0.70f, 1f);
        public Color textOff = new Color(0.72f, 0.66f, 0.56f, 1f);
        public Color disabledText = new Color(0.45f, 0.43f, 0.40f, 1f);
        public Color hintOn = new Color(0.20f, 0.12f, 0.05f, 1f);      // dark on the lit row
        public Color hintOff = new Color(0.62f, 0.58f, 0.52f, 0.8f);

        RectTransform _panel;
        TMP_Text _title, _note;
        GameObject _template;
        Sprite _rowOn, _rowOff;
        readonly List<Option> _options = new List<Option>();
        readonly List<GameObject> _rows = new List<GameObject>();
        int _index;

        public bool IsOpen => _panel != null && _panel.gameObject.activeSelf;

        public void Open(RectTransform anchor, string note, List<Option> options) => Open(anchor, null, note, options);

        /// <summary>Opens next to 'anchor' (to its right, or its left if there is no room).</summary>
        public void Open(RectTransform anchor, string title, string note, List<Option> options)
        {
            Build();
            foreach (var r in _rows) if (r != null) Destroy(r);
            _rows.Clear(); _options.Clear(); _options.AddRange(options);

            if (_title != null) { _title.text = title ?? ""; _title.gameObject.SetActive(!string.IsNullOrEmpty(title)); }
            if (_note != null) { _note.text = note ?? ""; _note.gameObject.SetActive(!string.IsNullOrEmpty(note)); }
            for (int i = 0; i < _options.Count; i++) _rows.Add(MakeRow(i));

            _panel.gameObject.SetActive(true);
            _panel.SetAsLastSibling();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_panel);
            Place(anchor);
            _index = _options.FindIndex(o => o.enabled);
            if (_index < 0) _index = 0;
            Focus(_index);
        }

        public void Close() { if (_panel != null) _panel.gameObject.SetActive(false); }

        /// <summary>W / S.</summary>
        public void Move(int dir)
        {
            if (_options.Count == 0) return;
            int i = _index;
            for (int k = 0; k < _options.Count; k++)
            {
                i = (i + dir + _options.Count) % _options.Count;
                if (_options[i].enabled) break;
            }
            if (i != _index) UiSounds.UpDown();
            Focus(i);
        }

        /// <summary>E.</summary>
        public void Confirm() { Choose(_index); }

        void Choose(int i)
        {
            if (i < 0 || i >= _options.Count || !_options[i].enabled) { UiSounds.Cancel(); return; }
            Action a = _options[i].action;
            UiSounds.Confirm();
            Close();
            a?.Invoke();
        }

        void Focus(int i)
        {
            _index = i;
            for (int k = 0; k < _rows.Count; k++)
            {
                bool on = k == i, ok = _options[k].enabled;
                var img = _rows[k].GetComponent<Image>();
                if (img != null && _rowOn != null) { img.sprite = on ? _rowOn : _rowOff; img.color = ok ? Color.white : new Color(1f, 1f, 1f, 0.55f); }
                var l = _rows[k].transform.Find("Label")?.GetComponent<TMP_Text>(); if (l != null) l.color = !ok ? disabledText : on ? textOn : textOff;
                var h = _rows[k].transform.Find("Hint")?.GetComponent<TMP_Text>(); if (h != null) h.color = on && ok ? hintOn : hintOff;
                var glow = _rows[k].transform.Find("Glow"); if (glow != null) glow.gameObject.SetActive(on && ok);
            }
        }

        // ------------------------------------------------------------------ building

        void Build()
        {
            if (_panel != null) return;
            var prefab = Resources.Load<GameObject>("UI/Menu/ItemActionMenu");
            if (prefab != null)
            {
                GameObject go = Instantiate(prefab, transform, false);
                go.name = "ItemActionMenu";
                var holder = go.GetComponent<ItemActionMenuArt>();
                if (holder != null) { _rowOn = holder.rowActive; _rowOff = holder.rowIdle; textOn = holder.textOn; textOff = holder.textOff; }
                _panel = go.transform.Find("Panel") as RectTransform;
                if (_panel == null) _panel = (RectTransform)go.transform;
                else { _panel.SetParent(transform, false); Destroy(go); }   // only the panel lives in the menu
                _title = _panel.Find("Title")?.GetComponent<TMP_Text>();
                _note = _panel.Find("Note")?.GetComponent<TMP_Text>();
                _template = _panel.Find("Option")?.gameObject;
                if (_template != null) _template.SetActive(false);
                _panel.gameObject.SetActive(false);
                return;
            }
            // fallback: a plain panel
            var p = new GameObject("ItemActionPopup", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            _panel = (RectTransform)p.transform; _panel.SetParent(transform, false);
            _panel.pivot = new Vector2(0f, 1f); _panel.sizeDelta = new Vector2(280f, 0f);
            p.GetComponent<Image>().color = new Color(0.06f, 0.05f, 0.04f, 0.95f);
            var v = p.GetComponent<VerticalLayoutGroup>(); v.padding = new RectOffset(12, 12, 10, 12); v.spacing = 6;
            v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            p.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _panel.gameObject.SetActive(false);
        }

        GameObject MakeRow(int i)
        {
            Option o = _options[i];
            GameObject go;
            if (_template != null)
            {
                go = Instantiate(_template, _panel, false);
                go.SetActive(true);
            }
            else
            {
                go = new GameObject("Option", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
                go.transform.SetParent(_panel, false);
                go.GetComponent<LayoutElement>().preferredHeight = 54f;
                go.GetComponent<Image>().color = new Color(0.25f, 0.17f, 0.08f, 0.95f);
                var lg = new GameObject("Label", typeof(RectTransform)); lg.transform.SetParent(go.transform, false);
                var rt = (RectTransform)lg.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
                var tx = lg.AddComponent<TextMeshProUGUI>(); tx.fontSize = 26; tx.alignment = TextAlignmentOptions.Center; tx.raycastTarget = false; TextFit.Auto(tx);
            }
            go.name = "Option " + o.label;
            var l = go.transform.Find("Label")?.GetComponent<TMP_Text>(); if (l != null) l.text = o.label;
            var h = go.transform.Find("Hint")?.GetComponent<TMP_Text>();
            if (h != null) { h.text = o.hint ?? ""; h.gameObject.SetActive(!string.IsNullOrEmpty(o.hint)); }
            var btn = go.GetComponent<Button>();
            if (btn != null)
            {
                btn.transition = Selectable.Transition.None;
                int idx = i;
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(() => { if (_index != idx) Focus(idx); Choose(idx); });
            }
            return go;
        }

        // to the right of the anchor, or to its left when it would leave the screen
        void Place(RectTransform anchor)
        {
            _panel.anchorMin = _panel.anchorMax = new Vector2(0.5f, 0.5f);
            _panel.pivot = new Vector2(0f, 1f);
            if (anchor == null) { _panel.anchoredPosition = Vector2.zero; return; }
            var corners = new Vector3[4]; anchor.GetWorldCorners(corners);
            Canvas canvas = GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            Vector2 topRight = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
            Vector2 topLeft = RectTransformUtility.WorldToScreenPoint(cam, corners[1]);
            float scale = canvas != null ? canvas.scaleFactor : 1f;
            float w = _panel.rect.width * scale, h = _panel.rect.height * scale;
            Vector2 screen = topRight + new Vector2(8f, 0f);
            if (screen.x + w > Screen.width) screen = topLeft - new Vector2(w + 8f, 0f);
            screen.y = Mathf.Clamp(screen.y, h, Screen.height);
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, screen, cam, out Vector2 local);
            _panel.anchoredPosition = local;
        }
    }
}
