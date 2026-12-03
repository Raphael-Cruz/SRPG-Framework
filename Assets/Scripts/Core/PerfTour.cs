using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Performance tour, for measuring the BUILD: start the game with "-perftour" (e.g. SRPG.exe -perftour) and it loads
/// each heavy scene in turn, waits for it to settle, measures the frame times for a few seconds and writes
/// perftour.txt in the save folder (Application.persistentDataPath), then quits. Without the argument it does nothing.
/// The camera of each scene is used as it starts (the view a player gets on arrival).
/// </summary>
public class PerfTour : MonoBehaviour
{
    static readonly string[] Scenes =
    {
        "Kirkestrand", "Kirkestrand_Industrial", "WarRoom", "MayorOffice", "ChapelScene", "IntroMontainScene",
        "BattleMap1", "BattleMap2", "BattleMap2 - Blacksmith Side Quest",
    };
    const float Settle = 6f, Measure = 8f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!System.Environment.GetCommandLineArgs().Any(a => a.ToLowerInvariant() == "-perftour")) return;
        var go = new GameObject("PerfTour");
        DontDestroyOnLoad(go);
        go.AddComponent<PerfTour>();
    }

    IEnumerator Start()
    {
        var args = System.Environment.GetCommandLineArgs();
        int qi = System.Array.FindIndex(args, a => a.ToLowerInvariant() == "-perfquality");
        if (qi >= 0 && qi + 1 < args.Length && int.TryParse(args[qi + 1], out int q)) GameSettings.Quality = q;   // 0 Low, 1 Medium, 2 High
        bool twice = args.Any(a => a.ToLowerInvariant() == "-perftwice");
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;            // measure what the machine can do, not the monitor's rate
        var sb = new StringBuilder();
        sb.AppendLine("PERF TOUR  " + System.DateTime.Now + "   " + SystemInfo.graphicsDeviceName + "   " + SystemInfo.processorType + "   " + Screen.width + "x" + Screen.height + "   quality " + QualitySettings.names[QualitySettings.GetQualityLevel()]);
        sb.AppendLine("scene".PadRight(38) + "avg fps   1% low   avg ms   p95 ms   max ms   memory");
        string path = Application.persistentDataPath + "/perftour" + (qi >= 0 ? "_q" + GameSettings.Quality : "") + ".txt";
        var order = twice ? Scenes.SelectMany(x => new[] { x, x }).ToArray() : Scenes;
        foreach (string scene in order)
        {
            if (!Application.CanStreamedLevelBeLoaded(scene)) { sb.AppendLine(scene.PadRight(38) + "(not in the build)"); continue; }
            float t0 = Time.realtimeSinceStartup;
            AsyncOperation op = SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
            while (!op.isDone) yield return null;
            float load = Time.realtimeSinceStartup - t0;
            for (float t = 0f; t < Settle; t += Time.unscaledDeltaTime) yield return null;
            var ms = new List<float>();
            var spikes = new List<string>();
            float since = Settle;
            for (float t = 0f; t < Measure; t += Time.unscaledDeltaTime)
            {
                yield return null;
                float f = Time.unscaledDeltaTime * 1000f; ms.Add(f);
                if (f > 50f) spikes.Add(f.ToString("F0") + "ms@" + (since + t).ToString("F1") + "s");
            }
            ms.Sort();
            float avg = ms.Average(), p95 = ms[(int)(ms.Count * 0.95f)], max = ms[ms.Count - 1];
            float low1 = 1000f / ms.Skip((int)(ms.Count * 0.99f)).DefaultIfEmpty(max).Average();
            long mem = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024);
            sb.AppendLine(scene.PadRight(38) + (1000f / avg).ToString("F0").PadLeft(7) + low1.ToString("F0").PadLeft(9) +
                          avg.ToString("F1").PadLeft(9) + p95.ToString("F1").PadLeft(9) + max.ToString("F0").PadLeft(9) +
                          (mem + " MB").PadLeft(9) + "   (load " + load.ToString("F1") + "s)" + (spikes.Count > 0 ? "  spikes: " + string.Join(", ", spikes.Take(6)) : ""));
            System.IO.File.WriteAllText(path, sb.ToString());
        }
        sb.AppendLine("DONE");
        System.IO.File.WriteAllText(path, sb.ToString());
        Debug.Log("[PerfTour] " + path);
        Application.Quit();
    }
}
