using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InGameMenu.UI
{
    /// <summary>
    /// The description field of the menu's inventory frame: the item under the selector (a bag cell or a worn slot)
    /// with its icon, name, type / tier line, stats and description; a message line for what just happened
    /// (traded, stored...). The InGameMenuController fills it.
    /// The look is the prefab Resources/UI/Menu/ItemDetails (Tools > SRPG > UI > Build Menu Item Parts), placed in the
    /// inventory frame - edit / move it freely. Parts found by name: Icon, Name, Type, Stats, Description, Message, Hint.
    /// </summary>
    public class ItemDetailsUI : MonoBehaviour
    {
        public Color nameColor = new Color(0.96f, 0.89f, 0.72f, 1f);
        public Color statLabel = new Color(0.70f, 0.64f, 0.55f, 1f);
        public Color statPlus = new Color(0.62f, 0.86f, 0.50f, 1f);
        public Color statMinus = new Color(0.92f, 0.45f, 0.38f, 1f);
        public Color messageGood = new Color(0.62f, 0.86f, 0.50f, 1f);
        public Color messageBad = new Color(0.92f, 0.45f, 0.38f, 1f);
        [Tooltip("Seconds a message stays.")] public float messageSeconds = 3f;

        static readonly LocalizedText THint = new LocalizedText("Move the selector over an item to see it.", "Passe o seletor sobre um item para vê-lo.");
        static readonly LocalizedText TWeapon = new LocalizedText("Weapon", "Arma");
        static readonly LocalizedText TOffHand = new LocalizedText("Shield", "Escudo");
        static readonly LocalizedText THead = new LocalizedText("Head", "Cabeça");
        static readonly LocalizedText TArmor = new LocalizedText("Armor", "Armadura");
        static readonly LocalizedText TAccessory = new LocalizedText("Accessory", "Acessório");
        static readonly LocalizedText TConsumable = new LocalizedText("Consumable", "Consumível");
        static readonly LocalizedText TMaterial = new LocalizedText("Material", "Material");
        static readonly LocalizedText TTier = new LocalizedText("Tier {0}", "Tier {0}");
        static readonly LocalizedText TEquipped = new LocalizedText("Equipped", "Equipado");

        Image _icon;
        TMP_Text _name, _type, _stats, _desc, _message, _hint;
        float _messageUntil;

        void Awake() { Bind(); }

        void Bind()
        {
            if (_name != null) return;
            _icon = transform.Find("Icon")?.GetComponent<Image>();
            _name = transform.Find("Name")?.GetComponent<TMP_Text>();
            _type = transform.Find("Type")?.GetComponent<TMP_Text>();
            _stats = transform.Find("Stats")?.GetComponent<TMP_Text>();
            _desc = transform.Find("Description")?.GetComponent<TMP_Text>();
            _message = transform.Find("Message")?.GetComponent<TMP_Text>();
            _hint = transform.Find("Hint")?.GetComponent<TMP_Text>();
        }

        void Update()
        {
            if (_message != null && _messageUntil > 0f && Time.unscaledTime > _messageUntil) { _message.text = ""; _messageUntil = 0f; }
        }

        /// <summary>Nothing under the selector (or a custom line, e.g. "Give the Dagger to whom?").</summary>
        public void Clear(string hint = null)
        {
            Bind();
            Parts(false);
            if (_hint != null) { _hint.gameObject.SetActive(true); _hint.text = string.IsNullOrEmpty(hint) ? THint.Current : hint; }
        }

        /// <summary>Shows an item ('worn' adds "Equipped" to the type line; 'note' is a line under the type).</summary>
        public void Show(DbItem item, bool worn = false, string note = null)
        {
            Bind();
            if (item == null) { Clear(); return; }
            Parts(true);
            if (_hint != null) _hint.gameObject.SetActive(false);
            if (_icon != null) { var sp = ItemIcons.Get(item); _icon.sprite = sp; _icon.enabled = sp != null; }
            if (_name != null) { _name.text = item.DisplayName; _name.color = nameColor; }
            if (_type != null) _type.text = TypeLine(item, worn) + (string.IsNullOrEmpty(note) ? "" : "\n<i>" + note + "</i>");
            if (_stats != null) { string s = Stats(item); _stats.text = s; _stats.gameObject.SetActive(s.Length > 0); }
            if (_desc != null) _desc.text = Lore(item);
            StackDescription();
        }

        float _descTop = float.NaN;

        // the description starts right under the stats (fewer stats = less empty space)
        void StackDescription()
        {
            if (_desc == null || _stats == null) return;
            var d = _desc.rectTransform; var st = _stats.rectTransform;
            if (float.IsNaN(_descTop)) _descTop = d.anchoredPosition.y;    // the prefab's place = the lowest it goes
            if (!_stats.gameObject.activeSelf) { d.anchoredPosition = new Vector2(d.anchoredPosition.x, st.anchoredPosition.y); return; }
            _stats.ForceMeshUpdate();
            float used = Mathf.Min(st.rect.height, _stats.preferredHeight);
            d.anchoredPosition = new Vector2(d.anchoredPosition.x, Mathf.Max(_descTop, st.anchoredPosition.y - used - 18f));
        }

        /// <summary>A line that stays until replaced (e.g. how to trade), in the gold of the type line.</summary>
        public void Prompt(string text)
        {
            Bind();
            if (_message == null) return;
            _message.text = text ?? "";
            _message.color = _type != null ? _type.color : messageGood;
            _messageUntil = 0f;
        }

        /// <summary>A short line for what just happened (green = done, red = could not).</summary>
        public void Message(string text, bool good = true)
        {
            Bind();
            if (_message == null) return;
            _message.text = text ?? "";
            _message.color = good ? messageGood : messageBad;
            _messageUntil = Time.unscaledTime + messageSeconds;
        }

        void Parts(bool on)
        {
            foreach (var c in new Component[] { _icon, _name, _type, _stats, _desc }) if (c != null) c.gameObject.SetActive(on);
        }

        static string TypeLine(DbItem item, bool worn)
        {
            var parts = new List<string>();
            switch (item.slot)
            {
                case "Weapon": parts.Add(TWeapon.Current); break;
                case "OffHand": parts.Add(TOffHand.Current); break;
                case "Head": parts.Add(THead.Current); break;
                case "Armor": parts.Add(TArmor.Current); break;
                case "Accessory": parts.Add(TAccessory.Current); break;
                default: parts.Add(item.IsUsable ? TConsumable.Current : TMaterial.Current); break;
            }
            DbItem b = item.Base;
            if (b.tier > 0 && !string.IsNullOrEmpty(item.slot))
            {
                string mat = LocalizationManager.CurrentLanguage == GameLanguage.Portuguese && !string.IsNullOrEmpty(b.materialPT) ? b.materialPT : b.material;
                parts.Add(string.Format(TTier.Current, b.tier) + (string.IsNullOrEmpty(mat) ? "" : " - " + mat));
            }
            if (worn) parts.Add(TEquipped.Current);
            return string.Join("  ·  ", parts);
        }

        // the stats the item changes, two per line ("Damage 2~10    Hit +5%")
        string Stats(DbItem i)
        {
            bool pt = LocalizationManager.CurrentLanguage == GameLanguage.Portuguese;
            var cells = new List<string>();
            string lab = "<color=#" + ColorUtility.ToHtmlStringRGB(statLabel) + ">";
            void Add(int v, string en, string ptw, string unit = "")
            {
                if (v == 0) return;
                string col = ColorUtility.ToHtmlStringRGB(v > 0 ? statPlus : statMinus);
                cells.Add(lab + (pt ? ptw : en) + "</color> <color=#" + col + ">" + (v > 0 ? "+" : "") + v + unit + "</color>");
            }
            if (i.damageMax > 0) cells.Add(lab + (pt ? "Dano" : "Damage") + "</color> " + i.damageMin + "~" + i.damageMax);
            if (i.rangeMax > 1) cells.Add(lab + (pt ? "Alcance" : "Reach") + "</color> " + (i.rangeMin == i.rangeMax ? i.rangeMax.ToString() : i.rangeMin + "~" + i.rangeMax));
            Add(i.hitBonus, "Hit", "Acerto", "%"); Add(i.bonusCrit, "Crit", "Crítico", "%");
            Add(i.bonusAttack, "Attack", "Ataque"); Add(i.bonusMagic, "Magic", "Magia");
            Add(i.healPower, "Healing", "Cura"); Add(i.spellRange, "Spell reach", "Alc. mágico");
            Add(i.bonusDefense, "Defense", "Defesa"); Add(i.bonusResistance, "Resistance", "Resist.");
            Add(i.bonusEvasion, "Evasion", "Esquiva", "%"); Add(i.bonusInitiative, "Initiative", "Iniciativa");
            Add(i.bonusMovement, "Movement", "Movimento"); Add(i.bonusHP, "HP", "PV"); Add(i.bonusSP, "SP", "PE"); Add(i.bonusAP, "AP", "PA");
            Add(i.bonusDexterity, "Dexterity", "Destreza");
            if (i.twoHanded) cells.Add("<i>" + (pt ? "Duas mãos" : "Two-handed") + "</i>");
            var sb = new System.Text.StringBuilder();
            for (int k = 0; k < cells.Count; k += 2)
            {
                if (k > 0) sb.Append('\n');
                sb.Append(cells[k]);
                if (k + 1 < cells.Count) sb.Append("<pos=52%>").Append(cells[k + 1]);
            }
            return sb.ToString();
        }

        // the description without its first line when that line is the stats sentence of a piece of equipment
        // (the stats are listed above already)
        static string Lore(DbItem i)
        {
            string d = i.DisplayDescription ?? "";
            if (!string.IsNullOrEmpty(i.slot))
            {
                int nl = d.IndexOf('\n');
                if (nl >= 0) d = d.Substring(nl + 1);
                else if (i.Base.tier > 0 && !string.IsNullOrEmpty(i.Base.family)) d = "";
            }
            return d.Trim();
        }
    }
}
