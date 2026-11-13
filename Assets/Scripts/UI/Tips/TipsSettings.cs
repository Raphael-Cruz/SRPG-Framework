using UnityEngine;
using TMPro;

/// <summary>
/// Look of the tips screen (TipsUI). The asset lives in Resources/UI/Tips/TipsSettings so it also works in the
/// built game. The rects are in PIXELS of the frame picture, measured from its TOP-LEFT corner
/// (x = left, y = top, z = right, w = bottom), so they stay right whatever the screen size.
/// </summary>
[CreateAssetMenu(menuName = "SRPG/UI/Tips Settings", fileName = "TipsSettings")]
public class TipsSettings : ScriptableObject
{
    [Header("Frame")]
    public Sprite frame;
    [Tooltip("Width of the whole frame picture on a 1920x1080 screen (the picture has empty margins on both sides).")]
    public float frameWidth = 1900f;
    [Range(0f, 1f)] public float backdropAlpha = 0.78f;

    [Header("Areas (frame picture pixels: left, top, right, bottom)")]
    public Vector4 pictureRect = new Vector4(262, 144, 1067, 796);
    public Vector4 titleRect = new Vector4(1152, 192, 1388, 255);
    public Vector4 headerRect = new Vector4(1110, 272, 1430, 306);
    public Vector4 bodyRect = new Vector4(1118, 318, 1424, 706);
    [Tooltip("The controls (previous / next / continue), at the bottom of the text panel.")]
    public Vector4 hintsRect = new Vector4(1108, 714, 1432, 770);
    [Tooltip("Centre of the page dots.")]
    public Vector2 dotsCenter = new Vector2(1270, 790);

    [Header("Text")]
    public TMP_FontAsset titleFont;
    public TMP_FontAsset bodyFont;
    public Color titleColor = new Color(0.95f, 0.82f, 0.56f);
    public Color headerColor = new Color(0.78f, 0.64f, 0.42f);
    public Color bodyColor = new Color(0.91f, 0.88f, 0.81f);
    public Color hintColor = new Color(0.8f, 0.76f, 0.68f, 0.9f);
    public float titleSize = 40f;
    public float headerSize = 22f;
    public float bodySize = 27f;
    public float hintSize = 19f;

    [Header("Page dots")]
    public Color dotOn = new Color(0.95f, 0.8f, 0.5f);
    public Color dotOff = new Color(0.45f, 0.4f, 0.33f, 0.8f);
    public float dotSize = 14f;
    public float dotSpacing = 30f;

    [Header("Timing")]
    public float fadeTime = 0.25f;
    [Tooltip("Presses are ignored for this long after the screen opens (the key that opened it must not skip it).")]
    public float inputDelay = 0.35f;

    public static TipsSettings Load() => Resources.Load<TipsSettings>("UI/Tips/TipsSettings");
}
