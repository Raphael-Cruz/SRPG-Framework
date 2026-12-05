using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The exploration minimap in the top-right corner: the district seen from above (north up), the player as an
/// arrow in the middle, icons for doors (the War Room's has its own), shops and MinimapMarkers, and a BLINKING
/// point where the current quest wants the player (main quests first):
///  - an NPC whose talk completes an objective now (QuestDialogue), a 'reach a place' area (QuestArea), or a
///    MinimapTarget;
///  - in another district: the door that leads there;
///  - nothing to talk to but the party can deploy: the War Room's door.
/// Off the map, the point becomes an arrow on the rim (the War Room's icon too, so it is never lost).
/// Hidden in districts without a map (interiors), in battle, menus, talks, loadings, and when Settings > Minimap
/// is off. The neighbouring districts' maps are drawn underneath, each at its own place in the world (the map of
/// the district you are in on top), so near a district's edge you see the streets of the next one instead of a
/// smeared border; a map's Patches show another map over it where that one is better.
/// The prefab is Resources/UI/Minimap/MinimapUI (built by Tools > Minimap > Build Minimap Prefab;
/// edit it freely: the look is all in the prefab).
/// </summary>
public class MinimapUI : MonoBehaviour
{
    [Header("Parts")]
    public CanvasGroup group;
    [Tooltip("The round window: icons are placed inside its radius.")]
    public RectTransform window;
    public RawImage map;
    [Tooltip("Icons inside the circle (masked).")]
    public RectTransform iconLayer;
    [Tooltip("Arrows on the rim (not masked).")]
    public RectTransform rimLayer;
    public RectTransform playerArrow;
    public TMP_Text placeLabel;

    [Header("Icons")]
    public Sprite doorIcon;
    public Sprite warRoomIcon;
    public Sprite shopIcon;
    public Sprite forgeIcon;
    public Sprite pointIcon;
    public Sprite objectiveIcon;
    public Sprite rimArrowIcon;
    public float iconSize = 26f;
    public float objectiveSize = 30f;
    public Color objectiveColor = new Color(1f, 0.82f, 0.3f, 1f);

    [Header("View")]
    [Tooltip("Metres from the middle of the map to its rim.")]
    public float viewRadius = 55f;
    [Tooltip("Blinks per second of the objective point.")]
    public float blinkSpeed = 1.6f;
    public float fadeSpeed = 6f;
    [Tooltip("Metres over which the district's map fades into its neighbours' at its edges (no hard seam).")]
    public float edgeFeather = 6f;

