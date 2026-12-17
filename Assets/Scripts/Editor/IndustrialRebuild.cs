// Industrial district rebuild (2026-12-15), after the user's reimagined reference renders of Kirkestrand_Industrial:
// brick halls with slate roofs, a row of glowing furnace mouths, tall brick chimneys with smoke, pipes carried on steel
// portal gantries between REAL endpoints (wall to wall), brick yard walls with pillars, cobbles, and pines / bushes /
// rocks planted inside the works. Built from kit meshes (Steampunk factory H-beams + pipes) and generated brick/slate.
//
// Everything is undoable:
//  - all new objects live under the root "Industrial Rebuild (Kitbash)" in Kirkestrand_Industrial;
//  - Meshy pieces are NOT switched off as objects (scene doors and scripts sit on some of them): only their renderers
//    (and, for the 4 big buildings, their colliders) are disabled; the list is saved in TerrainBackups/IndustrialRebuild_hidden.json;
//  - trees/bushes go into the terrain's tree list, cobbles into its paint: both are backed up first;
//  - "Remove" switches the root off, turns every hidden Meshy back on and restores trees + paint.
// The Meshy pieces left on purpose (no kit replacement yet): the river houses, the archway gate and bridge, the
// locomotive, the garbage piles, the bell tower keep.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static partial class JernboroughBuilder
{
    const string IRRoot = "Industrial Rebuild (Kitbash)";
    const string IRDir = "Assets/Art/IndustrialRebuild";
    const string IRHiddenJson = "TerrainBackups/IndustrialRebuild_hidden.json";
    const string IRTreesJson = "TerrainBackups/IndustrialRebuild_trees.json";
    const string IRAlphaPrefix = "TerrainBackups/IndustrialRebuild_alpha_";
    const string KitP = "Assets/LeartesStudios/Art/Prefabs/";

    static Material _irBrick, _irBrickDark, _irStone, _irSlate, _irGlass, _irLit, _irDark, _irGlow, _irIron, _irWood;
    static System.Random _irRnd;
    static readonly List<Bounds> _irBuildings = new List<Bounds>();
    static List<Vector3> _irAvoid;

    [MenuItem("SRPG/Additions/Industrial - Rebuild (Kitbash) - Build")]
    public static void IndustrialBuildMenu() { Debug.Log("[IndustrialRebuild] " + BuildIndustrial()); }

    [MenuItem("SRPG/Additions/Industrial - Rebuild (Kitbash) - Remove (Meshy back)")]
    public static void IndustrialRemoveMenu() { Debug.Log("[IndustrialRebuild] " + RemoveIndustrial()); }

    // =====================================================================================================  build

    public static string BuildIndustrial()
    {
        Scene sc = SceneManager.GetSceneByName("Kirkestrand_Industrial");
        if (!sc.isLoaded) return "Kirkestrand_Industrial is not loaded";
        _irRnd = new System.Random(1215);
        _irBuildings.Clear();
        IRMaterials();
        if (!_smoke) _smoke = SmokeMaterial();
        Directory.CreateDirectory(IRDir + "/Meshes");

        foreach (GameObject r in sc.GetRootGameObjects())
            if (r.name == IRRoot) Undo.DestroyObjectImmediate(r);
        // our generated meshes are rebuilt from scratch (the old root that used them is gone)
        if (AssetDatabase.IsValidFolder(IRDir + "/Meshes")) AssetDatabase.DeleteAsset(IRDir + "/Meshes");
        Directory.CreateDirectory(IRDir + "/Meshes"); AssetDatabase.Refresh();
        var rootGo = new GameObject(IRRoot);
        SceneManager.MoveGameObjectToScene(rootGo, sc);
        Undo.RegisterCreatedObjectUndo(rootGo, "Industrial Rebuild");
        Transform root = rootGo.transform;

        _irAvoid = new List<Vector3>();
        foreach (var a in Object.FindObjectsByType<Animator>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (a.gameObject.scene == sc && a.GetComponentInChildren<SkinnedMeshRenderer>() != null) _irAvoid.Add(a.transform.position);
        foreach (var d in Object.FindObjectsByType<SceneDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (d.gameObject.scene == sc) _irAvoid.Add(d.transform.position);

        var log = new System.Text.StringBuilder();
        log.Append(HideMeshy(sc)).Append("; ");
        Transform yard = Group(root, "Brick Yard Walls");
        log.Append(ReplaceWalls(sc, yard)).Append("; ");
        log.Append(CanalStone(sc, root)).Append("; ");

        Transform b = Group(root, "Buildings");
        // furnace hall: the long brick hall on the plateau, its front a row of glowing furnace mouths (the user's pipes
        // along the old front at z -261.6 stay in front of the new wall)
        Hall(b, "Furnace Hall", new Vector3(-241.5f, 7f, -247.0f), 58f, 27.8f, 9f, 2, 0f, new HallOpt
        {
            rise = 3.6f, monitor = true, mouthsFront = 7, litWindows = 0.35f, plinthDown = 1f,
        });
        foreach (float x in new[] { -262f, -241f, -221f }) Chimney(b, new Vector3(x, 0f, -228.5f), 1.35f, 24f, true);

        // boiler house (east): steep slate roof, square stacks on the ridge, a glowing doorway towards the plaza
        Hall(b, "Boiler House", new Vector3(-197.5f, 7f, -248.5f), 22f, 21f, 11f, 1, 90f, new HallOpt
        {
            rise = 6.5f, endDoorGlow = true, litWindows = 0.3f, stacks = 4, plinthDown = 1f,
        });

        // machine works (lower yard, where the Meshy armory stood) + its tanks and stack
        Hall(b, "Machine Works", new Vector3(-213f, 3.5f, -283.75f), 16f, 15.5f, 9.5f, 1, 0f, new HallOpt
        {
            rise = 4.5f, frontDoor = true, litWindows = 0.3f, plinthDown = 1.5f,
        });
        Chimney(b, new Vector3(-208f, 0f, -279f), 1.0f, 21f, true);
        IRPlaceOn(KitP + "SM_Machinery_06.prefab", b, new Vector3(-202.2f, 0f, -281.0f), 0f, Vector3.one * 1.1f, true);
        IRPlaceOn(KitP + "SM_Machinery_06.prefab", b, new Vector3(-202.2f, 0f, -286.0f), 40f, Vector3.one * 1.1f, true);

        // engine shed (lower yard west, where the Meshy rail workshop stood): twin glazed roofs, door on the east wall
        // where the scene door (C) stands
        Hall(b, "Engine Shed", new Vector3(-260.25f, 3.5f, -283.0f), 21.5f, 19f, 8f, 2, 0f, new HallOpt
        {
            rise = 2.8f, monitor = true, glassRoof = true, eastDoorZ = 0f, litWindows = 0.25f, plinthDown = 3.5f,
        });
        log.Append("4 buildings; ");

        log.Append(Pipes(Group(root, "Pipes and Gantries"))).Append("; ");
        log.Append(Nature(sc, Group(root, "Nature (rocks)"))).Append("; ");
        log.Append(PaintCobbles()).Append("; ");

        EditorSceneManager.MarkSceneDirty(sc);
        AssetDatabase.SaveAssets();
        log.Append(NpcCheck(sc, root));
        log.Append(LYReapplyOff(sc));   // the lower yard rebuild replaces the engine shed / machine works: keep them off
        return log.ToString();
    }

    // =====================================================================================================  materials

    static void IRMaterials()
    {
        Directory.CreateDirectory(IRDir + "/Materials");
        _irBrick = IRMat("IR_Brick", "T_BrickWall01a_B", new Color(0.82f, 0.62f, 0.54f), 0.12f);
        _irBrickDark = IRMat("IR_BrickDark", "T_BrickWall01a_B", new Color(0.5f, 0.4f, 0.37f), 0.12f);
        _irStone = IRMat("IR_Stone", "T_Concrete_B", new Color(0.56f, 0.53f, 0.5f), 0.15f);
        _irSlate = IRMat("IR_Slate", "T_Roof_01_Albedo", new Color(0.56f, 0.62f, 0.72f), 0.32f);
        _irIron = IRMat("IR_Iron", "T_Metal_02_BC", new Color(0.24f, 0.23f, 0.23f), 0.4f, 0.7f);
        _irWood = IRMat("IR_DoorWood", "T_WoodenPlank_BC", new Color(0.42f, 0.34f, 0.28f), 0.2f);
        _irDark = IRMat("IR_WindowDark", null, new Color(0.07f, 0.08f, 0.09f), 0.85f);
        _irGlass = IRMat("IR_GlassRoof", null, new Color(0.32f, 0.42f, 0.52f, 0.72f), 0.9f, 0f, true);
        _irLit = IRMat("IR_WindowLit", null, new Color(0.35f, 0.25f, 0.15f), 0.6f, 0f, false, new Color(1f, 0.62f, 0.3f) * 0.7f);
        _irGlow = IRMat("IR_FurnaceGlow", null, new Color(0.2f, 0.06f, 0.02f), 0.2f, 0f, false, new Color(1f, 0.28f, 0.05f) * 1.4f);
    }

    static Material IRMat(string name, string tex, Color tint, float smooth, float metal = 0f, bool transparent = false, Color? emission = null)
    {
        string path = IRDir + "/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;   // made once: yours to tweak
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        AssetDatabase.CreateAsset(m, path);
        Texture2D t = string.IsNullOrEmpty(tex) ? null : FindTex(tex);
        m.SetTexture("_BaseMap", t); m.SetColor("_BaseColor", tint);
        m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
        Texture2D n = t != null ? FindNormal(tex) : null;
        if (n != null) { m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP"); }
        if (transparent)
        {
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f); m.renderQueue = (int)RenderQueue.Transparent;
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent");
        }
        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission.Value);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    static GameObject IRVis(Transform parent, string name, MB mb, Material mat, string meshName, bool collide = false)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Mesh m = mb.ToMesh(meshName);
        string path = IRDir + "/Meshes/" + meshName + ".asset";
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        // a fresh asset each build (copying into the old mesh leaves the GPU Resident Drawer showing the old shape)
        if (old != null) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(m, path);
        go.AddComponent<MeshFilter>().sharedMesh = m;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        if (collide) go.AddComponent<MeshCollider>().sharedMesh = m;
        go.isStatic = true;
        return go;
    }

    // =====================================================================================================  hide the Meshy

    [System.Serializable] class HiddenRec { public string path; public bool collider; }
    [System.Serializable] class HiddenList { public List<HiddenRec> items = new List<HiddenRec>(); }

    static string PathOf(Transform t) { string p = t.name; for (var q = t.parent; q != null; q = q.parent) p = q.name + "/" + p; return p; }

    static bool IsMeshy(Renderer r)
    {
        var mf = r.GetComponent<MeshFilter>();
        return mf && mf.sharedMesh && (AssetDatabase.GetAssetPath(mf.sharedMesh).Contains("Meshy") || mf.sharedMesh.name.Contains("Meshy"));
    }

    static string MeshyFile(Renderer r) => Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(r.GetComponent<MeshFilter>().sharedMesh));

    static string HideMeshy(Scene sc)
    {
        var list = File.Exists(IRHiddenJson) ? JsonUtility.FromJson<HiddenList>(File.ReadAllText(IRHiddenJson)) : new HiddenList();
        var known = new HashSet<string>(list.items.Select(i => i.path));
        int n = 0;
        foreach (GameObject g in sc.GetRootGameObjects())
        {
            if (g.name == IRRoot || !g.activeSelf) continue;
            foreach (var r in g.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!IsMeshy(r)) continue;
                string f = MeshyFile(r);
                bool building = f == "forgery" || f == "forgery2" || f == "Armory" || f == "rail_workshop";
                bool wall = f.Contains("Riveted_Stone_Wall") || (f.Contains("Midnight_Stone_Wall") && PathOf(r.transform).Contains("TransitionDoor"));
                if (!building && !wall) continue;
                string p = PathOf(r.transform);
                if (!known.Contains(p)) { list.items.Add(new HiddenRec { path = p, collider = true }); known.Add(p); }
                else foreach (var it in list.items) if (it.path == p) it.collider = true;
                Undo.RecordObject(r, "Hide Meshy"); r.enabled = false;
                foreach (var c in r.GetComponents<Collider>()) { Undo.RecordObject(c, "Hide Meshy"); c.enabled = false; }
                n++;
            }
        }
        Directory.CreateDirectory("TerrainBackups");
        File.WriteAllText(IRHiddenJson, JsonUtility.ToJson(list, true));
        return n + " Meshy pieces hidden (renderers off, objects kept)";
    }

    public static string RemoveIndustrial()
    {
        Scene sc = SceneManager.GetSceneByName("Kirkestrand_Industrial");
        if (!sc.isLoaded) return "Kirkestrand_Industrial is not loaded";
        int back = 0;
        if (File.Exists(IRHiddenJson))
        {
            var list = JsonUtility.FromJson<HiddenList>(File.ReadAllText(IRHiddenJson));
            var byPath = new Dictionary<string, MeshRenderer>();
            foreach (GameObject g in sc.GetRootGameObjects())
                foreach (var r in g.GetComponentsInChildren<MeshRenderer>(true)) byPath[PathOf(r.transform)] = r;
            foreach (var it in list.items)
            {
                if (!byPath.TryGetValue(it.path, out var r)) continue;
                Undo.RecordObject(r, "Meshy back"); r.enabled = true;
                if (it.collider) foreach (var c in r.GetComponents<Collider>()) { Undo.RecordObject(c, "Meshy back"); c.enabled = true; }
                back++;
            }
        }
        foreach (GameObject g in sc.GetRootGameObjects())
            if (g.name == IRRoot) { Undo.RecordObject(g, "Remove"); g.SetActive(false); }
        string trees = RestoreTrees(), paint = RestoreCobbles();
        EditorSceneManager.MarkSceneDirty(sc);
        return $"root switched off, {back} Meshy pieces shown again; {trees}; {paint}";
    }

    [MenuItem("SRPG/Additions/Industrial - Canal Walls (brick_wall_1 Lime) - Rebuild Only These")]
    public static void CanalStoneMenu()
    {
        Scene sc = SceneManager.GetSceneByName("Kirkestrand_Industrial");
        Transform root = null;
        foreach (GameObject r in sc.GetRootGameObjects()) if (r.name == IRRoot) root = r.transform;
        if (root == null) { Debug.LogWarning("[IndustrialRebuild] build the industrial rebuild first"); return; }
        IRMaterials();
        Debug.Log("[IndustrialRebuild] " + CanalStone(sc, root));
        EditorSceneManager.MarkSceneDirty(sc);
    }

    const string CanalBrickPrefab = "Assets/Old Sea Port/prefabs/brick_wall_1.prefab";
    const string CanalLimeTex = IRDir + "/Textures/Brick_wall_1_Lime.png";
    const float CanalWater = 1.7f;   // below this the wall is under the canal water: not built

    static Material CanalLimeMaterial()
    {
        string path = IRDir + "/Materials/IR_CanalBrick_Lime.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(CanalLimeTex);
        m.SetTexture("_BaseMap", tex); m.SetTexture("_MainTex", tex);
        m.SetColor("_BaseColor", new Color(0.9f, 1f, 0.84f));   // a touch more lime than the texture alone (dusk light eats it)
        var n = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Old Sea Port/textures/Brick_wall_normal.png");
        if (n) { m.SetTexture("_BumpMap", n); m.SetFloat("_BumpScale", 0.8f); m.EnableKeyword("_NORMALMAP"); }
        var ao = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Old Sea Port/textures/Brick_Wall_Occlusion.png");
        if (ao) { m.SetTexture("_OcclusionMap", ao); m.SetFloat("_OcclusionStrength", 0.7f); m.EnableKeyword("_OCCLUSIONMAP"); }
        m.SetFloat("_Smoothness", 0.18f); m.SetFloat("_Metallic", 0f);
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>The canal embankment in brick_wall_1 (Old Sea Port) with a lime-green copy of its texture: one "Canal Wall"
    /// per Meshy canal piece, its brick_wall_1 prefab instances as children. Only retaining walls are built: from the
    /// water line up to the quay ground (no low walls standing above the quay). Replaces only "Canal Walls (Stone)".</summary>
    static string CanalStone(Scene sc, Transform root)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(CanalBrickPrefab);
        if (!pf || !AssetDatabase.LoadAssetAtPath<Texture2D>(CanalLimeTex)) return "brick_wall_1 prefab / lime texture missing";
        Material lime = CanalLimeMaterial();
        Transform yard = root.Find("Brick Yard Walls") ?? Group(root, "Brick Yard Walls");
        var oldBrick = yard.Find("Canal Walls");
        if (oldBrick) { Undo.RecordObject(oldBrick.gameObject, "Canal wall"); oldBrick.gameObject.SetActive(false); oldBrick.name = "Canal Walls (brick, old - off)"; }
        var prev = yard.Find("Canal Walls (Stone)");
        if (prev) Undo.DestroyObjectImmediate(prev.gameObject);
        var g = Group(yard, "Canal Walls (Stone)");
        Undo.RegisterCreatedObjectUndo(g.gameObject, "Canal wall");
        const float PL = 5.04f, PH = 3.02f, PX0 = 0.52f;   // prefab: 5.04 long towards -X from +0.52, 3.02 tall, 1.04 thick
        int segs = 0, walls = 0, skipped = 0;
        foreach (GameObject top in sc.GetRootGameObjects())
        {
            if (top.name == IRRoot || !top.activeSelf) continue;
            foreach (var r in top.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!IsMeshy(r) || !PathOf(r.transform).Contains("/Canal/") || !MeshyFile(r).Contains("Riveted_Stone_Wall")) continue;
                Undo.RecordObject(r, "Canal wall"); r.enabled = false;
                foreach (var c0 in r.GetComponents<Collider>()) { Undo.RecordObject(c0, "Canal wall"); c0.enabled = false; }
                RecordHidden(PathOf(r.transform));
                Mesh m = r.GetComponent<MeshFilter>().sharedMesh;
                Matrix4x4 M = r.transform.localToWorldMatrix;
                Vector3 c = M.MultiplyPoint3x4(m.bounds.center);
                Vector3[] axes = { M.MultiplyVector(new Vector3(m.bounds.size.x, 0, 0)), M.MultiplyVector(new Vector3(0, m.bounds.size.y, 0)), M.MultiplyVector(new Vector3(0, 0, m.bounds.size.z)) };
                int up = 0; for (int i = 1; i < 3; i++) if (Mathf.Abs(axes[i].normalized.y) > Mathf.Abs(axes[up].normalized.y)) up = i;
                Vector3 a1 = axes[(up + 1) % 3], a2 = axes[(up + 2) % 3];
                Vector3 len = a1.magnitude >= a2.magnitude ? a1 : a2; len.y = 0f;
                float L = len.magnitude, H = Mathf.Abs(axes[up].y);
                Vector3 dir = len.normalized, nrm = Vector3.Cross(Vector3.up, dir);
                // the quay ground beside the wall (higher side); the wall stops there
                float land = Mathf.Max(GroundY(c.x + nrm.x * 1.6f, c.z + nrm.z * 1.6f, -99f), GroundY(c.x - nrm.x * 1.6f, c.z - nrm.z * 1.6f, -99f));
                float y0 = Mathf.Max(c.y - H * 0.5f, CanalWater - 0.3f);
                float y1 = Mathf.Min(c.y + H * 0.5f, land + 0.15f);
                if (L < 0.3f || y1 - y0 < 0.5f) { skipped++; continue; }   // nothing to retain: a low wall on the quay - not rebuilt
                Vector3 start = new Vector3(c.x, y0, c.z) - dir * (L * 0.5f);
                var seg = new GameObject("Canal Wall");
                seg.transform.SetParent(g, false);
                seg.transform.position = start;
                seg.transform.rotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, dir), Vector3.up);   // local -X runs along the wall like the prefab
                seg.isStatic = true;
                int nx = Mathf.Max(1, Mathf.RoundToInt(L / PL)), ny = Mathf.Max(1, Mathf.RoundToInt((y1 - y0) / (PH * 1.2f)));
                float sx = L / (nx * PL), sy = (y1 - y0) / (ny * PH);
                for (int iy = 0; iy < ny; iy++)
                    for (int ix = 0; ix < nx; ix++)
                    {
                        var w = (GameObject)PrefabUtility.InstantiatePrefab(pf, sc);
                        w.transform.SetParent(seg.transform, false);
                        w.transform.localPosition = new Vector3(-(PX0 + ix * PL) * sx, iy * PH * sy, 0f);
                        w.transform.localRotation = Quaternion.identity;
                        w.transform.localScale = new Vector3(sx, sy, 1f);
                        foreach (var wr in w.GetComponentsInChildren<MeshRenderer>(true)) wr.sharedMaterials = Enumerable.Repeat(lime, wr.sharedMaterials.Length).ToArray();
                        foreach (var t2 in w.GetComponentsInChildren<Transform>(true)) t2.gameObject.isStatic = true;
                        walls++;
                    }
                segs++;
            }
        }
        return $"canal: {segs} brick_wall_1 sections ({walls} walls, lime material), {skipped} low walls above the quay left out";
    }

    static void RecordHidden(string path)
    {
        var list = File.Exists(IRHiddenJson) ? JsonUtility.FromJson<HiddenList>(File.ReadAllText(IRHiddenJson)) : new HiddenList();
        var it = list.items.FirstOrDefault(i => i.path == path);
        if (it == null) list.items.Add(new HiddenRec { path = path, collider = true }); else it.collider = true;
        Directory.CreateDirectory("TerrainBackups");
        File.WriteAllText(IRHiddenJson, JsonUtility.ToJson(list, true));
    }

    // =====================================================================================================  yard walls

    static string ReplaceWalls(Scene sc, Transform g)
    {
        // every Meshy wall piece becomes a brick wall of the same box, with a stone coping and brick pillars at its ends.
        // Each piece has its own box collider; the Meshy wall colliders are switched off (Remove turns them back on).
        var segG = Group(g, "Wall Segments"); var pilG = Group(g, "Pillars"); var canG = Group(g, "Canal Walls");
        var pillars = new HashSet<Vector2Int>();
        int n = 0;
        foreach (GameObject root in sc.GetRootGameObjects())
        {
            if (root.name == IRRoot || !root.activeSelf) continue;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!IsMeshy(r)) continue;
                string f = MeshyFile(r);
                bool canal = PathOf(r.transform).Contains("/Canal");
                if (PathOf(r.transform).Contains("/Canal/")) continue;   // the canal gets the Kirkestrand stone wall (CanalStone)
                if (!(f.Contains("Riveted_Stone_Wall") || (f.Contains("Midnight_Stone_Wall") && PathOf(r.transform).Contains("TransitionDoor")))) continue;
                Mesh m = r.GetComponent<MeshFilter>().sharedMesh;
                Matrix4x4 M = r.transform.localToWorldMatrix;
                Vector3 c = M.MultiplyPoint3x4(m.bounds.center);
                Vector3 ax = M.MultiplyVector(new Vector3(m.bounds.size.x, 0, 0)), ay = M.MultiplyVector(new Vector3(0, m.bounds.size.y, 0)), az = M.MultiplyVector(new Vector3(0, 0, m.bounds.size.z));
                // the wall's height is the most vertical axis; its length the longer of the other two
                Vector3[] axes = { ax, ay, az };
                int up = 0; for (int i = 1; i < 3; i++) if (Mathf.Abs(axes[i].normalized.y) > Mathf.Abs(axes[up].normalized.y)) up = i;
                Vector3 a1 = axes[(up + 1) % 3], a2 = axes[(up + 2) % 3];
                Vector3 len = a1.magnitude >= a2.magnitude ? a1 : a2, thick = a1.magnitude >= a2.magnitude ? a2 : a1;
                len.y = 0f;
                float L = len.magnitude, T = Mathf.Clamp(thick.magnitude, 0.45f, 1.2f), H = Mathf.Abs(axes[up].y);
                if (L < 0.3f || H < 0.3f) continue;
                Quaternion q = Quaternion.LookRotation(Vector3.Cross(len.normalized, Vector3.up), Vector3.up);   // local x = along the wall
                float bottom = c.y - H * 0.5f;
                // each segment its own object: pivot at its foot centre, rotated along the wall (local X = along)
                var seg = new Piece { go = new GameObject(canal ? "Canal Wall" : "Wall Segment"), pivot = Vector3.zero, collide = true };
                seg.go.transform.SetParent(canal ? canG : segG, false);
                seg.go.transform.position = new Vector3(c.x, bottom, c.z); seg.go.transform.rotation = q; seg.go.isStatic = true;
                (canal ? seg.dark : seg.brick).Box(new Vector3(0f, H * 0.5f, 0f), new Vector3(L, H, T));
                seg.stone.Box(new Vector3(0f, H + 0.09f, 0f), new Vector3(L + 0.1f, 0.18f, T + 0.16f));
                BuildPiece(seg, "YardWalls");
                if (!canal)
                    foreach (float s in new[] { -0.5f, 0.5f })
                    {
                        Vector3 e = c + len * s;
                        var key = new Vector2Int(Mathf.RoundToInt(e.x * 1.5f), Mathf.RoundToInt(e.z * 1.5f));
                        if (!pillars.Add(key)) continue;
                        var pil = new Piece { go = new GameObject("Pillar"), pivot = Vector3.zero, collide = true };
                        pil.go.transform.SetParent(pilG, false);
                        pil.go.transform.position = new Vector3(e.x, bottom, e.z); pil.go.transform.rotation = q; pil.go.isStatic = true;
                        pil.dark.Box(new Vector3(0f, (H + 0.45f) * 0.5f, 0f), new Vector3(0.85f, H + 0.45f, T + 0.35f));
                        pil.stone.Box(new Vector3(0f, H + 0.55f, 0f), new Vector3(1.05f, 0.2f, T + 0.55f));
                        BuildPiece(pil, "YardWalls");
                    }
                n++;
            }
        }
        return $"{n} wall pieces rebuilt in brick, {pillars.Count} pillars";
    }

    // =====================================================================================================  halls

    class HallOpt
    {
        public float rise = 3f, plinthDown = 0.5f, litWindows = 0.3f;
        public bool monitor, glassRoof, frontDoor, endDoorGlow;
        public int mouthsFront, stacks;
        public float? eastDoorZ;
        // lower yard additions: extra openings (kind 3 = lit arched doorway, 4 = upper wooden door; y0 = sill height),
        // round-headed windows, lit skylights on the front slope, iron downpipes on the long walls
        public List<(int side, float u, float w, float h, int kind, float y0)> doors;
        public bool archedWindows, downpipes;
        public int skylights;
    }

    /// <summary>A brick hall: base centre c (world, y = ground), length L along local X, depth D along local Z,
    /// walls H, 'spans' parallel gable roofs with their ridges along X, rotated rotY.</summary>
    static void Hall(Transform parent, string name, Vector3 c, float L, float D, float H, int spans, float rotY, HallOpt o)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = c; go.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
        go.isStatic = true;
        Transform t = go.transform;
        var pcs = new Pieces(t, name);
        string[] sideName = { "Front", "Back", "West", "East" };
        const float W = 0.6f;          // wall thickness
        float hx = L * 0.5f, hz = D * 0.5f;

        // --- walls with openings. side 0 = -Z (front), 1 = +Z, 2 = -X, 3 = +X
        for (int side = 0; side < 4; side++)
        {
            bool alongX = side < 2;
            float len = alongX ? L : D, fixedC = side == 0 ? -hz : side == 1 ? hz : side == 2 ? -hx : hx;
            var open = new List<(float u, float w, float h, int kind, float y0)>();   // kind 0 furnace mouth, 1 door (closed), 2 glowing doorway, 3 lit doorway, 4 upper door
            if (side == 0 && o.mouthsFront > 0)
                for (int i = 0; i < o.mouthsFront; i++) open.Add((-hx + (i + 0.5f) * L / o.mouthsFront, 2.8f, 3.4f, 0, 0f));
            if (side == 0 && o.frontDoor) open.Add((0f, 3.6f, 4.4f, 1, 0f));
            if (side == 3 && o.eastDoorZ.HasValue) open.Add((o.eastDoorZ.Value, 3.4f, 4.2f, 1, 0f));
            if (side == 3 && o.endDoorGlow) open.Add((0f, 4.0f, 5.0f, 2, 0f));
            if (o.doors != null) foreach (var d in o.doors) if (d.side == side) open.Add((d.u, d.w, d.h, d.kind, d.y0));
            open.Sort((a, b) => a.u.CompareTo(b.u));
            Piece wall = pcs.Get("Wall " + sideName[side], Local(alongX, fixedC, 0f, 0f), true);
            float u0 = -len * 0.5f;
            int opi = 0;
            foreach (var op in open)
            {
                float a = op.u - op.w * 0.5f, b2 = op.u + op.w * 0.5f;
                float oy = op.y0, top = op.y0 + op.h;
                WallBox(wall.brick, alongX, fixedC, u0, a, 0f, H, W);
                WallBox(wall.brick, alongX, fixedC, a, b2, top, H, W);                                     // over the opening
                if (oy > 0f) WallBox(wall.brick, alongX, fixedC, a, b2, 0f, oy, W);                          // under an upper door
                string kn = op.kind == 0 ? "Furnace Mouth " : op.kind == 1 ? "Door " : op.kind == 2 ? "Glowing Doorway " : op.kind == 3 ? "Lit Doorway " : "Upper Door ";
                Piece m = pcs.Get(kn + sideName[side] + " " + (++opi), Local(alongX, fixedC, op.u, oy), false);
                var brick = m.brick; var stone = m.stone; var dark = m.dark; var wood = m.wood; var iron = m.iron; var glow = m.glow;
                float outN = side == 0 || side == 2 ? -1f : 1f;
                if (op.kind == 1 || op.kind == 4)
                {   // doors: a stone lintel and keystone
                    WallBox(stone, alongX, fixedC + outN * 0.08f, a - 0.35f, b2 + 0.35f, top, top + 0.55f, W + 0.12f);
                    WallBox(stone, alongX, fixedC + outN * 0.14f, op.u - 0.3f, op.u + 0.3f, top + 0.1f, top + 0.95f, W + 0.2f);
                    if (op.kind == 4) WallBox(stone, alongX, fixedC + outN * 0.1f, a - 0.2f, b2 + 0.2f, oy - 0.2f, oy, W + 0.2f);   // threshold
                }
                else
                {   // furnace mouths and the boiler doorway: a round arch (brick spandrels fill the corners, a ring of stone voussoirs)
                    float r = op.w * 0.5f, spring = top - r;
                    const int N = 10;
                    for (int i = 0; i < N; i++)
                    {
                        float x0 = a + i * op.w / N, x1 = x0 + op.w / N, xm = (x0 + x1) * 0.5f - op.u;
                        float yArc = spring + Mathf.Sqrt(Mathf.Max(0f, r * r - xm * xm));
                        WallBox(brick, alongX, fixedC, x0, x1, yArc, top, W);
                    }
                    const int V = 9;
                    for (int i = 0; i < V; i++)
                    {
                        float va = Mathf.PI * (i + 0.5f) / V;
                        float rr = r + 0.22f;
                        Vector3 pc = Local(alongX, fixedC + outN * 0.1f, op.u + Mathf.Cos(va) * rr, spring + Mathf.Sin(va) * rr);
                        Quaternion qv = alongX ? Quaternion.Euler(0f, 0f, va * Mathf.Rad2Deg - 90f) : Quaternion.Euler(-(va * Mathf.Rad2Deg - 90f), 0f, 0f);
                        stone.OBox(pc, alongX ? new Vector3(op.w * 0.17f, 0.5f, W + 0.14f) : new Vector3(W + 0.14f, 0.5f, op.w * 0.17f), qv);
                    }
                    // fire inside the mouth
                    if (op.kind != 3) { var fire = Place("Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Fire/CFXR Fire.prefab", m.go.transform, -m.pivot + Local(alongX, fixedC - outN * (W * 0.5f + 0.55f), op.u, 0.2f), 0f, Vector3.one * (op.kind == 2 ? 0.9f : 0.6f));
                    if (fire) fire.isStatic = false; }
                }
                float inner = fixedC - outN * (W * 0.5f + 0.9f);
                WallBox(dark, alongX, fixedC - outN * (W * 0.5f + 0.45f), a - 0.1f, a, oy, top, 0.9f);   // jambs inside
                WallBox(dark, alongX, fixedC - outN * (W * 0.5f + 0.45f), b2, b2 + 0.1f, oy, top, 0.9f);
                WallBox(dark, alongX, fixedC - outN * (W * 0.5f + 0.45f), a, b2, top - 0.1f, top, 0.9f);
                if (op.kind == 1 || op.kind == 4) WallBox(wood, alongX, fixedC - outN * (W * 0.5f + 0.15f), a, b2, oy, top, 0.12f);
                else if (op.kind == 3)
                {   // a warm-lit interior: lit back panel, dark floor
                    WallBox(m.lit, alongX, inner, a, b2, oy, top, 0.12f);
                    WallBox(dark, alongX, fixedC - outN * (W * 0.5f + 0.45f), a, b2, oy - 0.02f, oy + 0.04f, 0.9f);
                }
                else
                {   // sooty back wall, the fire bed glowing low, embers on the floor of the mouth
                    WallBox(iron, alongX, inner, a, b2, 0f, op.h, 0.12f);
                    WallBox(glow, alongX, inner + outN * 0.08f, a + 0.15f, b2 - 0.15f, 0f, op.kind == 2 ? 1.6f : 1.1f, 0.06f);
                    WallBox(glow, alongX, fixedC - outN * (W * 0.5f + 0.45f), a, b2, -0.02f, 0.06f, 0.9f);
                }
                if (op.kind == 0) WallBox(iron, alongX, fixedC + outN * (W * 0.5f + 0.05f), a + 0.1f, b2 - 0.1f, 0f, 0.35f, 0.1f);   // fire grate lip
                if (op.kind == 3)
                    AddLamp(m.go.transform, t.TransformPoint(Local(alongX, fixedC + outN * 1.4f, op.u, oy + op.h * 0.6f)), new Color(1f, 0.72f, 0.42f), 7f, 2f);
                else if (op.kind != 1 && op.kind != 4)
                {
                    Vector3 lp = Local(alongX, fixedC + outN * 1.6f, op.u, op.h * 0.55f);
                    AddLamp(m.go.transform, t.TransformPoint(lp), new Color(1f, 0.5f, 0.2f), op.kind == 2 ? 9f : 6.5f, op.kind == 2 ? 3.2f : 2.2f);
                }
                u0 = b2;
            }
            WallBox(wall.brick, alongX, fixedC, u0, len * 0.5f, 0f, H, W);
            float o2 = side == 0 || side == 2 ? -1f : 1f;
            { var stone = wall.stone;

            // plinth (reaches down for slopes), cornice band
            {   // the plinth stops at the openings
                float pu = -len * 0.5f - 0.1f;
                foreach (var op in open) { if (op.y0 > 0.5f) continue; WallBox(stone, alongX, fixedC + o2 * 0.1f, pu, op.u - op.w * 0.5f, -o.plinthDown, 0.75f, W + 0.2f); pu = op.u + op.w * 0.5f; }
                WallBox(stone, alongX, fixedC + o2 * 0.1f, pu, len * 0.5f + 0.1f, -o.plinthDown, 0.75f, W + 0.2f);
            }
            WallBox(stone, alongX, fixedC + o2 * 0.12f, -len * 0.5f - 0.15f, len * 0.5f + 0.15f, H - 0.35f, H + 0.05f, W + 0.3f);
            }

            // pilasters every ~6 m on the long walls, windows between them
            int bays = Mathf.Max(1, Mathf.RoundToInt(len / 6.2f));
            float bw = len / bays;
            for (int i = 0; i <= bays; i++)
            {
                float u = -len * 0.5f + i * bw;
                if (open.Any(op => Mathf.Abs(op.u - u) < op.w * 0.5f + 0.5f)) continue;   // no pilaster through a door
                var dark = pcs.Get("Pilaster " + sideName[side] + " " + (i + 1), Local(alongX, fixedC, u, 0f), false).dark;
                WallBox(dark, alongX, fixedC + o2 * 0.2f, u - 0.42f, u + 0.42f, 0.75f, H - 0.35f, W + 0.4f);
                if (o.downpipes && alongX && i % 2 == 1 && !open.Any(op => Mathf.Abs(op.u - (u + 0.7f)) < op.w * 0.5f + 0.3f))
                {   // a cast-iron downpipe beside every other pilaster, with a hopper head under the eaves
                    var dp = pcs.Get("Downpipe " + sideName[side] + " " + (i + 1), Local(alongX, fixedC, u + 0.7f, 0f), false);
                    Vector3 pb = Local(alongX, fixedC + o2 * (W * 0.5f + 0.2f), u + 0.7f, 0f);
                    dp.iron.Cylinder(pb, 0.11f, H - 0.4f, 10);
                    dp.iron.Box(pb + new Vector3(0f, H - 0.55f, 0f), new Vector3(0.38f, 0.4f, 0.38f));
                    dp.iron.Box(pb + new Vector3(0f, 0.08f, 0f) + Local(alongX, o2 * 0.18f, 0f, 0f) - Local(alongX, 0f, 0f, 0f), new Vector3(0.26f, 0.16f, 0.26f));
                }
            }
            for (int i = 0; i < bays; i++)
            {
                float u = -len * 0.5f + (i + 0.5f) * bw;
                bool clash = open.Any(op => op.y0 < 0.5f && Mathf.Abs(op.u - u) < op.w * 0.5f + 1.2f);
                // upper row always, lower row only where no opening is near
                for (int row = 0; row < 2; row++)
                {
                    float y0 = row == 0 ? H * 0.58f : 1.6f, y1 = row == 0 ? H * 0.58f + Mathf.Min(2.6f, H * 0.3f) : 3.6f;
                    if (row == 1 && (clash || H < 7f)) continue;
                    if (row == 0 && open.Any(op => Mathf.Abs(op.u - u) < op.w * 0.5f + 0.9f && op.y0 + op.h + 0.95f > y0 - 0.2f && op.y0 < y1 + 0.3f)) continue;
                    bool isLit = _irRnd.NextDouble() < o.litWindows;
                    Piece wp = pcs.Get("Window " + sideName[side] + " " + (i + 1) + (row == 0 ? " Upper" : " Lower"), Local(alongX, fixedC, u, y0), false);
                    var lit = wp.lit; var win = wp.win; var stone = wp.stone; var iron = wp.iron;
                    float ww = Mathf.Min(1.7f, bw - 1.6f);
                    var gl = isLit ? lit : win;
                    float fc = fixedC + o2 * (W * 0.5f + 0.01f);
                    WallBox(stone, alongX, fixedC + o2 * (W * 0.5f + 0.06f), u - ww * 0.5f - 0.15f, u + ww * 0.5f + 0.15f, y0 - 0.18f, y0, 0.16f);   // sill
                    if (o.archedWindows)
                    {   // round-headed: glass up to the springing line, a sliced half-disc head, a ring of stone voussoirs
                        float r = ww * 0.5f, spring = y1 - r;
                        WallBox(gl, alongX, fc, u - r, u + r, y0, spring, 0.04f);
                        const int N = 8;
                        for (int k2 = 0; k2 < N; k2++)
                        {
                            float x0 = -r + k2 * ww / N, x1 = x0 + ww / N, xm = (x0 + x1) * 0.5f;
                            WallBox(gl, alongX, fc, u + x0, u + x1, spring, spring + Mathf.Sqrt(Mathf.Max(0f, r * r - xm * xm)), 0.04f);
                        }
                        const int V = 7;
                        for (int k2 = 0; k2 < V; k2++)
                        {
                            float va = Mathf.PI * (k2 + 0.5f) / V, rr = r + 0.14f;
                            Vector3 pc = Local(alongX, fixedC + o2 * (W * 0.5f + 0.04f), u + Mathf.Cos(va) * rr, spring + Mathf.Sin(va) * rr);
                            Quaternion qv = alongX ? Quaternion.Euler(0f, 0f, va * Mathf.Rad2Deg - 90f) : Quaternion.Euler(-(va * Mathf.Rad2Deg - 90f), 0f, 0f);
                            stone.OBox(pc, alongX ? new Vector3(ww * 0.2f, 0.3f, 0.12f) : new Vector3(0.12f, 0.3f, ww * 0.2f), qv);
                        }
                        WallBox(iron, alongX, fixedC + o2 * (W * 0.5f + 0.04f), u - 0.035f, u + 0.035f, y0, y1, 0.05f);   // mullion
                        for (float yb = y0 + (spring - y0) / 3f; yb < spring + 0.01f; yb += (spring - y0) / 3f)          // glazing bars
                            WallBox(iron, alongX, fixedC + o2 * (W * 0.5f + 0.04f), u - r, u + r, yb - 0.025f, yb + 0.025f, 0.05f);
                    }
                    else
                    {
                    WallBox(gl, alongX, fc, u - ww * 0.5f, u + ww * 0.5f, y0, y1, 0.04f);
                    WallBox(stone, alongX, fixedC + o2 * (W * 0.5f + 0.04f), u - ww * 0.5f - 0.12f, u + ww * 0.5f + 0.12f, y1, y1 + 0.28f, 0.1f);  // lintel
                    WallBox(iron, alongX, fixedC + o2 * (W * 0.5f + 0.04f), u - 0.04f, u + 0.04f, y0, y1, 0.05f);   // mullion
                    WallBox(iron, alongX, fixedC + o2 * (W * 0.5f + 0.04f), u - ww * 0.5f, u + ww * 0.5f, (y0 + y1) * 0.5f - 0.03f, (y0 + y1) * 0.5f + 0.03f, 0.05f);
                    }
                }
            }
        }

        // --- roofs: 'spans' gables side by side along Z, ridge along X
        float sw = D / spans, half = sw * 0.5f;
        float ang = Mathf.Atan2(o.rise, half) * Mathf.Rad2Deg;
        float slopeLen = Mathf.Sqrt(half * half + o.rise * o.rise) + 0.6f;
        for (int s = 0; s < spans; s++)
        {
            float zc = -hz + (s + 0.5f) * sw;
            string sn = spans > 1 ? " " + (s + 1) : "";
            foreach (int dir in new[] { -1, 1 })
            {
                Piece rp = pcs.Get("Roof" + sn + (dir < 0 ? " Front Slope" : " Back Slope"), new Vector3(0f, H, zc + dir * half * 0.5f), false);
                var slate = rp.slate; var glass = rp.glass;
                Vector3 sc2 = new Vector3(0f, H + o.rise * 0.5f + 0.12f, zc + dir * (half * 0.5f + 0.15f));
                float tilt = dir < 0 ? -ang : ang;
                slate.SlopedSlab(sc2, new Vector2(L + 1.0f, slopeLen), 0.16f, tilt);
                if (dir < 0 && o.skylights > 0)   // lit skylights on the front slope
                    for (int k = 0; k < o.skylights; k++)
                    {
                        float sxp = -L * 0.5f + (k + 0.5f) * L / o.skylights;
                        rp.lit.SlopedSlab(sc2 + new Vector3(sxp, 0.12f, 0f), new Vector2(Mathf.Min(3.2f, L / o.skylights - 1.5f), slopeLen * 0.32f), 0.06f, tilt);
                        rp.iron.SlopedSlab(sc2 + new Vector3(sxp, 0.09f, 0f), new Vector2(Mathf.Min(3.2f, L / o.skylights - 1.5f) + 0.25f, slopeLen * 0.32f + 0.25f), 0.06f, tilt);
                    }
                if (o.glassRoof)   // a glazed band in the middle of each slope
                    glass.SlopedSlab(sc2 + new Vector3(0f, 0.1f, 0f), new Vector2(L - 3f, slopeLen * 0.45f), 0.04f, tilt);
            }
            pcs.Get("Gable West" + sn, new Vector3(-hx, H, zc), false).dark.Gable(new Vector3(-hx, H, zc), sw, o.rise, W);
            pcs.Get("Gable East" + sn, new Vector3(hx, H, zc), false).dark.Gable(new Vector3(hx, H, zc), sw, o.rise, W);
            pcs.Get("Ridge" + sn, new Vector3(0f, H + o.rise, zc), false).stone.Box(new Vector3(0f, H + o.rise + 0.2f, zc), new Vector3(L + 1.0f, 0.18f, 0.3f));
            if (o.monitor)
            {
                float mh = 1.3f, mw = Mathf.Min(3.2f, sw * 0.3f), ml = L * 0.72f;
                float my = H + o.rise - 0.35f;
                Piece mp = pcs.Get("Roof Lantern" + sn, new Vector3(0f, my, zc), false);
                var glass = mp.glass; var iron = mp.iron; var slate = mp.slate;
                glass.Box(new Vector3(0f, my + mh * 0.5f, zc), new Vector3(ml, mh, mw));
                iron.Box(new Vector3(0f, my + mh + 0.05f, zc), new Vector3(ml + 0.3f, 0.12f, mw + 0.3f));
                slate.SlopedSlab(new Vector3(0f, my + mh + 0.45f, zc - mw * 0.3f), new Vector2(ml + 0.8f, mw * 0.75f), 0.12f, -24f);
                slate.SlopedSlab(new Vector3(0f, my + mh + 0.45f, zc + mw * 0.3f), new Vector2(ml + 0.8f, mw * 0.75f), 0.12f, 24f);
                for (float x = -ml * 0.5f; x <= ml * 0.5f + 0.01f; x += ml / 8f) iron.Box(new Vector3(x, my + mh * 0.5f, zc), new Vector3(0.1f, mh, mw + 0.05f));
            }
            for (int k = 0; k < o.stacks; k++)   // square stacks on the ridge
            {
                float x = -hx + (k + 0.5f) * L / o.stacks;
                float top = H + o.rise + 5.5f;
                Piece sp = pcs.Get("Stack " + (k + 1) + sn, new Vector3(x, H, zc), false);
                var dark = sp.dark; var stone = sp.stone;
                dark.Box(new Vector3(x, (H + top) * 0.5f, zc), new Vector3(1.3f, top - H, 1.3f));
                stone.Box(new Vector3(x, top + 0.15f, zc), new Vector3(1.6f, 0.3f, 1.6f));
                if (k % 2 == 0) Smoke(sp.go.transform, "Stack Smoke", new Vector3(0f, top + 0.4f - H, 0f), new Color(0.28f, 0.27f, 0.26f, 0.55f), 9f, 1.8f, 1.6f, 6f, 2.2f, 0.5f);
            }
        }
        if (spans > 1)   // the valley gutter between the roofs
            for (int s = 1; s < spans; s++) pcs.Get("Valley Gutter " + s, new Vector3(0f, H, -hz + s * sw), false).iron.Box(new Vector3(0f, H + 0.15f, -hz + s * sw), new Vector3(L + 1f, 0.25f, 0.6f));

        pcs.Flush();
        var wb = new Bounds(c + Vector3.up * (H * 0.5f), Quaternion.Euler(0, rotY, 0) * new Vector3(L, H, D));
        wb.size = new Vector3(Mathf.Abs(wb.size.x), H, Mathf.Abs(wb.size.z));
        _irBuildings.Add(wb);
    }

    partial class MB { public int VertexCount => v.Count; }

    /// <summary>One editable piece: its own GameObject (pivot where it belongs), one mesh with a sub-mesh per material.
    /// Geometry is written in the parent's frame; Flush moves it so the pivot is the object's origin.</summary>
    class Piece
    {
        public GameObject go; public Vector3 pivot; public bool collide; public string key;
        public readonly List<(Material mat, MB mb)> parts = new List<(Material, MB)>();
        MB Get(Material m, float tile) { foreach (var p in parts) if (p.mat == m) return p.mb; var mb = new MB(tile); parts.Add((m, mb)); return mb; }
        public MB brick => Get(_irBrick, 3f);
        public MB dark => Get(_irBrickDark, 3f);
        public MB stone => Get(_irStone, 2f);
        public MB slate => Get(_irSlate, 3f);
        public MB glass => Get(_irGlass, 4f);
        public MB lit => Get(_irLit, 2f);
        public MB win => Get(_irDark, 2f);
        public MB glow => Get(_irGlow, 2f);
        public MB iron => Get(_irIron, 2f);
        public MB wood => Get(_irWood, 2f);
    }

    class Pieces
    {
        readonly Transform _parent; readonly string _folder;
        public Transform Parent => _parent;
        readonly List<Piece> _all = new List<Piece>();
        public Pieces(Transform parent, string folder) { _parent = parent; _folder = folder.Replace(" ", ""); }
        public Piece Get(string name, Vector3 pivot, bool collide)
        {
            foreach (var p in _all) if (p.go.name == name) return p;
            var go = new GameObject(name);
            go.transform.SetParent(_parent, false);
            go.transform.localPosition = pivot;
            go.isStatic = true;
            var pc = new Piece { go = go, pivot = pivot, collide = collide };
            _all.Add(pc);
            return pc;
        }
        public void Flush()
        {
            foreach (var p in _all) BuildPiece(p, _folder);
        }
    }

    static string _pieceBase = IRDir + "/Meshes";   // the lower yard builder points this at its own folder

    static void BuildPiece(Piece p, string folder)
    {
        var live = p.parts.Where(x => x.mb.VertexCount > 0).ToList();
        if (live.Count == 0) return;
        var ci = new CombineInstance[live.Count];
        var tmp = new List<Mesh>();
        for (int i = 0; i < live.Count; i++)
        {
            Mesh m = live[i].mb.ToMesh("tmp"); tmp.Add(m);
            ci[i] = new CombineInstance { mesh = m, transform = Matrix4x4.Translate(-p.pivot) };
        }
        var mesh = new Mesh { name = folder + "_" + p.go.name.Replace(" ", "") };
        mesh.indexFormat = IndexFormat.UInt32;
        mesh.CombineMeshes(ci, false, true);
        mesh.RecalculateBounds();
        foreach (var m in tmp) Object.DestroyImmediate(m);
        string dir = _pieceBase + "/" + folder;
        if (!AssetDatabase.IsValidFolder(dir)) { Directory.CreateDirectory(dir); AssetDatabase.Refresh(); }
        string path = AssetDatabase.GenerateUniqueAssetPath(dir + "/" + mesh.name + ".asset");
        AssetDatabase.CreateAsset(mesh, path);
        p.go.AddComponent<MeshFilter>().sharedMesh = mesh;
        p.go.AddComponent<MeshRenderer>().sharedMaterials = live.Select(x => x.mat).ToArray();
        if (p.collide) { var bc = p.go.AddComponent<BoxCollider>(); bc.center = mesh.bounds.center; bc.size = mesh.bounds.size; }
    }

    static Vector3 Local(bool alongX, float fixedC, float u, float y) => alongX ? new Vector3(u, y, fixedC) : new Vector3(fixedC, y, u);

    /// <summary>A box in a wall plane: along X (at z = fixedC) or along Z (at x = fixedC), from u0..u1 and y0..y1.</summary>
    static void WallBox(MB mb, bool alongX, float fixedC, float u0, float u1, float y0, float y1, float thick)
    {
        if (u1 - u0 < 0.02f || y1 - y0 < 0.02f) return;
        Vector3 cc = Local(alongX, fixedC, (u0 + u1) * 0.5f, (y0 + y1) * 0.5f);
        mb.Box(cc, alongX ? new Vector3(u1 - u0, y1 - y0, thick) : new Vector3(thick, y1 - y0, u1 - u0));
    }

    static void Chimney(Transform parent, Vector3 at, float radius, float height, bool smoke)
    {
        float y = GroundY(at.x, at.z, 7f);
        var go = new GameObject("Chimney");
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(at.x, y - 1f, at.z);
        go.isStatic = true;
        var b = new MB(2.5f); var s = new MB(2f);
        b.Cylinder(Vector3.zero, radius * 1.25f, 3f, 16);                   // wider foot
        b.Cylinder(new Vector3(0f, 3f, 0f), radius, height, 16);
        s.Cylinder(new Vector3(0f, 3f, 0f), radius * 1.3f, 0.5f, 16);
        s.Cylinder(new Vector3(0f, height * 0.55f, 0f), radius * 1.08f, 0.4f, 16);
        s.Cylinder(new Vector3(0f, height + 2.4f, 0f), radius * 1.22f, 0.8f, 16);   // crown
        string k = "IR_Chimney_" + Mathf.RoundToInt(at.x) + "_" + Mathf.RoundToInt(-at.z);
        IRVis(go.transform, "Brick", b, _irBrickDark, k + "_B");
        IRVis(go.transform, "Bands", s, _irStone, k + "_S");
        var cc = go.AddComponent<CapsuleCollider>(); cc.radius = radius * 1.25f; cc.height = height + 3f; cc.center = new Vector3(0f, (height + 3f) * 0.5f, 0f);
        if (smoke) Smoke(go.transform, "Chimney Smoke", new Vector3(0f, height + 3.4f, 0f), new Color(0.3f, 0.29f, 0.28f, 0.6f), 12f, 2.2f, 2.6f, 10f, 3f, radius * 0.7f);
        _irBuildings.Add(new Bounds(go.transform.position + Vector3.up * height * 0.5f, new Vector3(radius * 2.6f, height, radius * 2.6f)));
    }

    static float GroundY(float x, float z, float fallback)
    {
        float best = float.MinValue;
        foreach (var h in Physics.RaycastAll(new Vector3(x, 80f, z), Vector3.down, 140f, ~0, QueryTriggerInteraction.Ignore))
            if (h.collider is TerrainCollider && h.point.y > best) best = h.point.y;
        return best > float.MinValue ? best : fallback;
    }

    static GameObject IRPlaceOn(string path, Transform parent, Vector3 at, float rotY, Vector3 scale, bool collide)
    {
        float y = GroundY(at.x, at.z, at.y);
        var go = PlaceOn(path, parent, parent.InverseTransformPoint(new Vector3(at.x, y, at.z)), Quaternion.Euler(0f, rotY, 0f), scale, collide);
        return go;
    }

    // =====================================================================================================  pipes on gantries

    static string Pipes(Transform g)
    {
        int gantries = 0, pieces = 0;
        // run A: from the furnace hall front (its east half) over the plateau edge, down the yard, into the machine works' west wall
        var runA = new[] { new Vector3(-232f, 12f, -260.9f), new Vector3(-232f, 12f, -284.5f), new Vector3(-221.3f, 12f, -284.5f) };
        // three pipes side by side (offset to the left of the run, height)
        var bundle = new[] { (off: 0f, dy: 0f, prefab: "SM_Pipe_Medium_02", r: 0.32f), (off: -0.85f, dy: -0.1f, prefab: "SM_Pipe_Medium_01", r: 0.24f), (off: 0.75f, dy: -0.18f, prefab: "SM_Pipe_Medium_01", r: 0.24f) };
        foreach (var p in bundle) pieces += PipeRun(g, OffsetPolyline(runA, p.off, p.dy), p.prefab, p.r);
        foreach (var at in new[] { (new Vector3(-232f, 0f, -265.5f), 0f), (new Vector3(-232f, 0f, -279.5f), 0f), (new Vector3(-232f, 0f, -284.5f), 0f), (new Vector3(-226.5f, 0f, -284.5f), 90f) })
        { Gantry(g, at.Item1, at.Item2, 11.45f); gantries++; }
        // a valve on the corner with a little steam
        IRPlaceOnAt(KitP + "SM_Pipe_Small_Valve_01.prefab", g, new Vector3(-232f, 12.45f, -284.5f), 0f);
        Smoke(g, "Valve Steam", new Vector3(-231.6f, 12.7f, -284.2f), new Color(0.95f, 0.95f, 0.96f, 0.45f), 2.6f, 1.1f, 0.5f, 2.2f, 4f, 0.15f);

        // run B: two pipes between the boiler house (west wall) and the furnace hall (east wall), above the walkway
        foreach (var (z, y, pf, r) in new[] { (-249f, 12.6f, "SM_Pipe_Medium_02", 0.32f), (-252f, 13.6f, "SM_Pipe_Medium_01", 0.24f), (-245.5f, 11.6f, "SM_Pipe_Medium_01", 0.24f) })
            pieces += PipeRun(g, new[] { new Vector3(-212.5f, y, z), new Vector3(-208.5f, y, z) }, pf, r);

        // run C: from the engine shed's roof down the east wall and along to the turntable pit (a low steam line on stands)
        var runC = new[] { new Vector3(-249.5f, 7.2f, -290.5f), new Vector3(-247.0f, 7.2f, -290.5f), new Vector3(-247.0f, 4.6f, -290.5f), new Vector3(-247.0f, 4.6f, -296.0f) };
        pieces += PipeRun(g, runC, "SM_Pipe_Medium_01", 0.24f);

        // lamps hanging from two gantries
        foreach (var lp in new[] { new Vector3(-232f, 11.0f, -279.5f), new Vector3(-226.5f, 11.0f, -284.5f) })
        {
            PlaceHang(KitP + "SM_Light.prefab", g, g.InverseTransformPoint(lp), 0f, Vector3.one);
            AddLamp(g, lp - Vector3.up * 0.6f, new Color(1f, 0.75f, 0.45f), 9f, 1.8f);
        }
        return $"{gantries} gantries, {pieces} pipe pieces";
    }

    static Vector3[] OffsetPolyline(Vector3[] pts, float off, float dy)
    {
        var res = new Vector3[pts.Length];
        for (int i = 0; i < pts.Length; i++)
        {
            Vector3 dIn = i > 0 ? (pts[i] - pts[i - 1]).normalized : (pts[1] - pts[0]).normalized;
            Vector3 dOut = i < pts.Length - 1 ? (pts[i + 1] - pts[i]).normalized : dIn;
            Vector3 nIn = Vector3.Cross(Vector3.up, dIn).normalized, nOut = Vector3.Cross(Vector3.up, dOut).normalized;
            Vector3 n = (i == 0) ? nOut : (i == pts.Length - 1) ? nIn : (Vector3.Dot(nIn, nOut) > 0.99f ? nIn : nIn + nOut);
            res[i] = pts[i] + n * off + Vector3.up * dy;
        }
        return res;
    }

    /// <summary>Kit pipe pieces (4 m long along -X) along a polyline, a joint housing at every bend, flanges at both ends.</summary>
    static int PipeRun(Transform g, Vector3[] pts, string prefab, float radius)
    {
        int n = 0;
        string path = KitP + prefab + ".prefab";
        var run = Group(g, "Pipe Run (" + prefab.Replace("SM_Pipe_", "") + ")"); run.position = pts[0]; g = run;
        for (int i = 0; i < pts.Length - 1; i++)
        {
            Vector3 a = pts[i], b = pts[i + 1], d = b - a;
            float len = d.magnitude; if (len < 0.05f) continue;
            Quaternion q = Quaternion.FromToRotation(Vector3.left, d / len);
            int segs = Mathf.CeilToInt(len / 4f - 0.001f);
            float each = len / segs;
            for (int k = 0; k < segs; k++)
            {
                var go = Place(path, g, g.InverseTransformPoint(a + d / len * (k * each)), 0f, Vector3.one);
                if (go == null) continue;
                go.transform.rotation = q;
                go.transform.localScale = new Vector3(each / 4f, 1f, 1f);
                n++;
            }
            if (i > 0) { var j = Place(KitP + "SM_Pipe_Big_Ring_01.prefab", g, g.InverseTransformPoint(a), 0f, Vector3.one * (radius / 0.3f)); if (j) j.transform.rotation = q; }
        }
        for (int i = 1; i < pts.Length - 1; i++)
        {
            var box = Place(KitP + "SM_Pipe_Small_Block.prefab", g, g.InverseTransformPoint(pts[i]), 0f, Vector3.one * (radius / 0.2f));
            if (box) n++;
        }
        foreach (int e in new[] { 0, pts.Length - 1 })
        {
            Vector3 d = e == 0 ? pts[1] - pts[0] : pts[e] - pts[e - 1];
            var f = Place(KitP + "SM_Pipe_Big_Ring_01.prefab", g, g.InverseTransformPoint(pts[e]), 0f, Vector3.one * (radius / 0.25f));
            if (f) f.transform.rotation = Quaternion.FromToRotation(Vector3.left, d.normalized);
        }
        return n;
    }

    /// <summary>A steel portal: two H-beam columns either side of the pipe run and a cross beam whose top is at topY.</summary>
    static void Gantry(Transform g, Vector3 at, float rotY, float topY)
    {
        var gg = Group(g, "Gantry"); gg.position = new Vector3(at.x, GroundY(at.x, at.z, 3.5f), at.z); g = gg;
        Quaternion q = Quaternion.Euler(0f, rotY, 0f);
        Vector3 side = q * Vector3.right;   // the beam spans across the run (run along local Z)
        foreach (float s in new[] { -1.9f, 1.9f })
        {
            Vector3 p = at + side * s;
            float y = GroundY(p.x, p.z, 3.5f);
            float h = topY - 0.5f - y;
            var col = Place(KitP + "SM_Hbeam_8m.prefab", g, g.InverseTransformPoint(new Vector3(p.x, y, p.z)), rotY, new Vector3(0.55f, h / 8f, 0.55f));
            Place(KitP + "SM_Hbeam_Base.prefab", g, g.InverseTransformPoint(new Vector3(p.x, y, p.z)), rotY, Vector3.one * 0.6f);
            var c = new GameObject("Column Collider"); c.transform.SetParent(g, false);
            c.transform.position = new Vector3(p.x, y + h * 0.5f, p.z);
            c.AddComponent<BoxCollider>().size = new Vector3(0.6f, h, 0.6f);
        }
        // cross beam: a 4 m H-beam laid on its side across the run
        Vector3 mid = new Vector3(at.x, topY - 0.3f, at.z);
        var beam = Place(KitP + "SM_Hbeam_4m.prefab", g, g.InverseTransformPoint(mid - side * 2.3f), 0f, new Vector3(0.5f, 4.6f / 4f, 0.5f));
        if (beam) beam.transform.rotation = Quaternion.FromToRotation(Vector3.up, side) * Quaternion.Euler(0f, rotY, 0f);
        // diagonal knee braces
        var kb = new MB(1f);
        foreach (float s in new[] { -1f, 1f })
        {
            Vector3 top = mid + side * s * 1.1f - Vector3.up * 0.2f, low = mid + side * s * 1.9f - Vector3.up * 1.1f;
            kb.OBox((top + low) * 0.5f, new Vector3(0.12f, (top - low).magnitude, 0.12f), Quaternion.FromToRotation(Vector3.up, (top - low).normalized));
        }
        var bv = IRVis(g, "Gantry Braces", kb, _irIron, "IR_Brace_" + Mathf.RoundToInt(-at.x) + "_" + Mathf.RoundToInt(-at.z));
    }

    static void IRPlaceOnAt(string path, Transform g, Vector3 world, float rotY)
    {
        var go = Place(path, g, g.InverseTransformPoint(world), rotY, Vector3.one);
        if (go) go.transform.position = world;
    }

    // =====================================================================================================  nature

    [System.Serializable] class IRTreeRec
    {
        public Vector3 position; public float widthScale, heightScale, rotation; public Color32 color, lightmapColor; public int prototypeIndex;
        public static IRTreeRec From(TreeInstance t) => new IRTreeRec { position = t.position, widthScale = t.widthScale, heightScale = t.heightScale, rotation = t.rotation, color = t.color, lightmapColor = t.lightmapColor, prototypeIndex = t.prototypeIndex };
        public TreeInstance To() => new TreeInstance { position = position, widthScale = widthScale, heightScale = heightScale, rotation = rotation, color = color, lightmapColor = lightmapColor, prototypeIndex = prototypeIndex };
    }
    [System.Serializable] class TreeBackup { public string terrain; public List<IRTreeRec> trees = new List<IRTreeRec>(); }

    static Terrain YardTerrain()
    {
        foreach (var h in Physics.RaycastAll(new Vector3(-240f, 80f, -290f), Vector3.down, 140f))
            if (h.collider is TerrainCollider tc) return tc.GetComponent<Terrain>();
        return null;
    }

    static bool Free(Vector3 p, float r)
    {
        foreach (var a in _irAvoid) if ((new Vector2(a.x - p.x, a.z - p.z)).magnitude < r + 1.2f) return false;
        foreach (var b in _irBuildings)
        {
            var e = b; e.Expand(new Vector3(r * 2f, 0f, r * 2f));
            if (p.x > e.min.x && p.x < e.max.x && p.z > e.min.z && p.z < e.max.z) return false;
        }
        return true;
    }

    static string Nature(Scene sc, Transform rocks)
    {
        var t = YardTerrain();
        if (t == null) return "no terrain for nature";
        var d = t.terrainData;
        // back up the tree list once (the first build), so Remove can put it back exactly
        if (!File.Exists(IRTreesJson))
        {
            var bk = new TreeBackup { terrain = t.name };
            foreach (var ti in d.treeInstances) bk.trees.Add(IRTreeRec.From(ti));
            File.WriteAllText(IRTreesJson, JsonUtility.ToJson(bk));
        }
        else
        {   // rebuilding: start again from the saved list
            var bk = JsonUtility.FromJson<TreeBackup>(File.ReadAllText(IRTreesJson));
            d.SetTreeInstances(bk.trees.Select(x => x.To()).ToArray(), false);
        }
        int pine = -1, bush = -1, bush2 = -1;
        var protos = d.treePrototypes;
        for (int i = 0; i < protos.Length; i++)
        {
            string p = protos[i].prefab ? AssetDatabase.GetAssetPath(protos[i].prefab) : "";
            if (p.Contains("SM_TreeMid")) pine = i;
            else if (p.Contains("SM_Bush01_A")) bush = i;
            else if (p.EndsWith("/SM_Bush.prefab")) bush2 = i;
        }
        var list = d.treeInstances.ToList();
        Vector3 o = t.transform.position, s = d.size;
        int trees = 0, bushes = 0;
        void Add(int proto, Vector3 w, float h)
        {
            if (proto < 0) return;
            float y = GroundY(w.x, w.z, w.y);
            list.Add(new TreeInstance
            {
                prototypeIndex = proto,
                position = new Vector3((w.x - o.x) / s.x, (y - o.y) / s.y, (w.z - o.z) / s.z),
                heightScale = h, widthScale = h, rotation = (float)(_irRnd.NextDouble() * Mathf.PI * 2f),
                color = Color.white, lightmapColor = Color.white,
            });
        }
        // pines planted between the buildings and against the walls (reference: trees INSIDE the works)
        foreach (var p in new[] {
            new Vector3(-237.5f, 0, -300.5f), new Vector3(-215.5f, 0, -301.5f), new Vector3(-269.5f, 0, -301f), new Vector3(-275.5f, 0, -246f),
            new Vector3(-181.5f, 0, -249f), new Vector3(-252f, 0, -222f), new Vector3(-231f, 0, -221f), new Vector3(-271f, 0, -224.5f),
            new Vector3(-205.5f, 0, -230.5f), new Vector3(-241.5f, 0, -276.5f), new Vector3(-199.5f, 0, -293f) })
            if (Free(p, 1.2f)) { Add(pine, p, 0.75f + (float)_irRnd.NextDouble() * 0.4f); trees++; }
        // bushes along the feet of the brick walls and building plinths
        var feet = new List<Vector3>();
        foreach (var b in _irBuildings.Where(b => b.size.x > 6f))
            for (int k = 0; k < 10; k++)
            {
                float u = (float)_irRnd.NextDouble();
                int sideI = _irRnd.Next(4);
                Vector3 p = sideI == 0 ? new Vector3(Mathf.Lerp(b.min.x, b.max.x, u), 0, b.min.z - 0.9f)
                          : sideI == 1 ? new Vector3(Mathf.Lerp(b.min.x, b.max.x, u), 0, b.max.z + 0.9f)
                          : sideI == 2 ? new Vector3(b.min.x - 0.9f, 0, Mathf.Lerp(b.min.z, b.max.z, u))
                                       : new Vector3(b.max.x + 0.9f, 0, Mathf.Lerp(b.min.z, b.max.z, u));
                feet.Add(p);
            }
        foreach (var p in feet)
        {
            bool ok = true;
            foreach (var a in _irAvoid) if ((new Vector2(a.x - p.x, a.z - p.z)).magnitude < 2.2f) { ok = false; break; }
            if (!ok || _irRnd.NextDouble() < 0.35) continue;
            Add(_irRnd.NextDouble() < 0.5 ? bush : (bush2 >= 0 ? bush2 : bush), p, 0.7f + (float)_irRnd.NextDouble() * 0.5f); bushes++;
        }
        d.SetTreeInstances(list.ToArray(), true);
        EditorUtility.SetDirty(d);

        // big rocks breaking through at the edges of the levels
        int nr = 0;
        foreach (var (p, sc2, ry) in new[] {
            (new Vector3(-275f, 0, -262f), 2.2f, 30f), (new Vector3(-245.5f, 0, -273.5f), 1.6f, 110f), (new Vector3(-269f, 0, -307f), 1.8f, 200f),
            (new Vector3(-186f, 0, -271f), 1.7f, 75f), (new Vector3(-212.5f, 0, -275.5f), 1.4f, 160f) })
        {
            if (!Free(p, 1.6f)) continue;
            var r = IRPlaceOn("Assets/Stylarts/StylizedCastleRuins/HDRP/Art/Prefabs/SM_Rock_03.prefab", rocks, p, ry, Vector3.one * sc2, true);
            if (r) { r.transform.position -= Vector3.up * 0.5f * sc2; nr++; }
        }
        return $"{trees} pines, {bushes} bushes (terrain trees), {nr} rocks";
    }

    static string RestoreTrees()
    {
        if (!File.Exists(IRTreesJson)) return "trees untouched";
        var t = YardTerrain(); if (t == null) return "terrain not found";
        var bk = JsonUtility.FromJson<TreeBackup>(File.ReadAllText(IRTreesJson));
        t.terrainData.SetTreeInstances(bk.trees.Select(x => x.To()).ToArray(), true);
        EditorUtility.SetDirty(t.terrainData);
        File.Move(IRTreesJson, IRTreesJson + "." + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".restored");
        return "trees restored";
    }

    // =====================================================================================================  cobbles

    static string PaintCobbles()
    {
        // the yard floors (flat ground of the two levels) get the same dry cobble layer as the Workers District;
        // slopes and cliffs keep their paint
        var t = YardTerrain(); if (t == null) return "no terrain for cobbles";
        var d = t.terrainData;
        const float X0 = -276f, X1 = -180f, Z0 = -313f, Z1 = -226f;
        int res = d.alphamapResolution; Vector3 o = t.transform.position;
        int ax = Mathf.Clamp(Mathf.FloorToInt((X0 - o.x) / d.size.x * res), 0, res - 1), az = Mathf.Clamp(Mathf.FloorToInt((Z0 - o.z) / d.size.z * res), 0, res - 1);
        int bx = Mathf.Clamp(Mathf.CeilToInt((X1 - o.x) / d.size.x * res), 0, res), bz = Mathf.Clamp(Mathf.CeilToInt((Z1 - o.z) / d.size.z * res), 0, res);
        int w = bx - ax, h = bz - az;
        if (w <= 0 || h <= 0) return "cobble region outside the terrain";
        string backup = Directory.Exists("TerrainBackups") ? Directory.GetFiles("TerrainBackups", Path.GetFileName(IRAlphaPrefix) + "*.alpha").OrderBy(x => x).FirstOrDefault() : null;
        var layers = d.terrainLayers;
        var cob = WorkersDistrictCobbles.Layer();
        if (backup == null)
        {
            backup = IRAlphaPrefix + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".alpha";
            var before = d.GetAlphamaps(ax, az, w, h);
            using (var bw = new BinaryWriter(File.Create(backup)))
            {
                bw.Write(t.name); bw.Write(ax); bw.Write(az); bw.Write(w); bw.Write(h); bw.Write(layers.Length);
                for (int z = 0; z < h; z++) for (int x = 0; x < w; x++) for (int k = 0; k < layers.Length; k++) bw.Write(before[z, x, k]);
            }
        }
        else RestoreCobbles(keepFile: true);   // rebuild: start from the original paint
        int dst = System.Array.IndexOf(d.terrainLayers, cob);
        if (dst < 0)
        {
            var nl = d.terrainLayers.ToList(); nl.Add(cob); d.terrainLayers = nl.ToArray(); dst = nl.Count - 1;
        }
        var a = d.GetAlphamaps(ax, az, w, h);
        int painted = 0;
        for (int z = 0; z < h; z++)
            for (int x = 0; x < w; x++)
            {
                float nx = (ax + x + 0.5f) / res, nz = (az + z + 0.5f) / res;
                float steep = d.GetSteepness(nx, nz);
                float wx = o.x + nx * d.size.x, wz = o.z + nz * d.size.z;
                // soft edge: full cobbles under 6 degrees, fading out by 14
                float k = Mathf.InverseLerp(14f, 6f, steep);
                float edge = Mathf.Min(Mathf.InverseLerp(X0, X0 + 3f, wx), Mathf.InverseLerp(X1, X1 - 3f, wx), Mathf.InverseLerp(Z0, Z0 + 3f, wz), Mathf.InverseLerp(Z1, Z1 - 3f, wz));
                k *= edge;
                if (k <= 0.01f) continue;
                for (int l = 0; l < a.GetLength(2); l++) a[z, x, l] *= (1f - k);
                a[z, x, dst] += k;
                painted++;
            }
        d.SetAlphamaps(ax, az, a);
        EditorUtility.SetDirty(d);
        return $"cobbles on {painted} texels of {t.name}";
    }

    static string RestoreCobbles(bool keepFile = false)
    {
        if (!Directory.Exists("TerrainBackups")) return "paint untouched";
        string f = Directory.GetFiles("TerrainBackups", Path.GetFileName(IRAlphaPrefix) + "*.alpha").OrderBy(x => x).FirstOrDefault();
        if (f == null) return "paint untouched";
        var t = YardTerrain(); if (t == null) return "terrain not found";
        var d = t.terrainData;
        using (var br = new BinaryReader(File.OpenRead(f)))
        {
            br.ReadString(); int ax = br.ReadInt32(), az = br.ReadInt32(), w = br.ReadInt32(), h = br.ReadInt32(), L = br.ReadInt32();
            int now = d.alphamapLayers;
            var a = new float[h, w, now];
            for (int z = 0; z < h; z++) for (int x = 0; x < w; x++) for (int k = 0; k < L; k++) { float v = br.ReadSingle(); if (k < now) a[z, x, k] = v; }
            d.SetAlphamaps(ax, az, a);
        }
        EditorUtility.SetDirty(d);
        if (!keepFile) File.Move(f, f + "." + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".restored");
        return "old ground paint restored";
    }

    // =====================================================================================================  checks

    static string NpcCheck(Scene sc, Transform root)
    {
        Physics.SyncTransforms();
        var cols = root.GetComponentsInChildren<Collider>();
        int bad = 0; var sb = new System.Text.StringBuilder();
        foreach (var a in Object.FindObjectsByType<Animator>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (a.gameObject.scene != sc || a.GetComponentInChildren<SkinnedMeshRenderer>() == null) continue;
            Vector3 p = a.transform.position + Vector3.up;
            foreach (var c in cols)
                if (Vector3.Distance(c.ClosestPoint(p), p) < 0.5f) { sb.Append(" " + a.name + "@" + c.transform.parent?.name + "/" + c.name); bad++; break; }
        }
        return bad == 0 ? "no NPC inside the new pieces" : bad + " NPC(s) touching new pieces:" + sb;
    }
}
