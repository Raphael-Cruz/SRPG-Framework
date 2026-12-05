using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// A short scene someone witnessed, played in the city itself (e.g. "Strange Visitors": hooded people led into the
/// chapel at night while the errand boy watches). Behind a black screen: a card ('THAT NIGHT'), the city turns to night
/// (the sun dims, a dark blue grade), the walkers appear and walk their paths, the watcher stands at his spot; the
/// camera looks from Camera Point. Then black again and everything is as it was.
/// Walkers: models with an Animator (a walking state) under this object, switched off until the scene; each walks
/// its path of points (children of 'Path') and disappears at the end (into a door).
/// </summary>
public class RumorCutscene : MonoBehaviour
{
    [System.Serializable]
    public class Walker
    {
        public GameObject body;
        public Transform path;                 // its children, in order, are the points
        [Tooltip("Seconds after the scene starts.")]
        public float delay = 0f;
        public float speed = 1.1f;
        [Tooltip("Disappears at the last point (enters a door).")]
        public bool vanishAtEnd = true;
        [Tooltip("Stops this far (metres) before the last point - the ones who arrived first stand in front, the next " +
                 "ones queue behind them. 0 = walks to the point.")]
        public float stopBefore = 0f;
    }

    [Tooltip("Someone who turns to face the walkers as they come (e.g. the priest at the church door). Turned back afterwards.")]
    public Transform turnToWalkers;

    public Transform cameraPoint;
    [Range(15f, 80f)] public float fieldOfView = 40f;
    [Tooltip("How far the camera drifts forward during the scene (metres).")]
    public float cameraDrift = 0.8f;
    public LocalizedText card = new LocalizedText("THAT NIGHT", "NAQUELA NOITE");
    public List<Walker> walkers = new List<Walker>();
    [Tooltip("Objects shown only during the scene (the watcher, the one at the door...).")]
    public List<GameObject> showDuring = new List<GameObject>();
    [Tooltip("Objects of the city hidden during the scene (people who would not be there at night).")]
    public List<GameObject> hideDuring = new List<GameObject>();
    [Tooltip("Seconds the scene lasts after the last walker vanished.")]
    public float holdAtEnd = 1.5f;
    [Tooltip("ON: the screen goes black while the walkers are still walking, just before the first one stops " +
             "(nobody is seen standing still in front of the door).")]
    public bool fadeBeforeStop = true;
    [Tooltip("Seconds of walking left for the first walker when the fade to black begins.")]
    public float fadeLeadSeconds = 1.2f;
    [Tooltip("Optional music while it plays; the city's music comes back afterwards from the moment it was left.")]
    public AudioClip music;
    [Range(0f, 1f)] public float musicVolume = 0.5f;
    [Tooltip("Second of the music the scene starts at.")]
    public float musicStart = 0f;

    public IEnumerator Play()
    {
        object token = new object();
        UIFocus.Push(token);
        yield return SceneFader.Fade(1f, 0.8f, Color.black);
        yield return DayCardUI.Show(card.Current, 1.4f);

        // night
        var lights = new List<(Light l, float i, Color c)>();
        foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional) { lights.Add((l, l.intensity, l.color)); l.intensity *= 0.22f; l.color = new Color(0.55f, 0.65f, 0.95f); }
        Color amb = RenderSettings.ambientLight, ambSky = RenderSettings.ambientSkyColor, ambEq = RenderSettings.ambientEquatorColor, ambGr = RenderSettings.ambientGroundColor;
        float refl = RenderSettings.reflectionIntensity;
        RenderSettings.ambientLight = amb * 0.4f; RenderSettings.ambientSkyColor = ambSky * 0.4f;
        RenderSettings.ambientEquatorColor = ambEq * 0.4f; RenderSettings.ambientGroundColor = ambGr * 0.4f;
        RenderSettings.reflectionIntensity = refl * 0.3f;
        var volGo = new GameObject("Night Grade");
        var vol = volGo.AddComponent<Volume>(); vol.isGlobal = true; vol.priority = 200f;
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        var ca = profile.Add<ColorAdjustments>(true);
        ca.postExposure.Override(-0.6f); ca.saturation.Override(-35f); ca.colorFilter.Override(new Color(0.62f, 0.72f, 1f)); ca.contrast.Override(12f);
        var vg = profile.Add<Vignette>(true); vg.intensity.Override(0.42f); vg.smoothness.Override(0.5f);
        vol.sharedProfile = profile;

