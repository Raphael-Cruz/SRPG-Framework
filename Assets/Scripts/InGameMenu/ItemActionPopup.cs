using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InGameMenu.UI
{
    /// <summary>
    /// The small action menu that opens next to an inventory item or an equipment slot (Equip / Unequip / Cancel).
    /// Built in code: a dark panel, an optional note line (e.g. "Replaces Longsword"), and one glow button per option
    /// (MenuButtonVisual: normal / glow sprite + a little bigger when selected). W/S choose, E confirms, a click works too.
    /// The InGameMenuController drives it.
    /// </summary>
    public class ItemActionPopup : MonoBehaviour
    {
        public struct Option { public string label; public bool enabled; public Action action; }

        public Sprite buttonSprite, buttonGlowSprite;
        public Color panelColor = new Color(0.06f, 0.05f, 0.04f, 0.95f);
        public Color textColor = new Color32(0xE8, 0xD6, 0xA8, 0xFF);
        public Color noteColor = new Color32(0xF2, 0xC1, 0x4E, 0xFF);
        public Color disabledText = new Color(0.55f, 0.55f, 0.55f, 1f);
        public float width = 260f, buttonHeight = 58f;

        RectTransform _panel;
        TMP_Text _note;
        readonly List<Option> _options = new List<Option>();
        readonly List<Button> _buttons = new List<Button>();
        int _index;

        public bool IsOpen => _panel != null && _panel.gameObject.activeSelf;

        /// <summary>Opens next to 'anchor' (to its right, or its left if there is no room).</summary>
        public void Open(RectTransform anchor, string note, List<Option> options)
        {
            Build();
            foreach (var b in _buttons) if (b != null) Destroy(b.gameObject);
            _buttons.Clear(); _options.Clear(); _options.AddRange(options);

            _note.text = note ?? "";
            _note.gameObject.SetActive(!string.IsNullOrEmpty(note));
            for (int i = 0; i < _options.Count; i++) _buttons.Add(MakeButton(i));

            _panel.gameObject.SetActive(true);
            _panel.SetAsLastSibling();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_panel);
            Place(anchor);
            _index = _options.FindIndex(o => o.enabled);
            if (_index < 0) _index = 0;
            Focus(_index);
        }

        public void Close()
        {
            if (_panel != null) _panel.gameObject.SetActive(false);
        }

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
            Focus(i);
        }

        /// <summary>E.</summary>
        public void Confirm() { Choose(_index); }

        void Choose(int i)
        {
            if (i < 0 || i >= _options.Count || !_options[i].enabled) return;
            Action a = _options[i].action;
            Close();
            a?.Invoke();
        }

        void Focus(int i)
        {
            _index = i;
            for (int k = 0; k < _buttons.Count; k++)
            {
                var v = _buttons[k] != null ? _buttons[k].GetComponent<MenuButtonVisual>() : null;
                if (v != null) v.SetFocused(k == i);
            }
        }

        // ------------------------------------------------------------------ building

        void Build()
        {
            if (_panel != null) return;
            var go = new GameObject("ItemActionPopup", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            _panel = (RectTransform)go.transform;
            _panel.SetParent(transform, false);
            _panel.pivot = new Vector2(0f, 1f);
            _panel.sizeDelta = new Vector2(width, 0f);
            go.GetComponent<Image>().color = panelColor;
            var v = go.GetComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(12, 12, 10, 12); v.spacing = 6;
            v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            var fit = go.GetComponent<ContentSizeFitter>(); fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var noteGo = new GameObject("Note", typeof(RectTransform));
            noteGo.transform.SetParent(_panel, false);
            _note = noteGo.AddComponent<TextMeshProUGUI>();
            _note.fontSize = 20; _note.color = noteColor; _note.alignment = TextAlignmentOptions.Center;
            _note.textWrappingMode = TextWrappingModes.Normal;
            _note.raycastTarget = false; TextFit.Auto(_note);
            _panel.gameObject.SetActive(false);
        }

        Button MakeButton(int i)
        {
            Option o = _options[i];
            var go = new GameObject("Option_" + o.label, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(_panel, false);
            go.GetComponent<LayoutElement>().preferredHeight = buttonHeight;
            var img = go.GetComponent<Image>();
            img.sprite = buttonSprite; img.color = buttonSprite != null ? Color.white : new Color(0.25f, 0.17f, 0.08f, 0.95f);
            img.preserveAspect = false;
            var btn = go.GetComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.interactable = o.enabled;
            int idx = i;
            btn.onClick.AddListener(() => Choose(idx));
            var vis = go.AddComponent<MenuButtonVisual>();
            vis.SetSprites(buttonSprite, buttonGlowSprite != null ? buttonGlowSprite : buttonSprite);

            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(go.transform, false);
            var rt = (RectTransform)labelGo.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var t = labelGo.AddComponent<TextMeshProUGUI>();
            t.text = o.label; t.fontSize = 26; t.alignment = TextAlignmentOptions.Center;
            t.color = o.enabled ? textColor : disabledText; t.raycastTarget = false; TextFit.Auto(t);
            return btn;
        }

        // to the right of the anchor, or to its left when it would leave the screen
        void Place(RectTransform anchor)
        {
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
            _panel.anchorMin = _panel.anchorMax = new Vector2(0.5f, 0.5f);
            _panel.anchoredPosition = local;
        }
    }
}
