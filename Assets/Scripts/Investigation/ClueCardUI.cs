using System;
using TMPro;
using UnityEngine;

/// <summary>
/// The card shown when a clue is examined (prefab Resources/UI/Investigation/ClueCard; parts found by name:
/// Header, Kind, Title, Text, Thought). E / A closes it, J / View opens the notebook.
/// </summary>
public class ClueCardUI : MonoBehaviour
{
    public LocalizedText newHeader = new LocalizedText("ADDED TO THE JOURNAL", "ANOTADO NO DIÁRIO");
    public LocalizedText oldHeader = new LocalizedText("ALREADY IN THE JOURNAL", "JÁ ESTÁ NO DIÁRIO");
    public AudioClip sound;
    [Range(0f, 1f)] public float volume = 0.8f;
    public float fade = 0.2f;

    static ClueCardUI _inst;
    CanvasGroup _group;
    TMP_Text _header, _kind, _title, _text, _thought;
    Action _done;
    float _openedAt, _target;
    bool _open;
    readonly object _token = new object();

    public static bool IsOpen => _inst != null && _inst._open;

    public static void Show(ClueData clue, bool isNew, Action done)
    {
        if (clue == null) { done?.Invoke(); return; }
        if (_inst == null)
        {
            var prefab = Resources.Load<ClueCardUI>("UI/Investigation/ClueCard");
            if (prefab == null) { done?.Invoke(); return; }
            _inst = Instantiate(prefab);
            _inst.name = "ClueCard";
            DontDestroyOnLoad(_inst.gameObject);
        }
        _inst.Open(clue, isNew, done);
    }

    static readonly LocalizedText HNote = new LocalizedText("NOTED IN THE JOURNAL", "ANOTADO NO DIÁRIO");

    /// <summary>A new entry: testimonies and evidence open the card, a context note is only a line on the screen.</summary>
    public static void Announce(ClueData clue, Action done)
    {
        if (clue != null && clue.category == ClueData.Category.Context) { QuestLog.Notify(HNote.Current, clue.title.Current); done?.Invoke(); }
        else Show(clue, true, done);
    }

    TMP_Text Part(string n)
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true)) if (t.name == n) return t.GetComponent<TMP_Text>();
        return null;
    }

    void Awake()
    {
        _group = GetComponent<CanvasGroup>();
        _header = Part("Header"); _kind = Part("Kind"); _title = Part("Title"); _text = Part("Text"); _thought = Part("Thought");
        if (_group != null) { _group.alpha = 0f; _group.blocksRaycasts = false; }
    }

    void Open(ClueData c, bool isNew, Action done)
    {
        if (_open) { _done?.Invoke(); }
        _done = done;
        _clue = c;
        if (_header != null) _header.text = (isNew ? newHeader : oldHeader).Current;
        if (_kind != null) _kind.text = (c.CategoryName + "  -  " + c.PlaceName).ToUpperInvariant();
        if (_title != null) _title.text = c.title.Current;
        if (_text != null) _text.text = c.text.Current;
        if (_thought != null) { _thought.text = string.IsNullOrEmpty(c.thought.Current) ? "" : "<i>" + c.thought.Current + "</i>"; }
        if (!_open) UIFocus.Push(_token);
        _open = true; _target = 1f; _openedAt = Time.unscaledTime;
        if (_group != null) _group.blocksRaycasts = true;
        if (sound != null && isNew)
        {
            var cam = Camera.main;
            AudioSource.PlayClipAtPoint(sound, cam != null ? cam.transform.position : Vector3.zero, volume);
        }
    }

    ClueData _clue;

    void Close(bool notebook)
    {
        if (!_open) return;
        _open = false; _target = 0f;
        if (_group != null) _group.blocksRaycasts = false;
        UIFocus.Pop(_token);
        Action d = _done; _done = null;
        // the journal first; what the card interrupted (the questions of an interview) goes on once it is closed
        if (notebook && InGameMenu.UI.InGameMenuController.OpenJournal(_clue)) { if (d != null) StartCoroutine(AfterJournal(d)); return; }
        d?.Invoke();
    }

    static System.Collections.IEnumerator AfterJournal(Action then)
    {
        while (UIFocus.AnyOpen) yield return null;
        then();
    }

    void Update()
    {
        if (_group != null) _group.alpha = Mathf.MoveTowards(_group.alpha, _target, Time.unscaledDeltaTime / Mathf.Max(0.01f, fade));
        if (!_open || Time.unscaledTime - _openedAt < 0.35f) return;
        var kb = UnityEngine.InputSystem.Keyboard.current; var pad = UnityEngine.InputSystem.Gamepad.current;
        bool nb = (kb != null && kb.jKey.wasPressedThisFrame) || (pad != null && pad.selectButton.wasPressedThisFrame);
        if (nb) { Close(true); return; }
        if (GameInput.ConfirmDown || GameInput.BackDown || (Input.GetMouseButtonDown(0))) Close(false);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _inst = null; }
}
