using TMPro;
using UnityEngine;

/// <summary>
/// Gilded text with a light sweep: the letters get a gold gradient (dark at the bottom, pale at the top) and every
/// few seconds a bright band runs across them from left to right, like light catching polished metal (the VICTORY
/// title). Done with the text's vertex colours, so it needs no special shader or material (safe in builds).
/// </summary>
[RequireComponent(typeof(TMP_Text))]
public class TextGoldShine : MonoBehaviour
{
    public Color goldTop = new Color(1f, 0.93f, 0.66f, 1f);
    public Color goldBottom = new Color(0.72f, 0.46f, 0.16f, 1f);
    public Color shineColor = new Color(1f, 1f, 0.92f, 1f);
    [Tooltip("Seconds the band takes to cross the text.")] public float sweepSeconds = 0.9f;
    [Tooltip("Seconds between two sweeps.")] public float interval = 3.2f;
    [Tooltip("Width of the band, as a fraction of the text's width.")] [Range(0.05f, 0.6f)] public float bandWidth = 0.18f;
    [Tooltip("Slant of the band (0 = vertical).")] public float slant = 0.35f;

    TMP_Text _text;
    float _t0;

    void OnEnable() { _text = GetComponent<TMP_Text>(); _t0 = Time.unscaledTime; }

    /// <summary>Starts a sweep now (e.g. when the banner lands).</summary>
    public void SweepNow() { _t0 = Time.unscaledTime; }

    void LateUpdate()
    {
        if (_text == null) return;
        _text.ForceMeshUpdate();
        TMP_TextInfo info = _text.textInfo;
        if (info.characterCount == 0) return;

        Bounds b = _text.textBounds;
        float w = Mathf.Max(1f, b.size.x), h = Mathf.Max(1f, b.size.y);
        float cycle = Mathf.Max(sweepSeconds, interval);
        float t = (Time.unscaledTime - _t0) % cycle;
        // band centre: from left of the text to its right, then rests off-screen until the next sweep
        float centre = t < sweepSeconds ? Mathf.Lerp(-bandWidth, 1f + bandWidth, t / sweepSeconds) : -10f;

        for (int i = 0; i < info.characterCount; i++)
        {
            TMP_CharacterInfo c = info.characterInfo[i];
            if (!c.isVisible) continue;
            int mi = c.materialReferenceIndex, vi = c.vertexIndex;
            Color32[] cols = info.meshInfo[mi].colors32;
            Vector3[] verts = info.meshInfo[mi].vertices;
            for (int v = 0; v < 4; v++)
            {
                Vector3 p = verts[vi + v];
                float u = (p.x - b.min.x) / w, k = (p.y - b.min.y) / h;
                Color col = Color.Lerp(goldBottom, goldTop, k);
                float d = Mathf.Abs(u + (k - 0.5f) * slant - centre) / bandWidth;
                float shine = Mathf.Clamp01(1f - d);
                col = Color.Lerp(col, shineColor, shine * shine * 0.95f);
                col.a = _text.color.a;
                cols[vi + v] = col;
            }
        }
        _text.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
    }
}
