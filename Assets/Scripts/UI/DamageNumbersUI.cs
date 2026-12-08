using System.Collections;
using TMPro;
using UnityEngine;

// Damage numbers that float up over a unit when it takes damage.
//
// Zero setup: this object creates itself when the game starts, listens to
// Unit.AnyDamaged and spawns a world-space number over the unit that was hit
// (over the cloned defender while the combat stage is showing). Critical hits
// get bigger yellow numbers plus a localized "CRITICAL!" tag.
public class DamageNumbersUI : MonoBehaviour
{
    private static DamageNumbersUI instance;

    private static readonly LocalizedText CritText = new LocalizedText("CRITICAL!", "CRÍTICO!");

    // ---- Look (tweak here or change the defaults in the code) ----
    private const float RiseHeight = 1.3f;
    private const float Lifetime = 1.1f;
    private const float NormalSize = 3.2f;
    private const float CritSize = 4.6f;
    // damage is RED; a critical is a brighter, hotter red (and bigger)
    private static readonly Color NormalColor = new Color(0.92f, 0.12f, 0.1f);
    private static readonly Color CritColor = new Color(1f, 0.32f, 0.12f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;

        GameObject go = new GameObject("DamageNumbers");
        instance = go.AddComponent<DamageNumbersUI>();
        DontDestroyOnLoad(go);
    }

