using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// ONE-TIME change (runs by itself once, as soon as the ChapelScene is open in the Editor):
// every candle holder of the church (objects named "...Candle_Holder...") is replaced by the CANDELABRO.
//  - The candelabro is the object named "candelabro" in the open scene (any case), or a model/prefab with that
//    name in the project.
//  - Each candelabro takes the holder's place: same parent, position and rotation; its size matches the holder's
//    height.
//  - Candle lights and flames that were children of a holder are moved onto its candelabro (same world position),
//    so the lighting keeps working.
//  - The old holders are only switched off and renamed "(OLD)", never deleted.
// Everything is one Undo step (Ctrl+Z). Save the scene to keep it. Afterwards this file can be deleted.
[InitializeOnLoad]
public static class ReplaceCandleHolders
{
    const string SceneName = "ChapelScene";
    const string DoneKey = "SRPG.ReplaceCandleHolders.v1";

    static ReplaceCandleHolders()
    {
        if (EditorPrefs.GetBool(DoneKey, false)) return;
        EditorApplication.delayCall += TryRun;
        EditorSceneManager.sceneOpened += (s, m) => EditorApplication.delayCall += TryRun;
    }

    static void TryRun()
    {
        if (EditorPrefs.GetBool(DoneKey, false) || EditorApplication.isPlayingOrWillChangePlaymode) return;

        var scene = EditorSceneManager.GetActiveScene();
        if (scene.name != SceneName) return;   // waits until the chapel is open

        List<GameObject> all = scene.GetRootGameObjects()
            .SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).ToList();

        GameObject template = FindTemplate(all, out bool templateIsAsset);
        if (template == null)
        {
            Debug.LogWarning("[ReplaceCandleHolders] No object named 'candelabro' in the scene or the project. " +
                             "Put it in the scene (named 'candelabro') and recompile/reopen the scene.");
            return;
        }

        List<GameObject> holders = all.Where(g => IsHolder(g) &&
                                                  (g.transform.parent == null || !IsHolder(g.transform.parent.gameObject)) &&
                                                  g != template && !g.transform.IsChildOf(template.transform) &&
                                                  g.activeSelf).ToList();
        if (holders.Count == 0)
        {
            Debug.LogWarning("[ReplaceCandleHolders] No candle holders found.");
            EditorPrefs.SetBool(DoneKey, true);
            return;
        }

        Undo.SetCurrentGroupName("Replace Candle Holders");
        int group = Undo.GetCurrentGroup();
        int movedLights = 0;

        foreach (GameObject holder in holders)
        {
            GameObject c = Create(template, templateIsAsset, scene);
            Undo.RegisterCreatedObjectUndo(c, "Create candelabro");

            Transform t = c.transform;
            t.SetParent(holder.transform.parent, false);
            t.SetSiblingIndex(holder.transform.GetSiblingIndex() + 1);
            t.position = holder.transform.position;
            t.rotation = holder.transform.rotation;
            c.name = "Candelabro (" + holder.name + ")";

            // Same height as the holder it replaces, resting where the holder rested.
            if (TryBounds(holder, out Bounds oldB) && TryBounds(c, out Bounds newB) && newB.size.y > 0.0001f)
            {
                t.localScale *= oldB.size.y / newB.size.y;
                if (TryBounds(c, out newB)) t.position += new Vector3(0f, oldB.min.y - newB.min.y, 0f);
            }

            // Keep the candle lights / flames: move them onto the candelabro (same world position).
            foreach (Transform child in holder.GetComponentsInChildren<Transform>(true).ToArray())
            {
                if (child == holder.transform) continue;
                if (child.GetComponent<Light>() == null && child.GetComponent<ParticleSystem>() == null) continue;
                if (child.parent != null && (child.parent.GetComponent<Light>() != null || child.parent.GetComponent<ParticleSystem>() != null)
                    && child.parent != holder.transform) continue;   // moved together with its parent
                Undo.SetTransformParent(child, t, "Move candle light");
                movedLights++;
            }

            Undo.RecordObject(holder, "Disable holder");
            holder.SetActive(false);
            holder.name += " (OLD)";
        }

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorPrefs.SetBool(DoneKey, true);
        Debug.Log($"[ReplaceCandleHolders] Done: {holders.Count} candle holders replaced by '{template.name}' " +
                  $"({movedLights} lights/flames moved onto them). Old holders switched off. Save the scene to keep it. " +
                  "This file can now be deleted.");
    }

    static bool IsHolder(GameObject g) =>
        g.name.ToLowerInvariant().Replace(" ", "_").Contains("candle_holder");

    static GameObject FindTemplate(List<GameObject> sceneObjects, out bool isAsset)
    {
        isAsset = false;

        // The saved prefab comes first.
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Structures/Church/Candelabro.prefab");
        if (prefab != null) { isAsset = true; return prefab; }

        GameObject inScene = sceneObjects.FirstOrDefault(g => g.name.ToLowerInvariant().Contains("candelabro"));
        if (inScene != null)
        {
            // prefer the outermost object named candelabro
            while (inScene.transform.parent != null && inScene.transform.parent.name.ToLowerInvariant().Contains("candelabro"))
                inScene = inScene.transform.parent.gameObject;
            return inScene;
        }

        foreach (string guid in AssetDatabase.FindAssets("candelabro"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go != null) { isAsset = true; return go; }
        }
        return null;
    }

    static GameObject Create(GameObject template, bool isAsset, UnityEngine.SceneManagement.Scene scene)
    {
        if (isAsset) return (GameObject)PrefabUtility.InstantiatePrefab(template, scene);

        GameObject source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(template);
        if (source != null && PrefabUtility.IsOutermostPrefabInstanceRoot(template))
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(source, scene);
            inst.transform.localScale = template.transform.localScale;
            return inst;
        }
        return Object.Instantiate(template);
    }

    static bool TryBounds(GameObject g, out Bounds b)
    {
        b = default; bool has = false;
        foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
        }
        return has;
    }
}
