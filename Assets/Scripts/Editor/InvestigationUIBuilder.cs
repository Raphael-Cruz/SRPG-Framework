using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// Makes the investigation's assets: the clue card and notebook prefabs (Resources/UI/Investigation), the Instinct
/// overlay, the Instinct marker prefab and volume profile (Resources/Investigation) and their textures
/// (Art/Investigation). Prefabs that already exist are left alone (yours to edit) unless "Rebuild" is used.
/// </summary>
public static class InvestigationUIBuilder
{
    const string Art = "Assets/Art/Investigation";
    const string UIDir = "Assets/Resources/UI/Investigation";
    const string ResDir = "Assets/Resources/Investigation";

    [MenuItem("Tools/SRPG/Investigation/Build Missing Assets")]
    public static void BuildMissingMenu() { Debug.Log("[Investigation] " + Build(false)); }

    [MenuItem("Tools/SRPG/Investigation/Rebuild UI Prefabs (overwrite)")]
    public static void RebuildMenu() { Debug.Log("[Investigation] " + Build(true)); }

    public static string Build(bool overwrite)
    {
        Directory.CreateDirectory(Art); Directory.CreateDirectory(UIDir); Directory.CreateDirectory(ResDir);
        var log = new System.Text.StringBuilder();
        Sprite glow = Tex("T_InstinctGlow", 128, GlowPixel, true);
        Sprite vignette = Tex("T_InstinctVignette", 512, VignettePixel, false);
        Tex("T_Footprint", 128, FootPixel, true);
        Tex("T_ChalkChain", 128, ChainPixel, true);

        if (overwrite || !Exists(ResDir + "/InstinctMarker.prefab")) { Marker(glow); log.Append("marker "); }
        if (overwrite || !Exists(ResDir + "/InstinctProfile.asset")) { Profile(); log.Append("profile "); }
        if (overwrite || !Exists(UIDir + "/InstinctOverlay.prefab")) { Overlay(vignette); log.Append("overlay "); }
        if (overwrite || !Exists(UIDir + "/ClueCard.prefab")) { ClueCard(); log.Append("cluecard "); }
        if (overwrite || !Exists(UIDir + "/ChoicePanel.prefab")) { ChoicePanel(); log.Append("choicepanel "); }
        TraceMaterial("M_InstinctFootprint", "T_Footprint");
        TraceMaterial("M_InstinctChalk", "T_ChalkChain");
        AssetDatabase.SaveAssets();
        return "built: " + log;
    }

    static bool Exists(string p) => File.Exists(p);

    // ------------------------------------------------------------------ textures

    delegate Color Pix(float x, float y);

