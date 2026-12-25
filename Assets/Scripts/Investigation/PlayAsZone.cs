using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// While the player is in THIS district (put it next to the scene's ExplorationDistrict) and the condition is met,
/// the player is shown as another party member (e.g. Gunnar investigating Jernborough): Ivar's meshes hide and the
/// character's model plays the player's animations. See PlayerAvatarSwap.
/// </summary>
public class PlayAsZone : MonoBehaviour
{
    [Tooltip("Who the player becomes (Gunnar = the investigator: Instinct and Notebook work).")]
    public string characterId = "Gunnar";
    [Tooltip("The character's world prefab (e.g. Prefabs/Player/World/Gunnar).")]
    public GameObject model;
    public QuestCondition when = new QuestCondition();
    [Tooltip("Optional World Memory flag. Empty = ignored.")]
    public string worldFlag = "";
    [Tooltip("ON: only while the flag is remembered. OFF: only while it is NOT.")]
    public bool flagMustBeSet = true;
    [Tooltip("Shown (once) when the player becomes this character.")]
    public LocalizedText takeOverHeader = new LocalizedText("", "");
    public LocalizedText takeOverText = new LocalizedText("", "");
    [Header("When it ends")]
    [Tooltip("Optional: when the condition stops being met, the player (back as himself) is taken to this district " +
             "scene and spawn point (e.g. back to the party at the station). Empty = he stays where he is.")]
    public string returnScene = "";
    public string returnSpawn = "";

    static readonly List<PlayAsZone> _all = new List<PlayAsZone>();

    public bool Wants
    {
        get
        {
            if (model == null || !when.Met()) return false;
            return string.IsNullOrEmpty(worldFlag) || WorldMemory.Has(worldFlag) == flagMustBeSet;
        }
    }

    void OnEnable() { if (!_all.Contains(this)) _all.Add(this); InvestigationRuntime.Ensure(); }
    void OnDisable() { _all.Remove(this); }

    /// <summary>The zone that applies right now (the current district's, if it wants), else null.</summary>
    public static PlayAsZone Wanted()
    {
        ExplorationDistrict d = ExplorationDistrict.Current;
        if (d == null) return null;
        foreach (PlayAsZone z in _all)
            if (z != null && z.gameObject.scene == d.gameObject.scene && z.Wants) return z;
        return null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _all.Clear(); }
}
