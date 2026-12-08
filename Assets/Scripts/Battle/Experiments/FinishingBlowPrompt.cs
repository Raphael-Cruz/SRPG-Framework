using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// EXPERIMENT (Finishing Blow): two button icons over a kneeling enemy's head - on its left the button that strikes
/// the Execute, on its right the one that lets it be. Both pulse gently. The icons follow the device in use (Xbox A/B,
/// PlayStation Cross/Circle, keyboard E/Esc on a blank key) and can be clicked with the mouse.
/// Look = prefab Resources/UI/Battle/FinishingBlowPrompt (parts found by name: Anchor, Anchor/Confirm, Anchor/Cancel,
/// each with an Image, a Key text for the keyboard letter and a Label).
/// </summary>
public class FinishingBlowPrompt : MonoBehaviour
{
    public const string PrefabResource = "UI/Battle/FinishingBlowPrompt";

    static readonly LocalizedText LExecute = new LocalizedText("Execute", "Executar");
    static readonly LocalizedText LCancel = new LocalizedText("Cancel", "Cancelar");

    [Header("Button icons (Resources/UI/Glyphs)")]
    public Sprite xboxConfirm, xboxCancel, psConfirm, psCancel, keyBadge;
    [Header("Place")]
    [Tooltip("Metres above the top of the model.")]
    public float headroom = 0.55f;
    [Tooltip("Pixels (1080p canvas) from the head to each icon, sideways.")]
    public float spacing = 70f;
    [Header("Pulse")]
    [Range(0f, 0.3f)] public float pulse = 0.08f;
    public float pulseSpeed = 2.4f;
    [Tooltip("Seconds before a press counts (the press that ended the attack is not an answer).")]
    public float armDelay = 0.25f;

    static FinishingBlowPrompt _open;
    public static bool IsOpen => _open != null;

    Unit _target;
    Action<bool> _answer;
    RectTransform _root, _anchor;
    Image _confirmIcon, _cancelIcon;
    TMP_Text _confirmKey, _cancelKey;
    CanvasGroup _group;
    float _opened;
    Renderer[] _renderers;

    /// <summary>Shows the two buttons over 'target'; 'answer' gets true (Execute) or false (Cancel), once.</summary>
    public static void Show(Unit target, Action<bool> answer)
    {
        Close();
        var prefab = Resources.Load<GameObject>(PrefabResource);
        if (prefab == null) { Debug.LogWarning("[FinishingBlowPrompt] no prefab at Resources/" + PrefabResource); answer?.Invoke(false); return; }
        var go = Instantiate(prefab);
        go.name = "FinishingBlowPrompt";
        var p = go.GetComponent<FinishingBlowPrompt>();
        p._target = target; p._answer = answer;
        _open = p;
    }

    public static void Close()
    {
        if (_open != null) Destroy(_open.gameObject);
        _open = null;
    }

    void Awake()
    {
        _root = (RectTransform)transform;
        _anchor = transform.Find("Anchor") as RectTransform;
        _group = GetComponentInChildren<CanvasGroup>();
        Transform c = transform.Find("Anchor/Confirm"), x = transform.Find("Anchor/Cancel");
        if (c != null)
        {
            _confirmIcon = c.GetComponent<Image>();
            _confirmKey = c.Find("Key")?.GetComponent<TMP_Text>();
            var label = c.Find("Label")?.GetComponent<TMP_Text>(); if (label != null) label.text = LExecute.Current;
            c.GetComponent<Button>()?.onClick.AddListener(() => Answer(true));
        }
        if (x != null)
        {
            _cancelIcon = x.GetComponent<Image>();
            _cancelKey = x.Find("Key")?.GetComponent<TMP_Text>();
            var label = x.Find("Label")?.GetComponent<TMP_Text>(); if (label != null) label.text = LCancel.Current;
            x.GetComponent<Button>()?.onClick.AddListener(() => Answer(false));
        }
        _opened = Time.unscaledTime;
        if (_group != null) _group.alpha = 0f;
    }

    void OnEnable() { InputGlyphs.Changed += RefreshIcons; RefreshIcons(); }
    void OnDisable() { InputGlyphs.Changed -= RefreshIcons; }
    void OnDestroy() { if (_open == this) _open = null; }

    void RefreshIcons()
    {
        bool pad = InputGlyphs.UsingPad, ps = InputGlyphs.PadKind == InputGlyphs.Pad.PlayStation;
        Set(_confirmIcon, _confirmKey, !pad ? keyBadge : ps ? psConfirm : xboxConfirm, pad ? null : InputGlyphs.Name("CONFIRM"));
        Set(_cancelIcon, _cancelKey, !pad ? keyBadge : ps ? psCancel : xboxCancel, pad ? null : InputGlyphs.Name("CANCEL"));
    }

    static void Set(Image icon, TMP_Text key, Sprite s, string letter)
    {
        if (icon != null && s != null) icon.sprite = s;
        if (key != null) { key.gameObject.SetActive(!string.IsNullOrEmpty(letter)); key.text = letter ?? ""; }
    }

    void Answer(bool yes)
    {
        if (_answer == null) return;
        if (Time.unscaledTime - _opened < armDelay) return;
        var a = _answer; _answer = null;
        if (yes) UiSounds.Confirm(); else UiSounds.Cancel();
        Close();
        a(yes);
    }

    void Update()
    {
        if (_answer == null) return;
        if (_target == null || !_target.IsAlive) { var a = _answer; _answer = null; Close(); a(false); return; }
        if (Time.unscaledTime - _opened < armDelay) return;
        if (GameInput.TakeConfirm()) Answer(true);
        else if (GameInput.TakeBack()) Answer(false);
    }

    void LateUpdate()
    {
        if (_target == null || _anchor == null) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 screen = cam.WorldToScreenPoint(TopOf(_target));
        bool visible = screen.z > 0f;
        if (_group != null) _group.alpha = Mathf.MoveTowards(_group.alpha, visible ? 1f : 0f, Time.unscaledDeltaTime * 6f);
        if (visible && RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, null, out Vector2 local))
            _anchor.anchoredPosition = local;

        float t = Time.unscaledTime * pulseSpeed;
        Pulse(_confirmIcon, t);
        Pulse(_cancelIcon, t + Mathf.PI);       // the two breathe in turn
    }

    void Pulse(Image i, float t)
    {
        if (i == null) return;
        float k = 0.5f + 0.5f * Mathf.Sin(t);
        i.rectTransform.localScale = Vector3.one * (1f + pulse * k);
        Color c = i.color; c.a = Mathf.Lerp(0.85f, 1f, k); i.color = c;
    }

    Vector3 TopOf(Unit u)
    {
        if (_renderers == null) _renderers = u.GetComponentsInChildren<Renderer>();
        bool any = false; Bounds b = default;
        foreach (Renderer r in _renderers)
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || r is ParticleSystemRenderer) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        Vector3 pos = u.transform.position;
        float y = any ? Mathf.Min(b.max.y, pos.y + 3f) : pos.y + 2f;
        return new Vector3(pos.x, y + headroom, pos.z);
    }
}