    static Color GlowPixel(float x, float y)
    {
        float dx = Mathf.Abs(x - 0.5f) * 2f, dy = Mathf.Abs(y - 0.5f) * 2f;
        float diamond = 1f - (dx + dy);                         // a diamond
        float core = Mathf.Clamp01(diamond * 3f);
        float halo = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy)) * 0.55f;
        float ring = Mathf.Clamp01(1f - Mathf.Abs(diamond - 0.12f) * 18f) * 0.8f;
        float a = Mathf.Clamp01(Mathf.Max(core, Mathf.Max(halo * halo, ring)));
        return new Color(1f, 1f, 1f, a);
    }

    static Color VignettePixel(float x, float y)
    {
        float dx = (x - 0.5f) * 2f, dy = (y - 0.5f) * 2f;
        float r = Mathf.Sqrt(dx * dx * 0.8f + dy * dy);
        float a = Mathf.SmoothStep(0.45f, 1.25f, r);
        return new Color(1f, 1f, 1f, a);
    }

    static Color FootPixel(float x, float y)
    {
        // a boot print: sole ellipse + heel ellipse, soft edge
        float sole = Ell(x, y, 0.5f, 0.62f, 0.26f, 0.32f);
        float heel = Ell(x, y, 0.5f, 0.2f, 0.2f, 0.14f);
        float a = Mathf.Clamp01(Mathf.Max(sole, heel));
        return new Color(1f, 1f, 1f, a);
    }

    static Color ChainPixel(float x, float y)
    {
        // two chain links, the right one broken (a gap)
        float l1 = LinkRing(x, y, 0.33f, 0.5f);
        float l2 = LinkRing(x, y, 0.67f, 0.5f);
        if (x > 0.62f && x < 0.72f && y > 0.55f) l2 = 0f;      // the break
        float a = Mathf.Clamp01(Mathf.Max(l1, l2));
        return new Color(1f, 1f, 1f, a);
    }

    static float Ell(float x, float y, float cx, float cy, float rx, float ry)
    {
        float d = ((x - cx) * (x - cx)) / (rx * rx) + ((y - cy) * (y - cy)) / (ry * ry);
        return Mathf.Clamp01((1f - d) * 4f);
    }

    static float LinkRing(float x, float y, float cx, float cy)
    {
        float d = Mathf.Sqrt(((x - cx) * (x - cx)) / (0.2f * 0.2f) + ((y - cy) * (y - cy)) / (0.12f * 0.12f));
        return Mathf.Clamp01(1f - Mathf.Abs(d - 1f) * 5f);
    }

    static Sprite Tex(string name, int size, Pix f, bool clamp)
    {
        string path = Art + "/" + name + ".png";
        if (!File.Exists(path))
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    t.SetPixel(x, y, f((x + 0.5f) / size, (y + 0.5f) / size));
            t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = true;
            imp.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Clamp;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static Material TraceMaterial(string name, string tex)
    {
        string path = Art + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "/" + tex + ".png"));
        m.SetColor("_BaseColor", new Color(0.55f, 0.8f, 1f, 1f));
        m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f); m.renderQueue = (int)RenderQueue.Transparent;
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent");
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    // ------------------------------------------------------------------ world marker + volume

    static void Marker(Sprite glow)
    {
        string matPath = ResDir + "/M_InstinctMarker.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("SRPG/Instinct Marker"));
            AssetDatabase.CreateAsset(mat, matPath);
        }
        mat.SetTexture("_BaseMap", glow.texture);
        EditorUtility.SetDirty(mat);

        var root = new GameObject("InstinctMarker");
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Quad";
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(root.transform, false);
        var r = quad.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        var lgo = new GameObject("Glow");
        lgo.transform.SetParent(root.transform, false);
        var l = lgo.AddComponent<Light>();
        l.type = LightType.Point; l.range = 2.2f; l.intensity = 0f; l.shadows = LightShadows.None;
        var m = root.AddComponent<InstinctMarker>();
        m.glow = l;
        PrefabUtility.SaveAsPrefabAsset(root, ResDir + "/InstinctMarker.prefab");
        Object.DestroyImmediate(root);
    }

    static void Profile()
    {
        string path = ResDir + "/InstinctProfile.asset";
        var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (p == null) { p = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(p, path); }
        foreach (var c in p.components.ToArray()) { p.Remove(c.GetType()); Object.DestroyImmediate(c, true); }
        var ca = p.Add<ColorAdjustments>(true);
        ca.saturation.Override(-70f); ca.contrast.Override(18f); ca.postExposure.Override(-0.25f);
        ca.colorFilter.Override(new Color(0.82f, 0.92f, 1.08f));
        var v = p.Add<Vignette>(true);
        v.intensity.Override(0.38f); v.smoothness.Override(0.55f); v.color.Override(new Color(0.02f, 0.05f, 0.1f));
        foreach (var c in p.components) AssetDatabase.AddObjectToAsset(c, p);
        EditorUtility.SetDirty(p);
    }

    // ------------------------------------------------------------------ UI helpers

    static TMP_FontAsset Font => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Fonts/EBGaramond-VariableFont_wght SDF.asset");
    static Sprite Codex(string n) => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/UI/Codex/" + n + ".png");

    static Sprite FindSprite(string name)
    {
        foreach (string g in AssetDatabase.FindAssets(name + " t:Sprite"))
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(p)) if (o is Sprite s && s.name == name) return s;
        }
        return null;
    }

    static GameObject Canvas(string name, int order)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var c = go.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = order;
        var s = go.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        s.referenceResolution = new Vector2(1920, 1080); s.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; s.matchWidthOrHeight = 1f;
        go.AddComponent<GraphicRaycaster>();
        go.AddComponent<CanvasGroup>();
        return go;
    }

    static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = anchor; rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        return rt;
    }

    static RectTransform Stretch(Transform parent, string name)
    {
        var rt = Rect(parent, name, Vector2.zero, Vector2.zero, Vector2.zero);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.sizeDelta = Vector2.zero;
        return rt;
    }

    static Image Img(RectTransform rt, Sprite s, Color c, bool sliced = false)
    {
        var i = rt.gameObject.AddComponent<Image>();
        i.sprite = s; i.color = c; i.raycastTarget = false;
        if (sliced && s != null && s.border != Vector4.zero) i.type = Image.Type.Sliced;
        return i;
    }

    static TMP_Text Text(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, float fs, Color col,
                         TextAlignmentOptions align, string sample, float min = 12f)
    {
        var rt = Rect(parent, name, anchor, pos, size);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.font = Font; t.fontSize = fs; t.color = col; t.alignment = align; t.text = sample;
        t.enableAutoSizing = true; t.fontSizeMax = fs; t.fontSizeMin = min;
        t.textWrappingMode = TextWrappingModes.Normal; t.overflowMode = TextOverflowModes.Ellipsis;
        t.raycastTarget = false;
        return t;
    }

    static readonly Color Gold = new Color(0.86f, 0.66f, 0.38f, 1f);
    static readonly Color Parchment = new Color(0.94f, 0.88f, 0.74f, 1f);
    static readonly Color Body = new Color(0.86f, 0.81f, 0.71f, 1f);
    static readonly Color Muted = new Color(0.76f, 0.72f, 0.64f, 1f);
    static readonly Color Cold = new Color(0.62f, 0.8f, 0.95f, 1f);

    // ------------------------------------------------------------------ overlay

    static void Overlay(Sprite vignette)
    {
        GameObject root = Canvas("InstinctOverlay", 20);
        Object.DestroyImmediate(root.GetComponent<GraphicRaycaster>());
        var group = root.GetComponent<CanvasGroup>(); group.alpha = 0f; group.blocksRaycasts = false; group.interactable = false;
        Img(Stretch(root.transform, "Tint"), null, new Color(0.1f, 0.22f, 0.38f, 0.12f));
        Img(Stretch(root.transform, "Vignette"), vignette, new Color(0.2f, 0.42f, 0.66f, 0.7f));
        PrefabUtility.SaveAsPrefabAsset(root, UIDir + "/InstinctOverlay.prefab");
        Object.DestroyImmediate(root);
    }

    // ------------------------------------------------------------------ clue card

    static void ClueCard()
    {
        GameObject root = Canvas("ClueCard", 900);
        var group = root.GetComponent<CanvasGroup>(); group.alpha = 0f;
        Img(Stretch(root.transform, "Dim"), null, new Color(0f, 0f, 0f, 0.45f)).raycastTarget = true;
        RectTransform panel = Rect(root.transform, "Panel", new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(1040f, 600f));
        Img(panel, Codex("codex_frame"), Color.white);
        Text(panel, "Header", new Vector2(0.5f, 1f), new Vector2(0f, -98f), new Vector2(520f, 36f), 25f, Gold, TextAlignmentOptions.Center, "NOVA PISTA");
        Text(panel, "Kind", new Vector2(0.5f, 1f), new Vector2(0f, -157f), new Vector2(620f, 24f), 16f, Cold, TextAlignmentOptions.Center, "OBJETO");
        Text(panel, "Title", new Vector2(0.5f, 1f), new Vector2(0f, -192f), new Vector2(760f, 52f), 36f, Parchment, TextAlignmentOptions.Center, "Título da pista");
        Sprite line = FindSprite("codex_line_h_0");
        if (line != null) Img(Rect(panel, "Separator", new Vector2(0.5f, 1f), new Vector2(0f, -228f), new Vector2(620f, 20f)), line, Color.white);
        Text(panel, "Text", new Vector2(0.5f, 1f), new Vector2(0f, -322f), new Vector2(720f, 160f), 24f, Body, TextAlignmentOptions.Top, "Texto da pista.");
        Text(panel, "Thought", new Vector2(0.5f, 1f), new Vector2(0f, -452f), new Vector2(700f, 84f), 23f, Cold, TextAlignmentOptions.Top, "<i>Pensamento do Gunnar.</i>");
        var ui = root.AddComponent<ClueCardUI>();
        ui.sound = FindClip("page", "paper", "book");
        PrefabUtility.SaveAsPrefabAsset(root, UIDir + "/ClueCard.prefab");
        Object.DestroyImmediate(root);
    }

    static AudioClip FindClip(params string[] words)
    {
        foreach (string w in words)
            foreach (string g in AssetDatabase.FindAssets(w + " t:AudioClip"))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (p.StartsWith("Assets/")) return AssetDatabase.LoadAssetAtPath<AudioClip>(p);
            }
        return null;
    }

    // ------------------------------------------------------------------ notebook

    // ------------------------------------------------------------------ a list to choose from

    static void ChoicePanel()
    {
        GameObject root = Canvas("ChoicePanel", 890);
        root.GetComponent<CanvasGroup>().alpha = 0f;
        Img(Stretch(root.transform, "Dim"), null, new Color(0f, 0f, 0f, 0.35f)).raycastTarget = true;
        RectTransform panel = Rect(root.transform, "Panel", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1120f, 720f));
        Img(panel, Codex("codex_frame"), Color.white);
        Sprite btn = Codex("button_desactived"), btnOn = Codex("button_active");
        Text(panel, "Title", new Vector2(0.5f, 1f), new Vector2(0f, -102f), new Vector2(700f, 38f), 29f, Parchment, TextAlignmentOptions.Center, "Título");
        Text(panel, "Text", new Vector2(0.5f, 1f), new Vector2(0f, -135f), new Vector2(720f, 26f), 18f, Muted, TextAlignmentOptions.Center, "Texto.");
        RectTransform content = Rect(panel, "Content", new Vector2(0.5f, 1f), new Vector2(0f, -192f), new Vector2(880f, 420f));
        content.pivot = new Vector2(0.5f, 1f);
        var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 8f; vlg.childForceExpandHeight = false; vlg.childControlHeight = true; vlg.childControlWidth = true;
        RectTransform row = Rect(content, "RowTemplate", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(860f, 60f));
        Image ri = Img(row, btn, Color.white); ri.raycastTarget = true;
        row.gameObject.AddComponent<Button>().targetGraphic = ri;
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = 60f;
        Text(row, "Mark", new Vector2(0f, 1f), new Vector2(78f, -30f), new Vector2(26f, 34f), 24f, Gold, TextAlignmentOptions.Center, "•");
        Text(row, "Label", new Vector2(0.5f, 1f), new Vector2(16f, -28f), new Vector2(680f, 38f), 22f, Body, TextAlignmentOptions.Left, "Opção");
        Text(row, "Info", new Vector2(0.5f, 1f), new Vector2(-4f, -85f), new Vector2(640f, 48f), 17f, Muted, TextAlignmentOptions.TopLeft, "Explicação.");
        var ui = root.AddComponent<ChoicePanelUI>();
        ui.rowSprite = btn; ui.rowSpriteSelected = btnOn;
        PrefabUtility.SaveAsPrefabAsset(root, UIDir + "/ChoicePanel.prefab");
        Object.DestroyImmediate(root);
    }
}
