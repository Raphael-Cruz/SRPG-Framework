using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Full-width banner ("PLAYER PHASE", "ENEMY PHASE"...) that slides in, holds
// and fades out. Put it on a UI object with a CanvasGroup; assign the
// background Image and the TMP text in the inspector.
[RequireComponent(typeof(CanvasGroup))]
public class PhaseBannerUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Image background;
    [SerializeField] private TMP_Text label;

    [Tooltip("Object that slides. Leave empty to slide this object itself.")]
    [SerializeField] private RectTransform slideTarget;

    [Header("Animation")]
    [SerializeField] private float fadeInTime = 0.25f;
    [SerializeField] private float fadeOutTime = 0.35f;

    [Tooltip("How far (in pixels) the banner travels while sliding in from the left.")]
    [SerializeField] private float slideDistance = 300f;

    [Tooltip("Letter spacing animates from this value down to 0 while entering.")]
    [SerializeField] private float startCharacterSpacing = 30f;

    [Header("Defaults")]
    [Range(0f, 1f)]
    [SerializeField] private float backgroundAlpha = 0.85f;

    private CanvasGroup group;
    private Vector2 restPosition;
    private bool initialized;

    private void Awake()
    {
        Initialize();
        group.alpha = 0f;
        gameObject.SetActive(false);
    }

    private void Initialize()
    {
        if (initialized) return;

        group = GetComponent<CanvasGroup>();
        if (slideTarget == null) slideTarget = transform as RectTransform;
        restPosition = slideTarget.anchoredPosition;

        group.blocksRaycasts = false;
        group.interactable = false;
        initialized = true;
    }

    // Plays the banner and finishes when it has faded out.
    public IEnumerator ShowBannerRoutine(string text, Color bannerColor, float duration = 1.5f)
    {
        Initialize();
        gameObject.SetActive(true);

        if (label != null)
        {
            label.text = text;
            label.characterSpacing = startCharacterSpacing;
        }

        if (background != null)
        {
            Color c = bannerColor;
            c.a = backgroundAlpha;
            background.color = c;
        }

        // Enter: fade in + slide from the left + letters closing in.
        for (float t = 0f; t < fadeInTime; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / fadeInTime);
            group.alpha = k;
            slideTarget.anchoredPosition = restPosition + Vector2.left * slideDistance * (1f - k);
            if (label != null) label.characterSpacing = Mathf.Lerp(startCharacterSpacing, 0f, k);
            yield return null;
        }
        group.alpha = 1f;
        slideTarget.anchoredPosition = restPosition;
        if (label != null) label.characterSpacing = 0f;

        // Hold
        yield return new WaitForSecondsRealtime(Mathf.Max(0f, duration));

        // Exit: fade out
        for (float t = 0f; t < fadeOutTime; t += Time.unscaledDeltaTime)
        {
            group.alpha = 1f - Mathf.SmoothStep(0f, 1f, t / fadeOutTime);
            yield return null;
        }

        group.alpha = 0f;
        gameObject.SetActive(false);
    }

    // Callback flavour for code that doesn't want to run a coroutine.
    public void ShowBanner(string text, Color bannerColor, float duration = 1.5f, Action onComplete = null)
    {
        gameObject.SetActive(true);
        StartCoroutine(RunWithCallback(text, bannerColor, duration, onComplete));
    }

    private IEnumerator RunWithCallback(string text, Color color, float duration, Action onComplete)
    {
        yield return ShowBannerRoutine(text, color, duration);
        onComplete?.Invoke();
    }
}
