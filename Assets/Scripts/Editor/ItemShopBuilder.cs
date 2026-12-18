using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// The Item Shop of Kirkestrand: a separate scene (like the War Room) entered through SM_Door_to_Shop in the
/// Workers District. Inside, the player walks side-scroller style (left / right only, SideScrollRoom) along a
/// cluttered wooden shop: counter with the shopkeeper, shelves of bottles, a weapon wall, barrels and crates.
///
/// Kitbashed from single prefabs of the Leartes packs, one object per piece (all editable).
///   1. Build Scene  - (re)makes the "Shop (generated)" room; the Logic root (camera, doors, shopkeeper) is made
///                     once and then left to you. Turn "rebuildRoom" off on the room's marker to keep your edits.
///   2. Connect to Kirkestrand - build settings, CompanionScenes, and the door at SM_Door_to_Shop.
/// </summary>
public static class ItemShopBuilder
{
    const string ScenePath = "Assets/Scenes/ItemShop.unity";
    const string SceneName = "ItemShop";
    const string RoomRootName = "Shop (generated)";
    const string ShopAsset = "Assets/Data/Shops/Item Shop - Kirkestrand.asset";
    const string DialogueAsset = "Assets/Data/Dialogues/Interactable NPC/Shopkeeper - Item Shop.asset";
    const string PromptPrefab = "Assets/Resources/UI/WarRoom/InteractPrompt.prefab";
    public static readonly Vector3 Origin = new Vector3(1400f, 0f, 800f);

    // the room (local metres): x -HX..HX along the walk, back wall face at z = BackZ, walk line at z = WalkZ
    const float HX = 9f, BackZ = 3.0f, FrontZ = -3.0f, WalkZ = -0.4f, H = 3.2f;

    const string U = "Assets/LeartesStudios/UnderwaterShip/Art/Prefabs/";
    const string D = "Assets/LeartesStudios/DemonicVillage/Art/Prefabs/";
    const string M = "Assets/LeartesStudios/MedievalLakesideTown/HDRP/Art/Prefabs/";
    const string C = "Assets/LeartesStudios/Dark_Fantasy_Church/HDRP/Art/Prefabs/";
    const string F = "Assets/LeartesStudios/FireWatchTower/HDRP/Art/Prefabs/";

    // ====================================================================== 1. scene

    [MenuItem("Tools/SRPG/Item Shop/1. Build Scene")]
    public static void BuildScene()
    {
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool wasOpen = scene.IsValid() && scene.isLoaded;
        if (wasOpen && scene.isDirty) { Debug.LogError("[ItemShopBuilder] Save the ItemShop scene first (it has unsaved changes)."); return; }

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
        Debug.Log("[ItemShopBuilder] " + ScenePath + " built.");
    }

    static void BuildInto(Scene scene)
    {
        GameObject old = null;
        foreach (GameObject r in scene.GetRootGameObjects()) if (r.name == RoomRootName) old = r;
        if (old != null)
        {
            var marker = old.GetComponent<WarRoomGenerated>();
            if (marker != null && !marker.rebuildRoom) Debug.LogWarning("[ItemShopBuilder] 'Rebuild Room' is off: the room was left as it is.");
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
            BuildCounter(room);
            BuildShelves(room);
            BuildLeftCorner(room);
            BuildWeaponWall(room);
            BuildLights(room);
            BuildExitLight(room);
        }

        Transform logic = Root(scene, "ItemShop Logic");
        EnsureDistrict(logic);
        EnsureCamera(logic);
        EnsureInteractions(logic);
        EnsureShopkeeper(logic);
        EnsureLighting(scene);
    }

    // ---------------------------------------------------------------- placing pieces

