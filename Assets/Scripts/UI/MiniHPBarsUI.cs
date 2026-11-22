using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The two MINI HP BARS shown during a grid attack: the player-side unit (Player / Ally) where the hover preview
/// (UnitMiniPreviewUI) sits, the enemy mirrored on the other side of the screen. Each shows the HP number (diamond),
/// name + level (plate) and an HP bar that drains LIVE when the blow lands: the red fill drops at once, a lighter
/// "damage" trail follows it down, the number counts down.
/// Frames: Resources/UI/Battle/miniHPBar (player, diamond on the left) and miniHPBarEnemy (diamond on the right).
/// Shown by CombatPresentationController.GridAttackRoutine; follows Unit.AnyDamaged / AnyHealed while visible.
/// </summary>
public class MiniHPBarsUI : MonoBehaviour
{
    // ---- layout of the frame images (pixels of the 1672 x 941 PNGs)
    const float ImgW = 1672f, ImgH = 941f;
    static readonly Rect PlayerTrack = Rect.MinMaxRect(543, 446, 1322, 494);
    static readonly Rect EnemyTrack = Rect.MinMaxRect(352, 446, 1132, 494);
    static readonly Vector2 PlayerDiamond = new Vector2(420, 458), EnemyDiamond = new Vector2(1252, 458);
    static readonly Rect PlayerPlate = Rect.MinMaxRect(500, 356, 1000, 428);
    static readonly Rect EnemyPlate = Rect.MinMaxRect(690, 356, 1190, 428);

    [Tooltip("Width of one bar on screen (reference 1920 x 1080).")]
    public float panelWidth = 760f;
    [Tooltip("Seconds the bars stay after the attack ends.")]
    public float hideDelay = 0.35f;
    [Tooltip("Seconds the damage trail takes to catch up with the red fill.")]
    public float trailTime = 0.6f;
    [Tooltip("Pause before the trail starts sliding down.")]
    public float trailDelay = 0.25f;

    static readonly Color FillColor = new Color(0.78f, 0.08f, 0.06f, 1f);
    static readonly Color FillLow = new Color(0.55f, 0.04f, 0.04f, 1f);
    static readonly Color TrailColor = new Color(1f, 0.82f, 0.55f, 0.9f);
    static readonly Color TextColor = new Color(0.93f, 0.85f, 0.68f, 1f);

    static MiniHPBarsUI _inst;
    Bar _player, _enemy;
    CanvasGroup _group;
    Coroutine _hide;
    TMP_FontAsset _font;

    class Bar
    {
        public RectTransform root, track, fill, trail;
        public TMP_Text hpLabel, hpValue, nameText;
        public Unit unit;
        public bool fillFromRight, previewing;
        public float shown = 1f, trailShown = 1f, shownHp;
        public Coroutine anim;
    }

    // ------------------------------------------------------------------ API

    public static void Show(Unit a, Unit b)
    {
        if (a == null || b == null) return;
        var ui = Get();
        HookTurns();
        if (ui._hide != null) { ui.StopCoroutine(ui._hide); ui._hide = null; }
        Unit playerSide = a.Team != UnitTeam.Enemy ? a : b;
        Unit enemySide = playerSide == a ? b : a;
        ui.Place();
        ui._player.root.gameObject.SetActive(true); ui._enemy.root.gameObject.SetActive(true);
        ui.Bind(ui._player, playerSide);
        ui.Bind(ui._enemy, enemySide);
        ui.gameObject.SetActive(true);
        ui._group.alpha = 1f;
        var preview = FindFirstObjectByType<UnitMiniPreviewUI>();
        if (preview != null) preview.Hide();               // same spot as the player's bar
    }

