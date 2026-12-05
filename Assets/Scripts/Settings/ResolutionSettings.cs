using System.Collections;
using System.Linq;
using UnityEngine;

/// <summary>
/// Settings > Video > Resolution, done safely:
///  - only resolutions the MONITOR really has are listed (none bigger than it: a 4K "virtual" mode on a 3440x1440
///    screen made the game render past the screen and break);
///  - walking through the list only moves the choice; the resolution changes once the player stops on one
///    (a moment later), so the screen is not switched again and again;
///  - after it changes: "Keep this resolution?" - No, or no answer in 10 seconds, puts the old one back.
/// Unity itself remembers the kept resolution for the next time the game opens. A game that was left at a size
/// bigger than the monitor (an older version) comes back to the monitor's own size when it starts.
/// </summary>
public static class ResolutionSettings
{
    const float SettleSeconds = 0.8f, KeepSeconds = 10f;

    static readonly LocalizedText TKeep = new LocalizedText("Keep this resolution?\nGoing back in {0} s.", "Manter esta resolução?\nVoltando em {0} s.");
    static readonly LocalizedText TYes = new LocalizedText("Keep", "Manter");
    static readonly LocalizedText TNo = new LocalizedText("Go back", "Voltar");

    static int _pending = -1;
    static float _changedAt;
    static bool _busy;
    static Runner _runner;

    static int MonitorW => Display.main != null && Display.main.systemWidth > 0 ? Display.main.systemWidth : Screen.currentResolution.width;
    static int MonitorH => Display.main != null && Display.main.systemHeight > 0 ? Display.main.systemHeight : Screen.currentResolution.height;

    /// <summary>The resolutions offered: one per size, none bigger than the monitor, smallest first.</summary>
    public static Resolution[] List()
    {
        int mw = MonitorW, mh = MonitorH;
        var all = Screen.resolutions.GroupBy(r => (r.width, r.height)).Select(g => g.Last())
                                    .Where(r => mw <= 0 || mh <= 0 || (r.width <= mw && r.height <= mh))
                                    .OrderBy(r => r.width * r.height).ToArray();
        if (all.Length > 0) return all;
        return new[] { new Resolution { width = Screen.width, height = Screen.height } };
    }

    public static string[] Names()
    {
        int mw = MonitorW, mh = MonitorH;
        var native = new LocalizedText(" (native)", " (nativa)").Current;
        return List().Select(r => r.width + " x " + r.height + (r.width == mw && r.height == mh ? native : "")).ToArray();
    }

    /// <summary>The one shown as chosen: the one being tried / about to be tried, else the screen's now.</summary>
    public static int Current()
    {
        var list = List();
        if (_pending >= 0 && _pending < list.Length) return _pending;
        int best = 0; long bestDiff = long.MaxValue;
        for (int i = 0; i < list.Length; i++)
        {
            long d = System.Math.Abs((long)list[i].width * list[i].height - (long)Screen.width * Screen.height) + System.Math.Abs(list[i].width - Screen.width) * 4L;
            if (d < bestDiff) { bestDiff = d; best = i; }
        }
        return best;
    }

    /// <summary>The player moved to another resolution: it is tried once he stops on it.</summary>
    public static void Choose(int index)
    {
        if (_busy) return;
        var list = List();
        if (index < 0 || index >= list.Length) return;
        _pending = index;
        _changedAt = Time.unscaledTime;
        Ensure();
    }

    static void Ensure()
    {
        if (_runner != null) return;
        var go = new GameObject("ResolutionSettings");
        Object.DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideInHierarchy;
        _runner = go.AddComponent<Runner>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _pending = -1; _busy = false; _runner = null; }

    // an older version may have left the game bigger than the monitor: back to the monitor's size
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void FixOversize()
    {
        if (Application.isEditor) return;
        int mw = MonitorW, mh = MonitorH;
        if (mw > 0 && mh > 0 && (Screen.width > mw || Screen.height > mh))
            Screen.SetResolution(mw, mh, Screen.fullScreenMode);
    }

    class Runner : MonoBehaviour
    {
        void Update()
        {
            if (_busy || _pending < 0 || Time.unscaledTime - _changedAt < SettleSeconds || ConfirmPopupUI.IsOpen) return;
            var list = List();
            if (_pending >= list.Length) { _pending = -1; return; }
            Resolution to = list[_pending];
            if (to.width == Screen.width && to.height == Screen.height) { _pending = -1; return; }
            StartCoroutine(Try(to));
        }

        IEnumerator Try(Resolution to)
        {
            _busy = true;
            int oldW = Screen.width, oldH = Screen.height;
            FullScreenMode mode = Screen.fullScreenMode;
            Screen.SetResolution(to.width, to.height, mode);
            // the screen takes a moment to change (and Screen.width with it)
            for (int i = 0; i < 3; i++) yield return null;
            yield return new WaitForSecondsRealtime(0.3f);

            bool? answer = null;
            ConfirmPopupUI.Ask(string.Format(TKeep.Current, Mathf.CeilToInt(KeepSeconds)), yes => answer = yes, TYes.Current, TNo.Current);
            for (float t = 0f; answer == null && t < KeepSeconds; t += Time.unscaledDeltaTime)
            {
                ConfirmPopupUI.SetText(string.Format(TKeep.Current, Mathf.Max(1, Mathf.CeilToInt(KeepSeconds - t))));
                yield return null;
            }
            if (answer == null) { ConfirmPopupUI.Dismiss(false); answer = false; }   // no answer: the old one comes back
            if (answer == false) Screen.SetResolution(oldW, oldH, mode);
            for (int i = 0; i < 3; i++) yield return null;
            _pending = -1;
            _busy = false;
        }
    }
}
