using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A list to choose from (prefab Resources/UI/Investigation/ChoicePanel): the questions of an interview, the two ways to
/// read a connection, the route to follow. Parts found by name: Title, Text, Content/RowTemplate (Label, Info, Mark).
/// Plain on purpose: the final screens will replace it and call the same rules (CaseLog).
/// </summary>
public class ChoicePanelUI : MonoBehaviour
{
    public struct Option
    {
        public string label, info; public bool done;
        public Option(string label, string info = "", bool done = false) { this.label = label; this.info = info; this.done = done; }
    }

    public Color rowNormal = new Color(0.86f, 0.81f, 0.71f, 1f), rowSelected = new Color(1f, 0.86f, 0.55f, 1f), rowDone = new Color(0.56f, 0.53f, 0.48f, 1f);
    public Sprite rowSprite, rowSpriteSelected;
    public float fade = 0.15f;

    static ChoicePanelUI _inst;
    readonly object _token = new object();
    readonly List<GameObject> _rows = new List<GameObject>();
    List<Option> _options = new List<Option>();
    CanvasGroup _group;
    TMP_Text _title, _text;
    Transform _content;
    GameObject _template;
    Action<int> _pick;
    int _sel;
    bool _open;
    float _openedAt, _target;

    public static bool IsOpen => _inst != null && _inst._open;

    /// <summary>pick(index of the option) or pick(-1) when the player goes back. False = the prefab is missing.</summary>
    public static bool Show(string title, string text, List<Option> options, int select, Action<int> pick)
    {
        if (_inst == null)
        {
            var prefab = Resources.Load<ChoicePanelUI>("UI/Investigation/ChoicePanel");
            if (prefab == null) { Debug.LogError("[Investigation] Resources/UI/Investigation/ChoicePanel is missing."); return false; }
            _inst = Instantiate(prefab);
            _inst.name = "ChoicePanel";
            DontDestroyOnLoad(_inst.gameObject);
        }
        _inst.Open(title, text, options, select, pick);
        return true;
    }

    Transform Part(Transform root, string n)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }
    TMP_Text Label(Transform root, string n) { Transform t = Part(root, n); return t != null ? t.GetComponent<TMP_Text>() : null; }

    void Awake()
    {
        _group = GetComponent<CanvasGroup>();
        _title = Label(transform, "Title"); _text = Label(transform, "Text");
        _content = Part(transform, "Content");
        Transform tpl = Part(transform, "RowTemplate");
        if (tpl != null) { _template = tpl.gameObject; _template.SetActive(false); }
        if (_group != null) { _group.alpha = 0f; _group.blocksRaycasts = false; }
    }

    void Open(string title, string text, List<Option> options, int select, Action<int> pick)
    {
        _options = options; _pick = pick;
        _sel = Mathf.Clamp(select, 0, Mathf.Max(0, options.Count - 1));
        if (_title != null) _title.text = title;
        if (_text != null) _text.text = text;
        foreach (GameObject r in _rows) if (r != null) Destroy(r);
        _rows.Clear();
        for (int i = 0; i < options.Count && _template != null; i++)
        {
            GameObject row = Instantiate(_template, _content);
            row.name = "Row " + i; row.SetActive(true);
            TMP_Text label = Label(row.transform, "Label"), info = Label(row.transform, "Info"), mark = Label(row.transform, "Mark");
            bool hasInfo = !string.IsNullOrEmpty(options[i].info);
            if (label != null) label.text = options[i].label;
            if (info != null) { info.text = options[i].info; info.gameObject.SetActive(hasInfo); }
            if (mark != null) mark.text = options[i].done ? "•" : "";
            var le = row.GetComponent<LayoutElement>();
            if (le != null && hasInfo) le.preferredHeight = 160f;
            if (label != null && hasInfo) label.rectTransform.anchoredPosition += new Vector2(0f, -20f);   // clear of the taller frame
            int idx = i;
            var b = row.GetComponent<Button>();
            if (b != null) b.onClick.AddListener(() => { _sel = idx; Choose(idx); });
            _rows.Add(row);
        }
        Paint();
        if (!_open) UIFocus.Push(_token);
        _open = true; _target = 1f; _openedAt = Time.unscaledTime;
        if (_group != null) _group.blocksRaycasts = true;
    }

    void Paint()
    {
        for (int i = 0; i < _rows.Count; i++)
        {
            TMP_Text label = Label(_rows[i].transform, "Label");
            if (label != null) label.color = i == _sel ? rowSelected : _options[i].done ? rowDone : rowNormal;
            var img = _rows[i].GetComponent<Image>();
            if (img != null && rowSprite != null) img.sprite = i == _sel && rowSpriteSelected != null ? rowSpriteSelected : rowSprite;
        }
    }

    void Choose(int i)
    {
        if (!_open || Time.unscaledTime - _openedAt < 0.25f) return;
        _open = false; _target = 0f;
        if (_group != null) _group.blocksRaycasts = false;
        UIFocus.Pop(_token);
        Action<int> p = _pick; _pick = null;
        p?.Invoke(i);
    }

    void Update()
    {
        if (_group != null) _group.alpha = Mathf.MoveTowards(_group.alpha, _target, Time.unscaledDeltaTime / Mathf.Max(0.01f, fade));
        if (!_open || Time.unscaledTime - _openedAt < 0.25f) return;
        int v = GameInput.MenuVertical;
        if (v != 0 && _rows.Count > 0) { _sel = (_sel + v + _rows.Count) % _rows.Count; Paint(); }
        if (GameInput.TakeBack()) { Choose(-1); return; }
        if (GameInput.TakeConfirm()) Choose(_sel);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _inst = null; }
}
