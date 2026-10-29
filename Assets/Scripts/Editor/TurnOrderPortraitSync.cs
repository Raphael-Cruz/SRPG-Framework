using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Keeps the portrait libraries in sync with their art folders:
//   Assets/Art/Portraits/TurnOrder   -> Assets/Data/TurnOrderPortraitLibrary.asset
//   Assets/Art/Portraits/MiniPreview -> Assets/Data/MiniPreviewPortraitLibrary.asset
public class TurnOrderPortraitSync : AssetPostprocessor
{
    private static readonly (string folder, string library)[] Pairs =
    {
        ("Assets/Art/Portraits/TurnOrder", "Assets/Data/TurnOrderPortraitLibrary.asset"),
        ("Assets/Art/Portraits/MiniPreview", "Assets/Data/MiniPreviewPortraitLibrary.asset"),
    };

    [MenuItem("SRPG/Sync Turn Order Portraits")]
    public static void Sync()
    {
        foreach (var pair in Pairs)
            SyncOne(pair.folder, pair.library);
    }

    private static void SyncOne(string PortraitFolder, string LibraryPath)
    {
        TurnOrderPortraitLibrary library = AssetDatabase.LoadAssetAtPath<TurnOrderPortraitLibrary>(LibraryPath);
        if (library == null)
        {
            library = ScriptableObject.CreateInstance<TurnOrderPortraitLibrary>();
            AssetDatabase.CreateAsset(library, LibraryPath);
        }

        var entries = new List<TurnOrderPortraitLibrary.Entry>();
        foreach (string guid in AssetDatabase.FindAssets("t:Sprite", new[] { PortraitFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) continue;

            entries.Add(new TurnOrderPortraitLibrary.Entry
            {
                id = System.IO.Path.GetFileNameWithoutExtension(path),
                sprite = sprite
            });
        }

        library.entries = entries.OrderBy(e => e.id).ToList();
        EditorUtility.SetDirty(library);
        AssetDatabase.SaveAssets();

        Debug.Log($"[TurnOrderPortraitSync] {LibraryPath}: {entries.Count} portraits: " +
                  string.Join(", ", entries.Select(e => e.id)));
    }

    // Re-sync automatically when portraits are added, changed or moved.
    private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        bool touched = imported.Concat(deleted).Concat(moved).Concat(movedFrom)
                               .Any(p => Pairs.Any(pair => p.StartsWith(pair.folder)));
        if (touched)
            EditorApplication.delayCall += Sync;
    }
}
