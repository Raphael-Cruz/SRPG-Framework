using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The War Room's screen overlay: "WAR ROOM - DAY N" and the current objective (top left), the party's money (top
/// right), the party (bottom left) and the room's actions (bottom right: Plan, Rest, Inventory). It hides itself
/// while a window, a dialogue or a black screen is up.
///
/// It lives in the War Room scene (a prefab instance of Resources/UI/WarRoom/WarRoomHUD, made by
/// Tools > SRPG > War Room; edit it freely - parts are found by name: TopLeft/Title, TopLeft/ObjectiveHeader,
/// TopLeft/Objectives, TopRight/Gold, TopRight/GoldLabel, Party/Member0..N (Face, Name, Level),
/// Actions/Plan, Actions/Rest, Actions/Inventory (each with Label and Key/Letter)).
/// </summary>
public class WarRoomHUD : MonoBehaviour
{
    [Tooltip("The party shown bottom left, in order (filled from Data/Units/PlayerCharacters when empty).")]
    public List<UnitData> party = new List<UnitData>();
    [Tooltip("The bed of this room (the Rest button). Empty = the first RestBed of this scene.")]
    public RestBed bed;
    public float fadeSeconds = 0.2f;

    static readonly LocalizedText TTitle = new LocalizedText("WAR ROOM", "SALA DE GUERRA");
    static readonly LocalizedText TObjective = new LocalizedText("OBJECTIVE:", "OBJETIVO:");
    static readonly LocalizedText TNoObjective = new LocalizedText("Rest and prepare the party.", "Descanse e prepare o grupo.");
    static readonly LocalizedText TGold = new LocalizedText("Gold", "Ouro");
    static readonly LocalizedText TLevel = new LocalizedText("Lv {0}", "Nv {0}");
    static readonly LocalizedText TPlan = new LocalizedText("Plan", "Planejar");
    static readonly LocalizedText TRest = new LocalizedText("Rest", "Descansar");
    static readonly LocalizedText TInventory = new LocalizedText("Inventory", "Inventário");

    CanvasGroup _group;
    TMP_Text _title, _objHeader, _objectives, _gold, _goldLabel;
    float _alpha;
    bool _dirty = true;

    T Part<T>(string path) where T : Component { Transform t = transform.Find(path); return t != null ? t.GetComponent<T>() : null; }

    void Awake()
    {
        _group = GetComponent<CanvasGroup>();
        _title = Part<TMP_Text>("TopLeft/Title");
        _objHeader = Part<TMP_Text>("TopLeft/ObjectiveHeader");
        _objectives = Part<TMP_Text>("TopLeft/Objectives");
        _gold = Part<TMP_Text>("TopRight/Gold");
        _goldLabel = Part<TMP_Text>("TopRight/GoldLabel");
        Hook("Actions/Plan", () => QuestCodexUI.Open(null, true));
        Hook("Actions/Rest", () => { RestBed b = Bed(); if (b != null) b.AskToSleep(); });
        Hook("Actions/Inventory", OpenInventory);
        if (_group != null) _group.alpha = 0f;
    }

    void Hook(string path, UnityEngine.Events.UnityAction a)
    {
        Button b = Part<Button>(path);
        if (b != null) b.onClick.AddListener(() => { if (!UIFocus.AnyOpen) { UiSounds.Confirm(); a(); } });
    }

    RestBed Bed()
    {
        if (bed != null) return bed;
        foreach (RestBed b in FindObjectsByType<RestBed>(FindObjectsInactive.Exclude))
            if (b.gameObject.scene == gameObject.scene) { bed = b; break; }
        return bed;
    }

    static void OpenInventory()
    {
        var menu = FindFirstObjectByType<InGameMenu.UI.InGameMenuController>();
        if (menu != null) menu.Open();
    }

    void OnEnable()
    {
        QuestLog.Changed += OnQuest;
        GameCalendar.DayChanged += OnDay;
        PlayerWallet.OnChanged += OnMoney;
        PartyJoin.Changed += OnParty;
        LocalizationManager.OnLanguageChanged += OnLanguage;
        _dirty = true;
    }

    void OnDisable()
    {
        QuestLog.Changed -= OnQuest;
        GameCalendar.DayChanged -= OnDay;
        PlayerWallet.OnChanged -= OnMoney;
        PartyJoin.Changed -= OnParty;
        LocalizationManager.OnLanguageChanged -= OnLanguage;
    }

    void OnQuest(QuestData _) => _dirty = true;
    void OnDay(int _) => _dirty = true;
    void OnMoney(int _) => _dirty = true;
    void OnParty() => _dirty = true;
    void OnLanguage(GameLanguage _) => _dirty = true;

    void Update()
    {
        if (_dirty) { _dirty = false; Refresh(); }

        bool talking = DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive;
        bool show = !UIFocus.AnyOpen && !talking && !SceneFader.IsCovering;
        _alpha = Mathf.MoveTowards(_alpha, show ? 1f : 0f, fadeSeconds > 0f ? Time.unscaledDeltaTime / fadeSeconds : 1f);
        if (_group != null) { _group.alpha = _alpha; _group.blocksRaycasts = _alpha > 0.9f; _group.interactable = _alpha > 0.9f; }
    }

    void Refresh()
    {
        if (_title != null) _title.text = TTitle.Current + "  -  " + GameCalendar.Label(GameCalendar.Day);
        if (_objHeader != null) _objHeader.text = TObjective.Current;
        if (_objectives != null) _objectives.text = ObjectiveText();
        if (_gold != null) _gold.text = PlayerWallet.Money.ToString("N0");
        if (_goldLabel != null) _goldLabel.text = TGold.Current;
        SetLabel("Actions/Plan/Label", TPlan.Current);
        SetLabel("Actions/Rest/Label", TRest.Current);
        SetLabel("Actions/Inventory/Label", TInventory.Current);
        RefreshParty();
    }

    void SetLabel(string path, string text) { TMP_Text t = Part<TMP_Text>(path); if (t != null) t.text = text; }

    // the objectives of the first quest in progress (main quests first)
    static string ObjectiveText()
    {
        QuestData pick = null;
        foreach (QuestData q in QuestLog.All())
        {
            if (!QuestLog.IsActive(q)) continue;
            if (pick == null || (q.kind == QuestKind.Main && pick.kind != QuestKind.Main)) pick = q;
        }
        if (pick == null)
        {
            // between two main quests: the main line's interlude
            QuestData interlude = QuestLog.InterludeOf();
            if (interlude == null) return TNoObjective.Current;
            var ib = new StringBuilder();
            foreach (string o in QuestLog.InterludeObjectives(interlude)) ib.AppendLine("•  " + o);
            return ib.ToString().TrimEnd();
        }
        var sb = new StringBuilder();
        foreach (var (o, done) in QuestLog.CurrentObjectives(pick))
            sb.AppendLine(done ? "<color=#8FA07A><s>" + o.text.Current + "</s></color>" : "•  " + o.text.Current);
        return sb.Length > 0 ? sb.ToString().TrimEnd() : pick.title.Current;
    }

    void RefreshParty()
    {
        Transform root = transform.Find("Party");
        if (root == null) return;
        // the real party (PartyJoin), in the order of the inspector list when set: anyone who joins shows up by itself
        var members = PartyJoin.Members(party);
        // more members than slots: a new slot is copied from the last one, one step further (same spacing)
        while (root.childCount < members.Count && root.childCount > 0)
        {
            Transform last = root.GetChild(root.childCount - 1);
            Transform copy = Instantiate(last.gameObject, root).transform;
            copy.name = "Member" + (root.childCount - 1);
            if (root.childCount >= 3 && last is RectTransform lr && copy is RectTransform cr)
            {
                Vector2 step = lr.anchoredPosition - ((RectTransform)root.GetChild(root.childCount - 3)).anchoredPosition;
                cr.anchoredPosition = lr.anchoredPosition + step;
            }
        }
        for (int i = 0; i < root.childCount; i++)
        {
            Transform slot = root.GetChild(i);
            UnitData u = i < members.Count ? members[i] : null;
            slot.gameObject.SetActive(u != null);
            if (u == null) continue;
            Image face = slot.Find("Face")?.GetComponent<Image>();
            if (face != null) { Sprite s = u.Portrait != null ? u.Portrait : u.MenuPortrait; /* the face: the full-body menu picture is too small here */ face.sprite = s; face.enabled = s != null; face.preserveAspect = true; }
            TMP_Text n = slot.Find("Name")?.GetComponent<TMP_Text>();
            if (n != null) n.text = u.UnitName;
            TMP_Text lv = slot.Find("Level")?.GetComponent<TMP_Text>();
            if (lv != null) lv.text = string.Format(TLevel.Current, u.Level);
        }
    }

#if UNITY_EDITOR
    void Reset() { AutoFill(); }
    void OnValidate() { AutoFill(); }
    void AutoFill()
    {
        const string folder = "Assets/Data/Units/PlayerCharacters";
        if (party != null && party.Count == 0 && UnityEditor.AssetDatabase.IsValidFolder(folder))
            foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:UnitData", new[] { folder }))
                party.Add(UnityEditor.AssetDatabase.LoadAssetAtPath<UnitData>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid)));
    }
#endif
}
