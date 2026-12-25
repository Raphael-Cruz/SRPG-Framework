using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Saved games: 12 slots, written from the War Room's diary (the desk with the wall map) and read from the diary
/// or the title screen (CONTINUE). Files: Application.persistentDataPath/Saves/slot_01.json ... slot_12.json.
///
/// A save holds the whole state of the game: the day, every quest (state, objectives, days), what the world
/// remembers (talks heard, events played - so nothing happens twice after loading), money, inventory, equipment,
/// the party's levels and EXP, and the play time. Loading puts that state back FIRST and then loads the city, so
/// every NPC / object comes up already as the save says; the player appears at the diary, in the War Room.
/// Nothing is processed again when loading (no quest is announced, no day passes).
/// </summary>
public static class SaveSystem
{
    public const int SlotCount = 12;
    public const int Version = 1;
    /// <summary>The slot the game saves itself into (the last one, slot 12; marked AUTO in the diary).</summary>
    public const int AutoSlot = SlotCount - 1;
    const string CityScene = "Kirkestrand";
    const string RoomScene = "WarRoom";
    const string ArrivalPoint = "DiarySpawn";

    [Serializable]
    public class UnitSave { public string unit; public int level, exp; }

    [Serializable]
    public class Data
    {
        public int version = Version;
        public string savedAt;            // local date and time, for the slot list
        public long savedTicks;           // for "most recent"
        public float playSeconds;
        public bool auto;                 // written by the game itself (AutoSave), not from the diary
        // where the player stood (autosaves: the War Room may not be open yet - e.g. the first arrival in the city,
        // by the gate); empty district = the War Room's diary, as for the diary's own saves
        public string district; public Vector3 position; public float facing;
        public int day;
        public string chapterEn, chapterPt;  // the main quest in progress (slot list)
        public string leaderName; public int leaderLevel;
        public List<QuestLog.SavedQuest> quests = new List<QuestLog.SavedQuest>();
        public List<string> memory = new List<string>();
        public int gold; public bool goldSet;
        public List<PartyInventory.Entry> inventory = new List<PartyInventory.Entry>();
        public List<PartyInventory.Entry> chest = new List<PartyInventory.Entry>();
        public List<KeyItemBag.Entry> keyItems = new List<KeyItemBag.Entry>();   // the BAG tab (quest items, collectibles)
        public List<PartyEquipment.SavedSlot> equipment = new List<PartyEquipment.SavedSlot>();
        public List<UnitSave> units = new List<UnitSave>();
    }

    /// <summary>A save was written or deleted (slot index).</summary>
    public static event Action<int> SlotChanged;

    static string Dir => Path.Combine(Application.persistentDataPath, "Saves");
    static string FileOf(int slot) => Path.Combine(Dir, "slot_" + (slot + 1).ToString("00") + ".json");

    public static bool Exists(int slot) => slot >= 0 && slot < SlotCount && File.Exists(FileOf(slot));

    public static bool AnyExists { get { for (int i = 0; i < SlotCount; i++) if (Exists(i)) return true; return false; } }

    /// <summary>The slot saved last (-1 = none).</summary>
    public static int MostRecent
    {
        get
        {
            int best = -1; long t = long.MinValue;
            for (int i = 0; i < SlotCount; i++) { Data d = Peek(i); if (d != null && d.savedTicks > t) { t = d.savedTicks; best = i; } }
            return best;
        }
    }

    /// <summary>The save in a slot (null = empty or unreadable).</summary>
    public static Data Peek(int slot)
    {
        if (!Exists(slot)) return null;
        try { return JsonUtility.FromJson<Data>(File.ReadAllText(FileOf(slot))); }
        catch (Exception ex) { Debug.LogWarning("[SaveSystem] Slot " + (slot + 1) + " could not be read: " + ex.Message); return null; }
    }

    // ------------------------------------------------------------------ save

    static readonly LocalizedText HAutoSaved = new LocalizedText("GAME SAVED", "JOGO SALVO");
    static readonly LocalizedText TAutoSaved = new LocalizedText("Autosave - slot {0}.", "Salvamento automático - slot {0}.");

    /// <summary>The game saves itself into the AUTO slot (12) as soon as nothing is going on (no dialogue, no loading
    /// screen, no fade) - e.g. when the party first arrives in Kirkestrand (QuestData.autoSaveOnStart).</summary>
    public static void AutoSaveSoon() => GameManager.Ensure().StartCoroutine(AutoSaveRoutine());

    static IEnumerator AutoSaveRoutine()
    {
        yield return null;
        for (float t = 0f; t < 120f; t += Time.unscaledDeltaTime)
        {
            bool busy = Loading || LoadingScreen.IsShowing || SceneFader.IsCovering ||
                        (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive);
            if (!busy) break;
            yield return null;
        }
        if (Save(AutoSlot, true)) AutoSaveIndicator.Pulse();   // the corner mark (the old "GAME SAVED" toast: HAutoSaved / TAutoSaved)
    }

    public static bool Save(int slot) => Save(slot, false);