    /// <summary>A prefab piece whose renderers' bounds are centred on (x, z) with their bottom at `bottom`
    /// (room-local), so every pack's own pivot is ignored.</summary>
    static GameObject Put(Transform parent, string prefab, float x, float bottom, float z, float yaw = 0f, float scale = 1f, string name = null, Vector3 tilt = default)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(prefab + ".prefab");
        if (pf == null) { Debug.LogWarning("[ItemShopBuilder] missing " + prefab); return null; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
        if (name != null) go.name = name;
        go.transform.localRotation = Quaternion.Euler(tilt.x, yaw, tilt.z);
        go.transform.localScale = Vector3.one * scale;
        go.transform.localPosition = Vector3.zero;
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

    // ---------------------------------------------------------------- shell: floor, walls, ceiling, timber

    static void BuildShell(Transform room)
    {
        var shell = Group(room, "Shell");

        // floor: 3 m plank tiles, and one plain collider under them
        var floor = Group(shell, "Floor");
        for (float x = -HX - 3f; x < HX; x += 3f)   // one row more on the left: the ground outside the exit
            for (float z = FrontZ - 3f; z < BackZ + 0.5f; z += 3f)
                Put(floor, D + "SM_Floor01", x + 1.5f, -0.2f, z + 1.5f, 0f, 1f, "Floor " + x + "," + z);
        Box(shell, "Floor Collider", new Vector3(0f, -0.25f, 0f), new Vector3(2 * HX + 2f, 0.5f, 14f));

        // back wall: dark timber-framed panels, one with windows; side walls the same
        var walls = Group(shell, "Walls");
        string[] back = { "SM_Wall13", "SM_Wall14", "SM_Wall21", "SM_Wall16", "SM_Wall21", "SM_Wall15" };
        for (int i = 0; i < 6; i++)
            Put(walls, D + back[i], -HX + 1.5f + 3f * i, 0f, BackZ + 0.28f, 90f, 1f, "Back " + back[i]);
        Put(walls, D + "SM_Wall14", HX + 0.28f, 0f, 1.5f, 0f, 1f, "Right Wall Back");
        Put(walls, D + "SM_Wall16", HX + 0.28f, 0f, -1.5f, 0f, 1f, "Right Wall Front");
        // the left wall has the way out: a doorway on the walk line, daylight coming in through it
        Put(walls, D + "SM_Wall14", -HX - 0.28f, 0f, 2.4f, 0f, 1f, "Left Wall Back");
        Put(walls, D + "SM_WallDoorway01", -HX - 0.28f, 0f, WalkZ, 0f, 1f, "Left Wall Exit Doorway");
        Put(walls, D + "SM_Wall16", -HX - 0.28f, 0f, -3.3f, 0f, 1f, "Left Wall Front");
        Box(walls, "Back Collider", new Vector3(0f, H / 2, BackZ + 0.3f), new Vector3(2 * HX, H, 0.6f));
        Box(walls, "Left Collider", new Vector3(-HX - 0.3f, H / 2, 0f), new Vector3(0.6f, H, 8f));
        Box(walls, "Right Collider", new Vector3(HX + 0.3f, H / 2, 0f), new Vector3(0.6f, H, 8f));

        // ceiling: plank tiles face down, crossed by beams; posts along the back wall; a header beam in front
        var ceil = Group(shell, "Ceiling");
        for (float x = -HX; x < HX; x += 3f)
            for (float z = FrontZ - 3f; z < BackZ + 0.5f; z += 3f)
                Put(ceil, D + "SM_Floor01", x + 1.5f, H, z + 1.5f, 0f, 1f, "Ceiling " + x + "," + z, new Vector3(180f, 0f, 0f));
        for (int i = 0; i <= 6; i++)
        {
            float x = -HX + 3f * i;
            Put(ceil, D + "SM_Beam", x, H - 0.3f, BackZ - 1.5f, 0f, 1f, "Beam " + i + " back");
            Put(ceil, D + "SM_Beam", x, H - 0.3f, BackZ - 4.5f, 0f, 1f, "Beam " + i + " front");
            if (i > 0 && i < 6) Put(ceil, M + "SM_WoodBeam_01", x, 0f, BackZ - 0.12f, 0f, 1.07f, "Post " + i);
        }
        for (int i = 0; i < 6; i++) Put(ceil, D + "SM_Beam", -HX + 1.5f + 3f * i, H - 0.3f, FrontZ + 0.2f, 90f, 1f, "Header " + i);
        // two dark posts in the foreground frame the view, as in an old shop
        Put(ceil, M + "SM_WoodBeam_01", -HX + 0.4f, 0f, FrontZ + 0.2f, 0f, 1.07f, "Front Post L");
        Put(ceil, M + "SM_WoodBeam_01", HX - 0.4f, 0f, FrontZ + 0.2f, 0f, 1.07f, "Front Post R");

        // the front wall is behind the camera: it blocks the sun (shadows) but is never drawn; also a roof cap
        var front = Box(shell, "Front Shadow Wall", new Vector3(0f, 2f, -9f), new Vector3(2 * HX + 4f, 5f, 0.3f), true);
        front.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        Object.DestroyImmediate(front.GetComponent<Collider>());
        var roof = Box(shell, "Roof Shadow Cap", new Vector3(0f, H + 0.6f, -3f), new Vector3(2 * HX + 4f, 0.3f, 13f), true);
        roof.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        Object.DestroyImmediate(roof.GetComponent<Collider>());
        foreach (float side in new[] { -1f, 1f })
        {
            var s = Box(shell, "Side Shadow Wall " + side, new Vector3(side * (HX + 2f), 2f, -6f), new Vector3(0.3f, 5f, 7f), true);
            s.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            Object.DestroyImmediate(s.GetComponent<Collider>());
        }
    }

    // ---------------------------------------------------------------- the counter

    static void BuildCounter(Transform room)
    {
        var counter = Group(room, "Counter");
        // three cabinets side by side make the counter, doors to the customer
        for (int i = 0; i < 3; i++) Put(counter, D + "SM_Wardrobe01", -0.67f + 1.17f * i + 0.5f, 0f, 1.0f, -90f, 1f, "Counter Cabinet " + i);
        float top = 1.17f;
        Box(counter, "Counter Collider", new Vector3(0.5f, 0.6f, 1.0f), new Vector3(3.6f, 1.2f, 0.8f));
        // goods on the counter
        Put(counter, D + "SM_lantern", -0.85f, top, 0.95f, 0f, 1f, "Counter Lantern");
        Put(counter, U + "SM_Jug01", -0.35f, top, 1.15f, 20f);
        Put(counter, U + "SM_Bottle02", -0.05f, top, 0.85f);
        Put(counter, U + "SM_Bottle04", 0.12f, top, 1.05f);
        Put(counter, U + "SM_Flask", 0.3f, top, 0.8f, 40f);
        Put(counter, C + "SM_Book_Open_01", 0.85f, top, 1.0f, -8f, 1f, "Ledger");
        Put(counter, C + "SM_Coins_01", 1.35f, top, 0.9f, 0f, 1f, "Coins");
        Put(counter, C + "SM_Candle_Holder_02", 1.75f, top, 1.1f);
        Put(counter, U + "SM_Bottle05", 1.95f, top, 0.8f);
        Put(counter, D + "SM_basket02", 2.75f, 0f, 0.45f, 15f, 1f, "Basket by the counter");
    }

    // ---------------------------------------------------------------- shelves of bottles behind the counter

    static readonly string[] Bottles = { U + "SM_Bottle01", U + "SM_Bottle02", U + "SM_Bottle03", U + "SM_Bottle04", U + "SM_Bottle05", U + "SM_Bottle06", U + "SM_Flask", U + "SM_Jug01", U + "SM_Jug02", D + "SM_pot01", D + "SM_pot03", C + "SM_Vase_Pot_01", C + "SM_Book_01", C + "SM_Book_02" };

    static void BuildShelves(Transform room)
    {
        var shelves = Group(room, "Shelves");
        float sz = BackZ - 0.32f;
        var a = Put(shelves, C + "SM_Shelf_02", -1.2f, 0f, sz, 90f, 1f, "Shelf A");
        var b = Put(shelves, C + "SM_Shelf_02", 0.5f, 0f, sz, 90f, 1f, "Shelf B");
        var c = Put(shelves, C + "SM_Shelf_02", 2.2f, 0f, sz, 90f, 1f, "Shelf C");
        var d = Put(shelves, C + "SM_Shelf_02", -4.6f, 0f, sz, 90f, 1f, "Shelf D");
        var e = Put(shelves, F + "SM_shelf_l", 3.7f, 0f, BackZ - 0.18f, 90f, 1f, "Shelf E");
        int seed = 11;
        foreach (var s in new[] { a, b, c, d, e }) if (s != null) Fill(s, ref seed);
        // a small shelf board over the shelves with pots and a ship's lantern
        Put(shelves, D + "SM_Shelf01", 0.5f, 2.62f, BackZ - 0.2f, 90f, 1.2f, "High Board");
        Put(shelves, D + "SM_pot05", 0.0f, 2.68f, BackZ - 0.2f);
        Put(shelves, D + "SM_pot02", 0.6f, 2.68f, BackZ - 0.2f);
        Put(shelves, D + "SM_pot04", 1.1f, 2.68f, BackZ - 0.2f);
    }

    /// <summary>Stands bottles, jars and books on every board of a shelf: it finds the boards by casting down
    /// through the shelf (temporary mesh colliders, removed after).</summary>
    static void Fill(GameObject shelf, ref int seed)
    {
        var temp = new List<Collider>();
        foreach (var mf in shelf.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null || mf.GetComponent<Collider>() != null) continue;
            var mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; temp.Add(mc);
        }
        Physics.SyncTransforms();
        Bounds bb = WorldBounds(shelf);
        Transform parent = shelf.transform.parent;
        var rnd = new System.Random(seed++);
        Vector3 axis = parent.right;
        float half = Mathf.Abs(Vector3.Dot(bb.extents, new Vector3(Mathf.Abs(axis.x), 0f, Mathf.Abs(axis.z)))) - 0.12f;
        Vector3 centre = bb.center;
        // the boards: cast down at the middle, one hit after another
        var boards = new List<float>();
        float y = bb.max.y + 0.05f;
        for (int guard = 0; guard < 12 && y > bb.min.y + 0.05f; guard++)
        {
            if (!Physics.Raycast(new Vector3(centre.x, y, centre.z), Vector3.down, out RaycastHit hit, y - bb.min.y + 0.1f)) break;
            boards.Add(hit.point.y);
            y = hit.point.y - 0.06f;
            // skip the thickness of this board
            for (int k = 0; k < 6 && Physics.Raycast(new Vector3(centre.x, y, centre.z), Vector3.down, out RaycastHit h2, 0.06f); k++) y -= 0.06f;
        }
        for (int i = 0; i < boards.Count; i++)
        {
            float by = boards[i];
            float room = i > 0 ? boards[i - 1] - by : 0.5f;
            if (room < 0.2f || by < bb.min.y + 0.1f) continue;
            if (i == 0 && by > bb.max.y - 0.1f) continue;     // the shelf's top: leave it (the high board is above)
            for (float t = -half; t <= half; t += 0.17f + (float)rnd.NextDouble() * 0.12f)
            {
                if (rnd.NextDouble() < 0.18) continue;           // a gap here and there
                string pick = Bottles[rnd.Next(Bottles.Length)];
                Vector3 at = centre + axis * t + parent.forward * (float)((rnd.NextDouble() - 0.5) * 0.12);
                Vector3 local = parent.InverseTransformPoint(new Vector3(at.x, by, at.z));
                var go = Put(parent, pick, local.x, local.y, local.z, (float)rnd.NextDouble() * 360f, 1f);
                if (go == null) continue;
                go.transform.SetParent(shelf.transform, true);
                if (WorldBounds(go).size.y > room - 0.03f) Object.DestroyImmediate(go);
            }
        }
        foreach (var t in temp) Object.DestroyImmediate(t);
    }

