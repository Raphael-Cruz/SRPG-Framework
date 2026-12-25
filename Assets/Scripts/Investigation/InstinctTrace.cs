using UnityEngine;

/// <summary>Something only Gunnar's Instinct reveals (footprints, drag marks, a chalk sign...): its renderers fade in
/// while the Instinct is held. Optional quest condition.</summary>
public class InstinctTrace : MonoBehaviour
{
    public QuestCondition when = new QuestCondition();
    public Color tint = new Color(0.55f, 0.8f, 1f, 1f);

    Renderer[] _rs;
    MaterialPropertyBlock _mpb;

    void Awake() { _rs = GetComponentsInChildren<Renderer>(true); _mpb = new MaterialPropertyBlock(); Show(0f); }

    void LateUpdate() => Show(when.Met() ? InvestigationRuntime.InstinctLevel : 0f);

    void Show(float k)
    {
        if (_rs == null) return;
        foreach (Renderer r in _rs)
        {
            if (r == null) continue;
            r.enabled = k > 0.01f;
            if (!r.enabled) continue;
            Color c = tint; c.a *= k;
            r.GetPropertyBlock(_mpb);
            _mpb.SetColor("_BaseColor", c);
            r.SetPropertyBlock(_mpb);
        }
    }
}
