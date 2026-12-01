using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Battle maps: a TREE that covers what the player is looking at disappears, and comes back once it doesn't.
/// Added to the battle camera by CameraController. Nothing new is drawn (no performance cost).
///
/// What the player is looking at (the focus points):
///   - the selector (the yellow marker's tile, MouseSelector.MarkedTile);
///   - the unit whose turn it is;
///   - the target being aimed at (attack / skill);
///   - the movement path line (each of its tiles, with a smaller circle: 'Path Radius').
/// Test, every frame, from wherever the camera is (it can be turned): each focus point is projected on the screen
/// with a circle around it ('Screen Radius', a fraction of the screen height). A tree hides when its crown, projected
/// on the screen, touches one of those circles AND it is nearer to the camera than that point (really in front).
/// Crowns only: a tree's box is narrowed ('Crown Width') and its low trunk ignored ('Trunk Height').
/// Hysteresis: it hides after 'Hide Delay' seconds in front and comes back after 'Show Delay' seconds out, so
/// dragging the selector does not make trees blink.
///
/// How a tree hides:
///   - scene objects whose name contains one of 'Tree Names' (e.g. SM_Tree_01): their renderers keep only the shadow;
///   - trees painted on a Terrain: that one tree instance is shrunk to size 0 while hidden, on a COPY of the terrain
///     data made for this play only (the terrain asset is never changed).
/// </summary>
public class BattleTreeFader : MonoBehaviour
{
    [Tooltip("Scene objects whose name contains any of these (case does not matter) count as trees.")]
    public string[] treeNames = { "tree" };
    [Tooltip("Terrain / scene trees this far (metres) outside the battlefield are never checked.")]
    public float areaMargin = 6f;

    [Header("What must stay visible")]
    [Tooltip("Radius of the circle kept clear around each focus point, as a fraction of the screen height.")]
    [Range(0.02f, 0.5f)] public float screenRadius = 0.17f;
    [Tooltip("Height (metres above the ground) of a focus point: about a character's chest.")]
    public float focusHeight = 1.1f;
    [Tooltip("Circle kept clear around each tile of the movement path line (fraction of the screen height).")]
    [Range(0.01f, 0.3f)] public float pathRadius = 0.06f;

    [Header("Tree crowns")]
    [Tooltip("Part of the tree's width that counts (the crown's leafy middle). 1 = the whole box.")]
    [Range(0.2f, 1f)] public float crownWidth = 0.7f;
    [Tooltip("Part of the tree's height, from the ground, that never hides anything (the bare trunk).")]
    [Range(0f, 0.8f)] public float trunkHeight = 0.35f;

    [Header("No blinking")]
    public float hideDelay = 0.1f;
    public float showDelay = 0.3f;

    // a scene tree (its renderers) or a terrain tree (terrain + instance index)
    class Tree
    {
        public Renderer[] renderers; public ShadowCastingMode[] shadows;
        public Terrain terrain; public int index; public TreeInstance original;
        public Bounds crown;
        public bool hidden;
        public float timer;      // how long it has been wanting the other state
    }

