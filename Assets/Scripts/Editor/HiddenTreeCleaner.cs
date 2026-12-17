using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Removes terrain trees nobody can see: trees outside the Fortress Valley ring and trees buried inside rocks/cliffs.
/// Every removed tree is written to TerrainBackups/HiddenTrees_*.json first; "Restore" puts them all back.
/// </summary>
public static class HiddenTreeCleaner
{
    const string BackupDir = "TerrainBackups";
    const float RingMinX = -545f, RingMaxX = -60f, RingMinZ = -580f, RingMaxZ = 60f;
    const int TempLayer = 31;

    [System.Serializable] class Saved { public string terrain; public string dataPath; public List<TreeRec> trees = new List<TreeRec>(); }
    [System.Serializable] class TreeRec
    {
        public Vector3 position; public float widthScale, heightScale, rotation; public Color32 color, lightmapColor; public int prototypeIndex;
        public static TreeRec From(TreeInstance t) => new TreeRec { position = t.position, widthScale = t.widthScale, heightScale = t.heightScale, rotation = t.rotation, color = t.color, lightmapColor = t.lightmapColor, prototypeIndex = t.prototypeIndex };
        public TreeInstance To() => new TreeInstance { position = position, widthScale = widthScale, heightScale = heightScale, rotation = rotation, color = color, lightmapColor = lightmapColor, prototypeIndex = prototypeIndex };
    }
    [System.Serializable] class SavedFile { public List<Saved> terrains = new List<Saved>(); }

    [MenuItem("SRPG/Performance/Remove Hidden Terrain Trees")]
    public static void RemoveMenu() { Debug.Log(Remove()); }

    [MenuItem("SRPG/Performance/Restore Hidden Terrain Trees (Undo)")]
    public static void RestoreMenu() { Debug.Log(Restore()); }

    public static string Remove()
    {
        var temp = BuildRockColliders();
        bool bf = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = true;
        var file = new SavedFile(); int outRing = 0, buried = 0;
        try
        {
            foreach (var t in Object.FindObjectsByType<Terrain>(FindObjectsInactive.Exclude))
            {
                var d = t.terrainData; var all = d.treeInstances; var keep = new List<TreeInstance>(all.Length);
                var saved = new Saved { terrain = t.name, dataPath = AssetDatabase.GetAssetPath(d) };
                foreach (var ti in all)
                {
                    Vector3 p = Vector3.Scale(ti.position, d.size) + t.transform.position;
                    bool outside = p.x < RingMinX || p.x > RingMaxX || p.z < RingMinZ || p.z > RingMaxZ;
                    bool inRock = !outside && Inside(p + Vector3.up) && Inside(p + Vector3.up * 8f * ti.heightScale);
                    if (outside || inRock) { saved.trees.Add(TreeRec.From(ti)); if (outside) outRing++; else buried++; }
                    else keep.Add(ti);
                }
                if (saved.trees.Count == 0) continue;
                file.terrains.Add(saved);
                Undo.RegisterCompleteObjectUndo(d, "Remove hidden trees");
                d.SetTreeInstances(keep.ToArray(), true);
                EditorUtility.SetDirty(d);
            }
        }
        finally { Physics.queriesHitBackfaces = bf; foreach (var g in temp) Object.DestroyImmediate(g); }
        if (file.terrains.Count == 0) return "Hidden trees: none found";
        Directory.CreateDirectory(BackupDir);
        string path = Path.Combine(BackupDir, "HiddenTrees_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".json");
        File.WriteAllText(path, JsonUtility.ToJson(file));
        AssetDatabase.SaveAssets();
        return "Hidden trees removed: " + outRing + " outside the ring, " + buried + " inside rocks. Backup " + path;
    }

    public static string Restore()
    {
        if (!Directory.Exists(BackupDir)) return "No backups";
        var files = Directory.GetFiles(BackupDir, "HiddenTrees_*.json"); if (files.Length == 0) return "No backups";
        int n = 0;
        foreach (var f in files)
        {
            var file = JsonUtility.FromJson<SavedFile>(File.ReadAllText(f));
            foreach (var s in file.terrains)
            {
                var d = AssetDatabase.LoadAssetAtPath<TerrainData>(s.dataPath); if (!d) continue;
                Undo.RegisterCompleteObjectUndo(d, "Restore hidden trees");
                var list = new List<TreeInstance>(d.treeInstances); foreach (var r in s.trees) list.Add(r.To());
                d.SetTreeInstances(list.ToArray(), true); EditorUtility.SetDirty(d); n += s.trees.Count;
            }
            File.Move(f, f + ".restored");
        }
        AssetDatabase.SaveAssets();
        return "Restored " + n + " trees";
    }

    static readonly RaycastHit[] Hits = new RaycastHit[64];
    static readonly Vector3[] Sides = { Vector3.left, Vector3.right, Vector3.forward, Vector3.back };

    // a point is inside a rock when rays up and down cross an odd number of rock faces and at least 3 of 4 sideways rays do too
    static bool Inside(Vector3 p)
    {
        int mask = 1 << TempLayer;
        if (Physics.RaycastNonAlloc(p, Vector3.up, Hits, 400f, mask) % 2 == 0) return false;
        if (Physics.RaycastNonAlloc(p, Vector3.down, Hits, 400f, mask) % 2 == 0) return false;
        int s = 0; foreach (var dir in Sides) if (Physics.RaycastNonAlloc(p, dir, Hits, 200f, mask) % 2 == 1) s++;
        return s >= 3;
    }

    static List<GameObject> BuildRockColliders()
    {
        var temp = new List<GameObject>();
        for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
            foreach (var g in UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).GetRootGameObjects())
            {
                if (!g.activeInHierarchy || !(g.name.Contains("Rock") || g.name == "Fortress Valley")) continue;
                foreach (var mf in g.GetComponentsInChildren<MeshFilter>())
                {
                    var mr = mf.GetComponent<MeshRenderer>(); if (!mf.sharedMesh || !mr || !mr.enabled) continue;
                    var go = new GameObject("_tmpRockCol") { hideFlags = HideFlags.HideAndDontSave, layer = TempLayer };
                    go.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation);
                    go.transform.localScale = mf.transform.lossyScale;
                    go.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh; temp.Add(go);
                }
            }
        Physics.SyncTransforms();
        return temp;
    }
}
