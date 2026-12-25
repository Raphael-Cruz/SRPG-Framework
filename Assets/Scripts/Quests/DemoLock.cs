/// <summary>
/// Safety locks for the current demo build. Remove a lock only when the user asks for it (2026-12-04: the train to
/// Jernborough - The Missing Shipment - stays closed in the demo).
/// </summary>
public static class DemoLock
{
    /// <summary>DEPART on a train trip (QuestData.travelScene, e.g. Jernborough) only shows <see cref="TrainMessage"/>.</summary>
    public const bool TrainLocked = false;

    public static readonly LocalizedText TrainMessage = new LocalizedText(
        "Quest not available yet.\nThank you for playing the demo!",
        "Missão ainda não disponível.\nObrigado por jogar a demo!");

    /// <summary>True when this quest's departure is locked in the demo.</summary>
    public static bool Locks(QuestData q) => TrainLocked && q != null && q.IsTravel;
}
