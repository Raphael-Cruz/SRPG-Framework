using UnityEngine;
using UnityEngine.UI;
using TMPro;
using InGameMenu.Data;

namespace InGameMenu.UI
{
    /// <summary>
    /// Center "CHARACTER" panel: big portrait, EXP bar, equipment paperdoll slots
    /// (Weapon / Off Hand / Accessory / Head / Armor / Gloves / Boots) and the
    /// bottom stat grid (HP, MOV, INIT, EVA, CRIT / STR, MAG, DEX, DEF, RES).
    ///
    /// v2: each EquipmentSlotUI now gets portrait_frame.png (9-slice, reused as a
    /// generic ornate square socket) via the shared IronwardVisualLibrary. Full-body
    /// character art is still a PLACEHOLDER silhouette until you generate prompt 4.1.
    /// </summary>
    public class CharacterPanelUI : MonoBehaviour
    {
        [Header("Visual Library")]
        public InGameVisualLibrary visuals;

        [Header("Header")]
        public TMP_Text nameText;
        public TMP_Text classText;
        public TMP_Text expText;
        public Image expFill;
        public Image fullPortrait; // PLACEHOLDER art until full-body renders exist (prompt 4.1)

        [Header("Equipment Slots (drag targets)")]
        public EquipmentSlotUI weaponSlot;
        public EquipmentSlotUI offHandSlot;
        public EquipmentSlotUI accessorySlot;
        public EquipmentSlotUI headSlot;
        public EquipmentSlotUI armorSlot;
        public EquipmentSlotUI glovesSlot;
        public EquipmentSlotUI bootsSlot;

        [Header("Equipment icons (the picture inside each slot; found by name - Weapon, OffHand, Accessory... - if empty)")]
        public Image weaponIcon;
        public Image offHandIcon, accessoryIcon, headIcon, armorIcon, glovesIcon, bootsIcon;
        [Tooltip("Shown for an equipped item that has no icon yet.")]
        public Sprite defaultItemIcon;
        [Tooltip("Colour of the (+2) bonus that the equipment adds to a stat.")]
        public Color bonusColor = new Color32(0x8F, 0xD1, 0x8F, 0xFF);

        /// <summary>A slot of the paperdoll was clicked (the menu takes that item off).</summary>
        public event System.Action<EquipSlot> SlotClicked;

        [Header("Stat Grid - Left Column")]
        public TMP_Text hpValue;
        public TMP_Text movValue;
        public TMP_Text initValue;
        public TMP_Text evaValue;
        public TMP_Text critValue;

        [Header("Stat Grid - Right Column")]
        public TMP_Text strValue;
        public TMP_Text magValue;
        public TMP_Text dexValue;
        public TMP_Text defValue;
        public TMP_Text resValue;

        private System.Collections.Generic.Dictionary<EquipSlot, Image> _icons;
        private readonly System.Collections.Generic.Dictionary<EquipSlot, RectTransform> _slotRects = new System.Collections.Generic.Dictionary<EquipSlot, RectTransform>();

        /// <summary>The object of each equipment slot found in the panel (for keyboard navigation).</summary>
        public System.Collections.Generic.IReadOnlyDictionary<EquipSlot, RectTransform> SlotRects { get { FindIcons(); return _slotRects; } }

        // the picture of each slot: the assigned field, else the first Image inside the object called like the slot
        private void FindIcons()
        {
            if (_icons != null) return;
            _icons = new System.Collections.Generic.Dictionary<EquipSlot, Image>
            {
                { EquipSlot.Weapon, weaponIcon }, { EquipSlot.OffHand, offHandIcon }, { EquipSlot.Accessory, accessoryIcon },
                { EquipSlot.Head, headIcon }, { EquipSlot.Armor, armorIcon }, { EquipSlot.Gloves, glovesIcon }, { EquipSlot.Boots, bootsIcon }
            };
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.Replace(" ", "").Replace("_", "").ToLowerInvariant().Replace("acessory", "accessory");
                foreach (EquipSlot slot in System.Enum.GetValues(typeof(EquipSlot)))
                {
                    if (n != slot.ToString().ToLowerInvariant()) continue;
                    if (_icons[slot] == null)
                        foreach (Image img in t.GetComponentsInChildren<Image>(true))
                            if (img.transform != t) { _icons[slot] = img; break; }
                    if (t is RectTransform srt && !_slotRects.ContainsKey(slot)) _slotRects[slot] = srt;
                    var relay = t.GetComponent<ClickRelay>();
                    if (relay == null) relay = t.gameObject.AddComponent<ClickRelay>();
                    EquipSlot captured = slot;
                    relay.Clicked += () => SlotClicked?.Invoke(captured);
                }
            }
        }

        private string WithBonus(int total, int bonus, string suffix = "") => total + suffix + BonusTag(bonus);

        private string BonusTag(int bonus)
        {
            if (bonus == 0) return "";
            return " <color=#" + ColorUtility.ToHtmlStringRGB(bonusColor) + ">(" + (bonus > 0 ? "+" : "") + bonus + ")</color>";
        }

        private void Awake()
        {
            FindIcons();
            foreach (var slot in new[] { weaponSlot, offHandSlot, accessorySlot, headSlot, armorSlot, glovesSlot, bootsSlot })
                slot?.Init(visuals);
        }

