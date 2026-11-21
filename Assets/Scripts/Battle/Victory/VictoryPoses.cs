using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Helpers for the victory scene's poses that are not a win pose:
/// - a party member KNOCKED OUT during the battle (Rookie: nobody dies) is shown lying in the line-up ("Knocked"):
///   its unit was removed from the battle, so a script-less copy of its model (UnitData.Prefab) stands in for it;
/// - when a party member DIED (Veteran), the victory scene is the "DeadPlayerScene" mini scene of the battle
///   (a tomb per dead member, the living ones in Disbelief / Sad / Defeated).
/// The pose states ("Knocked", "Disbelief", "Sad", "Defeated") exist in the characters' Animator controllers and
/// are played by name.
/// </summary>
public static class VictoryPoses
{
    public const string DeadSceneName = "DeadPlayerScene";
    public const string KnockedState = "Knocked", DisbeliefState = "Disbelief", SadState = "Sad", DefeatedState = "Defeated";

    /// <summary>The battle's dead-player mini scene (inactive or not), or null.</summary>
    public static GameObject FindDeadScene()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene s = SceneManager.GetSceneAt(i);
            if (!s.isLoaded) continue;
            foreach (GameObject root in s.GetRootGameObjects())
            {
                if (root.name == DeadSceneName) return root;
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == DeadSceneName) return t.gameObject;
            }
        }
        return null;
    }

    /// <summary>The mini scene is only for the victory: hidden while the battle is played.</summary>
    public static void HideDeadScene()
    {
        GameObject g = FindDeadScene();
        if (g != null) g.SetActive(false);
    }

    /// <summary>Plays a pose state by name (if the controller has it).</summary>
    public static bool Play(Animator a, string state, float fade = 0.2f)
    {
        if (a == null) return false;
        int hash = Animator.StringToHash(state);
        if (!a.HasState(0, hash)) return false;
        if (fade > 0f) a.CrossFadeInFixedTime(hash, fade, 0, 0f); else a.Play(hash, 0, 0f);
        return true;
    }

    /// <summary>
    /// A copy of a character's model with no game scripts (no Unit, no visual logic, no colliders, no rings):
    /// only its meshes and Animator - to show a character whose unit is gone (knocked out).
    /// </summary>
    public static GameObject SpawnModel(UnitData data, Vector3 pos, Quaternion rot)
    {
        if (data == null || data.Prefab == null) return null;
        var holder = new GameObject("VictoryPoseHolder");
        holder.SetActive(false);                                    // nothing in the copy wakes up while it is stripped
        GameObject go = Object.Instantiate(data.Prefab, holder.transform);
        go.name = data.name + " (victory pose)";
        // scripts go (several passes: one may need another to leave first)
        for (int pass = 0; pass < 4; pass++)
        {
            var left = go.GetComponentsInChildren<MonoBehaviour>(true);
            if (left.Length == 0) break;
            for (int i = left.Length - 1; i >= 0; i--)
            {
                if (left[i] == null) continue;
                if (pass < 3 && OthersNeed(left[i], left)) continue;
                Object.DestroyImmediate(left[i]);
            }
        }
        foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            if (!(r is SkinnedMeshRenderer || r is MeshRenderer)) r.enabled = false;   // rings, sprites, trails
        go.transform.SetParent(null, false);
        Object.Destroy(holder);
        go.transform.SetPositionAndRotation(pos, rot);
        go.transform.localScale = data.Prefab.transform.localScale;
        Animator a = go.GetComponentInChildren<Animator>(true);
        if (a != null) { a.applyRootMotion = false; a.cullingMode = AnimatorCullingMode.AlwaysAnimate; }
        return go;
    }

    // true when another component on the same object says [RequireComponent(typeof(this one))]
    static bool OthersNeed(MonoBehaviour mb, MonoBehaviour[] all)
    {
        System.Type t = mb.GetType();
        foreach (MonoBehaviour o in all)
        {
            if (o == null || o == mb || o.gameObject != mb.gameObject) continue;
            foreach (RequireComponent rc in o.GetType().GetCustomAttributes(typeof(RequireComponent), true))
                if ((rc.m_Type0 != null && rc.m_Type0.IsAssignableFrom(t)) || (rc.m_Type1 != null && rc.m_Type1.IsAssignableFrom(t)) ||
                    (rc.m_Type2 != null && rc.m_Type2.IsAssignableFrom(t))) return true;
        }
        return false;
    }
}
