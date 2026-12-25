// Jernborough v2 (2026-12-18): the isolated rail outpost of "The Missing Shipment", rebuilt with the Kirkestrand
// techniques (kitbash from loose pack meshes, one object per piece, nature inside the industry, a mountain ring of
// cliffs and pines) and made for Gunnar's investigation. Design: Docs/Jernborough_v2.md.
//
// Four scenes, loaded together for the trip (the station lists the other three in CompanionScenes):
//   Jernborough            the station yard (exterior hub)              origin (6000, 0, 6000)
//   Jernborough_Warehouse  the goods warehouse (interior)               origin (7000, 0, 6000)
//   Jernborough_Lane       Railwaymen's Lane and the palisade (exterior) origin (6000, 0, 7000)
//   Jernborough_Office     the dispatch office (interior)               origin (7000, 0, 6200)
//
// Menus: Tools > SRPG > Jernborough v2 > ... Each build rebuilds ONLY its scene's two roots
// ("Jernborough v2 (generated)" and "Jernborough v2 Logic"); its generated meshes live in Assets/Art/JernboroughV2/Meshes/<scene>.
// The first build of the station archives the old scene as Assets/Scenes/Old/Jernborough_v1.unity (left untouched).
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public static partial class JernboroughBuilder
{
    const string V2Dir = "Assets/Art/JernboroughV2";
    const string V2GenRoot = "Jernborough v2 (generated)";
    const string V2LogicRoot = "Jernborough v2 Logic";
    public const string V2Station = "Jernborough", V2Ware = "Jernborough_Warehouse", V2Lane = "Jernborough_Lane", V2Office = "Jernborough_Office";
    static readonly Vector3 V2OStation = new Vector3(6000f, 0f, 6000f), V2OLane = new Vector3(6000f, 0f, 7000f),
                            V2OWare = new Vector3(7000f, 0f, 6000f), V2OOffice = new Vector3(7000f, 0f, 6200f);

    static System.Random _v2Rnd;
    static float VR(float a, float b) => a + (float)_v2Rnd.NextDouble() * (b - a);

    // =====================================================================================================  menus

    // The menus that rebuilt whole scenes are gone on purpose (2026-12-22): the scenes are edited by hand now, and a
    // rebuild would wipe that work.

    public static string V2BuildScene(string name)
    {
        if (name == V2Station) V2ArchiveV1();
        Scene scene = V2Open(name);
        if (scene.isDirty && !_v2AllowDirty) return name + ": save the scene first (it has unsaved changes)";
        V2Init(name);
        EnsureQuestAssets();

        // my own roots only: everything else in the scene stays
        foreach (GameObject r in scene.GetRootGameObjects())
            if (r.name == V2GenRoot || r.name == V2LogicRoot) Object.DestroyImmediate(r);
        if (name == V2Station)   // the v1 content lives on in Assets/Scenes/Old/Jernborough_v1.unity
            foreach (GameObject r in scene.GetRootGameObjects())
                if (r.name == GenRootName || r.name == LogicRootName || r.name == TerrainRootName) Object.DestroyImmediate(r);

        Transform gen = Root(scene, V2GenRoot), logic = Root(scene, V2LogicRoot);
        string res;
        switch (name)
        {
            case V2Station: gen.position = logic.position = V2OStation; res = V2Station_Build(scene, gen, logic); break;
            case V2Ware: gen.position = logic.position = V2OWare; res = V2Ware_Build(scene, gen, logic); break;
            case V2Lane: gen.position = logic.position = V2OLane; res = V2Lane_Build(scene, gen, logic); break;
            default: gen.position = logic.position = V2OOffice; res = V2Office_Build(scene, gen, logic); break;
        }
        // this place's sun, volume and rain only while the player is here (the scenes stay loaded side by side)
        var dist = logic.GetComponent<ExplorationDistrict>();
        if (dist != null)
            foreach (Transform c in logic)
                if ((c.name == "Sun" || c.name == "Global Volume" || c.name == "Rain") && !dist.onlyWhenHere.Contains(c.gameObject)) dist.onlyWhenHere.Add(c.gameObject);
        foreach (Transform t in gen.GetComponentsInChildren<Transform>(true))
            if (t.GetComponent<ParticleSystem>() == null && t.GetComponent<Animator>() == null && t.GetComponentInParent<Animator>() == null) t.gameObject.isStatic = true;
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return name + ": " + res;
    }

    static bool _v2AllowDirty = true;   // the builder owns these scenes while they are being made

    static void V2ArchiveV1()
    {
        const string old = "Assets/Scenes/Old/Jernborough_v1.unity";
        if (File.Exists(old) || !File.Exists(ScenePath)) return;
        if (!AssetDatabase.IsValidFolder("Assets/Scenes/Old")) AssetDatabase.CreateFolder("Assets/Scenes", "Old");
        Scene s = SceneManager.GetSceneByPath(ScenePath);
        if (s.IsValid() && s.isLoaded && s.isDirty) EditorSceneManager.SaveScene(s);
        AssetDatabase.CopyAsset(ScenePath, old);
    }

    static Scene V2Open(string name)
    {
        string path = "Assets/Scenes/" + name + ".unity";
        Scene s = SceneManager.GetSceneByPath(path);
        if (!(s.IsValid() && s.isLoaded))
        {
            if (!File.Exists(path))
            {
                s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                EditorSceneManager.SaveScene(s, path);
            }
            else s = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        }
        var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (!list.Exists(x => x.path == path)) { list.Add(new EditorBuildSettingsScene(path, true)); EditorBuildSettings.scenes = list.ToArray(); }
        return s;
    }

    /// <summary>Per scene: fresh generated meshes, the shared V2 materials (made once), smoke.</summary>
    static void V2Init(string scene)
    {
        _v2Terr = null;
        _v2Rnd = new System.Random(scene.GetHashCode() & 0xffff);
        _irRnd = new System.Random(1218);
        _irBuildings.Clear();
        foreach (string d in new[] { V2Dir, V2Dir + "/Materials", V2Dir + "/Meshes", V2Dir + "/Terrain", V2Dir + "/Textures" }) Directory.CreateDirectory(d);
        string meshes = V2Dir + "/Meshes/" + scene;
        if (AssetDatabase.IsValidFolder(meshes)) AssetDatabase.DeleteAsset(meshes);   // only this builder's own output
        Directory.CreateDirectory(meshes);
        AssetDatabase.Refresh();
        _pieceBase = meshes;
        _v2MeshDir = meshes;
        V2Materials();
        _smoke = SmokeMaterial();
        WorkersDistrictBuilder.KitReset();
    }

    static string _v2MeshDir;

    // =====================================================================================================  materials

    static Material _vBrick, _vBrickDark, _vStone, _vSlate, _vIron, _vWood, _vDarkWood, _vPlanks, _vWin, _vLit, _vGlow, _vGlass,
                    _vCoal, _vBallast, _vSleeper, _vRail, _vPlatform, _vMud, _vWet, _vCanvas, _vPaint, _vChalk, _vPaper, _vBrass,
                    _vBlack, _vRope, _vWater, _vGrime, _vPlaster, _vRed, _vLeather;

    static void V2Materials()
    {
        _vBrick = V2Mat("V2_Brick", "T_BrickWall01a_B", new Color(0.72f, 0.52f, 0.45f), 0.18f);
        _vBrickDark = V2Mat("V2_BrickDark", "T_BrickWall01a_B", new Color(0.42f, 0.33f, 0.31f), 0.18f);
        _vStone = V2Mat("V2_Stone", "T_Concrete_B", new Color(0.5f, 0.49f, 0.48f), 0.22f);
        _vSlate = V2Mat("V2_Slate", "T_Roof_01_Albedo", new Color(0.42f, 0.47f, 0.55f), 0.45f);
        _vIron = V2Mat("V2_Iron", "T_Metal_02_BC", new Color(0.2f, 0.2f, 0.21f), 0.45f, 0.75f);
        _vWood = V2Mat("V2_DoorWood", "T_WoodenPlank_BC", new Color(0.38f, 0.3f, 0.25f), 0.25f);
        _vDarkWood = V2Mat("V2_DarkWood", "T_WoodenPlank_BC", new Color(0.26f, 0.22f, 0.2f), 0.22f);
        _vPlanks = V2Mat("V2_Planks", "T_WoodenPlank_BC", new Color(0.55f, 0.48f, 0.42f), 0.3f);
        _vWin = V2Mat("V2_WindowDark", null, new Color(0.05f, 0.06f, 0.08f), 0.9f);
        _vLit = V2Mat("V2_WindowLit", null, new Color(1f, 0.72f, 0.42f), 0.5f, 0f, false, new Color(1.6f, 0.95f, 0.45f));
        _vGlow = V2Mat("V2_FurnaceGlow", null, new Color(1f, 0.45f, 0.15f), 0.2f, 0f, false, new Color(3.2f, 1.1f, 0.25f));
        _vGlass = V2Mat("V2_Glass", null, new Color(0.5f, 0.58f, 0.62f, 0.45f), 0.92f, 0f, true);
        _vCoal = V2Mat("V2_Coal", "T_IND_Coal", new Color(0.32f, 0.31f, 0.31f), 0.35f);
        _vBallast = V2Mat("V2_Ballast", "brick_broken_01", new Color(0.42f, 0.4f, 0.39f), 0.2f);
        _vSleeper = V2Mat("V2_Sleeper", "T_WoodenPlank_BC", new Color(0.3f, 0.26f, 0.23f), 0.2f);
        _vRail = V2Mat("V2_Rail", "T_Metal_02_BC", new Color(0.36f, 0.32f, 0.3f), 0.7f, 0.85f);
        _vPlatform = V2Mat("V2_PlatformTop", "T_Concrete_B", new Color(0.55f, 0.54f, 0.53f), 0.55f);
        _vMud = V2Mat("V2_Mud", "ground_03", new Color(0.4f, 0.36f, 0.32f), 0.55f);
        _vWet = V2Mat("V2_Puddle", null, new Color(0.05f, 0.06f, 0.07f, 0.5f), 0.97f, 0.1f, true);
        _vCanvas = V2Mat("V2_Tarp", "T_WoodenPlank_BC", new Color(0.32f, 0.33f, 0.27f), 0.35f);
        _vPaint = V2Mat("V2_FreshPaint", null, new Color(0.18f, 0.24f, 0.2f), 0.4f);
        _vPaper = V2Mat("V2_Paper", null, new Color(0.86f, 0.82f, 0.7f), 0.15f);
        _vBrass = V2Mat("V2_Brass", null, new Color(0.62f, 0.46f, 0.2f), 0.7f, 0.9f);
        _vBlack = V2Mat("V2_Black", null, new Color(0.01f, 0.01f, 0.012f), 0.05f);
        _vRope = V2Mat("V2_Rope", null, new Color(0.45f, 0.38f, 0.27f), 0.15f);
        _vGrime = V2Mat("V2_Grime", "T_Concrete_B", new Color(0.3f, 0.29f, 0.28f), 0.3f);
        _vPlaster = V2Mat("V2_Plaster", "T_Concrete_B", new Color(0.66f, 0.62f, 0.55f), 0.12f);
        _vRed = V2Mat("V2_SignalRed", null, new Color(0.9f, 0.08f, 0.05f), 0.5f, 0f, false, new Color(3f, 0.2f, 0.1f));
        _vLeather = V2Mat("V2_Leather", null, new Color(0.25f, 0.16f, 0.11f), 0.35f);
        _vWater = V2Mat("V2_RiverWater", null, new Color(0.035f, 0.055f, 0.065f), 0.94f);
        // chalk: the investigation's generated chain mark, visible (not only in Instinct)
        _vChalk = AssetDatabase.LoadAssetAtPath<Material>(V2Dir + "/Materials/V2_ChalkMark.mat");
        if (_vChalk == null)
        {
            _vChalk = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            _vChalk.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Investigation/T_ChalkChain.png"));
            _vChalk.SetColor("_BaseColor", new Color(0.85f, 0.85f, 0.8f, 0.8f));
            _vChalk.SetFloat("_Surface", 1f); _vChalk.SetFloat("_Blend", 0f);
            _vChalk.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); _vChalk.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            _vChalk.SetFloat("_ZWrite", 0f); _vChalk.renderQueue = (int)RenderQueue.Transparent;
            _vChalk.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); _vChalk.SetOverrideTag("RenderType", "Transparent");
            AssetDatabase.CreateAsset(_vChalk, V2Dir + "/Materials/V2_ChalkMark.mat");
        }
        // the hall builder (IndustrialRebuild) draws with these
        _irBrick = _vBrick; _irBrickDark = _vBrickDark; _irStone = _vStone; _irSlate = _vSlate; _irIron = _vIron; _irWood = _vWood;
        _irDark = _vWin; _irLit = _vLit; _irGlow = _vGlow; _irGlass = _vGlass;
    }

    static Material V2Mat(string name, string tex, Color tint, float smooth, float metal = 0f, bool transparent = false, Color? emission = null)
    {
        string path = V2Dir + "/Materials/" + name + ".mat";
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

    // =====================================================================================================  pieces

    /// <summary>One editable piece made of generated boxes: its own object, its own mesh asset (one sub-mesh per material).</summary>
    class VP
    {
        public readonly GameObject go; readonly Dictionary<Material, MB> _parts = new Dictionary<Material, MB>(); readonly Vector3 _pivot;
        public VP(Transform parent, string name, Vector3 pivot) { go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = pivot; _pivot = pivot; }
        public MB this[Material m] { get { if (!_parts.TryGetValue(m, out MB mb)) { mb = new MB(m == _vBrick || m == _vBrickDark || m == _vSlate ? 3f : 1.5f); _parts[m] = mb; } return mb; } }
        public Vector3 Pivot => _pivot;
        /// <summary>Writes the mesh. collide: 0 none, 1 box (bounds), 2 mesh collider.</summary>
        public GameObject Done(int collide = 0)
        {
            var live = _parts.Where(p => p.Value.VertexCount > 0).ToList();
            if (live.Count == 0) return go;
            var ci = new CombineInstance[live.Count]; var tmp = new List<Mesh>();
            for (int i = 0; i < live.Count; i++) { Mesh m = live[i].Value.ToMesh("t"); tmp.Add(m); ci[i] = new CombineInstance { mesh = m, transform = Matrix4x4.Translate(-_pivot) }; }
            var mesh = new Mesh { name = go.name.Replace(" ", "_"), indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(ci, false, true); mesh.RecalculateBounds();
            foreach (var m in tmp) Object.DestroyImmediate(m);
            string path = AssetDatabase.GenerateUniqueAssetPath(_v2MeshDir + "/" + mesh.name + ".asset");
            AssetDatabase.CreateAsset(mesh, path);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = live.Select(p => p.Key).ToArray();
            if (collide == 1) { var bc = go.AddComponent<BoxCollider>(); bc.center = mesh.bounds.center; bc.size = mesh.bounds.size; }
            else if (collide == 2) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }
    }

    /// <summary>A quick single-material piece.</summary>
    static GameObject VBox(Transform parent, string name, Vector3 c, Vector3 size, Material mat, int collide = 0, Quaternion? rot = null)
    {
        var p = new VP(parent, name, c);
        if (rot.HasValue) p[mat].OBox(c, size, rot.Value); else p[mat].Box(c, size);
        return p.Done(collide);
    }

    static GameObject VCol(Transform parent, string name, Vector3 c, Vector3 size, float rotY = 0f)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        go.transform.localPosition = c; go.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);
        go.AddComponent<BoxCollider>().size = size;
        return go;
    }

    static readonly Dictionary<string, string> _pfCache = new Dictionary<string, string>();

    /// <summary>A pack prefab by file name (optionally one whose path contains 'hint').</summary>
    static string Pf(string name, string hint = null)
    {
        string key = name + "|" + hint;
        if (_pfCache.TryGetValue(key, out string have)) return have;
        string best = null;
        foreach (string g in AssetDatabase.FindAssets(name + " t:Prefab"))
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (Path.GetFileNameWithoutExtension(p) != name) continue;
            if (hint != null && !p.Contains(hint)) continue;
            best = p; break;
        }
        if (best == null) Debug.LogWarning("[Jernborough v2] prefab not found: " + name + (hint != null ? " (" + hint + ")" : ""));
        _pfCache[key] = best;
        return best;
    }

    /// <summary>A pack prefab standing on y (local to parent), centred on xz, turned rotY, scaled.</summary>
    static GameObject Prop(Transform parent, string name, string hint, Vector3 at, float rotY, float scale = 1f, bool collide = true)
    {
        if (name == null) return null;
        string p = Pf(name, hint);
        if (p == null) return null;
        var go = PlaceOn(p, parent, at, Quaternion.Euler(0f, rotY, 0f), Vector3.one * scale, collide);
        if (go != null) go.isStatic = true;
        return go;
    }

    static GameObject PropFit(Transform parent, string name, string hint, Vector3 at, float rotY, Vector3 size, bool collide = true)
    {
        var go = Prop(parent, name, hint, at, rotY, 1f, false);
        if (go == null) return null;
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return go;
        Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        Vector3 local = Quaternion.Inverse(go.transform.rotation) * b.size;
        local = new Vector3(Mathf.Abs(local.x), Mathf.Abs(local.y), Mathf.Abs(local.z));
        go.transform.localScale = new Vector3(size.x / Mathf.Max(0.01f, local.x), size.y / Mathf.Max(0.01f, local.y), size.z / Mathf.Max(0.01f, local.z));
        rs = go.GetComponentsInChildren<Renderer>();
        b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        Vector3 want = parent.TransformPoint(at);
        go.transform.position += new Vector3(want.x - b.center.x, want.y - b.min.y, want.z - b.center.z);
        if (collide) { var c = go.AddComponent<BoxCollider>(); c.center = go.transform.InverseTransformPoint(b.center + new Vector3(want.x - b.center.x, want.y - b.min.y, want.z - b.center.z)); Vector3 s = go.transform.InverseTransformVector(b.size); c.size = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)); }
        return go;
    }

    static void V2Light(Transform parent, string name, Vector3 local, Color c, float range, float intensity, bool shadows = false)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = local;
        var l = go.AddComponent<Light>(); l.type = LightType.Point; l.color = c; l.range = range; l.intensity = intensity;
        l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
    }

    static readonly Color Warm = new Color(1f, 0.68f, 0.38f), Fire = new Color(1f, 0.5f, 0.2f), Cold = new Color(0.55f, 0.65f, 0.85f);

    /// <summary>A street lantern: wooden post, arm and a kit lantern with a warm light (the Workers District lamp).</summary>
    static void V2Lantern(Transform parent, string name, Vector3 at, float rotY, float height = 3.4f)
    {
        var g = Group(parent, name); g.localPosition = at; g.localRotation = Quaternion.Euler(0f, rotY, 0f);
        var p = new VP(g, "Post", Vector3.zero);
        p[_vDarkWood].Box(new Vector3(0f, height * 0.5f, 0f), new Vector3(0.18f, height, 0.18f));
        p[_vDarkWood].Box(new Vector3(0f, height - 0.15f, 0.42f), new Vector3(0.12f, 0.12f, 0.95f));
        p[_vDarkWood].OBox(new Vector3(0f, height - 0.45f, 0.22f), new Vector3(0.08f, 0.55f, 0.08f), Quaternion.Euler(-45f, 0f, 0f));
        p[_vStone].Box(new Vector3(0f, 0.12f, 0f), new Vector3(0.42f, 0.24f, 0.42f));
        p.Done(0);
        VCol(g, "Post Collider", new Vector3(0f, 1f, 0f), new Vector3(0.3f, 2f, 0.3f));
        string lp = Pf("SM_lantern", "DemonicVillage");
        if (lp != null) PlaceHang(lp, g, new Vector3(0f, height - 0.2f, 0.85f), 0f, Vector3.one);
        V2Light(g, "Lantern Light", new Vector3(0f, height - 0.55f, 0.85f), Warm, 13f, 13f);
    }

    /// <summary>A tall iron yard lamp with a hanging lamp and a cone of warm light.</summary>
    static void V2YardLamp(Transform parent, string name, Vector3 at, float rotY)
    {
        var g = Group(parent, name); g.localPosition = at; g.localRotation = Quaternion.Euler(0f, rotY, 0f);
        var p = new VP(g, "Mast", Vector3.zero);
        p[_vIron].Cylinder(Vector3.zero, 0.14f, 7.2f, 10);
        p[_vIron].Cylinder(Vector3.zero, 0.26f, 0.9f, 10);
        p[_vIron].Box(new Vector3(0f, 7.1f, 0.7f), new Vector3(0.1f, 0.1f, 1.5f));
        p[_vIron].Box(new Vector3(0f, 6.6f, 1.38f), new Vector3(0.36f, 0.4f, 0.36f));
        p[_vLit].Box(new Vector3(0f, 6.35f, 1.38f), new Vector3(0.28f, 0.12f, 0.28f));
        p.Done(0);
        VCol(g, "Mast Collider", new Vector3(0f, 1.5f, 0f), new Vector3(0.45f, 3f, 0.45f));
        var sp = new GameObject("Lamp Light"); sp.transform.SetParent(g, false); sp.transform.localPosition = new Vector3(0f, 6.2f, 1.38f);
        sp.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        var l = sp.AddComponent<Light>(); l.type = LightType.Spot; l.spotAngle = 120f; l.innerSpotAngle = 60f; l.range = 22f; l.intensity = 42f; l.color = Warm; l.shadows = LightShadows.None;
        V2Light(g, "Lamp Glow", new Vector3(0f, 6.1f, 1.38f), Warm, 4f, 1.2f);
    }

    static void V2Smoke(Transform parent, string name, Vector3 local, float scale, bool steam = false)
    {
        if (steam) Smoke(parent, name, local, new Color(0.9f, 0.9f, 0.92f, 0.45f), 4f * scale, 1.6f, 0.8f * scale, 3.5f * scale, 5f, 0.3f * scale);
        else Smoke(parent, name, local, new Color(0.22f, 0.21f, 0.21f, 0.6f), 12f, 2.2f, 2.4f * scale, 10f * scale, 3f, 0.6f * scale);
    }

    /// <summary>A round brick chimney with stone bands and its smoke.</summary>
    static void V2Chimney(Transform parent, string name, Vector3 at, float r, float h, bool smoke = true)
    {
        var p = new VP(parent, name, at);
        p[_vBrickDark].Cylinder(at, r * 1.3f, 3f, 16);
        p[_vBrickDark].Cylinder(at + Vector3.up * 3f, r, h - 3f, 16);
        p[_vStone].Cylinder(at + Vector3.up * 3f, r * 1.32f, 0.5f, 16);
        p[_vStone].Cylinder(at + Vector3.up * (h * 0.55f), r * 1.08f, 0.4f, 16);
        p[_vStone].Cylinder(at + Vector3.up * (h - 0.6f), r * 1.22f, 0.8f, 16);
        var go = p.Done(0);
        var cc = go.AddComponent<CapsuleCollider>(); cc.radius = r * 1.3f; cc.height = h; cc.center = new Vector3(0f, h * 0.5f, 0f);
        if (smoke) V2Smoke(go.transform, "Smoke", new Vector3(0f, h + 0.4f, 0f), r * 0.9f);
    }

    /// <summary>A muddy puddle (glossy dark disc) on the ground.</summary>
    static void V2Puddle(Transform parent, Vector3 at, float r)
    {
        var p = new VP(parent, "Puddle", at);
        p[_vWet].Disk(at + Vector3.up * 0.02f, r, 14, 0.45f, _v2Rnd);
        p.Done(0).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
    }

    /// <summary>A cluster of crates / barrels / sacks (the yard's high-density dressing).</summary>
    static void V2Clutter(Transform parent, string name, Vector3 at, float rotY, int n, float spread = 2.2f)
    {
        var g = Group(parent, name); g.localPosition = at; g.localRotation = Quaternion.Euler(0f, rotY, 0f);
        string[][] pool =
        {
            new[] { "SM_Wooden_Crate", "MedievalLakesideTown" }, new[] { "SM_Crate", "UnderwaterShip" }, new[] { "SM_Barrel_01", "MedievalLakesideTown" },
            new[] { "SM_Sack_01", "MedievalLakesideTown" }, new[] { "SM_Sack_02", "MedievalLakesideTown" }, new[] { "SM_Box01", "FireWatchTower" },
            new[] { "SM_Barrel", "FireWatchTower" }, new[] { "SM_WoodBox_02", "Dark_Fantasy_Church" },
        };
        var placed = new List<Vector3>();
        for (int i = 0; i < n; i++)
        {
            Vector3 p = Vector3.zero; bool ok = false;
            for (int k = 0; k < 12 && !ok; k++) { p = new Vector3(VR(-spread, spread), 0f, VR(-spread * 0.6f, spread * 0.6f)); ok = placed.All(q => (q - p).sqrMagnitude > 1.1f); }
            if (!ok) continue;
            placed.Add(p);
            var e = pool[_v2Rnd.Next(pool.Length)];
            Prop(g, e[0], e[1], p, VR(0f, 360f), 1f, true);
            if (e[0].Contains("Crate") && _v2Rnd.NextDouble() < 0.4) Prop(g, e[0], e[1], p + Vector3.up * 0.72f, VR(0f, 360f), 0.9f, false);
        }
    }

    // =====================================================================================================  terrain, mountains, trees

    /// <summary>A Unity Terrain of the given size (local rect x0,z0,w,d around the scene origin), heights from f(lx, lz)
    /// in metres above the yard (y 0), splat weights from paint(lx, lz, h, slope) -> 6 layers.</summary>
    static Terrain V2Terrain(Scene scene, Transform parent, string asset, Vector3 origin, float x0, float z0, float w, float d, float sink, float top,
                             System.Func<float, float, float> f, System.Func<float, float, float, float, float[]> paint)
    {
        string path = V2Dir + "/Terrain/" + asset + ".asset";
        // holes painted by hand (Paint Holes tool) survive a rebuild
        bool[,] keptHoles = null;
        var oldData = AssetDatabase.LoadAssetAtPath<TerrainData>(path);
        if (oldData != null)
        {
            int hr = oldData.holesResolution;
            if (hr == 512)
            {
                var hl = oldData.GetHoles(0, 0, hr, hr);
                foreach (bool solid in hl) if (!solid) { keptHoles = hl; break; }
            }
            AssetDatabase.DeleteAsset(path);
        }
        var data = new TerrainData { heightmapResolution = 513, alphamapResolution = 512, baseMapResolution = 512 };
        data.SetDetailResolution(256, 16);
        data.size = new Vector3(w, sink + top, d);
        AssetDatabase.CreateAsset(data, path);
        int n = data.heightmapResolution;
        var h = new float[n, n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float lx = x0 + x / (float)(n - 1) * w, lz = z0 + y / (float)(n - 1) * d;
                h[y, x] = Mathf.Clamp01((f(lx, lz) + sink) / (sink + top));
            }
        data.SetHeights(0, 0, h);
        if (keptHoles != null && data.holesResolution == keptHoles.GetLength(0)) data.SetHoles(0, 0, keptHoles);
        data.terrainLayers = new[]
        {
            AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/TerrainTextures/WorkersGround.terrainlayer"),                                   // 0 mud
            AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/TerrainTextures/TexturesPart01/textures/NewLayer.terrainlayer"),               // 1 gravel
            AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/NewLayer 7.terrainlayer"),                                                     // 2 wet cobbles
            AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/TerrainTextures/layer_GR_Moss1_ASGR_Moss1_N3d1cca0d6d0e9938.terrainlayer"),     // 3 moss / grass
            AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/TerrainTextures/layer_GR_Dirt1_ASGR_Dirt1_N3d1cca0d6d0e9938.terrainlayer"),     // 4 rock dirt
            AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/NewLayer 8.terrainlayer"),                                                     // 5 coal
        };
        int a = data.alphamapResolution;
        var m = new float[a, a, 6];
        for (int y = 0; y < a; y++)
            for (int x = 0; x < a; x++)
            {
                float nx = (x + 0.5f) / a, nz = (y + 0.5f) / a;
                float lx = x0 + nx * w, lz = z0 + nz * d;
                float hh = data.GetInterpolatedHeight(nx, nz) - sink;
                float slope = data.GetSteepness(nx, nz);
                float[] wts = paint(lx, lz, hh, slope);
                float sum = 0f; for (int k = 0; k < 6; k++) sum += wts[k];
                for (int k = 0; k < 6; k++) m[y, x, k] = sum > 0f ? wts[k] / sum : (k == 0 ? 1f : 0f);
            }
        data.SetAlphamaps(0, 0, m);
        EditorUtility.SetDirty(data);
        GameObject go = Terrain.CreateTerrainGameObject(data);
        go.name = "Terrain";
        SceneManager.MoveGameObjectToScene(go, scene);
        go.transform.SetParent(parent, true);
        go.transform.position = origin + new Vector3(x0, -sink, z0);
        var t = go.GetComponent<Terrain>();
        t.materialTemplate = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/TerrainLit.mat");
        t.drawInstanced = true; t.heightmapPixelError = 6f; t.basemapDistance = 220f;
        t.treeDistance = 900f; t.treeBillboardDistance = 160f; t.treeCrossFadeLength = 20f; t.treeMaximumFullLODCount = 200;
        Physics.SyncTransforms();
        _v2Terr = t;
        return t;
    }

    /// <summary>Pines and bushes on the slopes (terrain trees: cheap, instanced): where ok(lx, lz, h, slope) says.</summary>
    static int V2Trees(Terrain t, Vector3 origin, System.Func<float, float, float, float, float> density, int tries)
    {
        var data = t.terrainData;
        var protos = new List<TreePrototype>();
        foreach (string p in new[] { Pf("SM_TreeMid", "FireWatchTower"), Pf("SM_Tree_02", "StylizedCastleRuins"), Pf("SM_Bush", "FireWatchTower"), Pf("SM_Fern", "FireWatchTower") })
            if (p != null) protos.Add(new TreePrototype { prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p) });
        data.treePrototypes = protos.ToArray();
        var list = new List<TreeInstance>();
        Vector3 tp = t.transform.position;
        for (int i = 0; i < tries; i++)
        {
            float nx = (float)_v2Rnd.NextDouble(), nz = (float)_v2Rnd.NextDouble();
            float lx = tp.x - origin.x + nx * data.size.x, lz = tp.z - origin.z + nz * data.size.z;
            float h = data.GetInterpolatedHeight(nx, nz) + tp.y - origin.y, slope = data.GetSteepness(nx, nz);
            float dens = density(lx, lz, h, slope);
            if (dens <= 0f || _v2Rnd.NextDouble() > dens) continue;
            double r = _v2Rnd.NextDouble();
            int proto = r < 0.72 ? 0 : r < 0.84 ? 1 : r < 0.94 ? 2 : 3;
            if (proto >= protos.Count) proto = 0;
            float s = proto == 0 ? VR(0.8f, 1.35f) : VR(0.8f, 1.2f);
            list.Add(new TreeInstance { position = new Vector3(nx, data.GetInterpolatedHeight(nx, nz) / data.size.y, nz), prototypeIndex = proto, widthScale = s, heightScale = s * VR(0.9f, 1.15f), rotation = VR(0f, 6.28f), color = Color.white, lightmapColor = Color.white });
        }
        data.SetTreeInstances(list.ToArray(), true);
        t.Flush();
        return list.Count;
    }

    static Mesh _cliff1, _cliff2;
    static Material[] _cliffMats1, _cliffMats2;

    /// <summary>A big cliff rock (FireWatchTower cliffs, the LOD copies the Fortress Valley uses), base sunk to baseY, top at topY.</summary>
    static GameObject V2Cliff(Transform parent, string name, Vector3 world, float yaw, float scale, float baseY, float topY, bool tall)
    {
        if (_cliff1 == null)
        {
            _cliff1 = MeshOf("Assets/Prefabs/Structures/Fortress/Meshes/SM_Big_Cliff_1_MeshLOD.fbx");
            _cliff2 = MeshOf("Assets/Prefabs/Structures/Fortress/Meshes/SM_Big_Cliff_2_MeshLOD.fbx");
            _cliffMats1 = MatsOf("Assets/LeartesStudios/FireWatchTower/HDRP/Art/Prefabs/SM_Big_Cliff_1.prefab");
            _cliffMats2 = MatsOf("Assets/LeartesStudios/FireWatchTower/HDRP/Art/Prefabs/SM_Big_Cliff_2.prefab");
        }
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = tall ? _cliff2 : _cliff1;
        go.AddComponent<MeshRenderer>().sharedMaterials = tall ? _cliffMats2 : _cliffMats1;
        go.transform.position = world; go.transform.rotation = Quaternion.Euler(0f, yaw, 0f); go.transform.localScale = Vector3.one * scale;
        Bounds b = go.GetComponent<MeshRenderer>().bounds;
        if (_v2Terr != null)
        {   // on a slope the downhill side must reach the ground too
            float r = Mathf.Max(b.extents.x, b.extents.z) * 0.85f;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f;
                baseY = Mathf.Min(baseY, TerrainY(_v2Terr, world + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r)) - 3f);
            }
        }
        float want = Mathf.Max(4f, topY - baseY);
        go.transform.localScale = new Vector3(scale, scale * want / Mathf.Max(0.1f, b.size.y), scale);
        b = go.GetComponent<MeshRenderer>().bounds;
        go.transform.position += new Vector3(world.x - b.center.x, baseY - b.min.y, world.z - b.center.z);
        go.isStatic = true;
        return go;
    }

    static Terrain _v2Terr;

    static Mesh MeshOf(string path)
    {
        Mesh best = null;
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(path)) if (o is Mesh m && (best == null || m.vertexCount > best.vertexCount)) best = m;
        return best;
    }

    static Material[] MatsOf(string prefab)
    {
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(prefab);
        foreach (var mr in go.GetComponentsInChildren<MeshRenderer>(true)) if (!mr.name.Contains("_LOD") || mr.name.EndsWith("_LOD0")) return mr.sharedMaterials;
        return go.GetComponentInChildren<MeshRenderer>().sharedMaterials;
    }

    static float TerrainY(Terrain t, Vector3 world) => t.SampleHeight(world) + t.transform.position.y;

    /// <summary>A ribbon of water along a polyline (local points), at level y, width w.</summary>
    static GameObject V2River(Transform parent, string name, Vector3[] pts, float y, float w)
    {
        var mb = new MB(8f);
        for (int i = 0; i < pts.Length - 1; i++)
        {
            Vector3 a = pts[i], b = pts[i + 1], d = (b - a); d.y = 0f; float len = d.magnitude; d /= len;
            Vector3 side = Vector3.Cross(Vector3.up, d) * (w * 0.5f);
            Vector3 c = (a + b) * 0.5f; c.y = y;
            mb.OBox(c, new Vector3(w, 0.02f, len + w * 0.3f), Quaternion.LookRotation(d));
        }
        var p = new VP(parent, name, Vector3.zero);
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        Mesh m = mb.ToMesh(name.Replace(" ", "_"));
        AssetDatabase.CreateAsset(m, AssetDatabase.GenerateUniqueAssetPath(_v2MeshDir + "/" + m.name + ".asset"));
        go.AddComponent<MeshFilter>().sharedMesh = m;
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = _vWater != null ? _vWater : _vWet; mr.shadowCastingMode = ShadowCastingMode.Off;
        Object.DestroyImmediate(p.go);
        return go;
    }

    // =====================================================================================================  sky, light, rain

    /// <summary>The scene's light: a low dusk sun, the volume, fog, ambient, the painted dusk sky. Interiors: dim cool
    /// moonlight through the windows, warm lamps carry the room.</summary>
    static void V2Lighting(Scene scene, Transform logic, bool interior, bool night = false)
    {
        var sunT = new GameObject("Sun").transform; sunT.SetParent(logic, false);
        var sun = sunT.gameObject.AddComponent<Light>();
        sun.type = LightType.Directional; sun.shadows = LightShadows.Soft;
        if (interior) { sunT.rotation = Quaternion.Euler(38f, 120f, 0f); sun.color = new Color(0.55f, 0.62f, 0.8f); sun.intensity = 0.18f; sun.shadowStrength = 0.8f; }
        else if (night) { sunT.rotation = Quaternion.Euler(24f, 40f, 0f); sun.color = new Color(0.6f, 0.68f, 0.9f); sun.intensity = 0.42f; sun.shadowStrength = 0.6f; }   // the lane: the last light gone, moonlight over the roofs
        else { sunT.rotation = Quaternion.Euler(9f, 72f, 0f); sun.color = new Color(1f, 0.6f, 0.4f); sun.intensity = 1.35f; sun.shadowStrength = 0.75f; }

        string ppath = V2Dir + (interior ? "/JBV2_InteriorVolume.asset" : "/JBV2_DuskVolume.asset");
        var prof = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ppath);
        if (prof == null)
        {
            prof = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(prof, ppath);
            var tm = prof.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.ACES);
            var ca = prof.Add<ColorAdjustments>(true);
            ca.postExposure.Override(interior ? 0.55f : 0.35f); ca.contrast.Override(14f); ca.saturation.Override(-12f);
            ca.colorFilter.Override(interior ? new Color(1f, 0.95f, 0.9f) : new Color(0.96f, 0.95f, 1f));
            var wb = prof.Add<WhiteBalance>(true); wb.temperature.Override(interior ? 6f : -8f);
            var sm = prof.Add<ShadowsMidtonesHighlights>(true); sm.shadows.Override(new Vector4(0.9f, 0.95f, 1.1f, 0f)); sm.highlights.Override(new Vector4(1.06f, 1f, 0.92f, 0f));
            var bl = prof.Add<Bloom>(true); bl.intensity.Override(interior ? 0.55f : 0.7f); bl.threshold.Override(0.95f); bl.scatter.Override(0.72f);
            var vg = prof.Add<Vignette>(true); vg.intensity.Override(0.3f); vg.smoothness.Override(0.5f);
            foreach (var c in prof.components) { c.name = c.GetType().Name; AssetDatabase.AddObjectToAsset(c, prof); }
            EditorUtility.SetDirty(prof);
        }
        if (prof.TryGet<ColorAdjustments>(out var cadj)) { cadj.postExposure.Override(interior ? 0.75f : 0.8f); EditorUtility.SetDirty(prof); }
        var v = new GameObject("Global Volume"); v.transform.SetParent(logic, false);
        var vol = v.AddComponent<Volume>(); vol.isGlobal = true; vol.priority = 2; vol.sharedProfile = prof;

        Scene prev = SceneManager.GetActiveScene();
        SceneManager.SetActiveScene(scene);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = interior ? 0.006f : 0.0058f;
        RenderSettings.fogColor = interior ? new Color(0.09f, 0.08f, 0.08f) : new Color(0.34f, 0.33f, 0.38f);
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = interior ? new Color(0.3f, 0.3f, 0.34f) : night ? new Color(0.3f, 0.33f, 0.46f) : new Color(0.48f, 0.5f, 0.66f);
        RenderSettings.ambientEquatorColor = interior ? new Color(0.27f, 0.23f, 0.21f) : night ? new Color(0.26f, 0.24f, 0.28f) : new Color(0.44f, 0.37f, 0.37f);
        RenderSettings.ambientGroundColor = interior ? new Color(0.13f, 0.11f, 0.1f) : new Color(0.22f, 0.2f, 0.2f);
        string skyPath = V2Dir + "/Materials/JBV2_DuskSky.mat";
        var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
        if (sky == null)
        {
            sky = new Material(Shader.Find("Skybox/Panoramic")); AssetDatabase.CreateAsset(sky, skyPath);
            sky.SetTexture("_MainTex", V2DuskSky());
            sky.SetFloat("_Mapping", 1f); sky.SetFloat("_ImageType", 0f); sky.SetFloat("_MirrorOnBack", 0f);
            sky.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f)); sky.SetFloat("_Exposure", 1.05f); sky.SetFloat("_Rotation", 0f);
            EditorUtility.SetDirty(sky);
        }
        RenderSettings.skybox = sky;
        RenderSettings.sun = sun;
        if (prev.IsValid() && prev.isLoaded) SceneManager.SetActiveScene(prev);
    }

    /// <summary>Paints (once) a 2048x1024 dusk panorama: the sun's afterglow low in the west (yaw ~250), violet-blue
    /// overhead, heavy rain clouds torn open over the afterglow.</summary>
    static Texture2D V2DuskSky()
    {
        string path = V2Dir + "/Textures/T_JBV2_DuskSky.png";
        var have = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (have != null) return have;
        const int W = 2048, H = 1024;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        var px = new Color[W * H];
        Color zenith = new Color(0.13f, 0.15f, 0.27f), high = new Color(0.27f, 0.27f, 0.42f), glow = new Color(0.98f, 0.55f, 0.3f), horizon = new Color(0.55f, 0.42f, 0.45f), below = new Color(0.14f, 0.13f, 0.15f);
        float sunU = 252f / 360f;
        for (int y = 0; y < H; y++)
        {
            float v = (float)y / (H - 1), elev = (v - 0.5f) * 2f;
            for (int x = 0; x < W; x++)
            {
                float u = (float)x / W;
                float du = Mathf.Abs(u - sunU); du = Mathf.Min(du, 1f - du);          // 0 at the sun's bearing
                float toSun = Mathf.Exp(-du * du * 28f);
                Color c;
                if (elev < 0f) c = Color.Lerp(horizon * 0.8f, below, Mathf.Clamp01(-elev * 5f));
                else
                {
                    Color sky = Color.Lerp(horizon, high, Mathf.Pow(Mathf.Clamp01(elev * 3.2f), 0.7f));
                    sky = Color.Lerp(sky, zenith, Mathf.Clamp01((elev - 0.3f) * 1.6f));
                    sky = Color.Lerp(sky, glow, toSun * Mathf.Exp(-elev * 9f) * 0.95f);
                    float n = 0f, amp = 0.5f, f = 1f;
                    for (int o = 0; o < 5; o++)
                    {
                        float ax = u * 7f * f, ay = elev * 10f * f + o * 5.1f;
                        n += amp * Mathf.Lerp(Mathf.PerlinNoise(ax, ay), Mathf.PerlinNoise(ax - 7f * f, ay), u);
                        amp *= 0.5f; f *= 2.1f;
                    }
                    float cloud = Mathf.SmoothStep(0.38f, 0.72f, n) * Mathf.Clamp01(elev * 6f + 0.2f);
                    Color cloudC = Color.Lerp(new Color(0.16f, 0.15f, 0.2f), new Color(0.75f, 0.4f, 0.3f), toSun * Mathf.Exp(-elev * 4f));
                    c = Color.Lerp(sky, cloudC, cloud * 0.85f);
                }
                px[y * W + x] = c;
            }
        }
        tex.SetPixels(px); tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.wrapModeU = TextureWrapMode.Repeat; imp.wrapModeV = TextureWrapMode.Clamp; imp.mipmapEnabled = false;
        imp.textureCompression = TextureImporterCompression.CompressedHQ; imp.maxTextureSize = 2048;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    /// <summary>Drizzle around the camera (RainAroundCamera) with small splashes.</summary>
    static void V2Rain(Transform logic, float rate = 900f)
    {
        var go = new GameObject("Rain"); go.transform.SetParent(logic, false);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main; main.loop = true; main.prewarm = true; main.duration = 5f;
        main.startLifetime = 1.1f; main.startSpeed = 0f; main.startSize3D = true;
        main.startSizeX = 0.025f; main.startSizeY = 0.55f; main.startSizeZ = 1f;
        main.startColor = new Color(0.75f, 0.8f, 0.9f, 0.32f);
        main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 3000;
        var em = ps.emission; em.rateOverTime = rate;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(34f, 0.5f, 34f);
        var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-1.4f, -1.0f); vel.y = new ParticleSystem.MinMaxCurve(-12f, -10f); vel.z = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.035f; r.lengthScale = 1f;
        r.sharedMaterial = V2RainMat(); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        var rc = go.AddComponent<RainAroundCamera>();

        var sp = new GameObject("Rain Splashes"); sp.transform.SetParent(go.transform, false);
        var ss = sp.AddComponent<ParticleSystem>();
        var sm = ss.main; sm.loop = true; sm.startLifetime = 0.25f; sm.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
        sm.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f); sm.startColor = new Color(0.8f, 0.85f, 0.95f, 0.35f);
        sm.simulationSpace = ParticleSystemSimulationSpace.World; sm.maxParticles = 400; sm.gravityModifier = 0.6f;
        var se = ss.emission; se.rateOverTime = rate * 0.18f;
        var ssh = ss.shape; ssh.shapeType = ParticleSystemShapeType.Box; ssh.scale = new Vector3(20f, 0.05f, 20f); ssh.rotation = new Vector3(-90f, 0f, 0f);
        var sr = sp.GetComponent<ParticleSystemRenderer>(); sr.sharedMaterial = V2RainMat(); sr.shadowCastingMode = ShadowCastingMode.Off;
        rc.splashes = ss;
    }

    static Material V2RainMat()
    {
        string path = V2Dir + "/Materials/V2_Rain.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        string tp = V2Dir + "/Textures/T_RainStreak.png";
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(tp) == null)
        {
            var t = new Texture2D(16, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++) for (int x = 0; x < 16; x++)
                {
                    float ax = 1f - Mathf.Abs(x - 7.5f) / 7.5f, ay = Mathf.Sin(y / 63f * Mathf.PI);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Pow(ax, 3f) * ay));
                }
            t.Apply(); File.WriteAllBytes(tp, t.EncodeToPNG()); Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(tp);
            var imp = (TextureImporter)AssetImporter.GetAtPath(tp); imp.alphaIsTransparency = true; imp.wrapMode = TextureWrapMode.Clamp; imp.SaveAndReimport();
        }
        m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tp));
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f); m.renderQueue = (int)RenderQueue.Transparent;
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent");
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    // =====================================================================================================  logic

    /// <summary>The district on the logic root: title, camera, deactivate when away; Gunnar's PlayAsZone for stage 3.</summary>
    static ExplorationDistrict V2District(Transform logic, string en, string pt, string subEn, string subPt, bool interior, bool start)
    {
        var d = logic.gameObject.AddComponent<ExplorationDistrict>();
        d.locationTitle = new LocalizedText(en, pt);
        d.locationSubtitle = new LocalizedText(subEn, subPt);
        d.deactivateWhenAway = true;
        d.startHere = start;
        d.cameraStyle = ThirdPersonOrbitCamBasic.Style.FreeOrbit;
        d.walkOnly = interior;
        var z = logic.gameObject.AddComponent<PlayAsZone>();
        z.characterId = "Gunnar";
        z.model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player/World/Gunnar.prefab");
        z.when = QC(3, 3);
        z.takeOverHeader = new LocalizedText("GUNNAR INVESTIGATES", "GUNNAR INVESTIGA");
        z.takeOverText = new LocalizedText("You now play as Gunnar. Look for clues around Jernborough.", "Agora você joga com Gunnar. Procure pistas por Jernborough.");
        z.returnScene = V2Station; z.returnSpawn = "Report Spawn";
        return d;
    }

    static Transform V2Spawn(Transform logic, string name, Vector3 local, float yaw)
    {
        var sp = new GameObject(name); sp.transform.SetParent(logic, false);
        sp.transform.localPosition = local; sp.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        return sp.transform;
    }

    /// <summary>A door to another Jernborough scene: walk in and press E (prompt above it), arrive at its spawn point.</summary>
    static GameObject V2Door(Transform parent, string name, Vector3 local, Vector3 size, float yaw, string targetScene, string spawn, string promptEn, string promptPt)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        go.transform.localPosition = local; go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        var bc = go.AddComponent<BoxCollider>(); bc.isTrigger = true; bc.size = size;
        var door = go.AddComponent<SceneDoor>();
        var so = new SerializedObject(door);
        so.FindProperty("targetScene").stringValue = targetScene;
        so.FindProperty("spawnPointName").stringValue = spawn;
        so.FindProperty("loadMode").enumValueIndex = (int)LoadSceneMode.Additive;
        so.FindProperty("fadeOutTime").floatValue = 0.4f; so.FindProperty("fadeInTime").floatValue = 0.5f;
        // the floating "[E] ENTER" prompt
        var promptPf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/WarRoom/InteractPrompt.prefab");
        if (promptPf != null)
        {
            var pr = (GameObject)PrefabUtility.InstantiatePrefab(promptPf);
            pr.name = "Prompt";
            pr.transform.SetParent(go.transform, false); pr.transform.localPosition = new Vector3(0f, size.y * 0.5f + 0.4f, 0f);
            var ip = pr.GetComponent<InteractPrompt>();
            if (ip != null) { ip.label = new LocalizedText(promptEn, promptPt); so.FindProperty("prompt").objectReferenceValue = ip; }
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        return go;
    }

    /// <summary>Invisible walls along a closed polyline (local), height 6 m.</summary>
    static void V2Fence(Transform parent, string name, Vector3[] pts, bool closed)
    {
        var g = Group(parent, name);
        int n = closed ? pts.Length : pts.Length - 1;
        for (int i = 0; i < n; i++)
        {
            Vector3 a = pts[i], b = pts[(i + 1) % pts.Length], d = b - a; d.y = 0f;
            var c = new GameObject("Wall " + i); c.transform.SetParent(g, false);
            c.transform.localPosition = (a + b) * 0.5f + Vector3.up * 3f;
            c.transform.localRotation = Quaternion.LookRotation(d.normalized);
            c.AddComponent<BoxCollider>().size = new Vector3(0.6f, 8f, d.magnitude + 0.6f);
        }
    }

    // =====================================================================================================  NPCs

    static GameObject V2Npc(Transform g, string prefab, string name, Vector3 pos, float rotY, bool talkable = true)
    {
        var go = Npc(g, prefab, name, pos, rotY);
        if (go == null) return null;
        if (go.GetComponent<Collider>() == null)
        {
            var cc = go.AddComponent<CapsuleCollider>(); float s = Mathf.Max(0.0001f, go.transform.lossyScale.y);
            cc.height = 1.8f / s; cc.radius = 0.3f / s; cc.center = new Vector3(0f, 0.9f / s, 0f);
        }
        return go;
    }

    /// <summary>Shows the targets only while the condition is met (or hides them while it is).</summary>
    static QuestPresence V2Presence(Transform parent, string name, QuestCondition when, bool hideWhileMet, params GameObject[] targets)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        var p = go.AddComponent<QuestPresence>();
        p.when = when; p.alsoWhen = new QuestCondition(); p.hideWhileMet = hideWhileMet;
        p.targets = new List<GameObject>(targets.Where(t => t != null));
        p.notInFrontOfThePlayer = false;
        return p;
    }

    /// <summary>A clue in the scenery (Gunnar only): [E] EXAMINE, glows in Instinct.</summary>
    static ClueSpot V2Clue(Transform parent, string clueId, Vector3 local, float radius = 1.9f, string talk = null)
    {
        ClueData clue = V2ClueAsset(clueId);
        var go = new GameObject("Clue - " + (clue != null ? clue.title.en : clueId)); go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        var cs = go.AddComponent<ClueSpot>();
        cs.clue = clue; cs.radius = radius;
        cs.when = QC(3, 3);
        if (!string.IsNullOrEmpty(talk)) cs.talk = D(talk);
        return cs;
    }
}