        /// <summary>Shows a playable character from its UnitData (name, class, level, portrait, stats).</summary>
        public void Display(UnitData u)
        {
            if (u == null) return;
            if (nameText != null) nameText.text = u.UnitName;
            if (classText != null) classText.text = (u.CharacterClass != null ? u.CharacterClass.GetDisplayName() + "  " : "") + "Lv. " + u.Level;
            if (expText != null) expText.text = "";
            if (expFill != null) expFill.fillAmount = 0f;
            if (fullPortrait != null) { fullPortrait.sprite = u.Portrait; fullPortrait.enabled = u.Portrait != null; }

            // what the character wears (an empty slot shows no picture)
            FindIcons();
            foreach (var kv in _icons)
            {
                if (kv.Value == null) continue;
                DbItem item = PartyEquipment.Get(u, kv.Key);
                Sprite sp = item != null ? ItemIcons.Get(item, defaultItemIcon) : null;
                kv.Value.sprite = sp;
                kv.Value.enabled = sp != null;
            }

            // stats already include the equipment; the part that comes from it is shown as (+n)
            int hp = u.MaxHP;
            if (hpValue != null) hpValue.text = $"{hp}/{hp}" + BonusTag(u.EquipBonus(i => i.bonusHP));
            if (movValue != null) movValue.text = WithBonus(u.Movement, u.EquipBonus(i => i.bonusMovement));
            if (initValue != null) initValue.text = WithBonus(u.Speed, u.EquipBonus(i => i.bonusInitiative));
            if (evaValue != null) evaValue.text = WithBonus(u.Avoid, u.EquipBonus(i => i.bonusEvasion), "%");
            if (critValue != null) critValue.text = WithBonus(u.Crit, u.EquipBonus(i => i.bonusCrit), "%");
            if (strValue != null) strValue.text = WithBonus(u.Strength, u.EquipBonus(i => i.bonusAttack));
            if (magValue != null) magValue.text = "-";          // no magic stat in the class data yet
            if (dexValue != null) dexValue.text = WithBonus(u.Dexterity, u.EquipBonus(i => i.bonusDexterity));
            if (defValue != null) defValue.text = WithBonus(u.Defense, u.EquipBonus(i => i.bonusDefense));
            if (resValue != null) resValue.text = WithBonus(u.Resistance, u.EquipBonus(i => i.bonusResistance));
        }

        public void Display(CharacterData c)
        {
            if (c == null) return;

            if (nameText != null) nameText.text = c.characterName;
            if (classText != null) classText.text = c.className;
            if (expText != null) expText.text = $"EXP  {c.exp:N0}/{c.expToNextLevel:N0}";

            if (expFill != null)
            {
                if (visuals != null && visuals.expBarFillOverride != null)
                {
                    expFill.sprite = visuals.expBarFillOverride;
                    expFill.color = Color.white;
                }
                else
                {
                    expFill.color = visuals != null ? visuals.expFillColor : new Color(0.62f, 0.51f, 0.19f);
                }
                expFill.fillAmount = c.expToNextLevel > 0 ? (float)c.exp / c.expToNextLevel : 0f;
            }

            if (fullPortrait != null) fullPortrait.sprite = c.portrait;

            weaponSlot?.SetItem(c.equipment.weapon);
            offHandSlot?.SetItem(c.equipment.offHand);
            accessorySlot?.SetItem(c.equipment.accessory);
            headSlot?.SetItem(c.equipment.head);
            armorSlot?.SetItem(c.equipment.armor);
            glovesSlot?.SetItem(c.equipment.gloves);
            bootsSlot?.SetItem(c.equipment.boots);

            var s = c.stats;
            if (hpValue != null) hpValue.text = $"{s.hpCurrent}/{s.hpMax}";
            if (movValue != null) movValue.text = s.mov.ToString();
            if (initValue != null) initValue.text = s.init.ToString();
            if (evaValue != null) evaValue.text = $"{s.eva}%";
            if (critValue != null) critValue.text = $"{s.crit}%";

            if (strValue != null) strValue.text = s.str.ToString();
            if (magValue != null) magValue.text = s.mag.ToString();
            if (dexValue != null) dexValue.text = s.dex.ToString();
            if (defValue != null) defValue.text = s.def.ToString();
            if (resValue != null) resValue.text = s.res.ToString();
        }
    }

    /// <summary>
    /// A single equipment paperdoll slot (Weapon, Head, Armor, etc). Frame comes
    /// from portrait_frame.png (square 9-slice) via IronwardVisualLibrary; the
    /// item icon itself falls back to nothing until item icon PNGs exist (prompt 5.2).
    /// </summary>
    public class EquipmentSlotUI : MonoBehaviour
    {
        public Image frame;   // gets portrait_frame.png
        public Image icon;
        public GameObject emptyStateOverlay; // faint icon shown when slot is empty

        public void Init(InGameVisualLibrary visuals)
        {
            visuals?.ApplySquareFrame(frame);
        }

        public void SetItem(ItemData item)
        {
            bool hasItem = item != null;
            if (icon != null)
            {
                icon.enabled = hasItem;
                if (hasItem) icon.sprite = item.icon; // PLACEHOLDER until item icons exist
            }
            if (emptyStateOverlay != null) emptyStateOverlay.SetActive(!hasItem);
        }
    }
}
