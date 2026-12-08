using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Trailer tool (not used by the game): a cinematic camera that moves from one view to another over a few seconds
/// (smooth start and stop), drawn over the game's own camera. Used by the trailer recording scripts together with the
/// Unity Recorder (Time.captureFramerate fixed: the moves use game time, so they stay smooth however heavy the scene).
/// HideUI switches the screen-space canvases off while the shot is filmed (back on with Stop).
/// </summary>
public class TrailerCamera : MonoBehaviour
{
    public static TrailerCamera Instance { get; private set; }

    Camera _cam;
    readonly List<Canvas> _hidden = new List<Canvas>();

    public Camera Cam => _cam;

    public static TrailerCamera Ensure()
    {
        if (Instance != null) return Instance;
        var go = new GameObject("TrailerCamera");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<TrailerCamera>();
        Instance._cam = go.AddComponent<Camera>();
        Camera main = Camera.main;
        if (main != null && main != Instance._cam) Instance._cam.CopyFrom(main);
        Instance._cam.depth = 100f;
        Instance._cam.nearClipPlane = 0.1f;
        Instance._cam.farClipPlane = 1500f;
        var data = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
        data.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        go.SetActive(false);
        return Instance;
    }

    /// <summary>Moves from (fromPos looking at fromLook) to (toPos looking at toLook) in 'seconds'. Ease 0 = linear, 1 = smooth.</summary>
    public IEnumerator Move(Vector3 fromPos, Vector3 fromLook, Vector3 toPos, Vector3 toLook, float seconds, float fovFrom = 50f, float fovTo = 50f, float ease = 1f)
    {
        gameObject.SetActive(true);
        for (float t = 0f; t <= seconds; t += Time.deltaTime)
        {
            float k = Mathf.Clamp01(t / Mathf.Max(0.01f, seconds));
            k = Mathf.Lerp(k, k * k * (3f - 2f * k), ease);
            Pose(Vector3.Lerp(fromPos, toPos, k), Vector3.Lerp(fromLook, toLook, k), Mathf.Lerp(fovFrom, fovTo, k));
            yield return null;
        }
        Pose(toPos, toLook, fovTo);
    }

    /// <summary>Orbits round a point (start angle -> end angle, degrees) at a radius and height.</summary>
    public IEnumerator Orbit(Vector3 centre, float radius, float height, float fromDeg, float toDeg, float seconds, float fov = 50f, float lookHeight = 1.4f)
    {
        gameObject.SetActive(true);
        for (float t = 0f; t <= seconds; t += Time.deltaTime)
        {
            float k = Mathf.Clamp01(t / Mathf.Max(0.01f, seconds));
            float a = Mathf.Lerp(fromDeg, toDeg, k * k * (3f - 2f * k)) * Mathf.Deg2Rad;
            Pose(centre + new Vector3(Mathf.Sin(a) * radius, height, Mathf.Cos(a) * radius), centre + Vector3.up * lookHeight, fov);
            yield return null;
        }
    }

    /// <summary>Follows a target from behind/side (offset in the target's space), looking a bit ahead of it.</summary>
    public IEnumerator Follow(Transform target, Vector3 offset, float seconds, float fov = 50f, float lookHeight = 1.4f, float lag = 4f)
    {
        gameObject.SetActive(true);
        Vector3 pos = target.TransformPoint(offset);
        for (float t = 0f; t <= seconds; t += Time.deltaTime)
        {
            Vector3 want = target.position + target.rotation * offset;
            pos = Vector3.Lerp(pos, want, 1f - Mathf.Exp(-lag * Time.deltaTime));
            Pose(pos, target.position + Vector3.up * lookHeight + target.forward * 1.5f, fov);
            yield return null;
        }
    }

    public void Pose(Vector3 pos, Vector3 look, float fov)
    {
        gameObject.SetActive(true);
        transform.position = pos;
        Vector3 d = look - pos;
        if (d.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(d);
        _cam.fieldOfView = fov;
    }

    public void HideUI()
    {
        foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            if (c.isRootCanvas && c.enabled && c.renderMode != RenderMode.WorldSpace) { c.enabled = false; _hidden.Add(c); }
    }

    public void ShowUI()
    {
        foreach (Canvas c in _hidden) if (c != null) c.enabled = true;
        _hidden.Clear();
    }

    /// <summary>Back to the game's own camera and UI.</summary>
    public void Stop()
    {
        ShowUI();
        gameObject.SetActive(false);
    }
}
