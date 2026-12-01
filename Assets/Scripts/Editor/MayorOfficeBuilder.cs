using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds the mayor's office (Kirkestrand's town hall), a place only visited in cutscenes (SceneVisit):
/// Tools > SRPG > Mayor's Office > Build Scene.
/// Assets/Scenes/MayorOffice.unity: a warm medieval office - wooden panelling with paintings and red banners at the
/// back, a stone wall with candle sconces, a red carpet, the mayor's big desk in the middle with books, scrolls and
/// candles, a chandelier, shelves, an armchair, a bench; the mayor behind the desk; the cutscene (VisitCutscene) with
/// its camera and the spots of Ivar and Mads in front of the desk.
/// If the scene exists, only "Office (generated)" is made again - everything else you added or tuned stays (the
/// cutscene, the mayor, the spots). The room sits far from the city (3000, 0, 3000).
/// </summary>
public static class MayorOfficeBuilder
{
    public const string ScenePath = "Assets/Scenes/MayorOffice.unity";
    public const string SceneName = "MayorOffice";
    const string ArtDir = "Assets/Art/MayorOffice";
    const string RoomRootName = "Office (generated)";
    public static readonly Vector3 Origin = new Vector3(3000f, 0f, 3000f);
    const float HX = 5f, HZ = 4.5f, H = 4.2f, T = 0.3f;
    const string L = "Assets/LeartesStudios/";

    [MenuItem("Tools/SRPG/Mayor's Office/Build Scene")]
    public static void BuildScene()
    {
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool wasOpen = scene.IsValid() && scene.isLoaded;
        if (wasOpen && scene.isDirty) { Debug.LogError("[MayorOfficeBuilder] Save the MayorOffice scene first."); return; }
        if (!File.Exists(ScenePath))
        {
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SaveScene(scene, ScenePath);
            wasOpen = false;
        }
        else if (!wasOpen) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);

        BuildInto(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        if (!wasOpen) EditorSceneManager.CloseScene(scene, true);

        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (!scenes.Exists(s => s.path == ScenePath)) { scenes.Add(new EditorBuildSettingsScene(ScenePath, true)); EditorBuildSettings.scenes = scenes.ToArray(); }
        Debug.Log("[MayorOfficeBuilder] " + ScenePath + " built.");
    }

    static Material _stone, _panel, _woodDark, _floor, _ceiling, _carpet, _iron, _glow, _paper, _velvet, _gold, _flags;
    static readonly List<Material> _paintings = new List<Material>();

    public static void BuildInto(Scene scene)
    {
        Directory.CreateDirectory(ArtDir + "/Materials");
        Directory.CreateDirectory(ArtDir + "/Meshes");
        MakeMaterials();

        foreach (GameObject r in scene.GetRootGameObjects()) if (r.name == RoomRootName) Object.DestroyImmediate(r);
        var go = new GameObject(RoomRootName);
        SceneManager.MoveGameObjectToScene(go, scene);
        go.transform.position = Origin;
        Transform room = go.transform;
        BuildShell(room);
        BuildFurniture(room);
        BuildLights(room);

        Transform logic = Root(scene, "Office Logic");
        EnsureDistrict(logic);
        EnsureMayor(logic);
        EnsureCutscene(logic);
        EnsureLighting(scene);
    }

    static Transform Root(Scene scene, string name)
    {
        foreach (GameObject r in scene.GetRootGameObjects()) if (r.name == name) return r.transform;
        var go = new GameObject(name);
        SceneManager.MoveGameObjectToScene(go, scene);
        go.transform.position = Origin;
        return go.transform;
    }

    // ---------------------------------------------------------------- materials

