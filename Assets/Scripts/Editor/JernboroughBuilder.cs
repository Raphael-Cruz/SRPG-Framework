using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds Jernborough, the Jernrail railway complex of the main quest "The Missing Shipment":
/// Tools > SRPG > Jernborough > Build Scene. Design: Docs/Jernborough.md.
///
/// Assets/Scenes/Jernborough.unity, far from the city at (6000, 0, 6000); north = +Z, east = +X (local metres from
/// the origin). Tracks run west-east: T1 (the train, z 40), T2 (45), T3 (58), T4 siding (63). The passenger platform
/// and the station building are south-west, the island platform sits between T2 and T3, the storage warehouse
/// (investigation A) north, the loading dock (B) south-east, the security post (C) north-east with the east gate to
/// the old service road. The tracks can only be crossed on the two plank crossings (x 50 and x 140).
///
/// Re-running rebuilds ONLY "Jernborough (generated)" - the logic root ("Jernborough Logic": district, spawn,
/// walkable area, lighting) is made once and then left alone, so anything tuned there by hand stays.
/// </summary>
public static partial class JernboroughBuilder
{
    public const string ScenePath = "Assets/Scenes/Jernborough.unity";
    public const string SceneName = "Jernborough";
    const string ArtDir = "Assets/Art/Jernborough";
    const string GenRootName = "Jernborough (generated)";
    const string LogicRootName = "Jernborough Logic";
    public static readonly Vector3 Origin = new Vector3(6000f, 0f, 6000f);
    const string L = "Assets/LeartesStudios/";

    // layout (local metres)
    public static readonly float[] TrackZ = { 40f, 45f, 58f, 63f };
    const float TrackX0 = -40f, TrackX1 = 240f;
    const float RailTop = 0.27f;          // top of the rails above the ground
    const float PlatformH = 0.3f;         // passenger / island platforms (a step)
    const float DockH = 0.3f;             // the loading dock: same level as the platforms (the crossings land on it)

    [MenuItem("Tools/SRPG/Jernborough/Build Scene")]
    public static void BuildScene()
    {
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool wasOpen = scene.IsValid() && scene.isLoaded;
        if (wasOpen && scene.isDirty) { Debug.LogError("[JernboroughBuilder] Save the Jernborough scene first."); return; }
        if (!File.Exists(ScenePath))
        {
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SaveScene(scene, ScenePath);
            wasOpen = true;   // keep it open to look at it
        }
        else if (!wasOpen) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);

        BuildInto(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (!scenes.Exists(s => s.path == ScenePath)) { scenes.Add(new EditorBuildSettingsScene(ScenePath, true)); EditorBuildSettings.scenes = scenes.ToArray(); }
        Debug.Log("[JernboroughBuilder] " + ScenePath + " built.");
    }

    public static void BuildInto(Scene scene)
    {
        Directory.CreateDirectory(ArtDir + "/Materials");
        Directory.CreateDirectory(ArtDir + "/Meshes");
        Directory.CreateDirectory(ArtDir + "/Terrain");
        MakeMaterials();

        Transform root = Root(scene, GenRootName);
        root.position = Origin;
        // the first builder made everything in one go: its ground mesh is the Terrain now, its dressing became separate parts
        foreach (string legacy in new[] { "Ground", "Dressing" })
        {
            Transform t = root.Find(legacy);
            if (t != null && t.GetComponent<GeneratedSection>() == null) Object.DestroyImmediate(t.gameObject);
        }

        // the ground: a real Terrain, made ONCE - sculpt and paint it freely, the builder never touches it again
        EnsureTerrain(scene);

        // every part below is rebuilt only while nobody has edited it (GeneratedSection: Locked, or changed by hand)
        _skipped.Clear(); _rebuilt.Clear();
        EnsureQuestAssets();
        EnsureTripAssets();
        Section(root, "Tracks", BuildTracks);
        Section(root, "Platforms", BuildPlatforms);
        Section(root, "Station", BuildStation);
        Section(root, "Train Shed", BuildTrainShed);
        Section(root, "A - Storage Warehouse", BuildWarehouse);
        Section(root, "B - Loading Dock", BuildLoadingDock);
        Section(root, "C - Security Post", BuildSecurityPost);
        Section(root, "Footbridge", BuildFootbridge);
        Section(root, "Perimeter", BuildPerimeter);
        Section(root, "Background", BuildBackground);
        Section(root, "The Train (placeholder)", BuildTrain);
        DressingMaterials();
        Section(root, "A - Warehouse Dressing", DressWarehouse);
        Section(root, "B - Dock Dressing", DressDock);
        Section(root, "C - Security Post Dressing", DressSecurityPost);
        Section(root, "Yard Dressing", DressYard);
        Section(root, "Smoke and Steam", BuildSmoke);
        Section(root, "People", BuildPeople);
        Section(root, "Quest - Investigation Spots", BuildInvestigationSpots);
        Section(root, "Quest - Train Home", BuildTrainHome);
        Debug.Log("[JernboroughBuilder] rebuilt: " + (_rebuilt.Count == 0 ? "nothing" : string.Join(", ", _rebuilt)) +
                  (_skipped.Count == 0 ? "" : "  |  KEPT (edited by hand or locked): " + string.Join(", ", _skipped)));

        Transform logic = Root(scene, LogicRootName);
        EnsureLogic(logic);
        EnsureLighting(scene, logic);
    }

    static readonly List<string> _skipped = new List<string>(), _rebuilt = new List<string>();

    /// <summary>(Re)builds one part of the yard - unless it is Locked or was edited by hand since the last build.</summary>
    static void Section(Transform root, string name, System.Action<Transform> build)
    {
        Transform old = root.Find(name);
        if (old != null)
        {
            var sec = old.GetComponent<GeneratedSection>();
            if (sec != null && (sec.locked || sec.EditedSinceBuild)) { _skipped.Add(name + (sec.locked ? " (locked)" : " (edited)")); return; }
            Object.DestroyImmediate(old.gameObject);
        }
        Transform g = Group(root, name);
        build(g);
        g.gameObject.AddComponent<GeneratedSection>().Stamp();
        _rebuilt.Add(name);
    }

    // =====================================================================================================  terrain (made once)

    const string TerrainRootName = "Jernborough Terrain";
    const float TerrX0 = -80f, TerrZ0 = -50f, TerrW = 360f, TerrD = 220f, TerrH = 40f, TerrSink = 10f;

