using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Finds the Image / texts of a slot by the names of its children, so slots made
// by hand need no manual wiring. Matching is case-insensitive and by "contains".
public static class SlotAutoBind
{
    private static bool LooksLikeFrame(string name)
    {
        string n = name.ToLowerInvariant();
        return n.Contains("frame") || n.Contains("border") || n.Contains("background") || n == "bg" || n.Contains("glow");
    }

    // Child Image named like "Icon"; otherwise the first Image below the root
    // that does not look like a frame/background.
    public static Image FindIcon(Transform root)
    {
        Image first = null;

        foreach (Image img in root.GetComponentsInChildren<Image>(true))
        {
            if (img.transform == root) continue;

            if (img.name.ToLowerInvariant().Contains("icon")) return img;
            if (first == null && !LooksLikeFrame(img.name)) first = img;
        }
        return first;
    }

    // The slot's own frame: a child Image named like "Frame"/"Border"/"Background",
    // otherwise the Image on the slot root itself.
    public static Image FindFrame(Transform root)
    {
        foreach (Image img in root.GetComponentsInChildren<Image>(true))
        {
            if (img.transform != root && LooksLikeFrame(img.name)) return img;
        }
        return root.GetComponent<Image>();
    }

    // The text whose object name contains the first key that matches anything
    // (keys are tried in the order given, so "cost" beats "ap").
    public static TMP_Text FindText(Transform root, params string[] keys)
    {
        TMP_Text[] all = root.GetComponentsInChildren<TMP_Text>(true);

        foreach (string key in keys)
            foreach (TMP_Text t in all)
                if (t.name.ToLowerInvariant().Contains(key)) return t;

        return null;
    }

    // The text whose object name is EXACTLY one of the names.
    public static TMP_Text FindTextExact(Transform root, params string[] names)
    {
        foreach (TMP_Text t in root.GetComponentsInChildren<TMP_Text>(true))
        {
            string n = t.name.ToLowerInvariant();
            foreach (string name in names)
                if (n == name) return t;
        }
        return null;
    }

    // Makes a text shrink to fit its box instead of wrapping/overflowing.
    // singleLine: names stay on one line; descriptions wrap and shrink as needed.
    public static void ShrinkToFit(TMP_Text text, bool singleLine)
    {
        if (text == null) return;

        if (!text.enableAutoSizing)
        {
            float max = text.fontSize;
            text.fontSizeMax = max;
            text.fontSizeMin = Mathf.Max(6f, max * 0.4f);
            text.enableAutoSizing = true;
        }

        text.textWrappingMode = singleLine ? TextWrappingModes.NoWrap : TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Overflow;
    }

    // All texts below the root in hierarchy order.
    public static List<TMP_Text> AllTexts(Transform root)
    {
        return new List<TMP_Text>(root.GetComponentsInChildren<TMP_Text>(true));
    }

    // True when the child is, or contains, one of the protected components.
    private static bool Holds(Transform child, Component[] protect)
    {
        if (protect == null) return false;
        foreach (Component c in protect)
            if (c != null && (c.transform == child || c.transform.IsChildOf(child))) return true;
        return false;
    }

    // Hides and destroys every child of a container (the template, if it lives there, is
    // only hidden). Hiding comes first because Destroy only takes effect at the end of the frame.
    public static void ClearContainer(Transform container, GameObject keepAsTemplate, params Component[] protect)
    {
        for (int i = container.childCount - 1; i >= 0; i--)
        {
            GameObject child = container.GetChild(i).gameObject;
            if (Holds(child.transform, protect)) continue; // e.g. a description box that lives in the container
            child.SetActive(false);

            if (child != keepAsTemplate)
                Object.Destroy(child);
        }
    }

    // After the rows are created: hides anything else left in the container (an empty
    // sample slot, the template, leftovers), so only real rows are visible.
    public static void HideEverythingExcept(Transform container, List<RectTransform> rows, params Component[] protect)
    {
        for (int i = 0; i < container.childCount; i++)
        {
            Transform child = container.GetChild(i);
            if (Holds(child, protect)) continue;
            if (!rows.Contains(child as RectTransform))
                child.gameObject.SetActive(false);
        }
    }

    private static readonly Color Normal = Color.white;
    private static readonly Color Disabled = new Color(0.55f, 0.55f, 0.55f, 0.85f);
    private static readonly Color Warning = new Color(1f, 0.4f, 0.4f);

    // Fills one row of a list window: finds its parts by object name and writes the data.
    //   frame -> "Frame"/"Border"/"Background" (or the root Image)     icon  -> "Icon"
    //   name  -> "...Name" / "Title"  (SkillName, ItemName)            value -> "Cost" / "Qnty" / "Qty" / "Amount" / "Count"
    //   label -> exactly "AP" / "SP" / "Label" (the small text next to the number)
    // Texts that are not name, value or label (e.g. a decorative "X") are left untouched.
    // usable = false dims the frame; valueWarning paints the number red (e.g. not enough AP).
    public static void Fill(Transform row, Sprite icon, string displayName, string value,
                            bool usable, bool valueWarning, string label = null)
    {
        Image frame = FindFrame(row);
        Image iconImage = FindIcon(row);

        TMP_Text nameText = FindText(row, "name", "nome", "title");
        TMP_Text valueText = FindText(row, "cost", "custo", "qnty", "quant", "qty", "amount", "count", "qtd", "value");
        TMP_Text labelText = label != null ? FindTextExact(row, "ap", "sp", "label", "type") : null;

        // Fallback by order when the names are not recognised.
        List<TMP_Text> texts = AllTexts(row);

        if (nameText == null)
            foreach (TMP_Text t in texts)
                if (t != valueText && t != labelText) { nameText = t; break; }

        if (valueText == null)
            for (int i = texts.Count - 1; i >= 0; i--)
                if (texts[i] != nameText && texts[i] != labelText) { valueText = texts[i]; break; }

        if (iconImage != null)
        {
            iconImage.sprite = icon;
            iconImage.enabled = icon != null;
        }

        if (nameText != null)
        {
            nameText.text = displayName;
            ShrinkToFit(nameText, true);
        }

        Color valueColor = valueWarning ? Warning : Normal;

        if (valueText != null)
        {
            valueText.text = value;
            valueText.color = valueColor;
        }

        if (labelText != null)
        {
            labelText.text = label;
            labelText.color = valueColor;
        }

        if (frame != null)
            frame.color = usable ? Normal : Disabled;
    }
}
