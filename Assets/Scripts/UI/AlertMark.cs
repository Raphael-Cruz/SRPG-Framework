using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// A red "!" that pops over a unit's head (e.g. when it is about to strike with an attack of opportunity).
/// Drawn over the scenery like the damage numbers, always facing the camera, then it fades away.
///   StartCoroutine(AlertMark.Routine(unit.transform, 1.2f));
/// </summary>
public static class AlertMark
{
    public static readonly Color Red = new Color(0.95f, 0.16f, 0.12f);
    const float Size = 10f;             // world TextMeshPro: 10 = about 1 unit tall (before the distance scale)
    const float HeightAbove = 0.45f;
    const float ScreenScale = 0.09f;   // size grows with the camera distance: same size on screen

    public static IEnumerator Routine(Transform target, float lifetime = 1.2f)
    {
        if (target == null) yield break;

        var go = new GameObject("AlertMark");
        var text = go.AddComponent<TextMeshPro>();
        text.text = "!";
        text.alignment = TextAlignmentOptions.Center;
        text.fontStyle = FontStyles.Bold;
        text.fontSize = Size;
        text.color = Red;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        text.rectTransform.sizeDelta = new Vector2(2f, 2f);

        // over the scenery, never hidden inside a body (same shader as the damage numbers)
        Shader overlay = Shader.Find("TextMeshPro/Distance Field Overlay");
        if (overlay != null) text.fontMaterial = new Material(text.fontSharedMaterial) { shader = overlay };
        text.outlineWidth = 0.28f;
        text.outlineColor = new Color32(25, 6, 6, 255);

        for (float t = 0f; t < lifetime && target != null; t += Time.deltaTime)
        {
            float k = t / lifetime;
            go.transform.position = TopOf(target) + Vector3.up * (HeightAbove + Mathf.Sin(t * 9f) * 0.05f);

            Camera cam = Camera.main;
            float dist = 10f;
            if (cam != null)
            {
                go.transform.rotation = cam.transform.rotation;
                dist = Vector3.Distance(cam.transform.position, go.transform.position);
            }

            // pops in big, settles, fades out over the last 30%
            float pop = t < 0.12f ? Mathf.Lerp(0.3f, 1.35f, t / 0.12f) : Mathf.Lerp(1.35f, 1f, Mathf.Clamp01((t - 0.12f) / 0.15f));
            go.transform.localScale = Vector3.one * pop * Mathf.Max(0.5f, dist * ScreenScale);
            text.alpha = k < 0.7f ? 1f : 1f - (k - 0.7f) / 0.3f;
            yield return null;
        }

        Object.Destroy(go);
    }

    static Vector3 TopOf(Transform t)
    {
        bool has = false; Bounds b = default;
        foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            if (r.GetComponent<TMP_Text>() != null) continue;
            if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
        }
        return has ? new Vector3(b.center.x, b.max.y, b.center.z) : t.position + Vector3.up * 2f;
    }
}
