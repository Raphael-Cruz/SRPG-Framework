// Workers District canal embankments: the user's two hand-placed SM_StoneWall_01 rows ((3) and (4), 68 walls of
// 22k tris each, ~1.5 M tris) get a copy that uses SM_StoneWall_01_Lite (the same wall decimated to 2.2k tris in
// Blender, same UVs, pivot and material). Every wall keeps its exact place; the originals are switched off, never deleted.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class WorkersDistrictBuilder
{
    const string CanalInstance = "Workers District Canal Walls (Lite)";
    const string CanalPrefab = OutFolder + "/WorkersDistrict_CanalWalls.prefab";
    const string LiteMesh = OutFolder + "/Meshes/SM_StoneWall_01_Lite.fbx";
    static readonly string[] CanalRoots = { "SM_StoneWall_01 (3)", "SM_StoneWall_01 (4)" };

    [MenuItem("Tools/Kirkestrand/Workers District/Canal Walls - Swap To Lite")]
    public static string SwapCanalWalls()
    {
        var scene = SceneManager.GetSceneByName("Kirkestrand");
        if (!scene.isLoaded) return "Kirkestrand is not open";
        var liteGo = AssetDatabase.LoadAssetAtPath<GameObject>(LiteMesh);
        var lite = liteGo ? liteGo.GetComponentInChildren<MeshFilter>().sharedMesh : null;
        if (!lite) return "missing " + LiteMesh;
        var sources = new List<Transform>();
        // only the two scene-root rows: other walls further in (DtoneWall...) share these names
        foreach (var r in scene.GetRootGameObjects())
            if (System.Array.IndexOf(CanalRoots, r.name) >= 0) sources.Add(r.transform);
        if (sources.Count == 0) return "canal walls not found";

        var root = new GameObject(CanalInstance);
        int walls = 0;
        foreach (var src in sources)
        {
            var copy = new GameObject(src.name + " Lite");
            copy.transform.SetParent(root.transform, false);
            copy.transform.SetPositionAndRotation(src.position, src.rotation);
            copy.transform.localScale = src.lossyScale;
            foreach (var col in src.GetComponents<Collider>())
                if (ComponentUtility.CopyComponent(col)) ComponentUtility.PasteComponentAsNew(copy);
            foreach (var mf in src.GetComponentsInChildren<MeshFilter>(true))
            {
                var mr = mf.GetComponent<MeshRenderer>();
                if (!mr || !mf.sharedMesh || !mf.sharedMesh.name.StartsWith("SM_StoneWall_01")) continue;
                var w = new GameObject(mf.name);
                w.transform.SetParent(copy.transform, false);
                w.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation);
                w.transform.localScale = Vector3.Scale(mf.transform.lossyScale, new Vector3(1f / copy.transform.lossyScale.x, 1f / copy.transform.lossyScale.y, 1f / copy.transform.lossyScale.z));
                w.AddComponent<MeshFilter>().sharedMesh = lite;
                var r = w.AddComponent<MeshRenderer>();
                r.sharedMaterials = mr.sharedMaterials;
                r.shadowCastingMode = mr.shadowCastingMode;
                foreach (var col in mf.GetComponents<Collider>())
                    if (ComponentUtility.CopyComponent(col)) ComponentUtility.PasteComponentAsNew(w);
                walls++;
            }
        }
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = true;
        PrefabUtility.SaveAsPrefabAsset(root, CanalPrefab, out bool ok);
        Object.DestroyImmediate(root);
        if (!ok) return "prefab save failed";

        foreach (var r in scene.GetRootGameObjects()) if (r.name == CanalInstance) Object.DestroyImmediate(r);
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CanalPrefab), scene);
        inst.name = CanalInstance;
        foreach (var src in sources) src.gameObject.SetActive(false);
        EditorSceneManager_MarkDirty(scene);
        return $"canal walls: {walls} walls copied with the lite mesh, originals switched off ({sources.Count} roots)";
    }

    [MenuItem("Tools/Kirkestrand/Workers District/Canal Walls - Show Originals Again")]
    public static string ShowOriginalCanalWalls()
    {
        var scene = SceneManager.GetSceneByName("Kirkestrand");
        int n = 0;
        foreach (var r in scene.GetRootGameObjects())
        {
            if (r.name == CanalInstance) { r.SetActive(false); continue; }
            if (System.Array.IndexOf(CanalRoots, r.name) >= 0 && !r.activeSelf) { r.SetActive(true); n++; }
        }
        EditorSceneManager_MarkDirty(scene);
        return $"original canal walls back on ({n}), lite copy off";
    }

    static void EditorSceneManager_MarkDirty(Scene s) => UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(s);
}
