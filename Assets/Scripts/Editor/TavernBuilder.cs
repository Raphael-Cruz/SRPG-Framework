using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// "The Last Tankard" / "O Último Caneco": the tavern of Kirkestrand, a scene of its own (Assets/Scenes/Tavern.unity),
/// entered through SM_Door_To_Tavern. Free walking under a fixed high corner camera, as in the War Room.
///
///   Tools/SRPG/Tavern/1. Fire Variants      - FirePitch prefab variants without smoke: Candle, Lantern, Hearth
///   Tools/SRPG/Tavern/2. Build Scene        - the room, its lights, the patrons (NPC variants), the party table
///   Tools/SRPG/Tavern/3. Connect to Kirkestrand - build settings, CompanionScenes, the door + exit spawn, the music
///
/// The room is kitbashed piece by piece (one object per wall panel, beam, table, stool...). Rebuilding replaces the room
/// ("Tavern (generated)"), unless 'Rebuild Room' is switched off on its WarRoomGenerated marker; the logic object (camera,
/// door, spawn) is made once and then left to the user.
///
/// Lighting: dark on purpose. The hearth is the main light (shadowed); a lantern on the bar (shadowed), wall torches,
/// one candle per table, faint cold light from the windows. No chandeliers.
///
/// Party table: "Party Table" in the back-right corner, with PartySeat_1..4 = where a party member's ROOT goes to sit
/// with the sit-and-talk animation (seat height 0.48, facing the table).
/// </summary>
public static class TavernBuilder
{
    const string ScenePath = "Assets/Scenes/Tavern.unity";
    const string SceneName = "Tavern";
    const string RoomRootName = "Tavern (generated)";
    const string ArtDir = "Assets/Art/Tavern";
    const string FireSrc = "Assets/Prefabs/Effects/FirePitch.prefab";
    const string FireDir = "Assets/Prefabs/Effects";
    const string PromptPrefab = "Assets/Resources/UI/WarRoom/InteractPrompt.prefab";
    const string DialogueAsset = "Assets/Data/Dialogues/Interactable NPC/Barkeeper - The Last Tankard.asset";
    const string MusicClip = "Assets/OST/Sounds/The Last Tankard.wav";
    public static readonly Vector3 Origin = new Vector3(1400f, 0f, 1000f);

    // the room (local): x -HX..HX (left..right), z -HZ..HZ (front..back), ceiling H
    const float HX = 7f, HZ = 5f, H = 3.4f, Seat = 0.48f;

    const string D = "Assets/LeartesStudios/DemonicVillage/Art/Prefabs/";
    const string M = "Assets/LeartesStudios/MedievalLakesideTown/HDRP/Art/Prefabs/";
    const string C = "Assets/LeartesStudios/Dark_Fantasy_Church/HDRP/Art/Prefabs/";
    const string U = "Assets/LeartesStudios/UnderwaterShip/Art/Prefabs/";
    const string F = "Assets/LeartesStudios/FireWatchTower/HDRP/Art/Prefabs/";
    const string A = "Assets/LeartesStudios/Art/Prefabs/";

    // ====================================================================== 1. fire variants

    struct FireKind { public string name; public float scale, lightStart, lightEnd, range; public Color color; public bool sparks, distortion, shadows; }
    static readonly FireKind[] Fires =
    {
        new FireKind { name = "Candle", scale = 0.12f, lightStart = 1.3f, lightEnd = 0.55f, range = 2.0f, color = new Color(1f, 0.58f, 0.28f) },
        new FireKind { name = "Lantern", scale = 0.26f, lightStart = 5.5f, lightEnd = 2.4f, range = 4.5f, color = new Color(1f, 0.52f, 0.22f) },
        new FireKind { name = "Hearth", scale = 1.5f, lightStart = 30f, lightEnd = 13f, range = 10f, color = new Color(1f, 0.42f, 0.13f), sparks = true, distortion = true, shadows = true },
    };

    public static string FirePath(string kind) => $"{FireDir}/FirePitch_{kind}.prefab";

