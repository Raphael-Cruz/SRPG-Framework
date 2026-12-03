using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Keeps a button drawn with its picture's own proportions (never squashed): its height follows its width and the
/// sprite's aspect (through a LayoutElement when a layout group places it, else its own height). Its label is centred
/// on the capital letters (small caps no longer sit high in the button). Put it on the button (the Image).
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(Image))]
public class ButtonShape : MonoBehaviour
{
    [Tooltip("Height / width of the picture (0 = read from the sprite).")]
    public float aspect = 0f;
    [Tooltip("Room left and right of the label, as a part of the button's width.")]
    [Range(0f, 0.3f)] public float labelSidePad = 0.13f;
    [Tooltip("Room above and below the label, as a part of the button's height.")]
    [Range(0f, 0.4f)] public float labelTopPad = 0.24f;

    Image _img;
    LayoutElement _le;
    float _lastW = -1f;

    float Aspect()
    {
        if (aspect > 0f) return aspect;
        if (_img == null) _img = GetComponent<Image>();
        Sprite s = _img != null ? _img.sprite : null;
        return s != null && s.rect.width > 0f ? s.rect.height / s.rect.width : 0.29f;
    }

    void OnEnable() { _lastW = -1f; Apply(); }
    void OnRectTransformDimensionsChange() { Apply(); }

    void Apply()
    {
        var rt = transform as RectTransform;
        if (rt == null) return;
        float w = rt.rect.width;
        if (w <= 1f || Mathf.Abs(w - _lastW) < 0.5f) return;
        _lastW = w;
        if (_img == null) _img = GetComponent<Image>();
        if (_img != null && _img.type == Image.Type.Sliced) { CentreLabel(w, rt.rect.height); return; }   // 9-sliced art stretches well: only the label
        float h = Mathf.Round(w * Aspect());
        LayoutGroup parentLayout = rt.parent != null ? rt.parent.GetComponent<LayoutGroup>() : null;
        if (parentLayout != null)
        {
            if (_le == null) _le = GetComponent<LayoutElement>();
            if (_le == null) _le = gameObject.AddComponent<LayoutElement>();
            if (!Mathf.Approximately(_le.preferredHeight, h)) { _le.preferredHeight = h; _le.minHeight = h; }
        }
        // a layout that does not set its children's height (or no layout): the button's own height
        var hv = parentLayout as HorizontalOrVerticalLayoutGroup;
        bool layoutSetsHeight = hv != null ? hv.childControlHeight : parentLayout != null;
        if (!layoutSetsHeight && rt.anchorMin.y == rt.anchorMax.y && !Mathf.Approximately(rt.sizeDelta.y, h))
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, h);
        CentreLabel(w, h);
    }

    void CentreLabel(float w, float h)
    {
        Transform l = transform.Find("Label");
        TMP_Text t = l != null ? l.GetComponent<TMP_Text>() : null;
        if (t == null) { var all = GetComponentsInChildren<TMP_Text>(true); if (all.Length == 1) t = all[0]; }
        if (t == null) return;
        var r = t.rectTransform;
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(w * labelSidePad, h * labelTopPad);
        r.offsetMax = new Vector2(-w * labelSidePad, -h * labelTopPad);
        t.alignment = TextAlignmentOptions.Capline;            // centred on the capitals, not on the font's whole line
        t.textWrappingMode = TextWrappingModes.NoWrap;
        if (!t.enableAutoSizing) TextFit.Auto(t, 0.5f);
        t.fontSizeMax = Mathf.Max(t.fontSizeMin, Mathf.Round(h * 0.42f));   // grows with the button, stays inside it
    }
}