    static MinimapUI _inst;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (_inst != null) return;
        GameObject prefab = Resources.Load<GameObject>("UI/Minimap/MinimapUI");
        if (prefab == null) return;
        GameObject go = Instantiate(prefab);
        go.name = "MinimapUI";
        DontDestroyOnLoad(go);
        _inst = go.GetComponent<MinimapUI>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _inst = null; }

    struct Mark { public Transform t; public MinimapMarker.Icon icon; public MinimapMarker marker; }

    readonly List<Mark> _marks = new List<Mark>();
    readonly List<Image> _icons = new List<Image>();
    Image _objective, _rimObjective;
    readonly List<Image> _rimIcons = new List<Image>();

    ExplorationDistrict _district;
    MinimapData _data;
    readonly List<(RawImage img, MinimapData data)> _under = new List<(RawImage, MinimapData)>();
    readonly List<(RectMask2D mask, RawImage img, MinimapData.Patch patch)> _patches = new List<(RectMask2D, RawImage, MinimapData.Patch)>();
    Vector3 _p; float _radius;
    RectMask2D _clip;
    Transform _player;
    float _nextScan, _nextTarget;
    Vector3? _target;

    void Awake()
    {
        if (_inst != null && _inst != this) { Destroy(gameObject); return; }
        _inst = this;
        if (group != null) group.alpha = 0f;
        _objective = NewIcon(iconLayer, objectiveIcon, objectiveSize, objectiveColor);
        _rimObjective = NewIcon(rimLayer, rimArrowIcon, objectiveSize, objectiveColor);
        LocalizationManager.OnLanguageChanged += OnLanguage;
    }

    void OnDestroy() { LocalizationManager.OnLanguageChanged -= OnLanguage; }
    void OnLanguage(GameLanguage _) { if (_district != null && placeLabel != null) placeLabel.text = _district.locationTitle.Current; }

    Image NewIcon(RectTransform parent, Sprite s, float size, Color c)
    {
        var go = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = s; img.color = c; img.raycastTarget = false; img.preserveAspect = true;
        img.rectTransform.sizeDelta = new Vector2(size, size);
        go.SetActive(false);
        return img;
    }

    bool Hidden()
    {
        if (!GameSettings.Minimap || _data == null || _data.picture == null || _player == null) return true;
        if (_district == null || !_district.isActiveAndEnabled) return true;
        if (BattleManager.Instance != null && BattleManager.Instance.isActiveAndEnabled) return true;
        if (UIFocus.AnyOpen || LoadingScreen.IsShowing || SceneFader.IsCovering || SceneVisit.Busy) return true;
        return DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive;
    }

    void Update()
    {
        if (_district != ExplorationDistrict.Current) SwitchTo(ExplorationDistrict.Current);
        if (_player == null || !_player.gameObject.activeInHierarchy) FindPlayer();

        bool show = !Hidden();
        if (group != null) group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, fadeSpeed * Time.unscaledDeltaTime);
        if (!show && (group == null || group.alpha <= 0f)) return;
        if (_data == null || _player == null) return;

        if (Time.unscaledTime >= _nextScan) { _nextScan = Time.unscaledTime + 1f; ScanMarks(); }
        if (Time.unscaledTime >= _nextTarget) { _nextTarget = Time.unscaledTime + 0.5f; _target = MinimapObjective.Find(_district, _player.position); }

        Vector3 p = _player.position;
        float radius = window.rect.width * 0.5f;
        _p = p; _radius = radius;
        PlaceMaps();
        if (playerArrow != null) playerArrow.localEulerAngles = new Vector3(0f, 0f, -_player.eulerAngles.y);

        PlaceMarks(p, radius);
        PlaceObjective(p, radius);
    }

    void FindPlayer()
    {
        GameObject go = GameObject.FindWithTag("Player");
        _player = go != null && go.activeInHierarchy ? go.transform : null;
    }

    void SwitchTo(ExplorationDistrict d)
    {
        _district = d;
        _data = d != null ? MinimapData.For(d.gameObject.scene.name) : null;
        if (map != null) { map.texture = _data != null ? _data.picture : null; map.uvRect = new Rect(0f, 0f, 1f, 1f); }
        BuildLayers();
        if (placeLabel != null) placeLabel.text = d != null ? d.locationTitle.Current : "";
        _nextScan = _nextTarget = 0f;
        _player = null;
    }

    // ------------------------------------------------------------------ the maps (this district's and its neighbours')

    void BuildLayers()
    {
        foreach (var u in _under) if (u.img != null) Destroy(u.img.gameObject);
        foreach (var pt in _patches) if (pt.mask != null) Destroy(pt.mask.gameObject);
        _under.Clear(); _patches.Clear();
        if (_data == null || map == null) return;

        // the district's map sits in a soft-edged clip, so it fades into the neighbours drawn under it
        if (_clip == null)
        {
            var go = new GameObject("MapClip", typeof(RectTransform), typeof(RectMask2D));
            go.transform.SetParent(map.transform.parent, false);
            go.transform.SetSiblingIndex(map.transform.GetSiblingIndex());
            _clip = go.GetComponent<RectMask2D>();
            map.transform.SetParent(go.transform, false);
            RectTransform mr = map.rectTransform;
            mr.anchorMin = Vector2.zero; mr.anchorMax = Vector2.one; mr.offsetMin = mr.offsetMax = Vector2.zero;
        }
        Transform layer = _clip.transform.parent;

        // neighbours: every other map whose area reaches this one's (plus what the window can show past its edge)
        Rect reach = _data.WorldRect;
        reach.xMin -= viewRadius * 2f; reach.yMin -= viewRadius * 2f; reach.xMax += viewRadius * 2f; reach.yMax += viewRadius * 2f;
        int at = _clip.transform.GetSiblingIndex();
        foreach (MinimapData other in Resources.LoadAll<MinimapData>("UI/Minimap/Maps"))
        {
            if (other == null || other == _data || other.picture == null || !other.WorldRect.Overlaps(reach)) continue;
            RawImage img = NewMap("Under_" + other.name, layer, other.picture);
            img.transform.SetSiblingIndex(at++);
            _under.Add((img, other));
        }
        // patches: another map shown over this one in an area, with a soft edge
        int after = _clip.transform.GetSiblingIndex() + 1;
        foreach (MinimapData.Patch patch in _data.patches)
        {
            if (patch == null || patch.from == null || patch.from.picture == null) continue;
            var go = new GameObject("Patch_" + patch.from.name, typeof(RectTransform), typeof(RectMask2D));
            go.transform.SetParent(layer, false);
            go.transform.SetSiblingIndex(after++);
            RawImage img = NewMap("Picture", go.transform, patch.from.picture);
            _patches.Add((go.GetComponent<RectMask2D>(), img, patch));
        }
    }

    static RawImage NewMap(string name, Transform parent, Texture tex)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<RawImage>();
        img.texture = tex; img.raycastTarget = false;
        return img;
    }

    // a world area (X/Z) as a rectangle around the middle of the window (where the player is)
    Vector2 Px(Vector2 worldXZ) => (worldXZ - new Vector2(_p.x, _p.z)) / viewRadius * _radius;

    void Place(RectTransform rt, Rect world, Vector2 relativeTo)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Px(world.center) - relativeTo;
        rt.sizeDelta = world.size / viewRadius * _radius;
    }

    void PlaceMaps()
    {
        if (_clip == null) return;
        Place((RectTransform)_clip.transform, _data.WorldRect, Vector2.zero);
        int edge = Mathf.Max(0, Mathf.RoundToInt(edgeFeather / viewRadius * _radius));
        if (_clip.softness.x != edge) _clip.softness = new Vector2Int(edge, edge);
        foreach (var u in _under) Place(u.img.rectTransform, u.data.WorldRect, Vector2.zero);
        foreach (var pt in _patches)
        {
            var area = new Rect(pt.patch.worldMin, pt.patch.worldSize);
            var mrt = (RectTransform)pt.mask.transform;
            Place(mrt, area, Vector2.zero);
            Place(pt.img.rectTransform, pt.patch.from.WorldRect, Px(area.center));
            int soft = Mathf.Max(0, Mathf.RoundToInt(pt.patch.feather / viewRadius * _radius));
            if (pt.mask.softness.x != soft) pt.mask.softness = new Vector2Int(soft, soft);
        }
    }

    // ------------------------------------------------------------------ icons

    void ScanMarks()
    {
        _marks.Clear();
        if (_district == null) return;
        var scene = _district.gameObject.scene;
        foreach (SceneDoor d in FindObjectsByType<SceneDoor>(FindObjectsSortMode.None))
        {
            if (d.gameObject.scene != scene || string.IsNullOrEmpty(d.TargetScene)) continue;
            _marks.Add(new Mark { t = d.transform, icon = d.TargetScene == MinimapObjective.WarRoomScene ? MinimapMarker.Icon.WarRoom : MinimapMarker.Icon.Door });
        }
        foreach (ShopOpener s in FindObjectsByType<ShopOpener>(FindObjectsSortMode.None))
            if (s.gameObject.scene == scene) _marks.Add(new Mark { t = s.transform, icon = MinimapMarker.Icon.Shop });
        foreach (MinimapMarker m in FindObjectsByType<MinimapMarker>(FindObjectsSortMode.None))
            if (m.gameObject.scene == scene) _marks.Add(new Mark { t = m.transform, icon = m.icon, marker = m });
    }

    Sprite SpriteOf(MinimapMarker.Icon i)
    {
        switch (i)
        {
            case MinimapMarker.Icon.Door: return doorIcon;
            case MinimapMarker.Icon.WarRoom: return warRoomIcon;
            case MinimapMarker.Icon.Shop: return shopIcon;
            case MinimapMarker.Icon.Forge: return forgeIcon != null ? forgeIcon : shopIcon;
            default: return pointIcon;
        }
    }

    Vector2 Offset(Vector3 world, Vector3 p, float radius) => new Vector2(world.x - p.x, world.z - p.z) / viewRadius * radius;

    void PlaceMarks(Vector3 p, float radius)
    {
        int used = 0, rimUsed = 0;
        foreach (Mark m in _marks)
        {
            if (m.t == null || (m.marker != null && !m.marker.Visible) || (m.marker == null && !m.t.gameObject.activeInHierarchy)) continue;
            Vector2 o = Offset(m.t.position, p, radius);
            float inside = radius - iconSize * 0.45f;
            if (o.magnitude <= inside)
            {
                Image img = Pool(_icons, iconLayer, used++);
                img.sprite = SpriteOf(m.icon);
                img.rectTransform.anchoredPosition = o;
                img.rectTransform.localEulerAngles = Vector3.zero;
            }
            else if (m.icon == MinimapMarker.Icon.WarRoom)          // the War Room is never lost: it waits on the rim
            {
                Image img = Pool(_rimIcons, rimLayer, rimUsed++);
                img.sprite = warRoomIcon;
                img.color = new Color(1f, 1f, 1f, 0.85f);
                img.rectTransform.sizeDelta = Vector2.one * iconSize * 0.85f;
                img.rectTransform.anchoredPosition = o.normalized * (radius - iconSize * 0.2f);
            }
        }
        for (int i = used; i < _icons.Count; i++) _icons[i].gameObject.SetActive(false);
        for (int i = rimUsed; i < _rimIcons.Count; i++) _rimIcons[i].gameObject.SetActive(false);
    }

    Image Pool(List<Image> list, RectTransform parent, int index)
    {
        while (list.Count <= index) list.Add(NewIcon(parent, pointIcon, iconSize, Color.white));
        Image img = list[index];
        if (!img.gameObject.activeSelf) img.gameObject.SetActive(true);
        return img;
    }

    void PlaceObjective(Vector3 p, float radius)
    {
        bool has = _target.HasValue;
        Vector2 o = has ? Offset(_target.Value, p, radius) : Vector2.zero;
        bool inside = has && o.magnitude <= radius - objectiveSize * 0.45f;
        float blink = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * blinkSpeed * Mathf.PI * 2f);
        float pulse = 1f + 0.18f * Mathf.Max(0f, Mathf.Sin(Time.unscaledTime * blinkSpeed * Mathf.PI * 2f));
        Color col = objectiveColor; col.a = blink;

        _objective.gameObject.SetActive(inside);
        if (inside)
        {
            _objective.rectTransform.anchoredPosition = o;
            _objective.rectTransform.localScale = Vector3.one * pulse;
            _objective.color = col;
            _objective.transform.SetAsLastSibling();
        }
        bool rim = has && !inside;
        _rimObjective.gameObject.SetActive(rim);
        if (rim)
        {
            Vector2 dir = o.normalized;
            _rimObjective.rectTransform.anchoredPosition = dir * (radius + objectiveSize * 0.15f);
            _rimObjective.rectTransform.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
            _rimObjective.rectTransform.localScale = Vector3.one * pulse;
            _rimObjective.color = col;
        }
    }
}
