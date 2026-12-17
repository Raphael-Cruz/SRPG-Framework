// Rail Works Hall windows as editable prefabs (user request 2026-12-16): RailWorksHall_Window_Upper / _Lower, each part
// its own child with its own mesh (pivot at the part's centre): Glass, Sill, Arch Stone 1..7, Mullion, Glazing Bar 1..3.
// Frame: window in the local XY plane, outside = local -Z, origin = wall centre line at the sill (bottom middle).
// Swap turns the hall's merged window pieces off (kept, under "Old Windows (off)") and puts prefab instances in their
// place; lit windows keep the lit glass as an instance override, and any sill/arch material the user changed is kept.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class JernboroughBuilder
{
    const string WPDir = "Assets/Art/IndustrialRebuild/Prefabs";

    [MenuItem("SRPG/Additions/Industrial - Rail Works Hall Windows - Make Prefabs and Swap")]
    public static void WindowPrefabMenu() { Debug.Log("[WindowPrefab] " + WindowPrefabs()); }

    static Mesh WPMesh(string name, System.Action<MB> build)
    {
        var mb = new MB(2f); build(mb);
        Mesh m = mb.ToMesh(name);
        string path = WPDir + "/Meshes/" + name + ".asset";
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (old != null) { EditorUtility.CopySerialized(m, old); return old; }
        AssetDatabase.CreateAsset(m, path); return m;
    }

    static GameObject WPPart(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Quaternion rot)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos; go.transform.localRotation = rot;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        go.isStatic = true;
        return go;
    }

    static GameObject WindowPrefab(string variant, float hgt)
    {
        const float ww = 1.7f, W = 0.6f;
        float r = ww * 0.5f, spring = hgt - r;
        string key = "RWH_Window_" + variant;
        var root = new GameObject("RailWorksHall_Window_" + variant);
        // glass: rectangle up to the springing line + a sliced half-disc head (pivot at the bottom middle of the pane)
        var glass = WPMesh(key + "_Glass", mb =>
        {
            mb.Box(new Vector3(0f, spring * 0.5f, 0f), new Vector3(ww, spring, 0.04f));
            const int N = 8;
            for (int k = 0; k < N; k++)
            {
                float x0 = -r + k * ww / N, x1 = x0 + ww / N, xm = (x0 + x1) * 0.5f, top = Mathf.Sqrt(Mathf.Max(0f, r * r - xm * xm));
                mb.Box(new Vector3(xm, spring + top * 0.5f, 0f), new Vector3(ww / N, top, 0.04f));
            }
        });
        WPPart(root.transform, "Glass", glass, _irDark, new Vector3(0f, 0f, -(W * 0.5f + 0.01f)), Quaternion.identity);
        var sill = WPMesh(key + "_Sill", mb => mb.Box(Vector3.zero, new Vector3(ww + 0.3f, 0.18f, 0.16f)));
        WPPart(root.transform, "Sill", sill, _irStone, new Vector3(0f, -0.09f, -(W * 0.5f + 0.06f)), Quaternion.identity);
        var arch = new GameObject("Arch"); arch.transform.SetParent(root.transform, false);
        var vous = WPMesh(key + "_ArchStone", mb => mb.Box(Vector3.zero, new Vector3(ww * 0.2f, 0.3f, 0.12f)));
        const int V = 7;
        for (int k = 0; k < V; k++)
        {
            float va = Mathf.PI * (k + 0.5f) / V, rr = r + 0.14f;
            WPPart(arch.transform, "Arch Stone " + (k + 1), vous, _irStone, new Vector3(Mathf.Cos(va) * rr, spring + Mathf.Sin(va) * rr, -(W * 0.5f + 0.04f)), Quaternion.Euler(0f, 0f, va * Mathf.Rad2Deg - 90f));
        }
        var mull = WPMesh(key + "_Mullion", mb => mb.Box(Vector3.zero, new Vector3(0.07f, hgt, 0.05f)));
        WPPart(root.transform, "Mullion", mull, _irIron, new Vector3(0f, hgt * 0.5f, -(W * 0.5f + 0.04f)), Quaternion.identity);
        var bar = WPMesh(key + "_Bar", mb => mb.Box(Vector3.zero, new Vector3(ww, 0.05f, 0.05f)));
        for (int k = 1; k <= 3; k++)
            WPPart(root.transform, "Glazing Bar " + k, bar, _irIron, new Vector3(0f, spring * k / 3f, -(W * 0.5f + 0.04f)), Quaternion.identity);
        string path = WPDir + "/RailWorksHall_Window_" + variant + ".prefab";
        var pf = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return pf;
    }

    public static string WindowPrefabs()
    {
        IRMaterials();
        Directory.CreateDirectory(WPDir + "/Meshes"); AssetDatabase.Refresh();
        // made once: after that the prefabs are yours (re-running only swaps windows that are still the old merged pieces)
        var up = AssetDatabase.LoadAssetAtPath<GameObject>(WPDir + "/RailWorksHall_Window_Upper.prefab") ?? WindowPrefab("Upper", 2.6f);
        var lo = AssetDatabase.LoadAssetAtPath<GameObject>(WPDir + "/RailWorksHall_Window_Lower.prefab") ?? WindowPrefab("Lower", 2.0f);
        var hallGo = GameObject.Find("Industrial Lower Yard (Kitbash)/Buildings/Rail Works Hall");
        if (!hallGo) return "prefabs made; Rail Works Hall not found";
        Transform hall = hallGo.transform;
        Transform old = hall.Find("Old Windows (off)");
        if (!old) { old = new GameObject("Old Windows (off)").transform; old.SetParent(hall, false); Undo.RegisterCreatedObjectUndo(old.gameObject, "Window prefabs"); old.gameObject.SetActive(false); }
        int n = 0;
        foreach (var w in hall.Cast<Transform>().Where(c => c.name.StartsWith("Window ") && c.GetComponent<MeshRenderer>()).ToList())
        {
            var mr = w.GetComponent<MeshRenderer>();
            bool lit = mr.sharedMaterials.Any(m => m && m.name == "IR_WindowLit");
            Material trim = mr.sharedMaterials.Length > 1 ? mr.sharedMaterials[1] : null;   // sill + arch stones
            bool upper = w.name.EndsWith("Upper");
            int side = w.name.Contains("Front") ? 0 : w.name.Contains("Back") ? 1 : w.name.Contains("West") ? 2 : 3;
            float rotY = side == 0 ? 0f : side == 1 ? 180f : side == 2 ? 90f : -90f;   // turn local -Z (outside) to the wall's outside
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(upper ? up : lo, hall.gameObject.scene);
            Undo.RegisterCreatedObjectUndo(inst, "Window prefabs");
            inst.transform.SetParent(hall, false);
            inst.transform.localPosition = w.localPosition;
            inst.transform.localRotation = Quaternion.Euler(0f, rotY, 0f) * w.localRotation;
            inst.transform.SetSiblingIndex(w.GetSiblingIndex());
            inst.name = w.name;
            if (lit) inst.transform.Find("Glass").GetComponent<MeshRenderer>().sharedMaterial = _irLit;
            if (trim && trim.name != "IR_Stone")
                foreach (var r in inst.GetComponentsInChildren<MeshRenderer>()) if (r.name == "Sill" || r.name.StartsWith("Arch Stone")) r.sharedMaterial = trim;
            Undo.SetTransformParent(w, old, "Window prefabs");
            n++;
        }
        EditorSceneManager.MarkSceneDirty(hall.gameObject.scene);
        AssetDatabase.SaveAssets();
        return $"prefabs in {WPDir}; {n} hall windows now prefab instances (old pieces kept off under 'Old Windows (off)')";
    }

    [MenuItem("SRPG/Additions/Industrial - All Windows - Swap to RailWorksHall_Window_Upper (remodeled)")]
    public static void SwapAllWindowsMenu() { Debug.Log("[WindowPrefab] " + SwapAllWindows()); }

    /// <summary>Every window of the industrial halls (the merged pieces and the Lower prefab instances) becomes an instance
    /// of the Upper prefab (the user's remodeled window). Lit/dark glass is kept per window; old pieces go off under
    /// "Old Windows (off)" in their hall.</summary>
    public static string SwapAllWindows()
    {
        IRMaterials();
        var up = AssetDatabase.LoadAssetAtPath<GameObject>(WPDir + "/RailWorksHall_Window_Upper.prefab");
        if (!up) return "Upper prefab missing";
        var upGlass = up.transform.Find("Glass").GetComponent<MeshRenderer>().sharedMaterial;
        int n = 0; var halls = new List<string>();
        foreach (var rootName in new[] { IRRoot, LYRoot })
        {
            var root = GameObject.Find(rootName); if (!root) continue;
            var bld = root.transform.Find("Buildings"); if (!bld) continue;
            foreach (Transform hall in bld)
            {
                if (!hall.gameObject.activeSelf) continue;
                var wins = hall.Cast<Transform>().Where(c => c.name.StartsWith("Window ") && (c.GetComponent<MeshRenderer>() ||
                    PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(c.gameObject).EndsWith("RailWorksHall_Window_Lower.prefab"))).ToList();
                if (wins.Count == 0) continue;
                Transform old = hall.Find("Old Windows (off)");
                if (!old) { old = new GameObject("Old Windows (off)").transform; old.SetParent(hall, false); Undo.RegisterCreatedObjectUndo(old.gameObject, "Swap windows"); old.gameObject.SetActive(false); }
                foreach (var w in wins)
                {
                    bool merged = w.GetComponent<MeshRenderer>() != null;
                    bool lit = merged ? w.GetComponent<MeshRenderer>().sharedMaterials.Any(m => m && m.name == "IR_WindowLit")
                                      : w.Find("Glass") && w.Find("Glass").GetComponent<MeshRenderer>().sharedMaterial == _irLit;
                    Quaternion rot;
                    if (merged)
                    {
                        int side = w.name.Contains("Front") ? 0 : w.name.Contains("Back") ? 1 : w.name.Contains("West") ? 2 : 3;
                        rot = Quaternion.Euler(0f, side == 0 ? 0f : side == 1 ? 180f : side == 2 ? 90f : -90f, 0f) * w.localRotation;
                    }
                    else rot = w.localRotation;
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(up, hall.gameObject.scene);
                    Undo.RegisterCreatedObjectUndo(inst, "Swap windows");
                    inst.transform.SetParent(hall, false);
                    inst.transform.localPosition = w.localPosition; inst.transform.localRotation = rot;
                    inst.transform.SetSiblingIndex(w.GetSiblingIndex());
                    inst.name = w.name;
                    var want = lit ? _irLit : _irDark;
                    if (want != upGlass) inst.transform.Find("Glass").GetComponent<MeshRenderer>().sharedMaterial = want;
                    Undo.SetTransformParent(w, old, "Swap windows");
                    n++;
                }
                halls.Add(hall.name + " " + wins.Count);
            }
        }
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetSceneByName("Kirkestrand_Industrial"));
        return $"{n} windows now RailWorksHall_Window_Upper: " + string.Join(", ", halls);
    }
}
