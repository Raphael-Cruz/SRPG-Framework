using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Battle maps: a TREE standing between the battle camera and any unit disappears and comes back once nothing is
/// behind it. Added to the battle camera by CameraController. Nothing new is drawn - it costs no performance:
///   - scene objects whose name contains one of 'Tree Names' (e.g. SM_Tree_01): their renderers keep only the shadow;
///   - trees painted on a Terrain near the battlefield: that one tree instance is shrunk to size 0 while it is in the
///     way (and given its size back after). This is done on a COPY of the terrain data made for this play only:
///     the terrain asset is never changed.
/// The test uses each tree's box (no colliders needed).
/// </summary>
public class BattleTreeFader : MonoBehaviour
{
    [Tooltip("Scene objects whose name contains any of these (case does not matter) count as trees.")]
    public string[] treeNames = { "tree" };
    [Tooltip("Terrain trees this far (metres) outside the battlefield are never checked.")]
    public float areaMargin = 6f;
    [Tooltip("Height (from the feet) of the point of each unit the camera must see.")]
    public float unitHeight = 1.1f;
    [Tooltip("Grows each tree's box a little, so a tree just beside the line also hides.")]
    public float padding = 0.2f;

    // a scene tree (its renderers) or a terrain tree (terrain + instance index)
    class Tree
    {
        public Renderer[] renderers; public ShadowCastingMode[] shadows;
        public Terrain terrain; public int index; public TreeInstance original;
        public Bounds bounds; public bool hidden;
    }

    readonly List<Tree> _trees = new List<Tree>();
    readonly List<TerrainData> _clones = new List<TerrainData>();
    readonly Dictionary<Terrain, TerrainData> _copyOf = new Dictionary<Terrain, TerrainData>();
    bool _ready;
    Camera _cam;

    System.Collections.IEnumerator Start()
    {
        // the grid builds its tiles when the battle scene starts
        while (GridManager.Instance == null || Object.FindFirstObjectByType<GridTile>() == null) yield return null;
        yield return null;
        Bounds area = Battlefield();
        CollectTerrainTrees(area);
        CollectSceneTrees(area);
        _ready = true;
        Debug.Log($"[BattleTreeFader] {_trees.Count} tree(s) can hide when in front of a unit.");
    }

    Bounds Battlefield()
    {
        var tiles = Object.FindObjectsByType<GridTile>(FindObjectsSortMode.None);
        Bounds b = new Bounds(tiles[0].WorldPosition, Vector3.zero);
        foreach (GridTile t in tiles) b.Encapsulate(t.WorldPosition);
        b.Expand(new Vector3(areaMargin * 2f, 200f, areaMargin * 2f));
        return b;
    }

    // the box of each prototype at scale 1, measured once from its prefab's meshes (nothing is instantiated)
    static Bounds PrototypeBounds(GameObject prefab)
    {
        Bounds b = new Bounds(Vector3.zero, Vector3.one); bool any = false;
        foreach (MeshFilter mf in prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            Matrix4x4 m = prefab.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            Bounds mb = mf.sharedMesh.bounds;
            foreach (Vector3 c in new[] { mb.min, mb.max, new Vector3(mb.min.x, mb.min.y, mb.max.z), new Vector3(mb.max.x, mb.max.y, mb.min.z) })
            {
                Vector3 p = m.MultiplyPoint3x4(c);
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
            }
        }
        return b;
    }