    // ---------------------------------------------------------------- left: the door side, stock and crates

    static void BuildLeftCorner(Transform room)
    {
        var left = Group(room, "Left Side");
        Put(left, C + "SM_Door_Small_01", -HX + 1.5f, 0f, BackZ - 0.1f, 90f, 0.62f, "Shop Door (exit)");
        Put(left, D + "SM_barrel", -6.1f, 0f, 2.3f, 0f, 1f, "Barrel 1");
        Put(left, D + "SM_barrel", -5.6f, 0f, 1.6f, 70f, 1f, "Barrel 2");
        Put(left, U + "SM_Crate", -3.1f, 0f, 2.25f, 10f, 1.3f, "Crate 1");
        Put(left, U + "SM_Crate", -3.05f, 0.61f, 2.3f, -15f, 1.1f, "Crate 2");
        Put(left, U + "SM_Globe", -3.05f, 1.13f, 2.3f, 30f, 0.75f, "Globe");
        Put(left, U + "SM_Cargo", -3.6f, 0f, 1.55f, 75f, 1.2f, "Cargo");
        Put(left, U + "SM_Sack01", -4.4f, 0f, 1.65f, 0f, 1f, "Sack 1");
        Put(left, U + "SM_Sack03", -4.0f, 0f, 1.35f, 50f, 1f, "Sack 2");
        Put(left, U + "SM_LargeChest", -6.9f, 0f, 1.0f, 90f, 1f, "Chest");
        Put(left, U + "SM_Lantern01", -6.1f, 2.3f, 2.5f, 0f, 0.7f, "Wall Lantern");
        Box(left, "Stock Collider", new Vector3(-4.6f, 0.6f, 1.9f), new Vector3(4.2f, 1.2f, 1.2f));
    }

