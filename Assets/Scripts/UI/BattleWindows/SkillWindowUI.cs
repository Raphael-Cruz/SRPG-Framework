using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The Skills window of the battle: a list of the unit's active skills (frame, icon,
// name, AP/SP cost) and the description of the selected skill.
//
// Your slot prefab needs NO script: this window copies it once per skill and fills the
// copy (SlotAutoBind.Fill finds Frame / Icon / Name / Cost by object name). Mouse and
// joystick are handled by ListSelectorNavigator.
//
// Setup (once, in the BattleScene prefab): put this component on an object that is
// ALWAYS ACTIVE (e.g. the ActionMenu), not on the window itself, and fill:
//  Window (SkillsWindow), Container (row container), Slot Prefab (your slot),
//  Selector (your cursor image), Description Text, Scrollbar (optional).
public class SkillWindowUI : MonoBehaviour
{
    public static SkillWindowUI Instance { get; private set; }

    [Header("Window")]
    [SerializeField] private GameObject window;
    [SerializeField] private Transform container;
    [SerializeField] private GameObject slotPrefab;

    [Header("Selector and scroll")]
    [SerializeField] private Image selector;
    [SerializeField] private Scrollbar scrollbar;
    [Tooltip("Opcional: RectTransform vazio que cobre SO a area onde a lista aparece (abaixo do titulo, dentro da moldura). A lista e cortada nessa area. Vazio = usa o retangulo do container.")]
    [SerializeField] private RectTransform listArea;
    [Tooltip("Espaco acima da primeira linha da lista (Padding Top).")]
    [SerializeField] private int listTopPadding = 90;

    [Header("Description")]
    [SerializeField] private TMP_Text descriptionText;

    [Header("Points counter (next to the title)")]
    [Tooltip("Shows the unit's skill points, e.g. 'AP 1/1' (SP for magic classes). Empty = no counter.")]
    [SerializeField] private TMP_Text pointsText;

    private static readonly LocalizedText NoSkills = new LocalizedText("No skills available.", "Nenhuma skill disponível.");

    private Unit unit;
    private Action<AbilityData> onChosen;
    private ListSelectorNavigator navigator;

    // One entry per row, in the same order as the rows on screen.
    private readonly List<AbilityData> rowSkills = new List<AbilityData>();
    private readonly List<bool> rowUsable = new List<bool>();
    private readonly List<string> rowReason = new List<string>();

    public bool IsOpen => window != null && window.activeSelf;

    public static SkillWindowUI Find()
    {
        if (Instance != null) return Instance;
        return FindObjectOfType<SkillWindowUI>(true);
    }

    // Skills that can be used right now: single-target enemy skills, self-buffs, area skills, and healing skills
    // on a friend (SupportSkills).
    private static bool IsSupported(AbilityData a)
    {
        return a != null && (a.TargetType == AbilityTargetType.Enemy || a.IsSelfBuff || a.IsArea || SupportSkills.IsHeal(a));
    }

    private void Awake()
    {
        Instance = this;
        if (window == null) window = gameObject;
        if (window != gameObject) window.SetActive(false);
    }

    public void Open(Unit forUnit, Action<AbilityData> chosen)
    {
        Instance = this;
        unit = forUnit;
        onChosen = chosen;

        if (window == null || container == null || slotPrefab == null)
        {
            Debug.LogError("[SkillWindowUI] Assign Window, Container and Slot Prefab in the Inspector.", this);
            return;
        }

        window.SetActive(true);
        SlotAutoBind.ShrinkToFit(descriptionText, false); // the description shrinks to fit its box
        if (descriptionText != null) descriptionText.text = "";
        Populate();
        RefreshPoints();
    }

    public void Close()
    {
        if (navigator != null) navigator.End();
        if (window != null) window.SetActive(false);
        unit = null;
        onChosen = null;
    }

    // "AP 1/1": physical classes pay skills with AP, magic classes with SP (Unit.GetCostType)
    public void RefreshPoints()
    {
        if (pointsText == null) return;
        if (unit == null || unit.Data == null) { pointsText.text = ""; return; }
        bool magic = unit.Data.CharacterClass != null && unit.Data.CharacterClass.UsesMagic;
        int cur = magic ? unit.CurrentSP : unit.CurrentAP;
        int max = magic ? unit.Data.MaxSP : unit.MaxAP;
        pointsText.text = (magic ? "SP " : "AP ") + cur + "/" + max;
    }

    // The unit's active skills: those of its class unlocked at its level, plus its bonus skills.
    private static List<AbilityData> GetSkillsOf(Unit u)
    {
        var result = new List<AbilityData>();
        if (u == null || u.Data == null) return result;

        result.AddRange(u.Data.GetAbilities());          // class + own skills unlocked at its level

        result.RemoveAll(a => a == null || a.SkillType != AbilityType.Active);
        return result;
    }

    private void Populate()
    {
        SlotAutoBind.ClearContainer(container, slotPrefab, descriptionText);          // the description box lives in the container: keep it
        rowSkills.Clear();
        rowUsable.Clear();
        rowReason.Clear();

        if (navigator == null)
        {
            navigator = GetComponent<ListSelectorNavigator>();
            if (navigator == null) navigator = gameObject.AddComponent<ListSelectorNavigator>();
        }

        navigator.TopPadding = listTopPadding;
        navigator.Begin(selector != null ? selector.rectTransform : null, container, scrollbar,
                        HandleSelected, HandleConfirmed, listArea);

        var rows = new List<RectTransform>();

        foreach (AbilityData ability in GetSkillsOf(unit))
        {
            GameObject go = Instantiate(slotPrefab, container);
            go.SetActive(true);

            bool canPay = unit != null && unit.CanPay(ability);
            string reason = null;
            bool usable = unit != null && IsSupported(ability) && unit.CanUseSkill(ability, out reason);

            // The number goes in "Cost" and the type ("AP"/"SP") in the small "AP" text beside it.
            // A skill that can't be used shows a dimmed frame; the cost turns red when it can't be paid.
            SlotAutoBind.Fill(go.transform, ability.Icon, ability.GetDisplayName(), ability.SpCost.ToString(),
                              usable, !canPay,
                              (unit != null ? unit.GetCostType(ability) : AbilityCostType.AP).ToString());

            rowSkills.Add(ability);
            rowUsable.Add(usable);
            rowReason.Add(usable ? null : reason);
            rows.Add((RectTransform)go.transform);
        }

        // Nothing but the real rows may stay visible (no empty sample slot, no template).
        SlotAutoBind.HideEverythingExcept(container, rows, descriptionText);

        if (rows.Count == 0 && descriptionText != null)
            descriptionText.text = NoSkills.Current;

        navigator.SetItems(rows); // the cursor starts on the first skill

        Debug.Log($"[SkillWindowUI] Opened with {rows.Count} skill(s).");
    }

    private void HandleSelected(int i)
    {
        if (descriptionText != null && i >= 0 && i < rowSkills.Count)
        {
            // a skill that can't be used now says why, in red under its description
            string text = rowSkills[i].GetDescription();
            if (i < rowReason.Count && !string.IsNullOrEmpty(rowReason[i]))
                text += "\n<color=#D65A4A>" + rowReason[i] + "</color>";
            descriptionText.text = text;
        }
    }

    private void HandleConfirmed(int i)
    {
        if (i < 0 || i >= rowSkills.Count || !rowUsable[i]) return;

        AbilityData chosen = rowSkills[i];
        Action<AbilityData> callback = onChosen;

        Close();
        callback?.Invoke(chosen);
    }
}
