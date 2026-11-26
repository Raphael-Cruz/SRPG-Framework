using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Keeps Resources/GameDatabase up to date: made if missing, and refreshed when quests or characters are
/// added or removed.</summary>
public class GameDatabaseUpdater : AssetPostprocessor
{
    const string Path = "Assets/Resources/GameDatabase.asset";

    static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        bool relevant = false;
        foreach (var list in new[] { imported, deleted, moved })
            foreach (string p in list)
                if (p.StartsWith("Assets/Data/Quests") || p.StartsWith("Assets/Data/Units/PlayerCharacters")) relevant = true;
        if (relevant) EditorApplication.delayCall += Refresh;
    }

    [MenuItem("Tools/SRPG/Refresh Game Database")]
    public static void Refresh()
    {
        var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(Path);
        if (db == null)
        {
            Directory.CreateDirectory("Assets/Resources");
            db = ScriptableObject.CreateInstance<GameDatabase>();
            AssetDatabase.CreateAsset(db, Path);
        }
        db.Refresh();
        AssetDatabase.SaveAssets();
    }
}
