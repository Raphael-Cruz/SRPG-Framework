// Jernborough - the scene side of "The Missing Shipment": who stands where, what can be examined, the doors. Everything
// it makes goes under its own root, "Mission (quest)"; the rest of each scene is left alone. Running a step again
// replaces that root, with any change made inside it (it asks first).
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class JernboroughBuilder
{
    const string MRootName = "Mission (quest)";
    const string V2Shop = "Jernborough_RailWorkstation";
    static readonly Vector3 V2OShop = new Vector3(7000f, 0f, 6400f);

    [MenuItem("Tools/SRPG/Jernborough v2/Mission/2. People and Objects in the Open Scenes")]
    public static void MissionScenesMenu()
    {
        if (!EditorUtility.DisplayDialog("Jernborough mission", "This replaces the \"" + MRootName + "\" object of the open Jernborough scenes, with any change you made inside it.", "Replace", "Cancel")) return;
        foreach (string s in new[] { V2Ware, V2Office, V2Shop, V2Lane, V2Station })
            if (SceneManager.GetSceneByName(s).isLoaded) Debug.Log("[Jernborough] " + MissionScene(s));
    }

    public static string MissionScene(string name)
    {
        Scene sc = SceneManager.GetSceneByName(name);
        if (!sc.isLoaded) return name + ": open the scene first";
        EnsureQuestAssets(); _speakers.Clear();
        foreach (GameObject r in sc.GetRootGameObjects()) if (r.name == MRootName) Object.DestroyImmediate(r);
        MMeshes(name);
        _v2Rnd = new System.Random(1222);
        var go = new GameObject(MRootName);
        SceneManager.MoveGameObjectToScene(go, sc);
        switch (name)
        {
            case V2Ware: go.transform.position = V2OWare; MWareScene(go.transform); break;
            case V2Office: go.transform.position = V2OOffice; MGuardScene(go.transform); break;
            case V2Shop: go.transform.position = V2OShop; MShopScene(go.transform); break;
            case V2Lane: MStreetScene(go.transform); break;
            case V2Station: MYardScene(go.transform); break;
        }
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
            if (t.GetComponent<MeshRenderer>() != null && t.GetComponentInParent<Animator>() == null) t.gameObject.isStatic = true;
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(sc);
        return name + ": mission in place";
    }

    /// <summary>This builder's own mesh folder (never the scene's).</summary>
    static void MMeshes(string scene)
    {
        string dir = V2Dir + "/Meshes/Mission_" + scene;
        if (AssetDatabase.IsValidFolder(dir)) AssetDatabase.DeleteAsset(dir);
        Directory.CreateDirectory(dir); AssetDatabase.Refresh();
        _v2MeshDir = dir;
        V2Materials();
    }

    // =====================================================================================================  helpers

    /// <summary>A person of the mission. prefab = path under Assets/Prefabs/NPC; controller = another idle (by name).</summary>
    static GameObject MNpc(Transform g, string prefab, string name, Vector3 pos, float yaw, string controller = null)
    {
        string path = "Assets/Prefabs/NPC/" + prefab + ".prefab";
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (src == null) { Debug.LogError("[Jernborough] no prefab " + path); return null; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(src, g);
        go.transform.localPosition = pos; go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        go.name = name;
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
        if (go.GetComponent<Collider>() == null)
        {
            var cc = go.AddComponent<CapsuleCollider>(); float s = Mathf.Max(0.0001f, go.transform.lossyScale.y);
            cc.height = 1.8f / s; cc.radius = 0.3f / s; cc.center = new Vector3(0f, 0.9f / s, 0f);
        }
        if (controller != null)
        {
            var an = go.GetComponentInChildren<Animator>();
            string guid = AssetDatabase.FindAssets(controller + " t:AnimatorController").FirstOrDefault(x => Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(x)) == controller);
            if (an != null && guid != null) an.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AssetDatabase.GUIDToAssetPath(guid));
            else Debug.LogError("[Jernborough] no controller " + controller);
        }
        return go;
    }

    /// <summary>A talk of the investigation (stage 3): with an interview after it, or a journal entry when it ends.</summary>
    static QuestDialogue.Entry MSay(string dialogue, string interview = null, string clue = null)
    {
        var e = QE(3, 3, dialogue);
        if (interview != null) e.interview = AssetDatabase.LoadAssetAtPath<InterviewData>(InterviewDir + "/Interview - " + interview + ".asset");
        if (clue != null) e.clue = V2ClueAsset(clue);
        return e;
    }

    static void MObject(Transform g, string clueId, Vector3 local, float radius = 1.6f)
    {
        var cs = V2Clue(g, clueId, local, radius);
        cs.name = "Object - " + cs.clue.title.en;
    }

    static void MKill(Scene sc, params string[] paths)
    {
        foreach (string p in paths)
        {
            int cut = p.IndexOf('/');
            string rootName = p.Substring(0, cut), rest = p.Substring(cut + 1);
            foreach (GameObject r in sc.GetRootGameObjects())
            {
                if (r.name != rootName) continue;
                Transform t = r.transform.Find(rest);
                if (t != null) Object.DestroyImmediate(t.gameObject);
            }
        }
    }

    static Transform MFind(Scene sc, string rootName, string path)
    {
        foreach (GameObject r in sc.GetRootGameObjects())
            if (r.name == rootName) { Transform t = path == "" ? r.transform : r.transform.Find(path); if (t != null) return t; }
        return null;
    }

    static void MTitle(Scene sc, string en, string pt)
    {
        var d = MFind(sc, V2LogicRoot, "").GetComponent<ExplorationDistrict>();
        d.locationTitle = Tx(en, pt); EditorUtility.SetDirty(d);
    }

    static void MDoorTo(Transform door, string scene, string spawn, string en, string pt)
    {
        var so = new SerializedObject(door.GetComponent<SceneDoor>());
        so.FindProperty("targetScene").stringValue = scene;
        so.FindProperty("spawnPointName").stringValue = spawn;
        so.ApplyModifiedPropertiesWithoutUndo();
        var ip = door.GetComponentInChildren<InteractPrompt>(true);
        if (ip != null) { ip.label = Tx(en, pt); EditorUtility.SetDirty(ip); PrefabUtility.RecordPrefabInstancePropertyModifications(ip); }
    }

    static void MBook(Transform g, Vector3 at, float yaw)
    {
        Prop(g, "SM_Book_Open_01", null, at, yaw, 1.2f, false);
    }

    // =====================================================================================================  A. the warehouse

    static void MWareScene(Transform m)
    {
        Scene sc = m.gameObject.scene;
        MKill(sc, V2GenRoot + "/Investigation", V2GenRoot + "/Chalk Mark - Broken Chain", V2GenRoot + "/People/Storekeeper",
              V2GenRoot + "/Paint Corner/Repainted Crate", V2GenRoot + "/Paint Corner/Paint Pots");
        MTitle(sc, "WAREHOUSE", "ARMAZÉM");
        Transform pp = Group(m, "People");
        Talk(MNpc(pp, "Variants/NPC_Outlander_Slate", "Warehouse Supervisor", new Vector3(-12.2f, 0f, -6f), 70f), 2.2f, MSay("Warehouse Supervisor - Greeting", "Warehouse Supervisor"), QE(4, 999, "Warehouse Supervisor - Afterwards"));
        Talk(MNpc(pp, "Jernborough/JB_Worker1", "Eirik", new Vector3(-1.4f, 0f, 1.6f), 190f), 2.1f, MSay("Eirik - Greeting", "Eirik"), QE(4, 999, "Eirik - Afterwards"));

        Transform ob = Group(m, "Objects");
        MObject(ob, "empty_shelves", new Vector3(-7.8f, 1.2f, 3.5f), 2.2f);
        // machine parts and fittings beside the sealed rifle crates, all left alone
        var fc = new VP(ob, "Crate of Fittings", new Vector3(7.7f, 0.25f, 2.6f));
        fc[_vWood].Box(new Vector3(7.7f, 0.05f, 2.6f), new Vector3(1f, 0.1f, 0.7f));
        foreach (float z in new[] { 2.27f, 2.93f }) fc[_vWood].Box(new Vector3(7.7f, 0.28f, z), new Vector3(1f, 0.46f, 0.05f));
        foreach (float x in new[] { 7.22f, 8.18f }) fc[_vWood].Box(new Vector3(x, 0.28f, 2.6f), new Vector3(0.05f, 0.46f, 0.7f));
        for (int i = 0; i < 9; i++) fc[_vIron].OBox(new Vector3(7.4f + (i % 3) * 0.3f, 0.36f + VR(0f, 0.08f), 2.42f + (i / 3) * 0.18f), new Vector3(0.24f, 0.05f, 0.07f), Quaternion.Euler(VR(-15f, 15f), VR(0f, 90f), 0f));
        fc.Done(1);
        Prop(ob, "SM_GearLock_04", null, new Vector3(11f, 0f, 2.5f), 78f, 1f, false);
        Prop(ob, "SM_Conveyer_Belt_Gear_05", null, new Vector3(9.1f, 1.18f, 2.6f), 90f, 1f, false);
        MObject(ob, "untouched_crates", new Vector3(9.2f, 1.1f, 2.2f), 2f);
        // the loading entrance (east): the hasp still hangs on the door, the padlock lies on the floor in two pieces
        var pl = new VP(ob, "Cut Padlock", new Vector3(15.6f, 0f, 0.9f));
        pl[_vBrass].OBox(new Vector3(15.6f, 0.05f, 0.9f), new Vector3(0.16f, 0.07f, 0.13f), Quaternion.Euler(0f, 24f, 0f));
        pl[_vRail].OBox(new Vector3(15.52f, 0.04f, 1.04f), new Vector3(0.03f, 0.03f, 0.14f), Quaternion.Euler(0f, 24f, 0f));
        pl[_vRail].OBox(new Vector3(15.74f, 0.03f, 1.16f), new Vector3(0.1f, 0.03f, 0.03f), Quaternion.Euler(0f, -36f, 0f));
        pl.Done(0);
        var hs = new VP(ob, "Hasp and Chain", new Vector3(16.5f, 1.2f, 0f));
        hs[_vIron].Box(new Vector3(16.5f, 1.25f, 0f), new Vector3(0.05f, 0.14f, 0.5f));
        for (int i = 0; i < 6; i++) hs[_vIron].OBox(new Vector3(16.46f, 1.16f - i * 0.1f, 0.2f), new Vector3(0.03f, 0.11f, 0.06f), Quaternion.Euler(0f, i * 90f, 0f));
        hs.Done(0);
        MObject(ob, "cut_padlock", new Vector3(15.6f, 0.35f, 0.9f), 1.8f);

        Transform lt = Group(m, "Lamps");
        V2HangLamp(lt, new Vector3(15f, 3.2f, 0.8f), 8f, 9f, false, 4.4f);
        foreach (float x in new[] { -10.5f, -3.5f, 3.5f, 10.5f }) V2Light(lt, "Fill", new Vector3(x, 4.2f, x < 0f ? 1.5f : -0.5f), Warm, 14f, 15f);
        foreach (Renderer rr in MFind(sc, V2GenRoot, "Lamps").GetComponentsInChildren<Renderer>()) rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        V2Light(lt, "Shelves Light", new Vector3(-7.8f, 2.7f, 2.2f), Warm, 6f, 5f);
        V2Light(lt, "Crates Light", new Vector3(9f, 2.4f, 1.2f), Warm, 5f, 4f);
    }

    // =====================================================================================================  B. the guard station

    static void MGuardScene(Transform m)
    {
        const float D = 10f, H = 4.4f;
        Scene sc = m.gameObject.scene;
        MKill(sc, V2GenRoot + "/Investigation", V2GenRoot + "/Telegraph Clerk", V2GenRoot + "/Furniture/Telegraph", V2GenRoot + "/Furniture/Parcels",
            V2GenRoot + "/Furniture/Line Map", V2GenRoot + "/Furniture/Line Map Paper", V2GenRoot + "/Furniture/Line Map Lines");
        foreach (Transform t in MFind(sc, V2GenRoot, "").GetComponentsInChildren<Transform>(true))
            if (t != null && t.name == "SM_FileCabinet01_Shelf01_LOD0") Object.DestroyImmediate(t.gameObject);   // loose drawers, not cabinets
        MTitle(sc, "GUARD STATION", "POSTO DA GUARDA");
        MDoorTo(MFind(sc, V2GenRoot, "Door - Station Yard"), V2Station, "From Guard Station", "STATION YARD", "PÁTIO DA ESTAÇÃO");

        Transform pp = Group(m, "People");
        Talk(MNpc(pp, "Jernborough/JB_Soldier", "Voss", new Vector3(-3.4f, 0f, 1.4f), 180f), 2.4f, MSay("Voss - Greeting", "Voss"), QE(4, 999, "Voss - Afterwards"));
        Talk(MNpc(pp, "Jernborough/JB_Guard", "Cedric", new Vector3(5.6f, 0f, 1.5f), 230f), 2.1f, MSay("Cedric - Greeting", "Cedric"), QE(4, 999, "Cedric - Afterwards"));
        Talk(MNpc(pp, "Jernborough/JB_IronGuard", "Station Watchman", new Vector3(1.6f, 0f, -3.6f), 330f), 2f, MSay("Station Watchman - Testimony", null, "guard_worker"), QE(4, 999, "Station Watchman - Afterwards"));

        Transform f = Group(m, "Guard Room");
        // the weapon rack on the east wall
        var rk = new VP(f, "Weapon Rack", new Vector3(7.45f, 0f, -0.6f));
        foreach (float y in new[] { 0.35f, 1.25f }) rk[_vDarkWood].Box(new Vector3(7.5f, y, -0.6f), new Vector3(0.16f, 0.1f, 2.6f));
        foreach (float z in new[] { -1.85f, 0.65f }) rk[_vDarkWood].Box(new Vector3(7.5f, 0.75f, z), new Vector3(0.14f, 1.5f, 0.12f));
        rk.Done(1);
        for (int i = 0; i < 6; i++)
        {
            var w = Prop(f, i % 3 == 2 ? "SM_Halberd" : "SM_Spear", "MedievalLakesideTown", new Vector3(7.36f, 0.02f, -1.6f + i * 0.4f), 90f, 1f, false);
            if (w != null) w.transform.localRotation = Quaternion.Euler(0f, 0f, -6f) * w.transform.localRotation;
        }
        // the men's beds along the south wall, stools at the mess table (the old telegraph desk)
        Prop(f, "SM_bed", "FireWatchTower", new Vector3(4.6f, 0f, -4.1f), 0f, 1f, true);
        Prop(f, "SM_Stool", "FireWatchTower", new Vector3(6.4f, 0f, 3.4f), 20f, 1f, true);
        Prop(f, "SM_Stool", "FireWatchTower", new Vector3(4f, 0f, 3.7f), 70f, 1f, true);
        Prop(f, "SM_Barrel_01", "MedievalLakesideTown", new Vector3(-7.1f, 0f, -4.1f), 0f, 0.8f, true);

        Transform ob = Group(m, "Objects");
        MObject(ob, "duty_roster", new Vector3(2.4f, 1.8f, D * 0.5f - 0.7f), 1.7f);
        MObject(ob, "incident_log", new Vector3(-0.5f, 1.05f, 2.5f), 1.4f);
        // the alarm bell on the wall by the door, its rope within reach
        Vector3 b = new Vector3(-6f, 2.5f, -D * 0.5f + 0.62f);
        var bl = new VP(ob, "Alarm Bell", b);
        bl[_vIron].Box(b + new Vector3(0f, 0.34f, -0.12f), new Vector3(0.09f, 0.09f, 0.5f));
        bl[_vIron].Box(b + new Vector3(0f, 0.2f, -0.33f), new Vector3(0.22f, 0.5f, 0.04f));
        for (int i = 0; i < 26; i++)      // the bell's profile: a flared lip, a waist, a rounded crown
        {
            float t = i / 25f, rr = t < 0.8f ? Mathf.Lerp(0.16f, 0.27f, Mathf.Pow(1f - t / 0.8f, 2.4f)) : 0.16f * Mathf.Sqrt(Mathf.Max(0.05f, 1f - Mathf.Pow((t - 0.8f) / 0.2f, 2f)));
            bl[_vBrass].Cylinder(b + Vector3.up * (-0.2f + t * 0.4f), rr, 0.0165f, 24);
        }
        bl[_vIron].Cylinder(b + Vector3.up * -0.27f, 0.05f, 0.1f, 10);
        bl[_vRope].Box(b + new Vector3(0f, -0.75f, 0f), new Vector3(0.025f, 1f, 0.025f));
        bl[_vRope].Box(b + new Vector3(0f, -1.27f, 0f), new Vector3(0.06f, 0.12f, 0.06f));
        bl.Done(0);
        MObject(ob, "alarm_bell", new Vector3(-6f, 1.7f, -D * 0.5f + 0.9f), 1.6f);

        Transform lt = Group(m, "Lamps");
        V2HangLamp(lt, new Vector3(0f, H - 1.2f, -3f), 8f, 8f, false, 1f);
        foreach (var (x, z) in new[] { (-5f, 1f), (0f, 0.6f), (5f, 0.4f), (-5f, -3.2f), (4.6f, -3f) }) V2Light(lt, "Fill", new Vector3(x, 2.7f, z), Warm, 7.5f, 5.5f);
        V2Light(lt, "Roster Light", new Vector3(2.4f, 2.7f, 3.6f), Warm, 4f, 3.5f);
        V2Light(lt, "Bell Light", new Vector3(-5.6f, 2.6f, -3.6f), Warm, 3.5f, 3f);
    }

    // =====================================================================================================  C. the rail workshop

    /// <summary>Makes the new scene once (hall, floor, lights, logic, door). Afterwards it is edited by hand.</summary>
    public static string MissionNewWorkshop()
    {
        string path = "Assets/Scenes/" + V2Shop + ".unity";
        bool isNew = !File.Exists(path);
        Scene scene = V2Open(V2Shop);
        if (!isNew && scene.rootCount > 0) return V2Shop + " exists already: not rebuilt";
        V2Init(V2Shop);          // a brand-new scene name: nothing of anyone's to lose
        EnsureQuestAssets();
        Transform gen = Root(scene, V2GenRoot), logic = Root(scene, V2LogicRoot);
        gen.position = logic.position = V2OShop;
        const float L = 28f, D = 15f, H = 7f;
        Transform b = Group(gen, "Building");
        Hall(b, "Rail Workshop", V2OShop, L, D, H, 1, 0f, new HallOpt
        {
            rise = 2.8f, monitor = true, litWindows = 0f, archedWindows = true, plinthDown = 0.3f,
            doors = new List<(int, float, float, float, int, float)> { (0, 0f, 4.2f, 4.4f, 1, 0f) },
        });
        V2Trusses(b, Vector3.zero, L, D, H, 2.8f, 4.6f);
        V2Floor(b, "Floor", Vector3.zero, new Vector2(L - 0.6f, D - 0.6f), _vStone);

        Transform tr = Group(gen, "Service Track");
        for (float x = -10.8f; x <= 10.81f; x += 0.75f) VBox(tr, "Sleeper", new Vector3(x, 0.03f, 2.4f), new Vector3(0.26f, 0.06f, 2.5f), _vSleeper);
        foreach (float x in new[] { -5.6f, 5.6f }) Prop(tr, "SM_RR_Rails_1435_39ft", "CoastalBridge", new Vector3(x, 0.05f, 2.4f), 0f, 0.95f, false);
        Prop(tr, "SM_FreightTrain_Truck", "CoastalBridge", new Vector3(-5.6f, 0.2f, 2.4f), 90f, 0.8f, true);   // a bogie in for repair
        foreach (float x in new[] { -11.6f, 11.6f }) { var bs = new VP(tr, "Buffer Stop", new Vector3(x, 0f, 2.4f)); bs[_vDarkWood].Box(new Vector3(x, 0.55f, 2.4f), new Vector3(0.35f, 0.4f, 2.4f)); foreach (float z in new[] { 1.6f, 3.2f }) bs[_vIron].Box(new Vector3(x, 0.4f, z), new Vector3(0.3f, 0.8f, 0.2f)); bs.Done(1); }

        Transform mc = Group(gen, "Machinery");
        // the line shaft under the roof and its belts: one steam engine used to drive every tool in the hall
        var sh = new VP(mc, "Line Shaft", new Vector3(0f, 5.4f, -5.4f));
        sh[_vRail].Box(new Vector3(0f, 5.4f, -5.4f), new Vector3(24f, 0.09f, 0.09f));
        for (float x = -11f; x <= 11.1f; x += 4.4f) { sh[_vIron].Box(new Vector3(x, 6.1f, -5.4f), new Vector3(0.1f, 1.5f, 0.1f)); sh[_vIron].Box(new Vector3(x, 5.4f, -5.4f), new Vector3(0.2f, 0.24f, 0.24f)); }
        sh.Done(0);
        foreach (float x in new[] { -5.4f, 8.6f })
        {
            Prop(mc, "SM_Machinery_03_Gear_01", null, new Vector3(x, 5.05f, -5.4f), 90f, 0.36f, false);
            var be = new VP(mc, "Belt", new Vector3(x, 3f, -5.4f));
            foreach (float z in new[] { -0.32f, 0.32f }) be[_vLeather].Box(new Vector3(x, 3.4f, -5.4f + z), new Vector3(0.14f, 4f, 0.02f));
            be.Done(0);
        }
        Prop(mc, "SM_Machinery_03", null, new Vector3(-5.4f, 0f, -5.5f), 0f, 0.42f, true);
        Prop(mc, "SM_Machinery_06", null, new Vector3(12.2f, 0f, 5.6f), 0f, 0.72f, true);
        V2Stove(mc, "Forge Stove", new Vector3(-12.6f, 0f, 5.6f), H + 2f, true);
        foreach (var (x, y, s, r) in new[] { (-2.2f, 0f, 0.55f, 84f), (-0.6f, 0f, 0.42f, 98f) }) { var gw = Prop(mc, "SM_BigClock_Gear_01", null, new Vector3(x, y, 6.75f), r, s, false); if (gw != null) gw.transform.localRotation = Quaternion.Euler(-9f, 0f, 0f) * gw.transform.localRotation; }
        Transform st = Group(gen, "Stores and Tools");
        foreach (float x in new[] { 6.2f, 7.4f, 8.6f }) Prop(st, "SM_LRack", "FireWatchTower", new Vector3(x, 0f, 6.7f), 0f, 1f, true);
        for (int i = 0; i < 14; i++) Prop(st, i % 3 == 0 ? "SM_GearLock_01" : i % 3 == 1 ? "SM_Conveyer_Belt_Gear_05" : "SM_GearLock_04", null, new Vector3(5.9f + (i % 7) * 0.48f, i < 7 ? 0.58f : 1.04f, 6.55f), 90f, i % 3 == 1 ? 1f : 0.55f, false);
        Prop(st, "SM_ToolCart", null, new Vector3(-1.4f, 0f, -0.3f), 30f, 1f, true);
        Prop(st, "SM_ToolCart", null, new Vector3(6.6f, 0f, -0.4f), 100f, 1f, true);
        V2Clutter(st, "Barrels and Crates", new Vector3(-12.4f, 0f, -1.4f), 90f, 5, 1.8f);
        V2Clutter(st, "Crates by the Door", new Vector3(3.8f, 0f, -6.4f), 0f, 4, 1.4f);

        Transform lt = Group(gen, "Lamps");
        foreach (float x in new[] { -8.5f, 0f, 8.5f }) V2HangLamp(lt, new Vector3(x, 4.2f, -0.6f), 16f, 30f, x == 0f, H - 4.3f);
        foreach (float x in new[] { -10.5f, -4f, 3f, 10f }) V2Light(lt, "Fill", new Vector3(x, 3.8f, 4f), Warm, 13f, 17f);
        foreach (float x in new[] { -10.5f, -3.5f, 5f, 11f }) V2Light(lt, "Fill", new Vector3(x, 3.8f, -3.4f), Warm, 12f, 13f);
        foreach (float x in new[] { -9f, 9f }) V2Light(lt, "Moonlight", new Vector3(x, 4.5f, -D * 0.5f + 1.4f), Cold, 7f, 1.6f);

        V2District(logic, "RAIL WORKSHOP", "OFICINA FERROVIÁRIA", "Jernborough", "Jernborough", true, false);
        V2Spawn(logic, "From Yard", new Vector3(0f, 0.05f, -5.4f), 0f);
        V2Door(gen, "Door - Station Yard", new Vector3(0f, 1.6f, -D * 0.5f + 0.4f), new Vector3(4.2f, 3.2f, 1.6f), 0f, V2Station, "From Workshop", "STATION YARD", "PÁTIO DA ESTAÇÃO");
        V2Lighting(scene, logic, true);
        var dist = logic.GetComponent<ExplorationDistrict>();
        foreach (Transform c in logic) if (c.name == "Sun" || c.name == "Global Volume") dist.onlyWhenHere.Add(c.gameObject);
        foreach (Transform t in gen.GetComponentsInChildren<Transform>(true)) if (t.GetComponent<ParticleSystem>() == null) t.gameObject.isStatic = true;
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        return V2Shop + ": built";
    }

    static void MShopScene(Transform m)
    {
        Transform pp = Group(m, "People");
        Talk(MNpc(pp, "Jernborough/JB_DockWorker", "Foreman", new Vector3(-7.6f, 0f, -2.4f), 120f), 2.2f, MSay("Foreman - Greeting", "Foreman"), QE(4, 999, "Foreman - Afterwards"));
        Talk(MNpc(pp, "Variants/NPC_Worker_Indigo", "Mayinar", new Vector3(-3.2f, 0f, 5.1f), 215f, "Regular_Guy_Relaxed"), 2f, MSay("Mayinar - Testimony", null, "mayinar_statement"), QE(4, 999, "Mayinar - Afterwards"));
        Talk(MNpc(pp, "Variants/NPC_Jacket_Navy", "Apprentice", new Vector3(9.4f, 0f, 4.6f), 200f, "Controller_Regular_Guy2"), 2f, MSay("Apprentice - Testimony", null, "apprentice_account"), QE(4, 999, "Apprentice - Afterwards"));
        Talk(MNpc(pp, "Jernborough/JB_WorkerOld", "Senior Mechanic", new Vector3(3.6f, 0f, -3f), 330f), 2f, MSay("Senior Mechanic - Testimony", null, "mechanic_opinion"), QE(4, 999, "Senior Mechanic - Afterwards"));

        Transform ob = Group(m, "Objects");
        // the loading crane: post, jib over the track, chain and hook; its winch case is open and the locking pawl is out
        Vector3 c = new Vector3(3f, 0f, 4.6f);
        var cr = new VP(ob, "Loading Crane", c);
        cr[_vStone].Box(c + Vector3.up * 0.15f, new Vector3(1.3f, 0.3f, 1.3f));
        cr[_vIron].Cylinder(c + Vector3.up * 0.3f, 0.3f, 0.35f, 14);
        cr[_vIron].Cylinder(c + Vector3.up * 0.3f, 0.17f, 4.7f, 14);
        cr[_vIron].Box(c + new Vector3(0f, 4.75f, -1.7f), new Vector3(0.2f, 0.3f, 4.2f));
        cr[_vIron].OBox(c + new Vector3(0f, 3.75f, -1f), new Vector3(0.12f, 0.14f, 2.7f), Quaternion.Euler(44f, 0f, 0f));
        cr[_vRail].Box(c + new Vector3(0f, 4.45f, -3.2f), new Vector3(0.3f, 0.3f, 0.42f));
        cr[_vRail].Box(c + new Vector3(0f, 3.3f, -3.2f), new Vector3(0.035f, 2.1f, 0.035f));
        cr[_vIron].Box(c + new Vector3(0f, 2.15f, -3.2f), new Vector3(0.18f, 0.3f, 0.14f));
        cr[_vIron].OBox(c + new Vector3(0f, 1.93f, -3.14f), new Vector3(0.06f, 0.2f, 0.06f), Quaternion.Euler(25f, 0f, 0f));
        cr[_vIron].OBox(c + new Vector3(0f, 1.82f, -3.24f), new Vector3(0.06f, 0.06f, 0.2f), Quaternion.Euler(-15f, 0f, 0f));
        cr.Done(0);
        VCol(ob, "Crane Collider", c + Vector3.up * 1.5f, new Vector3(0.9f, 3f, 0.9f));
        var wn = new VP(ob, "Winch Case (open)", c + new Vector3(-0.55f, 1.2f, 0f));
        Vector3 w0 = c + new Vector3(-0.5f, 1.2f, 0f);
        wn[_vIron].Box(w0 + new Vector3(0.18f, 0f, 0f), new Vector3(0.04f, 0.8f, 0.8f));
        foreach (float z in new[] { -0.4f, 0.4f }) wn[_vIron].Box(w0 + new Vector3(0.05f, 0f, z), new Vector3(0.3f, 0.8f, 0.03f));
        foreach (float y in new[] { -0.4f, 0.4f }) wn[_vIron].Box(w0 + new Vector3(0.05f, y, 0f), new Vector3(0.3f, 0.03f, 0.8f));
        wn[_vIron].OBox(w0 + new Vector3(-0.2f, 0f, 0.78f), new Vector3(0.03f, 0.8f, 0.8f), Quaternion.Euler(0f, 28f, 0f));   // its lid, swung open
        wn[_vBrass].OBox(w0 + new Vector3(-0.02f, 0.25f, -0.2f), new Vector3(0.04f, 0.3f, 0.07f), Quaternion.Euler(35f, 0f, 0f));    // the pawl, hanging loose
        wn.Done(0);
        Prop(ob, "SM_Conveyer_Belt_Gear_05", null, w0 + new Vector3(0.05f, -0.32f, -0.05f), 0f, 1.25f, false);
        Prop(ob, "SM_GearLock_04", null, w0 + new Vector3(0.08f, 0.02f, 0.16f), 0f, 0.42f, false);
        MObject(ob, "disabled_crane", c + new Vector3(-0.9f, 1.3f, -0.2f), 1.8f);

        // the bench: every part taken off the crane, laid out in a row
        Prop(ob, "SM_WW2_Table02_c1_LOD0", null, new Vector3(10.6f, 0f, -4f), 0f, 1.05f, true);
        string[] parts = { "SM_GearLock_01", "SM_Conveyer_Belt_Gear_05", "SM_Wrench_01", "SM_Conveyer_Belt_Gear_01", "SM_Hammer_02", "SM_Wrench_03" };
        float ty = MTop(ob, new Vector3(10.6f, 0f, -4f));
        for (int i = 0; i < parts.Length; i++) Prop(ob, parts[i], parts[i].StartsWith("SM_W") || parts[i].StartsWith("SM_H") ? "Leartes" : null, new Vector3(9.9f + i * 0.27f, ty, -4f + (i % 2) * 0.12f), i * 23f, parts[i].Contains("GearLock") ? 0.38f : 0.9f, false);
        MObject(ob, "displaced_components", new Vector3(10.6f, 1.1f, -3.8f), 1.9f);

        // the foreman's desk with the maintenance book
        Prop(ob, "SM_WW2_Table02_c1_LOD0", null, new Vector3(-11f, 0f, -5.4f), 0f, 1f, true);
        Prop(ob, "SM_WW2_WoodenChair_c1_LOD0", null, new Vector3(-11f, 0f, -6.4f), 0f, 1f, true);
        float dy = MTop(ob, new Vector3(-11f, 0f, -5.4f));
        MBook(ob, new Vector3(-11f, dy, -5.3f), 0f);
        Prop(ob, "SM_BookStack01", null, new Vector3(-10.4f, dy, -5.6f), 20f, 1f, false);
        Prop(ob, "SM_Lantern01", "UnderwaterShip", new Vector3(-11.6f, dy, -5.6f), 0f, 0.6f, false);
        MObject(ob, "maintenance_record", new Vector3(-11f, 1.1f, -5.1f), 1.7f);

        Transform lt = Group(m, "Lamps");
        V2Light(lt, "Desk Lamp", new Vector3(-11.4f, 1.5f, -5.2f), Warm, 5f, 4f, true);
        V2Light(lt, "Bench Light", new Vector3(10.6f, 2.5f, -3.4f), Warm, 5f, 5f);
        V2Light(lt, "Crane Light", new Vector3(1.6f, 2.6f, 3.6f), Warm, 5f, 5f);
    }

    /// <summary>Height (local to g) of whatever stands at this point: to put things on tables.</summary>
    static float MTop(Transform g, Vector3 at)
    {
        float y = at.y + 0.78f;
        foreach (Renderer r in g.GetComponentsInChildren<Renderer>())
        {
            Vector3 c = g.InverseTransformPoint(r.bounds.center);
            if (Mathf.Abs(c.x - at.x) < 0.3f && Mathf.Abs(c.z - at.z) < 0.3f) y = g.InverseTransformPoint(r.bounds.max).y;
        }
        return y;
    }

    // =====================================================================================================  D. workers' street

    static void MStreetScene(Transform m)
    {
        Scene sc = m.gameObject.scene;
        MKill(sc, V2GenRoot + "/Investigation", V2GenRoot + "/Guard House Yard (high)/Talk - Wounded Guard", V2GenRoot + "/Guard House Yard (high)/Wounded Guard",
              V2GenRoot + "/Guard House Yard (high)/Medic", V2GenRoot + "/Guard House Yard (high)/Cot",
              V2GenRoot + "/Palisade/Talk - Lookout", V2GenRoot + "/Palisade/Lookout (Broken Chain)", V2GenRoot + "/People/Railwayman", V2GenRoot + "/People/Woman at the Door",
              V2LogicRoot + "/Presence - Lookout (case solved, until the talk)");
        MTitle(sc, "WORKERS' STREET", "RUA DOS TRABALHADORES");
        Transform pp = Group(m, "People");
        Talk(MNpc(pp, "Variants/NPC_Woman_Moss", "Liv", new Vector3(6013.9f, 0.18f, 5957.7f), 10f), 2f, MSay("Liv - Testimony", null, "unidentified_passersby"), QE(4, 999, "Liv - Afterwards"));
        Talk(MNpc(pp, "Jernborough/JB_Worker2", "Haldor", new Vector3(6001.4f, 0.18f, 5958.2f), 40f), 2f, MSay("Haldor - Testimony", null, "haldor_account"), QE(4, 999, "Haldor - Afterwards"), QE(-1, 999, "Lane Local - Evening"));
        Talk(MNpc(pp, "Variants/NPC_Woman_Wine", "Solveig", new Vector3(5991.8f, 0.18f, 5958.2f), 20f, "Controller_Regular_Woman2_Idle"), 2f, MSay("Solveig - Testimony", null, "solveig_account"), QE(4, 999, "Solveig - Afterwards"));
        Transform ob = Group(m, "Objects");
        MWindow(ob, new Vector3(6010.6f, 1.75f, 5960f));
        MObject(ob, "street_lamp", new Vector3(6006.2f, 1.7f, 5962.9f), 1.8f);
    }

    /// <summary>Liv's window: the house has none on the ground floor. Set into the front, lit from inside.</summary>
    static void MWindow(Transform ob, Vector3 from)
    {
        Physics.SyncTransforms();
        Vector3 at = new Vector3(from.x, from.y, 5956.9f), n = Vector3.forward;
        if (Physics.Raycast(from, Vector3.back, out RaycastHit h, 8f, ~0, QueryTriggerInteraction.Ignore)) { at = h.point; n = h.normal; n.y = 0f; n.Normalize(); }
        Transform w = Group(ob, "Liv's Window");
        w.localPosition = at; w.localRotation = Quaternion.LookRotation(n);
        var p = new VP(w, "Window", Vector3.zero);
        p[_vLit].Box(new Vector3(0f, 0f, 0.05f), new Vector3(1.1f, 1.2f, 0.02f));
        foreach (float x in new[] { -0.6f, 0f, 0.6f }) p[_vDarkWood].Box(new Vector3(x, 0f, 0.07f), new Vector3(x == 0f ? 0.06f : 0.12f, 1.4f, 0.12f));
        foreach (float y in new[] { -0.65f, 0.1f, 0.65f }) p[_vDarkWood].Box(new Vector3(0f, y, 0.07f), new Vector3(1.32f, y == 0.1f ? 0.05f : 0.12f, 0.12f));
        p[_vDarkWood].Box(new Vector3(0f, -0.73f, 0.14f), new Vector3(1.45f, 0.06f, 0.26f));
        foreach (float x in new[] { -0.9f, 0.9f }) p[_vWood].OBox(new Vector3(x, 0f, 0.09f), new Vector3(0.5f, 1.3f, 0.04f), Quaternion.identity);   // its shutters, open
        p.Done(0);
        V2Light(w, "Window Light", new Vector3(0f, 0.1f, 0.7f), Warm, 6f, 4f);
        MObject(ob, "livs_window", at + n * 0.35f + Vector3.up * 0.1f, 1.8f);
    }

    // =====================================================================================================  the station yard

    static void MYardScene(Transform m)
    {
        Scene sc = m.gameObject.scene;
        MKill(sc, V2GenRoot + "/Investigation", V2LogicRoot + "/Chain - Gunnar reports to the party", V2LogicRoot + "/Chain - The Trail Chosen",
              V2GenRoot + "/Buildings/Door - Warehouse", V2GenRoot + "/Buildings/Door - Guard Station");
        Transform b = MFind(sc, V2GenRoot, "Buildings"), logic = MFind(sc, V2LogicRoot, "");

        // doors: the workshop takes over the old office door; the warehouse and the guard station get their own
        Transform shop = b.Find("Door - Dispatch Office") ?? b.Find("Door - Rail Workshop");
        shop.name = "Door - Rail Workshop";
        MDoorTo(shop, V2Shop, "From Yard", "RAIL WORKSHOP", "OFICINA FERROVIÁRIA");
        V2Door(b, "Door - Warehouse", new Vector3(1.4f, 1.75f, -7.4f), new Vector3(4.2f, 3.5f, 1.8f), 0f, V2Ware, "From Yard", "WAREHOUSE", "ARMAZÉM");
        V2Door(b, "Door - Guard Station", new Vector3(47.6f, 1.9f, 15.75f), new Vector3(1.6f, 2.6f, 1.8f), 0f, V2Office, "From Yard", "GUARD STATION", "POSTO DA GUARDA");
        MSpawn(logic, "From Office", "From Workshop", new Vector3(5978.6f, 3f, 5990.9f), 10f);
        MSpawn(logic, "From Warehouse", "From Warehouse", new Vector3(6001.4f, 3f, 5995.2f), 0f);
        MSpawn(logic, null, "From Guard Station", new Vector3(6045.6f, 3f, 6015.6f), 250f);

        var cs = logic.GetComponent<CompanionScenes>();
        if (!cs.scenes.Contains(V2Shop)) { cs.scenes.Add(V2Shop); EditorUtility.SetDirty(cs); }

        // who says what
        var kase = AssetDatabase.LoadAssetAtPath<CaseData>(CasePath);
        MEntries(sc, "Supervisor",
            QE(2, 2, "Supervisor - Arrival", QuestDialogue.Action.CompleteObjective, "meet_supervisor"),
            QE(3, 3, "Supervisor - While Gunnar Investigates"), QE(4, 999, "Supervisor - Farewell"));
        QuestDialogue.Entry lead = QE(3, 3, "Mads - Gunnar Takes the Lead"); lead.worldFlag = lead.setFlag = "jb_lead_talk"; lead.flagMustBeSet = false;
        QuestDialogue.Entry both = QE(3, 3, "Mads - Two Trails"); both.worldFlag = kase.AllRoutesOpenKey; both.decideRouteOf = kase;
        QuestDialogue.Entry west = QE(3, 3, "Mads - The Western Trail"); west.worldFlag = kase.RouteOpenKey("west"); west.decideRouteOf = kase;
        QuestDialogue.Entry east = QE(3, 3, "Mads - The Eastern Trail"); east.worldFlag = kase.RouteOpenKey("east"); east.decideRouteOf = kase;
        QuestDialogue.Entry goWest = QE(4, 999, "Mads - On the Western Trail"); goWest.worldFlag = kase.RouteChosenKey("west");
        QuestDialogue.Entry goEast = QE(4, 999, "Mads - On the Eastern Trail"); goEast.worldFlag = kase.RouteChosenKey("east");
        MEntries(sc, "Mads", QE(2, 2, "Mads - Station"), lead, both, west, east, QE(3, 3, "Mads - Nothing Yet"), goWest, goEast);
        MEntries(sc, "Gunnar", QE(2, 999, "Gunnar - Jernborough"));

        // Mads hands the investigation over, and answers the decision, by himself
        Transform mads = MFind(sc, V2GenRoot, "People/Mads");
        Transform hand = logic.Find("Chain - Mads hands over to Gunnar");
        if (hand != null) { var c = hand.GetComponent<QuestChainTalk>(); c.unlessFlag = "jb_lead_talk"; EditorUtility.SetDirty(c); }
        V2Chain(logic, "Chain - The Trail Chosen", mads.gameObject, QC(4, 4), "");
    }

    static void MEntries(Scene sc, string npc, params QuestDialogue.Entry[] entries)
    {
        var qd = MFind(sc, V2GenRoot, "People/" + npc).GetComponentInChildren<QuestDialogue>(true);
        qd.entries = new List<QuestDialogue.Entry>(entries);
        EditorUtility.SetDirty(qd);
    }

    /// <summary>A spawn point on the ground (renames an old one when there is one).</summary>
    static void MSpawn(Transform logic, string oldName, string name, Vector3 world, float yaw)
    {
        Transform t = logic.Find(name) ?? (oldName != null ? logic.Find(oldName) : null);
        if (t == null) { t = new GameObject(name).transform; t.SetParent(logic, false); }
        t.name = name;
        float y = 0.05f;
        if (Physics.Raycast(world, Vector3.down, out RaycastHit h, 8f, ~0, QueryTriggerInteraction.Ignore)) y = h.point.y + 0.03f;
        t.position = new Vector3(world.x, y, world.z); t.rotation = Quaternion.Euler(0f, yaw, 0f);
    }
}