        var wasOn = new List<GameObject>();
        foreach (GameObject g in hideDuring) if (g != null && g.activeSelf) { wasOn.Add(g); g.SetActive(false); }
        foreach (GameObject g in showDuring) if (g != null) g.SetActive(true);

        // the camera
        Camera main = Camera.main;
        var camGo = new GameObject("Rumor Camera");
        Camera cam = camGo.AddComponent<Camera>();
        if (main != null)
        {
            cam.CopyFrom(main);
            var from = main.GetUniversalAdditionalCameraData(); var to = cam.GetUniversalAdditionalCameraData();
            if (from != null && to != null) { to.renderPostProcessing = true; to.antialiasing = from.antialiasing; }
            main.enabled = false;
        }
        cam.targetTexture = null; cam.fieldOfView = fieldOfView; cam.depth = 60f; cam.nearClipPlane = 0.05f;
        Vector3 c0 = cameraPoint != null ? cameraPoint.position : transform.position;
        Quaternion cr = cameraPoint != null ? cameraPoint.rotation : transform.rotation;
        camGo.transform.SetPositionAndRotation(c0, cr);

        // the walkers start
        var running = new List<Coroutine>();
        int left = 0;
        _stopped = 0;
        _aboutToStop = false;
        Quaternion turnerRot = turnToWalkers != null ? turnToWalkers.rotation : Quaternion.identity;
        foreach (Walker w in walkers)
        {
            if (w == null || w.body == null || w.path == null || w.path.childCount == 0) continue;
            left++;
            running.Add(StartCoroutine(Walk(w, () => left--)));
        }
        MusicManager mm = MusicManager.Get();
        AudioClip cityClip = null; float cityTime = 0f, cityLevel = 1f;
        if (music != null && mm != null)
        {
            cityClip = mm.CurrentClip; cityTime = mm.CurrentTime; cityLevel = mm.CurrentLevel;
            mm.Play(music, musicVolume, 1f, musicStart, true);
        }

        yield return new WaitForSecondsRealtime(0.3f);
        yield return SceneFader.Fade(0f, 1.0f, Color.clear);
        float t = 0f;
        while (left > 0 && t < 40f && !_aboutToStop)
        {
            t += Time.deltaTime;
            camGo.transform.position = c0 + camGo.transform.forward * Mathf.Min(cameraDrift, t * 0.06f);
            TurnTowardWalkers();
            yield return null;
        }
        for (float h = 0f; h < holdAtEnd && !_aboutToStop; h += Time.deltaTime) { camGo.transform.position += camGo.transform.forward * 0.06f * Time.deltaTime; TurnTowardWalkers(); yield return null; }

        yield return SceneFader.Fade(1f, 0.9f, Color.black);
        if (music != null && mm != null)
        {
            if (cityClip != null) mm.Play(cityClip, cityLevel, 1f, cityTime, true);   // the city's track, from where it was
            else mm.Stop(0.5f);
        }