    /// <summary>The battle is restarted (Retreat): the numbers still floating go away with their animations
    /// (the numbers belong to the battle scene; their animations run on this persistent object).</summary>
    public static void ClearAll()
    {
        if (instance == null) return;
        instance.StopAllCoroutines();
        foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Include))
            if (t != null && t.name == "DamageNumber" && t.parent == null) Destroy(t.gameObject);
    }

    private void OnEnable()
    {
        Unit.AnyDamaged += HandleDamage;
        Unit.AnyMissed += HandleMiss;
        Unit.AnyHealed += HandleHeal;
        UnitStatusController.AnyEffectChanged += HandleStatus;
    }

    private void OnDisable()
    {
        Unit.AnyDamaged -= HandleDamage;
        Unit.AnyMissed -= HandleMiss;
        Unit.AnyHealed -= HandleHeal;
        UnitStatusController.AnyEffectChanged -= HandleStatus;
    }

    // "DEF Up" in green / "Poisoned" in red, floating over the unit when an effect lands.
    private void HandleStatus(Unit unit, ActiveStatusEffect effect, bool applied)
    {
        if (unit == null || effect == null || !applied) return;

        Vector3 start = TopOf(unit.transform) + Vector3.up * 0.55f;
        StartCoroutine(FloatText(start, StatusEffectVisuals.DisplayName(effect.Type),
                                 StatusEffectVisuals.ColorFor(effect.Type), 2.4f, 1.5f));
    }

    private static readonly LocalizedText MissText = new LocalizedText("MISS", "ERROU");

    private Transform AnchorOf(Unit unit)
    {
        CombatPresentationController stage = CombatPresentationController.Instance;
        if (stage != null && stage.IsInCombatView && unit == stage.ActiveDefender && stage.DefenderStageTransform != null)
            return stage.DefenderStageTransform;
        return unit.transform;
    }

    private void HandleMiss(Unit unit)
    {
        if (!GameSettings.ShowDamageNumbers) return;   // Settings > Show Damage Numbers
        if (FinisherCutscene.Playing) return;          // a finishing move's cutscene: no numbers, no words
        if (unit == null) return;
        StartCoroutine(FloatText(TopOf(AnchorOf(unit)) + Vector3.up * 0.25f, MissText.Current, new Color(0.85f, 0.85f, 0.85f), NormalSize, Lifetime));
    }

    private void HandleHeal(Unit unit, int amount)
    {
        if (!GameSettings.ShowDamageNumbers) return;   // Settings > Show Damage Numbers
        if (FinisherCutscene.Playing) return;          // a finishing move's cutscene: no numbers, no words
        if (unit == null || amount <= 0) return;
        StartCoroutine(FloatText(TopOf(AnchorOf(unit)) + Vector3.up * 0.25f, "+" + amount, new Color(0.45f, 0.95f, 0.5f), NormalSize, Lifetime));
    }

    private void HandleDamage(Unit unit, int amount, bool isCrit)
    {
        if (!GameSettings.ShowDamageNumbers) return;   // Settings > Show Damage Numbers
        if (FinisherCutscene.Playing) return;          // a finishing move's cutscene: no numbers, no words
        if (unit == null || amount <= 0) return;

        Transform anchor = unit.transform;

        // While the combat stage is up, the defender on screen is its clone.
        CombatPresentationController stage = CombatPresentationController.Instance;
        if (stage != null && stage.IsInCombatView && unit == stage.ActiveDefender &&
            stage.DefenderStageTransform != null)
        {
            anchor = stage.DefenderStageTransform;
        }

        Vector3 start = TopOf(anchor) + Vector3.up * 0.25f;
        string content = isCrit ? $"{amount}\n<size=45%>{CritText.Current}</size>" : amount.ToString();
        StartCoroutine(FloatText(start, content, isCrit ? CritColor : NormalColor, isCrit ? CritSize : NormalSize, Lifetime));
    }

    // ------------------------------------------------------------------

    private IEnumerator FloatText(Vector3 start, string content, Color color, float size, float lifetime)
    {
        GameObject go = new GameObject("DamageNumber");
        go.transform.position = start;

        TextMeshPro text = go.AddComponent<TextMeshPro>();
        text.text = content;
        text.alignment = TextAlignmentOptions.Center;
        text.fontStyle = FontStyles.Bold;
        text.fontSize = size;
        text.color = color;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.outlineWidth = 0.25f;
        text.outlineColor = new Color32(20, 10, 10, 255);
        text.raycastTarget = false;

        // Draw over the scenery so the number is never hidden inside a body.
        Shader overlay = Shader.Find("TextMeshPro/Distance Field Overlay");
        if (overlay != null)
        {
            Material m = new Material(text.fontSharedMaterial) { shader = overlay };
            text.fontMaterial = m;
            text.outlineWidth = 0.25f;
            text.outlineColor = new Color32(20, 10, 10, 255);
        }

        // Slight random sideways offset so stacked hits don't overlap.
        Vector3 side = new Vector3(Random.Range(-0.25f, 0.25f), 0f, 0f);

        for (float t = 0f; t < lifetime; t += Time.unscaledDeltaTime)
        {
            if (go == null) yield break;   // removed with its scene (the battle ended under it)
            float k = t / lifetime;
            float rise = 1f - Mathf.Pow(1f - k, 3f); // fast at first, slows down

            Camera cam = ActiveCamera();
            Vector3 right = cam != null ? cam.transform.right : Vector3.right;

            go.transform.position = start + Vector3.up * (RiseHeight * rise) + right * side.x;

            if (cam != null)
                go.transform.rotation = cam.transform.rotation; // always faces the camera

            // Pop in, then settle.
            float pop = k < 0.12f ? Mathf.Lerp(0.6f, 1.25f, k / 0.12f) : Mathf.Lerp(1.25f, 1f, Mathf.Clamp01((k - 0.12f) / 0.2f));
            go.transform.localScale = Vector3.one * pop;

            // Fade out over the last 40%.
            text.alpha = k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f;

            yield return null;
        }

        if (go != null) Destroy(go);
    }

    private static Vector3 TopOf(Transform t)
    {
        bool has = false;
        Bounds b = default;

        foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;

            if (!has) { b = r.bounds; has = true; }
            else b.Encapsulate(r.bounds);
        }

        return has ? new Vector3(b.center.x, b.max.y, b.center.z) : t.position + Vector3.up * 2f;
    }

    // The camera that is on screen (tactical or combat).
    private static Camera ActiveCamera()
    {
        Camera best = null;
        foreach (Camera c in Camera.allCameras)
        {
            if (best == null || c.depth > best.depth) best = c;
        }
        return best != null ? best : Camera.main;
    }
}
