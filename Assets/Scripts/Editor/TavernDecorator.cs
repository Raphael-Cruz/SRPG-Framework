using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Life for "The Last Tankard": props, wall decorations and 4 standing patrons, added to the OPEN Tavern scene under
/// their own roots ("Tavern Decor (added)", "Tavern Standing Patrons (added)"). Nothing else in the scene is touched
/// (the room and the user's own changes stay as they are). Running it again replaces only these two roots.
/// Undoable (Ctrl+Z); the scene is NOT saved - save it yourself.
/// Table tops: food and mugs go only where the table is free (whatever already stands on it is avoided).
/// </summary>
public static class TavernDecorator
{
    const string DecorRoot = "Tavern Decor (added)";
    const string PeopleRoot = "Tavern Standing Patrons (added)";
    const float H = 3.4f;

    const string D = "Assets/LeartesStudios/DemonicVillage/Art/Prefabs/";
    const string M = "Assets/LeartesStudios/MedievalLakesideTown/HDRP/Art/Prefabs/";
    const string C = "Assets/LeartesStudios/Dark_Fantasy_Church/HDRP/Art/Prefabs/";
    const string U = "Assets/LeartesStudios/UnderwaterShip/Art/Prefabs/";
    const string F = "Assets/LeartesStudios/FireWatchTower/HDRP/Art/Prefabs/";
    const string S = "Assets/Art/3D assets/Weapons/MYFG-Weapon Pack Lite/Perfabs/Shield/";

    static Transform _room;

    [MenuItem("Tools/SRPG/Tavern/4. Add Decorations + Standing Patrons (open scene)")]
    public static void Decorate()
    {
        Scene scene = SceneManager.GetSceneByName("Tavern");
        if (!scene.IsValid() || !scene.isLoaded) { Debug.LogError("[TavernDecorator] Open the Tavern scene first."); return; }
        foreach (var r in scene.GetRootGameObjects())
            if (r.name == DecorRoot || r.name == PeopleRoot) Undo.DestroyObjectImmediate(r);

        var root = new GameObject(DecorRoot);
        SceneManager.MoveGameObjectToScene(root, scene);
        root.transform.position = TavernBuilder.Origin;
        _room = root.transform;

        var floor = Group("Floor Props");
        floor.localPosition = new Vector3(0f, 0.07f, 0f);   // the plank floor's top
        Floor(floor);
        Walls(Group("Wall Decor"));
        Hanging(Group("Hanging"));
        Bar(Group("Bar Top"));
        Tables(scene, Group("Table Tops"));
        Undo.RegisterCreatedObjectUndo(root, "Tavern decorations");

        var people = new GameObject(PeopleRoot);
        SceneManager.MoveGameObjectToScene(people, scene);
        people.transform.position = TavernBuilder.Origin;
        Patrons(people.transform);
        Undo.RegisterCreatedObjectUndo(people, "Tavern standing patrons");

        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[TavernDecorator] Decorations + standing patrons added (scene not saved).");
    }

    // ---------------------------------------------------------------- floor: baskets, sacks, buckets, chests

    static void Floor(Transform g)
    {
        // by the hearth
        Put(g, M + "SM_Bucket_01", -0.9f, 0f, 4.55f, 20f);
        Put(g, M + "SM_Axe", 3.0f, 0f, 4.15f, 80f, 1f, new Vector3(0f, 0f, 18f));
        Put(g, D + "SM_basket05", 4.35f, 0f, 4.6f, 0f);
        // back-right corner: a wagon wheel against the wall, crates, sacks
        Put(g, D + "SM_WagonWheel", 5.35f, 0f, 4.88f, 0f, 1f, new Vector3(-82f, 0f, 0f));
        Put(g, M + "SM_Wooden_Crate", 6.45f, 0f, 3.65f, 90f);
        Put(g, M + "SM_Sack_02", 6.45f, 0.32f, 3.6f, 30f);
        Put(g, M + "SM_Sack_03", 5.95f, 0f, 4.2f, -20f);
        // under the windows
        Put(g, M + "SM_basket01", 6.5f, 0f, -3.25f, 15f);
        Put(g, M + "SM_Rope_1_01", 6.45f, 0f, -2.55f, 0f, 1.4f);
        // by the end of the bar
        Put(g, D + "SM_basket04", -4.5f, 0f, -1.75f, 40f);
        Put(g, M + "SM_Sack_03", -3.95f, 0f, -1.95f, 10f);
        // the wall by the door: a chest, a basket of onions
        Put(g, C + "SM_Chest", -5.6f, 0f, -4.62f, 90f);
        var box = Put(g, M + "SM_WoodBox_01", -2.2f, 0f, -4.55f, 90f);
        float bt = Top(box) - 0.12f;
        for (int i = 0; i < 6; i++) Put(g, M + "SM_Onion", -2.45f + 0.1f * i, bt, -4.5f + (i % 2) * 0.12f, i * 50f);
        // behind the bar: one more keg and a basket
        Put(g, M + "SM_Barrel_01", -6.4f, 0f, 3.6f, 0f, 0.9f);
        Put(g, M + "SM_basket02", -5.7f, 0f, -0.95f, 0f, 0.8f);
        // stools pushed aside by the wall
        Put(g, F + "SM_Stool", -6.2f, 0f, 4.5f, 40f);
    }