        // day again
        Destroy(camGo);
        if (main != null) main.enabled = true;
        Destroy(volGo); Destroy(profile);
        foreach (var (l, i, c) in lights) if (l != null) { l.intensity = i; l.color = c; }
        RenderSettings.ambientLight = amb; RenderSettings.ambientSkyColor = ambSky; RenderSettings.ambientEquatorColor = ambEq; RenderSettings.ambientGroundColor = ambGr;
        RenderSettings.reflectionIntensity = refl;
        foreach (Walker w in walkers) if (w != null && w.body != null) w.body.SetActive(false);
        foreach (GameObject g in showDuring) if (g != null) g.SetActive(false);
        if (turnToWalkers != null) turnToWalkers.rotation = turnerRot;
        foreach (GameObject g in wasOn) if (g != null) g.SetActive(true);
        yield return new WaitForSecondsRealtime(0.4f);
        yield return SceneFader.Fade(0f, 0.9f, Color.clear);
        UIFocus.Pop(token);
    }

    IEnumerator Walk(Walker w, System.Action done)
    {
        Transform b = w.body.transform;
        b.position = w.path.GetChild(0).position;
        w.body.SetActive(false);
        if (w.delay > 0f) yield return new WaitForSeconds(w.delay);
        w.body.SetActive(true);
        // the feet on the ground: the model's lowest point is measured once it is animated, and the whole walk is
        // lifted / lowered by that much (the model's pivot is not always at its soles)
        yield return null; yield return null;
        float lift = 0f;
        Animator an = w.body.GetComponentInChildren<Animator>();
        float low = float.MaxValue;
        if (an != null && an.isHuman)
        {
            foreach (var (bone, sole) in new[] { (HumanBodyBones.LeftToes, 0.03f), (HumanBodyBones.RightToes, 0.03f), (HumanBodyBones.LeftFoot, 0.09f), (HumanBodyBones.RightFoot, 0.09f) })
            {
                Transform t = an.GetBoneTransform(bone);
                if (t != null) low = Mathf.Min(low, t.position.y - sole);
            }
        }
        if (low == float.MaxValue)
            foreach (var s in w.body.GetComponentsInChildren<SkinnedMeshRenderer>()) low = Mathf.Min(low, s.bounds.min.y);
        if (low != float.MaxValue)
        {
            lift = w.path.GetChild(0).position.y - low;
            b.position += Vector3.up * lift;
        }
        Vector3 end = w.path.GetChild(w.path.childCount - 1).position;
        bool stopped = false;
        for (int i = 1; i < w.path.childCount && !stopped; i++)
        {
            Vector3 target = w.path.GetChild(i).position + Vector3.up * lift;
            while (true)
            {
                Vector3 d = target - b.position; d.y = 0f;
                if (d.magnitude < 0.05f) break;
                if (w.stopBefore > 0f)
                {
                    // stop short of the end: the first one arrived stands closest, the next ones a step behind
                    Vector3 toEnd = end - b.position; toEnd.y = 0f;
                    float stopAt = w.stopBefore + _stopped * 0.9f;
                    if (fadeBeforeStop && toEnd.magnitude <= stopAt + w.speed * fadeLeadSeconds) _aboutToStop = true;
                    if (toEnd.magnitude <= stopAt) { stopped = true; break; }
                }
                Quaternion face = Quaternion.LookRotation(d.normalized);
                b.rotation = Quaternion.RotateTowards(b.rotation, face, 240f * Time.deltaTime);
                Vector3 step = d.normalized * Mathf.Min(d.magnitude, w.speed * Time.deltaTime);
                Vector3 p = b.position + step;
                p.y = Mathf.Lerp(b.position.y, target.y, Mathf.Clamp01(step.magnitude / Mathf.Max(0.01f, d.magnitude)));
                b.position = p;
                yield return null;
            }
        }
        if (stopped)
        {
            _stopped++;
            StandStill(w.body);
            // they face the end point (the door, the one waiting there)
            Vector3 look = end - b.position; look.y = 0f;
            for (float k = 0f; k < 0.6f && look.sqrMagnitude > 0.01f; k += Time.deltaTime)
            {
                b.rotation = Quaternion.RotateTowards(b.rotation, Quaternion.LookRotation(look.normalized), 240f * Time.deltaTime);
                yield return null;
            }
        }
        else if (w.vanishAtEnd) w.body.SetActive(false);
        done?.Invoke();
    }

    int _stopped;
    bool _aboutToStop;

    // a walker who stopped stops walking: its idle if it has one, else the animation holds still
    static void StandStill(GameObject body)
    {
        foreach (Animator a in body.GetComponentsInChildren<Animator>())
        {
            bool idled = false;
            foreach (string st in new[] { "Idle", "Calm Idle", "Standing Idle", "idle" })
            {
                int h = Animator.StringToHash(st);
                if (a.HasState(0, h)) { a.CrossFadeInFixedTime(h, 0.3f, 0); idled = true; break; }
            }
            if (!idled) a.speed = 0f;
        }
    }

    // the one at the door looks at the nearest walker on its way
    void TurnTowardWalkers()
    {
        if (turnToWalkers == null) return;
        Transform best = null; float bestD = float.MaxValue;
        foreach (Walker w in walkers)
        {
            if (w == null || w.body == null || !w.body.activeInHierarchy) continue;
            float d = (w.body.transform.position - turnToWalkers.position).sqrMagnitude;
            if (d < bestD) { bestD = d; best = w.body.transform; }
        }
        if (best == null || bestD > 30f * 30f) return;
        Vector3 dir = best.position - turnToWalkers.position; dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) return;
        turnToWalkers.rotation = Quaternion.RotateTowards(turnToWalkers.rotation, Quaternion.LookRotation(dir.normalized), 90f * Time.deltaTime);
    }
}
