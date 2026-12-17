using UnityEngine;

/// <summary>
/// The screen copy of an InteractPrompt (rest, diary, plan, doors...): a screen canvas that sits over the prompt's spot
/// in the world - always the same size, never cut by walls. Made by InteractPrompt from the prefab
/// Resources/UI/Prompts/ScreenPrompt (edit it freely: Prompt is the box that moves; inside it Plate, Label, DPad,
/// DPad/Key, DPadGlow - the names InteractPrompt looks for). InteractPrompt drives the root CanvasGroup (lit / dim /
/// hidden); this drives the Prompt box's own CanvasGroup (position, and hiding a DIM prompt behind a wall or far away,
/// so dim prompts do not shine through buildings).
/// </summary>
public class ScreenPromptFollow : MonoBehaviour
{
    [Tooltip("Screen offset from the prompt's spot (reference pixels, 1080 high).")]
    public Vector2 offset = Vector2.zero;
    [Tooltip("A dim (not usable) prompt is hidden beyond this distance from the camera (m).")]
    public float dimMaxDistance = 14f;
    [Tooltip("A dim prompt is hidden when something solid is between the camera and it.")]
    public bool dimHiddenBehindWalls = true;
    public float fadeTime = 0.2f;

    [HideInInspector] public Transform target;
    [HideInInspector] public bool lit;

    Canvas _canvas;
    RectTransform _root, _box;
    CanvasGroup _boxGroup;
    float _vis = -1f;

    void Awake()
    {
        _canvas = GetComponent<Canvas>();
        _root = (RectTransform)transform;
        _box = transform.Find("Prompt") as RectTransform;
        if (_box != null) _boxGroup = _box.GetComponent<CanvasGroup>() ?? _box.gameObject.AddComponent<CanvasGroup>();
    }

    void LateUpdate()
    {
        if (target == null) { Destroy(gameObject); return; }
        bool on = target.gameObject.activeInHierarchy;
        if (_canvas != null && _canvas.enabled != on) _canvas.enabled = on;
        if (!on || _box == null) return;

        Camera cam = Camera.main;
        bool see = cam != null;
        if (see)
        {
            Vector3 sp = cam.WorldToScreenPoint(target.position);
            if (sp.z <= 0f) see = false;
            else
            {
                float k = _root.rect.height / Mathf.Max(1f, Screen.height);
                _box.anchoredPosition = new Vector2((sp.x - Screen.width * 0.5f) * k, (sp.y - Screen.height * 0.5f) * k) + offset;
                if (!lit)
                {
                    float dist = sp.z;
                    if (dist > dimMaxDistance) see = false;
                    else if (dimHiddenBehindWalls && Physics.Linecast(cam.transform.position, target.position, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore)
                             && hit.distance < dist - 0.6f && hit.collider.GetComponentInParent<PlayerController>() == null)
                        see = false;
                }
            }
        }
        float want = see ? 1f : 0f;
        _vis = _vis < 0f ? want : Mathf.MoveTowards(_vis, want, Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeTime));
        if (_boxGroup != null) _boxGroup.alpha = _vis;
    }
}
