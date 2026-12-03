using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Tools > SRPG > Build > Windows (Diagnostic): builds the game for Windows 64 into D:/Unity/SRPG/Builds/Diagnostic
/// (outside the project) with the scenes of the Build Profile, and writes build_report.txt next to it: result, errors,
/// warnings, total size, size by kind of asset, and the heaviest assets that went in.
/// </summary>
public static class GameBuildTools
{
    public const string Root = "D:/Unity/SRPG/Builds";

    [MenuItem("Tools/SRPG/Build/Windows (Diagnostic)")]
    public static void BuildDiagnostic() => Build("Diagnostic", BuildOptions.DetailedBuildReport);
    [MenuItem("Tools/SRPG/Build/Windows (Release)")]
    public static void BuildRelease() => Build("Release", BuildOptions.DetailedBuildReport | BuildOptions.CompressWithLz4HC);
    public static void BuildLaterCompressed(string folder) => EditorApplication.delayCall += () => Build(folder, BuildOptions.DetailedBuildReport | BuildOptions.CompressWithLz4HC);

    /// <summary>Starts the build on the editor's next update (a script can call it and return at once).</summary>
    public static void BuildLater(string folder) => EditorApplication.delayCall += () => Build(folder, BuildOptions.DetailedBuildReport);

    public static BuildReport Build(string folder, BuildOptions options)
    {
        string dir = Root + "/" + folder;
        Directory.CreateDirectory(dir);
        string reportPath = dir + "/build_report.txt";
        File.WriteAllText(reportPath, "BUILDING... started " + System.DateTime.Now + "\n");
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        var bpo = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = dir + "/" + PlayerSettings.productName + ".exe",
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            options = options,
        };
        BuildReport report = null;
        try { report = BuildPipeline.BuildPlayer(bpo); }
        catch (System.Exception e) { File.WriteAllText(reportPath, "BUILD THREW: " + e); return null; }
        File.WriteAllText(reportPath, Describe(report, scenes));
        Debug.Log("[Build] " + report.summary.result + " - report: " + reportPath);
        return report;
    }

    static string MB(ulong b) => (b / 1048576.0).ToString("F1") + " MB";

    static string Describe(BuildReport r, string[] scenes)
    {
        var sb = new StringBuilder();
        var s = r.summary;
        sb.AppendLine("RESULT: " + s.result + "   errors " + s.totalErrors + "   warnings " + s.totalWarnings);
        sb.AppendLine("time: " + s.totalTime + "   output: " + s.outputPath);
        sb.AppendLine("total size: " + MB(s.totalSize));
        sb.AppendLine("scenes: " + string.Join(", ", scenes.Select(Path.GetFileNameWithoutExtension)));
        sb.AppendLine();

        sb.AppendLine("== ERRORS / WARNINGS (first 80)");
        int n = 0;
        foreach (var step in r.steps)
            foreach (var m in step.messages)
            {
                if (m.type != LogType.Error && m.type != LogType.Exception && m.type != LogType.Warning) continue;
                if (n++ >= 80) break;
                sb.AppendLine("[" + m.type + "] " + m.content.Split('\n')[0]);
            }
        sb.AppendLine();

        var assets = r.packedAssets.SelectMany(p => p.contents).ToList();
        if (assets.Count > 0)
        {
            sb.AppendLine("== SIZE BY KIND");
            foreach (var g in assets.GroupBy(a => a.type != null ? a.type.Name : "?").OrderByDescending(g => g.Sum(a => (long)a.packedSize)).Take(15))
                sb.AppendLine("  " + MB((ulong)g.Sum(a => (long)a.packedSize)).PadLeft(10) + "  " + g.Key + " (" + g.Count() + ")");
            sb.AppendLine();
            sb.AppendLine("== SIZE BY FOLDER (top 25)");
            foreach (var g in assets.Where(a => !string.IsNullOrEmpty(a.sourceAssetPath)).GroupBy(a => TopFolder(a.sourceAssetPath)).OrderByDescending(g => g.Sum(a => (long)a.packedSize)).Take(25))
                sb.AppendLine("  " + MB((ulong)g.Sum(a => (long)a.packedSize)).PadLeft(10) + "  " + g.Key);
            sb.AppendLine();
            sb.AppendLine("== HEAVIEST ASSETS (top 60)");
            foreach (var g in assets.Where(a => !string.IsNullOrEmpty(a.sourceAssetPath)).GroupBy(a => a.sourceAssetPath).OrderByDescending(g => g.Sum(a => (long)a.packedSize)).Take(60))
                sb.AppendLine("  " + MB((ulong)g.Sum(a => (long)a.packedSize)).PadLeft(10) + "  " + g.Key);
        }
        return sb.ToString();
    }

    static string TopFolder(string path)
    {
        var parts = path.Split('/');
        return parts.Length >= 3 ? parts[0] + "/" + parts[1] + "/" + parts[2] : path;
    }
}
