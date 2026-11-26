using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The loading screen used for every scene change that takes time: all black, "LOADING" (EN/PT) blinking in the
/// bottom-right corner. It lives in every scene (created on first use from Resources/UI/LoadingScreen, never destroyed)
/// and sits above every other canvas.
///
///   LoadingScreen.Load("Scene")              - black, load, wait until the new scene has settled, fade out
///   yield return LoadingScreen.ShowRoutine() - for code that loads on its own (additive battles, doors...)
///   yield return LoadingScreen.WaitUntilReady() / LoadingScreen.Hide()
///
/// "Settled" = no shader still compiling (Editor) and a run of smooth frames, so the player never sees a frozen
/// frame, a camera-less frame or placeholder shaders.
/// </summary>
public class LoadingScreen : MonoBehaviour
{
    public TMP_FontAsset font;
    public LocalizedText label = new LocalizedText("LOADING", "CARREGANDO");
    public Color textColor = new Color(0.86f, 0.80f, 0.68f, 1f);
    public float fadeSeconds = 0.35f;

    static LoadingScreen _instance;
    CanvasGroup _group;
    TMP_Text _text;
    bool _wanted;

    public static bool IsShowing => _instance != null && _instance._group != null && _instance._group.alpha > 0.01f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _instance = null; BeforeReveal = null; }

    /// <summary>Runs once, behind the black screen, after the next Load's scenes are in and before it fades out.</summary>
    public static System.Func<IEnumerator> BeforeReveal;

    public static LoadingScreen Ensure()
    {
        if (_instance != null) return _instance;
        var prefab = Resources.Load<GameObject>("UI/LoadingScreen");
        var go = prefab != null ? Instantiate(prefab) : new GameObject("LoadingScreen", typeof(LoadingScreen));
        go.name = "LoadingScreen";
        _instance = go.GetComponent<LoadingScreen>();
        DontDestroyOnLoad(go);
        _instance.Build();
        return _instance;
    }

    void Build()
    {
        if (_group != null) return;
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32767;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 1f;
        _group = gameObject.AddComponent<CanvasGroup>();
        _group.blocksRaycasts = false; _group.interactable = false; _group.alpha = 0f;

        var bg = new GameObject("Black").AddComponent<Image>();
        bg.transform.SetParent(transform, false);
        var r = bg.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        bg.color = Color.black; bg.raycastTarget = false;

        var t = new GameObject("Label", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        t.transform.SetParent(transform, false);
        var tr = t.rectTransform; tr.anchorMin = tr.anchorMax = new Vector2(1f, 0f); tr.pivot = new Vector2(1f, 0f);
        tr.anchoredPosition = new Vector2(-70f, 55f); tr.sizeDelta = new Vector2(600f, 60f);
        if (font != null) t.font = font;
        t.fontSize = 34; t.characterSpacing = 18f; t.alignment = TextAlignmentOptions.BottomRight;
        t.color = textColor; t.raycastTarget = false; t.textWrappingMode = TextWrappingModes.NoWrap; TextFit.Auto(t);
        _text = t;

        // a camera that draws only black while the loading screen is up: between the old scene's camera going away
        // and the new one appearing there is always something rendering (no "No cameras rendering")
        var camGo = new GameObject("LoadingCamera");
        camGo.transform.SetParent(transform, false);
        _cam = camGo.AddComponent<Camera>();
        _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = Color.black;
        _cam.cullingMask = 0; _cam.depth = -1000f; _cam.allowHDR = false; _cam.allowMSAA = false;
        _cam.enabled = false;
    }

    Camera _cam;

    void Update()
    {
        if (_text == null) return;
        _text.text = label.Current;
        // slow blink
        float a = 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.2f));
        _text.alpha = a;
        float target = _wanted ? 1f : 0f;
        _group.alpha = Mathf.MoveTowards(_group.alpha, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeSeconds));
        if (_cam != null) _cam.enabled = _wanted || _group.alpha > 0f;
    }

    // ------------------------------------------------------------------ API

    /// <summary>Shows it right away (when the screen is already black, e.g. after a fade).</summary>
    public static void ShowNow() { var l = Ensure(); l._wanted = true; l._group.alpha = 1f; if (l._cam != null) l._cam.enabled = true; }

    /// <summary>Fades it in and waits until it covers the screen.</summary>
    public static IEnumerator ShowRoutine()
    {
        var l = Ensure(); l._wanted = true;
        while (l._group.alpha < 0.999f) yield return null;
    }

    /// <summary>Fades it out (the scene under it should be ready: see WaitUntilReady).</summary>
    public static void Hide() { if (_instance != null) _instance._wanted = false; }

    /// <summary>Takes it away at once (when the next scene draws its own black, e.g. a cutscene fading in).</summary>
    public static void HideNow() { if (_instance != null) { _instance._wanted = false; _instance._group.alpha = 0f; if (_instance._cam != null) _instance._cam.enabled = false; } }

    /// <summary>Waits until the loaded scene has settled: shaders compiled and smooth frames.</summary>
    public static IEnumerator WaitUntilReady(float maxSeconds = 20f)
    {
        float waited = 0f; int smooth = 0;
        while (waited < maxSeconds)
        {
            bool compiling = false;
#if UNITY_EDITOR
            compiling = UnityEditor.ShaderUtil.anythingCompiling;
#endif
            bool cam = false;
            foreach (var c in Camera.allCameras) if (_instance == null || c != _instance._cam) { cam = true; break; }
            smooth = (!compiling && cam && Time.unscaledDeltaTime < 0.1f) ? smooth + 1 : 0;
            if (smooth >= 12) yield break;
            waited += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    /// <summary>The usual scene change: black + LOADING, load, wait until ready, fade out.</summary>
    public static void Load(string sceneName, LoadSceneMode mode = LoadSceneMode.Single)
    {
        var l = Ensure();
        l.StartCoroutine(l.LoadRoutine(sceneName, mode));
    }

    IEnumerator LoadRoutine(string sceneName, LoadSceneMode mode)
    {
        yield return ShowRoutine();
        var op = SceneManager.LoadSceneAsync(sceneName, mode);
        while (op != null && !op.isDone) yield return null;
        yield return CompanionScenes.LoadCompanionsOfLoadedScenes();   // e.g. Kirkestrand_Industrial with Kirkestrand
        if (BeforeReveal != null) { var b = BeforeReveal; BeforeReveal = null; yield return b(); }   // e.g. a loaded game puts the player in place
        yield return WaitUntilReady();
        Hide();
    }
}
