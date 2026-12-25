using UnityEngine;

/// <summary>
/// One entry of the investigator's journal: a TESTIMONY (what a main witness said), a CONTEXT note (what somebody
/// else said: it helps to read the rest but proves nothing) or a piece of physical EVIDENCE examined in the scenery.
/// The analysis page (AnalysisPageUI) puts one testimony and one piece of evidence together.
/// Found by examining a ClueSpot, by hearing an interview topic to the end (InterviewData) or by a talk
/// (QuestDialogue entry with a Clue). Kept in WorldMemory ("clue:id"), so the save file keeps it.
/// </summary>
[CreateAssetMenu(menuName = "SRPG/Investigation/Clue", fileName = "Clue - ")]
public class ClueData : ScriptableObject
{
    // the order matters: the assets keep the number
    public enum Category { Testimony, Context, Evidence }
    public enum Place { Warehouse, GuardStation, Workshop, Street }

    [Tooltip("Unique id, e.g. missing_supplies.")]
    public string id;
    public Category category = Category.Testimony;
    public Place place = Place.Warehouse;
    public LocalizedText title = new LocalizedText("", "");
    [Tooltip("What it is (shown on the card and in the journal).")]
    public LocalizedText text = new LocalizedText("", "");
    [Tooltip("Who or what it came from (e.g. Warehouse Supervisor).")]
    public LocalizedText source = new LocalizedText("", "");
    [Tooltip("Gunnar's own thought about it (italic, under the text).")]
    public LocalizedText thought = new LocalizedText("", "");
    [Tooltip("The picture in the journal (wide, about 2.26 : 1).")]
    public Sprite icon;
    [Tooltip("One short sentence for the journal's list. Empty = the full text.")]
    public LocalizedText shortText = new LocalizedText("", "");
    [Tooltip("Key details in the journal (two at most; who told it is added by itself).")]
    public System.Collections.Generic.List<Detail> keyDetails = new System.Collections.Generic.List<Detail>();

    [System.Serializable]
    public class Detail
    {
        public LocalizedText label = new LocalizedText("", "");
        public LocalizedText value = new LocalizedText("", "");
    }

    public string ShortText => string.IsNullOrEmpty(shortText.Current) ? text.Current : shortText.Current;

    public string Key => "clue:" + id;

    public static readonly LocalizedText[] CategoryNames =
    {
        new LocalizedText("Testimony", "Depoimento"), new LocalizedText("Context", "Contexto"), new LocalizedText("Evidence", "Evidência")
    };
    public static readonly LocalizedText[] PlaceNames =
    {
        new LocalizedText("Warehouse", "Armazém"), new LocalizedText("Guard Station", "Posto da Guarda"),
        new LocalizedText("Rail Workshop", "Oficina Ferroviária"), new LocalizedText("Workers' Street", "Rua dos Trabalhadores")
    };

    public string CategoryName => CategoryNames[(int)category].Current;
    public string PlaceName => PlaceNames[(int)place].Current;
}
