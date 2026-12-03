using TMPro;
using UnityEngine;

/// <summary>
/// A floating "!" over a character that you can talk to. NPCDialogueTrigger adds it by itself and shows it while the
/// player is inside its trigger (hidden while they talk, while a window is open, or if there is nothing to say).
/// It sits a little above the top of the character's model, bobs up and down and always faces the camera.
/// Use 'Custom Prefab' to show your own object (an icon, a sprite...) instead of the "!" text.
/// </summary>
public class InteractionIndicator : MonoBehaviour
{
    [Tooltip("Optional: your own indicator object (instantiated above the character instead of the '!').")]
    public GameObject customPrefab;
    public string symbol = "!";
    public Color color = new Color32(0xF2, 0xC1, 0x4E, 0xFF);
    [Tooltip("Size of the '!' in world units.")]
    public float size = 0.6f;
    [Tooltip("Height above the top of the character's model.")]
    public float heightAbove = 0.35f;
    public float bobHeight = 0.08f, bobSpeed = 2.5f;
    [Tooltip("Seconds to appear / disappear.")]
    public float fadeTime = 0.15f;

    Transform _marker;
    TextMeshPro _text;
    float _baseY, _alpha;
    bool _wanted;

    /// <summary>Show / hide the indicator (with a short fade).</summary>
    public void SetVisible(bool on) { _wanted = on; if (on) Build(); }

    void Build()
    {
        if (_marker != null) return;
        if (customPrefab != null)
        {
            _marker = Instantiate(customPrefab, transform).transform;
        }
        else
        {
            var go = new GameObject("InteractionIndicator");
            go.transform.SetParent(transform, false);
            _text = go.AddComponent<TextMeshPro>();
            _text.text = symbol;
            _text.fontSize = size * 10f;                  // TextMeshPro in the world: font size 10 is about 1 unit tall
            _text.fontStyle = FontStyles.Bold;
            _text.alignment = TextAlignmentOptions.Center;
            _text.color = color;
            _text.outlineWidth = 0.25f;
            _text.outlineColor = new Color32(30, 20, 10, 255);
            _text.rectTransform.sizeDelta = new Vector2(2f, 2f);
            _marker = go.transform;
        }
        // the world size should not depend on the character's own scale
        Vector3 ls = transform.lossyScale;
        float k = 1f / Mathf.Max(0.0001f, Mathf.Max(ls.x, Mathf.Max(ls.y, ls.z)));
        _marker.localScale = Vector3.one * k * (_text != null ? 1f : size);
        _baseY = TopOfModel() + heightAbove;                 // world height above this object's pivot
        _marker.position = transform.position + Vector3.up * _baseY;
        _marker.gameObject.SetActive(false);
    }

    // top of the character's visible model (renderers), in WORLD units above this object's pivot (a model imported
    // lying down and rotated upright has its local "up" sideways: the world is the only safe direction)
    float TopOfModel()
    {
        bool any = false; Bounds b = default;
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (_marker != null && r.transform.IsChildOf(_marker)) continue;
            if (r is ParticleSystemRenderer) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        float worldTop = any ? b.max.y : transform.position.y + 2f;
        return worldTop - transform.position.y;
    }

    void LateUpdate()
    {
        if (_marker == null) return;
        float target = _wanted ? 1f : 0f;
        _alpha = Mathf.MoveTowards(_alpha, target, fadeTime > 0f ? Time.deltaTime / fadeTime : 1f);
        bool show = _alpha > 0.001f;
        if (_marker.gameObject.activeSelf != show)
        {
            _marker.gameObject.SetActive(show);
        }
        if (!show) return;

        // bob, and always face the camera
        _marker.position = transform.position + Vector3.up * (_baseY + Mathf.Sin(Time.time * bobSpeed) * bobHeight);
        Camera cam = Camera.main;
        if (cam != null) _marker.rotation = Quaternion.LookRotation(_marker.position - cam.transform.position, cam.transform.up);
        if (_text != null) { Color c = color; c.a *= _alpha; _text.color = c; }   // a custom prefab just turns on/off
    }
}
