using TMPro;
using UnityEngine;

/// <summary>
/// Keeps a TextMeshPro text on ONE line inside the width of its box: when the text is wider than the box, the font
/// shrinks just enough to fit (never below Min Scale of the designed size); when it fits, it stays at the size you
/// set in the Inspector. Only the WIDTH is checked, so texts drawn a bit taller than their box keep their look.
/// It refits by itself whenever the text changes.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(TMP_Text))]
public class FitTextToWidth : MonoBehaviour
{
    [Tooltip("Smallest size allowed, as a fraction of the designed font size.")]
    [Range(0.1f, 1f)] public float minScale = 0.3f;
    [Tooltip("Part of the box width the text may use (below 1 keeps it away from a frame border the box reaches into).")]
    [Range(0.3f, 1f)] public float usableWidth = 1f;

    TMP_Text _text;
    float _designSize = -1f;
    string _last;
    float _lastWidth = -1f;

    void Awake() { Init(); }

    void Init()
    {
        if (_text != null) return;
        _text = GetComponent<TMP_Text>();
        _designSize = _text.enableAutoSizing ? _text.fontSizeMax : _text.fontSize;
        _text.enableAutoSizing = false;
        _text.textWrappingMode = TextWrappingModes.NoWrap;
    }

    /// <summary>Width the text may use: the text area (box minus its margins; a negative margin gives more room).</summary>
    public float AvailableWidth => (_text.rectTransform.rect.width - _text.margin.x - _text.margin.z) * usableWidth;

    void LateUpdate()
    {
        if (_text == null) return;
        float w = AvailableWidth;
        if (_text.text == _last && Mathf.Approximately(w, _lastWidth)) return;
        Fit();
    }

    /// <summary>Refits now (also called by itself when the text changes).</summary>
    public void Fit()
    {
        Init();
        _last = _text.text;
        _lastWidth = AvailableWidth;
        _text.fontSize = _designSize;
        if (string.IsNullOrEmpty(_last) || _lastWidth <= 1f) return;

        // width of the letters as drawn at the designed size
        _text.ForceMeshUpdate();
        float needed = _text.textBounds.size.x;
        if (needed > _lastWidth)
        {
            _text.fontSize = Mathf.Max(_designSize * minScale, _designSize * _lastWidth / needed * 0.98f);
            _text.ForceMeshUpdate();
        }
    }
}
