using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The "TO ARMS!" battle start banner. Played by the BattleScenarioDirector action "Show Battle Start":
///   1. the screen darkens a little and the logo falls from big onto the screen (slam), with a shake and a warm flash;
///   2. a light crosses the logo (only over the logo itself: the logo image is the mask);
///   3. it holds, then fades out a bit bigger.
/// Everything is built by code on its own overlay canvas and removed at the end. Look, sound and timing are in
/// Resources/UI/BattleStart/BattleStartBanner (BattleStartBannerSettings). It never blocks clicks.
/// </summary>
public class BattleStartBanner : MonoBehaviour
{
    /// <summary>Plays the whole banner and returns when it is gone. hold &lt; 0 = the settings' hold.</summary>
    public static IEnumerator Play(float hold = -1f)
    {
        var s = BattleStartBannerSettings.Load();
        if (s == null) { Debug.LogWarning("[BattleStartBanner] Resources/UI/BattleStart/BattleStartBanner is missing."); yield break; }
        var logo = s.LogoFor(LocalizationManager.CurrentLanguage);
        if (logo == null) { Debug.LogWarning("[BattleStartBanner] No logo sprite in the settings."); yield break; }

        var go = new GameObject("BattleStartBanner", typeof(RectTransform));
        var banner = go.AddComponent<BattleStartBanner>();
        banner.Build(s, logo);
        yield return banner.Run(s, hold >= 0f ? hold : s.hold);
        if (go != null) Destroy(go);
    }

    Image _backdrop, _glow, _logo, _sweep;
    RectTransform _logoRt, _sweepRt;
    Vector2 _logoSize;

    static Sprite _radial, _band;

    // ------------------------------------------------------------------ build

    void Build(BattleStartBannerSettings s, Sprite logo)
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = s.sortingOrder;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        EnsureSprites();

        _backdrop = NewImage("Backdrop", transform, null, new Color(0f, 0f, 0f, 0f));
        var bRt = _backdrop.rectTransform; bRt.anchorMin = Vector2.zero; bRt.anchorMax = Vector2.one; bRt.offsetMin = bRt.offsetMax = Vector2.zero;

        float aspect = logo.rect.height / Mathf.Max(1f, logo.rect.width);
        _logoSize = new Vector2(s.logoWidth, s.logoWidth * aspect);

        _glow = NewImage("Glow", transform, _radial, WithAlpha(s.glowColor, 0f));
        _glow.rectTransform.sizeDelta = new Vector2(_logoSize.x * 1.35f, _logoSize.y * 2.4f);

        _logo = NewImage("Logo", transform, logo, new Color(1f, 1f, 1f, 0f));
        _logo.preserveAspect = true;
        _logoRt = _logo.rectTransform;
        _logoRt.sizeDelta = _logoSize;
        _logo.gameObject.AddComponent<Mask>().showMaskGraphic = true;      // the light only shows over the logo

        _sweep = NewImage("Light", _logoRt, _band, new Color(1f, 0.92f, 0.72f, 0f));
        _sweepRt = _sweep.rectTransform;
        _sweepRt.sizeDelta = new Vector2(_logoSize.y * 0.9f, _logoSize.y * 2.6f);
        _sweepRt.localRotation = Quaternion.Euler(0f, 0f, -22f);
        _sweepRt.anchoredPosition = new Vector2(-_logoSize.x, 0f);
    }

    // ------------------------------------------------------------------ sequence

    IEnumerator Run(BattleStartBannerSettings s, float hold)
    {
        // 1. darken + slam
        for (float t = 0f; t < s.slamTime; t += Time.unscaledDeltaTime)
        {
            float p = t / s.slamTime;
            float fall = p * p * p;                                           // accelerates into the impact
            _logoRt.localScale = Vector3.one * Mathf.Lerp(s.slamFromScale, 1f, fall);
            _logo.color = new Color(1f, 1f, 1f, Mathf.Clamp01(p * 2.5f));
            _backdrop.color = new Color(0f, 0f, 0f, s.backdropAlpha * Smooth(p));
            yield return null;
        }
        _logoRt.localScale = Vector3.one;
        _logo.color = Color.white;
        _backdrop.color = new Color(0f, 0f, 0f, s.backdropAlpha);

        // 2. impact: sound, shake, flash, a small squash; then the light crosses the logo
        if (s.impactSound != null) AudioManager.PlayAt(s.impactSound, Vector3.zero, s.impactVolume, AudioCategory.SFX, 0f);
        float after = 0f, total = Mathf.Max(hold, 0.2f);
        while (after < total)
        {
            after += Time.unscaledDeltaTime;

            float shake = after < s.shakeTime ? s.shakePixels * (1f - after / s.shakeTime) : 0f;
            _logoRt.anchoredPosition = shake > 0f ? Random.insideUnitCircle * shake : Vector2.zero;

            float squash = after < 0.15f ? 1f - 0.04f * Mathf.Sin(after / 0.15f * Mathf.PI) : 1f;
            _logoRt.localScale = Vector3.one * squash;

            float flash = after < 0.4f ? Mathf.Lerp(1f, s.glowAfterImpact, Smooth(after / 0.4f)) : s.glowAfterImpact;
            _glow.color = WithAlpha(s.glowColor, flash);
            _glow.rectTransform.localScale = Vector3.one * (1f + 0.15f * (flash - s.glowAfterImpact));

            float sp = Mathf.Clamp01((after - 0.1f) / Mathf.Max(0.05f, s.sweepTime));
            _sweepRt.anchoredPosition = new Vector2(Mathf.Lerp(-_logoSize.x * 0.65f, _logoSize.x * 0.65f, Smooth(sp)), 0f);
            _sweep.color = new Color(1f, 0.92f, 0.72f, s.sweepStrength * Mathf.Sin(sp * Mathf.PI));
            yield return null;
        }
        _logoRt.anchoredPosition = Vector2.zero;
        _sweep.color = new Color(1f, 0.92f, 0.72f, 0f);

        // 3. exit
        for (float t = 0f; t < s.exitTime; t += Time.unscaledDeltaTime)
        {
            float p = Smooth(t / s.exitTime);
            _logoRt.localScale = Vector3.one * Mathf.Lerp(1f, 1.08f, p);
            _logo.color = new Color(1f, 1f, 1f, 1f - p);
            _glow.color = WithAlpha(s.glowColor, s.glowAfterImpact * (1f - p));
            _backdrop.color = new Color(0f, 0f, 0f, s.backdropAlpha * (1f - p));
            yield return null;
        }
    }

    // ------------------------------------------------------------------ helpers

    static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.sprite = sprite; img.color = color; img.raycastTarget = false;
        return img;
    }

    static Color WithAlpha(Color c, float a) { c.a = a; return c; }
    static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

    // soft radial glow and a soft vertical light band, made once at runtime
    static void EnsureSprites()
    {
        if (_radial == null)
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "BattleStartGlow" };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, d * d));
                }
            tex.Apply();
            _radial = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }
        if (_band == null)
        {
            const int w = 64, h = 4;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "BattleStartLight" };
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w * 2f - 1f;
                float a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(u)), 2f);
                for (int y = 0; y < h; y++) tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            _band = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        }
    }
}
