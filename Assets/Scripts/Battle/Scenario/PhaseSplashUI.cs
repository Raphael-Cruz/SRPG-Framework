using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Phase screen built around the banner Images you already have:
//
//   1. The phase banner Image appears with a glow in the phase color
//      (blue = Player, red = Enemy, gold = Ally).
//   2. Hold, then banner and glow fade out.
//
// Setup: put this on an object under your Canvas (any size), then drag your
// banner Images into Player / Enemy / Ally Banner. The glow
// is created by code just behind the banner. A phase whose banner Image
// is empty/missing (e.g. Ally for now) is skipped silently.
public class PhaseSplashUI : MonoBehaviour
{
    [Header("Banner Images (already in your Canvas)")]
    [SerializeField] private Image playerBanner;
    [SerializeField] private Image enemyBanner;
    [Tooltip("Optional until you make it. Empty/missing = the Ally phase shows nothing.")]
    [SerializeField] private Image allyBanner;

    [Header("Colors")]
    [SerializeField] private Color playerColor = new Color(0.2f, 0.5f, 1f);
    [SerializeField] private Color enemyColor = new Color(0.92f, 0.15f, 0.15f);
    [SerializeField] private Color allyColor = new Color(1f, 0.8f, 0.25f);

    [Header("Banner")]
    [SerializeField] private float bannerInTime = 0.4f;
    [Tooltip("Banner starts this much bigger and settles to 1.")]
    [SerializeField] private float bannerStartScale = 1.12f;
    [Tooltip("Glow size relative to the banner image.")]
    [SerializeField] private float glowScale = 1.6f;
    [Range(0f, 1f)] [SerializeField] private float glowStrength = 0.75f;

    [Header("Exit")]
    [SerializeField] private float exitTime = 0.4f;

    private static Sprite glowRadialSprite;

    private bool playing;

    private void Awake()
    {
        EnsureAssets();
        HideBanner(playerBanner);
        HideBanner(enemyBanner);
        HideBanner(allyBanner);
    }

    // ------------------------------------------------------------------
    // Public API
    // ------------------------------------------------------------------

    // hold = seconds the finished screen stays up (banner + glow visible).
    public IEnumerator ShowPhaseRoutine(ScenarioPhase phase, float hold = 1.5f)
    {
        if (playing) yield break;

        Image banner = BannerFor(phase);
        // No banner assigned (or destroyed): show nothing for this phase.
        if (banner == null)
            yield break;

        playing = true;
        yield return Play(banner, ColorFor(phase), hold);
        playing = false;
    }

    public void ShowPhase(ScenarioPhase phase, float hold = 1.5f, Action onComplete = null)
    {
        StartCoroutine(RunWithCallback(phase, hold, onComplete));
    }

    private IEnumerator RunWithCallback(ScenarioPhase phase, float hold, Action onComplete)
    {
        yield return ShowPhaseRoutine(phase, hold);
        onComplete?.Invoke();
    }

    private Image BannerFor(ScenarioPhase phase)
    {
        switch (phase)
        {
            case ScenarioPhase.Enemy: return enemyBanner;
            case ScenarioPhase.Ally:  return allyBanner;
            default:                  return playerBanner;
        }
    }

    private Color ColorFor(ScenarioPhase phase)
    {
        switch (phase)
        {
            case ScenarioPhase.Enemy: return enemyColor;
            case ScenarioPhase.Ally:  return allyColor;
            default:                  return playerColor;
        }
    }

    // ------------------------------------------------------------------
    // Sequence
    // ------------------------------------------------------------------

