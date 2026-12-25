using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// A trip to a place outside the city where the party WALKS (e.g. Jernborough, by train) - a quest whose Travel Scene
/// is set, sent off from the War Room's codex (DEPART). Like a battle trip, the city sleeps and comes back as it was:
///   - Go: the quest's Deploy Objectives are done (e.g. "Take the train"), the travel scene is loaded on top of the city,
///     becomes the current district (its sun, sky and fog), and the player is put on its spawn point;
///   - Return (the TrainHome in that scene): the city's district comes back, the place is unloaded, the quest's Days
///     Away pass and the player wakes up by the bed of the room he left from (the War Room).
/// The city's own sun and global volume (kept on while the player is in its other districts) are switched off
/// meanwhile, so only the place's light is used.
/// </summary>
public static class ExpeditionTrip
{
    static readonly LocalizedText HBack = new LocalizedText("BACK IN KIRKESTRAND", "DE VOLTA A KIRKESTRAND");
    static readonly LocalizedText TAway = new LocalizedText("{0} - the party was away for {1} day{2}.", "{0} - o grupo esteve fora por {1} dia{2}.");

    /// <summary>The quest of the trip in progress (null = the party is home).</summary>
    public static QuestData Current { get; private set; }
    public static bool Busy { get; private set; }

    static ExplorationDistrict _home;
    static bool _loadedHere;
    static readonly List<GameObject> _cityLights = new List<GameObject>();
    // the travel scene's companions (other areas of the same place, e.g. Jernborough's warehouse and office)
    static readonly List<string> _tripScenes = new List<string>();

    public static bool Go(QuestData q)
    {
        if (q == null || !q.IsTravel || Busy || Current != null) return false;
        if (!q.TravelSceneExists) { Debug.LogWarning("[ExpeditionTrip] '" + q.name + "': the travel scene '" + q.travelScene + "' is not in the Build Profile."); return false; }
        Busy = true;
        Current = q;
        GameManager.Ensure().StartCoroutine(Out(q));
        return true;
    }

    /// <summary>The party takes the way home (from the travel scene's TrainHome).</summary>
    public static void Return()
    {
        if (Busy || Current == null) return;
        Busy = true;
        GameManager.Ensure().StartCoroutine(Back(Current));
    }

    static IEnumerator Out(QuestData q)
    {
        object token = new object();
        UIFocus.Push(token);
        yield return SceneFader.Fade(1f, 0.8f, Color.black);
        LoadingScreen.ShowNow();

        PlayerController player = Object.FindFirstObjectByType<PlayerController>();
        Rigidbody body = player != null ? player.GetComponent<Rigidbody>() : null;
        if (body != null) { body.linearVelocity = Vector3.zero; body.isKinematic = true; }

        _home = ExplorationDistrict.Current;
        _loadedHere = false;
        if (!SceneManager.GetSceneByName(q.travelScene).isLoaded)
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(q.travelScene, LoadSceneMode.Additive);
            while (op != null && !op.isDone) yield return null;
            _loadedHere = true;
        }
        Scene scene = SceneManager.GetSceneByName(q.travelScene);
        yield return null;   // its Start() ran (its district registered)

        // its companion scenes (the place's other areas) come too and count as part of the trip
        _tripScenes.Clear();
        _tripScenes.Add(q.travelScene);
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (CompanionScenes c in root.GetComponentsInChildren<CompanionScenes>(true))
                foreach (string s in c.scenes) if (!string.IsNullOrEmpty(s) && !_tripScenes.Contains(s)) _tripScenes.Add(s);
        yield return CompanionScenes.LoadCompanionsOfLoadedScenes();
        yield return null;

        CityLightsOff(scene);
        ExplorationDistrict there = ExplorationDistrict.Of(scene);
        if (there != null) there.Enter();
        else if (scene.isLoaded) SceneManager.SetActiveScene(scene);

        foreach (string id in q.deployObjectives) if (!string.IsNullOrEmpty(id)) QuestLog.Complete(q, id);
        QuestLog.Deployed = q;