    /// <summary>Only ONE unit's bar (an item / heal on it): on its side of the screen, the other side hidden.
    /// Call it BEFORE changing the HP, so the bar starts at the old value and moves live.</summary>
    public static void ShowFor(Unit u)
    {
        if (u == null || u.Data == null) return;
        var ui = Get();
        HookTurns();
        if (ui._hide != null) { ui.StopCoroutine(ui._hide); ui._hide = null; }
        ui.Place();
        bool player = u.Team != UnitTeam.Enemy;
        var bar = player ? ui._player : ui._enemy;
        var other = player ? ui._enemy : ui._player;
        other.unit = null; other.root.gameObject.SetActive(false);
        bar.root.gameObject.SetActive(true);
        ui.Bind(bar, u);
        ui.gameObject.SetActive(true);
        ui._group.alpha = 1f;
        var preview = FindFirstObjectByType<UnitMiniPreviewUI>();
        if (preview != null) preview.Hide();
    }

    /// <summary>PREVIEW of an HP change on one unit (an item about to be used on it): the bar shows its HP now,
    /// the part that will change blinks (green: what a heal adds; red: what damage takes away), the diamond reads
    /// "now -> after" and the label "+N" / "-N". Nothing changes until the item is used (ShowFor then plays it).</summary>
    public static void ShowPreview(Unit u, int hpAfter)
    {
        if (u == null || u.Data == null) return;
        ShowFor(u);
        var ui = _inst;
        var bar = u.Team != UnitTeam.Enemy ? ui._player : ui._enemy;
        float max = Mathf.Max(1, u.Data.MaxHP);
        int now = u.CurrentHP;
        hpAfter = Mathf.Clamp(hpAfter, 0, Mathf.RoundToInt(max));
        int change = hpAfter - now;
        bar.hpValue.text = now + "<size=70%>\u2192</size>" + hpAfter;
        if (bar.hpLabel != null)
        {
            bar.hpLabel.text = change == 0 ? "HP" : (change > 0 ? "+" : "") + change;
            bar.hpLabel.color = change > 0 ? HealColor : change < 0 ? FillColor : TextColor;
        }
        bar.previewing = true;
        if (change >= 0)
        {
            // the fill stays on the HP now; behind it the "after" part, in green, blinking
            SetFill(bar.fill, now / max, bar.fillFromRight);
            SetFill(bar.trail, hpAfter / max, bar.fillFromRight);
            bar.trail.GetComponent<Image>().color = HealColor;
        }
        else
        {
            // the fill drops to "after"; the part that goes, behind it, blinking red
            SetFill(bar.fill, hpAfter / max, bar.fillFromRight);
            SetFill(bar.trail, now / max, bar.fillFromRight);
            bar.trail.GetComponent<Image>().color = TrailColor;
        }
        if (bar.anim != null) ui.StopCoroutine(bar.anim);
        bar.anim = ui.StartCoroutine(ui.PreviewBlink(bar));
    }

    /// <summary>The preview is over (target changed or the choice was cancelled): back to the plain bar, or gone.</summary>
    public static void EndPreview(bool hide)
    {
        if (_inst == null) return;
        foreach (var bar in new[] { _inst._player, _inst._enemy })
            if (bar != null && bar.previewing) _inst.ClearPreview(bar);
        if (hide) HideNow();
    }

    static readonly Color HealColor = new Color(0.42f, 0.9f, 0.45f, 1f);