    private IEnumerator Play(Image banner, Color phaseColor, float hold)
    {
        RectTransform bannerRt = banner.rectTransform;
        Transform layer = bannerRt.parent;

        // Container sits right behind the lowest banner so the banners stay on top.
        RectTransform container = NewRect("PhaseSplash_Layer", layer);
        Stretch(container);
        container.SetSiblingIndex(LowestBannerIndex(layer));

        Image glowWide = NewImage("BannerGlowWide", container, glowRadialSprite, WithAlpha(phaseColor, 0f));
        Image glowTight = NewImage("BannerGlowTight", container, glowRadialSprite,
                                   WithAlpha(Color.Lerp(phaseColor, Color.white, 0.25f), 0f));

        // Glow follows the banner's position and size.
        glowWide.rectTransform.position = bannerRt.position;
        glowTight.rectTransform.position = bannerRt.position;
        Vector2 bSize = bannerRt.rect.size;
        glowWide.rectTransform.sizeDelta = bSize * glowScale * 1.5f;
        glowTight.rectTransform.sizeDelta = bSize * glowScale;

        // Banner starts hidden.
        CanvasGroup bannerGroup = EnsureGroup(banner);
        bannerGroup.alpha = 0f;
        banner.gameObject.SetActive(true);
        Vector3 bannerRest = bannerRt.localScale;

        // ---- banner + glow in ----
        float elapsed = 0f;
        while (elapsed < bannerInTime)
        {
            elapsed += Time.unscaledDeltaTime;
            float pBanner = Smooth(elapsed / bannerInTime);

            SetBanner(bannerRt, bannerGroup, bannerRest, pBanner);
            SetGlow(glowWide, glowTight, pBanner, 1f);
            yield return null;
        }
        SetBanner(bannerRt, bannerGroup, bannerRest, 1f);

        // ---- hold: the glow breathes ----
        float holdTimer = 0f;
        while (holdTimer < Mathf.Max(0f, hold))
        {
            holdTimer += Time.unscaledDeltaTime;
            SetGlow(glowWide, glowTight, 1f, 1f);
            yield return null;
        }

        // ---- exit: banner + glow fade out ----
        float x = 0f;
        while (x < exitTime)
        {
            x += Time.unscaledDeltaTime;
            float pOut = Smooth(x / exitTime);

            SetBanner(bannerRt, bannerGroup, bannerRest, 1f - pOut);
            SetGlow(glowWide, glowTight, 1f - pOut, 1f);
            yield return null;
        }

        // ---- cleanup ----
        banner.gameObject.SetActive(false);
        bannerRt.localScale = bannerRest;
        Destroy(container.gameObject);
    }

    // ------------------------------------------------------------------
    // Frame helpers
    // ------------------------------------------------------------------

    private void SetBanner(RectTransform rt, CanvasGroup group, Vector3 rest, float p)
    {
        group.alpha = p;
        rt.localScale = rest * Mathf.Lerp(bannerStartScale, 1f, p);
    }

    private void SetGlow(Image wide, Image tight, float p, float fade)
    {
        float breath = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3f);
        SetAlpha(wide, glowStrength * 0.55f * p * (0.8f + 0.2f * breath) * fade);
        SetAlpha(tight, glowStrength * 0.8f * p * (0.75f + 0.25f * breath) * fade);
    }

    // ------------------------------------------------------------------
    // Utilities
    // ------------------------------------------------------------------

    private static float Smooth(float x) { return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(x)); }
    private static Color WithAlpha(Color c, float a) { c.a = a; return c; }

    private static void SetAlpha(Graphic g, float a)
    {
        Color c = g.color;
        c.a = a;
        g.color = c;
    }

    private int LowestBannerIndex(Transform layer)
    {
        int lowest = layer.childCount;
        foreach (Image b in new[] { playerBanner, enemyBanner, allyBanner })
        {
            if (b != null && b.transform.parent == layer)
                lowest = Mathf.Min(lowest, b.transform.GetSiblingIndex());
        }
        return Mathf.Min(lowest, layer.childCount);
    }

    private static void HideBanner(Image banner)
    {
        if (banner == null) return;
        EnsureGroup(banner).alpha = 0f;
        banner.gameObject.SetActive(false);
    }

    private static CanvasGroup EnsureGroup(Image banner)
    {
        CanvasGroup g = banner.GetComponent<CanvasGroup>();
        if (g == null) g = banner.gameObject.AddComponent<CanvasGroup>();
        g.blocksRaycasts = false;
        g.interactable = false;
        return g;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        return rt;
    }

    private static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    // Generated once: soft radial glow.
    private static void EnsureAssets()
    {
        if (glowRadialSprite == null)
        {
            const int n = 64;
            Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x - (n - 1) * 0.5f) / (n * 0.5f);
                float dy = (y - (n - 1) * 0.5f) / (n * 0.5f);
                float a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy)), 1.6f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            glowRadialSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
