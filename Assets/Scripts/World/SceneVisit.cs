using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// A short trip from the city to a place that is only a cutscene (e.g. the mayor's office): behind a black screen the
/// scene is loaded on top of the city, the city's district goes to sleep (ExplorationDistrict), the scene's
/// VisitCutscene plays, and the player comes back to the city on 'Return Point' - the place is unloaded again.
/// The player himself does not walk there (the cutscene has its own actors); meanwhile he is frozen where he was.
/// </summary>
public static class SceneVisit
{
    public static bool Busy { get; private set; }

    /// <param name="cutscene">Name of the VisitCutscene object to play when the place has several (one per visit,
    /// e.g. the mayor's office: "Cutscene" for the report, "Cutscene - The Missing Shipment"...). Empty = the first one.</param>
    public static void Go(string sceneName, Transform returnPoint, System.Action onBack = null, string cutscene = "")
    {
        if (Busy || string.IsNullOrEmpty(sceneName)) return;
        Busy = true;
        SceneFader.Run(Trip(sceneName, returnPoint, onBack, cutscene));
    }

    static IEnumerator Trip(string sceneName, Transform returnPoint, System.Action onBack, string cutsceneName)
    {
        object token = new object();
        UIFocus.Push(token);
        yield return SceneFader.Fade(1f, 0.8f, Color.black);

        // the player waits where he is (the city's ground goes to sleep under him)
        PlayerController player = Object.FindFirstObjectByType<PlayerController>();
        Rigidbody body = player != null ? player.GetComponent<Rigidbody>() : null;
        bool wasKinematic = body != null && body.isKinematic;
        if (body != null) { body.linearVelocity = Vector3.zero; body.isKinematic = true; }

        ExplorationDistrict home = ExplorationDistrict.Current;
        bool loadedHere = false;
        if (!SceneManager.GetSceneByName(sceneName).isLoaded)
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            while (op != null && !op.isDone) yield return null;
            loadedHere = true;
        }
        Scene scene = SceneManager.GetSceneByName(sceneName);
        ExplorationDistrict there = ExplorationDistrict.Of(scene);
        if (there != null) there.Enter();
        yield return null;

        VisitCutscene cut = null;
        foreach (GameObject r in scene.GetRootGameObjects())
        {
            foreach (VisitCutscene c in r.GetComponentsInChildren<VisitCutscene>(true))
                if (string.IsNullOrEmpty(cutsceneName) ? cut == null : c.name == cutsceneName) cut = c;
            if (cut != null) break;
        }
        // the talk takes the confirm key itself (a UI focus would make the dialogue ignore it)
        UIFocus.Pop(token);
        if (cut != null) yield return cut.Play();                     // fades in and back to black itself
        else Debug.LogWarning("[SceneVisit] '" + sceneName + "' has no VisitCutscene.");
        UIFocus.Push(token);

        // home again, still black
        if (home != null) home.Enter();
        if (loadedHere)
        {
            AsyncOperation un = SceneManager.UnloadSceneAsync(scene);
            while (un != null && !un.isDone) yield return null;
        }
        if (home != null && home.gameObject.scene.isLoaded) SceneManager.SetActiveScene(home.gameObject.scene);
        DialogueManager.Reclaim();
        if (player != null && returnPoint != null)
        {
            if (body != null) { body.position = returnPoint.position; body.rotation = returnPoint.rotation; }
            player.transform.SetPositionAndRotation(returnPoint.position, returnPoint.rotation);
            player.SetLastDirection(returnPoint.forward);
        }
        if (body != null) body.isKinematic = wasKinematic;
        var orbit = Object.FindFirstObjectByType<ThirdPersonOrbitCamBasic>();
        if (orbit != null) orbit.SnapFor(0.8f);
        Physics.SyncTransforms();
        yield return new WaitForSecondsRealtime(0.6f);
        yield return SceneFader.Fade(0f, 0.9f, Color.clear);
        UIFocus.Pop(token);
        Busy = false;
        onBack?.Invoke();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Busy = false; }
}