    // ---------------------------------------------------------------- right: the weapon wall and armour corner

    static void BuildWeaponWall(Transform room)
    {
        var right = Group(room, "Right Side");
        float wz = BackZ - 0.08f;
        // a plank board on the wall with the arms hung on it
        Put(right, M + "SM_WoodenWall_01", 5.6f, 0.9f, wz, 0f, 1.25f, "Weapon Board 1");
        Put(right, M + "SM_WoodenWall_01", 6.85f, 0.9f, wz, 0f, 1.25f, "Weapon Board 2");
        Put(right, M + "SM_Halberd", 5.1f, 0.45f, wz - 0.18f, 90f, 1f, "Halberd", new Vector3(0f, 0f, 0f));
        Put(right, M + "SM_Spear", 5.45f, 0.3f, wz - 0.18f, 90f, 1f, "Spear");
        Put(right, M + "SM_Sword", 5.95f, 1.0f, wz - 0.12f, 90f, 1f, "Sword");
        Put(right, M + "SM_Sword_Scabbard", 6.35f, 1.0f, wz - 0.12f, 90f, 1f, "Scabbard");
        Put(right, M + "SM_Axe", 6.8f, 1.35f, wz - 0.12f, 90f, 1f, "Axe");
        Put(right, M + "SM_Warhammer", 7.2f, 1.1f, wz - 0.15f, 90f, 1f, "Warhammer");
        Put(right, M + "SM_Bow", 7.6f, 1.0f, wz - 0.12f, 90f, 1f, "Bow");
        // a table of goods, a chest and barrels
        Put(right, C + "SM_Table_01", 6.2f, 0f, 1.45f, 90f, 0.85f, "Goods Table");
        Put(right, M + "SM_Quiver", 5.6f, 0.72f, 1.45f, 70f, 1f, "Quiver", new Vector3(0f, 0f, 80f));
        Put(right, C + "SM_scroll_01", 6.3f, 0.72f, 1.35f, 20f);
        Put(right, C + "SM_scroll_02", 6.55f, 0.72f, 1.55f, -30f);
        Put(right, U + "SM_Telescope01", 6.9f, 0.72f, 1.4f, 80f, 0.8f, "Telescope");
        Put(right, C + "SM_Chest", 8.2f, 0f, 2.1f, 0f, 1f, "Iron Chest");
        Put(right, D + "SM_barrel", 8.25f, 0f, 0.9f, 30f, 1f, "Barrel 3");
        Put(right, U + "SM_ShipWheel", 8.7f, 1.3f, -0.6f, 90f, 0.8f, "Ship Wheel");
        Box(right, "Goods Collider", new Vector3(6.6f, 0.6f, 1.7f), new Vector3(4.6f, 1.2f, 1.6f));
    }

