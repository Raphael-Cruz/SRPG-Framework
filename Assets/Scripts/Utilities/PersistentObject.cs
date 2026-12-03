using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Keeps the object alive across scene loads (the player, the city's camera, Managers, the terrain...).
/// - One of each: when its scene is loaded again (Quit to Main Menu, then Continue) the copy kept from before is
///   removed and the new one (wired to the new scene) stays - before, both lived and everything was drawn twice.
/// - Going back to the title screen ends the play session: every kept object goes.
/// </summary>
public class PersistentObject : MonoBehaviour
{
    static readonly Dictionary<string, PersistentObject> _byKey = new Dictionary<string, PersistentObject>();
    static readonly HashSet<string> TitleScenes = new HashSet<string> { "PressStartScene", "LogoIntro" };
    static bool _hooked;

    string _key;

    private void Awake()
    {
        _key = gameObject.scene.path + "|" + gameObject.name;
        if (_byKey.TryGetValue(_key, out PersistentObject old) && old != null && old != this)
            Destroy(old.gameObject);                                    // the copy from the previous load
        _byKey[_key] = this;
        DontDestroyOnLoad(gameObject);
        if (!_hooked) { _hooked = true; SceneManager.sceneLoaded += OnSceneLoaded; }
    }

    private void OnDestroy()
    {
        if (_key != null && _byKey.TryGetValue(_key, out PersistentObject cur) && cur == this) _byKey.Remove(_key);
    }

    // the title screen: the play session is over
    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single || !TitleScenes.Contains(scene.name)) return;
        foreach (PersistentObject p in new List<PersistentObject>(_byKey.Values)) if (p != null) Destroy(p.gameObject);
        _byKey.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _byKey.Clear(); _hooked = false; SceneManager.sceneLoaded -= OnSceneLoaded; }
}