    static void MakeMaterials()
    {
        _stone = Mat("MO_Stone", L + "MedievalLakesideTown/HDRP/Art/Textures/T_MedievalStoneWall_01_BC.PNG", null, new Color(0.62f, 0.55f, 0.50f), 0.1f);
        _panel = Mat("MO_Panel", L + "Abandoned Village/Art/Textures/T_Wood_Albedo.PNG", L + "Abandoned Village/Art/Textures/T_Wood_Normal.png", new Color(0.55f, 0.30f, 0.20f), 0.25f);
        _woodDark = Mat("MO_WoodDark", L + "Abandoned Village/Art/Textures/T_Wood_Albedo.PNG", L + "Abandoned Village/Art/Textures/T_Wood_Normal.png", new Color(0.32f, 0.18f, 0.12f), 0.3f);
        _floor = Mat("MO_Floor2", L + "MedievalLakesideTown/HDRP/Art/Textures/T_CobbleStone_01B_B.PNG", null, new Color(0.42f, 0.36f, 0.31f), 0.2f);
        _ceiling = Mat("MO_Ceiling", L + "MedievalLakesideTown/HDRP/Art/Textures/T_Planks_BC.PNG", null, new Color(0.30f, 0.20f, 0.15f), 0.1f);
        _carpet = Mat("MO_Carpet2", L + "Dark_Fantasy_Church/HDRP/Art/Textures/T_Carpets_BC.PNG", null, new Color(1f, 0.92f, 0.88f), 0.05f);
        _flags = Mat("MO_Flags", L + "Dark_Fantasy_Church/HDRP/Art/Textures/T_Flags_BC.PNG", null, Color.white, 0.15f);
        _paintings.Clear();
        foreach (string n in new[] { "Painting_Kirkestrand", "Painting_Mountains", "Painting_Harbour" })
            _paintings.Add(Mat("MO_" + n, ArtDir + "/Paintings/" + n + ".png", null, new Color(0.9f, 0.85f, 0.8f), 0.35f));
        _iron = Mat("MO_Iron", null, null, new Color(0.09f, 0.08f, 0.08f), 0.35f, 0.8f);
        _paper = Mat("MO_Paper", null, null, new Color(0.85f, 0.78f, 0.62f), 0.05f);
        _velvet = Mat("MO_Banner", null, null, new Color(0.45f, 0.06f, 0.05f), 0.15f);
        _gold = Mat("MO_Gold", null, null, new Color(0.78f, 0.60f, 0.30f), 0.6f, 0.9f);
        _glow = Glow("MO_FlameGlow", new Color(1f, 0.70f, 0.36f), 7f);
    }

    static Material Mat(string name, string albedo, string normal, Color tint, float smooth, float metal = 0f)
    {
        string path = ArtDir + "/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", tint);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", metal);
        if (albedo != null) { var t = AssetDatabase.LoadAssetAtPath<Texture2D>(albedo); if (t != null) m.SetTexture("_BaseMap", t); }
        if (normal != null)
        {
            var imp = AssetImporter.GetAtPath(normal) as TextureImporter;
            var n = AssetDatabase.LoadAssetAtPath<Texture2D>(normal);
            if (n != null && imp != null && imp.textureType == TextureImporterType.NormalMap) { m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP"); }
        }
        m.enableInstancing = true;
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Material Glow(string name, Color c, float intensity)
    {
        string path = ArtDir + "/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", c);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", c * intensity);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    // ---------------------------------------------------------------- geometry helpers

    static GameObject Block(Transform parent, string name, Vector3 center, Vector3 size, Material mat, float tile = 2f, bool collider = false, Vector3 euler = default)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = center;
        go.transform.localEulerAngles = euler;
        go.AddComponent<MeshFilter>().sharedMesh = BoxMesh(size, tile);
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        if (collider) go.AddComponent<BoxCollider>().size = size;
        go.isStatic = true;
        return go;
    }