    // ---------------------------------------------------------------- walls: shields, a banner, a scabbard

    static void Walls(Transform g)
    {
        // back wall, left of the hearth: two shields with a sword between
        Put(g, M + "SM_Medieval", -2.7f, 1.85f, 4.93f, 90f, 1f, default, true);
        Put(g, M + "SM_Medieval", -1.0f, 1.85f, 4.93f, 90f, 1f, default, true);
        Put(g, M + "SM_Sword_Scabbard", -1.85f, 1.6f, 4.94f, 90f, 1f, new Vector3(0f, 0f, 12f));
        // back wall, right of the torch: a banner of the realm
        Put(g, C + "SM_Flag_Small_02", 6.2f, 1.45f, 4.93f, 90f);
        // right wall between the windows: a spear
        Put(g, M + "SM_Spear", 6.93f, 0.6f, -1.55f, 0f, 1f, new Vector3(0f, 0f, 8f));
    }

    // ---------------------------------------------------------------- hanging from the beams

    static void Hanging(Transform g)
    {
        // pots on hooks over the corner of the sacks and near the bar
        var p1 = Pf(D + "SM_pot06");
        if (p1 != null)
        {
            HangFromCeiling(g, D + "SM_pot06", -2.9f, 3.9f);
            HangFromCeiling(g, D + "SM_pot06", -3.4f, -0.3f, 0.85f);
        }
    }

    static void HangFromCeiling(Transform g, string prefab, float x, float z, float scale = 1f)
    {
        var go = Put(g, prefab, x, 0f, z, 0f, scale);
        if (go == null) return;
        float top = Top(go);
        go.transform.position += Vector3.up * (H - top);
    }

    // ---------------------------------------------------------------- the bar top: mugs in a row, bread, fish

    static void Bar(Transform g)
    {
        float top = 1.3f;
        for (int i = 0; i < 5; i++) Put(g, M + "SM_Cup", -4.35f + (i % 2) * 0.08f, top, -0.55f + 0.13f * i, i * 37f);
        Put(g, M + "SM_BasketCloth01", -4.45f, top, 0.75f, 30f);
        Put(g, M + "SM_Bread", -4.5f, top, 2.15f, 60f, 0.8f);
        Put(g, M + "SM_Fish", -4.45f, top, 2.5f, 20f, 0.8f);
        Put(g, M + "SM_Cup", -4.3f, top, 1.7f);
        Put(g, M + "SM_Cup", -4.25f, top, 3.25f, 90f);
    }

    // ---------------------------------------------------------------- the tables: food and mugs where there is room

    static readonly string[] TableFood = { "SM_Cup", "SM_Cup", "SM_Cup", "SM_Bread", "SM_Fish", "SM_Grapefruit", "SM_Onion", "SM_Knife", "SM_Cup" };

    static void Tables(Scene scene, Transform g)
    {
        string[] paths = { "Tables/Table A (by the hearth)/Tavern Table", "Tables/Table B (long)/Long Table", "Tables/Table C (by the door)/Tavern Table", "Tables/Table D (window)/Tavern Table" };
        Transform gen = null;
        foreach (var r in scene.GetRootGameObjects()) if (r.name == "Tavern (generated)") gen = r.transform;
        if (gen == null) return;
        int seed = 17;
        foreach (string p in paths)
        {
            var t = gen.Find(p);
            if (t == null) continue;
            Bounds tb = WorldBounds(t.gameObject);
            // what already stands on it
            var taken = new List<Vector3>();
            foreach (var rend in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (rend.gameObject.scene != scene || rend is ParticleSystemRenderer || rend.transform.IsChildOf(t)) continue;
                Bounds b = rend.bounds;
                if (b.min.y < tb.max.y - 0.04f || b.min.y > tb.max.y + 0.25f) continue;
                if (b.center.x < tb.min.x || b.center.x > tb.max.x || b.center.z < tb.min.z || b.center.z > tb.max.z) continue;
                taken.Add(b.center);
            }
            int want = Mathf.RoundToInt(tb.size.x * tb.size.z * 5f) + 2;
            int placed = 0;
            for (int tries = 0; tries < 60 && placed < want; tries++)
            {
                seed = (seed * 1103515245 + 12345) & 0x7fffffff;
                float u = (seed % 1000) / 1000f;
                seed = (seed * 1103515245 + 12345) & 0x7fffffff;
                float v = (seed % 1000) / 1000f;
                var w = new Vector3(Mathf.Lerp(tb.min.x + 0.12f, tb.max.x - 0.12f, u), tb.max.y, Mathf.Lerp(tb.min.z + 0.12f, tb.max.z - 0.12f, v));
                bool free = true;
                foreach (var o in taken) if (new Vector2(o.x - w.x, o.z - w.z).magnitude < 0.17f) { free = false; break; }
                if (!free) continue;
                string item = TableFood[(seed >> 4) % TableFood.Length];
                Vector3 l = _room.InverseTransformPoint(w);
                Put(g, M + item, l.x, l.y, l.z, seed % 360, item == "SM_Fish" ? 0.8f : 1f);
                taken.Add(w);
                placed++;
            }
        }
    }