    void CollectTerrainTrees(Bounds area)
    {
        foreach (Terrain terrain in Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None))
        {
            TerrainData td = terrain.terrainData;
            if (td == null || td.treeInstanceCount == 0) continue;
            var protoBounds = new Bounds[td.treePrototypes.Length];
            for (int i = 0; i < protoBounds.Length; i++)
                protoBounds[i] = td.treePrototypes[i].prefab != null ? PrototypeBounds(td.treePrototypes[i].prefab) : new Bounds(Vector3.up * 3f, new Vector3(4f, 6f, 4f));

            TreeInstance[] all = td.treeInstances;
            Vector3 origin = terrain.transform.position;
            for (int i = 0; i < all.Length; i++)
            {
                TreeInstance ti = all[i];
                Vector3 p = Vector3.Scale(ti.position, td.size) + origin;
                if (!area.Contains(new Vector3(p.x, area.center.y, p.z))) continue;
                if (ti.prototypeIndex < 0 || ti.prototypeIndex >= protoBounds.Length) continue;
                Bounds pb = protoBounds[ti.prototypeIndex];
                // any turn around Y: use the widest side both ways
                float r = Mathf.Max(Mathf.Abs(pb.min.x), Mathf.Abs(pb.max.x), Mathf.Abs(pb.min.z), Mathf.Abs(pb.max.z)) * ti.widthScale;
                var b = new Bounds();
                b.SetMinMax(new Vector3(p.x - r, p.y + pb.min.y * ti.heightScale, p.z - r), new Vector3(p.x + r, p.y + pb.max.y * ti.heightScale, p.z + r));
                b.Expand(padding * 2f);
                _trees.Add(new Tree { terrain = terrain, index = i, original = ti, bounds = b });
            }
        }
    }

    void CollectSceneTrees(Bounds area)
    {
        var seen = new HashSet<Transform>();
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            if (!IsTreeName(r.name) || !area.Intersects(r.bounds)) continue;
            // one tree = its LODGroup (all LODs and the foliage) or the renderer's parent
            LODGroup lod = r.GetComponentInParent<LODGroup>();
            Transform root = lod != null ? lod.transform : (r.transform.parent != null && IsTreeName(r.transform.parent.name) ? r.transform.parent : r.transform);
            if (!seen.Add(root)) continue;
            if (root.GetComponentInParent<Unit>() != null) continue;
            AddSceneTree(root.GetComponentsInChildren<Renderer>(true));
        }
    }

    bool IsTreeName(string n)
    {
        foreach (string k in treeNames) if (!string.IsNullOrEmpty(k) && n.IndexOf(k, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return false;
    }

    void AddSceneTree(Renderer[] rs)
    {
        var list = new List<Renderer>();
        foreach (Renderer r in rs) if (r != null && !(r is ParticleSystemRenderer)) list.Add(r);
        if (list.Count == 0) return;
        var t = new Tree { renderers = list.ToArray(), shadows = new ShadowCastingMode[list.Count] };
        t.bounds = list[0].bounds;
        for (int i = 0; i < list.Count; i++) { t.shadows[i] = list[i].shadowCastingMode; t.bounds.Encapsulate(list[i].bounds); }
        t.bounds.Expand(padding * 2f);
        _trees.Add(t);
    }

    void LateUpdate()
    {
        if (!_ready) return;
        if (_cam == null) { _cam = GetComponentInChildren<Camera>(); if (_cam == null) _cam = Camera.main; }
        if (_cam == null || UnitManager.Instance == null) return;
        Vector3 eye = _cam.transform.position;

        foreach (Tree t in _trees)
        {
            bool inFront = false;
            foreach (Unit u in UnitManager.Instance.Units)
            {
                if (u == null || !u.IsAlive || !u.gameObject.activeInHierarchy) continue;
                Vector3 target = u.transform.position + Vector3.up * unitHeight;
                if (t.bounds.Contains(target)) { inFront = true; break; }   // under its crown: seen from above, it covers the unit
                Vector3 d = target - eye;
                float dist = d.magnitude;
                if (dist < 0.1f) continue;
                if (t.bounds.IntersectRay(new Ray(eye, d / dist), out float hit) && hit < dist) { inFront = true; break; }
            }
            if (inFront != t.hidden) Show(t, !inFront);
        }
    }

    void Show(Tree t, bool visible)
    {
        t.hidden = !visible;
        if (t.terrain != null)
        {
            TerrainData td = Copy(t.terrain);
            TreeInstance ti = t.original;
            if (!visible) { ti.widthScale = 0f; ti.heightScale = 0f; }
            td.SetTreeInstance(t.index, ti);
            return;
        }
        for (int i = 0; i < t.renderers.Length; i++)
            if (t.renderers[i] != null) t.renderers[i].shadowCastingMode = visible ? t.shadows[i] : ShadowCastingMode.ShadowsOnly;
    }

    // the first time a tree of this terrain changes, the terrain gets its own copy of the data (the asset stays as it is)
    TerrainData Copy(Terrain terrain)
    {
        if (_copyOf.TryGetValue(terrain, out TerrainData c)) return c;
        TerrainData original = terrain.terrainData;
        c = Instantiate(original);
        c.name = original.name + " (battle copy)";
        _clones.Add(c);
        _copyOf[terrain] = c;
        terrain.terrainData = c;
        var tc = terrain.GetComponent<TerrainCollider>();
        if (tc != null) tc.terrainData = c;
        return c;
    }

    void OnDestroy()
    {
        foreach (TerrainData c in _clones) if (c != null) Destroy(c);
    }
}
