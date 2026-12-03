using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Quest messages at the top of the screen, one after the other: a gold header ("NEW QUEST", "OBJECTIVE
/// COMPLETE"...) and the text under it. Listens to QuestLog.Message. The look is the prefab
/// Resources/UI/Quests/QuestToast (made by BuildHierarchy; edit it freely - parts are found by name:
/// Panel, Panel/Header, Panel/Text).
/// </summary>
public class QuestToastUI : MonoBehaviour
{
    public float showSeconds = 2.8f, fadeSeconds = 0.35f;
    [Tooltip("Played with each message (empty = the UI confirm sound).")]
    public AudioClip sound;
    [Range(0f, 1f)] public float soundVolume = 1f;

    static QuestToastUI _inst;
    readonly Queue<(string header, string text)> _queue = new Queue<(string, string)>();
    CanvasGroup _group;
    TMP_Text _header, _text;
    RectTransform _panel;
    bool _running;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        QuestLog.Message -= Show;
        QuestLog.Message += Show;
    }

    static void Show(string header, string text)
    {
        if (_inst == null)
        {
            var prefab = Resources.Load<GameObject>("UI/Quests/QuestToast");
            GameObject go = prefab != null ? Instantiate(prefab) : new GameObject("QuestToast", typeof(RectTransform), typeof(QuestToastUI));
            go.name = "QuestToast";
            DontDestroyOnLoad(go);
            _inst = go.GetComponent<QuestToastUI>();
            if (prefab == null) _inst.BuildHierarchy(null);
            _inst.Bind();
        }
        _inst._queue.Enqueue((header, text));
        if (!_inst._running) _inst.StartCoroutine(_inst.Run());
    }

    void Bind()
    {
        TextFit.All(gameObject);   // every text fits its box (long titles, translations)
        _group = GetComponent<CanvasGroup>();
        _panel = transform.Find("Panel") as RectTransform;
        _header = transform.Find("Panel/Header")?.GetComponent<TMP_Text>();
        _text = transform.Find("Panel/Text")?.GetComponent<TMP_Text>();
        if (_group != null) _group.alpha = 0f;
    }

    IEnumerator Run()
    {
        _running = true;
        while (_queue.Count > 0)
        {
            // not under a black screen / loading (e.g. a quest failing during the night): wait until it is seen
            while (SceneFader.IsCovering || LoadingScreen.IsShowing) yield return null;
            var (h, t) = _queue.Dequeue();
            if (_header != null) _header.text = h;
            if (_text != null) _text.text = t;
            if (sound != null) UiSounds.PlayClip(sound, soundVolume); else UiSounds.Confirm();
            yield return Fade(0f, 1f);
            for (float w = 0f; w < showSeconds; w += Time.unscaledDeltaTime) yield return null;
            yield return Fade(1f, 0f);
        }
        _running = false;
    }

    IEnumerator Fade(float a, float b)
    {
        for (float t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / fadeSeconds);
            if (_group != null) _group.alpha = Mathf.Lerp(a, b, k);
            if (_panel != null) _panel.anchoredPosition = new Vector2(0f, Mathf.Lerp(b > a ? 24f : 0f, b > a ? 0f : 12f, k));
            yield return null;
        }
        if (_group != null) _group.alpha = b;
    }

    // ------------------------------------------------------------------ the look (used once to make the prefab)

    static readonly Color Gold = new Color(0.86f, 0.70f, 0.38f, 1f);
    static readonly Color TextColor = new Color(0.93f, 0.88f, 0.78f, 1f);

    public void BuildHierarchy(TMP_FontAsset font)
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 30500;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
        var group = gameObject.AddComponent<CanvasGroup>(); group.blocksRaycasts = false; group.interactable = false; group.alpha = 0f;

        var panel = Rect("Panel", (RectTransform)transform);
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 1f); panel.pivot = new Vector2(0.5f, 1f);
        panel.sizeDelta = new Vector2(760f, 112f);
        var bg = panel.gameObject.AddComponent<Image>(); bg.color = new Color(0.05f, 0.04f, 0.04f, 0.82f); bg.raycastTarget = false;
        var wrap = Rect("Frame", panel); wrap.anchorMin = Vector2.zero; wrap.anchorMax = Vector2.one; wrap.offsetMin = wrap.offsetMax = Vector2.zero;
        Line(panel, "TopLine", 1f); Line(panel, "BottomLine", 0f);
        // placed a little under the top edge
        panel.anchoredPosition = Vector2.zero;
        var holder = (RectTransform)transform; holder.anchorMin = Vector2.zero; holder.anchorMax = Vector2.one; holder.offsetMin = new Vector2(0f, 0f); holder.offsetMax = new Vector2(0f, -70f);

        var header = Text("Header", panel, font, 22f, Gold, FontStyles.Bold);
        header.rectTransform.anchorMin = new Vector2(0.05f, 0.58f); header.rectTransform.anchorMax = new Vector2(0.95f, 0.92f);
        header.characterSpacing = 6f;
        var text = Text("Text", panel, font, 34f, TextColor, FontStyles.Normal);
        text.rectTransform.anchorMin = new Vector2(0.04f, 0.1f); text.rectTransform.anchorMax = new Vector2(0.96f, 0.6f);
    }

    static void Line(RectTransform parent, string name, float y)
    {
        var r = Rect(name, parent);
        r.anchorMin = new Vector2(0.06f, y); r.anchorMax = new Vector2(0.94f, y); r.sizeDelta = new Vector2(0f, 2f); r.anchoredPosition = Vector2.zero;
        var img = r.gameObject.AddComponent<Image>(); img.color = new Color(Gold.r, Gold.g, Gold.b, 0.8f); img.raycastTarget = false;
    }

    static RectTransform Rect(string name, RectTransform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static TMP_Text Text(string name, RectTransform parent, TMP_FontAsset font, float size, Color color, FontStyles style)
    {
        var t = Rect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size; t.color = color; t.fontStyle = style; t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap; t.raycastTarget = false;
        t.enableAutoSizing = true; t.fontSizeMax = size; t.fontSizeMin = size * 0.5f;
        t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
        return t;
    }
}
