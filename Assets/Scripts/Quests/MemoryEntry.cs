using UnityEngine;

/// <summary>
/// Something Ivar learned along the saga (a rumor, a clue, a name, a place) and keeps in his memory: once learned it
/// is listed in the codex's MEMORIES tab, and other parts of the game can ask for it (IvarMemory.Knows) - a talk, a
/// quest, a choice. Create: Assets > Create > SRPG > Memory Entry, in Assets/Data/Memories (the GameDatabase finds it).
/// </summary>
[CreateAssetMenu(menuName = "SRPG/Memory Entry", fileName = "New Memory")]
public class MemoryEntry : ScriptableObject
{
    public enum Kind { Rumor, Clue, Person, Place }

    [Tooltip("Unique id (saved games refer to it), e.g. 'rumor_strange_visitors'.")]
    public string id;
    public Kind kind = Kind.Rumor;
    public LocalizedText title;
    [Tooltip("Who or what it came from, e.g. 'The errand boy, Workers District'.")]
    public LocalizedText source;
    [TextArea(3, 8)] public string notes = "";
    [Tooltip("What Ivar remembers (shown in the codex).")]
    public LocalizedText text;

    public static readonly LocalizedText[] KindNames =
    {
        new LocalizedText("Rumor", "Boato"), new LocalizedText("Clue", "Pista"),
        new LocalizedText("Person", "Pessoa"), new LocalizedText("Place", "Lugar"),
    };
}