    /// <summary>The ground: a Unity Terrain with its own TerrainData asset, flat at the yard level (y 0) and starting
    /// 10 m lower so it can be dug down as well as raised. Painted once: mud, gravel along the tracks, cobbles on the
    /// apron. Made only if the scene has no "Jernborough Terrain" - from then on it is yours to sculpt and paint.</summary>
    static void EnsureTerrain(Scene scene)
    {
        foreach (GameObject r in scene.GetRootGameObjects()) if (r.name == TerrainRootName) return;
        string path = ArtDir + "/Terrain/Jernborough_TerrainData.asset";
        var data = AssetDatabase.LoadAssetAtPath<TerrainData>(path);
        if (data == null)
        {
            data = new TerrainData();
            data.heightmapResolution = 513;
            data.alphamapResolution = 512;
            data.baseMapResolution = 512;
            data.SetDetailResolution(512, 16);
            data.size = new Vector3(TerrW, TerrH, TerrD);
            AssetDatabase.CreateAsset(data, path);

            int n = data.heightmapResolution;
            var h = new float[n, n];
            float flat = TerrSink / TerrH;
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) h[y, x] = flat;
            data.SetHeights(0, 0, h);

            data.terrainLayers = new[]
            {
                Layer("JB_TL_Mud", "ground_03", 4f),
                Layer("JB_TL_Gravel", "brick_broken_01", 2.5f),
                Layer("JB_TL_Cobbles", "asphalt_03", 3f),
            };
            int a = data.alphamapResolution;
            var m = new float[a, a, 3];
            for (int y = 0; y < a; y++)
                for (int x = 0; x < a; x++)
                {
                    float lx = TerrX0 + (x + 0.5f) / a * TerrW, lz = TerrZ0 + (y + 0.5f) / a * TerrD;
                    bool cobbles = (Mathf.Abs(lx - 115f) < 75f && Mathf.Abs(lz - 70f) < 4f) || (Mathf.Abs(lx - 176f) < 18f && Mathf.Abs(lz - 73f) < 9f);
                    float gravel = (lz > 36.5f && lz < 66.5f && lx > -42f && lx < 242f) ? 1f : 0f;
                    float noise = Mathf.PerlinNoise(lx * 0.06f, lz * 0.06f);
                    if (gravel == 0f && noise > 0.62f) gravel = Mathf.InverseLerp(0.62f, 0.8f, noise) * 0.6f;   // scattered gravel in the mud
                    float c = cobbles ? 1f : 0f;
                    float g = c > 0f ? 0f : gravel;
                    m[y, x, 0] = 1f - c - g; m[y, x, 1] = g; m[y, x, 2] = c;
                }
            data.SetAlphamaps(0, 0, m);
            EditorUtility.SetDirty(data);
        }
        GameObject go = Terrain.CreateTerrainGameObject(data);
        go.name = TerrainRootName;
        SceneManager.MoveGameObjectToScene(go, scene);
        go.transform.position = Origin + new Vector3(TerrX0, -TerrSink, TerrZ0);
        var t = go.GetComponent<Terrain>();
        t.materialTemplate = TerrainMaterial();
        t.drawInstanced = true;
        t.heightmapPixelError = 5f;
        t.basemapDistance = 200f;
        go.isStatic = true;
    }

    static TerrainLayer Layer(string name, string tex, float tile)
    {
        string path = ArtDir + "/Terrain/" + name + ".terrainlayer";
        var l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
        if (l != null) return l;
        l = new TerrainLayer { diffuseTexture = FindTex(tex), normalMapTexture = FindNormal(tex), tileSize = new Vector2(tile, tile) };
        AssetDatabase.CreateAsset(l, path);
        return l;
    }

    static Material TerrainMaterial()
    {
        string path = ArtDir + "/Materials/JB_Terrain.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit"));
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    // =====================================================================================================  materials

    static Material _ground, _ballast, _sleeper, _rail, _concrete, _brick, _brickDark, _planks, _iron, _roof, _apron, _glass, _darkWood, _stone;

    static void MakeMaterials()
    {
        _ground = Mat("JB_Ground", "ground_03", new Color(0.62f, 0.6f, 0.58f), 0.25f);
        _ballast = Mat("JB_Ballast", "brick_broken_01", new Color(0.55f, 0.53f, 0.52f), 0.15f);
        _sleeper = Mat("JB_Sleeper", "T_WoodenPlank_BC", new Color(0.45f, 0.4f, 0.36f), 0.15f);
        _rail = Mat("JB_Rail", "T_Metal_02_BC", new Color(0.38f, 0.33f, 0.3f), 0.55f, 0.8f);
        _concrete = Mat("JB_PlatformTop", "T_Concrete_B", new Color(0.72f, 0.7f, 0.68f), 0.3f);
        _brick = Mat("JB_Brick", "T_BrickWall01a_B", new Color(0.85f, 0.8f, 0.78f), 0.2f);
        _brickDark = Mat("JB_BrickDark", "T_BrickWall01a_B", new Color(0.55f, 0.5f, 0.5f), 0.2f);
        _planks = Mat("JB_Planks", "T_WoodenPlank_BC", new Color(0.7f, 0.65f, 0.6f), 0.25f);
        _darkWood = Mat("JB_DarkWood", "T_WoodenPlank_BC", new Color(0.4f, 0.36f, 0.33f), 0.2f);
        _iron = Mat("JB_Iron", "T_Metal_02_BC", new Color(0.3f, 0.29f, 0.29f), 0.45f, 0.75f);
        _roof = Mat("JB_Roof", "T_Metal_02_BC", new Color(0.36f, 0.34f, 0.33f), 0.35f, 0.4f);
        _apron = Mat("JB_Cobbles", "asphalt_03", new Color(0.62f, 0.62f, 0.62f), 0.35f);
        _stone = Mat("JB_Stone", "T_Concrete_B", new Color(0.5f, 0.49f, 0.48f), 0.2f);
        _glass = Mat("JB_SkylightGlass", null, new Color(0.62f, 0.68f, 0.7f, 0.55f), 0.85f, 0f, true);
    }

    static Material Mat(string name, string texName, Color tint, float smooth, float metal = 0f, bool transparent = false)
    {
        string path = ArtDir + "/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;   // made once: tweak it freely, the builder leaves it alone
        m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path);
        Texture2D tex = string.IsNullOrEmpty(texName) ? null : FindTex(texName);
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", tint);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", metal);
        Texture2D nrm = tex != null ? FindNormal(texName) : null;
        if (nrm != null) { m.SetTexture("_BumpMap", nrm); m.EnableKeyword("_NORMALMAP"); }
        else { m.SetTexture("_BumpMap", null); m.DisableKeyword("_NORMALMAP"); }
        if (transparent)
        {
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f); m.renderQueue = (int)RenderQueue.Transparent;
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        }
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    static Texture2D FindTex(string name)
    {
        foreach (string g in AssetDatabase.FindAssets(name + " t:Texture2D"))
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (Path.GetFileNameWithoutExtension(p) == name) return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }
        return null;
    }

    static Texture2D FindNormal(string baseName)
    {
        var tries = new List<string> { baseName + "_NRM", baseName + "_N" };
        if (baseName.EndsWith("_BC")) tries.Add(baseName.Substring(0, baseName.Length - 3) + "_N");
        if (baseName.EndsWith("_B")) tries.Add(baseName.Substring(0, baseName.Length - 2) + "_N");
        foreach (string t in tries)
        {
            Texture2D tex = FindTex(t);
            if (tex == null) continue;
            var imp = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(tex)) as TextureImporter;
            if (imp != null && imp.textureType == TextureImporterType.NormalMap) return tex;
        }
        return null;
    }

    // =====================================================================================================  tracks

    static void BuildTracks(Transform g)
    {
        var bed = new MB(2.5f); var sleepers = new MB(1.2f); var rails = new MB(2f);
        foreach (float z in TrackZ)
        {
            bed.Box(new Vector3((TrackX0 + TrackX1) * 0.5f, -0.02f, z), new Vector3(TrackX1 - TrackX0, 0.1f, 3.6f));
            for (float x = TrackX0 + 0.35f; x < TrackX1; x += 0.7f)
                sleepers.Box(new Vector3(x, 0.07f, z), new Vector3(0.24f, 0.12f, 2.6f));
            foreach (float side in new[] { -0.7175f, 0.7175f })
            {
                rails.Box(new Vector3((TrackX0 + TrackX1) * 0.5f, 0.14f, z + side), new Vector3(TrackX1 - TrackX0, 0.03f, 0.15f));   // foot
                rails.Box(new Vector3((TrackX0 + TrackX1) * 0.5f, 0.2f, z + side), new Vector3(TrackX1 - TrackX0, 0.1f, 0.03f));    // web
                rails.Box(new Vector3((TrackX0 + TrackX1) * 0.5f, RailTop - 0.02f, z + side), new Vector3(TrackX1 - TrackX0, 0.04f, 0.07f)); // head
            }
        }
        Visual(g, "Track Beds", bed, _ballast, "JB_TrackBeds");
        Visual(g, "Sleepers", sleepers, _sleeper, "JB_Sleepers");
        Visual(g, "Rails", rails, _rail, "JB_Rails");

        // buffer stops at the east end of the siding T4
        var buf = new MB(1f);
        buf.Box(new Vector3(195f, 0.6f, 63f), new Vector3(0.6f, 1.2f, 3.0f));
        buf.Box(new Vector3(194.6f, 0.9f, 62.2f), new Vector3(0.3f, 0.35f, 0.35f));
        buf.Box(new Vector3(194.6f, 0.9f, 63.8f), new Vector3(0.3f, 0.35f, 0.35f));
        Solid(g, "Buffer Stop T4", buf, _darkWood, "JB_BufferStop");

        // the two plank crossings - the only way over the tracks
        foreach (float cx in new[] { 50f, 140f })
        {
            var deck = new MB(2f);
            foreach (float z in TrackZ)
                for (float dz = -1.6f; dz <= 1.6f; dz += 0.4f)
                {
                    bool betweenRails = Mathf.Abs(dz) < 0.62f;
                    bool outside = Mathf.Abs(dz) > 0.82f;
                    if (!betweenRails && !outside) continue;   // the gap for the wheel flanges
                    deck.Box(new Vector3(cx, RailTop - 0.04f, z + dz), new Vector3(4.6f, 0.06f, 0.36f));
                }
            Visual(g, "Crossing x" + cx, deck, _planks, "JB_Crossing_" + cx);
            // walkable surface of the crossing (flat over the rails)
            var col = new GameObject("Crossing Walk x" + cx);
            col.transform.SetParent(g, false);
            col.transform.localPosition = new Vector3(cx, RailTop * 0.5f, 51.5f);
            col.AddComponent<BoxCollider>().size = new Vector3(4.6f, RailTop, 29f);
        }
    }

    // =====================================================================================================  platforms

    static void BuildPlatforms(Transform g)
    {
        // passenger platform (south of T1) and island platform (between T2 and T3)
        Platform(g, "Passenger Platform", new Vector3(47.5f, 0f, 33.6f), new Vector2(95f, 8f), PlatformH);
        Platform(g, "Island Platform", new Vector3(100f, 0f, 51.5f), new Vector2(92f, 6.2f), PlatformH);
    }

    static void Platform(Transform g, string name, Vector3 centre, Vector2 size, float h)
    {
        var top = new MB(3f); var side = new MB(2.5f); var coping = new MB(1f);
        top.Box(centre + Vector3.up * (h - 0.02f), new Vector3(size.x, 0.04f, size.y - 0.8f));
        side.Box(centre + Vector3.up * (h * 0.5f - 0.03f), new Vector3(size.x, h - 0.06f, size.y));
        coping.Box(centre + new Vector3(0f, h - 0.03f, size.y * 0.5f - 0.22f), new Vector3(size.x, 0.08f, 0.45f));
        coping.Box(centre + new Vector3(0f, h - 0.03f, -size.y * 0.5f + 0.22f), new Vector3(size.x, 0.08f, 0.45f));
        var pg = Group(g, name);
        Visual(pg, "Top", top, _concrete, "JB_" + name.Replace(" ", "") + "_Top");
        Visual(pg, "Sides", side, _brickDark, "JB_" + name.Replace(" ", "") + "_Sides");
        Visual(pg, "Coping", coping, _stone, "JB_" + name.Replace(" ", "") + "_Coping");
        var col = new GameObject("Collider"); col.transform.SetParent(pg, false);
        col.transform.localPosition = centre + Vector3.up * (h * 0.5f);
        col.AddComponent<BoxCollider>().size = new Vector3(size.x, h, size.y);
    }

    // =====================================================================================================  station

    static void BuildStation(Transform g)
    {
        // the station building: two storeys of the factory kit's brick wall panels, its door on the platform side
        const float sx0 = 18f, sx1 = 56f, sz0 = 17f, sz1 = 29f;
        string panel = L + "Art/Prefabs/SM_Wall_02.prefab";
        for (float x = sx0 + 2.15f; x < sx1; x += 4.3f) { Place(panel, g, new Vector3(x, 0f, sz1), 90f, Vector3.one); Place(panel, g, new Vector3(x, 0f, sz0), 90f, Vector3.one); }
        for (float z = sz0 + 2.15f; z < sz1; z += 4.3f) { Place(panel, g, new Vector3(sx0, 0f, z), 0f, Vector3.one); Place(panel, g, new Vector3(sx1, 0f, z), 0f, Vector3.one); }
        var sroof = new MB(3f);
        sroof.SlopedSlab(new Vector3((sx0 + sx1) * 0.5f, 9.1f, sz0 + 3f), new Vector2(sx1 - sx0 + 1.2f, 7f), 0.15f, -24f);
        sroof.SlopedSlab(new Vector3((sx0 + sx1) * 0.5f, 9.1f, sz1 - 3f), new Vector2(sx1 - sx0 + 1.2f, 7f), 0.15f, 24f);
        Visual(g, "Station Roof", sroof, _roof, "JB_StationRoof");
        var sg = new MB(3f);
        sg.Gable(new Vector3(sx0, 8f, (sz0 + sz1) * 0.5f), sz1 - sz0, 2.9f, 0.5f);
        sg.Gable(new Vector3(sx1, 8f, (sz0 + sz1) * 0.5f), sz1 - sz0, 2.9f, 0.5f);
        Visual(g, "Station Gables", sg, _brickDark, "JB_StationGables");
        var door = Place(L + "Art/Prefabs/SM_Wall_Entrance_Gate.prefab", g, new Vector3(30f, 0f, sz1 + 0.15f), 90f, new Vector3(1f, 0.5f, 0.55f));
        if (door != null) door.name = "Station Office Door";
        AddBoxAt(g, new Vector3((sx0 + sx1) * 0.5f, 4f, (sz0 + sz1) * 0.5f), new Vector3(sx1 - sx0, 8f, sz1 - sz0));

        // canopy over the passenger platform: iron posts, a sloped roof
        var posts = new MB(1f); var roof = new MB(2f);
        for (float x = 12f; x <= 66f; x += 6f)
        {
            posts.Box(new Vector3(x, PlatformH + 2.1f, 32.8f), new Vector3(0.22f, 4.2f, 0.22f));
            posts.Box(new Vector3(x, PlatformH + 4.0f, 34.1f), new Vector3(0.12f, 0.18f, 2.8f));   // bracket
        }
        roof.SlopedSlab(new Vector3(39f, PlatformH + 4.35f, 34.2f), new Vector2(57f, 6.2f), 0.12f, 8f);
        Visual(g, "Canopy Posts", posts, _iron, "JB_CanopyPosts");
        Visual(g, "Canopy Roof", roof, _roof, "JB_CanopyRoof");
        var colG = new GameObject("Canopy Post Colliders"); colG.transform.SetParent(g, false);
        for (float x = 12f; x <= 66f; x += 6f) { var c = new GameObject("Post"); c.transform.SetParent(colG.transform, false); c.transform.localPosition = new Vector3(x, 2f, 32.8f); c.AddComponent<BoxCollider>().size = new Vector3(0.3f, 4f, 0.3f); }
    }

    // =====================================================================================================  train shed (west end)

    static void BuildTrainShed(Transform g)
    {
        // big iron arches over the four tracks where the line leaves to the west - the hall the train came through
        for (float x = -36f; x <= 0f; x += 6f)
        {
            GameObject arc = Place(L + "Art/Prefabs/SM_Wall_Arc.prefab", g, new Vector3(x, 0f, 35.8f), 90f, new Vector3(3.9f, 1.35f, 1f));
            if (arc != null) arc.name = "Arch x" + x;
        }
        // its long brick side walls
        var walls = new MB(3f);
        walls.Box(new Vector3(-18f, 3.5f, 35.6f), new Vector3(40f, 7f, 0.6f));
        walls.Box(new Vector3(-18f, 3.5f, 67.4f), new Vector3(40f, 7f, 0.6f));
        Solid(g, "Shed Walls", walls, _brickDark, "JB_ShedWalls");
        // glazed roof between the arches
        var glass = new MB(4f);
        glass.SlopedSlab(new Vector3(-18f, 11.2f, 43.5f), new Vector2(40f, 16f), 0.05f, -22f);
        glass.SlopedSlab(new Vector3(-18f, 11.2f, 59.5f), new Vector2(40f, 16f), 0.05f, 22f);
        Visual(g, "Shed Glass Roof", glass, _glass, "JB_ShedRoof");
    }

    // =====================================================================================================  A - storage warehouse

    static void BuildWarehouse(Transform g)
    {
        const float x0 = 60f, x1 = 112f, z0 = 74f, z1 = 104f;
        string wall = L + "Art/Prefabs/SM_Wall_02.prefab";
        // south wall with the big arched gate in the middle (x 86)
        for (float x = x0 + 2.15f; x < x1; x += 4.3f)
        {
            if (Mathf.Abs(x - 86f) < 3.2f) continue;
            Place(wall, g, new Vector3(x, 0f, z0), 90f, Vector3.one);
        }
        // the doorway (open - the big doors were forced): a brick lintel over the gap
        var lintel = new MB(3f);
        lintel.Box(new Vector3(86f, 6.6f, z0), new Vector3(8.8f, 2.8f, 0.5f));
        Visual(g, "Doorway Lintel", lintel, _brickDark, "JB_WarehouseLintel");
        for (float x = x0 + 2.15f; x < x1; x += 4.3f) Place(wall, g, new Vector3(x, 0f, z1), 90f, Vector3.one);
        for (float z = z0 + 2.15f; z < z1; z += 4.3f) { Place(wall, g, new Vector3(x0, 0f, z), 0f, Vector3.one); Place(wall, g, new Vector3(x1, 0f, z), 0f, Vector3.one); }

        // colliders of the shell (the gate opening stays free)
        var cols = Group(g, "Shell Colliders");
        AddBoxAt(cols, new Vector3((x0 + 82.6f) * 0.5f, 4f, z0), new Vector3(82.6f - x0, 8f, 0.6f));
        AddBoxAt(cols, new Vector3((89.4f + x1) * 0.5f, 4f, z0), new Vector3(x1 - 89.4f, 8f, 0.6f));
        AddBoxAt(cols, new Vector3((x0 + x1) * 0.5f, 4f, z1), new Vector3(x1 - x0, 8f, 0.6f));
        AddBoxAt(cols, new Vector3(x0, 4f, (z0 + z1) * 0.5f), new Vector3(0.6f, 8f, z1 - z0));
        AddBoxAt(cols, new Vector3(x1, 4f, (z0 + z1) * 0.5f), new Vector3(0.6f, 8f, z1 - z0));

        // floor, a pitched roof with a skylight along the ridge
        var floor = new MB(3f);
        floor.Box(new Vector3((x0 + x1) * 0.5f, 0.03f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, 0.06f, z1 - z0));
        Visual(g, "Floor", floor, _stone, "JB_WarehouseFloor");
        var roof = new MB(3f); var sky = new MB(4f);
        float midZ = (z0 + z1) * 0.5f, half = (z1 - z0) * 0.5f;
        roof.SlopedSlab(new Vector3((x0 + x1) * 0.5f, 9.6f, z0 + half * 0.35f), new Vector2(x1 - x0 + 1f, half * 0.75f), 0.15f, -14f);
        roof.SlopedSlab(new Vector3((x0 + x1) * 0.5f, 9.6f, z1 - half * 0.35f), new Vector2(x1 - x0 + 1f, half * 0.75f), 0.15f, 14f);
        sky.SlopedSlab(new Vector3((x0 + x1) * 0.5f, 11.0f, midZ), new Vector2(x1 - x0 - 2f, half * 0.55f), 0.04f, 0f);
        Visual(g, "Roof", roof, _roof, "JB_WarehouseRoof");
        Visual(g, "Skylight", sky, _glass, "JB_WarehouseSkylight");
        var gables = new MB(3f);
        gables.Gable(new Vector3(x0, 8f, midZ), z1 - z0, 3.4f, 0.5f);
        gables.Gable(new Vector3(x1, 8f, midZ), z1 - z0, 3.4f, 0.5f);
        Visual(g, "Gables", gables, _brickDark, "JB_WarehouseGables");

        // inside: iron columns down the middle, roof trusses (racks and crates come with the dressing)
        for (float x = x0 + 8f; x < x1 - 4f; x += 8f)
        {
            Place(L + "Art/Prefabs/SM_Hbeam_8m.prefab", g, new Vector3(x, 0f, midZ - 5f), 0f, new Vector3(0.8f, 1.12f, 0.8f));
            Place(L + "Art/Prefabs/SM_Hbeam_8m.prefab", g, new Vector3(x, 0f, midZ + 5f), 0f, new Vector3(0.8f, 1.12f, 0.8f));
            AddBoxAt(cols, new Vector3(x, 4f, midZ - 5f), new Vector3(0.7f, 8f, 0.7f));
            AddBoxAt(cols, new Vector3(x, 4f, midZ + 5f), new Vector3(0.7f, 8f, 0.7f));
        }
        var truss = new MB(2f);
        for (float x = x0 + 8f; x < x1 - 4f; x += 8f)
            truss.Box(new Vector3(x, 8.9f, midZ), new Vector3(0.3f, 0.4f, z1 - z0 - 1f));
        Visual(g, "Trusses", truss, _iron, "JB_WarehouseTrusses");
    }

    // =====================================================================================================  B - loading dock

    static void BuildLoadingDock(Transform g)
    {
        // the loading dock along T1 (south side): the passenger platform carries on east as a plank-decked dock
        const float x0 = 95f, x1 = 162f, z0 = 29.6f, z1 = 37.6f;
        var top = new MB(2f); var side = new MB(2.5f);
        top.Box(new Vector3((x0 + x1) * 0.5f, DockH - 0.03f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, 0.06f, z1 - z0));
        side.Box(new Vector3((x0 + x1) * 0.5f, (DockH - 0.06f) * 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, DockH - 0.06f, z1 - z0));
        Visual(g, "Dock Deck", top, _planks, "JB_DockDeck");
        Visual(g, "Dock Walls", side, _stone, "JB_DockWalls");
        AddBoxAt(g, new Vector3((x0 + x1) * 0.5f, DockH * 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, DockH, z1 - z0));
        // the goods shed behind it (brick, the loading doors face the dock)
        var shed = new MB(3f);
        shed.Box(new Vector3((x0 + x1) * 0.5f, 4f, 18f), new Vector3(x1 - x0, 8f, 18f));
        Solid(g, "Goods Shed", shed, _brick, "JB_GoodsShed");
        var sroof = new MB(3f);
        sroof.SlopedSlab(new Vector3((x0 + x1) * 0.5f, 9.1f, 13.5f), new Vector2(x1 - x0 + 1f, 9.6f), 0.15f, -14f);
        sroof.SlopedSlab(new Vector3((x0 + x1) * 0.5f, 9.1f, 22.5f), new Vector2(x1 - x0 + 1f, 9.6f), 0.15f, 14f);
        Visual(g, "Goods Shed Roof", sroof, _roof, "JB_GoodsShedRoof");

        // the cranes (wrecked ones come with the dressing): Steampunk crane parts on iron posts
        foreach (float x in new[] { 115f, 135f, 152f })
        {
            var post = Place(L + "Art/Prefabs/SM_Hbeam_8m.prefab", g, new Vector3(x, DockH, 36f), 0f, new Vector3(0.9f, 0.7f, 0.9f));
            if (post != null) post.name = "Crane Post x" + x;
            var arm = Place(L + "Art/Prefabs/SM_Crane_Small.prefab", g, new Vector3(x, DockH + 5.8f, 38.5f), 0f, Vector3.one);
            if (arm != null) arm.name = "Crane Arm x" + x;
            // the attack: x135 torn down onto the deck, x152 hanging broken, x115 still standing
            if (x == 135f && post != null && arm != null)
            {
                post.transform.localRotation = Quaternion.Euler(0f, 0f, -14f);
                arm.transform.localPosition = new Vector3(131.5f, DockH + 1.45f, 34.4f);
                arm.transform.localRotation = Quaternion.Euler(0f, 82f, 11f);
            }
            if (x == 152f && arm != null) arm.transform.localRotation = Quaternion.Euler(28f, 12f, 0f);
        }
    }

    // =====================================================================================================  C - security post

    static void BuildSecurityPost(Transform g)
    {
        // a small brick guardhouse facing the yard, by the east gate
        var walls = new MB(2.5f);
        walls.Box(new Vector3(170f, 2f, 78f), new Vector3(10f, 4f, 7f));
        Solid(g, "Guardhouse", walls, _brick, "JB_Guardhouse");
        var roof = new MB(2f);
        roof.SlopedSlab(new Vector3(170f, 4.55f, 76.3f), new Vector2(11f, 4f), 0.12f, -16f);
        roof.SlopedSlab(new Vector3(170f, 4.55f, 79.7f), new Vector2(11f, 4f), 0.12f, 16f);
        Visual(g, "Guardhouse Roof", roof, _roof, "JB_GuardhouseRoof");
    }

    // =====================================================================================================  footbridge

    static void BuildFootbridge(Transform g)
    {
        // iron footbridge over the tracks (x 95), standing on the platforms and the apron - seen, not walked
        const float x = 95f, h = 7.2f;
        var deck = new MB(2f); var iron = new MB(1.5f);
        deck.Box(new Vector3(x, h, 52f), new Vector3(3.2f, 0.18f, 36f));
        foreach (float side in new[] { -1.5f, 1.5f })
        {
            iron.Box(new Vector3(x + side, h + 1.1f, 52f), new Vector3(0.14f, 0.14f, 36f));   // handrail
            iron.Box(new Vector3(x + side, h - 0.35f, 52f), new Vector3(0.2f, 0.5f, 36f));   // girder
            for (float z = 34.5f; z <= 69.5f; z += 2.5f) iron.Box(new Vector3(x + side, h + 0.55f, z), new Vector3(0.08f, 1.1f, 0.08f));
        }
        foreach (float z in new[] { 34.5f, 51.5f, 68f })
            foreach (float side in new[] { -1.4f, 1.4f })
            {
                iron.Box(new Vector3(x + side, h * 0.5f, z), new Vector3(0.3f, h, 0.3f));
                AddBoxAt(g, new Vector3(x + side, h * 0.5f, z), new Vector3(0.35f, h, 0.35f));
            }
        Visual(g, "Deck", deck, _planks, "JB_FootbridgeDeck");
        Visual(g, "Ironwork", iron, _iron, "JB_FootbridgeIron");
    }

    // =====================================================================================================  perimeter

    static void BuildPerimeter(Transform g)
    {
        var w = new MB(3f);
        // north wall behind the warehouse, south wall behind the station
        w.Box(new Vector3(85f, 2.2f, 112f), new Vector3(230f, 4.4f, 0.6f));
        w.Box(new Vector3(85f, 2.2f, 3f), new Vector3(230f, 4.4f, 0.6f));
        // east wall: openings for the tracks (z 36..67) and for the old service road (z 70..80)
        w.Box(new Vector3(200f, 2.2f, 19.5f), new Vector3(0.6f, 4.4f, 33f));
        w.Box(new Vector3(200f, 2.2f, 68.5f), new Vector3(0.6f, 4.4f, 3f));
        w.Box(new Vector3(200f, 2.2f, 96f), new Vector3(0.6f, 4.4f, 32f));
        // west: the train shed closes it, plus walls north/south of the shed
        w.Box(new Vector3(-40f, 2.2f, 19f), new Vector3(0.6f, 4.4f, 32f));
        w.Box(new Vector3(-40f, 2.2f, 90f), new Vector3(0.6f, 4.4f, 44f));
        Solid(g, "Yard Walls", w, _brickDark, "JB_YardWalls");

        // the east gate to the old service road (closed until the quest opens it)
        var gate = new MB(1.5f);
        gate.Box(new Vector3(200f, 1.3f, 75f), new Vector3(0.25f, 2.6f, 10f));
        gate.Box(new Vector3(200f, 2.9f, 70f), new Vector3(0.5f, 5.8f, 0.5f));
        gate.Box(new Vector3(200f, 2.9f, 80f), new Vector3(0.5f, 5.8f, 0.5f));
        var gateGo = Solid(g, "East Gate (closed)", gate, _darkWood, "JB_EastGate");
        gateGo.transform.SetSiblingIndex(0);
        OpensAtStage5(g, "Quest - East Gate Opens (stage 5)", gateGo);
    }

    // =====================================================================================================  background

    static void BuildBackground(Transform g)
    {
        // brick blocks and chimneys beyond the walls (not reachable): the town of Jernborough around the yard
        string bld = L + "RetroPoliceStation/Art/Prefabs/SM_BackgroundBuilding_04_LOD1.prefab";
        Place(bld, g, new Vector3(20f, 0f, 125f), 0f, Vector3.one);
        Place(bld, g, new Vector3(150f, 0f, 128f), 0f, new Vector3(1.1f, 1.2f, 1f));
        Place(bld, g, new Vector3(-10f, 0f, -12f), 180f, Vector3.one);
        Place(bld, g, new Vector3(190f, 0f, -14f), 180f, new Vector3(1.2f, 1.1f, 1f));
        var mass = new MB(4f);
        mass.Box(new Vector3(85f, 9f, 135f), new Vector3(60f, 18f, 14f));
        mass.Box(new Vector3(240f, 11f, 40f), new Vector3(16f, 22f, 70f));
        mass.Box(new Vector3(95f, 7f, -16f), new Vector3(70f, 14f, 12f));
        Visual(g, "Far Blocks", mass, _brickDark, "JB_FarBlocks");
        // factory chimneys (smoke comes with the dressing)
        var ch = new MB(3f);
        foreach (Vector3 p in new[] { new Vector3(70f, 0f, 140f), new Vector3(100f, 0f, 138f), new Vector3(175f, 0f, 135f), new Vector3(250f, 0f, 95f), new Vector3(-30f, 0f, 130f), new Vector3(130f, 0f, -22f) })
        {
            ch.Box(p + Vector3.up * 16f, new Vector3(2.6f, 32f, 2.6f));
            ch.Box(p + Vector3.up * 32.3f, new Vector3(3.1f, 0.6f, 3.1f));
        }
        Visual(g, "Chimneys", ch, _brick, "JB_Chimneys");
        // two tall cranes against the sky (Port City gantry, URP-safe parts only through the dressing pass)
    }

    // =====================================================================================================  the train

    static void BuildTrain(Transform g)
    {
        // PLACEHOLDER: the old Meshy model (a whole small train in one mesh). The continent's real train replaces it.
        var src = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/MeshyImports/Industrial District/LOCOMOTIVE.obj");
        if (src == null) return;
        var t = (GameObject)PrefabUtility.InstantiatePrefab(src);
        t.name = "Train (placeholder model)";
        t.transform.SetParent(g, false);
        t.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        t.transform.localScale = Vector3.one * 34f;
        t.transform.localPosition = Vector3.zero;
        var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/MeshyImports/Industrial District/Materials/locomotive_texture.mat");
        Bounds b = new Bounds();
        bool first = true;
        foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
        {
            if (mat != null) r.sharedMaterial = mat;
            if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
        }
        Vector3 want = g.TransformPoint(new Vector3(30f, RailTop, TrackZ[0]));
        t.transform.position += new Vector3(want.x - b.center.x, want.y - b.min.y, want.z - b.center.z);
        var col = new GameObject("Train Collider"); col.transform.SetParent(g, false);
        col.transform.localPosition = new Vector3(30f, 2.4f, TrackZ[0]);
        col.AddComponent<BoxCollider>().size = new Vector3(b.size.x, 4.8f, 3.2f);
    }

    // =====================================================================================================  logic (made once)

    static void EnsureLogic(Transform logic)
    {
        logic.position = Origin;
        var d = logic.GetComponent<ExplorationDistrict>();
        if (d == null)
        {
            d = logic.gameObject.AddComponent<ExplorationDistrict>();
            d.locationTitle = new LocalizedText("JERNBOROUGH", "JERNBOROUGH");
            d.locationSubtitle = new LocalizedText("Jernrail Station", "Estação da Jernrail");
            d.deactivateWhenAway = true;   // its sun/volume never mix with the city's (the scene is open next to the city in the Editor)
        }
        if (logic.Find("SpawnPoint") == null)
        {
            var sp = new GameObject("SpawnPoint");
            sp.transform.SetParent(logic, false);
            sp.transform.localPosition = new Vector3(24f, PlatformH + 0.02f, 35.5f);   // off the train's middle door
            sp.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        }
        if (logic.Find("Walkable Area") == null)
        {
            Transform w = Group(logic, "Walkable Area");
            Road(w, "Passenger Platform", 47.5f, 33.6f, 95f, 8f);
            Road(w, "Loading Dock", 128.5f, 33.6f, 67f, 8f);
            Road(w, "Crossing West", 50f, 51f, 4.2f, 40f);
            Road(w, "Crossing East", 140f, 51f, 4.2f, 40f);
            Road(w, "Island Platform", 100f, 51.5f, 92f, 6.2f);
            Road(w, "Apron", 115f, 70f, 150f, 8f);
            Road(w, "Warehouse Inside", 86f, 89f, 51f, 29f);
            Road(w, "Security Post", 176f, 73f, 36f, 18f);
        }
    }

    static void Road(Transform parent, string name, float cx, float cz, float sx, float sz)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(cx, 1f, cz);
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(sx, 2f, sz);
        go.AddComponent<RoadBounds>();
    }

    static void EnsureLighting(Scene scene, Transform logic)
    {
        // overcast industrial noon: soft cool sun, grey fog, desaturated grade
        Transform sunT = logic.Find("Sun");
        // made once: the sun, the volume, fog, ambient and sky are set up the first time only - tune them freely afterwards
        if (sunT != null) return;
        sunT = new GameObject("Sun").transform; sunT.SetParent(logic, false); sunT.gameObject.AddComponent<Light>();
        sunT.rotation = Quaternion.Euler(55f, -30f, 0f);
        var sun = sunT.GetComponent<Light>();
        sun.type = LightType.Directional; sun.color = new Color(0.9f, 0.9f, 0.92f); sun.intensity = 0.85f;
        sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.5f;
        if (logic.Find("Global Volume") == null)
        {
            string ppath = ArtDir + "/Jernborough_Volume.asset";
            var prof = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ppath);
            if (prof == null)
            {
                prof = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(prof, ppath);
                var tm = prof.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.ACES);
                var ca = prof.Add<ColorAdjustments>(true);
                ca.postExposure.Override(0.45f); ca.contrast.Override(12f); ca.saturation.Override(-28f); ca.colorFilter.Override(new Color(0.93f, 0.96f, 1f));
                var bl = prof.Add<Bloom>(true); bl.intensity.Override(0.25f); bl.threshold.Override(1.1f);
                var vg = prof.Add<Vignette>(true); vg.intensity.Override(0.28f); vg.smoothness.Override(0.45f);
                foreach (var c in prof.components) { c.name = c.GetType().Name; AssetDatabase.AddObjectToAsset(c, prof); }
                EditorUtility.SetDirty(prof);
            }
            var v = new GameObject("Global Volume"); v.transform.SetParent(logic, false);
            var vol = v.AddComponent<Volume>(); vol.isGlobal = true; vol.priority = 1; vol.sharedProfile = prof;
        }
        // scene render settings (fog, ambient, sky): applied while the scene is the active one
        Scene prev = SceneManager.GetActiveScene();
        SceneManager.SetActiveScene(scene);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.0045f;
        RenderSettings.fogColor = new Color(0.6f, 0.61f, 0.62f);
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.95f, 0.97f, 1.0f);
        RenderSettings.ambientEquatorColor = new Color(0.78f, 0.78f, 0.78f);
        RenderSettings.ambientGroundColor = new Color(0.42f, 0.4f, 0.38f);
        // overcast sky: a panorama painted here (grey cloud layers, lighter at the horizon) - no landscape in it
        string skyPath = ArtDir + "/Materials/JB_Sky.mat";
        var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
        Shader panoSh = Shader.Find("Skybox/Panoramic");
        if (sky == null) { sky = new Material(panoSh); AssetDatabase.CreateAsset(sky, skyPath); }
        if (sky.shader != panoSh) sky.shader = panoSh;
        sky.SetTexture("_MainTex", OvercastSky());
        sky.SetFloat("_Mapping", 1f); sky.SetFloat("_ImageType", 0f); sky.SetFloat("_MirrorOnBack", 0f);
        sky.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f)); sky.SetFloat("_Exposure", 1.0f); sky.SetFloat("_Rotation", 0f);
        EditorUtility.SetDirty(sky);
        RenderSettings.skybox = sky;
        foreach (Light l in logic.GetComponentsInChildren<Light>()) if (l.type == LightType.Directional) RenderSettings.sun = l;
        if (prev.IsValid() && prev.isLoaded) SceneManager.SetActiveScene(prev);
    }

    /// <summary>Paints (once) a 2048x1024 equirectangular overcast sky: layered grey clouds, a pale band at the horizon.</summary>
    static Texture2D OvercastSky()
    {
        string path = ArtDir + "/JB_SkyOvercast.png";
        var have = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (have != null) return have;
        const int W = 2048, H = 1024;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        var px = new Color[W * H];
        Color zenith = new Color(0.42f, 0.45f, 0.5f), horizon = new Color(0.74f, 0.75f, 0.76f), below = new Color(0.52f, 0.52f, 0.52f);
        for (int y = 0; y < H; y++)
        {
            float v = (float)y / (H - 1);               // 0 = straight down, 1 = straight up
            float elev = (v - 0.5f) * 2f;               // -1..1
            for (int x = 0; x < W; x++)
            {
                float u = (float)x / W;
                Color c;
                if (elev < 0f) c = Color.Lerp(horizon, below, Mathf.Clamp01(-elev * 6f));
                else
                {
                    Color baseC = Color.Lerp(horizon, zenith, Mathf.Pow(elev, 0.55f));
                    // clouds squashed towards the horizon, seamless around (blend of the wrapped copy)
                    float sq = 1f / Mathf.Max(0.08f, elev + 0.08f);
                    float n = 0f, amp = 0.5f, f = 1f;
                    for (int o = 0; o < 5; o++)
                    {
                        float ax = u * 6f * f, ay = elev * 3f * f * Mathf.Min(sq, 6f) * 0.35f + o * 7.3f;
                        float a = Mathf.PerlinNoise(ax, ay), b = Mathf.PerlinNoise(ax - 6f * f, ay);
                        n += amp * Mathf.Lerp(a, b, u);
                        amp *= 0.5f; f *= 2f;
                    }
                    float cloud = Mathf.SmoothStep(0.35f, 0.75f, n);
                    c = Color.Lerp(baseC * 1.04f, baseC * 0.78f, cloud);
                    c = Color.Lerp(c, horizon, Mathf.Clamp01(1f - elev * 8f) * 0.6f);   // haze at the horizon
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
        imp.textureCompression = TextureImporterCompression.CompressedHQ;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // =====================================================================================================  helpers

    static Transform Root(Scene scene, string name)
    {
        foreach (GameObject r in scene.GetRootGameObjects()) if (r.name == name) return r.transform;
        var go = new GameObject(name);
        SceneManager.MoveGameObjectToScene(go, scene);
        return go.transform;
    }

    static Transform Group(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    static GameObject Place(string path, Transform parent, Vector3 localPos, float rotY, Vector3 scale)
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (src == null) { Debug.LogWarning("[JernboroughBuilder] missing " + path); return null; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(src);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);
        go.transform.localScale = scale;
        go.isStatic = true;
        return go;
    }

    static void AddBox(Transform t, Vector3 centre, Vector3 size)
    {
        var c = t.gameObject.AddComponent<BoxCollider>();
        c.center = centre; c.size = size;
    }

    static void AddBoxAt(Transform parent, Vector3 localCentre, Vector3 size)
    {
        var go = new GameObject("Collider");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localCentre;
        go.AddComponent<BoxCollider>().size = size;
    }

    static GameObject Visual(Transform parent, string name, MB mb, Material mat, string meshName)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(mb.ToMesh(meshName), meshName);
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        go.isStatic = true;
        return go;
    }

    static GameObject Solid(Transform parent, string name, MB mb, Material mat, string meshName)
    {
        GameObject go = Visual(parent, name, mb, mat, meshName);
        go.AddComponent<MeshCollider>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
        return go;
    }

    static Mesh SaveMesh(Mesh m, string name)
    {
        string path = ArtDir + "/Meshes/" + name + ".asset";
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (old == null) { AssetDatabase.CreateAsset(m, path); return m; }
        EditorUtility.CopySerialized(m, old);   // same asset (GUID) - references stay valid
        Object.DestroyImmediate(m);
        return old;
    }

    /// <summary>Tiny mesh builder: boxes, sloped slabs, ramps and gables with world-scale UVs (1 tile = Tile m).</summary>
    partial class MB
    {
        readonly float _tile;
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector3> n = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> t = new List<int>();
        public MB(float tile) { _tile = Mathf.Max(0.1f, tile); }

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            for (int k = 0; k < 4; k++) n.Add(normal);
            // project on the plane most facing the normal
            Vector3 an = new Vector3(Mathf.Abs(normal.x), Mathf.Abs(normal.y), Mathf.Abs(normal.z));
            foreach (Vector3 p in new[] { a, b, c, d })
            {
                Vector2 u = an.y >= an.x && an.y >= an.z ? new Vector2(p.x, p.z) : an.x >= an.z ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
                uv.Add(u / _tile);
            }
            t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }

        public void Box(Vector3 c, Vector3 s)
        {
            Vector3 h = s * 0.5f;
            Vector3 p000 = c + new Vector3(-h.x, -h.y, -h.z), p100 = c + new Vector3(h.x, -h.y, -h.z), p010 = c + new Vector3(-h.x, h.y, -h.z), p110 = c + new Vector3(h.x, h.y, -h.z);
            Vector3 p001 = c + new Vector3(-h.x, -h.y, h.z), p101 = c + new Vector3(h.x, -h.y, h.z), p011 = c + new Vector3(-h.x, h.y, h.z), p111 = c + new Vector3(h.x, h.y, h.z);
            Quad(p010, p011, p111, p110, Vector3.up);
            Quad(p000, p100, p101, p001, Vector3.down);
            Quad(p000, p010, p110, p100, Vector3.back);
            Quad(p101, p111, p011, p001, Vector3.forward);
            Quad(p001, p011, p010, p000, Vector3.left);
            Quad(p100, p110, p111, p101, Vector3.right);
        }

        /// <summary>A flat slab tilted about the X axis (degrees; + = rising towards -Z), size x = length, y = depth.</summary>
        public void SlopedSlab(Vector3 c, Vector2 size, float thick, float tiltDeg)
        {
            Quaternion q = Quaternion.Euler(tiltDeg, 0f, 0f);
            Vector3 h = new Vector3(size.x * 0.5f, thick * 0.5f, size.y * 0.5f);
            Vector3 P(float x, float y, float z) => c + q * new Vector3(x * h.x, y * h.y, z * h.z);
            Vector3 up = q * Vector3.up, fw = q * Vector3.forward;
            Quad(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), up);
            Quad(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), -up);
            Quad(P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1), -fw);
            Quad(P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1), fw);
            Quad(P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1), Vector3.left);
            Quad(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), Vector3.right);
        }

        /// <summary>A solid ramp along X from a (low end, its top height) to b (high end), width along Z.</summary>
        public void Ramp(Vector3 a, Vector3 b, float width)
        {
            float z0 = a.z - width * 0.5f, z1 = a.z + width * 0.5f;
            Vector3 A0 = new Vector3(a.x, a.y, z0), A1 = new Vector3(a.x, a.y, z1), B0 = new Vector3(b.x, b.y, z0), B1 = new Vector3(b.x, b.y, z1);
            Vector3 a0 = new Vector3(a.x, 0f, z0), a1 = new Vector3(a.x, 0f, z1), b0 = new Vector3(b.x, 0f, z0), b1 = new Vector3(b.x, 0f, z1);
            Vector3 up = Vector3.Cross(new Vector3(0, 0, 1), B0 - A0).normalized; if (up.y < 0) up = -up;
            Quad(A0, A1, B1, B0, up);
            Quad(a0, A0, B0, b0, Vector3.back);
            Quad(b1, B1, A1, a1, Vector3.forward);
            Quad(a1, A1, A0, a0, Vector3.left);
        }

        /// <summary>The triangle on top of an end wall (at x), spanning 'span' along Z, rising 'rise' above y.</summary>
        public void Gable(Vector3 c, float span, float rise, float thick)
        {
            foreach (float side in new[] { -thick * 0.5f, thick * 0.5f })
            {
                int i = v.Count;
                Vector3 nn = side < 0 ? Vector3.left : Vector3.right;
                Vector3 p0 = c + new Vector3(side, 0f, -span * 0.5f), p1 = c + new Vector3(side, 0f, span * 0.5f), p2 = c + new Vector3(side, rise, 0f);
                v.Add(p0); v.Add(p1); v.Add(p2);
                for (int k = 0; k < 3; k++) { n.Add(nn); }
                uv.Add(new Vector2(p0.z, p0.y) / _tile); uv.Add(new Vector2(p1.z, p1.y) / _tile); uv.Add(new Vector2(p2.z, p2.y) / _tile);
                if (side < 0) { t.Add(i); t.Add(i + 2); t.Add(i + 1); } else { t.Add(i); t.Add(i + 1); t.Add(i + 2); }
            }
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name };
            if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds(); m.RecalculateTangents();
            return m;
        }
    }
}
