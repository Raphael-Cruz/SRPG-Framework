using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Tools > Minimap:
///  - Bake District Maps: photographs every exterior district from above (only that scene shown, no fog) and
///    keeps the picture + the world area it covers in Resources/UI/Minimap/Maps (MinimapData, named like the
///    scene). The scene frames itself from its buildings, or from a MinimapArea if it has one. Scenes that are not
///    open are opened on the side and closed again WITHOUT saving; open scenes are not changed.
///    A district that already has a map is SKIPPED (the maps are hand-painted over the bakes): only missing ones
///    are made.
///  - Build Minimap Prefab: makes the icons and Resources/UI/Minimap/MinimapUI (only the ones missing: an
///    existing prefab / icon is never replaced).
/// </summary>
public static class MinimapBaker
{
    const string Root = "Assets/Resources/UI/Minimap";
    const string MapsDir = Root + "/Maps";
    const string IconsDir = Root + "/Icons";
    const string PrefabPath = Root + "/MinimapUI.prefab";

    /// <summary>The districts with a minimap (interiors - the War Room, the mayor's office - have none).</summary>
    public static readonly string[] Districts = { "Kirkestrand", "Kirkestrand_Industrial", "Jernborough" };

    [MenuItem("Tools/Minimap/Bake District Maps")]
    public static void BakeAll()
    {
        var done = new List<string>();
        foreach (string s in Districts)
        {
            try { done.Add(Bake(s)); }
            catch (Exception e) { Debug.LogError("[Minimap] " + s + ": " + e); }
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[Minimap] baked:\n" + string.Join("\n", done));
    }

    public static string Bake(string sceneName)
    {
        // a map that exists is never replaced: the pictures are hand-painted from the first bakes, and the world area
        // in its MinimapData must keep matching the painting. Rename / move the old one away to bake a new one.
        if (File.Exists(MapsDir + "/" + sceneName + ".png") || File.Exists(MapsDir + "/" + sceneName + ".asset"))
            return sceneName + ": kept (a map already exists - not replaced)";
        string path = "Assets/Scenes/" + sceneName + ".unity";
        Scene scene = SceneManager.GetSceneByPath(path);
        var opened = new List<Scene>();
        if (!scene.isLoaded) { scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive); opened.Add(scene); }
        // the other districts are opened too: neighbours share the same world (the industrial quarter and
        // Kirkestrand's workers' district meet at the gate), so each map shows the streets around its edges as well
        foreach (string other in Districts)
        {
            string op = "Assets/Scenes/" + other + ".unity";
            if (other == sceneName || SceneManager.GetSceneByPath(op).isLoaded) continue;
            opened.Add(EditorSceneManager.OpenScene(op, OpenSceneMode.Additive));
        }

        var hidden = new List<Renderer>();
        Scene wasActive = SceneManager.GetActiveScene();
        bool fog = RenderSettings.fog;
        try
        {
            // only the districts in the picture (every other open scene - a battle map, the title - is hidden)
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene other = SceneManager.GetSceneAt(i);
                if (other == scene || !other.isLoaded || Array.IndexOf(Districts, other.name) >= 0) continue;
                foreach (GameObject r in other.GetRootGameObjects())
                    foreach (Renderer rd in r.GetComponentsInChildren<Renderer>())
                        if (rd.enabled) { rd.enabled = false; hidden.Add(rd); }
            }
            // helper boxes (BLOCKER walls...) are not part of the map
            foreach (string d in Districts)
            {
                Scene ds = SceneManager.GetSceneByPath("Assets/Scenes/" + d + ".unity");
                if (!ds.isLoaded) continue;
                foreach (GameObject r in ds.GetRootGameObjects())
                    foreach (Renderer rd in r.GetComponentsInChildren<Renderer>())
                        if (rd.enabled && IsHelper(rd)) { rd.enabled = false; hidden.Add(rd); }
            }
            SceneManager.SetActiveScene(scene);
            fog = RenderSettings.fog;
            RenderSettings.fog = false;

            Frame(scene, out Vector2 center, out float size, out float minY, out float maxY);
            int res = Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.RoundToInt(size * 4f)), 1024, 2048);
            Texture2D pic = Photograph(center, size, minY, maxY, res);
            Stylize(pic);

            Directory.CreateDirectory(MapsDir);
            string png = MapsDir + "/" + sceneName + ".png";
            File.WriteAllBytes(png, pic.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(pic);
            AssetDatabase.ImportAsset(png, ImportAssetOptions.ForceSynchronousImport);
            var imp = (TextureImporter)AssetImporter.GetAtPath(png);
            imp.textureType = TextureImporterType.Default;
            imp.mipmapEnabled = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.maxTextureSize = 2048;
            imp.alphaIsTransparency = false;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();

            string assetPath = MapsDir + "/" + sceneName + ".asset";
            var data = AssetDatabase.LoadAssetAtPath<MinimapData>(assetPath);
            if (data == null) { data = ScriptableObject.CreateInstance<MinimapData>(); AssetDatabase.CreateAsset(data, assetPath); }
            data.sceneName = sceneName;
            data.picture = AssetDatabase.LoadAssetAtPath<Texture2D>(png);
            data.worldMin = center - Vector2.one * size * 0.5f;
            data.worldSize = size;
            EditorUtility.SetDirty(data);
            return sceneName + ": " + size.ToString("0") + " m, centre " + center + ", " + res + " px";
        }
        finally
        {
            RenderSettings.fog = fog;
            foreach (Renderer r in hidden) if (r != null) r.enabled = true;
            if (wasActive.IsValid() && wasActive.isLoaded && wasActive != scene) SceneManager.SetActiveScene(wasActive);
            foreach (Scene s in opened) if (s.isLoaded) EditorSceneManager.CloseScene(s, true);
        }
    }

    static bool IsHelper(Renderer r)
    {
        if (r.name.IndexOf("blocker", StringComparison.OrdinalIgnoreCase) >= 0) return true;
        foreach (Material m in r.sharedMaterials)
            if (m != null && m.name.IndexOf("blocker", StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return false;
    }

    // the square to photograph: a MinimapArea; else where the game happens (doors, people to talk to, quest places,
    // shops, the player) when there are enough of those; else the middle 96% of the scene's buildings
    static void Frame(Scene scene, out Vector2 center, out float size, out float minY, out float maxY)
    {
        var rends = new List<Renderer>();
        foreach (GameObject r in scene.GetRootGameObjects())
            foreach (Renderer rd in r.GetComponentsInChildren<Renderer>())
                if (rd.enabled && (rd is MeshRenderer || rd is SkinnedMeshRenderer) && rd.bounds.size.x < 400f && rd.bounds.size.z < 400f) rends.Add(rd);
        if (rends.Count == 0) throw new Exception("no renderers");

        var ys = rends.Select(r => r.bounds.max.y).OrderBy(v => v).ToList();
        maxY = ys[Mathf.Min(ys.Count - 1, ys.Count * 99 / 100)] + 5f;
        minY = rends.Min(r => r.bounds.min.y) - 5f;
        foreach (Terrain t in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Terrain>())) minY = Mathf.Min(minY, t.transform.position.y - 5f);

        MinimapArea area = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MinimapArea>(true)).FirstOrDefault();
        if (area != null)
        {
            center = new Vector2(area.transform.position.x, area.transform.position.z);
            size = Mathf.Max(area.size.x, area.size.y, 20f);
            return;
        }
        var points = new List<Vector3>();
        foreach (GameObject r in scene.GetRootGameObjects())
        {
            points.AddRange(r.GetComponentsInChildren<SceneDoor>(true).Select(c => c.transform.position));
            points.AddRange(r.GetComponentsInChildren<QuestDialogue>(true).Select(c => c.transform.position));
            points.AddRange(r.GetComponentsInChildren<QuestArea>(true).Select(c => c.transform.position));
            points.AddRange(r.GetComponentsInChildren<ShopOpener>(true).Select(c => c.transform.position));
            points.AddRange(r.GetComponentsInChildren<PlayerController>(true).Select(c => c.transform.position));
        }
        float x0, x1, z0, z1;
        if (points.Count >= 5)
        {
            x0 = points.Min(p => p.x) - 40f; x1 = points.Max(p => p.x) + 40f;
            z0 = points.Min(p => p.z) - 40f; z1 = points.Max(p => p.z) + 40f;
        }
        else
        {
            var small = rends.Where(r => r is MeshRenderer && r.bounds.size.x < 60f && r.bounds.size.z < 60f).ToList();
            if (small.Count == 0) small = rends;
            var xs = small.Select(r => r.bounds.center.x).OrderBy(v => v).ToList();
            var zs = small.Select(r => r.bounds.center.z).OrderBy(v => v).ToList();
            x0 = xs[xs.Count / 50] - 20f; x1 = xs[xs.Count * 49 / 50] + 20f; z0 = zs[zs.Count / 50] - 20f; z1 = zs[zs.Count * 49 / 50] + 20f;
            foreach (Vector3 p in points) { x0 = Mathf.Min(x0, p.x - 20f); x1 = Mathf.Max(x1, p.x + 20f); z0 = Mathf.Min(z0, p.z - 20f); z1 = Mathf.Max(z1, p.z + 20f); }
        }
        center = new Vector2((x0 + x1) * 0.5f, (z0 + z1) * 0.5f);
        size = Mathf.Max(x1 - x0, z1 - z0);
    }

    static Texture2D Photograph(Vector2 center, float size, float minY, float maxY, int res)
    {
        var go = new GameObject("MinimapBakeCamera") { hideFlags = HideFlags.HideAndDontSave };
        var rt = new RenderTexture(res, res, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        try
        {
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = size * 0.5f;
            cam.transform.SetPositionAndRotation(new Vector3(center.x, maxY + 50f, center.y), Quaternion.Euler(90f, 0f, 0f));   // north up
            cam.nearClipPlane = 1f;
            cam.farClipPlane = (maxY + 50f) - minY + 10f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.13f, 0.1f, 1f);
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(res, res, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, res, res), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            return tex;
        }
        finally
        {
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    // an old-map look: brightness stretched (dark evening scenes too), warm, a little faded
    static void Stylize(Texture2D t)
    {
        Color[] px = t.GetPixels();
        var paper = new Color(0.86f, 0.76f, 0.58f);
        var lums = new float[px.Length];
        for (int i = 0; i < px.Length; i++) lums[i] = px[i].r * 0.3f + px[i].g * 0.59f + px[i].b * 0.11f;
        float[] sorted = (float[])lums.Clone();
        Array.Sort(sorted);
        float lo = sorted[sorted.Length / 50], hi = Mathf.Max(lo + 0.05f, sorted[sorted.Length * 99 / 100]);
        for (int i = 0; i < px.Length; i++)
        {
            float k = 1f / (hi - lo);
            Color c = new Color(Mathf.Clamp01((px[i].r - lo) * k), Mathf.Clamp01((px[i].g - lo) * k), Mathf.Clamp01((px[i].b - lo) * k));
            float l = Mathf.Clamp01((lums[i] - lo) * k);
            l = Mathf.Clamp01(0.18f + l * 0.8f);
            Color sepia = paper * l;
            Color o = Color.Lerp(c, sepia, 0.55f);
            o.a = 1f;
            px[i] = o;
        }
        t.SetPixels(px);
        t.Apply();
    }

    // ------------------------------------------------------------------ prefab

    [MenuItem("Tools/Minimap/Build Minimap Prefab")]
    public static void BuildPrefab()
    {
        MakeIcons();
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
        {
            Debug.Log("[Minimap] " + PrefabPath + " already exists - not replaced (edit it, or rename it to build a new one).");
            return;
        }
        Sprite S(string n) => AssetDatabase.LoadAssetAtPath<Sprite>(IconsDir + "/" + n + ".png");

        var root = new GameObject("MinimapUI", typeof(RectTransform));
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 1f;                         // ultrawide: sized by the height
        var group = root.AddComponent<CanvasGroup>();
        group.interactable = false; group.blocksRaycasts = false;
        var ui = root.AddComponent<MinimapUI>();

        RectTransform frame = Rect("Frame", root.transform);
        frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(1f, 1f);
        frame.anchoredPosition = new Vector2(-40f, -40f);
        frame.sizeDelta = new Vector2(250f, 250f);

        Image back = Img("Back", frame, S("disc"), new Color(0.08f, 0.06f, 0.05f, 0.9f)); Stretch(back.rectTransform, 0f);

        RectTransform window = Rect("Window", frame); Stretch(window, 10f);
        Image mask = window.gameObject.AddComponent<Image>(); mask.sprite = S("disc"); mask.raycastTarget = false;
        window.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        var mapGo = new GameObject("Map", typeof(RectTransform), typeof(RawImage));
        mapGo.transform.SetParent(window, false);
        var map = mapGo.GetComponent<RawImage>(); map.raycastTarget = false; Stretch(map.rectTransform, 0f);
        RectTransform icons = Rect("Icons", window); Stretch(icons, 0f);
        Image player = Img("Player", window, S("player"), new Color(0.98f, 0.95f, 0.86f, 1f));
        player.rectTransform.sizeDelta = new Vector2(28f, 28f);

        Image ring = Img("Ring", frame, S("ring"), new Color(0.80f, 0.64f, 0.38f, 1f)); Stretch(ring.rectTransform, -4f);
        RectTransform rim = Rect("Rim", frame); Stretch(rim, 10f);

        TMP_FontAsset font = null;
        GameObject codex = Resources.Load<GameObject>("UI/Codex/QuestCodex");
        if (codex != null) { TMP_Text any = codex.GetComponentInChildren<TMP_Text>(true); if (any != null) font = any.font; }

        TMP_Text north = Txt("North", frame, font, "N", 22f);
        north.rectTransform.anchorMin = north.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        north.rectTransform.sizeDelta = new Vector2(30f, 26f);
        north.rectTransform.anchoredPosition = new Vector2(0f, -2f);
        north.color = new Color(0.95f, 0.82f, 0.5f);

        TMP_Text label = Txt("Place", frame, font, "", 22f);
        label.rectTransform.anchorMin = new Vector2(0f, 0f); label.rectTransform.anchorMax = new Vector2(1f, 0f);
        label.rectTransform.pivot = new Vector2(0.5f, 1f);
        label.rectTransform.sizeDelta = new Vector2(40f, 30f);
        label.rectTransform.anchoredPosition = new Vector2(0f, -6f);
        label.color = new Color(0.93f, 0.87f, 0.74f);
        label.enableAutoSizing = true; label.fontSizeMin = 12f; label.fontSizeMax = 22f;
        label.textWrappingMode = TextWrappingModes.NoWrap;

        ui.group = group; ui.window = window; ui.map = map; ui.iconLayer = icons; ui.rimLayer = rim;
        ui.playerArrow = player.rectTransform; ui.placeLabel = label;
        ui.doorIcon = S("door"); ui.warRoomIcon = S("warroom"); ui.shopIcon = S("shop"); ui.forgeIcon = S("forge");
        ui.pointIcon = S("point"); ui.objectiveIcon = S("objective"); ui.rimArrowIcon = S("rimarrow");

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        Debug.Log("[Minimap] built " + PrefabPath);
    }

    static RectTransform Rect(string n, Transform parent)
    {
        var go = new GameObject(n, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static Image Img(string n, Transform parent, Sprite s, Color c)
    {
        RectTransform r = Rect(n, parent);
        var img = r.gameObject.AddComponent<Image>();
        img.sprite = s; img.color = c; img.raycastTarget = false; img.preserveAspect = true;
        return img;
    }

    static TMP_Text Txt(string n, Transform parent, TMP_FontAsset font, string text, float size)
    {
        RectTransform r = Rect(n, parent);
        var t = r.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.text = text; t.fontSize = size; t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false;
        t.outlineWidth = 0.2f; t.outlineColor = new Color32(20, 14, 10, 255);
        return t;
    }

    static void Stretch(RectTransform r, float inset)
    {
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.one * inset; r.offsetMax = -Vector2.one * inset;
    }

    // ------------------------------------------------------------------ icons (drawn from shapes)

    static readonly Color Fill = new Color(0.97f, 0.93f, 0.84f, 1f);
    static readonly Color Line = new Color(0.12f, 0.08f, 0.05f, 1f);

    public static void MakeIcons()
    {
        Directory.CreateDirectory(IconsDir);
        Icon("disc", p => Circle(p, Vector2.zero, 0.98f), Color.white, Color.white, 0f);
        Icon("ring", p => Mathf.Abs(Circle(p, Vector2.zero, 0.93f)) - 0.06f, Color.white, new Color(0.35f, 0.25f, 0.14f), 0.025f);
        Icon("player", p => Poly(p, new[] { new Vector2(0f, 0.85f), new Vector2(0.62f, -0.7f), new Vector2(0f, -0.38f), new Vector2(-0.62f, -0.7f) }), Fill, Line, 0.12f);
        Icon("door", p => Mathf.Min(Box(p, new Vector2(0f, -0.3f), new Vector2(0.45f, 0.45f)), Circle(p, new Vector2(0f, 0.15f), 0.45f)), Fill, Line, 0.14f);
        Icon("warroom", p => Poly(p, new[] { new Vector2(-0.65f, 0.7f), new Vector2(0.65f, 0.7f), new Vector2(0.65f, 0.05f), new Vector2(0f, -0.85f), new Vector2(-0.65f, 0.05f) }),
             new Color(0.92f, 0.36f, 0.26f), Line, 0.14f);
        Icon("shop", p => Mathf.Min(Circle(p, new Vector2(0f, -0.2f), 0.55f), Poly(p, new[] { new Vector2(-0.3f, 0.75f), new Vector2(0.3f, 0.75f), new Vector2(0.12f, 0.25f), new Vector2(-0.12f, 0.25f) })),
             new Color(0.96f, 0.80f, 0.36f), Line, 0.14f);
        Icon("forge", p => Mathf.Min(Box(p, new Vector2(0f, 0.25f), new Vector2(0.75f, 0.2f)), Poly(p, new[] { new Vector2(-0.3f, 0.1f), new Vector2(0.3f, 0.1f), new Vector2(0.5f, -0.7f), new Vector2(-0.5f, -0.7f) })),
             new Color(0.75f, 0.78f, 0.82f), Line, 0.14f);
        Icon("point", p => Poly(p, new[] { new Vector2(0f, 0.6f), new Vector2(0.6f, 0f), new Vector2(0f, -0.6f), new Vector2(-0.6f, 0f) }), Fill, Line, 0.14f);
        Icon("objective", p => Star(p, 0.95f, 0.42f), Color.white, Line, 0.1f);
        Icon("rimarrow", p => Poly(p, new[] { new Vector2(0f, 0.9f), new Vector2(0.7f, -0.6f), new Vector2(-0.7f, -0.6f) }), Color.white, Line, 0.12f);
        AssetDatabase.Refresh();
    }

    static void Icon(string name, Func<Vector2, float> sdf, Color fill, Color line, float lineW)
    {
        string path = IconsDir + "/" + name + ".png";
        if (File.Exists(path)) return;                          // never replace one (it may have been edited)
        const int N = 128;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
        float px = 2f / N;
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                var p = new Vector2((x + 0.5f) * px - 1f, (y + 0.5f) * px - 1f);
                float d = sdf(p);
                float a = Mathf.Clamp01(0.5f - d / px);                       // inside the shape
                float inner = Mathf.Clamp01(0.5f - (d + lineW) / px);         // inside, past the outline
                Color c = Color.Lerp(line, fill, lineW <= 0f ? 1f : inner);
                c.a *= a;
                tex.SetPixel(x, y, c);
            }
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Sprite;
        imp.alphaIsTransparency = true;
        imp.mipmapEnabled = true;
        imp.SaveAndReimport();
    }

    static float Circle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

    static float Box(Vector2 p, Vector2 c, Vector2 half)
    {
        Vector2 d = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - half;
        return new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f)).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f);
    }

    // signed distance to a polygon (Inigo Quilez)
    static float Poly(Vector2 p, Vector2[] v)
    {
        float d = Vector2.Dot(p - v[0], p - v[0]);
        float s = 1f;
        for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
        {
            Vector2 e = v[j] - v[i], w = p - v[i];
            Vector2 b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Vector2.Dot(e, e));
            d = Mathf.Min(d, Vector2.Dot(b, b));
            bool c1 = p.y >= v[i].y, c2 = p.y < v[j].y, c3 = e.x * w.y > e.y * w.x;
            if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) s = -s;
        }
        return s * Mathf.Sqrt(d);
    }

    static float Star(Vector2 p, float outer, float inner)
    {
        var v = new Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            float a = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
            float r = i % 2 == 0 ? outer : inner;
            v[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
        }
        return Poly(p, v);
    }
}