    // ---------------------------------------------------------------- lights

    static void BuildLights(Transform room)
    {
        var lights = Group(room, "Lights");
        var ch = Put(lights, U + "SM_Chandelier", 0.5f, H - 1.0f, 0.4f, 0f, 1f, "Chandelier");
        Lamp(lights, "Chandelier Light", new Vector3(0.5f, H - 1.0f, 0.4f), 5.5f, 9f, true);
        Lamp(lights, "Counter Lantern Light", new Vector3(-0.85f, 1.45f, 0.95f), 1.2f, 3.5f, false);
        Lamp(lights, "Wall Lantern Light", new Vector3(-6.1f, 2.6f, 2.3f), 2.2f, 5f, false);
        Lamp(lights, "Weapon Wall Light", new Vector3(6.4f, 2.5f, 1.2f), 2.6f, 5.5f, false);
        // cool daylight from the windows of the back wall, soft
        var win = new GameObject("Window Fill").transform; win.SetParent(lights, false);
        win.localPosition = new Vector3(0f, 2.4f, -4f); win.localEulerAngles = new Vector3(20f, 0f, 0f);
        var wl = win.gameObject.AddComponent<Light>(); wl.type = LightType.Spot; wl.color = new Color(0.70f, 0.76f, 0.88f);
        wl.intensity = 6f; wl.range = 14f; wl.spotAngle = 110f; wl.innerSpotAngle = 60f; wl.shadows = LightShadows.None;
    }

