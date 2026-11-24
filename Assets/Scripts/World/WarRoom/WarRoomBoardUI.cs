using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The War Room's planning board (the "[E] PLAN" table): every quest the party has (in progress, done, failed),
/// and for the chosen one its story, the current objectives, the days left and the rewards.
/// WarRoomBoardUI.Open(). Keyboard / controller: up-down to choose, back to close. The mouse can click the rows.
///
/// The look is the prefab Resources/UI/WarRoom/WarRoomBoard (made by Tools > SRPG > War Room; edit it freely -
/// parts are found by name: Panel/Header, Panel/Day, Panel/List (+ its RowTemplate with Title / State),
/// Panel/Empty, Panel/Detail/Title, Status, Description, ObjectivesHeader, Objectives, Rewards, Panel/Hint,
/// Panel/Close).
/// </summary>
public class WarRoomBoardUI : MonoBehaviour
{
    public float fadeSeconds = 0.15f;
    public Color rowSelected = new Color(0.86f, 0.70f, 0.38f, 0.30f);
    public Color rowIdle = new Color(1f, 1f, 1f, 0.04f);
    public Color activeColor = new Color(0.93f, 0.82f, 0.55f, 1f);
    public Color doneColor = new Color(0.55f, 0.75f, 0.50f, 1f);
    public Color failedColor = new Color(0.85f, 0.40f, 0.35f, 1f);

    static readonly LocalizedText THeader = new LocalizedText("PLANNING", "PLANEJAMENTO");
    static readonly LocalizedText TEmpty = new LocalizedText("No quests yet.\nTalk to the people of Kirkestrand.", "Nenhuma missão ainda.\nConverse com o povo de Kirkestrand.");
    static readonly LocalizedText TActive = new LocalizedText("In progress", "Em andamento");
    static readonly LocalizedText TDone = new LocalizedText("Completed", "Concluída");
    static readonly LocalizedText TFailed = new LocalizedText("Failed", "Falhou");
    static readonly LocalizedText TMain = new LocalizedText("Main quest", "Missão principal");
    static readonly LocalizedText TSide = new LocalizedText("Side quest", "Missão secundária");
    static readonly LocalizedText TDaysLeft = new LocalizedText("{0} days left", "Restam {0} dias");
    static readonly LocalizedText TLastDay = new LocalizedText("Last day!", "Último dia!");
    static readonly LocalizedText TObjectives = new LocalizedText("OBJECTIVES", "OBJETIVOS");
    static readonly LocalizedText TRewards = new LocalizedText("Rewards", "Recompensas");
    static readonly LocalizedText TGold = new LocalizedText("gold", "ouro");
    static readonly LocalizedText THint = new LocalizedText("[W/S] Choose     [Q] Back", "[W/S] Escolher     [Q] Voltar");
    static readonly LocalizedText TClose = new LocalizedText("Close", "Fechar");

    static WarRoomBoardUI _inst;

    CanvasGroup _group;
    TMP_Text _header, _day, _empty, _title, _status, _description, _objHeader, _objectives, _rewards, _hint, _closeLabel;
    RectTransform _list;
    GameObject _rowTemplate, _detail;
    readonly List<(GameObject go, Image bg)> _rows = new List<(GameObject, Image)>();
    List<QuestData> _quests = new List<QuestData>();
    int _selected, _openFrame;
    bool _open;

    public static bool IsOpen => _inst != null && _inst._open;

    public static void Open()
    {
        if (_inst == null)
        {
            var prefab = Resources.Load<GameObject>("UI/WarRoom/WarRoomBoard");
            if (prefab == null) { Debug.LogWarning("[WarRoomBoardUI] Resources/UI/WarRoom/WarRoomBoard is missing (Tools > SRPG > War Room > Build UI Prefabs)."); return; }
            GameObject go = Instantiate(prefab);
            go.name = "WarRoomBoard";
            DontDestroyOnLoad(go);
            _inst = go.GetComponent<WarRoomBoardUI>();
            _inst.Bind();
        }
        _inst.Show();
    }

    public static void Close() { if (_inst != null) _inst.Hide(); }

    T Part<T>(string path) where T : Component { Transform t = transform.Find(path); return t != null ? t.GetComponent<T>() : null; }

    void Bind()
    {
        _group = GetComponent<CanvasGroup>();
        _header = Part<TMP_Text>("Panel/Header");
        _day = Part<TMP_Text>("Panel/Day");
        _empty = Part<TMP_Text>("Panel/Empty");
        _list = Part<RectTransform>("Panel/List");
        Transform tpl = _list != null ? _list.Find("RowTemplate") : null;
        _rowTemplate = tpl != null ? tpl.gameObject : null;
        if (_rowTemplate != null) _rowTemplate.SetActive(false);
        Transform d = transform.Find("Panel/Detail");
        _detail = d != null ? d.gameObject : null;
        _title = Part<TMP_Text>("Panel/Detail/Title");
        _status = Part<TMP_Text>("Panel/Detail/Status");
        _description = Part<TMP_Text>("Panel/Detail/Description");
        _objHeader = Part<TMP_Text>("Panel/Detail/ObjectivesHeader");
        _objectives = Part<TMP_Text>("Panel/Detail/Objectives");
        _rewards = Part<TMP_Text>("Panel/Detail/Rewards");
        _hint = Part<TMP_Text>("Panel/Hint");
        Button close = Part<Button>("Panel/Close");
        if (close != null) { close.onClick.AddListener(Hide); _closeLabel = close.GetComponentInChildren<TMP_Text>(); }
        if (_group != null) { _group.alpha = 0f; _group.blocksRaycasts = false; _group.interactable = false; }
    }