    IEnumerator PreviewBlink(Bar bar)
    {
        var img = bar.trail.GetComponent<Image>();
        Color c = img.color;
        while (bar.previewing)
        {
            float k = 0.45f + 0.55f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f));
            img.color = new Color(c.r, c.g, c.b, k);
            yield return null;
        }
    }

    void ClearPreview(Bar bar)
    {
        bar.previewing = false;
        if (bar.anim != null) { StopCoroutine(bar.anim); bar.anim = null; }
        bar.trail.GetComponent<Image>().color = TrailColor;
        if (bar.hpLabel != null) { bar.hpLabel.text = "HP"; bar.hpLabel.color = TextColor; }
        if (bar.unit != null) Bind(bar, bar.unit);
    }

    public static void HideSoon()
    {
        if (_inst == null || !_inst.gameObject.activeSelf) return;
        if (_inst._hide != null) _inst.StopCoroutine(_inst._hide);
        _inst._hide = _inst.StartCoroutine(_inst.HideRoutine());
    }

    /// <summary>Gone at once (quick fade): the turn passed / another panel takes the spot.</summary>
    public static void HideNow()
    {
        if (_inst == null || !_inst.gameObject.activeSelf) return;
        if (_inst._hide != null) _inst.StopCoroutine(_inst._hide);
        _inst._hide = _inst.StartCoroutine(_inst.FadeOut(0.12f));
    }

    IEnumerator FadeOut(float seconds)
    {
        float a = _group.alpha;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) { _group.alpha = Mathf.Lerp(a, 0f, t / seconds); yield return null; }
        _group.alpha = 0f;
        _player.unit = _enemy.unit = null;
        gameObject.SetActive(false);
        _hide = null;
    }

    // the next turn starting = the fight is over: the bars leave before the next unit's panels come in
    static TurnManager _hookedTm;      // per battle (a Retreat / quick-resume makes a new TurnManager)
    static void HookTurns()
    {
        if (TurnManager.Instance == null || _hookedTm == TurnManager.Instance) return;
        TurnManager.Instance.OnUnitTurnStarted += _ => HideNow();
        _hookedTm = TurnManager.Instance;
    }

    /// <summary>True while a grid attack is being shown (the bars belong to it).</summary>
    public static bool DuringAttack => Visible && CombatPresentationController.Instance != null && CombatPresentationController.Instance.IsShowingAttack;

    public static bool Visible => _inst != null && _inst.gameObject.activeSelf && _inst._group.alpha > 0.01f;

    // ------------------------------------------------------------------ live HP

    void OnEnable() { Unit.AnyDamaged += OnDamaged; Unit.AnyHealed += OnHealed; }
    void OnDisable() { Unit.AnyDamaged -= OnDamaged; Unit.AnyHealed -= OnHealed; }
    void OnDamaged(Unit u, int amount, bool crit) => Refresh(u);
    void OnHealed(Unit u, int amount) => Refresh(u);

    void Refresh(Unit u)
    {
        foreach (var bar in new[] { _player, _enemy })
            if (bar != null && bar.unit == u)
            {
                if (bar.anim != null) StopCoroutine(bar.anim);
                bar.anim = StartCoroutine(Drain(bar));
            }
    }

    IEnumerator Drain(Bar bar)
    {
        float max = Mathf.Max(1, bar.unit.Data.MaxHP);
        float target = Mathf.Clamp01(bar.unit.CurrentHP / max);
        float fromHp = bar.shownHp, toHp = Mathf.Max(0, bar.unit.CurrentHP);
        bool losing = target < bar.shown;

        if (losing)
        {
            // the red drops at once, the HP number counts down with the trail
            bar.shown = target; SetFill(bar.fill, bar.shown, bar.fillFromRight); Tint(bar);
            yield return new WaitForSeconds(trailDelay);
            float startTrail = bar.trailShown;
            for (float t = 0f; t < trailTime; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / trailTime);
                bar.trailShown = Mathf.Lerp(startTrail, target, k);
                bar.shownHp = Mathf.Lerp(fromHp, toHp, k);
                SetFill(bar.trail, bar.trailShown, bar.fillFromRight);
                bar.hpValue.text = Mathf.CeilToInt(bar.shownHp).ToString();
                yield return null;
            }
        }
        else
        {
            // healing: a beat on the old value, then the red grows back smoothly
            yield return new WaitForSeconds(trailDelay);
            float start = bar.shown;
            for (float t = 0f; t < trailTime; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / trailTime);
                bar.shown = Mathf.Lerp(start, target, k);
                bar.shownHp = Mathf.Lerp(fromHp, toHp, k);
                SetFill(bar.fill, bar.shown, bar.fillFromRight);
                bar.hpValue.text = Mathf.CeilToInt(bar.shownHp).ToString();
                Tint(bar);
                yield return null;
            }
        }
        bar.shown = bar.trailShown = target; bar.shownHp = toHp;
        SetFill(bar.fill, target, bar.fillFromRight); SetFill(bar.trail, target, bar.fillFromRight);
        bar.hpValue.text = Mathf.RoundToInt(toHp).ToString();
        Tint(bar);
        bar.anim = null;
    }

    static void Tint(Bar bar)
    {
        var img = bar.fill.GetComponent<Image>();
        img.color = Color.Lerp(FillLow, FillColor, Mathf.Clamp01(bar.shown * 2f));
    }

    // fill grows away from the diamond: player bar from the left, enemy bar from the right
    static void SetFill(RectTransform r, float v, bool fromRight)
    {
        v = Mathf.Clamp01(v);
        if (fromRight) { r.anchorMin = new Vector2(1f - v, 0f); r.anchorMax = Vector2.one; }
        else { r.anchorMin = Vector2.zero; r.anchorMax = new Vector2(v, 1f); }
        r.offsetMin = r.offsetMax = Vector2.zero;
    }

    void Bind(Bar bar, Unit u)
    {
        bool same = bar.unit == u;
        bar.unit = u;
        if (bar.anim != null) { StopCoroutine(bar.anim); bar.anim = null; }
        if (bar.previewing)
        {
            bar.previewing = false;
            bar.trail.GetComponent<Image>().color = TrailColor;
            if (bar.hpLabel != null) { bar.hpLabel.text = "HP"; bar.hpLabel.color = TextColor; }
        }
        float max = Mathf.Max(1, u.Data.MaxHP);
        float v = Mathf.Clamp01(u.CurrentHP / max);
        bar.shown = bar.trailShown = v; bar.shownHp = u.CurrentHP;
        SetFill(bar.fill, v, bar.fillFromRight); SetFill(bar.trail, v, bar.fillFromRight);
        bar.hpValue.text = u.CurrentHP.ToString();
        bar.nameText.text = u.Data.UnitName + "   <size=75%>" + LvlWord.Current + " " + u.Data.Level + "</size>";
        Tint(bar);
    }

    static readonly LocalizedText LvlWord = new LocalizedText("LVL", "NV");

    IEnumerator HideRoutine()
    {
        // let a running drain finish first, then a short beat
        float guard = 0f;
        while (guard < 1.5f && ((_player.anim != null) || (_enemy.anim != null))) { guard += Time.deltaTime; yield return null; }
        yield return new WaitForSeconds(hideDelay);
        yield return FadeOut(0.2f);
    }

    // ------------------------------------------------------------------ placement

    // the player's bar where the hover preview sits; the enemy's mirrored across the screen centre
    void Place()
    {
        // by FRACTION of the screen (independent of the canvas scale): default bottom-left
        Vector2 frac = new Vector2(0.21f, 0.15f);
        var preview = FindFirstObjectByType<UnitMiniPreviewUI>(FindObjectsInactive.Include);
        RectTransform pr = preview != null ? PanelRect(preview) : null;
        if (pr != null && Screen.width > 0 && Screen.height > 0)
        {
            var c = pr.GetComponentInParent<Canvas>(true);
            Camera cam = c != null && c.renderMode != RenderMode.ScreenSpaceOverlay ? c.worldCamera : null;
            var corners = new Vector3[4]; pr.GetWorldCorners(corners);
            Vector2 screen = (RectTransformUtility.WorldToScreenPoint(cam, corners[0]) + RectTransformUtility.WorldToScreenPoint(cam, corners[2])) * 0.5f;
            frac = new Vector2(screen.x / Screen.width, screen.y / Screen.height);
        }
        // keep each whole bar on screen (its drawn part spans about 72% of the image width)
        const float canvasW = 1920f;
        float half = panelWidth * 0.40f / canvasW + 0.01f;
        frac.x = Mathf.Clamp(frac.x, half, 1f - half);
        _player.root.anchorMin = _player.root.anchorMax = frac;
        _enemy.root.anchorMin = _enemy.root.anchorMax = new Vector2(1f - frac.x, frac.y);
        _player.root.anchoredPosition = _enemy.root.anchoredPosition = Vector2.zero;
    }

    static RectTransform PanelRect(UnitMiniPreviewUI p)
    {
        var f = typeof(UnitMiniPreviewUI).GetField("panelRoot", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        var go = f != null ? f.GetValue(p) as GameObject : null;
        return go != null ? go.transform as RectTransform : p.transform as RectTransform;
    }

    // ------------------------------------------------------------------ build

    static MiniHPBarsUI Get()
    {
        if (_inst != null) return _inst;
        // the piece of the BattleScene prefab (editable in the editor); built in code only if it is missing
        _inst = FindFirstObjectByType<MiniHPBarsUI>(FindObjectsInactive.Include);
        if (_inst == null)
        {
            var go = new GameObject("MiniHPBarsUI", typeof(RectTransform));
            _inst = go.AddComponent<MiniHPBarsUI>();
            _inst.BuildHierarchy(null);
            DontDestroyOnLoad(go);
        }
        _inst.Bind();
        return _inst;
    }

    /// <summary>Finds the two bars by name (Player / Enemy, each with Track/Fill, Track/Trail, Diamond/HPLabel,
    /// Diamond/HPValue, Plate/Name).</summary>
    public void Bind()
    {
        if (_player != null) return;
        _group = GetComponent<CanvasGroup>();
        _player = BindBar("Player", false);
        _enemy = BindBar("Enemy", true);
    }

    Bar BindBar(string name, bool fromRight)
    {
        var root = transform.Find(name) as RectTransform;
        if (root == null) { Debug.LogWarning("[MiniHPBars] Missing '" + name + "' in " + this.name, this); return new Bar(); }
        var b = new Bar { root = root, fillFromRight = fromRight };
        b.track = root.Find("Track") as RectTransform;
        b.fill = root.Find("Track/Fill") as RectTransform;
        b.trail = root.Find("Track/Trail") as RectTransform;
        b.hpLabel = root.Find("Diamond/HPLabel")?.GetComponent<TMP_Text>();
        b.hpValue = root.Find("Diamond/HPValue")?.GetComponent<TMP_Text>();
        b.nameText = root.Find("Plate/Name")?.GetComponent<TMP_Text>();
        if (b.fill == null || b.trail == null || b.hpValue == null || b.nameText == null)
            Debug.LogWarning("[MiniHPBars] '" + name + "' is missing a part (Track/Fill, Track/Trail, Diamond/HPValue, Plate/Name).", this);
        return b;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _inst = null; _hookedTm = null; }

    /// <summary>Builds the two bars under this object (used once to make the prefab; also the fallback at runtime).
    /// font: the text font (null = the hover preview's font, else the game's serif).</summary>
    public void BuildHierarchy(TMP_FontAsset font)
    {
        _font = font;
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 29000;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0f;   // width-matched: the canvas is always 1920 wide
        var group = gameObject.AddComponent<CanvasGroup>(); group.blocksRaycasts = false; group.interactable = false;
        var rt = (RectTransform)transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;

        // the font of the hover preview (same look); else the game's serif
        var preview = _font == null ? FindFirstObjectByType<UnitMiniPreviewUI>(FindObjectsInactive.Include) : null;
        if (preview != null)
        {
            var f = typeof(UnitMiniPreviewUI).GetField("levelText", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var t = f != null ? f.GetValue(preview) as TMP_Text : null;
            if (t != null) _font = t.font;
        }
        if (_font == null) { var s = Resources.Load<GameObject>("UI/SettingsMenu"); var sm = s != null ? s.GetComponent<Title.SettingsMenu>() : null; if (sm != null) _font = sm.font; }

        MakeBar("Player", Resources.Load<Texture2D>("UI/Battle/miniHPBar"), PlayerTrack, PlayerDiamond, PlayerPlate, false);
        MakeBar("Enemy", Resources.Load<Texture2D>("UI/Battle/miniHPBarEnemy"), EnemyTrack, EnemyDiamond, EnemyPlate, true);
        gameObject.SetActive(false);
    }

    Bar MakeBar(string name, Texture2D frameTex, Rect track, Vector2 diamond, Rect plate, bool fromRight)
    {
        var b = new Bar { fillFromRight = fromRight };
        float scale = panelWidth / ImgW;
        b.root = NewRect(name, (RectTransform)transform);
        b.root.anchorMin = b.root.anchorMax = new Vector2(0.5f, 0.5f);
        b.root.sizeDelta = new Vector2(ImgW, ImgH) * scale;

        var frame = NewRect("Frame", b.root); frame.anchorMin = Vector2.zero; frame.anchorMax = Vector2.one; frame.offsetMin = frame.offsetMax = Vector2.zero;
        var raw = frame.gameObject.AddComponent<RawImage>(); raw.texture = frameTex; raw.raycastTarget = false;

        // bar ON the frame's dark track (the track is painted opaque in the image), a little inside its gold edges
        var inset = Rect.MinMaxRect(track.xMin + 4, track.yMin + 6, track.xMax - 4, track.yMax - 6);
        b.track = NewRect("Track", b.root); PlaceImg(b.track, inset, scale);
        b.trail = NewRect("Trail", b.track); var ti = b.trail.gameObject.AddComponent<Image>(); ti.color = TrailColor; ti.raycastTarget = false;
        b.fill = NewRect("Fill", b.track); var fi = b.fill.gameObject.AddComponent<Image>(); fi.color = FillColor; fi.raycastTarget = false;
        // a soft highlight line on the fill, for some depth
        var shine = NewRect("Shine", b.fill); shine.anchorMin = new Vector2(0f, 0.55f); shine.anchorMax = new Vector2(1f, 0.8f); shine.offsetMin = shine.offsetMax = Vector2.zero;
        var si = shine.gameObject.AddComponent<Image>(); si.color = new Color(1f, 0.55f, 0.45f, 0.22f); si.raycastTarget = false;

        // diamond: HP label + value
        var d = NewRect("Diamond", b.root); PlaceImg(d, new Rect(diamond.x - 95, diamond.y - 95, 190, 190), scale);
        b.hpLabel = NewText("HPLabel", d, 22, TextAlignmentOptions.Bottom); Fill(b.hpLabel.rectTransform, 0.1f, 0.55f, 0.9f, 0.9f); b.hpLabel.text = "HP";
        b.hpValue = NewText("HPValue", d, 44, TextAlignmentOptions.Top); Fill(b.hpValue.rectTransform, 0.08f, 0.08f, 0.92f, 0.62f);

        // plate: name + level
        var p = NewRect("Plate", b.root); PlaceImg(p, plate, scale);
        b.nameText = NewText("Name", p, 30, TextAlignmentOptions.Center); Fill(b.nameText.rectTransform, 0.06f, 0.05f, 0.94f, 0.95f);
        b.nameText.richText = true;
        return b;
    }

    // image pixels (top-left origin) -> local rect inside the bar root
    static void PlaceImg(RectTransform r, Rect px, float scale)
    {
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.sizeDelta = new Vector2(px.width, px.height) * scale;
        r.anchoredPosition = new Vector2(px.center.x - ImgW * 0.5f, ImgH * 0.5f - px.center.y) * scale;
    }

    static void Fill(RectTransform r, float x0, float y0, float x1, float y1)
    {
        r.anchorMin = new Vector2(x0, y0); r.anchorMax = new Vector2(x1, y1); r.offsetMin = r.offsetMax = Vector2.zero;
    }

    static RectTransform NewRect(string name, RectTransform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    TMP_Text NewText(string name, RectTransform parent, float size, TextAlignmentOptions align)
    {
        var t = NewRect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        if (_font != null) t.font = _font;
        t.fontSize = size; t.color = TextColor; t.alignment = align; t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.outlineWidth = 0.15f; t.outlineColor = new Color32(0, 0, 0, 200);
        TextFit.Auto(t);
        return t;
    }
}