    readonly List<Tree> _trees = new List<Tree>();
    readonly List<TerrainData> _clones = new List<TerrainData>();
    readonly Dictionary<Terrain, TerrainData> _copyOf = new Dictionary<Terrain, TerrainData>();
    readonly List<Vector3> _focus = new List<Vector3>();
    readonly List<float> _focusRadius = new List<float>();
    readonly Vector3[] _corners = new Vector3[8];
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
        Debug.Log($"[BattleTreeFader] {_trees.Count} tree(s) can hide when they cover the selector / turn unit / target.");
    }

    Bounds Battlefield()
    {
        var tiles = Object.FindObjectsByType<GridTile>(FindObjectsSortMode.None);
        Bounds b = new Bounds(tiles[0].WorldPosition, Vector3.zero);
        foreach (GridTile t in tiles) b.Encapsulate(t.WorldPosition);
        b.Expand(new Vector3(areaMargin * 2f, 200f, areaMargin * 2f));
        return b;
    }

    // the crown: the box narrowed around its middle, without the bare trunk at the bottom
    Bounds Crown(Vector3 min, Vector3 max, float groundY)
    {
        Vector3 c = (min + max) * 0.5f, half = (max - min) * 0.5f;
        float bottom = groundY + (max.y - groundY) * trunkHeight;
        var b = new Bounds();
        b.SetMinMax(new Vector3(c.x - half.x * crownWidth, Mathf.Max(min.y, bottom), c.z - half.z * crownWidth),
                    new Vector3(c.x + half.x * crownWidth, max.y, c.z + half.z * crownWidth));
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
                // any turn around Y: the widest side both ways
                float r = Mathf.Max(Mathf.Abs(pb.min.x), Mathf.Abs(pb.max.x), Mathf.Abs(pb.min.z), Mathf.Abs(pb.max.z)) * ti.widthScale;
                Vector3 min = new Vector3(p.x - r, p.y + pb.min.y * ti.heightScale, p.z - r);
                Vector3 max = new Vector3(p.x + r, p.y + pb.max.y * ti.heightScale, p.z + r);
                _trees.Add(new Tree { terrain = terrain, index = i, original = ti, crown = Crown(min, max, p.y) });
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
            AddSceneTree(root, root.GetComponentsInChildren<Renderer>(true));
        }
    }

    bool IsTreeName(string n)
    {
        foreach (string k in treeNames) if (!string.IsNullOrEmpty(k) && n.IndexOf(k, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return false;
    }

    void AddSceneTree(Transform root, Renderer[] rs)
    {
        var list = new List<Renderer>();
        foreach (Renderer r in rs) if (r != null && !(r is ParticleSystemRenderer)) list.Add(r);
        if (list.Count == 0) return;
        var t = new Tree { renderers = list.ToArray(), shadows = new ShadowCastingMode[list.Count] };
        Bounds all = list[0].bounds;
        for (int i = 0; i < list.Count; i++) { t.shadows[i] = list[i].shadowCastingMode; all.Encapsulate(list[i].bounds); }
        t.crown = Crown(all.min, all.max, root.position.y);
        _trees.Add(t);
    }

    // ------------------------------------------------------------------ every frame

    void LateUpdate()
    {
        if (!_ready) return;
        if (_cam == null) { _cam = GetComponentInChildren<Camera>(); if (_cam == null) _cam = Camera.main; }
        if (_cam == null) return;

        GatherFocus();

        foreach (Tree t in _trees)
        {
            bool covers = false;
            for (int i = 0; i < _focus.Count; i++) if (Covers(t, _focus[i], _focusRadius[i] * _cam.pixelHeight)) { covers = true; break; }

            // hysteresis: the wanted state must hold for a moment before it changes
            if (covers == t.hidden) { t.timer = 0f; continue; }
            t.timer += Time.deltaTime;
            if (t.timer >= (covers ? hideDelay : showDelay)) { t.timer = 0f; Show(t, !covers); }
        }
    }

    void GatherFocus()
    {
        _focus.Clear(); _focusRadius.Clear();
        Vector3 up = Vector3.up * focusHeight;
        GridTile marked = MouseSelector.Instance != null ? MouseSelector.Instance.MarkedTile : null;
        if (marked != null) AddFocus(marked.WorldPosition + up, screenRadius);
        Unit turn = TurnManager.Instance != null ? TurnManager.Instance.CurrentUnit : null;
        if (turn != null && turn.IsAlive) AddFocus(turn.transform.position + up, screenRadius);
        Unit target = UnitActionController.Instance != null ? UnitActionController.Instance.CurrentAttackTarget : null;
        if (target != null && target.IsAlive) AddFocus(target.transform.position + up, screenRadius);
        // the movement path: every tile of the line (just above the ground)
        PathRenderer path = PathRenderer.Shown;
        if (path != null)
            for (int i = 0, n = path.PointCount; i < n; i++) AddFocus(path.Point(i) + Vector3.up * 0.3f, pathRadius);
    }

    void AddFocus(Vector3 p, float radius) { _focus.Add(p); _focusRadius.Add(radius); }

    // does the tree's crown, seen from the camera, cover the circle around this point (and stand in front of it)?
    bool Covers(Tree t, Vector3 focus, float radius)
    {
        Vector3 fs = _cam.WorldToScreenPoint(focus);
        if (fs.z <= 0f) return false;                       // behind the camera

        Bounds b = t.crown;
        Vector3 mn = b.min, mx = b.max;
        _corners[0] = new Vector3(mn.x, mn.y, mn.z); _corners[1] = new Vector3(mx.x, mn.y, mn.z);
        _corners[2] = new Vector3(mn.x, mx.y, mn.z); _corners[3] = new Vector3(mx.x, mx.y, mn.z);
        _corners[4] = new Vector3(mn.x, mn.y, mx.z); _corners[5] = new Vector3(mx.x, mn.y, mx.z);
        _corners[6] = new Vector3(mn.x, mx.y, mx.z); _corners[7] = new Vector3(mx.x, mx.y, mx.z);

        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue, near = float.MaxValue;
        for (int i = 0; i < 8; i++)
        {
            Vector3 s = _cam.WorldToScreenPoint(_corners[i]);
            if (s.z <= 0f) continue;
            if (s.x < x0) x0 = s.x; if (s.x > x1) x1 = s.x;
            if (s.y < y0) y0 = s.y; if (s.y > y1) y1 = s.y;
            if (s.z < near) near = s.z;
        }
        if (near == float.MaxValue || near >= fs.z) return false;   // not in front of the point

        // the circle touches the crown's screen rectangle?
        float cx = Mathf.Clamp(fs.x, x0, x1), cy = Mathf.Clamp(fs.y, y0, y1);
        float dx = fs.x - cx, dy = fs.y - cy;
        return dx * dx + dy * dy <= radius * radius;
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