    /// <summary>No slot is written while true (set only by ScenePlayTest, the Editor's scene test: the real saves stay
    /// as they were). Off again at every Play.</summary>
    public static bool Disabled { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetDisabled() { Disabled = false; }

    public static bool Save(int slot, bool auto)
    {
        if (Disabled) { Debug.Log("[SaveSystem] scene test running: save to slot " + (slot + 1) + " skipped"); return false; }
        if (slot < 0 || slot >= SlotCount) return false;
        var d = new Data
        {
            auto = auto,
            savedAt = DateTime.Now.ToString("dd/MM/yyyy  HH:mm"),
            savedTicks = DateTime.Now.Ticks,
            playSeconds = PlayTime.Seconds,
            day = GameCalendar.Day,
            quests = QuestLog.Export(),
            memory = new List<string>(WorldMemory.All),
            gold = PlayerWallet.Money, goldSet = PlayerWallet.Initialized,
            equipment = PartyEquipment.Export(),
        };
        if (auto) KeepPlace(d);
        d.inventory = PartyInventory.Snapshot();   // every character's bag (Entry.owner)
        d.keyItems = KeyItemBag.Snapshot();
        foreach (var e in PartyStorage.Items) d.chest.Add(new PartyInventory.Entry { itemName = e.itemName, quantity = e.quantity });
        foreach (UnitData u in GameDatabase.Party) if (u != null) d.units.Add(new UnitSave { unit = u.name, level = u.Level, exp = u.Exp });

        QuestData chapter = null;
        foreach (QuestData q in GameDatabase.Quests) if (q != null && q.kind == QuestKind.Main && QuestLog.IsActive(q)) { chapter = q; break; }
        if (chapter == null) foreach (QuestData q in GameDatabase.Quests) if (q != null && q.kind == QuestKind.Main && QuestLog.IsAvailable(q)) { chapter = q; break; }
        if (chapter != null) { d.chapterEn = chapter.title.en; d.chapterPt = chapter.title.pt; }
        else
        {
            QuestData interlude = QuestLog.InterludeOf();   // between two main quests
            if (interlude != null)
            {
                d.chapterEn = !string.IsNullOrEmpty(interlude.interludeTitle.en) ? interlude.interludeTitle.en : "Preparations";
                d.chapterPt = !string.IsNullOrEmpty(interlude.interludeTitle.pt) ? interlude.interludeTitle.pt : "Preparativos";
            }
        }
        foreach (UnitData u in GameDatabase.Party) if (u != null && (u.IsLeader || u.IsMainCharacter)) { d.leaderName = u.UnitName; d.leaderLevel = u.Level; break; }

        try
        {
            Directory.CreateDirectory(Dir);
            string tmp = FileOf(slot) + ".tmp";               // write aside first: a crash never leaves a broken save
            File.WriteAllText(tmp, JsonUtility.ToJson(d, true));
            if (File.Exists(FileOf(slot))) File.Delete(FileOf(slot));
            File.Move(tmp, FileOf(slot));
        }
        catch (Exception ex) { Debug.LogError("[SaveSystem] Could not write slot " + (slot + 1) + ": " + ex.Message); return false; }
        Debug.Log("[SaveSystem] Saved slot " + (slot + 1) + " (" + FileOf(slot) + ")");
        SlotChanged?.Invoke(slot);
        return true;
    }

    // an autosave remembers the player's district and spot (he comes back there, not to the War Room)
    static void KeepPlace(Data d)
    {
        PlayerController player = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
        if (player == null) return;
        ExplorationDistrict here = ExplorationDistrict.Of(player.gameObject.scene);
        if (here == null) here = ExplorationDistrict.Current;
        if (here == null) return;
        d.district = here.gameObject.scene.name;
        d.position = player.transform.position;
        d.facing = player.transform.eulerAngles.y;
    }

    public static bool Delete(int slot)
    {
        if (!Exists(slot)) return false;
        try { File.Delete(FileOf(slot)); }
        catch (Exception ex) { Debug.LogWarning("[SaveSystem] " + ex.Message); return false; }
        SlotChanged?.Invoke(slot);
        return true;
    }

    // ------------------------------------------------------------------ load

    /// <summary>True from the moment a load starts until the player stands in the War Room.</summary>
    public static bool Loading { get; private set; }

    public static bool Load(int slot)
    {
        Data d = Peek(slot);
        if (d == null || Loading) return false;
        Loading = true;
        GameManager.Ensure().StartCoroutine(LoadRoutine(d));
        return true;
    }

    static IEnumerator LoadRoutine(Data d)
    {
        yield return LoadingScreen.ShowRoutine();
        MusicManager music = MusicManager.Get();
        if (music != null) music.StopNow();

        // what lives across scenes and belongs to the game being left (the player, the camera, the terrain...) goes;
        // the managers stay
        foreach (PersistentObject p in UnityEngine.Object.FindObjectsByType<PersistentObject>(FindObjectsInactive.Include))
            if (p != null && p.GetComponentInChildren<GameManager>(true) == null) UnityEngine.Object.Destroy(p.gameObject);
        // the city brings its own dialogue box again (it sits next to the GameManager, which stays)
        foreach (DialogueManager dm in UnityEngine.Object.FindObjectsByType<DialogueManager>(FindObjectsInactive.Include))
            if (dm != null && dm.GetComponent<GameManager>() == null) UnityEngine.Object.Destroy(dm.gameObject);
        yield return null;

        Apply(d);
        MusicManager.HoldSceneTracks = true;   // no city track first: the War Room's plays once the player is there (Arrive)
        _arriving = d;
        LoadingScreen.BeforeReveal = Arrive;
        LoadingScreen.Load(CityScene);
        while (Loading) yield return null;
    }

    /// <summary>The saved state, put back before the city loads.</summary>
    static void Apply(Data d)
    {
        GameCalendar.ResetDay();
        GameCalendar.Load(d.day);
        WorldMemory.Load(d.memory);
        QuestLog.Import(d.quests);
        if (d.goldSet) PlayerWallet.Set(d.gold);
        PartyInventory.ReplaceAll(d.inventory);
        PartyStorage.ReplaceAll(d.chest);
        KeyItemBag.ReplaceAll(d.keyItems);
        foreach (UnitSave u in d.units) { UnitData data = GameDatabase.Unit(u.unit); if (data != null) UnitProgress.Set(data, u.level, u.exp); }
        PartyEquipment.Import(d.equipment, GameDatabase.Unit);
        QuestLog.StartFollowUps();
        PartyJoin.RaiseChanged();   // menu, War Room HUD... list the loaded party
        PlayTime.Seconds = d.playSeconds;
    }

    static Data _arriving;

    // behind the loading screen: the player goes to the War Room, at the diary (an autosave: back to the spot it was
    // made at - e.g. by the city gate, before the War Room is open)
    static IEnumerator Arrive()
    {
        Data d = _arriving; _arriving = null;
        bool atSpot = d != null && !string.IsNullOrEmpty(d.district);
        string target = atSpot ? d.district : RoomScene;
        float waited = 0f;
        ExplorationDistrict room = null;
        while (waited < 10f)
        {
            room = ExplorationDistrict.Of(target);
            if (room != null && ExplorationDistrict.Current != null && GameObject.FindWithTag("Player") != null) break;
            waited += Time.unscaledDeltaTime;
            yield return null;
        }
        yield return null; yield return null;   // every district has run its Start (the room has switched itself off)
        if (room != null)
        {
            if (!atSpot || ExplorationDistrict.Current != room) room.Enter();
            if (atSpot)
            {
                PlayerController p = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
                if (p != null)
                {
                    Quaternion rot = Quaternion.Euler(0f, d.facing, 0f);
                    Rigidbody prb = p.GetComponent<Rigidbody>();
                    if (prb != null) { prb.linearVelocity = Vector3.zero; prb.position = d.position; prb.rotation = rot; }
                    p.transform.SetPositionAndRotation(d.position, rot);
                    p.SetLastDirection(rot * Vector3.forward);
                }
                yield return null;
                MusicManager.HoldSceneTracks = false;
                MusicManager.Get().PlayActiveSceneTrack();
                Loading = false;
                yield break;
            }
            Transform spot = room.FindInScene(ArrivalPoint);
            if (spot == null) spot = room.FindInScene("SpawnPoint");
            PlayerController player = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
            if (player != null && spot != null)
            {
                Rigidbody rb = player.GetComponent<Rigidbody>();
                if (rb != null) { rb.linearVelocity = Vector3.zero; rb.position = spot.position; rb.rotation = spot.rotation; }
                player.transform.SetPositionAndRotation(spot.position, spot.rotation);
                player.SetLastDirection(spot.forward);
            }
        }
        else Debug.LogWarning("[SaveSystem] '" + target + "' was not found after loading: the player stays at the city's start.");
        yield return null;
        MusicManager.HoldSceneTracks = false;
        MusicManager.Get().PlayActiveSceneTrack();
        Loading = false;
    }
}

/// <summary>Time played (shown in the save slots). Counts while a game is running, not on the title screens.</summary>
public class PlayTime : MonoBehaviour
{
    public static float Seconds;
    static readonly HashSet<string> NotPlaying = new HashSet<string> { "PressStartScene", "LogoIntro" };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        Seconds = 0f;
        var go = new GameObject("PlayTime");
        go.hideFlags = HideFlags.HideInHierarchy;
        DontDestroyOnLoad(go);
        go.AddComponent<PlayTime>();
    }

    void Update()
    {
        if (!NotPlaying.Contains(SceneManager.GetActiveScene().name)) Seconds += Time.unscaledDeltaTime;
    }

    /// <summary>"12:05" (hours:minutes).</summary>
    public static string Format(float seconds)
    {
        int m = Mathf.FloorToInt(seconds / 60f);
        return (m / 60).ToString("00") + ":" + (m % 60).ToString("00");
    }
}

