using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Everything the game must be able to find by name at run time - for saved games and for quests that become
/// available by themselves: every QuestData and the playable characters. Asset: Resources/GameDatabase.
/// Kept up to date automatically in the Editor (new quests in Assets/Data/Quests and characters in
/// Assets/Data/Units/PlayerCharacters are added by themselves).
/// </summary>
[CreateAssetMenu(menuName = "SRPG/Game Database", fileName = "GameDatabase")]
public class GameDatabase : ScriptableObject
{
    public List<QuestData> quests = new List<QuestData>();
    public List<UnitData> party = new List<UnitData>();
    [Tooltip("Everything Ivar can learn (Assets/Data/Memories): rumors, clues...")]
    public List<MemoryEntry> memories = new List<MemoryEntry>();

    static GameDatabase _cached;

    public static GameDatabase Instance
    {
        get
        {
            if (_cached == null) _cached = Resources.Load<GameDatabase>("GameDatabase");
            return _cached;
        }
    }

    public static IReadOnlyList<QuestData> Quests => Instance != null ? Instance.quests : (IReadOnlyList<QuestData>)new List<QuestData>();
    public static IReadOnlyList<MemoryEntry> Memories => Instance != null ? Instance.memories : (IReadOnlyList<MemoryEntry>)new List<MemoryEntry>();
    public static IReadOnlyList<UnitData> Party => Instance != null ? Instance.party : (IReadOnlyList<UnitData>)new List<UnitData>();

    public static QuestData Quest(string id)
    {
        foreach (var q in Quests) if (q != null && (q.id == id || q.name == id)) return q;
        return null;
    }

    public static UnitData Unit(string name)
    {
        foreach (var u in Party) if (u != null && u.name == name) return u;
        return null;
    }

#if UNITY_EDITOR
    /// <summary>Fills the lists from the project folders (Editor only).</summary>
    public void Refresh()
    {
        bool changed = Fill(quests, "t:QuestData", "Assets/Data/Quests") | Fill(party, "t:UnitData", "Assets/Data/Units/PlayerCharacters")
                       | Fill(memories, "t:MemoryEntry", "Assets/Data/Memories");
        if (changed) UnityEditor.EditorUtility.SetDirty(this);
    }

    static bool Fill<T>(List<T> list, string filter, string folder) where T : Object
    {
        if (!UnityEditor.AssetDatabase.IsValidFolder(folder)) return false;
        bool changed = list.RemoveAll(x => x == null) > 0;
        foreach (string guid in UnityEditor.AssetDatabase.FindAssets(filter, new[] { folder }))
        {
            var a = UnityEditor.AssetDatabase.LoadAssetAtPath<T>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
            if (a != null && !list.Contains(a)) { list.Add(a); changed = true; }
        }
        return changed;
    }
#endif
}
