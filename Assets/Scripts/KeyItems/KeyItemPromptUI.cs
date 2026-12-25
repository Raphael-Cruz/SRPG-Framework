using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The "TAKE / PEGAR" prompt shown when the player is close to a key item (KeyItemPickup). A screen canvas that follows
/// the item's spot on screen: always on top (walls never cut it), same size at any distance.
/// The look is the prefab Resources/UI/KeyItems/KeyItemPrompt - edit it freely in the prefab editor (everything is
/// visible there; the code only fades the root CanvasGroup). Parts found by name anywhere under it: Prompt (the box
/// that moves), Label, Button (the key / pad button picture), Key (the letter on the keyboard key).
/// One prompt is shared by every pickup: a pickup calls Track each frame it wants it shown.
/// </summary>
public class KeyItemPromptUI : MonoBehaviour
{
    public LocalizedText label = new LocalizedText("TAKE", "PEGAR");
    [Tooltip("Button pictures: keyboard key (with the letter on it), Xbox A, PlayStation Cross.")]
    public Sprite keyBadge, xboxAction, psAction;
    public string keyboardKey = "E";
    [Tooltip("Screen offset from the item's spot (reference pixels, 1080 high).")]
    public Vector2 offset = new Vector2(0f, 30f);
    public float fadeTime = 0.15f;
    [Tooltip("Gentle up/down bob (reference pixels) and its speed.")]
    public float bob = 4f, bobSpeed = 2.4f;

    static KeyItemPromptUI _inst;
    CanvasGroup _group;
    RectTransform _box, _canvasRect;
    TMP_Text _label, _key;
    Image _button;
    Vector3 _world;
    int _trackedFrame = -10;
    float _alpha;

    /// <summary>Show the prompt over this world point this frame (call every frame it should stay).</summary>
    public static void Track(Vector3 world) => Track(world, null);

    /// <summary>Same, with another word on the prompt this frame (e.g. EXAMINE for a clue).</summary>
    public static void Track(Vector3 world, LocalizedText? text)
    {
        if (_inst == null)
        {
            var prefab = Resources.Load<KeyItemPromptUI>("UI/KeyItems/KeyItemPrompt");
            if (prefab == null) return;
            _inst = Instantiate(prefab);
            _inst.name = "KeyItemPrompt";
            DontDestroyOnLoad(_inst.gameObject);
        }
        _inst._world = world;
        _inst._trackedFrame = Time.frameCount;
        _inst._text = text;
    }

    Transform Part(string n)
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }

    void Awake()
    {
        _group = GetComponent<CanvasGroup>();
        _canvasRect = (RectTransform)transform;
        _box = Part("Prompt") as RectTransform;
        _label = Part("Label")?.GetComponent<TMP_Text>();
        _key = Part("Key")?.GetComponent<TMP_Text>();
        _button = Part("Button")?.GetComponent<Image>();
        _alpha = 0f;
        if (_group != null) _group.alpha = 0f;
        Refresh();
    }

    void OnEnable() { LocalizationManager.OnLanguageChanged += OnLanguage; InputGlyphs.Changed += Refresh; }
    void OnDisable() { LocalizationManager.OnLanguageChanged -= OnLanguage; InputGlyphs.Changed -= Refresh; }
    void OnLanguage(GameLanguage _) => Refresh();

    void Refresh()
    {
        if (_label != null) { _label.text = label.Current; _shown = null; }
        bool pad = InputGlyphs.UsingPad;
        Sprite s = !pad ? keyBadge : InputGlyphs.PadKind == InputGlyphs.Pad.PlayStation ? psAction : xboxAction;
        if (_button != null && s != null) _button.sprite = s;
        if (_key != null) { _key.gameObject.SetActive(!pad); _key.text = keyboardKey; }
    }

    LocalizedText? _text;
    string _shown;

    void LateUpdate()
    {
        if (_label != null)
        {
            string words = _text.HasValue ? _text.Value.Current : label.Current;
            if (words != _shown) { _label.text = words; _shown = words; }
        }
        bool want = Time.frameCount - _trackedFrame <= 1;
        Camera cam = Camera.main;
        if (want && cam != null && _box != null)
        {
            Vector3 sp = cam.WorldToScreenPoint(_world);
            if (sp.z <= 0f) want = false;
            else
            {
                float k = _canvasRect.rect.height / Mathf.Max(1f, Screen.height);   // screen pixels -> canvas units
                Vector2 p = new Vector2((sp.x - Screen.width * 0.5f) * k, (sp.y - Screen.height * 0.5f) * k);
                _box.anchoredPosition = p + offset + Vector2.up * bob * Mathf.Sin(Time.unscaledTime * bobSpeed);
            }
        }
        _alpha = Mathf.MoveTowards(_alpha, want ? 1f : 0f, Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeTime));
        if (_group != null) _group.alpha = _alpha;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Init() { _inst = null; }
}
