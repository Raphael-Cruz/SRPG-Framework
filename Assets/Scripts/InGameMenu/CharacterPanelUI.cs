using UnityEngine;
using UnityEngine.UI;
using TMPro;
using InGameMenu.Data;

namespace InGameMenu.UI
{
    /// <summary>
    /// Center "CHARACTER" panel: big portrait, EXP bar, equipment paperdoll slots
    /// (Weapon / Off Hand / Accessory / Head / Armor / Accessory 2) and the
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
        [Tooltip("Level alone (e.g. LVL next to the name). When set, Class Text shows only the class.")]
        public TMP_Text levelText;
        public TMP_Text expText;
        public Image expFill;
        public Image fullPortrait; // PLACEHOLDER art until full-body renders exist (prompt 4.1)

        [Header("Equipment Slots (drag targets)")]
        public EquipmentSlotUI weaponSlot;
        public EquipmentSlotUI offHandSlot;
        public EquipmentSlotUI accessorySlot;
        public EquipmentSlotUI headSlot;
        public EquipmentSlotUI armorSlot;
        [UnityEngine.Serialization.FormerlySerializedAs("glovesSlot")]
        public EquipmentSlotUI accessory2Slot;

        [Header("Equipment icons (the picture inside each slot; found by name - Weapon, OffHand, Accessory... - if empty)")]
        public Image weaponIcon;
        public Image offHandIcon, accessoryIcon, headIcon, armorIcon;
        [UnityEngine.Serialization.FormerlySerializedAs("glovesIcon")]
        public Image accessory2Icon;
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
                { EquipSlot.Head, headIcon }, { EquipSlot.Armor, armorIcon }, { EquipSlot.Accessory2, accessory2Icon }
            };
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.Replace(" ", "").Replace("_", "").ToLowerInvariant().Replace("acessory", "accessory");
                if (n == "gloves") n = "accessory2";      // the old Gloves slot of the paperdoll is now the second accessory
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
            foreach (var slot in new[] { weaponSlot, offHandSlot, accessorySlot, headSlot, armorSlot, accessory2Slot })
                slot?.Init(visuals);
        }

        /// <summary>Shows a playable character from its UnitData (name, class, level, portrait, stats).</summary>
        static readonly LocalizedText LevelWord = new LocalizedText("Lv. {0}", "Nv. {0}");

        public void Display(UnitData u)
        {
            if (u == null) return;
            if (nameText != null) nameText.text = u.UnitName;
            if (levelText != null) levelText.text = string.Format(LevelWord.Current, u.Level);
            if (classText != null) classText.text = levelText != null ? (u.CharacterClass != null ? u.CharacterClass.GetDisplayName() : "")
                                                                      : (u.CharacterClass != null ? u.CharacterClass.GetDisplayName() + "  " : "") + string.Format(LevelWord.Current, u.Level);
            if (expText != null) expText.text = $"EXP  {u.Exp}/{BattleResults.ExpPerLevel}";
            if (expFill != null) expFill.fillAmount = Mathf.Clamp01((float)u.Exp / BattleResults.ExpPerLevel);
            if (fullPortrait != null)
            {
                Sprite art = u.MenuPortrait != null ? u.MenuPortrait : u.Portrait;
                fullPortrait.sprite = art;
                fullPortrait.enabled = art != null;
            }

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

            // stats already include the equipment; the part that comes from it is shown as (+n).
            // During an equip preview each stat shows "now -> after" (green better, red worse).
            Stats now = Stats.Of(u);
            bool cmp = _before.HasValue;
            Stats b = cmp ? _before.Value : now;
            if (hpValue != null) hpValue.text = cmp ? Cmp(b.hp, now.hp) : $"{now.hp}/{now.hp}" + BonusTag(u.EquipBonus(i => i.bonusHP));
            if (movValue != null) movValue.text = cmp ? Cmp(b.mov, now.mov) : WithBonus(now.mov, u.EquipBonus(i => i.bonusMovement));
            if (initValue != null) initValue.text = cmp ? Cmp(b.init, now.init) : WithBonus(now.init, u.EquipBonus(i => i.bonusInitiative));
            if (evaValue != null) evaValue.text = cmp ? Cmp(b.eva, now.eva, "%") : WithBonus(now.eva, u.EquipBonus(i => i.bonusEvasion), "%");
            if (critValue != null) critValue.text = cmp ? Cmp(b.crit, now.crit, "%") : WithBonus(now.crit, u.EquipBonus(i => i.bonusCrit), "%");
            if (strValue != null) strValue.text = cmp ? Cmp(b.str, now.str) : WithBonus(now.str, u.EquipBonus(i => i.bonusAttack));
            if (magValue != null) magValue.text = "-";          // no magic stat in the class data yet
            if (dexValue != null) dexValue.text = cmp ? Cmp(b.dex, now.dex) : WithBonus(now.dex, u.EquipBonus(i => i.bonusDexterity));
            if (defValue != null) defValue.text = cmp ? Cmp(b.def, now.def) : WithBonus(now.def, u.EquipBonus(i => i.bonusDefense));
            if (resValue != null) resValue.text = cmp ? Cmp(b.res, now.res) : WithBonus(now.res, u.EquipBonus(i => i.bonusResistance));
        }

        /// <summary>The stats shown in the panel, at one moment (used to compare before / after an equip preview).</summary>
        public struct Stats
        {
            public int hp, mov, init, eva, crit, str, dex, def, res;
            public static Stats Of(UnitData u) => new Stats
            {
                hp = u.MaxHP, mov = u.Movement, init = u.Speed, eva = u.Avoid, crit = u.Crit,
                str = u.Strength, dex = u.Dexterity, def = u.Defense, res = u.Resistance
            };
        }

        [Tooltip("Colour of a stat that gets WORSE in an equip preview.")]
        public Color worseColor = new Color32(0xE0, 0x6A, 0x5A, 0xFF);
        private Stats? _before;

        /// <summary>Shows the character with "now -> after" values: 'before' = the stats before the change being previewed.</summary>
        public void DisplayCompare(UnitData u, Stats before) { _before = before; Display(u); _before = null; }

        private string Cmp(int before, int after, string suffix = "")
        {
            if (before == after) return after + suffix;
            string col = ColorUtility.ToHtmlStringRGB(after > before ? bonusColor : worseColor);
            return before + suffix + " <color=#" + col + ">\u2192 " + after + suffix + "</color>";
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
            accessory2Slot?.SetItem(c.equipment.accessory2);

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
