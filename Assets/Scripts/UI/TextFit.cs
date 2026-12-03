using TMPro;
using UnityEngine;

/// <summary>
/// The game's text rule: every text fits inside its own box; when it doesn't, the font shrinks (never overflows).
/// Call TextFit.Auto(text) right after giving a text built in code its size: that size becomes the maximum and the
/// font only gets smaller when the text (a longer translation, a long name...) would not fit.
/// Texts made in the editor use the same thing: TextMeshPro's Auto Size, Max = the designed size.
/// </summary>
public static class TextFit
{
    /// <summary>Auto-size on: max = the current font size, min = minScale of it (never below 8).</summary>
    public static TMP_Text Auto(TMP_Text t, float minScale = 0.5f)
    {
        if (t == null) return t;
        float size = t.enableAutoSizing ? t.fontSizeMax : t.fontSize;
        t.enableAutoSizing = true;
        t.fontSizeMax = size;
        t.fontSizeMin = Mathf.Max(8f, Mathf.Round(size * minScale));
        return t;
    }

    /// <summary>Every text under a window (row templates included) follows the rule: texts already auto-sized keep
    /// their own min / max, the others get Auto (max = their designed size). Call it once when the window is bound.</summary>
    public static void All(GameObject root, float minScale = 0.5f)
    {
        if (root == null) return;
        foreach (TMP_Text t in root.GetComponentsInChildren<TMP_Text>(true))
        {
            if (!t.enableAutoSizing) Auto(t, minScale);
            if (t.overflowMode == TextOverflowModes.Overflow) t.overflowMode = TextOverflowModes.Ellipsis;   // never out of its box
        }
    }
}
