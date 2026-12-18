using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// "ACQUIRED &lt;item&gt;": the band in the middle of the screen when a key item is taken - the item's icon on the
/// left, "Acquired" and the item's name in gold, a small bobbing arrow under it. The game waits while it is up (the
/// player does not walk): the action button closes it, or it closes by itself after autoClose seconds.
/// Plays the pickup sound. One at a time: a second item waits for the first to close.
/// The look is the prefab Resources/UI/KeyItems/ItemPickupBanner (SRPG/Key Items/Build Pickup Banner; edit it freely,
/// parts found by name anywhere under it: Band, Icon, Text, Arrow).
/// </summary>
public class ItemPickupBanner : MonoBehaviour
{
    [Tooltip("Played when the banner appears (the item pickup sound).")]
    public AudioClip sound;
    [Range(0f, 1f)] public float volume = 1f;
    public LocalizedText acquired = new LocalizedText("Acquired {0}", "Obteve {0}");
    public Color nameColor = new Color(0.95f, 0.78f, 0.40f, 1f);
    public float fadeIn = 0.18f, fadeOut = 0.25f;
    [Tooltip("The action button closes it only after this long (so the press that took the item does not close it).")]
    public float minSeconds = 0.5f;
    [Tooltip("Closes by itself after this long.")]
    public float autoClose = 4f;

    static ItemPickupBanner _inst;
    static readonly Queue<KeyItemData> _queue = new Queue<KeyItemData>();
    CanvasGroup _group;
    TMP_Text _text;
    Image _icon;
    RectTransform _band, _arrow;
    float _arrowY;
    bool _running;

    /// <summary>Shows "Acquired &lt;item&gt;" in the middle of the screen.</summary>
    public static void Show(KeyItemData item)
    {
        if (_inst == null)
        {
            var prefab = Resources.Load<ItemPickupBanner>("UI/KeyItems/ItemPickupBanner");
            if (prefab == null) { UiSounds.QuestItem(); return; }
            _inst = Instantiate(prefab);
            _inst.name = "ItemPickupBanner";
            DontDestroyOnLoad(_inst.gameObject);
            _inst.Bind();
        }
        _queue.Enqueue(item);
        if (!_inst._running) _inst.StartCoroutine(_inst.Run());
    }

    Transform Part(string n)
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }

    void Bind()
    {
        _group = GetComponent<CanvasGroup>();
        _band = Part("Band") as RectTransform;
        _text = Part("Text")?.GetComponent<TMP_Text>();
        _icon = Part("Icon")?.GetComponent<Image>();
        _arrow = Part("Arrow") as RectTransform;
        if (_arrow != null) _arrowY = _arrow.anchoredPosition.y;
        if (_group != null) _group.alpha = 0f;
    }

    // something else is in front: a battle (a quest item won there shows back in the city), a black screen, a
    // loading screen, a talk, the victory / quest complete windows
    static bool Busy()
    {
        if (BattleManager.Instance != null || VictoryScreenUI.IsShowing || QuestCompleteUI.IsOpen) return true;
        if (SceneFader.IsCovering || LoadingScreen.IsShowing || SceneVisit.Busy) return true;
        if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive) return true;
        return false;
    }

    IEnumerator Run()
    {
        _running = true;
        for (float settle = 0f; settle < 0.4f; settle = Busy() ? 0f : settle + Time.unscaledDeltaTime) yield return null;
        UIFocus.Push(this);                                   // the player waits while it is up
        while (_queue.Count > 0)
        {
            KeyItemData item = _queue.Dequeue();
            string name = item != null ? item.Name : "?";
            if (_text != null) _text.text = string.Format(acquired.Current, "<color=#" + ColorUtility.ToHtmlStringRGB(nameColor) + ">" + name + "</color>");
            if (_icon != null) { _icon.sprite = item != null ? item.Icon : null; _icon.enabled = _icon.sprite != null; _icon.preserveAspect = true; }
            FitText();
            if (sound != null) UiSounds.PlayClip(sound, volume); else UiSounds.QuestItem();
            yield return Fade(0f, 1f);
            for (float t = 0f; t < autoClose; t += Time.unscaledDeltaTime)
            {
                if (_arrow != null) _arrow.anchoredPosition = new Vector2(_arrow.anchoredPosition.x, _arrowY - 5f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)));
                if (t >= minSeconds && GameInput.InteractDown) break;
                yield return null;
            }
            yield return Fade(1f, 0f);
        }
        UIFocus.Pop(this);
        _running = false;
    }

    float _baseSize = -1f;

    // a long name shrinks the text so icon + text stay inside the band
    void FitText()
    {
        if (_text == null || _band == null) return;
        if (_baseSize < 0f) _baseSize = _text.fontSize;
        _text.fontSize = _baseSize;
        float room = _band.rect.width - 140f - (_icon != null && _icon.enabled ? 110f : 0f);
        float w = _text.GetPreferredValues(_text.text).x;
        if (w > room && w > 0f) _text.fontSize = Mathf.Max(24f, _baseSize * room / w);
    }

    IEnumerator Fade(float a, float b)
    {
        float time = b > a ? fadeIn : fadeOut;
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / time);
            if (_group != null) _group.alpha = Mathf.Lerp(a, b, k);
            if (_band != null) _band.localScale = new Vector3(1f, Mathf.Lerp(b > a ? 0.5f : 1f, b > a ? 1f : 0.8f, k), 1f);
            yield return null;
        }
        if (_group != null) _group.alpha = b;
        if (_band != null) _band.localScale = Vector3.one;
    }

    void OnDestroy() { if (_inst == this) { UIFocus.Pop(this); _inst = null; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Init() { _inst = null; _queue.Clear(); }
}
