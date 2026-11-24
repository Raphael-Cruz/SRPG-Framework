using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// A name for an object so a script in ANOTHER scene can find it (Unity can't keep a reference from one scene to
/// an object in another). Put it on the object (e.g. the parent of the Industrial district's houses) and type the
/// same Id where the other scene asks for it (AnimationObjectSwitch > Cross Scene Targets).
/// Found even while the object is turned off.
/// </summary>
public class CrossSceneId : MonoBehaviour
{
    [Tooltip("Unique name of this object, e.g. 'IndustrialHouses'.")]
    public string id;

    /// <summary>Every object with this Id in the loaded scenes (on or off).</summary>
    public static List<GameObject> FindAll(string id)
    {
        var found = new List<GameObject>();
        if (string.IsNullOrEmpty(id)) return found;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene s = SceneManager.GetSceneAt(i);
            if (!s.isLoaded) continue;
            foreach (GameObject root in s.GetRootGameObjects())
                foreach (CrossSceneId c in root.GetComponentsInChildren<CrossSceneId>(true))
                    if (c.id == id) found.Add(c.gameObject);
        }
        return found;
    }
}