    [MenuItem("Tools/SRPG/Tavern/1. Fire Variants (candle, lantern, hearth)")]
    public static void BuildFireVariants()
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(FireSrc);
        if (src == null) { Debug.LogError("[TavernBuilder] " + FireSrc + " not found."); return; }
        foreach (var f in Fires)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src);
            go.name = "FirePitch_" + f.name;
            go.transform.position = Vector3.zero;
            float k = f.scale / src.transform.localScale.x;
            go.transform.localScale = Vector3.one * f.scale;
            foreach (Transform c in go.transform)
            {
                // the smoke goes (too much of it indoors): switched off, not deleted
                if (c.name == "P_Smoke" || c.name == "P_RedSmoke" || c.name == "Smoke") c.gameObject.SetActive(false);
                if (c.name == "P_Sparks") c.gameObject.SetActive(f.sparks);
                if (c.name == "P_Distortion") c.gameObject.SetActive(f.distortion);
                // particle systems in Local scaling ignore the parent's scale: they are scaled themselves
                var ps = c.GetComponent<ParticleSystem>();
                if (ps != null && ps.main.scalingMode == ParticleSystemScalingMode.Local) c.localScale *= k;
            }
            // the flickering light: CFXR animates its intensity between start and end (perlin)
            var cfx = go.GetComponent("CFXR_Effect");
            if (cfx != null)
            {
                var so = new SerializedObject(cfx);
                var al = so.FindProperty("animatedLights");
                if (al != null && al.arraySize > 0)
                {
                    var e = al.GetArrayElementAtIndex(0);
                    e.FindPropertyRelative("intensityStart").floatValue = f.lightStart;
                    e.FindPropertyRelative("intensityEnd").floatValue = f.lightEnd;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            foreach (var l in go.GetComponentsInChildren<Light>(true))
            {
                if (l.name == "P_Sparks") { l.range = 2.2f; continue; }
                l.range = f.range;
                l.intensity = f.lightStart;
                l.color = f.color;
                l.shadows = f.shadows ? LightShadows.Soft : LightShadows.None;
                if (f.shadows) l.shadowNearPlane = 0.2f;
            }
            PrefabUtility.SaveAsPrefabAsset(go, FirePath(f.name));
            Object.DestroyImmediate(go);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[TavernBuilder] Fire variants: FirePitch_Candle / _Lantern / _Hearth in " + FireDir);
    }

    // ====================================================================== 2. scene

    [MenuItem("Tools/SRPG/Tavern/2. Build Scene")]
    public static void BuildScene()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(FirePath("Candle")) == null) BuildFireVariants();
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool wasOpen = scene.IsValid() && scene.isLoaded;
        if (wasOpen && scene.isDirty) { Debug.LogError("[TavernBuilder] Save the Tavern scene first (it has unsaved changes)."); return; }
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
        Debug.Log("[TavernBuilder] " + ScenePath + " built.");
    }

    static void BuildInto(Scene scene)
    {
        GameObject old = null;
        foreach (GameObject r in scene.GetRootGameObjects()) if (r.name == RoomRootName) old = r;
        if (old != null)
        {
            var marker = old.GetComponent<WarRoomGenerated>();
            if (marker != null && !marker.rebuildRoom) Debug.LogWarning("[TavernBuilder] 'Rebuild Room' is off: the room was left as it is.");
            else { Object.DestroyImmediate(old); old = null; }
        }
        if (old == null)
        {
            var go = new GameObject(RoomRootName);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<WarRoomGenerated>();
            go.transform.position = Origin;
            Transform room = go.transform;
            BuildShell(room);
            BuildHearth(room);
            BuildBar(room);
            BuildTables(room);
            BuildPartyTable(room);
            BuildClutter(room);
            BuildWallLights(room);
            BuildPatrons(room);
        }

        Transform logic = Root(scene, "Tavern Logic");
        EnsureDistrict(logic);
        EnsureCamera(logic);
        EnsureBounds(logic);
        EnsureInteractions(logic);
        EnsureLighting(scene);
    }

    // ---------------------------------------------------------------- placing pieces

    /// <summary>A prefab piece whose renderers' bounds are centred on (x, z) with their bottom at `bottom` (room-local).
    /// Lights a pack put inside its props are switched off (the tavern's lights are its own).</summary>
    static GameObject Put(Transform parent, string prefab, float x, float bottom, float z, float yaw = 0f, float scale = 1f, string name = null, Vector3 tilt = default, Vector3 stretch = default)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(prefab + ".prefab");
        if (pf == null) { Debug.LogWarning("[TavernBuilder] missing " + prefab); return null; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
        if (name != null) go.name = name;
        go.transform.localRotation = Quaternion.Euler(tilt.x, yaw, tilt.z);
        go.transform.localScale = stretch == default ? Vector3.one * scale : Vector3.Scale(stretch, Vector3.one * scale);
        go.transform.localPosition = Vector3.zero;
        foreach (var l in go.GetComponentsInChildren<Light>(true)) l.enabled = false;
        Bounds b = WorldBounds(go);
        Vector3 want = parent.TransformPoint(new Vector3(x, bottom, z));
        go.transform.position += new Vector3(want.x - b.center.x, want.y - b.min.y, want.z - b.center.z);
        return go;
    }

    static Bounds WorldBounds(GameObject go)
    {
        var b = new Bounds(go.transform.position, Vector3.zero); bool has = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
        }
        return b;
    }

    /// <summary>Room-local top of a placed piece.</summary>
    static float Top(Transform room, GameObject go) => go == null ? 0f : room.InverseTransformPoint(WorldBounds(go).max).y;

    static Transform Group(Transform parent, string name)
    {
        var t = new GameObject(name).transform; t.SetParent(parent, false); return t;
    }

    static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, bool render = false)
    {
        var go = render ? GameObject.CreatePrimitive(PrimitiveType.Cube) : new GameObject(name);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = center;
        if (render) go.transform.localScale = size;
        else go.AddComponent<BoxCollider>().size = size;
        return go;
    }

    static GameObject ShadowOnly(Transform parent, string name, Vector3 center, Vector3 size)
    {
        var go = Box(parent, name, center, size, true);
        go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static GameObject Fire(Transform parent, string kind, Vector3 local, string name = null)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(FirePath(kind));
        var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
        go.name = name ?? ("Flame (" + kind + ")");
        go.transform.localPosition = local;
        go.transform.localRotation = Quaternion.identity;
        return go;
    }

    // ---------------------------------------------------------------- shell: floor, stone + timber walls, ceiling

    static void BuildShell(Transform room)
    {
        var shell = Group(room, "Shell");

        // floor: big stone slabs; a plank floor in the party's corner
        var floor = Group(shell, "Floor");
        Put(floor, C + "SM_Floor_03", -2.0f, -0.08f, 0f, 0f, 1f, "Stone Floor West");
        Put(floor, C + "SM_Floor_03", 3.6f, -0.081f, 0f, 90f, 1f, "Stone Floor East");
        Put(floor, D + "SM_Floor01", 5.5f, -0.17f, 3.5f, 0f, 1f, "Planks Back");
        Put(floor, D + "SM_Floor01", 5.5f, -0.17f, 0.5f, 0f, 1f, "Planks Front");
        Box(shell, "Floor Collider", new Vector3(0f, -0.25f, 0f), new Vector3(2 * HX + 2f, 0.5f, 2 * HZ + 2f));

        // walls: grey stone (back, left), dark timber with windows on the right; the front is behind the camera
        var walls = Group(shell, "Walls");
        for (int i = 0; i < 7; i++)
            Put(walls, D + "SM_Church01", -HX + 1f + 2f * i, -0.05f, HZ + 0.13f, 90f, 1f, "Back Stone " + i);
        for (int i = 0; i < 3; i++)
            Put(walls, D + "SM_Church01", -HX - 0.13f, -0.05f, HZ - 1f - 2f * i, 0f, 1f, "Left Stone " + i);
        // the front wall: seen on the far left of the view (near the camera's corner it is left open)
        for (int i = 0; i < 5; i++)
            Put(walls, D + "SM_Church01", -HX + 1f + 2f * i, -0.05f, -HZ - 0.13f, 90f, 1f, "Front Stone " + i);
        Put(walls, D + "SM_Church01", -HX - 0.16f, -0.05f, -1.35f, 0f, 1f, "Left Stone 3");
        // the timber pieces are a little lower than the room: stretched up to the ceiling
        Vector3 up = new Vector3(1f, 1.1f, 1f);
        Put(walls, D + "SM_WallDoorway01", -HX - 0.25f, 0f, -3.3f, 0f, 1f, "Left Entrance Doorway", default, up);
        Thin(walls, D + "SM_Door01", -HX - 0.2f, 0f, -3.3f, "Entrance Door (closed)");
        Put(walls, D + "SM_Wall14", HX + 0.24f, 0f, 3.37f, 0f, 1f, "Right Wall Back", default, up);
        Put(walls, D + "SM_WallWindowLarge01", HX + 0.27f, 0f, 0.12f, 0f, 1f, "Right Wall Window A", default, up);
        Put(walls, D + "SM_WallWindowLarge01", HX + 0.27f, 0f, -3.13f, 0f, 1f, "Right Wall Window B", default, up);
        Box(walls, "Back Collider", new Vector3(0f, H / 2, HZ + 0.3f), new Vector3(2 * HX, H, 0.6f));
        Box(walls, "Left Collider", new Vector3(-HX - 0.3f, H / 2, 0f), new Vector3(0.6f, H, 2 * HZ));
        Box(walls, "Right Collider", new Vector3(HX + 0.3f, H / 2, 0f), new Vector3(0.6f, H, 2 * HZ));
        Box(walls, "Front Collider", new Vector3(0f, H / 2, -HZ - 0.3f), new Vector3(2 * HX, H, 0.6f));

        // outside the windows: a dark blue night (unlit), the cold light comes from there
        var night = Group(shell, "Window Night");
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = "Night Backdrop"; q.transform.SetParent(night, false);
        q.transform.localPosition = new Vector3(HX + 1.6f, 1.6f, -1.5f);
        q.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        q.transform.localScale = new Vector3(9f, 4f, 1f);
        Object.DestroyImmediate(q.GetComponent<Collider>());
        var qr = q.GetComponent<MeshRenderer>(); qr.sharedMaterial = NightMat(); qr.shadowCastingMode = ShadowCastingMode.Off;
        foreach (float z in new[] { 0.12f, -3.13f })
        {
            var go = new GameObject("Window Light " + (z > 0 ? "A" : "B"));
            go.transform.SetParent(night, false);
            go.transform.localPosition = new Vector3(HX + 1.2f, 2.6f, z);
            go.transform.localRotation = Quaternion.Euler(28f, -90f, 0f);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot; l.color = new Color(0.50f, 0.62f, 0.88f);
            l.intensity = 3.2f; l.range = 9f; l.spotAngle = 62f; l.innerSpotAngle = 30f;
            l.shadows = z > 0 ? LightShadows.Soft : LightShadows.None;
        }

        // around everything, a black box seen from inside: no joint between two packs ever shows the void
        var outside = Group(shell, "Outer Dark Shell");
        Vector3 c0 = new Vector3(0f, 2f, -1.5f); Vector3 sz = new Vector3(2 * HX + 7f, 7f, 2 * HZ + 9f);
        foreach (var (n, pos, rot, scl) in new[]
        {
            ("Back", new Vector3(0f, 0f, sz.z / 2), new Vector3(0f, 0f, 0f), new Vector2(sz.x, sz.y)),
            ("Front", new Vector3(0f, 0f, -sz.z / 2), new Vector3(0f, 180f, 0f), new Vector2(sz.x, sz.y)),
            ("Left", new Vector3(-sz.x / 2, 0f, 0f), new Vector3(0f, -90f, 0f), new Vector2(sz.z, sz.y)),
            ("Right", new Vector3(sz.x / 2, 0f, 0f), new Vector3(0f, 90f, 0f), new Vector2(sz.z, sz.y)),
            ("Top", new Vector3(0f, sz.y / 2, 0f), new Vector3(-90f, 0f, 0f), new Vector2(sz.x, sz.z)),
            ("Bottom", new Vector3(0f, -sz.y / 2, 0f), new Vector3(90f, 0f, 0f), new Vector2(sz.x, sz.z)),
        })
        {
            var face = GameObject.CreatePrimitive(PrimitiveType.Quad);
            face.name = "Dark " + n; face.transform.SetParent(outside, false);
            face.transform.localPosition = c0 + pos;
            face.transform.localRotation = Quaternion.Euler(rot);
            face.transform.localScale = new Vector3(scl.x, scl.y, 1f);
            Object.DestroyImmediate(face.GetComponent<Collider>());
            var fr = face.GetComponent<MeshRenderer>(); fr.sharedMaterial = DarkMat(); fr.shadowCastingMode = ShadowCastingMode.Off; fr.receiveShadows = false;
        }

        // ceiling: dark planks seen from below, beams across, posts with braces
        var ceil = Group(shell, "Ceiling");
        for (float x = -HX; x < HX; x += 3f)
            for (float z = -HZ - 3f; z < HZ; z += 3f)
                Put(ceil, D + "SM_Floor01", x + 1.5f, H, z + 1.5f, 0f, 1f, "Ceiling " + x + "," + z, new Vector3(180f, 0f, 0f));
        for (int i = 0; i < 6; i++)
        {
            float x = -HX + 1.2f + 2.3f * i;
            Put(ceil, D + "SM_Beam", x, H - 0.3f, 1.5f, 0f, 1f, "Beam " + i + " back");
            Put(ceil, D + "SM_Beam", x, H - 0.3f, -1.5f, 0f, 1f, "Beam " + i + " front");
        }
        Put(ceil, M + "SM_WoodBeam_03", 0.2f, H - 0.62f, 2.2f, 0f, 1.6f, "Girder Back");
        foreach (var p in new[] { new Vector2(-3.0f, 2.2f), new Vector2(3.4f, 2.2f), new Vector2(3.4f, -1.2f) })
        {
            Put(ceil, M + "SM_WoodBeam_01", p.x, 0f, p.y, 0f, 1f, "Post " + p, default, new Vector3(1.4f, H / 3f, 1.4f));
            Put(ceil, M + "SM_WoodArcBeam_01", p.x + 0.42f, H - 1.0f, p.y, 0f, 1f, "Brace R " + p);
            Put(ceil, M + "SM_WoodArcBeam_01", p.x - 0.42f, H - 1.0f, p.y, 180f, 1f, "Brace L " + p);
        }
        Box(ceil, "Posts Collider A", new Vector3(-3.0f, 1f, 2.2f), new Vector3(0.35f, 2f, 0.3f));
        Box(ceil, "Posts Collider B", new Vector3(3.4f, 1f, 2.2f), new Vector3(0.35f, 2f, 0.3f));
        Box(ceil, "Posts Collider C", new Vector3(3.4f, 1f, -1.2f), new Vector3(0.35f, 2f, 0.3f));

        // the city's sun must not reach in: an invisible roof and walls that only cast shadows
        ShadowOnly(shell, "Roof Shadow Cap", new Vector3(0f, H + 0.8f, -1f), new Vector3(2 * HX + 6f, 0.3f, 2 * HZ + 8f));
        ShadowOnly(shell, "Front Shadow Wall", new Vector3(0f, 2f, -HZ - 3.5f), new Vector3(2 * HX + 6f, 5f, 0.3f));
        ShadowOnly(shell, "Left Shadow Wall", new Vector3(-HX - 1.2f, 2f, -1f), new Vector3(0.3f, 5f, 2 * HZ + 6f));
        ShadowOnly(shell, "Back Shadow Wall", new Vector3(0f, 2f, HZ + 1.2f), new Vector3(2 * HX + 6f, 5f, 0.3f));
    }

    // ---------------------------------------------------------------- the hearth: stone jambs, timber lintel, chimney breast

    static void BuildHearth(Transform room)
    {
        var h = Group(room, "Hearth");
        const float hx = 1.6f, back = HZ - 0.05f;
        Put(h, D + "SM_StoneWall", hx - 1.0f, 0f, back - 0.45f, 0f, 1f, "Jamb Left", default, new Vector3(1f, 1.15f, 0.45f));
        Put(h, D + "SM_StoneWall", hx + 1.0f, 0f, back - 0.45f, 0f, 1f, "Jamb Right", default, new Vector3(1f, 1.15f, 0.45f));
        var lintel = Put(h, M + "SM_WoodBeam_03", hx, 1.16f, back - 0.55f, 0f, 1f, "Lintel", default, new Vector3(0.6f, 1f, 1.2f));
        Put(h, M + "SM_Chimney_01", hx, Top(room, lintel) - 0.02f, back - 0.3f, 90f, 1f, "Chimney Breast", default, new Vector3(1f, 1f, 1.35f));
        Put(h, D + "SM_StoneWall", hx, -0.02f, back - 0.45f, 90f, 1f, "Hearthstone", default, new Vector3(1.3f, 0.1f, 1.5f));
        Put(h, D + "SM_Logs", hx, 0.05f, back - 0.45f, 90f, 0.38f, "Logs In The Fire");
        Fire(h, "Hearth", new Vector3(hx, 0.22f, back - 0.45f), "Hearth Fire");
        // by the fire: firewood, a cauldron, a pelt on the floor
        Put(h, D + "SM_Logs", hx + 1.85f, 0f, back - 0.55f, 0f, 0.55f, "Firewood Stack");
        Put(h, D + "SM_pot01", hx - 1.55f, 0f, back - 0.5f, 20f, 0.8f, "Cauldron");
        Put(h, M + "SM_Fabric_floor_01", hx - 0.1f, 0f, back - 1.75f, 75f, 1.5f, "Pelt By The Fire");
        Box(h, "Hearth Collider", new Vector3(hx, 0.8f, back - 0.4f), new Vector3(2.6f, 1.6f, 0.9f));
    }

    // ---------------------------------------------------------------- the bar: counter, kegs, shelves of bottles, lantern

    static readonly string[] Bottles = { U + "SM_Bottle01", U + "SM_Bottle02", U + "SM_Bottle03", U + "SM_Bottle04", U + "SM_Bottle05", U + "SM_Bottle06", U + "SM_Jug01", U + "SM_Jug02", D + "SM_pot03", D + "SM_Bowl01" };

    static void BuildBar(Transform room)
    {
        var bar = Group(room, "Bar");
        const float cx = -4.5f;
        float top = 0f;
        for (int i = 0; i < 4; i++)
        {
            var piece = Put(bar, D + "SM_Wardrobe01", cx, 0f, -0.6f + 1.17f * i, 180f, 1f, "Counter " + i);
            top = Mathf.Max(top, Top(room, piece));
        }
        // a plank laid along the top: one counter, not four cupboards
        Put(bar, M + "SM_WoodBeam_03", cx + 0.05f, top, 1.15f, 90f, 1f, "Counter Top", default, new Vector3(1.05f, 0.35f, 2.4f));
        top += 0.06f;
        var lantern = Put(bar, D + "SM_lantern", cx, top, 2.9f, 0f, 1f, "Bar Lantern");
        var fire = Fire(bar, "Lantern", new Vector3(cx, top + 0.16f, 2.9f), "Bar Lantern Flame");
        foreach (var l in fire.GetComponentsInChildren<Light>()) if (l.name != "P_Sparks") { l.shadows = LightShadows.Soft; l.shadowNearPlane = 0.2f; }
        Put(bar, U + "SM_Jug01", cx + 0.1f, top, 0.2f, 30f);
        Put(bar, D + "SM_Bowl01", cx - 0.05f, top, -0.3f);
        Put(bar, D + "SM_Bowl02", cx + 0.1f, top, 1.3f, 50f);
        Put(bar, U + "SM_Bottle03", cx - 0.1f, top, 1.9f);
        Put(bar, D + "SM_plate01", cx, top, -0.85f, 0f, 0.8f);
        Box(bar, "Bar Collider", new Vector3(-5.6f, 0.8f, 1.15f), new Vector3(3.0f, 1.6f, 4.8f));

        // behind the counter: kegs lying on a rack, shelves with bottles and jugs
        var back = Group(bar, "Back Wall");
        for (int i = 0; i < 3; i++)
        {
            float z = -0.4f + 0.75f * i;
            Put(back, D + "SM_Box01", -6.55f, 0f, z, 0f, 0.7f, "Keg Rack " + i);
            Put(back, M + "SM_Barrel_01", -6.5f, 0.42f, z, 0f, 0.85f, "Keg " + i, new Vector3(0f, 0f, 90f));
        }
        int seed = 3;
        for (int s = 0; s < 2; s++)
        {
            float y = 1.45f + 0.55f * s;
            var shelf = Put(back, D + "SM_Shelf01", -6.78f, y, 2.3f, 0f, 1.25f, "Shelf " + s);
            float st = Top(room, shelf);
            for (int k = 0; k < 5; k++)
            {
                seed = (seed * 1103515245 + 12345) & 0x7fffffff;
                Put(back, Bottles[seed % Bottles.Length], -6.78f, st, 1.6f + 0.33f * k, (seed % 360), 1f);
            }
        }
        Put(back, D + "SM_Sack", -6.4f, 0f, 3.9f, 40f, 0.9f, "Sack");
        Put(back, M + "SM_Barrel_3_01", -5.8f, 0f, 4.3f, 0f, 1f, "Barrel Corner");
    }

    // ---------------------------------------------------------------- the patrons' tables

    struct SeatSpot { public Vector3 pos; public float yaw; }
    static readonly Dictionary<string, SeatSpot> Seats = new Dictionary<string, SeatSpot>();

    static void BuildTables(Transform room)
    {
        Seats.Clear();
        var tables = Group(room, "Tables");

        // A: by the hearth, a square tavern table, a stool each side
        var a = Group(tables, "Table A (by the hearth)");
        TavernTable(room, a, new Vector3(-1.4f, 0f, 2.6f), 0f, "A");
        Stool(a, new Vector3(-2.15f, 0f, 2.6f), "A West", 90f);
        Stool(a, new Vector3(-0.65f, 0f, 2.6f), "A East", -90f);
        Box(a, "Collider", new Vector3(-1.4f, 0.5f, 2.6f), new Vector3(2.0f, 1f, 1.7f));

        // B: the long table in the middle, a bench each side
        var b = Group(tables, "Table B (long)");
        var t = Put(b, D + "SM_Table", 0.6f, 0f, -0.3f, 0f, 1f, "Long Table", default, new Vector3(1f, 0.85f, 1f));
        float tb = Top(room, t);
        Put(b, D + "SM_bench", 0.6f, 0f, -1.05f, 0f, 1f, "Bench South", default, new Vector3(1.15f, Seat / 0.45f, 1.2f));
        Put(b, D + "SM_bench", 0.6f, 0f, 0.45f, 0f, 1f, "Bench North", default, new Vector3(1.15f, Seat / 0.45f, 1.2f));
        Seats["B South"] = new SeatSpot { pos = new Vector3(0.1f, Seat, -1.05f), yaw = 0f };
        Seats["B North 1"] = new SeatSpot { pos = new Vector3(-0.2f, Seat, 0.45f), yaw = 180f };
        Seats["B North 2"] = new SeatSpot { pos = new Vector3(1.3f, Seat, 0.45f), yaw = 180f };
        TableTop(b, new Vector3(0.6f, tb, -0.3f), 0f, 2.4f, ref _seed);
        Fire(b, "Candle", new Vector3(0.62f, CandleOn(b, new Vector3(0.62f, tb, -0.3f)), -0.3f));
        Box(b, "Collider", new Vector3(0.6f, 0.5f, -0.3f), new Vector3(3.0f, 1f, 2.0f));

        // C: by the entrance, one man alone with his drink
        var c = Group(tables, "Table C (by the door)");
        TavernTable(room, c, new Vector3(-1.0f, 0f, -2.9f), 90f, "C");
        Stool(c, new Vector3(-1.0f, 0f, -2.15f), "C North", 180f);
        Stool(c, new Vector3(-1.0f, 0f, -3.65f), null, 0f);
        Box(c, "Collider", new Vector3(-1.0f, 0.5f, -2.9f), new Vector3(1.8f, 1f, 2.0f));

        // D: a small table under the windows, empty (a free seat for the player's eye)
        var d = Group(tables, "Table D (window)");
        TavernTable(room, d, new Vector3(5.3f, 0f, -0.5f), 0f, "D");
        Stool(d, new Vector3(4.55f, 0f, -0.5f), "D West", 90f);
        Stool(d, new Vector3(6.05f, 0f, -0.3f), null, -80f);
        Box(d, "Collider", new Vector3(5.3f, 0.5f, -0.5f), new Vector3(2.0f, 1f, 1.7f));
    }

    static int _seed = 7;

    static void TavernTable(Transform room, Transform g, Vector3 at, float yaw, string id)
    {
        var t = Put(g, A + "SM_MVV_TableTavern03_c1_LOD0", at.x, 0f, at.z, yaw, 1f, "Tavern Table");
        float top = Top(room, t);
        TableTop(g, new Vector3(at.x, top, at.z), yaw, 1.2f, ref _seed);
        Fire(g, "Candle", new Vector3(at.x + 0.02f, CandleOn(g, new Vector3(at.x + 0.02f, top, at.z)), at.z));
    }

    /// <summary>A candle in its holder on the table; returns the room-local height of the wick.</summary>
    static float CandleOn(Transform g, Vector3 at)
    {
        var c = Put(g, D + "SM_Candle01", at.x, at.y, at.z, 0f, 1f, "Candle");
        Transform room = g; while (room.parent != null && room.GetComponent<WarRoomGenerated>() == null) room = room.parent;
        return Top(room, c) + 0.005f;
    }

    static void Stool(Transform g, Vector3 at, string seatName, float faceYaw)
    {
        Put(g, F + "SM_Stool", at.x, 0f, at.z, faceYaw + 15f, 1f, "Stool", default, new Vector3(1f, Seat / 0.44f, 1f));
        if (seatName != null) Seats[seatName] = new SeatSpot { pos = new Vector3(at.x, Seat, at.z), yaw = faceYaw };
    }

    /// <summary>Plates, bowls, jugs and bread scattered on a table top (length = along the table's long side).</summary>
    static void TableTop(Transform g, Vector3 top, float yaw, float length, ref int seed)
    {
        string[] things = { D + "SM_plate01", D + "SM_plate02", D + "SM_Bowl01", D + "SM_Bowl03", U + "SM_Jug02", M + "SM_Bread", U + "SM_Bottle05" };
        Quaternion r = Quaternion.Euler(0f, yaw, 0f);
        int n = Mathf.RoundToInt(length * 2.2f);
        for (int i = 0; i < n; i++)
        {
            seed = (seed * 1103515245 + 12345) & 0x7fffffff;
            float along = (i + 0.5f) / n - 0.5f;
            if (Mathf.Abs(along) < 0.12f) continue;   // the middle is the candle's
            float side = ((seed >> 8) % 2 == 0 ? -1f : 1f) * 0.16f;
            Vector3 p = top + r * new Vector3(along * length * 0.85f, 0f, side);
            Put(g, things[seed % things.Length], p.x, top.y, p.z, seed % 360, 1f);
        }
    }

    // ---------------------------------------------------------------- the party's table (back-right corner, apart)

    static void BuildPartyTable(Transform room)
    {
        var p = Group(room, "Party Table");
        Vector3 at = new Vector3(5.2f, 0f, 2.9f);
        var t = Put(p, D + "SM_Table", at.x, 0.03f, at.z, 90f, 1f, "Table", default, new Vector3(1f, 0.85f, 1f));
        float top = Top(room, t);
        Put(p, D + "SM_bench", at.x - 0.78f, 0.03f, at.z, 90f, 1f, "Bench West", default, new Vector3(1.15f, Seat / 0.45f, 1.2f));
        Put(p, D + "SM_bench", at.x + 0.78f, 0.03f, at.z, 90f, 1f, "Bench East", default, new Vector3(1.15f, Seat / 0.45f, 1.2f));
        Put(p, D + "SM_Carpet02", at.x, 0.031f, at.z, 90f, 1.35f, "Rug");
        TableTop(p, new Vector3(at.x, top, at.z), 90f, 2.2f, ref _seed);
        Fire(p, "Candle", new Vector3(at.x, CandleOn(p, new Vector3(at.x, top, at.z - 0.35f)), at.z - 0.35f));
        Fire(p, "Candle", new Vector3(at.x, CandleOn(p, new Vector3(at.x, top, at.z + 0.45f)), at.z + 0.45f));
        // a reserved feel: a lantern on a hook over it, a low rail between it and the room
        var hook = Put(p, D + "SM_lantern", at.x, H - 0.95f, at.z, 0f, 1f, "Hanging Lantern");
        Fire(p, "Lantern", new Vector3(at.x, H - 0.78f, at.z), "Hanging Lantern Flame");
        Put(p, M + "SM_WoodBeam_02", 3.4f, 0.75f, 3.55f, 90f, 1f, "Rail", default, new Vector3(0.9f, 1f, 1f));
        Box(p, "Collider", new Vector3(at.x, 0.5f, at.z), new Vector3(2.4f, 1f, 2.9f));
        Box(p, "Rail Collider", new Vector3(3.4f, 0.5f, 3.7f), new Vector3(0.2f, 1f, 2.3f));

        // where the party sits (a ROOT position for the sit animation, facing the table)
        var seats = Group(p, "Seats");
        Vector3[] pos = { new Vector3(at.x - 0.78f, Seat, at.z - 0.5f), new Vector3(at.x - 0.78f, Seat, at.z + 0.5f), new Vector3(at.x + 0.78f, Seat, at.z - 0.5f), new Vector3(at.x + 0.78f, Seat, at.z + 0.5f) };
        float[] yaw = { 90f, 90f, -90f, -90f };
        for (int i = 0; i < 4; i++)
        {
            var s = new GameObject("PartySeat_" + (i + 1)).transform; s.SetParent(seats, false);
            Quaternion r = Quaternion.Euler(0f, yaw[i], 0f);
            s.localPosition = new Vector3(pos[i].x, 0.03f, pos[i].z) + r * new Vector3(0f, 0f, 0.14f);
            s.localRotation = r;
        }
    }

    // ---------------------------------------------------------------- barrels, crates, sacks, the corner of the bard

    static void BuildClutter(Transform room)
    {
        var c = Group(room, "Clutter");
        Put(c, M + "SM_Barrel_3_01", 6.4f, 0f, 4.4f, 0f, 1f, "Barrel");
        Put(c, M + "SM_Barrel_01", 6.5f, 0f, -2.2f, 30f, 1f, "Barrel Window");
        Put(c, M + "SM_Crate_01", 6.4f, 0f, -4.4f, 10f, 1f, "Crate");
        Put(c, M + "SM_Crate_01", 6.45f, 0.32f, -4.35f, 40f, 0.8f, "Crate Top");
        Put(c, M + "SM_SackSet01_LOD0", -2.9f, 0f, 4.4f, 90f, 0.9f, "Sacks");
        // the bard's corner (no bard tonight): a stool, a barrel for a table, a candle stub
        Put(c, F + "SM_Stool", -3.0f, 0f, -4.3f, 20f, 1f, "Bard Stool");
        var drum = Put(c, D + "SM_barrel", -3.8f, 0f, -4.4f, 0f, 1f, "Bard Barrel");
        Put(c, C + "SM_Candle_melted_01_SM_Candle_Melted_01_", -3.8f, Top(room, drum), -4.4f, 0f, 0.6f, "Candle Stub");
        Box(c, "Collider Right", new Vector3(6.45f, 0.5f, -3.25f), new Vector3(0.9f, 1f, 3.1f));
        Box(c, "Collider Bard", new Vector3(-3.4f, 0.5f, -4.35f), new Vector3(1.5f, 1f, 0.9f));
    }

    // ---------------------------------------------------------------- torches on the walls

    static void BuildWallLights(Transform room)
    {
        var w = Group(room, "Wall Torches");
        Torch(room, w, new Vector3(-3.3f, 1.75f, HZ - 0.08f), Vector3.back, "Torch Back West");
        Torch(room, w, new Vector3(4.4f, 1.75f, HZ - 0.08f), Vector3.back, "Torch Back East");
        Torch(room, w, new Vector3(-HX + 0.1f, 1.75f, -1.3f), Vector3.right, "Torch Left (entrance)");
        Torch(room, w, new Vector3(HX - 0.12f, 1.75f, 1.75f), Vector3.left, "Torch Right");
        // by the way out: the player must be seen when arriving and leaving
        Torch(room, w, new Vector3(-5.4f, 1.75f, -HZ + 0.08f), Vector3.forward, "Torch Entrance");
    }

    /// <summary>A torch leaning out of the wall toward the room (outDir), its flame at the top.</summary>
    static void Torch(Transform room, Transform parent, Vector3 wallPoint, Vector3 outDir, string name)
    {
        Vector3 tilt = new Vector3(22f * outDir.z, 0f, -22f * outDir.x);
        var t = Put(parent, C + "SM_Torch_01", wallPoint.x + outDir.x * 0.14f, wallPoint.y - 0.5f, wallPoint.z + outDir.z * 0.14f, 0f, 0.8f, name, tilt);
        if (t == null) return;
        Bounds b = WorldBounds(t);
        Vector3 topLocal = room.InverseTransformPoint(new Vector3(b.center.x, b.max.y, b.center.z));
        topLocal += outDir * 0.08f;
        Fire(parent, "Lantern", topLocal - new Vector3(0f, 0.06f, 0f), name + " Flame");
    }

    // ---------------------------------------------------------------- the people: barkeeper + 7 patrons (NPC variants)

    static readonly Dictionary<string, float> HipsHeight = new Dictionary<string, float>
    {
        { "OldGuy", 0.66f }, { "Outlander", 0.56f }, { "Jacket", 0.63f }, { "Woman", 0.58f },
    };

    static void BuildPatrons(Transform room)
    {
        var people = Group(room, "People");
        // standing: the barkeeper behind the counter, a man drinking at the bar
        var keeper = Npc(people, "Barkeeper", new Vector3(-5.55f, 0f, 1.3f), 90f);
        if (keeper != null) MakeBarkeeper(keeper);
        var leaning = Npc(people, "Jacket_Ochre", new Vector3(-3.55f, 0f, 2.1f), -95f);
        if (leaning != null) { var cc = leaning.AddComponent<CapsuleCollider>(); float s = leaning.transform.lossyScale.y; cc.radius = 0.3f / s; cc.height = 1.8f / s; cc.center = new Vector3(0f, 0.9f / s, 0f); }

        // sitting
        Sit(people, "Woman_Wine", "A West");
        Sit(people, "Outlander_Forest", "A East");
        Sit(people, "Jacket_Navy", "B South");
        Sit(people, "Woman_Teal", "B North 1");
        Sit(people, "Outlander_Rust", "B North 2");
        Sit(people, "OldGuy_Mustard", "C North");
    }

    static GameObject Npc(Transform parent, string variant, Vector3 at, float yaw)
    {
        var pf = NPCVariantBuilder.LoadVariant(variant);
        if (pf == null) { Debug.LogWarning("[TavernBuilder] NPC variant missing: " + variant + " (run Tools/SRPG/NPC Variants/Build Variants)"); return null; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
        go.transform.localPosition = at;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        return go;
    }

    static void Sit(Transform parent, string variant, string seat)
    {
        if (!Seats.TryGetValue(seat, out var s)) { Debug.LogWarning("[TavernBuilder] no seat " + seat); return; }
        float hips = 0.6f;
        foreach (var kv in HipsHeight) if (variant.StartsWith(kv.Key)) hips = kv.Value;
        Quaternion r = Quaternion.Euler(0f, s.yaw, 0f);
        // the sit pose has the hips 0.14 behind the root and ~0.13 above the seat
        Vector3 root = new Vector3(s.pos.x, 0f, s.pos.z) + r * new Vector3(0f, 0f, 0.14f);
        root.y = Mathf.Max(-0.05f, s.pos.y + 0.13f - hips);
        var go = Npc(parent, variant, root, s.yaw);
        if (go != null) go.name = "NPC_" + variant + " (" + seat + ")";
    }

    static void MakeBarkeeper(GameObject keeper)
    {
        keeper.name = "Barkeeper";
        var talk = EnsureDialogue();
        var anim = keeper.GetComponentInChildren<Animator>();
        var col = keeper.AddComponent<CapsuleCollider>();
        col.isTrigger = true;
        float s = Mathf.Max(0.0001f, keeper.transform.lossyScale.y);
        col.radius = 1.1f / s; col.height = 2f / s; col.center = new Vector3(0f, 1f / s, 1.9f / s);   // reaches over the counter
        var trig = keeper.AddComponent<NPCDialogueTrigger>();
        var so = new SerializedObject(trig);
        so.FindProperty("dialogueData").objectReferenceValue = talk;
        so.FindProperty("npcAnimator").objectReferenceValue = anim;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static DialogueSequence EnsureDialogue()
    {
        var d = AssetDatabase.LoadAssetAtPath<DialogueSequence>(DialogueAsset);
        if (d != null) return d;
        d = ScriptableObject.CreateInstance<DialogueSequence>();
        d.firstTimeLines = new List<DialogueLine>
        {
            Line("Welcome to the Last Tankard. Last in the city, last before the walls, and the last one still pouring after midnight.",
                 "Bem-vindos ao Último Caneco. O último da cidade, o último antes das muralhas e o último que ainda serve depois da meia-noite."),
            Line("Sit where you like. The table by the fire is kept for those who come back from the field. You look like you might.",
                 "Sentem onde quiserem. A mesa perto do fogo fica guardada para quem volta do campo. Vocês têm cara de quem volta."),
        };
        d.randomRepeatedLines = new List<DialogueLine>
        {
            Line("Ale's warm, the bread's yesterday's, and nobody here asks questions. That's the house.",
                 "A cerveja está morna, o pão é de ontem e ninguém aqui faz perguntas. Essa é a casa."),
            Line("Keep your voices down near the window. Soldiers drink across the street.",
                 "Falem baixo perto da janela. Os soldados bebem do outro lado da rua."),
            Line("Your table's by the fire. It always will be.",
                 "A mesa de vocês é a do fogo. Sempre vai ser."),
        };
        AssetDatabase.CreateAsset(d, DialogueAsset);
        return d;
    }

    static DialogueLine Line(string en, string pt)
    {
        return new DialogueLine
        {
            speakerName = "Torvald",
            speakerID = "Barkeeper",
            text = en,
            localizedText = new LocalizedText(en, pt),
            localizedSpeakerName = new LocalizedText("Torvald", "Torvald"),
            eventType = DialogueEventType.None,
        };
    }

    // ---------------------------------------------------------------- materials

    static Material DarkMat()
    {
        string path = ArtDir + "/Materials/TV_OutsideDark.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        NightMat();
        m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        m.SetColor("_BaseColor", new Color(0.012f, 0.01f, 0.01f));
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    /// <summary>A thin piece (a door leaf) standing in a wall along z: turned so its thin side is across the wall.</summary>
    static GameObject Thin(Transform parent, string prefab, float x, float bottom, float z, string name)
    {
        var go = Put(parent, prefab, x, bottom, z, 0f, 1f, name);
        if (go == null) return null;
        Bounds b = WorldBounds(go);
        if (b.size.x > b.size.z) { Object.DestroyImmediate(go); go = Put(parent, prefab, x, bottom, z, 90f, 1f, name); }
        return go;
    }

    static Material NightMat()
    {
        string path = ArtDir + "/Materials/TV_WindowNight.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        if (!AssetDatabase.IsValidFolder(ArtDir)) AssetDatabase.CreateFolder("Assets/Art", "Tavern");
        if (!AssetDatabase.IsValidFolder(ArtDir + "/Materials")) AssetDatabase.CreateFolder(ArtDir, "Materials");
        m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        m.SetColor("_BaseColor", new Color(0.07f, 0.09f, 0.15f));
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    // ---------------------------------------------------------------- logic (made once, then left to the user)

    static Transform Root(Scene scene, string name)
    {
        foreach (GameObject r in scene.GetRootGameObjects()) if (r.name == name) return r.transform;
        var go = new GameObject(name);
        SceneManager.MoveGameObjectToScene(go, scene);
        go.transform.position = Origin;
        return go.transform;
    }

    static void EnsureDistrict(Transform logic)
    {
        if (logic.GetComponent<ExplorationDistrict>() != null) return;
        var d = logic.gameObject.AddComponent<ExplorationDistrict>();
        d.startHere = false;
        d.deactivateWhenAway = true;
        d.locationTitle = new LocalizedText("The Last Tankard", "O Último Caneco");
        d.locationSubtitle = new LocalizedText("Kirkestrand", "Kirkestrand");
    }

    // the fixed camera: high in the front-right corner, inside the room, looking at the bar, hearth and tables
    static readonly Vector3 CamPos = new Vector3(6.3f, 2.95f, -4.75f), CamLook = new Vector3(-1.6f, 0.3f, 1.5f);
    const float CamFov = 62f;

    static void EnsureCamera(Transform logic)
    {
        if (logic.Find("CameraZone") != null) return;
        var zone = new GameObject("CameraZone").transform; zone.SetParent(logic, false);
        zone.localPosition = new Vector3(0f, H / 2, 0f);
        var box = zone.gameObject.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(2 * HX, H, 2 * HZ);
        var cz = zone.gameObject.AddComponent<CameraZone>();
        var point = new GameObject("CameraPoint").transform; point.SetParent(zone, false);
        point.position = Origin + CamPos;
        point.rotation = Quaternion.LookRotation((Origin + CamLook) - point.position);
        var so = new SerializedObject(cz);
        so.FindProperty("mode").enumValueIndex = (int)CameraZone.ZoneMode.FixedPoint;
        so.FindProperty("fixedPoint").objectReferenceValue = point;
        so.FindProperty("lookAtPlayer").boolValue = false;
        so.FindProperty("alignWithRoad").boolValue = false;
        so.FindProperty("preset.fov").floatValue = CamFov;
        so.FindProperty("preset.blendTime").floatValue = 0f;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void EnsureBounds(Transform logic)
    {
        if (logic.Find("RoadBounds") != null) return;
        var rb = new GameObject("RoadBounds").transform; rb.SetParent(logic, false);
        rb.localPosition = new Vector3(0f, 1f, 0f);
        var box = rb.gameObject.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(2 * HX - 0.2f, 2f, 2 * HZ - 0.2f);
        var road = rb.gameObject.AddComponent<RoadBounds>();
        var so = new SerializedObject(road);
        so.FindProperty("direction").enumValueIndex = (int)RoadBounds.DirectionMode.None;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static InteractPrompt Prompt(Transform parent, string name, Vector3 local, LocalizedText text)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(PromptPrefab);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
        go.name = name;
        go.transform.localPosition = local;
        var p = go.GetComponent<InteractPrompt>();
        p.label = text;
        return p;
    }

    static void EnsureInteractions(Transform logic)
    {
        if (logic.Find("SpawnPoint") == null)
        {
            var sp = new GameObject("SpawnPoint").transform; sp.SetParent(logic, false);
            sp.localPosition = new Vector3(-HX + 1.4f, 0.05f, -3.3f); sp.localEulerAngles = new Vector3(0f, 90f, 0f);
        }
        if (logic.Find("Exit Door") == null)
        {
            var exit = new GameObject("Exit Door").transform; exit.SetParent(logic, false);
            exit.localPosition = new Vector3(-HX + 0.5f, 1f, -3.3f);
            var box = exit.gameObject.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(1.1f, 2f, 1.8f);
            var door = exit.gameObject.AddComponent<SceneDoor>();
            var prompt = Prompt(exit, "Prompt", new Vector3(0.3f, 1.6f, 0f), new LocalizedText("LEAVE", "SAIR"));
            var so = new SerializedObject(door);
            so.FindProperty("targetScene").stringValue = "Kirkestrand";
            so.FindProperty("spawnPointName").stringValue = "TavernExit";
            so.FindProperty("prompt").objectReferenceValue = prompt;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    static void EnsureLighting(Scene scene)
    {
        Scene active = SceneManager.GetActiveScene();
        SceneManager.SetActiveScene(scene);
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.14f, 0.12f, 0.11f);
        RenderSettings.ambientEquatorColor = new Color(0.10f, 0.08f, 0.06f);
        RenderSettings.ambientGroundColor = new Color(0.035f, 0.03f, 0.025f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.10f, 0.065f, 0.04f);
        RenderSettings.fogStartDistance = 5f;
        RenderSettings.fogEndDistance = 30f;
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.reflectionIntensity = 0.15f;
        if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
    }

    // ====================================================================== 3. connect to the city

    [MenuItem("Tools/SRPG/Tavern/3. Connect to Kirkestrand")]
    public static void ConnectToKirkestrand()
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (!scenes.Exists(s => s.path == ScenePath)) { scenes.Add(new EditorBuildSettingsScene(ScenePath, true)); EditorBuildSettings.scenes = scenes.ToArray(); }

        // the music: the tavern's own track while the player is inside
        var mmPf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Audio/MusicManager.prefab");
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(MusicClip);
        var mm = mmPf != null ? mmPf.GetComponent<MusicManager>() : null;
        if (mm != null && clip != null && !mm.playlist.Exists(t => t != null && t.sceneName == SceneName))
        {
            mm.playlist.Add(new MusicManager.SceneTrack { sceneName = SceneName, track = clip });
            EditorUtility.SetDirty(mmPf);
            AssetDatabase.SaveAssets();
        }

        Scene city = SceneManager.GetSceneByName("Kirkestrand");
        if (!city.IsValid() || !city.isLoaded) { Debug.LogError("[TavernBuilder] Open Kirkestrand first."); return; }

        foreach (var c in Object.FindObjectsByType<CompanionScenes>(FindObjectsInactive.Include))
            if (c.gameObject.scene == city && !c.scenes.Contains(SceneName)) { c.scenes.Add(SceneName); EditorUtility.SetDirty(c); }

        foreach (GameObject r in city.GetRootGameObjects()) if (r.name == "Door_To_Tavern") { Debug.Log("[TavernBuilder] Door already there."); EditorSceneManager.MarkSceneDirty(city); EditorSceneManager.SaveScene(city); return; }
        GameObject tavernDoor = null;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
            if (t.name == "SM_Door_To_Tavern" && t.gameObject.scene == city) { tavernDoor = t.gameObject; break; }
        if (tavernDoor == null) { Debug.LogError("[TavernBuilder] SM_Door_To_Tavern not found in Kirkestrand."); return; }

        // which side is the street: the direction with open space and ground at the door's level
        Bounds b = WorldBounds(tavernDoor);
        Vector3 foot = new Vector3(b.center.x, b.min.y, b.center.z);
        Vector3 street = Vector3.zero; float best = -1f;
        foreach (var d0 in new[] { -tavernDoor.transform.right, tavernDoor.transform.right, tavernDoor.transform.forward, -tavernDoor.transform.forward })
        {
            Vector3 d = d0; d.y = 0f; d.Normalize();
            Vector3 eye = foot + Vector3.up * 1.2f + d * 0.5f;
            float free = Physics.Raycast(eye, d, out RaycastHit wall, 4f) ? wall.distance : 4f;
            bool ground = Physics.Raycast(foot + d * 1.6f + Vector3.up * 3f, Vector3.down, out RaycastHit g, 6f) && Mathf.Abs(g.point.y - foot.y) < 0.8f;
            float score = free + (ground ? 2f : 0f);
            if (score > best) { best = score; street = d; }
        }
        if (Physics.Raycast(foot + street * 1.2f + Vector3.up * 4f, Vector3.down, out RaycastHit gr, 8f)) foot.y = gr.point.y;

        var door = new GameObject("Door_To_Tavern");
        SceneManager.MoveGameObjectToScene(door, city);
        door.transform.position = foot + street * 0.6f + Vector3.up * 1.1f;
        door.transform.rotation = Quaternion.LookRotation(street);
        var box = door.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(1.6f, 2.2f, 1.4f);
        var sd = door.AddComponent<SceneDoor>();
        var prompt = Prompt(door.transform, "Prompt", new Vector3(0f, 1.9f, 0f), new LocalizedText("TAVERN", "TAVERNA"));
        prompt.transform.localScale = Vector3.one * 2.2f;
        var so = new SerializedObject(sd);
        so.FindProperty("targetScene").stringValue = SceneName;
        so.FindProperty("spawnPointName").stringValue = "SpawnPoint";
        so.FindProperty("prompt").objectReferenceValue = prompt;
        so.ApplyModifiedPropertiesWithoutUndo();

        var exit = new GameObject("TavernExit");
        SceneManager.MoveGameObjectToScene(exit, city);
        exit.transform.position = foot + street * 1.4f + Vector3.up * 0.05f;
        exit.transform.rotation = Quaternion.LookRotation(street);

        EditorSceneManager.MarkSceneDirty(city);
        EditorSceneManager.SaveScene(city);
        Debug.Log("[TavernBuilder] Kirkestrand connected to the Tavern (street side " + street + ").");
    }
}
