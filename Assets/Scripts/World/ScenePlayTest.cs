using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// EDITOR ONLY - press Play in a place the game reaches by a trip (Jernborough and its areas) and play it as if the
/// party had just arrived: the city (home scene, with the player, camera, UI and game systems) loads underneath, the
/// quest is brought to the chosen stage and the real trip code takes the player there.
///   - Works only when THIS scene was the one open/active when Play was pressed. Inside the game (the scene loaded by
///     the quest) it does nothing.
///   - Its GameObject is tagged EditorOnly, so it is not even in the build.
///   - No save slot is written while the test runs (SaveSystem.Disabled).
///   - To switch it off: untick the component or the GameObject.
/// </summary>
[DisallowMultipleComponent]
public class ScenePlayTest : MonoBehaviour
{
    [Tooltip("The scene with the player, camera, UI and game systems (loaded underneath).")]
    public string homeScene = "Kirkestrand";
    [Tooltip("The quest whose trip leads here (its Travel Scene / Travel Spawn).")]
    public QuestData quest;
    [Tooltip("The quest stage to test (e.g. The Missing Shipment: 2 = just arrived, 3 = Gunnar investigates, 4 = report).")]
    [Min(0)] public int startAtStage = 2;
    [Tooltip("Spawn point (by name) in THIS scene. Empty = the quest's Travel Spawn (in the travel scene).")]
    public string spawnHere = "";

    public static bool Running { get; private set; }

#if UNITY_EDITOR
    static string _firstScene;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _firstScene = null; Running = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void RememberFirstScene() { _firstScene = SceneManager.GetActiveScene().path; }

    // Awake (not Start): the district puts its scene to sleep in its Start, this object included
    void Awake()
    {
        if (!enabled || Running || gameObject.scene.path != _firstScene) return;   // switched off / the scene came in through the game
        if (FindFirstObjectByType<PlayerController>() != null) return;   // the player is already here (the home scene was open too)
        if (quest == null || !quest.IsTravel) { Debug.LogWarning("[ScenePlayTest] set the quest whose trip leads here."); return; }
        Running = true;
        SaveSystem.Disabled = true;
        Debug.Log("[ScenePlayTest] testing " + gameObject.scene.name + " (stage " + startAtStage + " of '" + quest.name + "'); saves are off.");
        GameManager.Ensure().StartCoroutine(Run(gameObject.scene.name));
    }

    IEnumerator Run(string here)
    {
        // the city underneath: player, camera, UI, systems
        if (!SceneManager.GetSceneByName(homeScene).isLoaded)
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(homeScene, LoadSceneMode.Additive);
            while (op != null && !op.isDone) yield return null;
        }
        yield return null;
        yield return null;   // its districts and systems have started

        // the quest up to the departure, the trip, then up to the stage asked for
        if (QuestLog.StageOf(quest) < 0) { QuestLog.MakeAvailable(quest); QuestLog.Start(quest); }
        Advance(quest.deployFromStage);
        ExpeditionTrip.Go(quest);
        while (ExpeditionTrip.Busy) yield return null;
        Advance(startAtStage);

        // another area of the place (e.g. the warehouse): go in there
        ExplorationDistrict area = ExplorationDistrict.Of(here);
        if (area != null && here != quest.travelScene) area.Enter();
        if (!string.IsNullOrEmpty(spawnHere) && area != null)
        {
            Transform spawn = area.FindInScene(spawnHere);
            PlayerController player = FindFirstObjectByType<PlayerController>();
            if (spawn != null && player != null)
            {
                var body = player.GetComponent<Rigidbody>();
                if (body != null) { body.linearVelocity = Vector3.zero; body.position = spawn.position; body.rotation = spawn.rotation; }
                player.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
                player.SetLastDirection(spawn.forward);
                var orbit = FindFirstObjectByType<ThirdPersonOrbitCamBasic>();
                if (orbit != null) orbit.SnapFor(1.2f);
            }
            else Debug.LogWarning("[ScenePlayTest] spawn '" + spawnHere + "' not found in " + here + ".");
        }
        Debug.Log("[ScenePlayTest] ready: " + here + ", quest stage " + QuestLog.StageOf(quest) + ".");
    }

    // completes every objective of the current stage until the quest reaches the stage (never past the end)
    void Advance(int stage)
    {
        for (int guard = 0; guard < 32 && QuestLog.IsActive(quest) && QuestLog.StageOf(quest) < stage; guard++)
        {
            int before = QuestLog.StageOf(quest);
            QuestStage st = quest.StageAt(before);
            if (st == null) return;
            foreach (QuestObjective o in st.objectives) if (o != null && !string.IsNullOrEmpty(o.id)) QuestLog.Complete(quest, o.id);
            if (QuestLog.StageOf(quest) == before) return;   // nothing moved it (e.g. an objective only a battle completes)
        }
    }

    void Reset() { gameObject.tag = "EditorOnly"; }   // stripped from the build
#endif
}
