using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One game tip / tutorial screen (shown by TipsUI): a category line ("TUTORIAL") and one or more pages.
/// Each page = a picture (left, inside the frame window) + a title (the plate) + the text (right panel).
/// Texts are English + Portuguese. The body accepts rich text: &lt;b&gt;bold&lt;/b&gt;, &lt;color=#D9A85B&gt;gold&lt;/color&gt;.
/// Buttons: write {CONFIRM}, {CANCEL}, {BACK}, {MENU}... and the player sees his own (E / A, Esc / B...): InputGlyphs.
/// Create: Assets > Create > SRPG > UI > Tip. Show it with the scenario action "Show Tip" or TipsUI.Open(tip).
/// </summary>
[CreateAssetMenu(menuName = "SRPG/UI/Tip", fileName = "Tip")]
public class TipData : ScriptableObject
{
    [Tooltip("Small line above the text, e.g. TUTORIAL. The page counter (1/3) is added after it.")]
    public LocalizedText category = new LocalizedText("TUTORIAL", "TUTORIAL");
    public List<TipPage> pages = new List<TipPage>();
}

[Serializable]
public class TipPage
{
    [Tooltip("Picture shown in the frame window (it fills the window, keeping its proportions).")]
    public Sprite image;
    public LocalizedText title;
    [Tooltip("Main text, English.")]
    [TextArea(4, 12)] public string bodyEn;
    [Tooltip("Main text, Portuguese (empty = the English one).")]
    [TextArea(4, 12)] public string bodyPt;

    public string Body => new LocalizedText(bodyEn, bodyPt).Current;
}
