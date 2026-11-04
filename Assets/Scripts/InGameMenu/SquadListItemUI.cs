using UnityEngine;
using UnityEngine.UI;
using TMPro;
using InGameMenu.Data;

namespace InGameMenu.UI
{
    /// <summary>
    /// One row in the left "SQUAD" list (portrait, name, class, level, HP bar).
    /// Prefab: Image(portrait) +
    /// TMP(name) + TMP(hp) + Image(hpFill) + Button(select).
    ///
    /// v3: the portrait comes from each character's UnitData (Portrait). From the shared
    /// IronwardVisualLibrary instead of a plain border color. Character portrait
    /// art itself (the actual painted bust) is still a placeholder gradient —
    /// see PLACEHOLDER comment below — until you generate section 3.2 from the
    /// asset prompt list (one portrait per squad member).
    /// </summary>
    public class SquadListItemUI : MonoBehaviour
    {
        [Header("Visual Library")]
        public InGameVisualLibrary visuals;

        [Header("References")]
        public Image portrait;          // PLACEHOLDER art until portraits are generated
        public TMP_Text nameText;
        public TMP_Text hpText;
        public Image hpFill;          // Image with Filled type, horizontal
        public Image selectionBadge;  // gets emblem_badge.png, shown only when selected
        public Button selectButton;

        [Header("Selected glow (gold, like the shop buttons)")]
        public Color glowColor = new Color32(0xE8, 0xB8, 0x5A, 0xFF);
        [Tooltip("Glow rectangle, like the Rect Transform fields: Left, Top, Right, Bottom (relative to the row).")]
        public float glowLeft = -142.4f, glowTop = -55f, glowRight = -221.2f, glowBottom = -84.8f;

        [Header("Fallback (used only while hpBarFillOverride is unset)")]
        public Color hpHighColor = new Color(0.55f, 0.13f, 0.14f);

        private Image _glow;
        private Vector3 _baseScale = Vector3.zero;
        private static Sprite _glowSprite;

        // a soft golden border drawn behind the row (made once, in code: no image file needed)
        private Image Glow()
        {
            if (_glow != null) return _glow;
            var go = new GameObject("SelectedGlow", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(transform, false);
            rt.SetAsFirstSibling();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            ApplyGlowRect(rt);
            var le = go.AddComponent<LayoutElement>(); le.ignoreLayout = true;
            _glow = go.GetComponent<Image>();
            _glow.sprite = GlowSprite(); _glow.type = Image.Type.Sliced; _glow.color = glowColor;
            _glow.raycastTarget = false; _glow.enabled = false;
            return _glow;
        }

        // same meaning as the Rect Transform's Left / Top / Right / Bottom fields (stretched anchors)
        private void ApplyGlowRect(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(glowLeft, glowBottom);
            rt.offsetMax = new Vector2(-glowRight, -glowTop);
        }

        /// <summary>The soft golden-border sprite (shared with the menu's focus glow).</summary>
        public static Sprite SharedGlowSprite => GlowSprite();

        private static Sprite GlowSprite()
        {
            if (_glowSprite != null) return _glowSprite;
            const int size = 48, edge = 8;                  // the row's edge sits 'edge' pixels in from the border
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(edge - x, x - (size - 1 - edge), 0f), dy = Mathf.Max(edge - y, y - (size - 1 - edge), 0f);
                float outside = Mathf.Sqrt(dx * dx + dy * dy);                                  // distance outside the row
                float inside = Mathf.Min(Mathf.Min(x - edge, size - 1 - edge - x), Mathf.Min(y - edge, size - 1 - edge - y));
                float a = outside > 0f ? Mathf.Pow(1f - Mathf.Clamp01(outside / edge), 2f)      // fades out around the row
                                       : Mathf.Lerp(0.15f, 1f, Mathf.Exp(-Mathf.Max(inside, 0f) / 3f)); // bright rim, faint inside
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px); tex.Apply();
            _glowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                                        SpriteMeshType.FullRect, new Vector4(edge + 4, edge + 4, edge + 4, edge + 4));
            return _glowSprite;
        }

        private CharacterData _data;
        private System.Action<CharacterData> _onSelected;

        public void Bind(CharacterData data, System.Action<CharacterData> onSelected)
        {
            _data = data;
            _onSelected = onSelected;

            // PLACEHOLDER: data.portrait should eventually be the real painted bust
            // (prompt 3.2). Until then this may be a gradient/silhouette sprite.
            if (portrait != null) portrait.sprite = data.portrait;

            if (nameText != null) nameText.text = data.characterName;
            if (hpText != null) hpText.text = $"HP {data.stats.hpCurrent}/{data.stats.hpMax}";

            if (hpFill != null)
            {
                if (visuals != null && visuals.hpBarFillOverride != null)
                {
                    hpFill.sprite = visuals.hpBarFillOverride;
                    hpFill.color = Color.white;
                }
                else
                {
                    hpFill.color = visuals != null ? visuals.hpFillColor : hpHighColor;
                }
                hpFill.fillAmount = data.stats.hpMax > 0
                    ? (float)data.stats.hpCurrent / data.stats.hpMax
                    : 0f;
            }

            if (selectButton != null)
            {
                selectButton.onClick.RemoveAllListeners();
                selectButton.onClick.AddListener(() => _onSelected?.Invoke(_data));
            }

            SetSelected(false);
        }

        /// <summary>Fills the row from a unit's data (Data/Units/PlayerCharacters): its own portrait, name, class, level, HP.</summary>
        public void Bind(UnitData unit)
        {
            _data = null; _onSelected = null;
            if (unit == null) return;
            if (portrait != null) { portrait.sprite = unit.Portrait; portrait.enabled = unit.Portrait != null; }
            if (nameText != null) nameText.text = unit.UnitName;
            int hp = unit.MaxHP;
            if (hpText != null) hpText.text = $"HP {hp}/{hp}";
            if (hpFill != null)
            {
                if (visuals != null && visuals.hpBarFillOverride != null) { hpFill.sprite = visuals.hpBarFillOverride; hpFill.color = Color.white; }
                else hpFill.color = visuals != null ? visuals.hpFillColor : hpHighColor;
                hpFill.fillAmount = 1f;           // out of battle the party is at full health
            }
            if (selectButton != null) selectButton.onClick.RemoveAllListeners();
            SetSelected(false);
        }

        /// <summary>The row's normal size (the list may shrink a row to fit); the selected row grows from it.</summary>
        public void SetBaseScale(Vector3 scale)
        {
            _baseScale = scale;
            transform.localScale = _baseScale;
        }

        /// <summary>Puts the glow around what the row really draws ('drawn' in the row's own space).</summary>
        public void FitGlow(Rect drawn)
        {
            Image g = Glow(); if (g == null) return;
            ApplyGlowRect(g.rectTransform);
        }

        public void SetSelected(bool selected)
        {
            Image glow = Glow();
            if (glow != null) glow.enabled = selected;
            if (_baseScale == Vector3.zero) _baseScale = transform.localScale;
            transform.localScale = _baseScale;          // the selected row keeps its size
            if (visuals != null) visuals.ApplyEmblem(selectionBadge);
            if (selectionBadge != null) selectionBadge.gameObject.SetActive(selected);
        }
    }
}
