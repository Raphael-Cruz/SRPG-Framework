using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > SRPG > Build > Optimize Size: makes the build lighter without touching the source files - only import
/// settings of what the build really uses (the scenes of the Build Profile + the Resources folders):
///   - scenery textures (asset packs, Meshy imports, terrain textures): at most 1024 on Windows (a "Standalone"
///     override - remove it to go back);
///   - textures that were stored uncompressed (portraits, UI art): high-quality compression (BC7), same size;
///   - scenery models: mesh compression Medium;
///   - music (Assets/OST): streamed from disk, Vorbis.
/// Characters, portraits, UI and our own art keep their size. Every change is listed in
/// D:/Unity/SRPG/Builds/optimize_log.txt (and a dry run lists them without changing anything).
/// </summary>
public static class BuildSizeOptimizer
{
    static readonly string[] Scenery =
    {
        "Assets/LeartesStudios/", "Assets/MeshyImports/", "Assets/Stylarts/", "Assets/Flooded_Grounds/",
        "Assets/new scenes/", "Assets/TerrainTextures/", "Assets/Cutscenes/ForestIntro/CityVista/", "Assets/RitualCinematic/",
    };
    const int SceneryMaxSize = 1024;
    const string LogPath = "D:/Unity/SRPG/Builds/optimize_log.txt";

    [MenuItem("Tools/SRPG/Build/Optimize Size (dry run)")] public static void DryRun() => Run(false);
    [MenuItem("Tools/SRPG/Build/Optimize Size")] public static void Apply() => Run(true);

    /// <summary>Runs on the editor's next update (a script can call it and return at once).</summary>
    public static void ApplyLater() => EditorApplication.delayCall += () => Run(true);

    static bool IsScenery(string p) => Scenery.Any(s => p.StartsWith(s));

    public static HashSet<string> BuildDependencies()
    {
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        var deps = new HashSet<string>(AssetDatabase.GetDependencies(scenes, true));
        foreach (string res in AssetDatabase.FindAssets("", new[] { "Assets/Resources" }).Select(AssetDatabase.GUIDToAssetPath))
            foreach (string d in AssetDatabase.GetDependencies(res, true)) deps.Add(d);
        return deps;
    }

    static void Run(bool apply)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
        File.WriteAllText(LogPath, "RUNNING... " + System.DateTime.Now + "\n");
        var log = new StringBuilder();
        int texSmaller = 0, texCompressed = 0, meshes = 0, music = 0;
        var deps = BuildDependencies();
        var changed = new List<AssetImporter>();
        try
        {
            if (apply) AssetDatabase.StartAssetEditing();
            foreach (string p in deps.Where(x => x.StartsWith("Assets/")).OrderBy(x => x))
            {
                var ai = AssetImporter.GetAtPath(p);
                if (!apply)
                {
                    // a dry run only lists (it never changes an importer)
                    if (ai is TextureImporter t0)
                    {
                        var p0 = t0.GetPlatformTextureSettings("Standalone");
                        int c0 = p0.overridden ? p0.maxTextureSize : t0.maxTextureSize;
                        bool s0 = t0.textureType == TextureImporterType.Sprite || t0.textureType == TextureImporterType.GUI;
                        if (IsScenery(p) && !s0 && c0 > SceneryMaxSize) { texSmaller++; log.AppendLine("[1024] " + p + " (was " + c0 + ")"); }
                        if (t0.textureCompression == TextureImporterCompression.Uncompressed && !p0.overridden) { texCompressed++; log.AppendLine("[BC7]  " + p); }
                    }
                    else if (ai is ModelImporter m0 && IsScenery(p) && m0.meshCompression == ModelImporterMeshCompression.Off) { meshes++; log.AppendLine("[mesh] " + p); }
                    else if (ai is AudioImporter a0 && p.StartsWith("Assets/OST/") && (a0.defaultSampleSettings.loadType != AudioClipLoadType.Streaming || a0.defaultSampleSettings.compressionFormat != AudioCompressionFormat.Vorbis)) { music++; log.AppendLine("[music] " + p); }
                    continue;
                }
                if (ai is TextureImporter ti)
                {
                    bool dirty = false;
                    var ps = ti.GetPlatformTextureSettings("Standalone");
                    int cur = ps.overridden ? ps.maxTextureSize : ti.maxTextureSize;
                    bool sprite = ti.textureType == TextureImporterType.Sprite || ti.textureType == TextureImporterType.GUI;
                    if (IsScenery(p) && !sprite && cur > SceneryMaxSize)
                    {
                        if (!ps.overridden) { ps.overridden = true; ps.format = TextureImporterFormat.Automatic; ps.textureCompression = ti.textureCompression; ps.compressionQuality = ti.compressionQuality; }
                        ps.maxTextureSize = SceneryMaxSize;
                        dirty = true; texSmaller++;
                        log.AppendLine("[1024] " + p + " (was " + cur + ")");
                    }
                    if (ti.textureCompression == TextureImporterCompression.Uncompressed && !ps.overridden)
                    {
                        ti.textureCompression = TextureImporterCompression.CompressedHQ;   // BC7 on Windows: same look, ~4x smaller
                        dirty = true; texCompressed++;
                        log.AppendLine("[BC7]  " + p);
                    }
                    if (dirty) { if (ps.overridden) ti.SetPlatformTextureSettings(ps); changed.Add(ti); }
                }
                else if (ai is ModelImporter mi)
                {
                    if (IsScenery(p) && mi.meshCompression == ModelImporterMeshCompression.Off)
                    {
                        mi.meshCompression = ModelImporterMeshCompression.Medium;
                        changed.Add(mi); meshes++;
                        log.AppendLine("[mesh] " + p);
                    }
                }
                else if (ai is AudioImporter au)
                {
                    if (p.StartsWith("Assets/OST/"))
                    {
                        var s = au.defaultSampleSettings;
                        if (s.loadType != AudioClipLoadType.Streaming || s.compressionFormat != AudioCompressionFormat.Vorbis)
                        {
                            s.loadType = AudioClipLoadType.Streaming; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = 0.7f;
                            au.defaultSampleSettings = s; au.loadInBackground = true;
                            changed.Add(au); music++;
                            log.AppendLine("[music] " + p);
                        }
                    }
                }
            }
            if (apply)
            {
                // also any importer of the build left changed but not saved (e.g. by an older dry run)
                foreach (string p in deps.Where(x => x.StartsWith("Assets/")))
                {
                    var ai = AssetImporter.GetAtPath(p);
                    if (ai != null && !changed.Contains(ai) && EditorUtility.IsDirty(ai)) { changed.Add(ai); log.AppendLine("[pending] " + p); }
                }
                foreach (var ai in changed) ai.SaveAndReimport();
            }
        }
        finally { if (apply) AssetDatabase.StopAssetEditing(); }
        if (apply) AssetDatabase.SaveAssets();
        string head = (apply ? "APPLIED" : "DRY RUN") + " " + System.DateTime.Now + "\n" +
                      "build files " + deps.Count + " | scenery textures -> 1024: " + texSmaller + " | uncompressed -> BC7: " + texCompressed +
                      " | scenery models -> mesh compression Medium: " + meshes + " | music -> streamed Vorbis: " + music + " | reimported: " + (apply ? changed.Count : 0) + "\n\n";
        File.WriteAllText(LogPath, head + log);
        Debug.Log("[Optimize] " + head);
    }
}
