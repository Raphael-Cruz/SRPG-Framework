using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Small plates over every unit on a battle map: the class's weapon glyph (bow for archers, axe for warriors...) and
/// a thin HP bar in the team's colour. Shown ONLY while the player holds Shift / LT (GameInput.InfoHeld; a short delay
/// before they show and before they go), and only while the battle is being fought: never in the preparation, the
/// victory / defeat (victory screen, after-battle talks, the grave scene), scripted battle scenes, dialogues, tips,
/// black screens. While shown: half see-through, fully shown for the unit taking its turn, the one under the cursor
/// and anyone whose HP just changed.
/// Look = prefab Resources/UI/Battle/UnitPlate (one plate: diamond Frame = ClassGlyphs/IconFrame, the glyph over it, a
/// slanted bar from its right corner; parts found by name: Icon, Bar/Trail, Bar/Fill).
/// Glyphs = Resources/UI/ClassGlyphs/&lt;WeaponType&gt;.png (a class's own 'Plate Glyph' wins when set).
/// Switch off: untick 'Enabled' on the UnitPlate prefab's root (or UnitPlates.Enabled = false).
/// </summary>
public class UnitPlates : MonoBehaviour
{
    public const string PrefabResource = "UI/Battle/UnitPlate";
    public static bool Enabled = true;

    public float headroom = 0.35f;                 // metres above the model's top
    public float idleAlpha = 0.7f;
    public float flashSeconds = 2.5f;              // fully visible this long after an HP change
    public float showDelay = 0.12f;                // Shift / LT held this long before the plates show
    public float hideDelay = 0.2f;                 // and they stay this long after it is let go

    bool _held;
    float _heldFor, _releasedFor;
    BattleScenarioDirector[] _directors = new BattleScenarioDirector[0];

    static readonly Color PlayerColor = new Color32(0x4F, 0xB3, 0xE8, 0xFF);
    static readonly Color AllyColor = new Color32(0x6C, 0xC8, 0x5A, 0xFF);
    static readonly Color EnemyColor = new Color32(0xD9, 0x4A, 0x3A, 0xFF);

    class Plate
    {
        public Unit unit; public RectTransform rt; public CanvasGroup group; public Image icon, fill, trail;
        public Renderer[] renderers; public Color iconColor = Color.white; public float shown = -1f, trailValue = 1f, lastHp = -1f, flashUntil;
    }

    readonly Dictionary<Unit, Plate> _plates = new Dictionary<Unit, Plate>();
    readonly Dictionary<WeaponType, Sprite> _glyphs = new Dictionary<WeaponType, Sprite>();
    GameObject _prefab;
    RectTransform _root;
    float _nextScan;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        var prefab = Resources.Load<GameObject>(PrefabResource);
        if (prefab == null || !prefab.activeSelf) return;
        var go = new GameObject("UnitPlates", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        DontDestroyOnLoad(go);
        var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = -20;   // under every battle UI
        var s = go.GetComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        s.referenceResolution = new Vector2(1920f, 1080f); s.matchWidthOrHeight = 1f;
        var p = go.AddComponent<UnitPlates>(); p._prefab = prefab; p._root = (RectTransform)go.transform;
    }

    Sprite Glyph(Unit u)
    {
        if (u.Data != null && u.Data.PlateGlyph != null) return u.Data.PlateGlyph;   // the unit's own icon wins
        CharacterClassData cls = u.Data != null ? u.Data.CharacterClass : null;
        if (cls == null) return null;
        if (cls.PlateGlyph != null) return cls.PlateGlyph;
        if (!_glyphs.TryGetValue(cls.Weapon, out Sprite s))
        {
            s = Resources.Load<Sprite>("UI/ClassGlyphs/" + cls.Weapon);
            _glyphs[cls.Weapon] = s;
        }
        return s;
    }

