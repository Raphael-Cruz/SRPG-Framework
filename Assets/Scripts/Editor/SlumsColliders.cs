using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// SRPG/Additions/Add Slums Colliders: the slums shacks (metal sheets, walls, windows, doors, the upper floors added
/// on the jetties) and the Fortress Valley rocks had no colliders - the player walked into them.
/// The cheapest way that still blocks: ONE static BoxCollider per piece, on the piece itself, sized to its mesh (no
/// MeshCollider, no Rigidbody). Only pieces the player can reach (their bottom within reachHeight of the ground) get
/// one; LOD1+ renderers are skipped (the LOD0 piece carries it). The rocks get a MeshCollider with their own mesh
/// (a box would block too much around a rock's shape; there are only a few different rock meshes, so PhysX cooks
/// each once and it costs almost nothing).
/// Pieces that already have a collider are left alone. Undo removes everything it added.
/// </summary>
public static class SlumsColliders
{
    static readonly string[] BoxGroups =
    {
        "Slums West Side (Abandoned District)/Metals",
        "Slums West Side (Abandoned District)/WindowsAndWalls",
        "Slums West Side (Abandoned District)/Doors",
        "Slums West Side (Abandoned District)/CartonGarbages",
        "Slums Additions - Upper Floors",
    };
    static readonly string[] RockGroups = { "Fortress Valley/Cliffs" };

    const float ReachHeight = 2.0f;   // bottom of the piece at most this far above the ground
    const float MinThickness = 0.12f; // flat planes (window glass, sheets) get at least this thickness

    [MenuItem("SRPG/Additions/Add Slums Colliders")]
    public static void Add()
    {
        Undo.SetCurrentGroupName("Add Slums Colliders");
        int group = Undo.GetCurrentGroup();
        int boxes = 0, rocks = 0, skippedHigh = 0;

        foreach (string path in BoxGroups)
        {
            Transform root = Find(path);
            if (root == null) { Debug.LogWarning("[SlumsColliders] not found: " + path); continue; }
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!Wanted(r)) continue;
                if (!Reachable(r.bounds)) { skippedHigh++; continue; }
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var box = Undo.AddComponent<BoxCollider>(r.gameObject);
                Bounds b = mf.sharedMesh.bounds;
                Vector3 s = b.size, ls = r.transform.lossyScale;
                for (int i = 0; i < 3; i++)
                {
                    float scale = Mathf.Max(0.0001f, Mathf.Abs(ls[i]));
                    if (s[i] * scale < MinThickness) s[i] = MinThickness / scale;
                }
                box.center = b.center; box.size = s;
                boxes++;
            }
        }

        foreach (string path in RockGroups)
        {
            Transform root = Find(path);
            if (root == null) { Debug.LogWarning("[SlumsColliders] not found: " + path); continue; }
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!Wanted(r)) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var mc = Undo.AddComponent<MeshCollider>(r.gameObject);
                mc.sharedMesh = mf.sharedMesh;
                rocks++;
            }
        }

        Undo.CollapseUndoOperations(group);
        if (boxes + rocks > 0) UnityEditor.SceneManagement.EditorSceneManager.MarkAllScenesDirty();
        Debug.Log($"[SlumsColliders] {boxes} box colliders, {rocks} rock mesh colliders added ({skippedHigh} pieces out of reach skipped). Undo removes them.");
    }

    // a piece without a collider of its own, not a higher LOD, big enough to bump into
    static bool Wanted(MeshRenderer r)
    {
        if (r.GetComponent<Collider>() != null) return false;
        if (r.GetComponentInParent<Collider>() != null && r.GetComponentInParent<Collider>().transform != r.transform)
        {
            // a parent already blocks for this piece (a prefab with its own collider)
            if (!r.GetComponentInParent<Collider>().isTrigger) return false;
        }
        var lod = r.GetComponentInParent<LODGroup>();
        if (lod != null)
        {
            LOD[] lods = lod.GetLODs();
            if (lods.Length > 0)
            {
                bool inLod0 = false;
                foreach (Renderer x in lods[0].renderers) if (x == r) { inLod0 = true; break; }
                bool inAny = false;
                foreach (LOD l in lods) foreach (Renderer x in l.renderers) if (x == r) inAny = true;
                if (inAny && !inLod0) return false;
            }
        }
        Bounds b = r.bounds;
        if (b.size.y < 0.35f) return false;                                   // flat things on the floor
        if (b.size.x < 0.25f && b.size.z < 0.25f) return false;               // thin poles, wires
        return true;
    }

    static bool Reachable(Bounds b)
    {
        float ground = float.NegativeInfinity;
        foreach (Terrain t in Terrain.activeTerrains)
        {
            Vector3 p = t.transform.position, s = t.terrainData.size;
            if (b.center.x < p.x || b.center.z < p.z || b.center.x > p.x + s.x || b.center.z > p.z + s.z) continue;
            ground = Mathf.Max(ground, t.SampleHeight(b.center) + p.y);
        }
        // a deck / floor under it (jetties): the highest collider just below its bottom
        if (Physics.Raycast(new Vector3(b.center.x, b.min.y + 0.3f, b.center.z), Vector3.down, out RaycastHit hit, 8f, ~0, QueryTriggerInteraction.Ignore))
            ground = Mathf.Max(ground, hit.point.y);
        if (float.IsNegativeInfinity(ground)) return true;
        return b.min.y - ground < ReachHeight;
    }

    static Transform Find(string path)
    {
        string[] parts = path.Split('/');
        foreach (GameObject go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (go.name != parts[0]) continue;
            Transform t = go.transform;
            for (int i = 1; i < parts.Length && t != null; i++) t = t.Find(parts[i]);
            if (t != null) return t;
        }
        for (int s = 0; s < UnityEngine.SceneManagement.SceneManager.sceneCount; s++)
            foreach (GameObject go in UnityEngine.SceneManagement.SceneManager.GetSceneAt(s).GetRootGameObjects())
            {
                if (go.name != parts[0]) continue;
                Transform t = go.transform;
                for (int i = 1; i < parts.Length && t != null; i++) t = t.Find(parts[i]);
                if (t != null) return t;
            }
        return null;
    }
}
