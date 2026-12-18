using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The AUTO SAVE mark in the bottom-right corner: the forge medallion pulses a few times with its embers turning
/// around it and a small "AUTO SAVE" over it, then fades. No sound. Shown by SaveSystem after an autosave (it waits
/// until no black / loading screen covers the game, so a save made during the night shows in the morning).
/// The look is the prefab Resources/UI/AutoSave/AutoSaveIndicator (SRPG/UI/Build Auto Save Indicator; edit it
/// freely - parts found by name anywhere under it: Mark, Glow, Badge, Label).
/// </summary>
public class AutoSaveIndicator : MonoBehaviour
{
    public LocalizedText label = new LocalizedText("AUTO SAVE", "SALVANDO");
    public float fadeIn = 0.3f, fadeOut = 0.5f;
    [Tooltip("How many times the medallion pulses.")]
    public int pulses = 3;
    [Tooltip("Seconds of one pulse.")]
    public float pulseSeconds = 0.8f;
    [Tooltip("How much bigger the medallion gets at the top of a pulse.")]
    public float pulseScale = 0.08f;
    [Tooltip("Degrees per second the embers turn around the medallion.")]
    public float glowSpin = -24f;

    static AutoSaveIndicator _inst;
    CanvasGroup _group;
    RectTransform _badge, _glow;
    Image _glowImg;
    TMP_Text _label;
    Coroutine _run;

    /// <summary>The game was saved by itself: the corner mark pulses.</summary>
    public static void Pulse()
    {
        if (_inst == null)
        {
            var prefab = Resources.Load<AutoSaveIndicator>("UI/AutoSave/AutoSaveIndicator");
            if (prefab == null) return;
            _inst = Instantiate(prefab);
            _inst.name = "AutoSaveIndicator";
            DontDestroyOnLoad(_inst.gameObject);
            _inst.Bind();
        }
        if (_inst._run != null) _inst.StopCoroutine(_inst._run);
        _inst._run = _inst.StartCoroutine(_inst.Run());
    }

    Transform Part(string n)
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }

    void Bind()
    {
        _group = GetComponent<CanvasGroup>();
        _badge = Part("Badge") as RectTransform;
        _glow = Part("Glow") as RectTransform;
        _glowImg = _glow != null ? _glow.GetComponent<Image>() : null;
        _label = Part("Label")?.GetComponent<TMP_Text>();
        if (_group != null) _group.alpha = 0f;
    }

    IEnumerator Run()
    {
        for (float w = 0f; w < 15f && (SceneFader.IsCovering || LoadingScreen.IsShowing); w += Time.unscaledDeltaTime) yield return null;
        if (_label != null) _label.text = label.Current;
        float start = _group != null ? _group.alpha : 0f;
        float total = fadeIn + pulses * pulseSeconds + fadeOut;
        for (float t = 0f; t < total; t += Time.unscaledDeltaTime)
        {
            float a = t < fadeIn ? Mathf.Lerp(start, 1f, t / fadeIn)
                    : t > total - fadeOut ? Mathf.Clamp01((total - t) / fadeOut) : 1f;
            if (_group != null) _group.alpha = a;
            // pulse: a quick swell and a slower settle, like a heartbeat
            float pt = Mathf.Max(0f, t - fadeIn * 0.5f) % pulseSeconds / pulseSeconds;
            float beat = pt < 0.3f ? Mathf.SmoothStep(0f, 1f, pt / 0.3f) : Mathf.SmoothStep(1f, 0f, (pt - 0.3f) / 0.7f);
            if (_badge != null) _badge.localScale = Vector3.one * (1f + pulseScale * beat);
            if (_glow != null)
            {
                _glow.localScale = Vector3.one * (1f + pulseScale * 1.6f * beat);
                _glow.localRotation = Quaternion.Euler(0f, 0f, t * glowSpin);
            }
            if (_glowImg != null) { Color c = _glowImg.color; c.a = Mathf.Lerp(0.35f, 1f, beat); _glowImg.color = c; }
            yield return null;
        }
        if (_group != null) _group.alpha = 0f;
        if (_badge != null) _badge.localScale = Vector3.one;
        _run = null;
    }
}
