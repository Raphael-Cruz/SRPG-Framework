using TMPro;
using UnityEngine;

/// <summary>
/// A floating label in the world that says what can be done there: "[E] PLAN", "[E] REST", "[E] LEAVE".
/// It is always faintly visible (so the player sees where things are) and lights up while the player can use it.
/// Whoever owns the action (RestBed, SceneDoor, WarRoomSpot) calls SetActive(true / false).
///
/// The look is the prefab Resources/UI/WarRoom/InteractPrompt (a small world-space Canvas; edit it freely - parts
/// are found by name: Key/Letter, Label). Drop it into a scene and fill Label.
/// </summary>
public class InteractPrompt : MonoBehaviour
{
    [Tooltip("What the label says (English / Portuguese).")]
    public LocalizedText label = new LocalizedText("USE", "USAR");
    [Tooltip("The key shown in the little box.")]
    public string key = "E";
    [Tooltip("Opacity while the player is NOT close enough to use it (0 = hidden).")]
    [Range(0f, 1f)] public float idleAlpha = 0.45f;
    [Tooltip("Seconds to light up / dim.")]
    public float fadeTime = 0.15f;
    [Tooltip("How much it bobs up and down (m) while lit.")]
    public float bobHeight = 0.04f;
    public float bobSpeed = 2.4f;
    [Tooltip("The plate's art while usable / while not (codex button_active / button_desactived). Empty = leave the plate as it is. " +
             "If the Plate's own Image shows any other picture, that picture is kept and these are not used.")]
    public Sprite plateActive, plateIdle;

    CanvasGroup _group;
    TMP_Text _label, _key;
    UnityEngine.UI.Image _plate;
    bool _ownArt;
    GameObject _keyBox;
    bool _active, _hidden;
    float _alpha = -1f, _baseY;

    void Awake()
    {
        _group = GetComponentInChildren<CanvasGroup>(true);
        Transform k = Find("Key");
        _keyBox = k != null ? k.gameObject : null;
        _key = Find("Key/Letter")?.GetComponent<TMP_Text>();
        _label = Find("Label")?.GetComponent<TMP_Text>();
        _plate = Find("Plate")?.GetComponent<UnityEngine.UI.Image>();
        // a plate whose picture was changed by hand (in the prefab or the scene) keeps it: only the default art lights up
        _ownArt = _plate != null && _plate.sprite != null && _plate.sprite != plateIdle && _plate.sprite != plateActive;
        _baseY = transform.localPosition.y;
        Refresh();
    }

    Transform Find(string path)
    {
        Transform t = transform.Find(path);
        if (t != null) return t;
        foreach (Transform c in transform) { t = c.Find(path); if (t != null) return t; }   // under the Canvas child
        return null;
    }

    void OnEnable() { LocalizationManager.OnLanguageChanged += OnLanguage; Refresh(); }
    void OnDisable() { LocalizationManager.OnLanguageChanged -= OnLanguage; }
    void OnLanguage(GameLanguage _) => Refresh();

    void Refresh()
    {
        if (_label != null) _label.text = label.Current;
        if (_key != null) _key.text = key;
    }

    /// <summary>Lit (the player can use it now) or dim.</summary>
    public void SetActive(bool on) { _active = on; }

    /// <summary>Hidden completely (e.g. while a window is open or during a dialogue).</summary>
    public void SetHidden(bool hidden) { _hidden = hidden; }

    void LateUpdate()
    {
        float target = _hidden ? 0f : (_active ? 1f : idleAlpha);
        if (_alpha < 0f) _alpha = target;
        _alpha = Mathf.MoveTowards(_alpha, target, fadeTime > 0f ? Time.unscaledDeltaTime / fadeTime : 1f);
        if (_group != null) _group.alpha = _alpha;
        if (_keyBox != null && _keyBox.activeSelf != _active) _keyBox.SetActive(_active);   // the key only when usable
        Sprite plate = _active ? plateActive : plateIdle;
        if (!_ownArt && _plate != null && plate != null && _plate.sprite != plate) _plate.sprite = plate;

        Vector3 p = transform.localPosition;
        p.y = _baseY + (_active ? Mathf.Sin(Time.time * bobSpeed) * bobHeight : 0f);
        transform.localPosition = p;

        Camera cam = Camera.main;
        if (cam != null) transform.rotation = cam.transform.rotation;   // flat to the screen, never skewed
    }
}