        Transform spawn = there != null ? there.FindInScene(q.travelSpawn) : null;
        if (spawn == null) Debug.LogWarning("[ExpeditionTrip] spawn '" + q.travelSpawn + "' not found in " + q.travelScene + ".");
        if (body != null) body.isKinematic = false;
        Place(player, body, spawn);
        DialogueManager.Reclaim();

        yield return LoadingScreen.WaitUntilReady();
        yield return Settle();
        LoadingScreen.HideNow();
        UIFocus.Pop(token);
        yield return SceneFader.Fade(0f, 1.1f, Color.clear);
        Busy = false;
    }

    static IEnumerator Back(QuestData q)
    {
        object token = new object();
        UIFocus.Push(token);
        yield return SceneFader.Fade(1f, 0.9f, Color.black);
        LoadingScreen.ShowNow();

        Scene scene = SceneManager.GetSceneByName(q.travelScene);
        if (_home != null) _home.Enter();
        CityLightsOn();
        if (_loadedHere && scene.isLoaded)
        {
            foreach (string name in _tripScenes)
            {
                Scene sc = SceneManager.GetSceneByName(name);
                if (!sc.isLoaded) continue;
                AsyncOperation un = SceneManager.UnloadSceneAsync(sc);
                while (un != null && !un.isDone) yield return null;
            }
        }
        _tripScenes.Clear();
        if (_home != null && _home.gameObject.scene.isLoaded) SceneManager.SetActiveScene(_home.gameObject.scene);
        DialogueManager.Reclaim();

        // the days away pass; the player wakes up by the bed of the room he left from (the War Room)
        int days = Mathf.Max(0, q.daysAway);
        GameCalendar.AdvanceTime(days, false);
        QuestLog.Deployed = null;
        Current = null;
        RestBed bed = RestBed.InCurrentDistrict();
        UIFocus.Pop(token);
        Busy = false;
        if (bed != null) bed.WakeUpAfterTrip();               // moves the player, keeps the screen black until the loading screen is gone
        yield return new WaitForSecondsRealtime(0.3f);
        LoadingScreen.Hide();
        if (bed == null) yield return SceneFader.Fade(0f, 1f, Color.clear);
        if (days > 0) QuestLog.Notify(HBack.Current, string.Format(TAway.Current, GameCalendar.Label(GameCalendar.Day), days, days == 1 ? "" : "s"));
    }

    // the city's sun and global volume stay on while the player is in its other districts: off during the trip
    static void CityLightsOff(Scene travel)
    {
        _cityLights.Clear();
        foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional && !IsTrip(l.gameObject.scene, travel) && l.gameObject.activeSelf) { l.gameObject.SetActive(false); _cityLights.Add(l.gameObject); }
        foreach (UnityEngine.Rendering.Volume v in Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsSortMode.None))
            if (v.isGlobal && !IsTrip(v.gameObject.scene, travel) && v.gameObject.activeSelf) { v.gameObject.SetActive(false); _cityLights.Add(v.gameObject); }
    }

    static bool IsTrip(Scene s, Scene travel) => s == travel || _tripScenes.Contains(s.name);

    static void CityLightsOn()
    {
        foreach (GameObject g in _cityLights) if (g != null) g.SetActive(true);
        _cityLights.Clear();
    }

    static void Place(PlayerController player, Rigidbody body, Transform spawn)
    {
        if (player == null || spawn == null) return;
        if (body != null) { body.linearVelocity = Vector3.zero; body.position = spawn.position; body.rotation = spawn.rotation; }
        player.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
        player.SetLastDirection(spawn.forward);
    }

    // the camera jumps to the player and the new place's camera zones notice him before the picture comes back
    static IEnumerator Settle()
    {
        var orbit = Object.FindFirstObjectByType<ThirdPersonOrbitCamBasic>();
        if (orbit != null) orbit.SnapFor(1.2f);
        Physics.SyncTransforms();
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();
        if (orbit != null) orbit.SnapFor(0.8f);
        yield return new WaitForSecondsRealtime(0.6f);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Current = null; Busy = false; _home = null; _loadedHere = false; _cityLights.Clear(); _tripScenes.Clear(); }
}
