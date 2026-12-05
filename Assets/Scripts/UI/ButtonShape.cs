using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Keeps a button drawn with its picture's own proportions (never squashed): its height follows its width and the
/// sprite's aspect (through a LayoutElement when a layout group places it, else its own height). Its label is centred
/// on the capital letters (small caps no longer sit high in the button). Put it on the button (the Image).
/// A 9-sliced button (Image Type = Sliced: a width set by its text or a list) keeps any width, and its picture is
/// scaled to the button's HEIGHT (Pixels Per Unit Multiplier): the ends keep their true shape, only the middle
/// stretches sideways - never squashed, whatever the height.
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
    [Tooltip("Sliced buttons: the picture is scaled to the button's height (its ends keep their shape).")]
    public bool fitSlicesToHeight = true;
    [Tooltip("Places and sizes the Label child (off for a plate whose text is placed by someone else, e.g. InteractPrompt).")]
    public bool centreLabel = true;

    Image _img;
    LayoutElement _le;
    float _lastW = -1f, _lastH = -1f;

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
        float w = rt.rect.width, hNow = rt.rect.height;
        if (w <= 1f || (Mathf.Abs(w - _lastW) < 0.5f && Mathf.Abs(hNow - _lastH) < 0.5f)) return;
        _lastW = w; _lastH = hNow;
        if (_img == null) _img = GetComponent<Image>();
        if (_img != null && _img.type == Image.Type.Sliced)
        {
            FitSlices(hNow);
            CentreLabel(w, hNow);                 // 9-sliced art: any width, the label inside
            return;
        }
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

    // the whole picture fits the button's height: the sliced ends are drawn at their true proportions
    void FitSlices(float h)
    {
        if (!fitSlicesToHeight || _img == null || _img.sprite == null || h <= 1f) return;
        Sprite s = _img.sprite;
        Canvas c = _img.canvas;
        float refPpu = c != null ? c.referencePixelsPerUnit : 100f;
        float m = s.rect.height * refPpu / Mathf.Max(1f, s.pixelsPerUnit) / h;
        if (!Mathf.Approximately(_img.pixelsPerUnitMultiplier, m)) _img.pixelsPerUnitMultiplier = m;
    }

    void CentreLabel(float w, float h)
    {
        if (!centreLabel) return;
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