    static Mesh BoxMesh(Vector3 s, float tile)
    {
        string key = string.Format("MO_Box_{0:0.###}x{1:0.###}x{2:0.###}_t{3:0.##}", s.x, s.y, s.z, tile).Replace(',', '.');
        string path = ArtDir + "/Meshes/" + key + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) return existing;
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
        Vector3 h = s * 0.5f;
        void Face(Vector3 normal, Vector3 u, Vector3 w, float uLen, float wLen)
        {
            int i = v.Count;
            Vector3 c = Vector3.Scale(normal, h);
            Vector3 hu = u * (uLen * 0.5f), hw = w * (wLen * 0.5f);
            v.Add(c - hu - hw); v.Add(c + hu - hw); v.Add(c + hu + hw); v.Add(c - hu + hw);
            for (int k = 0; k < 4; k++) n.Add(normal);
            foreach (Vector3 p in new[] { v[i], v[i + 1], v[i + 2], v[i + 3] })
                uv.Add(new Vector2(Vector3.Dot(p + h, u), Vector3.Dot(p + h, w)) / tile);
            tris.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
        }
        Face(Vector3.forward, Vector3.left, Vector3.up, s.x, s.y);
        Face(Vector3.back, Vector3.right, Vector3.up, s.x, s.y);
        Face(Vector3.right, Vector3.forward, Vector3.up, s.z, s.y);
        Face(Vector3.left, Vector3.back, Vector3.up, s.z, s.y);
        Face(Vector3.up, Vector3.right, Vector3.forward, s.x, s.z);
        Face(Vector3.down, Vector3.right, Vector3.back, s.x, s.z);
        var mesh = new Mesh { name = key };
        mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0);
        mesh.RecalculateTangents(); mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    // a flat quad facing +Y (rotate it to stand), showing the whole texture once
    static GameObject Sheet(Transform parent, string name, Vector3 center, Vector2 size, Material mat, Vector3 euler) => Sheet(parent, name, center, size, mat, euler, new Rect(0, 0, 1, 1));

    static GameObject Sheet(Transform parent, string name, Vector3 center, Vector2 size, Material mat, Vector3 euler, Rect uvr)
    {
        string key = string.Format("MO_Quad_{0:0.###}x{1:0.###}_{2:0.###}_{3:0.###}_{4:0.###}_{5:0.###}", size.x, size.y, uvr.x, uvr.y, uvr.width, uvr.height).Replace(',', '.');
        string path = ArtDir + "/Meshes/" + key + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            float hx = size.x * 0.5f, hz = size.y * 0.5f;
            mesh = new Mesh { name = key };
            mesh.vertices = new[] { new Vector3(-hx, 0, -hz), new Vector3(hx, 0, -hz), new Vector3(hx, 0, hz), new Vector3(-hx, 0, hz) };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.uv = new[] { new Vector2(uvr.xMin, uvr.yMin), new Vector2(uvr.xMax, uvr.yMin), new Vector2(uvr.xMax, uvr.yMax), new Vector2(uvr.xMin, uvr.yMax) };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateTangents(); mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
        }
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = center; go.transform.localEulerAngles = euler;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = ShadowCastingMode.Off;
        go.isStatic = true;
        return go;
    }

    /// <summary>A prop from the asset packs with the bottom centre of its model on `floor` (local), turned `yaw`.
    /// `fit` > 0 scales it so its longest side is that many metres.</summary>
    static GameObject Prop(Transform parent, string prefab, Vector3 floor, float yaw, float fit = 0f, float scale = 1f, Vector3? tilt = null, string name = null)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(L + prefab + ".prefab");
        if (pf == null) { Debug.LogWarning("[MayorOfficeBuilder] missing prop " + prefab); return null; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
        if (name != null) go.name = name;
        go.transform.localRotation = Quaternion.Euler(tilt ?? Vector3.zero) * Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale *= scale;
        go.transform.localPosition = Vector3.zero;
        if (fit > 0f)
        {
            Bounds b0 = WorldBounds(go);
            float longest = Mathf.Max(b0.size.x, Mathf.Max(b0.size.y, b0.size.z));
            if (longest > 0.001f) go.transform.localScale *= fit / longest;
        }
        Bounds b = WorldBounds(go);
        Vector3 target = parent.TransformPoint(floor);
        go.transform.position += target - new Vector3(b.center.x, b.min.y, b.center.z);
        foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true)) Object.DestroyImmediate(ps.gameObject);
        foreach (var t in go.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;
        return go;
    }

    static Bounds WorldBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = rs[0].bounds;
        foreach (var r in rs) if (!(r is ParticleSystemRenderer)) b.Encapsulate(r.bounds);
        return b;
    }

    static float TopOf(GameObject go, Transform room) => go == null ? 0f : room.InverseTransformPoint(WorldBounds(go).max).y;

    // ---------------------------------------------------------------- the room

    static void BuildShell(Transform room)
    {
        var shell = new GameObject("Shell").transform; shell.SetParent(room, false);
        Block(shell, "Floor", new Vector3(0f, -0.15f, 0f), new Vector3(2 * HX + 2 * T, 0.3f, 2 * HZ + 2 * T), _floor, 1.6f, true);
        Block(shell, "Ceiling", new Vector3(0f, H + 0.08f, 0f), new Vector3(2 * HX + 2 * T, 0.16f, 2 * HZ + 2 * T), _ceiling, 2.5f);
        foreach (float x in new[] { -3.5f, -1.2f, 1.2f, 3.5f })
            Block(shell, "Beam " + x, new Vector3(x, H - 0.15f, 0f), new Vector3(0.3f, 0.3f, 2 * HZ), _woodDark, 1.5f);

        float wy = H * 0.5f;
        // BACK wall: wooden panelling up to 3.3 m, stone above
        Block(shell, "Back_Stone", new Vector3(0f, wy, HZ + T / 2), new Vector3(2 * HX + 2 * T, H, T), _stone, 2.5f, true);
        Block(shell, "Back_Panelling", new Vector3(0f, 1.65f, HZ - 0.04f), new Vector3(2 * HX, 3.3f, 0.08f), _panel, 1.2f);
        for (float x = -HX + 0.6f; x < HX; x += 1.2f)
            Block(shell, "Back_Batten " + x.ToString("0.0"), new Vector3(x, 1.65f, HZ - 0.1f), new Vector3(0.07f, 3.3f, 0.05f), _woodDark, 1f);
        Block(shell, "Back_Cap", new Vector3(0f, 3.33f, HZ - 0.12f), new Vector3(2 * HX, 0.1f, 0.18f), _woodDark, 1f);
        Block(shell, "Back_Skirting", new Vector3(0f, 0.1f, HZ - 0.11f), new Vector3(2 * HX, 0.2f, 0.12f), _woodDark, 1f);
        // RIGHT wall: big stone blocks
        Block(shell, "Right_Stone", new Vector3(HX + T / 2, wy, 0f), new Vector3(T, H, 2 * HZ + 2 * T), _stone, 2.2f, true);
        // LEFT wall: panelling, darker
        Block(shell, "Left_Stone", new Vector3(-HX - T / 2, wy, 0f), new Vector3(T, H, 2 * HZ + 2 * T), _stone, 2.5f, true);
        Block(shell, "Left_Panelling", new Vector3(-HX + 0.04f, 1.65f, 0f), new Vector3(0.08f, 3.3f, 2 * HZ), _panel, 1.2f);
        Block(shell, "Left_Cap", new Vector3(-HX + 0.12f, 3.33f, 0f), new Vector3(0.18f, 0.1f, 2 * HZ), _woodDark, 1f);
        // FRONT wall: behind the camera, only blocks the light
        var front = Block(shell, "Front", new Vector3(0f, wy, -HZ - T / 2), new Vector3(2 * HX + 2 * T, H, T), _stone, 2.5f, true);
        front.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.ShadowsOnly;

        // the carpet, a little askew
        var carpet = Sheet(shell, "Carpet", new Vector3(0.1f, 0.012f, -0.2f), new Vector2(4.4f, 6.4f), _carpet, new Vector3(0f, -8f, 0f), new Rect(0.345f, 0.02f, 0.64f, 0.96f));
        carpet.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
    }

    static void BuildFurniture(Transform room)
    {
        var f = new GameObject("Furniture").transform; f.SetParent(room, false);

        // ---- the mayor's desk: a heavy wooden counter, panelled front
        var desk = new GameObject("Desk").transform; desk.SetParent(f, false); desk.localPosition = new Vector3(0.2f, 0f, 0.9f);
        Block(desk, "Body", new Vector3(0f, 0.48f, 0f), new Vector3(2.8f, 0.96f, 0.9f), _woodDark, 1f, true);
        Block(desk, "Top", new Vector3(0f, 1.0f, 0f), new Vector3(3.0f, 0.08f, 1.05f), _panel, 1.2f);
        for (int i = 0; i < 4; i++)
            Block(desk, "FrontPanel " + i, new Vector3(-1.05f + i * 0.7f, 0.5f, -0.46f), new Vector3(0.56f, 0.66f, 0.03f), _panel, 0.8f);
        Block(desk, "Plinth", new Vector3(0f, 0.05f, 0f), new Vector3(2.9f, 0.1f, 0.98f), _woodDark, 1f);
        float top = 1.04f;
        Prop(desk, "Dark_Fantasy_Church/HDRP/Art/Prefabs/SM_Candle_Holder_01", new Vector3(-1.2f, top, 0.15f), 0f, 0.42f);
        Prop(desk, "Dark_Fantasy_Church/HDRP/Art/Prefabs/SM_Book_Open_01", new Vector3(-0.2f, top, -0.1f), 170f, 0.5f);
        Prop(desk, "Dark_Fantasy_Church/HDRP/Art/Prefabs/SM_Book_01", new Vector3(0.75f, top, 0.25f), 80f, 0.32f);
        Prop(desk, "Dark_Fantasy_Church/HDRP/Art/Prefabs/SM_Book_02", new Vector3(0.78f, top + 0.06f, 0.23f), 95f, 0.3f);
        Prop(desk, "Dark_Fantasy_Church/HDRP/Art/Prefabs/SM_scroll_01", new Vector3(1.1f, top, -0.05f), 30f, 0.45f);
        Prop(desk, "Dark_Fantasy_Church/HDRP/Art/Prefabs/SM_scroll_02", new Vector3(0.3f, top, 0.3f), -20f, 0.4f);
        Prop(desk, "Dark_Fantasy_Church/HDRP/Art/Prefabs/SM_Vase_01", new Vector3(-0.75f, top, 0.25f), 0f, 0.22f);
        Prop(desk, "FireWatchTower/HDRP/Art/Prefabs/SM_Paper01", new Vector3(0.35f, top, -0.2f), 12f, 0.3f);
        Flame(desk, new Vector3(-1.2f, top + 0.45f, 0.15f), 0.6f, 2.2f);

        // the mayor's chair behind the desk
        Prop(f, "FireWatchTower/HDRP/Art/Prefabs/SM_armchair", new Vector3(0.2f, 0f, 2.15f), 180f, 1.1f);

        // ---- the back wall: three paintings and two red banners
        var art = new GameObject("Wall Art").transform; art.SetParent(f, false);
        Painting(art, _paintings[0], new Vector3(-3.15f, 2.1f, HZ - 0.12f), new Vector2(1.5f, 1.07f));
        Painting(art, _paintings[1], new Vector3(0.2f, 2.25f, HZ - 0.12f), new Vector2(1.9f, 1.36f));
        Painting(art, _paintings[2], new Vector3(3.3f, 2.1f, HZ - 0.12f), new Vector2(1.5f, 1.07f));
        foreach (float x in new[] { -1.45f, 1.85f }) Banner(art, x);

        // ---- left side: shelves with books and jars, a chest of drawers, an armchair for guests
        Prop(f, "Dark_Fantasy_Church/HDRP/Art/Prefabs/SM_Shelf_01", new Vector3(-HX + 0.4f, 0f, 2.9f), 90f, 2.6f);
        Prop(f, "FireWatchTower/HDRP/Art/Prefabs/SM_Drawer", new Vector3(-HX + 0.4f, 0f, 0.6f), 90f, 1.2f);
        var dTop = TopOf(f.Find("SM_Drawer")?.gameObject, room);
        Prop(f, "Dark_Fantasy_Church/HDRP/Art/Prefabs/SM_Vase_03", new Vector3(-HX + 0.4f, dTop, 0.4f), 0f, 0.35f);
        Prop(f, "Dark_Fantasy_Church/HDRP/Art/Prefabs/SM_Vase_Pot_01", new Vector3(-HX + 0.55f, 0f, -1.1f), 0f, 0.6f);
        Prop(f, "FireWatchTower/HDRP/Art/Prefabs/SM_Chair_02", new Vector3(-3.1f, 0f, 1.2f), 120f, 1.0f);

        // ---- right side: a bench under the stone wall, a chest, vases
        Prop(f, "Dark_Fantasy_Church/HDRP/Art/Prefabs/SM_Bench_01", new Vector3(HX - 0.5f, 0f, 1.6f), 90f, 2.0f);
        Prop(f, "Dark_Fantasy_Church/HDRP/Art/Prefabs/SM_Chest", new Vector3(HX - 0.55f, 0f, 3.5f), -90f, 1.0f);
        Prop(f, "Dark_Fantasy_Church/HDRP/Art/Prefabs/SM_Vase_02", new Vector3(HX - 0.45f, 0f, -0.3f), 0f, 0.5f);
        Prop(f, "Dark_Fantasy_Church/HDRP/Art/Prefabs/SM_Vase_04", new Vector3(HX - 0.4f, 0f, -0.75f), 0f, 0.38f);
    }

    static void Painting(Transform parent, Material canvas, Vector3 at, Vector2 size)
    {
        var p = new GameObject("Painting").transform; p.SetParent(parent, false); p.localPosition = at;
        float fw = 0.09f;
        Block(p, "Back", new Vector3(0f, 0f, 0.02f), new Vector3(size.x + 2 * fw, size.y + 2 * fw, 0.03f), _woodDark, 1f);
        Block(p, "Frame Top", new Vector3(0f, size.y / 2 + fw / 2, -0.02f), new Vector3(size.x + 2 * fw, fw, 0.06f), _gold, 1f);
        Block(p, "Frame Bottom", new Vector3(0f, -size.y / 2 - fw / 2, -0.02f), new Vector3(size.x + 2 * fw, fw, 0.06f), _gold, 1f);
        Block(p, "Frame Left", new Vector3(-size.x / 2 - fw / 2, 0f, -0.02f), new Vector3(fw, size.y, 0.06f), _gold, 1f);
        Block(p, "Frame Right", new Vector3(size.x / 2 + fw / 2, 0f, -0.02f), new Vector3(fw, size.y, 0.06f), _gold, 1f);
        Sheet(p, "Canvas", new Vector3(0f, 0f, 0f), size, canvas, new Vector3(-90f, 0f, 0f));
    }

    static void Banner(Transform parent, float x)
    {
        var b = new GameObject("Banner " + x).transform; b.SetParent(parent, false);
        b.localPosition = new Vector3(x, 0f, HZ - 0.14f);
        Block(b, "Rod", new Vector3(0f, 3.12f, 0f), new Vector3(0.9f, 0.05f, 0.05f), _iron, 1f);
        Block(b, "Rod Tip L", new Vector3(-0.47f, 3.12f, 0f), new Vector3(0.07f, 0.07f, 0.07f), _gold, 1f);
        Block(b, "Rod Tip R", new Vector3(0.47f, 3.12f, 0f), new Vector3(0.07f, 0.07f, 0.07f), _gold, 1f);
        // the cloth: the red banner of the flags atlas (a golden crest on red), standing, facing the room
        Sheet(b, "Cloth", new Vector3(0f, 1.95f, -0.02f), new Vector2(0.78f, 2.3f), _flags, new Vector3(-90f, 0f, 0f), new Rect(0.005f, 0.335f, 0.125f, 0.66f));
    }

    // a small flame: a glowing drop and a warm point light that flickers
    static void Flame(Transform parent, Vector3 at, float intensity, float range)
    {
        var drop = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.DestroyImmediate(drop.GetComponent<Collider>());
        drop.name = "Flame"; drop.transform.SetParent(parent, false);
        drop.transform.localPosition = at; drop.transform.localScale = new Vector3(0.035f, 0.06f, 0.035f);
        var r = drop.GetComponent<MeshRenderer>(); r.sharedMaterial = _glow; r.shadowCastingMode = ShadowCastingMode.Off;
        if (intensity <= 0f) return;
        var lg = new GameObject("Flame Light"); lg.transform.SetParent(parent, false); lg.transform.localPosition = at + Vector3.up * 0.05f;
        var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.62f, 0.3f); l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
        var ff = lg.AddComponent<Title.FireFlicker>(); ff.baseIntensity = intensity; ff.amount = 0.25f; ff.speed = 8f;
    }

    static void BuildLights(Transform room)
    {
        var lights = new GameObject("Lights").transform; lights.SetParent(room, false);

        // the chandelier over the desk: an iron ring with candles, hanging from the beam
        var ch = new GameObject("Chandelier").transform; ch.SetParent(lights, false); ch.localPosition = new Vector3(0.2f, 3.05f, 0.4f);
        Block(ch, "Chain", new Vector3(0f, 0.5f, 0f), new Vector3(0.025f, 0.9f, 0.025f), _iron, 1f);
        const int N = 8; const float R = 0.55f;
        for (int i = 0; i < N; i++)
        {
            float a = i * Mathf.PI * 2f / N, a2 = (i + 0.5f) * Mathf.PI * 2f / N;
            Block(ch, "Ring " + i, new Vector3(Mathf.Cos(a2) * R, 0f, Mathf.Sin(a2) * R), new Vector3(0.045f, 0.045f, 2f * R * Mathf.Sin(Mathf.PI / N) + 0.03f), _iron, 1f, false, new Vector3(0f, -a2 * Mathf.Rad2Deg, 0f));
            if (i % 2 == 0)
            {
                Vector3 c = new Vector3(Mathf.Cos(a) * R, 0f, Mathf.Sin(a) * R);
                Block(ch, "Candle " + i, c + new Vector3(0f, 0.09f, 0f), new Vector3(0.05f, 0.16f, 0.05f), _paper, 1f);
                Flame(ch, c + new Vector3(0f, 0.2f, 0f), 0f, 0f);
                Block(ch, "Arm " + i, c * 0.5f + new Vector3(0f, 0.25f, 0f), new Vector3(0.02f, 0.02f, R), _iron, 1f, false, new Vector3(-25f, -a * Mathf.Rad2Deg + 90f, 0f));
            }
        }
        foreach (var r in ch.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off;   // its ring would stripe the walls
        var main = new GameObject("Chandelier Light"); main.transform.SetParent(ch, false); main.transform.localPosition = new Vector3(0f, 0.1f, 0f);
        var ml = main.AddComponent<Light>(); ml.type = LightType.Point; ml.color = new Color(1f, 0.66f, 0.36f);
        ml.intensity = 9f; ml.range = 10f; ml.shadows = LightShadows.Soft; ml.shadowNearPlane = 0.3f;
        var ff = main.AddComponent<Title.FireFlicker>(); ff.baseIntensity = ml.intensity; ff.amount = 0.06f; ff.speed = 3f;

        // candle sconces on the stone wall and on the back wall's corners
        Sconce(lights, new Vector3(HX - 0.12f, 2.3f, 0.4f), -90f);
        Sconce(lights, new Vector3(HX - 0.12f, 2.3f, 2.8f), -90f);
        Sconce(lights, new Vector3(-HX + 0.14f, 2.3f, -1.4f), 90f);

        // a faint cool fill from the camera side (a window behind the viewer)
        var fill = new GameObject("Fill").transform; fill.SetParent(lights, false);
        fill.localPosition = new Vector3(-1f, 3.6f, -HZ + 0.4f); fill.localEulerAngles = new Vector3(35f, 15f, 0f);
        var fl = fill.gameObject.AddComponent<Light>(); fl.type = LightType.Spot; fl.color = new Color(0.62f, 0.68f, 0.82f);
        fl.intensity = 4f; fl.range = 12f; fl.spotAngle = 95f; fl.innerSpotAngle = 40f; fl.shadows = LightShadows.None;
    }

    static void Sconce(Transform parent, Vector3 at, float yaw)
    {
        var s = new GameObject("Sconce").transform; s.SetParent(parent, false); s.localPosition = at; s.localEulerAngles = new Vector3(0f, yaw, 0f);
        Block(s, "Plate", new Vector3(0f, 0f, 0f), new Vector3(0.16f, 0.32f, 0.03f), _iron, 1f);
        Block(s, "Arm", new Vector3(0f, -0.06f, -0.12f), new Vector3(0.03f, 0.03f, 0.24f), _iron, 1f);
        Block(s, "Cup", new Vector3(0f, -0.04f, -0.24f), new Vector3(0.1f, 0.03f, 0.1f), _iron, 1f);
        Block(s, "Candle", new Vector3(0f, 0.06f, -0.24f), new Vector3(0.05f, 0.17f, 0.05f), _paper, 1f);
        Flame(s, new Vector3(0f, 0.18f, -0.24f), 1.4f, 4.5f);
    }

    // ---------------------------------------------------------------- the parts you may tune (made once)

    static void EnsureDistrict(Transform logic)
    {
        var d = logic.GetComponent<ExplorationDistrict>();
        if (d != null) return;
        d = logic.gameObject.AddComponent<ExplorationDistrict>();
        d.startHere = false;
        d.deactivateWhenAway = true;
        d.locationTitle = new LocalizedText("MAYOR'S OFFICE", "GABINETE DO PREFEITO");
        d.locationSubtitle = new LocalizedText("Kirkestrand", "Kirkestrand");
    }

    static void EnsureMayor(Transform logic)
    {
        if (logic.Find("Mayor") != null || logic.Find("Mayor Halvard") != null) return;
        // a stand-in model until the mayor's own is made (Workers District 'Normal_Male', with his talking idle)
        const string dir = "Assets/Art/3D assets/3D Models/NPCS/Workers_District/Old_Guy/";
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(dir + "Relaxed.fbx");
        if (model == null) { Debug.LogWarning("[MayorOfficeBuilder] no stand-in model for the mayor."); return; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(model, logic);
        go.name = "Mayor Halvard";
        go.transform.localPosition = new Vector3(0.2f, 0f, 1.75f);
        go.transform.localEulerAngles = new Vector3(0f, 180f, 0f);
        go.transform.localScale = Vector3.one * 190f;   // the model is in centimetres, as in the city
        var mat = AssetDatabase.LoadAssetAtPath<Material>(dir + "Materials/Meshy_AI__0914231929_texture.mat");
        if (mat != null) foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
        var an = go.GetComponentInChildren<Animator>();
        if (an == null) an = go.AddComponent<Animator>();
        an.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(dir + "Controller-Old_Guy.controller");
        an.applyRootMotion = false;
    }

    static void EnsureCutscene(Transform logic)
    {
        if (logic.GetComponentInChildren<VisitCutscene>() != null) return;
        var c = new GameObject("Cutscene").transform; c.SetParent(logic, false);
        var vc = c.gameObject.AddComponent<VisitCutscene>();
        var cam = new GameObject("Camera Point").transform; cam.SetParent(c, false);
        cam.position = Origin + new Vector3(-0.5f, 2.15f, -HZ + 0.35f);
        cam.LookAt(Origin + new Vector3(0.25f, 1.15f, 1.2f));
        vc.cameraPoint = cam; vc.fieldOfView = 52f;
        var mayor = logic.Find("Mayor");
        Transform Spot(string n, Vector3 local) { var t = new GameObject(n).transform; t.SetParent(c, false); t.position = Origin + local; return t; }
        vc.actors = new List<VisitCutscene.Actor>
        {
            new VisitCutscene.Actor { who = AssetDatabase.LoadAssetAtPath<UnitData>("Assets/Data/Units/PlayerCharacters/Ivar.asset"), spot = Spot("Ivar Spot", new Vector3(-0.55f, 0f, -0.5f)), lookAt = mayor },
            new VisitCutscene.Actor { who = AssetDatabase.LoadAssetAtPath<UnitData>("Assets/Data/Units/PlayerCharacters/Mads.asset"), spot = Spot("Mads Spot", new Vector3(0.95f, 0f, -0.45f)), lookAt = mayor },
        };
    }

    static void EnsureLighting(Scene scene)
    {
        Scene active = SceneManager.GetActiveScene();
        SceneManager.SetActiveScene(scene);
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.30f, 0.24f, 0.20f);
        RenderSettings.ambientEquatorColor = new Color(0.22f, 0.16f, 0.12f);
        RenderSettings.ambientGroundColor = new Color(0.10f, 0.08f, 0.07f);
        RenderSettings.fog = false;
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.reflectionIntensity = 0.3f;
        if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
    }
}
