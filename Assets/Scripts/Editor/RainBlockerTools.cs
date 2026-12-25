// Editor helpers for RainBlocker (2026-12-21): select roofs/buildings in the scene, then
//   SRPG/Rain/Add Rain Blocker To Selected      - a "Rain Blocker" child: trigger box from the top of the object down to
//                                                 the ground under it (or the object's own bottom if that is lower)
//   SRPG/Rain/Remove Rain Blocker From Selected - removes only those generated children
// Both are undoable; the scene is not saved.
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class RainBlockerTools
{
    const string ChildName = "Rain Blocker";

    [MenuItem("SRPG/Rain/Add Rain Blocker To Selected")]
    public static void AddToSelected()
    {
        int n = 0;
        foreach (GameObject go in Selection.gameObjects) if (Add(go) != null) n++;
        Debug.Log($"[Rain] {n} rain blocker(s) added (scene not saved)");
    }

    [MenuItem("SRPG/Rain/Add Rain Blocker To Selected", true)]
    static bool AddValidate() => Selection.gameObjects.Length > 0;

    [MenuItem("SRPG/Rain/Remove Rain Blocker From Selected")]
    public static void RemoveFromSelected()
    {
        int n = 0;
        foreach (GameObject go in Selection.gameObjects)
        {
            Transform c = go.transform.Find(ChildName);
            if (c != null && c.GetComponent<RainBlocker>() != null) { Undo.DestroyObjectImmediate(c.gameObject); n++; }
        }
        Debug.Log($"[Rain] {n} rain blocker(s) removed (scene not saved)");
    }

    public static GameObject Add(GameObject go)
    {
        if (go == null || go.scene.IsValid() == false) return null;
        Transform t = go.transform;
        // the object's renderers, as a box in its own space
        bool any = false; Vector3 mn = Vector3.zero, mx = Vector3.zero;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            Bounds lb; Transform rt = r.transform;
            var mf = r.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null) lb = mf.sharedMesh.bounds;
            else if (r is SkinnedMeshRenderer sk && sk.sharedMesh != null) lb = sk.sharedMesh.bounds;
            else continue;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = t.InverseTransformPoint(rt.TransformPoint(c));
                if (!any) { mn = mx = p; any = true; } else { mn = Vector3.Min(mn, p); mx = Vector3.Max(mx, p); }
            }
        }
        if (!any) { Debug.LogWarning("[Rain] " + go.name + " has no mesh to measure"); return null; }

        // down to the ground under the middle of it (first solid thing that is not part of the object)
        Vector3 wc = t.TransformPoint(new Vector3((mn.x + mx.x) * 0.5f, mn.y, (mn.z + mx.z) * 0.5f));
        float groundY = wc.y;
        float best = float.MaxValue;
        foreach (RaycastHit h in Physics.RaycastAll(wc + Vector3.up * 0.05f, Vector3.down, 40f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.collider.transform.IsChildOf(t)) continue;
            if (h.distance < best) { best = h.distance; groundY = h.point.y; }
        }
        float localBottom = Mathf.Min(mn.y, t.InverseTransformPoint(new Vector3(wc.x, groundY, wc.z)).y);

        Transform old = t.Find(ChildName);
        if (old != null && old.GetComponent<RainBlocker>() != null) Undo.DestroyObjectImmediate(old.gameObject);
        var g = new GameObject(ChildName);
        Undo.RegisterCreatedObjectUndo(g, "Add Rain Blocker");
        g.transform.SetParent(t, false);
        g.layer = 2;
        var box = g.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = new Vector3((mn.x + mx.x) * 0.5f, (localBottom + mx.y) * 0.5f, (mn.z + mx.z) * 0.5f);
        box.size = new Vector3(mx.x - mn.x, mx.y - localBottom, mx.z - mn.z);
        g.AddComponent<RainBlocker>();
        EditorUtility.SetDirty(go);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(go.scene);
        return g;
    }
}
