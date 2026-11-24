using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Scenes that always come with this one (e.g. Kirkestrand_Industrial with Kirkestrand): loaded ADDITIVELY
/// whenever this scene is loaded. The loading screen waits for them (LoadingScreen.Load), and when the game is
/// started from the Editor with only this scene open, this component loads them itself.
/// The scenes must be in the Build Settings.
/// </summary>
public class CompanionScenes : MonoBehaviour
{
    [Tooltip("Scene names (as in the Build Settings) loaded together with this scene.")]
    public List<string> scenes = new List<string>();

    static readonly HashSet<string> _loading = new HashSet<string>();

    void Start()
    {
        // started without the loading screen (play from the Editor, or a scene change that skipped it)
        StartCoroutine(LoadAll(scenes));
    }

    /// <summary>Loads (additively) every companion of the scenes loaded now that is not loaded yet.</summary>
    public static IEnumerator LoadCompanionsOfLoadedScenes()
    {
        var wanted = new List<string>();
        foreach (CompanionScenes c in FindObjectsByType<CompanionScenes>(FindObjectsSortMode.None))
            foreach (string s in c.scenes) if (!string.IsNullOrEmpty(s) && !wanted.Contains(s)) wanted.Add(s);
        yield return LoadAll(wanted);
    }

    static IEnumerator LoadAll(List<string> names)
    {
        var ops = new List<AsyncOperation>();
        foreach (string name in names)
        {
            if (string.IsNullOrEmpty(name) || IsLoaded(name) || _loading.Contains(name)) continue;
            if (!Application.CanStreamedLevelBeLoaded(name))
            {
                Debug.LogWarning("[CompanionScenes] '" + name + "' is not in the Build Settings: it can't be loaded.");
                continue;
            }
            _loading.Add(name);
            AsyncOperation op = SceneManager.LoadSceneAsync(name, LoadSceneMode.Additive);
            if (op != null) ops.Add(op);
        }
        foreach (AsyncOperation op in ops) while (!op.isDone) yield return null;
        foreach (string name in names) _loading.Remove(name);
    }

    static bool IsLoaded(string name)
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene s = SceneManager.GetSceneAt(i);
            if (s.name == name && (s.isLoaded || s.IsValid())) return true;
        }
        return false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _loading.Clear(); }
}
