using System.Collections.Generic;
using TMPro;
using UnityEngine;

// A row of status icons floating over a unit (buffs green, debuffs red), each
// with the turns it has left (a badge on its corner). Added automatically to every unit by Unit.Awake,
// so there is nothing to set up. Hidden while the combat stage is showing.
public class UnitStatusIcons : MonoBehaviour
{
    private const float IconSize = 0.42f;
    private const float Spacing = 0.5f;
    private const float HeightAboveHead = 0.55f;

    private static Sprite circleSprite;

    private Unit unit;
    private UnitStatusController status;
    private Transform root;
    private readonly List<GameObject> icons = new List<GameObject>();

    private void Awake()
    {
        unit = GetComponent<Unit>();
        status = GetComponent<UnitStatusController>();

        GameObject go = new GameObject("StatusIcons");
        root = go.transform;
        root.SetParent(transform, false);
    }

    private void OnEnable()
    {
        if (status != null) status.Changed += Rebuild;
        Rebuild();
    }

    private void OnDisable()
    {
        if (status != null) status.Changed -= Rebuild;
    }

    private void Rebuild()
    {
        if (root == null) return;

        foreach (GameObject old in icons)
            if (old != null) Destroy(old);
        icons.Clear();

        if (status == null) return;

        IReadOnlyList<ActiveStatusEffect> effects = status.ActiveEffects;
        float startX = -(effects.Count - 1) * Spacing * 0.5f;

        for (int i = 0; i < effects.Count; i++)
        {
            GameObject icon = BuildIcon(effects[i]);
            icon.transform.SetParent(root, false);
            icon.transform.localPosition = new Vector3(startX + i * Spacing, 0f, 0f);
            icons.Add(icon);
        }
    }

    private GameObject BuildIcon(ActiveStatusEffect effect)
    {
        // the icon object stays at scale 1 (sizes below are in metres); the picture and the badge are its children
        GameObject go = new GameObject("Icon_" + effect.Type);

        // Icon image: your sprite if there is one, otherwise a colored circle + label.
        StatusIconLibrary library = StatusIconLibrary.Instance;
        Sprite custom = library != null ? library.Get(effect.Type) : null;

        GameObject pic = new GameObject("Picture");
        pic.transform.SetParent(go.transform, false);
        SpriteRenderer sr = pic.AddComponent<SpriteRenderer>();
        sr.sortingOrder = 500;

        if (custom != null)
        {
            sr.sprite = custom;
            sr.color = Color.white;
            float size = Mathf.Max(custom.bounds.size.x, custom.bounds.size.y);
            pic.transform.localScale = Vector3.one * (IconSize / Mathf.Max(0.0001f, size));
        }
        else
        {
            sr.sprite = Circle();
            sr.color = StatusEffectVisuals.ColorFor(effect.Type) * 0.85f;
            pic.transform.localScale = Vector3.one * IconSize;
            AddLabel(go.transform, StatusEffectVisuals.Abbreviation(effect.Type), Vector3.zero, IconSize * 0.7f, Color.white, 501);
        }

        // Turns remaining: a dark round badge on the bottom-right corner with the number in it
        float badge = IconSize * 0.55f;
        Vector3 corner = new Vector3(IconSize * 0.42f, -IconSize * 0.42f, -0.01f);
        GameObject bg = new GameObject("TurnsBadge");
        bg.transform.SetParent(go.transform, false);
        bg.transform.localPosition = corner;
        bg.transform.localScale = Vector3.one * badge;
        SpriteRenderer bsr = bg.AddComponent<SpriteRenderer>();
        bsr.sprite = Circle();
        bsr.color = new Color(0.06f, 0.05f, 0.05f, 0.92f);
        bsr.sortingOrder = 502;
        AddLabel(go.transform, effect.RemainingTurns.ToString(), corner + new Vector3(0f, 0f, -0.01f), badge * 0.85f, Color.white, 503);

        return go;
    }

    // a world text that fills a square of 'box' metres (auto size, so it is the same in any font)
    private static void AddLabel(Transform parent, string text, Vector3 localPos, float box, Color color, int order)
    {
        GameObject go = new GameObject("Label");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;

        TextMeshPro t = go.AddComponent<TextMeshPro>();
        t.text = text;
        t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Center;
        t.color = color;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.enableAutoSizing = true;
        t.fontSizeMin = 0.1f;
        t.fontSizeMax = 50f;
        t.margin = Vector4.zero;
        t.outlineWidth = 0.25f;
        t.outlineColor = new Color32(0, 0, 0, 255);
        t.sortingOrder = order;
        t.rectTransform.sizeDelta = new Vector2(box, box);
    }

    private void LateUpdate()
    {
        if (root == null) return;

        bool hidden = icons.Count == 0 || unit == null || !unit.IsAlive ||
                      (CombatPresentationController.Instance != null &&
                       CombatPresentationController.Instance.IsInCombatView);

        root.gameObject.SetActive(!hidden);
        if (hidden) return;

        root.position = TopOf(transform) + Vector3.up * HeightAboveHead;
        // the units are imported at scale ~176: undo the unit's scale so the icons keep their size in metres
        Vector3 ls = transform.lossyScale;
        float k = Mathf.Max(0.0001f, Mathf.Abs(ls.y));
        root.localScale = Vector3.one / k;

        Camera cam = ActiveCamera();
        if (cam != null)
            root.rotation = cam.transform.rotation; // always facing the camera
    }

    private static Sprite Circle()
    {
        if (circleSprite != null) return circleSprite;

        const int n = 64;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float dx = (x - (n - 1) * 0.5f) / (n * 0.5f);
            float dy = (y - (n - 1) * 0.5f) / (n * 0.5f);
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            float a = Mathf.Clamp01((1f - d) * 12f); // soft edge
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }

        tex.Apply();
        circleSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        return circleSprite;
    }

    private Vector3 TopOf(Transform t)
    {
        bool has = false;
        Bounds b = default;

        foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;

            // Skip our own icons so the row doesn't climb every frame.
            if (r.transform.IsChildOf(root)) continue;

            if (!has) { b = r.bounds; has = true; }
            else b.Encapsulate(r.bounds);
        }

        return has ? new Vector3(b.center.x, b.max.y, b.center.z) : t.position + Vector3.up * 2f;
    }

    private static Camera ActiveCamera()
    {
        Camera best = null;
        foreach (Camera c in Camera.allCameras)
            if (best == null || c.depth > best.depth) best = c;
        return best != null ? best : Camera.main;
    }
}