    void Show()
    {
        if (_open) return;
        _open = true; _openFrame = Time.frameCount;
        UIFocus.Push(this);
        if (_header != null) _header.text = THeader.Current;
        if (_day != null) _day.text = GameCalendar.Label(GameCalendar.Day);
        if (_hint != null) _hint.text = THint.Current;
        if (_closeLabel != null) _closeLabel.text = TClose.Current;
        if (_objHeader != null) _objHeader.text = TObjectives.Current;
        BuildRows();
        Select(0);
        if (_group != null) { _group.blocksRaycasts = true; _group.interactable = true; }
        StopAllCoroutines(); StartCoroutine(Fade(1f));
    }

    void Hide()
    {
        if (!_open) return;
        _open = false;
        UIFocus.Pop(this);
        UiSounds.Cancel();
        if (_group != null) { _group.blocksRaycasts = false; _group.interactable = false; }
        StopAllCoroutines(); StartCoroutine(Fade(0f));
    }

    void Update()
    {
        if (!_open || Time.frameCount == _openFrame) return;
        if (GameInput.TakeBack()) { Hide(); return; }
        int v = GameInput.MenuVertical;
        if (v != 0 && _quests.Count > 0) { Select(Mathf.Clamp(_selected + v, 0, _quests.Count - 1)); UiSounds.UpDown(); }
    }

    void BuildRows()
    {
        foreach (var r in _rows) if (r.go != null) Destroy(r.go);
        _rows.Clear();
        _quests = QuestLog.All();
        if (_empty != null) { _empty.gameObject.SetActive(_quests.Count == 0); _empty.text = TEmpty.Current; }
        if (_detail != null) _detail.SetActive(_quests.Count > 0);
        if (_rowTemplate == null || _list == null) return;
        for (int i = 0; i < _quests.Count; i++)
        {
            QuestData q = _quests[i];
            GameObject row = Instantiate(_rowTemplate, _list);
            row.name = "Row " + i;
            row.SetActive(true);
            var title = row.transform.Find("Title")?.GetComponent<TMP_Text>();
            var state = row.transform.Find("State")?.GetComponent<TMP_Text>();
            if (title != null) title.text = q.title.Current;
            if (state != null) { state.text = StateText(q); state.color = StateColor(q); }
            int index = i;
            Button b = row.GetComponent<Button>();
            if (b != null) b.onClick.AddListener(() => { Select(index); UiSounds.UpDown(); });
            _rows.Add((row, row.GetComponent<Image>()));
        }
    }

    string StateText(QuestData q) => QuestLog.IsCompleted(q) ? TDone.Current : QuestLog.IsFailed(q) ? TFailed.Current : TActive.Current;
    Color StateColor(QuestData q) => QuestLog.IsCompleted(q) ? doneColor : QuestLog.IsFailed(q) ? failedColor : activeColor;

    void Select(int index)
    {
        _selected = index;
        for (int i = 0; i < _rows.Count; i++) if (_rows[i].bg != null) _rows[i].bg.color = i == index ? rowSelected : rowIdle;
        if (index < 0 || index >= _quests.Count) return;
        QuestData q = _quests[index];

        if (_title != null) _title.text = q.title.Current;
        if (_status != null)
        {
            string s = (q.kind == QuestKind.Main ? TMain.Current : TSide.Current) + "  ·  " + StateText(q);
            int left = QuestLog.DaysLeft(q);
            if (left == 1) s += "  ·  " + TLastDay.Current;
            else if (left > 1) s += "  ·  " + string.Format(TDaysLeft.Current, left);
            _status.text = s;
            _status.color = StateColor(q);
        }
        if (_description != null) _description.text = q.description.Current;

        var objectives = QuestLog.CurrentObjectives(q);
        if (_objHeader != null) _objHeader.gameObject.SetActive(objectives.Count > 0);
        if (_objectives != null)
        {
            var sb = new StringBuilder();
            foreach (var (o, done) in objectives)
                sb.AppendLine(done ? "<color=#8FA07A><s>" + o.text.Current + "</s></color>" : "•  " + o.text.Current);
            _objectives.text = sb.ToString();
        }
        if (_rewards != null)
        {
            var parts = new List<string>();
            if (q.rewardGold > 0) parts.Add(q.rewardGold + " " + TGold.Current);
            if (q.rewardItems != null) foreach (string item in q.rewardItems) if (!string.IsNullOrEmpty(item)) parts.Add(item);
            _rewards.text = parts.Count > 0 ? TRewards.Current + ": " + string.Join(", ", parts) : "";
        }
    }

    IEnumerator Fade(float to)
    {
        if (_group == null) yield break;
        float from = _group.alpha;
        for (float t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime) { _group.alpha = Mathf.Lerp(from, to, t / fadeSeconds); yield return null; }
        _group.alpha = to;
    }
}