    /// <summary>Daylight through the left doorway: a glowing opening, a sun spot shining in (its shape cut by the
    /// doorway's shadow) and soft light shafts, so the way out reads at a glance.</summary>
    static void BuildExitLight(Transform room)
    {
        var exit = Group(room, "Exit Light");
        exit.localPosition = new Vector3(-HX - 0.3f, 0f, WalkZ);
        // the bright street seen through the opening
        var day = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Object.DestroyImmediate(day.GetComponent<Collider>());
        day.name = "Daylight Outside"; day.transform.SetParent(exit, false);
        day.transform.localPosition = new Vector3(-1.8f, 2.0f, 0f); day.transform.localEulerAngles = new Vector3(0f, -90f, 0f);
        day.transform.localScale = new Vector3(7f, 5f, 1f);
        var dr = day.GetComponent<MeshRenderer>(); dr.sharedMaterial = DaylightMat(); dr.shadowCastingMode = ShadowCastingMode.Off; dr.receiveShadows = false;
        // the sun coming in, low, through the doorway
        var sun = new GameObject("Doorway Sun").transform; sun.SetParent(exit, false);
        sun.localPosition = new Vector3(-2.6f, 2.6f, 0f); sun.localEulerAngles = new Vector3(28f, 90f, 0f);
        var sl = sun.gameObject.AddComponent<Light>(); sl.type = LightType.Spot; sl.color = new Color(1f, 0.88f, 0.68f);
        sl.intensity = 60f; sl.range = 12f; sl.spotAngle = 70f; sl.innerSpotAngle = 25f; sl.shadows = LightShadows.Soft; sl.shadowNearPlane = 0.3f;
        // a soft fill just inside, so the doorway frame glows warm
        var fill = new GameObject("Doorway Fill").transform; fill.SetParent(exit, false);
        fill.localPosition = new Vector3(0.9f, 1.3f, 0f);
        var fl = fill.gameObject.AddComponent<Light>(); fl.type = LightType.Point; fl.color = new Color(1f, 0.86f, 0.66f);
        fl.intensity = 2.2f; fl.range = 4f; fl.shadows = LightShadows.None;
        // light shafts: soft additive planes leaning in from the opening
        Material shaft = ShaftMat();
        for (int i = 0; i < 3; i++)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = "Light Shaft " + i; q.transform.SetParent(exit, false);
            q.transform.localPosition = new Vector3(1.45f + 0.12f * i, 1.25f, -0.35f + 0.35f * i);
            q.transform.localEulerAngles = new Vector3(0f, 0f, -32f + 5f * i);
            q.transform.localScale = new Vector3(3.2f, 0.9f - 0.15f * i, 1f);
            var r = q.GetComponent<MeshRenderer>(); r.sharedMaterial = shaft; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        }
    }

    const string ArtDir = "Assets/Art/ItemShop";

    static Material DaylightMat()
    {
        string path = ArtDir + "/Shop_Daylight.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        Directory.CreateDirectory(ArtDir);
        m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        m.SetColor("_BaseColor", new Color(1.25f, 1.12f, 0.92f));
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Material ShaftMat()
    {
        string path = ArtDir + "/Shop_LightShaft.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        Directory.CreateDirectory(ArtDir);
        // soft gradient: bright at the opening end, fading along, soft at the edges
        string texPath = ArtDir + "/T_LightShaft.png";
        if (!File.Exists(texPath))
        {
            var t = new Texture2D(256, 64, TextureFormat.RGBA32, false);
            for (int x = 0; x < 256; x++)
                for (int y = 0; y < 64; y++)
                {
                    float u = x / 255f, v = y / 63f;
                    float along = Mathf.Pow(1f - u, 1.6f) * Mathf.SmoothStep(0f, 1f, u * 8f);
                    float across = Mathf.Sin(v * Mathf.PI);
                    float a = along * across * across;
                    t.SetPixel(x, y, new Color(1f, 0.9f, 0.72f, a));
                }
            t.Apply();
            File.WriteAllBytes(texPath, t.EncodeToPNG());
            AssetDatabase.ImportAsset(texPath);
            var imp = (TextureImporter)AssetImporter.GetAtPath(texPath);
            imp.wrapMode = TextureWrapMode.Clamp; imp.alphaIsTransparency = true; imp.mipmapEnabled = false; imp.SaveAndReimport();
        }
        m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        m.SetFloat("_Surface", 1f);      // transparent
        m.SetFloat("_Blend", 2f);        // additive
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Cull", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
        m.SetColor("_BaseColor", new Color(1f, 0.85f, 0.6f, 0.22f));
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static void Lamp(Transform parent, string name, Vector3 at, float intensity, float range, bool shadows)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = at;
        var l = go.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.70f, 0.42f);
        l.intensity = intensity; l.range = range; l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        if (shadows)
        {
            l.shadowNearPlane = 0.25f;
            var ad = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
            var so = new SerializedObject(ad); so.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue = 1; so.ApplyModifiedPropertiesWithoutUndo();
        }
        var ff = go.AddComponent<Title.FireFlicker>(); ff.baseIntensity = intensity; ff.amount = 0.08f; ff.speed = 3f;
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
    }

    static void EnsureCamera(Transform logic)
    {
        if (logic.Find("CameraZone") != null) return;
        var zone = new GameObject("CameraZone").transform; zone.SetParent(logic, false);
        zone.localPosition = new Vector3(0f, H / 2, 0f);
        var box = zone.gameObject.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(2 * HX + 2f, H + 2f, 10f);
        var cz = zone.gameObject.AddComponent<CameraZone>();
        var point = new GameObject("CameraPoint").transform; point.SetParent(zone, false);
        point.position = Origin + new Vector3(0f, 1.6f, -5.0f);
        point.rotation = Quaternion.Euler(4f, 0f, 0f);
        var so = new SerializedObject(cz);
        so.FindProperty("mode").enumValueIndex = (int)CameraZone.ZoneMode.FixedPoint;
        so.FindProperty("fixedPoint").objectReferenceValue = point;
        so.FindProperty("lookAtPlayer").boolValue = false;
        so.FindProperty("alignWithRoad").boolValue = false;
        so.FindProperty("preset.fov").floatValue = 42f;
        so.FindProperty("preset.blendTime").floatValue = 0f;
        so.ApplyModifiedPropertiesWithoutUndo();

        // the walk line: left / right only; the camera point follows the player along it
        var line = new GameObject("Walk Line").transform; line.SetParent(logic, false);
        line.localPosition = new Vector3(0f, 0f, WalkZ);
        var side = line.gameObject.AddComponent<SideScrollRoom>();
        side.cameraPoint = point;
        side.walkMinX = -HX + 0.9f; side.walkMaxX = HX - 0.9f;
        side.roomHalfWidth = HX;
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
            sp.localPosition = new Vector3(-HX + 2.2f, 0.05f, WalkZ); sp.localEulerAngles = new Vector3(0f, 90f, 0f);
        }
        if (logic.Find("Exit Door") == null && logic.Find("Shop Exit (left doorway)") == null)
        {
            var exit = new GameObject("Exit Door").transform; exit.SetParent(logic, false);
            exit.name = "Shop Exit (left doorway)";
            exit.localPosition = new Vector3(-HX + 0.9f, 1f, WalkZ);
            var box = exit.gameObject.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(1.6f, 2f, 2.4f);
            var door = exit.gameObject.AddComponent<SceneDoor>();
            var prompt = Prompt(exit, "Prompt", new Vector3(0.3f, 1.45f, 0f), new LocalizedText("HEAD OUTSIDE", "SAIR"));
            var so = new SerializedObject(door);
            so.FindProperty("targetScene").stringValue = "Kirkestrand";
            so.FindProperty("spawnPointName").stringValue = "ItemShopExit";
            so.FindProperty("prompt").objectReferenceValue = prompt;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    // ---------------------------------------------------------------- the shopkeeper and what she sells

    static void EnsureShopkeeper(Transform logic)
    {
        if (logic.Find("Shopkeeper") != null) return;
        ShopData shop = EnsureShopData();
        DialogueSequence talk = EnsureDialogue(shop);

        // a copy of an old woman of the city (her model, rig and idle), standing behind the counter
        GameObject src = null;
        foreach (var a in Object.FindObjectsByType<Animator>(FindObjectsInactive.Include))
            if (a.gameObject.scene.name == "Kirkestrand" && a.name == "Old_Woman" && a.transform.parent != null && a.transform.parent.name.StartsWith("NPC")) { src = a.gameObject; break; }
        if (src == null) { Debug.LogError("[ItemShopBuilder] Open Kirkestrand (NPC`S/Old_Woman is copied as the shopkeeper)."); return; }
        var keeper = Object.Instantiate(src);
        keeper.name = "Shopkeeper";
        SceneManager.MoveGameObjectToScene(keeper, logic.gameObject.scene);
        keeper.transform.SetParent(logic, false);
        keeper.transform.localScale = src.transform.lossyScale;
        keeper.transform.localPosition = new Vector3(0.5f, 0f, 1.95f);
        keeper.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        // only the body stays: no city behaviour
        foreach (var c in keeper.GetComponents<Component>())
            if (!(c is Transform) && !(c is Animator) && !(c is Renderer) && !(c is MeshFilter)) Object.DestroyImmediate(c);
        var anim = keeper.GetComponent<Animator>(); if (anim != null) anim.applyRootMotion = false;

        // talking to her: a trigger that reaches the walk line in front of the counter
        var col = keeper.AddComponent<CapsuleCollider>();
        col.isTrigger = true;
        float s = Mathf.Max(0.0001f, keeper.transform.lossyScale.y);
        col.radius = 1.6f / s; col.height = 2f / s; col.center = new Vector3(0f, 1f / s, 2.4f / s);   // forward = toward the walk line
        var trig = keeper.AddComponent<NPCDialogueTrigger>();
        var so = new SerializedObject(trig);
        so.FindProperty("dialogueData").objectReferenceValue = talk;
        so.FindProperty("npcAnimator").objectReferenceValue = anim;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static ShopData EnsureShopData()
    {
        var shop = AssetDatabase.LoadAssetAtPath<ShopData>(ShopAsset);
        if (shop != null) return shop;
        shop = ScriptableObject.CreateInstance<ShopData>();
        shop.title = new LocalizedText("Sigrid's Sundries", "Miudezas da Sigrid");
        shop.itemDatabase = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/items.srpg.json");
        foreach (string n in new[] { "Potion of Healing", "Potion of Greater Healing", "Ether", "Stamina Tonic", "Antidote", "Fire Flask" })
            shop.entries.Add(new ShopEntry { itemName = n });
        AssetDatabase.CreateAsset(shop, ShopAsset);
        return shop;
    }

    static DialogueSequence EnsureDialogue(ShopData shop)
    {
        var d = AssetDatabase.LoadAssetAtPath<DialogueSequence>(DialogueAsset);
        if (d != null) return d;
        d = ScriptableObject.CreateInstance<DialogueSequence>();
        d.firstTimeLines = new List<DialogueLine>
        {
            Line("Oh! A customer. Mind the bottles, dear - half of them are older than you.",
                 "Oh! Um cliente. Cuidado com as garrafas, querido - metade delas é mais velha que você.", DialogueEventType.None, null),
            Line("Tonics, salves, a flask of fire for the stubborn ones. Everything a soldier forgets to pack. Have a look.",
                 "Tônicos, pomadas, um frasco de fogo para os teimosos. Tudo o que um soldado esquece de levar. Dê uma olhada.", DialogueEventType.OpenShop, shop),
        };
        d.randomRepeatedLines = new List<DialogueLine>
        {
            Line("Back again? Good. The dead don't buy potions.", "De volta? Ótimo. Os mortos não compram poções.", DialogueEventType.OpenShop, shop),
            Line("Fresh from the still this morning. Mostly fresh.", "Saiu do alambique hoje de manhã. Quase tudo fresco.", DialogueEventType.OpenShop, shop),
            Line("Take what you need, dear. Pay what it costs.", "Leve o que precisar, querido. Pague o que custa.", DialogueEventType.OpenShop, shop),
        };
        AssetDatabase.CreateAsset(d, DialogueAsset);
        return d;
    }

    static DialogueLine Line(string en, string pt, DialogueEventType ev, ShopData shop)
    {
        return new DialogueLine
        {
            speakerName = "Sigrid",
            speakerID = "Shopkeeper",
            text = en,
            localizedText = new LocalizedText(en, pt),
            localizedSpeakerName = new LocalizedText("Sigrid", "Sigrid"),
            eventType = ev,
            shop = shop,
        };
    }

    static void EnsureLighting(Scene scene)
    {
        Scene active = SceneManager.GetActiveScene();
        SceneManager.SetActiveScene(scene);
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.36f, 0.31f, 0.26f);
        RenderSettings.ambientEquatorColor = new Color(0.25f, 0.20f, 0.15f);
        RenderSettings.ambientGroundColor = new Color(0.12f, 0.10f, 0.08f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.14f, 0.12f, 0.10f);
        RenderSettings.fogStartDistance = 9f;
        RenderSettings.fogEndDistance = 40f;
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.reflectionIntensity = 0.3f;
        if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
    }

    // ====================================================================== 2. connect to the city

    [MenuItem("Tools/SRPG/Item Shop/2. Connect to Kirkestrand")]
    public static void ConnectToKirkestrand()
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (!scenes.Exists(s => s.path == ScenePath)) { scenes.Add(new EditorBuildSettingsScene(ScenePath, true)); EditorBuildSettings.scenes = scenes.ToArray(); }

        Scene city = SceneManager.GetSceneByName("Kirkestrand");
        if (!city.IsValid() || !city.isLoaded) { Debug.LogError("[ItemShopBuilder] Open Kirkestrand first."); return; }
        if (city.isDirty) { Debug.LogError("[ItemShopBuilder] Save Kirkestrand first (it has unsaved changes)."); return; }

        foreach (var c in Object.FindObjectsByType<CompanionScenes>(FindObjectsInactive.Include))
            if (c.gameObject.scene == city && !c.scenes.Contains(SceneName)) { c.scenes.Add(SceneName); EditorUtility.SetDirty(c); }

        foreach (GameObject r in city.GetRootGameObjects()) if (r.name == "Door_To_ItemShop") { Debug.Log("[ItemShopBuilder] Door already there."); EditorSceneManager.SaveScene(city); return; }
        GameObject shopDoor = GameObject.Find("SM_Door_to_Shop");
        if (shopDoor == null) { Debug.LogError("[ItemShopBuilder] SM_Door_to_Shop not found in Kirkestrand."); return; }

        // the door's face looks down the street along -right (its model is turned)
        Vector3 street = -shopDoor.transform.right; street.y = 0f; street.Normalize();
        Bounds b = WorldBounds(shopDoor);
        Vector3 foot = new Vector3(b.center.x, b.min.y, b.center.z);
        // the street level in front of it (the door's mesh goes below the ground)
        if (Physics.Raycast(foot + street * 1.2f + Vector3.up * 4f, Vector3.down, out RaycastHit ground, 8f)) foot.y = ground.point.y;

        var door = new GameObject("Door_To_ItemShop");
        SceneManager.MoveGameObjectToScene(door, city);
        door.transform.position = foot + street * 0.6f + Vector3.up * 1.1f;
        door.transform.rotation = Quaternion.LookRotation(street);
        var box = door.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(1.6f, 2.2f, 1.4f);
        var sd = door.AddComponent<SceneDoor>();
        var prompt = Prompt(door.transform, "Prompt", new Vector3(0f, 1.9f, 0f), new LocalizedText("ITEM SHOP", "LOJA DE ITENS"));
        prompt.transform.localScale = Vector3.one * 2.2f;
        var so = new SerializedObject(sd);
        so.FindProperty("targetScene").stringValue = SceneName;
        so.FindProperty("spawnPointName").stringValue = "SpawnPoint";
        so.FindProperty("prompt").objectReferenceValue = prompt;
        so.ApplyModifiedPropertiesWithoutUndo();

        var exit = new GameObject("ItemShopExit");
        SceneManager.MoveGameObjectToScene(exit, city);
        exit.transform.position = foot + street * 1.4f + Vector3.up * 0.05f;
        exit.transform.rotation = Quaternion.LookRotation(street);

        EditorSceneManager.MarkSceneDirty(city);
        EditorSceneManager.SaveScene(city);
        Debug.Log("[ItemShopBuilder] Kirkestrand connected to the Item Shop.");
    }
}
