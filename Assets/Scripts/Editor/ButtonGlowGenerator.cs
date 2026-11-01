using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tools > UI > Button Glow Generator. From the NORMAL button image, makes the glowing version by itself (a PNG saved
/// next to the original with the suffix "_Glow") and puts it in the "Highlighted Sprite" of the button's MenuButtonVisual.
/// So only the normal button has to be drawn.
///
/// How the glow is made: the bright parts of the picture (the golden frame) are made brighter and warmer, and a soft
/// blurred warm light is added around and over them (also into the transparent margin of the image, as far as the
/// image reaches). The original file is never changed.
///
/// Use: select the button object(s) in the Hierarchy (they must have an Image with the normal sprite) or the sprite
/// file(s) in the Project, adjust the numbers if you like, and click Generate.
/// </summary>
public class ButtonGlowGenerator : EditorWindow
{
    [MenuItem("Tools/UI/Button Glow Generator")]
    static void Open() { GetWindow<ButtonGlowGenerator>("Button Glow"); }

    Color glowColor = new Color(1f, 0.62f, 0.15f, 1f);
    float brightThreshold = 0.30f;   // pixels brighter than this count as "gold" and glow
    float brighten = 0.9f;           // how much the gold itself gets brighter
    float glowStrength = 1.7f;       // strength of the soft light
    int glowRadius = 10;             // spread of the soft light, in pixels of the image
    bool assignToButtons = true;

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Select button objects (Hierarchy) or sprite files (Project), then Generate.", MessageType.Info);
        glowColor = EditorGUILayout.ColorField("Glow color", glowColor);
        brightThreshold = EditorGUILayout.Slider("Bright threshold", brightThreshold, 0f, 0.9f);
        brighten = EditorGUILayout.Slider("Brighten the gold", brighten, 0f, 3f);
        glowStrength = EditorGUILayout.Slider("Soft light strength", glowStrength, 0f, 4f);
        glowRadius = EditorGUILayout.IntSlider("Soft light radius (px)", glowRadius, 1, 40);
        assignToButtons = EditorGUILayout.Toggle("Assign to MenuButtonVisual", assignToButtons);
        if (GUILayout.Button("Generate", GUILayout.Height(30))) Generate();
    }

    void Generate()
    {
        int made = 0;
        foreach (var go in Selection.gameObjects)
        {
            var img = go.GetComponent<Image>();
            if (img == null || img.sprite == null) continue;
            var glow = MakeGlow(img.sprite);
            if (glow == null) continue;
            made++;
            if (!assignToButtons) continue;
            var visual = go.GetComponent<MenuButtonVisual>();
            if (visual == null) visual = Undo.AddComponent<MenuButtonVisual>(go);
            var so = new SerializedObject(visual);
            so.FindProperty("normalSprite").objectReferenceValue = img.sprite;
            so.FindProperty("highlightedSprite").objectReferenceValue = glow;
            so.ApplyModifiedProperties();
        }
        foreach (var obj in Selection.objects)
        {
            if (obj is Sprite sp) { if (MakeGlow(sp) != null) made++; }
            else if (obj is Texture2D tex)
            {
                var s = AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GetAssetPath(tex));
                if (s != null && MakeGlow(s) != null) made++;
            }
        }
        Debug.Log("[ButtonGlow] " + made + " glow sprite(s) made.");
    }

    Sprite MakeGlow(Sprite source)
    {
        string path = AssetDatabase.GetAssetPath(source.texture);
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) { Debug.LogWarning("[ButtonGlow] Sprite has no file: " + source.name); return null; }
        if (path.EndsWith("_Glow.png")) { Debug.LogWarning("[ButtonGlow] That already is a glow sprite: " + path); return null; }

        var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        src.LoadImage(File.ReadAllBytes(path));
        int w = src.width, h = src.height;
        Color[] px = src.GetPixels();
        Object.DestroyImmediate(src);

        // 1) the "gold" mask: bright and opaque pixels
        float[] mask = new float[w * h];
        for (int i = 0; i < px.Length; i++)
        {
            float lum = px[i].r * 0.3f + px[i].g * 0.59f + px[i].b * 0.11f;
            mask[i] = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(brightThreshold, Mathf.Min(1f, brightThreshold + 0.4f), lum)) * px[i].a;
        }

        // 2) soft light = the mask blurred a few times
        float[] glow = (float[])mask.Clone();
        for (int pass = 0; pass < 3; pass++) BoxBlur(glow, w, h, glowRadius);

        // 3) mix: brighter gold + warm light added over and around it
        var outPx = new Color[px.Length];
        for (int i = 0; i < px.Length; i++)
        {
            Color c = px[i];
            float g = Mathf.Clamp01(glow[i] * glowStrength);
            Vector3 rgb = new Vector3(c.r, c.g, c.b) * (1f + brighten * mask[i]);
            rgb += new Vector3(glowColor.r, glowColor.g, glowColor.b) * g;
            float a = Mathf.Max(c.a, g * glowColor.a);
            outPx[i] = new Color(Mathf.Clamp01(rgb.x), Mathf.Clamp01(rgb.y), Mathf.Clamp01(rgb.z), a);
        }

        var result = new Texture2D(w, h, TextureFormat.RGBA32, false);
        result.SetPixels(outPx);
        result.Apply();
        string outPath = Path.Combine(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path) + "_Glow.png").Replace('\\', '/');
        File.WriteAllBytes(outPath, result.EncodeToPNG());
        Object.DestroyImmediate(result);
        AssetDatabase.ImportAsset(outPath);

        // same import settings as the original (sprite mode, 9-slice borders, pixels per unit...)
        var from = (TextureImporter)AssetImporter.GetAtPath(path);
        var to = (TextureImporter)AssetImporter.GetAtPath(outPath);
        if (from != null && to != null)
        {
            to.textureType = TextureImporterType.Sprite;
            to.spriteImportMode = SpriteImportMode.Single;
            to.spritePixelsPerUnit = from.spritePixelsPerUnit;
            to.spriteBorder = from.spriteBorder;
            to.alphaIsTransparency = true;
            to.mipmapEnabled = from.mipmapEnabled;
            to.filterMode = from.filterMode;
            to.maxTextureSize = from.maxTextureSize;
            to.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(outPath);
    }

    static void BoxBlur(float[] data, int w, int h, int r)
    {
        var tmp = new float[data.Length];
        float inv = 1f / (2 * r + 1);
        for (int y = 0; y < h; y++)           // horizontal
        {
            float sum = 0f;
            for (int x = -r; x <= r; x++) sum += data[y * w + Mathf.Clamp(x, 0, w - 1)];
            for (int x = 0; x < w; x++)
            {
                tmp[y * w + x] = sum * inv;
                sum += data[y * w + Mathf.Min(w - 1, x + r + 1)] - data[y * w + Mathf.Max(0, x - r)];
            }
        }
        for (int x = 0; x < w; x++)           // vertical
        {
            float sum = 0f;
            for (int y = -r; y <= r; y++) sum += tmp[Mathf.Clamp(y, 0, h - 1) * w + x];
            for (int y = 0; y < h; y++)
            {
                data[y * w + x] = sum * inv;
                sum += tmp[Mathf.Min(h - 1, y + r + 1) * w + x] - tmp[Mathf.Max(0, y - r) * w + x];
            }
        }
    }
}