    // ---------------------------------------------------------------- 4 patrons standing

    static void Patrons(Transform people)
    {
        // the barkeeper (Torvald) behind the bar: Outlander_Slate (Old_Guy is the mayor's face, nobody else uses it)
        var bk = Stand(people, "Outlander_Slate", new Vector3(-5.55f, 0.07f, 1.3f), 90f);
        if (bk != null)
        {
            bk.name = "Barkeeper (NPC_Outlander_Slate)";
            var col = bk.GetComponent<CapsuleCollider>();   // behind the counter: only the talk range, reaching over it
            float sc = Mathf.Max(0.0001f, bk.transform.lossyScale.y);
            col.isTrigger = true; col.radius = 1.1f / sc; col.height = 2f / sc; col.center = new Vector3(0f, 1f / sc, 1.9f / sc);
            var trig = bk.AddComponent<NPCDialogueTrigger>();
            var so = new SerializedObject(trig);
            so.FindProperty("dialogueData").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ScriptableObject>(BarkeeperDialogue);
            so.FindProperty("npcAnimator").objectReferenceValue = bk.GetComponent<Animator>();
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        // a worker drinking at the bar
        Stand(people, "Worker_Indigo", new Vector3(-3.55f, 0.07f, 0.5f), -90f);
        // two talking between the long table and the window table
        Stand(people, "Woman_Moss", new Vector3(2.06f, 0.07f, 1.95f), 70f);
        Stand(people, "Worker_Olive", new Vector3(2.9f, 0.07f, 2.19f), 250f);
        // one with the man at the table by the door
        Stand(people, "Jacket_Wine", new Vector3(-2.55f, 0.07f, -1.75f), 115f);
    }

    const string BarkeeperDialogue = "Assets/Data/Dialogues/Interactable NPC/Barkeeper - The Last Tankard.asset";

    static GameObject Stand(Transform parent, string variant, Vector3 at, float yaw)
    {
        var pf = NPCVariantBuilder.LoadVariant(variant);
        if (pf == null) { Debug.LogWarning("[TavernDecorator] NPC variant missing: " + variant + " (run Tools/SRPG/NPC Variants/Build Variants)"); return null; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
        go.transform.localPosition = at;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        var cc = go.AddComponent<CapsuleCollider>();
        float s = Mathf.Max(0.0001f, go.transform.lossyScale.y);
        cc.radius = 0.3f / s; cc.height = 1.8f / s; cc.center = new Vector3(0f, 0.9f / s, 0f);
        return go;
    }

    // ---------------------------------------------------------------- helpers

    static Transform Group(string name)
    {
        var t = new GameObject(name).transform; t.SetParent(_room, false); return t;
    }

    static GameObject Pf(string prefab) => AssetDatabase.LoadAssetAtPath<GameObject>(prefab + ".prefab");

    /// <summary>A prefab piece centred on (x, z) with its bottom at `bottom` (room-local). onWall: z is the wall face
    /// and the piece is pushed out so its back touches it.</summary>
    static GameObject Put(Transform parent, string prefab, float x, float bottom, float z, float yaw = 0f, float scale = 1f, Vector3 tilt = default, bool onWall = false)
    {
        var pf = Pf(prefab);
        if (pf == null) { Debug.LogWarning("[TavernDecorator] missing " + prefab); return null; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
        go.transform.localRotation = Quaternion.Euler(tilt.x, yaw, tilt.z);
        go.transform.localScale = Vector3.one * scale;
        go.transform.localPosition = Vector3.zero;
        foreach (var l in go.GetComponentsInChildren<Light>(true)) l.enabled = false;
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;   // decoration: never in the way
        Bounds b = WorldBounds(go);
        Vector3 want = parent.TransformPoint(new Vector3(x, bottom, z));
        float dz = onWall ? want.z - b.max.z : want.z - b.center.z;
        go.transform.position += new Vector3(want.x - b.center.x, want.y - b.min.y, dz);
        return go;
    }

    static float Top(GameObject go) => go == null ? 0f : _room.InverseTransformPoint(WorldBounds(go).max).y;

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
}
