using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One exploration scene of the city (Kirkestrand, Kirkestrand_Industrial...). The city's scenes stay LOADED the
/// whole time (CompanionScenes) and are switched on and off instead of being loaded again, so everything in them
/// keeps its state: NPC talks already heard, one-shot events, positions, shop stock...
///
/// - Walking through a SceneDoor whose Target Scene is another loaded district: this district's objects go off
///   (Deactivate When Away, except the Keep Active list) and the other one's come on - no loading.
/// - Going to a battle from here (BattleTrigger / quest map -> GameManager.GoToBattleScene): the battle is loaded ON
///   TOP of the city, the whole city is switched off meanwhile and comes back exactly as it was afterwards.
/// </summary>
public class ExplorationDistrict : MonoBehaviour
{
    [Tooltip("The player starts in this district when the city is loaded (Kirkestrand: on; the other districts: off).")]
    public bool startHere = false;

    [Header("Name shown in the in-game menu (top left)")]
    [Tooltip("Big line, e.g. KIRKESTRAND / WAR ROOM.")]
    public LocalizedText locationTitle = new LocalizedText("", "");
    [Tooltip("Small line under it, e.g. District of Workers.")]
    public LocalizedText locationSubtitle = new LocalizedText("", "");

    [Tooltip("When the player is in ANOTHER district, every object of this scene is switched off (performance), " +
             "except the Keep Active list.")]
    public bool deactivateWhenAway = false;
    [Tooltip("Districts that share the SAME space as this one (e.g. Kirkestrand and Kirkestrand_Industrial: one map split " +
             "in two scenes). Going to one of them never switches this district off, so its objects stay in view.")]
    public List<string> sharesSpaceWith = new List<string>();
    [Tooltip("Camera here: Zones = the map's camera zones (interiors, War Room); FreeOrbit = free third-person camera (open city).")]
    public ThirdPersonOrbitCamBasic.Style cameraStyle = ThirdPersonOrbitCamBasic.Style.Zones;
    [Tooltip("Indoors (tavern, shop...): the player only walks here, no running or sprinting.")]
    public bool walkOnly = false;

    [Tooltip("Objects of this scene that stay on while the player is in another district (light, global volume, " +
             "EventSystem, menus...).")]
    public List<GameObject> keepActiveWhenAway = new List<GameObject>();

    [Tooltip("Objects that exist only while the player is IN this district (e.g. a door that would show up in the " +
             "middle of another district).")]
    public List<GameObject> onlyWhenHere = new List<GameObject>();

    [Tooltip("Objects of this scene that go off while the player is in a district of Shares Space With (the same map), " +
             "because they are far away and never seen from there (e.g. the slums while in Kirkestrand_Industrial). " +
             "They come back on when the player returns here.")]
    public List<GameObject> offWhileSharing = new List<GameObject>();

    static readonly List<ExplorationDistrict> _all = new List<ExplorationDistrict>();
    public static ExplorationDistrict Current { get; private set; }
    public static bool Any => _all.Count > 0;

    readonly List<GameObject> _switchedOff = new List<GameObject>();
    bool _away, _asleep;

    void OnEnable() { if (!_all.Contains(this)) _all.Add(this); }
    void OnDestroy() { _all.Remove(this); if (Current == this) Current = null; }

    void Start()
    {
        if (startHere && Current == null) { Current = this; Arrive(); }
        else if (Current != this) GoAway(Current);
    }

    public static ExplorationDistrict Of(Scene scene)
    {
        foreach (ExplorationDistrict d in _all) if (d != null && d.gameObject.scene == scene) return d;
        return null;
    }

    public static ExplorationDistrict Of(string sceneName)
    {
        foreach (ExplorationDistrict d in _all) if (d != null && d.gameObject.scene.name == sceneName) return d;
        return null;
    }

    /// <summary>The player moves from the current district to this one (behind a black screen).</summary>
    /// <summary>The player goes from one district (first) to another (second) - raised before the first one is switched off.</summary>
    public static event System.Action<ExplorationDistrict, ExplorationDistrict> Switching;

    public void Enter()
    {
        if (Current == this) return;
        Switching?.Invoke(Current, this);
        if (Current != null) Current.GoAway(this);
        // a district left awake because it shares space with the one we came from goes to sleep now, unless it
        // shares space with this one too
        foreach (ExplorationDistrict d in _all) if (d != null && d != this && d._away && !d._asleep && !d.SharesSpace(this)) d.Sleep();
        // a district of the same map that went to sleep earlier (it was loaded while the player was somewhere else,
        // e.g. Jernborough_Lane loaded with Jernborough from Kirkestrand) wakes up as this one's background
        foreach (ExplorationDistrict d in _all) if (d != null && d != this && d._away && d.SharesSpace(this)) d.BackgroundOf();
        Current = this;
        Arrive();
    }

    void Arrive()
    {
        _away = false; _asleep = false;
        var orbit = FindFirstObjectByType<ThirdPersonOrbitCamBasic>(FindObjectsInactive.Include);
        if (orbit != null) orbit.SetStyle(cameraStyle);
        foreach (GameObject go in _switchedOff) if (go != null) go.SetActive(true);
        _switchedOff.Clear();
        foreach (GameObject go in onlyWhenHere) if (go != null) go.SetActive(true);
        // its own scene becomes the active one (new objects, lighting settings)
        if (gameObject.scene.isLoaded) SceneManager.SetActiveScene(gameObject.scene);
    }

