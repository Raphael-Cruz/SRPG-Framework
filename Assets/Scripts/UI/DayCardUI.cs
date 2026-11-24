using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// "DAY 3" on the black screen when a new day begins (RestBed). Drawn above SceneFader's black.
/// The look is the prefab Resources/UI/Common/DayCard (made by BuildHierarchy; edit it freely - parts are found
/// by name: Title).
/// </summary>
public class DayCardUI : MonoBehaviour
{
    public float fadeSeconds = 0.5f;

    static DayCardUI _inst;
    CanvasGroup _group;
    TMP_Text _title;

    static DayCardUI Inst
    {
        get
        {
            if (_inst != null) return _inst;
            var prefab = Resources.Load<GameObject>("UI/Common/DayCard");
            GameObject go = prefab != null ? Instantiate(prefab) : new GameObject("DayCard", typeof(RectTransform), typeof(DayCardUI));
            go.name = "DayCard";
            DontDestroyOnLoad(go);
            _inst = go.GetComponent<DayCardUI>();
            if (prefab == null) _inst.BuildHierarchy(null);
            _inst._group = _inst.GetComponent<CanvasGroup>();
            _inst._title = _inst.transform.Find("Title")?.GetComponent<TMP_Text>();
            if (_inst._group != null) _inst._group.alpha = 0f;
            return _inst;
        }
    }

    /// <summary>Shows the text, holds it, hides it (unscaled time).</summary>
    public static IEnumerator Show(string text, float holdSeconds)
    {
        DayCardUI c = Inst;
        if (c._title != null) c._title.text = text;
        yield return c.Fade(0f, 1f);
        for (float t = 0f; t < holdSeconds; t += Time.unscaledDeltaTime) yield return null;
        yield return c.Fade(1f, 0f);
    }

    IEnumerator Fade(float a, float b)
    {
        if (_group == null) yield break;
        for (float t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime) { _group.alpha = Mathf.Lerp(a, b, Mathf.SmoothStep(0f, 1f, t / fadeSeconds)); yield return null; }
        _group.alpha = b;
    }

    // ------------------------------------------------------------------ the look (used once to make the prefab)

    static readonly Color Gold = new Color(0.86f, 0.70f, 0.38f, 1f);

    public void BuildHierarchy(TMP_FontAsset font)
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 32100;   // above SceneFader (32000)
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
        var group = gameObject.AddComponent<CanvasGroup>(); group.alpha = 0f; group.blocksRaycasts = false; group.interactable = false;
        var root = (RectTransform)transform; root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.offsetMin = root.offsetMax = Vector2.zero;

        var title = new GameObject("Title", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        title.transform.SetParent(root, false);
        if (font != null) title.font = font;
        title.fontSize = 84f; title.color = Gold; title.fontStyle = FontStyles.Bold; title.alignment = TextAlignmentOptions.Center;
        title.characterSpacing = 14f; title.textWrappingMode = TextWrappingModes.NoWrap; title.raycastTarget = false;
        title.enableAutoSizing = true; title.fontSizeMax = 84f; title.fontSizeMin = 40f;
        var tr = title.rectTransform; tr.anchorMin = new Vector2(0.2f, 0.42f); tr.anchorMax = new Vector2(0.8f, 0.58f); tr.offsetMin = tr.offsetMax = Vector2.zero;
        Line(root, "TopLine", 0.6f); Line(root, "BottomLine", 0.4f);
    }

    static void Line(RectTransform parent, string name, float y)
    {
        var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(parent, false);
        r.anchorMin = new Vector2(0.38f, y); r.anchorMax = new Vector2(0.62f, y); r.sizeDelta = new Vector2(0f, 2f); r.anchoredPosition = Vector2.zero;
        var img = r.gameObject.AddComponent<Image>(); img.color = new Color(Gold.r, Gold.g, Gold.b, 0.7f); img.raycastTarget = false;
    }
}
