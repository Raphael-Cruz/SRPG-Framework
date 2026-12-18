using TMPro;
using UnityEngine;

/// <summary>
/// The "----<> HEADER <>----" of the info banners (quest toast, tips): keeps the two diamonds just outside the
/// header's text, whatever its length ("DICA", "NOVA MISSÃO", "MISSÃO CONCLUÍDA"), with the hairlines going out
/// from them. Put it on the header text; the four parts are its siblings.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(TMP_Text))]
public class HeaderOrnaments : MonoBehaviour
{
    public RectTransform leftDiamond, rightDiamond, leftLine, rightLine;
    [Tooltip("Space between the text and each diamond.")]
    public float gap = 22f;
    [Tooltip("Length of each hairline, from its diamond outwards.")]
    public float lineLength = 150f;

    TMP_Text _text;
    string _last;
    float _lastWidth = -1f;

    void LateUpdate()
    {
        if (_text == null) _text = GetComponent<TMP_Text>();
        if (_text == null) return;
        float w = string.IsNullOrEmpty(_text.text) ? 0f : _text.GetRenderedValues(true).x;
        if (float.IsNaN(w) || w < 0f) w = 0f;
        if (_text.text == _last && Mathf.Approximately(w, _lastWidth)) return;
        _last = _text.text; _lastWidth = w;

        var rt = (RectTransform)transform;
        // the text's centre in the parent's space (the header is stretched by anchors: use its local position)
        Vector3 centre = rt.localPosition + new Vector3((0.5f - rt.pivot.x) * rt.rect.width, (0.5f - rt.pivot.y) * rt.rect.height, 0f);
        float dx = w * 0.5f + gap;
        Place(leftDiamond, centre + new Vector3(-dx, 0f, 0f));
        Place(rightDiamond, centre + new Vector3(dx, 0f, 0f));
        float dHalf = leftDiamond != null ? leftDiamond.rect.width * 0.5f : 8f;
        PlaceLine(leftLine, centre + new Vector3(-dx - dHalf - lineLength * 0.5f, 0f, 0f));
        PlaceLine(rightLine, centre + new Vector3(dx + dHalf + lineLength * 0.5f, 0f, 0f));
        bool show = w > 0f;
        foreach (var p in new[] { leftDiamond, rightDiamond, leftLine, rightLine }) if (p != null && p.gameObject.activeSelf != show) p.gameObject.SetActive(show);
    }

    static void Place(RectTransform r, Vector3 local)
    {
        if (r == null) return;
        r.localPosition = new Vector3(local.x, local.y, r.localPosition.z);
    }

    void PlaceLine(RectTransform r, Vector3 local)
    {
        if (r == null) return;
        r.sizeDelta = new Vector2(lineLength, r.sizeDelta.y);
        Place(r, local);
    }
}