    bool SharesSpace(ExplorationDistrict other)
    {
        if (other == null) return false;
        return sharesSpaceWith.Contains(other.gameObject.scene.name) || other.sharesSpaceWith.Contains(gameObject.scene.name);
    }

    void GoAway(ExplorationDistrict next)
    {
        if (_away) return;
        _away = true;
        foreach (GameObject go in onlyWhenHere) if (go != null) go.SetActive(false);
        if (!SharesSpace(next)) { Sleep(); return; }
        HideWhileSharing();
    }

    // the same map: its objects stay in view, except the parts listed in Off While Sharing (far parts, or the
    // interactive bits - NPC talks, clues, doors, invisible walls - of a district that is only a backdrop)
    void HideWhileSharing()
    {
        foreach (GameObject go in offWhileSharing)
        {
            if (go == null || !go.activeSelf) continue;
            go.SetActive(false);
            _switchedOff.Add(go);
        }
    }

    // away, but the district the player is in now shares its space: awake again (if it slept) as a backdrop
    void BackgroundOf()
    {
        if (_asleep)
        {
            foreach (GameObject go in _switchedOff) if (go != null) go.SetActive(true);
            _switchedOff.Clear();
            _asleep = false;
        }
        HideWhileSharing();
    }

    void Sleep()
    {
        if (_asleep || !deactivateWhenAway) return;
        _asleep = true;
        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
        {
            if (root == gameObject || !root.activeSelf || keepActiveWhenAway.Contains(root)) continue;
            root.SetActive(false);
            _switchedOff.Add(root);
        }
    }

    /// <summary>A spawn point (by name) inside this district's scene, even if it is switched off.</summary>
    public Transform FindInScene(string objectName)
    {
        if (string.IsNullOrEmpty(objectName)) return null;
        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
        {
            if (root.name == objectName) return root.transform;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == objectName) return t;
        }
        return null;
    }

    // ------------------------------------------------------------------ a battle from the city

    /// <summary>A battle starts while the player is in the city: it is loaded ON TOP, the city sleeps meanwhile
    /// (switched off, not destroyed) and wakes up exactly as it was when the battle is over.</summary>
    public static void GoToBattle(string battleScene, System.Action<bool> onDone = null)
    {
        GameManager gm = GameManager.Ensure();
        gm.StartCoroutine(BattleTrip(gm, battleScene, onDone));
    }

    static IEnumerator BattleTrip(GameManager gm, string battleScene, System.Action<bool> onDone)
    {
        // the music of the city, to pick up again where it was; it fades out WITH the screen, so the battle's track
        // starts as soon as the battle is there (no fade-out of the city's track after the load)
        MusicManager music = MusicManager.Get();
        AudioClip cityClip = music != null ? music.CurrentClip : null;
        float cityTime = music != null ? music.CurrentTime : 0f;
        float cityLevel = music != null ? music.CurrentLevel : 1f;
        if (music != null) music.Stop(0.6f);

        yield return LoadingScreen.ShowRoutine();
        if (music != null) music.StopNow();

        // the city goes to sleep: every root of the loaded scenes and the objects kept across scenes (player,
        // camera, terrain) - but not the managers the battle uses (GameManager, InputManager, MusicManager...)
        KeepInputAwake();
        var asleep = new List<GameObject>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene s = SceneManager.GetSceneAt(i);
            if (!s.isLoaded) continue;
            foreach (GameObject root in s.GetRootGameObjects())
                if (root.activeSelf) { root.SetActive(false); asleep.Add(root); }
        }
        foreach (PersistentObject p in FindObjectsByType<PersistentObject>(FindObjectsSortMode.None))
        {
            GameObject go = p.gameObject;
            if (!go.activeSelf || HoldsBattleManager(go)) continue;   // the managers stay
            go.SetActive(false); asleep.Add(go);
        }

        bool done = false, victory = false;
        gm.StartBattleAdditive(battleScene, won => { done = true; victory = won; });
        while (!done) yield return null;

        // the city wakes up as it was
        foreach (GameObject go in asleep) if (go != null) go.SetActive(true);
        if (Current != null && Current.gameObject.scene.isLoaded) SceneManager.SetActiveScene(Current.gameObject.scene);
        DialogueManager.Reclaim();
        if (music != null && cityClip != null) music.Play(cityClip, cityLevel, 1.2f, cityTime, true);
        onDone?.Invoke(victory);   // e.g. a quest deployed from the War Room learns how its battle went
    }

    // a kept-across-scenes object the battle needs awake (the GameManager)
    static bool HoldsBattleManager(GameObject go)
    {
        return go.GetComponentInChildren<GameManager>(true) != null;
    }

    // The InputManager (mouse / keys) lives under the city's "Managers" root, next to the city's DialogueManager
    // and shop, which must sleep during the battle (the battle has its own DialogueManager). Sleeping the root
    // switched the InputManager off too and the battle ignored every click: it leaves the root and stays awake
    // on its own, kept across scenes.
    static void KeepInputAwake()
    {
        InputManager im = InputManager.Instance;
        if (im == null || im.transform.parent == null) return;
        im.transform.SetParent(null, true);
        DontDestroyOnLoad(im.gameObject);
        if (!im.gameObject.activeSelf) im.gameObject.SetActive(true);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _all.Clear(); Current = null; Switching = null; }
}