    bool Hidden()
    {
        if (!Enabled || BattleManager.Instance == null) return true;
        if (BattleManager.Instance.State != BattleState.Fighting || VictoryScreenUI.IsShowing) return true;   // only while fighting
        foreach (var d in _directors) if (d != null && d.IsPlaying) return true;                             // a scripted battle scene
        if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive) return true;
        return TipsUI.IsOpen || SceneFader.IsCovering || LoadingScreen.IsShowing;
    }

    // Shift / LT, with a short delay both ways
    bool Held()
    {
        if (GameInput.InfoHeld) { _heldFor += Time.unscaledDeltaTime; _releasedFor = 0f; if (_heldFor >= showDelay) _held = true; }
        else { _releasedFor += Time.unscaledDeltaTime; _heldFor = 0f; if (_releasedFor >= hideDelay) _held = false; }
        return _held;
    }

    void LateUpdate()
    {
        if (BattleManager.Instance == null) { if (_plates.Count > 0) Clear(); _held = false; return; }
        if (Time.unscaledTime >= _nextScan) { _nextScan = Time.unscaledTime + 0.5f; Scan(); _directors = FindObjectsByType<BattleScenarioDirector>(FindObjectsInactive.Exclude); }
        bool hidden = !Held() | Hidden();

        Camera cam = Camera.main;
        Unit current = TurnManager.Instance != null ? TurnManager.Instance.CurrentUnit : null;
        var dead = new List<Unit>();
        foreach (var kv in _plates)
        {
            Plate p = kv.Value;
            if (p.unit == null || p.rt == null) { dead.Add(kv.Key); continue; }
            Unit u = p.unit;
            float max = u.Data != null ? Mathf.Max(1, u.Data.MaxHP) : 1f;
            float hp = Mathf.Clamp01(u.CurrentHP / max);
            if (p.lastHp >= 0f && !Mathf.Approximately(hp, p.lastHp)) p.flashUntil = Time.unscaledTime + flashSeconds;
            p.lastHp = hp;
            if (p.shown < 0f) { p.shown = hp; p.trailValue = hp; }
            p.shown = Mathf.MoveTowards(p.shown, hp, Time.unscaledDeltaTime * 1.5f);
            p.trailValue = p.trailValue > p.shown ? Mathf.MoveTowards(p.trailValue, p.shown, Time.unscaledDeltaTime * 0.5f) : p.shown;
            if (p.fill != null) { p.fill.fillAmount = p.shown; p.fill.color = TeamColor(u); }
            if (p.trail != null) p.trail.fillAmount = p.trailValue;

            bool visible = !hidden && cam != null && u.IsAlive && !u.HasFled && u.gameObject.activeInHierarchy;
            Vector3 screen = Vector3.zero;
            if (visible)
            {
                Vector3 top = TopOf(p);
                screen = cam.WorldToScreenPoint(top);
                visible = screen.z > 0f;
            }
            bool kneeling = FinishingBlow.IsKneeling(u);
            float target = !visible ? 0f : (u == current || kneeling || Time.unscaledTime < p.flashUntil || Hovered(u)) ? 1f : idleAlpha;
            if (p.icon != null)   // a kneeling enemy (Finishing Blow): the glyph pulses red - execute it
                p.icon.color = kneeling ? Color.Lerp(new Color(1f, 0.35f, 0.25f), Color.white, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f)) : p.iconColor;
            p.group.alpha = Mathf.MoveTowards(p.group.alpha, target, Time.unscaledDeltaTime * 4f);
            if (visible && RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, null, out Vector2 local))
                p.rt.anchoredPosition = local;
        }
        foreach (Unit u in dead) Remove(u);
    }

    static bool Hovered(Unit u)
    {
        GridTile t = MouseSelector.Instance != null ? MouseSelector.Instance.MarkedTile : null;
        return t != null && t == u.CurrentTile;
    }

    Vector3 TopOf(Plate p)
    {
        bool any = false; Bounds b = default;
        if (p.renderers != null)
            foreach (Renderer r in p.renderers)
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || r is ParticleSystemRenderer) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
        Vector3 pos = p.unit.transform.position;
        float y = any ? Mathf.Min(b.max.y, pos.y + 3f) : pos.y + 2f;
        return new Vector3(pos.x, y + headroom, pos.z);
    }

    void Scan()
    {
        foreach (Unit u in FindObjectsByType<Unit>(FindObjectsSortMode.None))
        {
            if (u == null || _plates.ContainsKey(u) || u.Data == null) continue;
            var go = Instantiate(_prefab, _root, false);
            go.name = "Plate_" + u.name;
            var p = new Plate
            {
                unit = u, rt = (RectTransform)go.transform,
                group = go.GetComponent<CanvasGroup>() ?? go.AddComponent<CanvasGroup>(),
                icon = go.transform.Find("Icon")?.GetComponent<Image>(),
                fill = go.transform.Find("Bar/Fill")?.GetComponent<Image>(),
                trail = go.transform.Find("Bar/Trail")?.GetComponent<Image>(),
                renderers = u.GetComponentsInChildren<Renderer>(true),
            };
            p.group.alpha = 0f; p.group.blocksRaycasts = false; p.group.interactable = false;
            Sprite g = Glyph(u);
            if (p.icon != null) { p.icon.sprite = g; p.icon.enabled = g != null; p.iconColor = p.icon.color; }
            _plates[u] = p;
        }
    }

    static Color TeamColor(Unit u) => u.Team == UnitTeam.Enemy ? EnemyColor : u.Team == UnitTeam.Ally ? AllyColor : PlayerColor;

    void Remove(Unit u)
    {
        if (_plates.TryGetValue(u, out Plate p) && p.rt != null) Destroy(p.rt.gameObject);
        _plates.Remove(u);
    }

    void Clear()
    {
        foreach (var p in _plates.Values) if (p.rt != null) Destroy(p.rt.gameObject);
        _plates.Clear();
    }
}
