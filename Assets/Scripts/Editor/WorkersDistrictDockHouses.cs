// Dock row (2026-12-14): kitbashed houses on the quay south of the river, where Dock_Guy stands, in place of the
// switched-off Meshy foundries (Rustworks Foundry, Clockwork Foundry) and the west Fisherman's Winch House.
// Same kit, scale and tints as the other Workers District houses (BuildUnit). Built straight into the scene under its
// own root "Workers District Additions - Dock Row"; nothing existing is moved. Remove = switch that root off.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class WorkersDistrictBuilder
{
    public const string DockRoot = "Workers District Additions - Dock Row";

    // fronts on the quay line z -360.6 (Dock_Guy and Old_Woman stand at z -360, x -288/-286.5: the doors are kept away
    // from them), facades looking north (+Z) at the river. Backs fall to the sunken yard: BuildUnit adds the stone plinth.
    static List<Unit> DockUnits() => new List<Unit>
    {
        new Unit("Dock House West",   -310.5f, -360.9f, 0f, 6, 9, 3, 1, 61) { frontFloor = true },
        new Unit("Clockwork House",   -300.0f, -360.9f, 0f, 9, 9, 2, 2, 62) { frontFloor = true },
        new Unit("Rustworks House",   -286.0f, -360.7f, 0f, 9, 9, 2, 0, 63) { frontFloor = true },
    };

    [MenuItem("SRPG/Additions/Workers District - Dock Row Houses - Build")]
    public static void DockBuildMenu() { Debug.Log("[WorkersDistrictBuilder] " + BuildDock()); }

    [MenuItem("SRPG/Additions/Workers District - Dock Row Houses - Remove")]
    public static void DockRemoveMenu() { Debug.Log("[WorkersDistrictBuilder] " + SlumsAdditions.RemoveRoot(DockRoot)); }

    public static string BuildDock()
    {
        var scene = EditorSceneManager.GetSceneByName("Kirkestrand");
        if (!scene.isLoaded) return "open Kirkestrand first";
        var terrain = Terrain.activeTerrain;
        if (!terrain) return "no active terrain";
        EnsureFolder(OutFolder); EnsureFolder(MatFolder);
        _mods = null; _mats = new Dictionary<Material, Material>(); _litGlass = null;
        foreach (var g in scene.GetRootGameObjects()) if (g.name == DockRoot) Undo.DestroyObjectImmediate(g);
        var root = new GameObject(DockRoot);
        if (root.scene != scene) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
        Undo.RegisterCreatedObjectUndo(root, "Build dock row");
        int pieces = 0; var units = DockUnits();
        foreach (var u in units) pieces += BuildUnit(root.transform, u, terrain);
        // NPCs must stay outside: report any standing inside a house box
        var warn = new List<string>();
        foreach (var a in Object.FindObjectsByType<Animator>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            foreach (var bc in root.GetComponentsInChildren<BoxCollider>())
                if (bc.bounds.Contains(a.transform.position + Vector3.up)) warn.Add(a.name + " inside " + bc.name);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        return $"dock row: {units.Count} houses, {pieces} pieces" + (warn.Count > 0 ? " WARNING " + string.Join(", ", warn) : "; no NPC inside");
    }
}
