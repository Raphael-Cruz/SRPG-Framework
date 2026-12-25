// Jernborough v2 - 2. the goods warehouse and 4. the dispatch office (interiors, HIGH density: where most clues sit).
// Both are brick halls seen from inside (the hall builder's walls, roof and trusses), lit by lamps; moonlight through
// the windows. Their doors lead back to the station yard ("From Warehouse" / "From Office").
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static partial class JernboroughBuilder
{
    // =====================================================================================================  helpers

    /// <summary>A flat textured quad (a decal: chalk, paper, a leaflet) facing 'normal'.</summary>
    static GameObject V2Decal(Transform parent, string name, Vector3 local, Vector3 normal, Vector2 size, Material mat, float spin = 0f)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        go.transform.localRotation = Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, spin);
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    /// <summary>A wooden storage rack: uprights, 3 shelves, length along X; 'fill' 0..1 how stocked it is.</summary>
    static void V2Rack(Transform g, string name, Vector3 at, float len, float fill, bool dustMarks = false)
    {
        var p = new VP(g, name, at);
        float d = 0.9f, h = 3.1f;
        for (float x = -len * 0.5f; x <= len * 0.5f + 0.01f; x += len / Mathf.Max(1, Mathf.Round(len / 2.4f)))
            foreach (float z in new[] { -d * 0.5f, d * 0.5f }) p[_vDarkWood].Box(at + new Vector3(x, h * 0.5f, z), new Vector3(0.1f, h, 0.1f));
        foreach (float y in new[] { 0.15f, 1.15f, 2.15f, 3.05f })
            p[_vPlanks].Box(at + new Vector3(0f, y, 0f), new Vector3(len, 0.05f, d));
        if (dustMarks)   // pale squares in the dust where the crates stood
            foreach (float y in new[] { 0.18f, 1.18f, 2.18f })
                for (float x = -len * 0.5f + 0.7f; x < len * 0.5f - 0.5f; x += 1.1f)
                    p[_vPlaster].Box(at + new Vector3(x + VR(-0.1f, 0.1f), y, VR(-0.1f, 0.1f)), new Vector3(0.75f, 0.006f, 0.6f));
        p.Done(1);
        if (fill <= 0f) return;
        string[][] pool = { new[] { "SM_Wooden_Crate", "MedievalLakesideTown" }, new[] { "SM_Sack_01", "MedievalLakesideTown" }, new[] { "SM_Box01", "FireWatchTower" }, new[] { "SM_Barrel_01", "MedievalLakesideTown" }, new[] { "SM_Crate", "UnderwaterShip" } };
        foreach (float y in new[] { 0.18f, 1.18f, 2.18f })
            for (float x = -len * 0.5f + 0.55f; x < len * 0.5f - 0.4f; x += 1.05f)
            {
                if (_v2Rnd.NextDouble() > fill) continue;
                var e = pool[_v2Rnd.Next(pool.Length)];
                var go = Prop(g, e[0], e[1], at + new Vector3(x, y, VR(-0.08f, 0.08f)), VR(-12f, 12f) + (_v2Rnd.Next(2) * 90f), 1f, false);
                if (go == null) continue;
                // keep it inside the shelf (0.95 m tall, 0.85 deep)
                var rs = go.GetComponentsInChildren<Renderer>(); Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                float k = Mathf.Min(1f, 0.85f / Mathf.Max(0.01f, b.size.y), 0.95f / Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.z)));
                if (k < 1f) { go.transform.localScale *= k; Vector3 want = g.TransformPoint(at + new Vector3(x, y, 0f)); rs = go.GetComponentsInChildren<Renderer>(); b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); go.transform.position += new Vector3(want.x - b.center.x, want.y - b.min.y, want.z - b.center.z); }
            }
    }

    /// <summary>Roof trusses inside a hall (local: L along X, D along Z, wall height H, ridge rise), every 'bay' metres.</summary>
    static void V2Trusses(Transform g, Vector3 c, float L, float D, float H, float rise, float bay)
    {
        var p = new VP(g, "Roof Trusses", c + Vector3.up * H);
        for (float x = -L * 0.5f + bay; x < L * 0.5f - 0.5f; x += bay)
        {
            p[_vIron].Box(c + new Vector3(x, H - 0.1f, 0f), new Vector3(0.18f, 0.22f, D - 0.8f));                                       // tie beam
            p[_vIron].Box(c + new Vector3(x, H + rise * 0.5f, 0f), new Vector3(0.14f, rise, 0.14f));                                     // king post
            float half = D * 0.5f - 0.4f, ang = Mathf.Atan2(rise, half) * Mathf.Rad2Deg, l = Mathf.Sqrt(half * half + rise * rise);
            p[_vIron].OBox(c + new Vector3(x, H + rise * 0.5f - 0.1f, -half * 0.5f), new Vector3(0.14f, 0.2f, l), Quaternion.Euler(-ang, 0f, 0f));
            p[_vIron].OBox(c + new Vector3(x, H + rise * 0.5f - 0.1f, half * 0.5f), new Vector3(0.14f, 0.2f, l), Quaternion.Euler(ang, 0f, 0f));
            p[_vIron].OBox(c + new Vector3(x, H + rise * 0.3f, -half * 0.45f), new Vector3(0.08f, 0.08f, half * 0.75f), Quaternion.Euler(ang * 0.4f, 0f, 0f));
            p[_vIron].OBox(c + new Vector3(x, H + rise * 0.3f, half * 0.45f), new Vector3(0.08f, 0.08f, half * 0.75f), Quaternion.Euler(-ang * 0.4f, 0f, 0f));
        }
        p.Done(0);
    }

    static void V2Floor(Transform g, string name, Vector3 c, Vector2 size, Material mat)
    {
        var p = new VP(g, name, c);
        p[mat].Box(c + Vector3.down * 0.1f, new Vector3(size.x, 0.2f, size.y));
        p.Done(1);
    }

    static void V2HangLamp(Transform g, Vector3 at, float range, float intensity, bool shadows = false, float chain = 2.4f)
    {
        string lp = Pf("SM_Lantern01", "UnderwaterShip");
        var lamp = lp != null ? PlaceHang(lp, g, at, 0f, Vector3.one) : null;
        if (lamp != null) foreach (Renderer r in lamp.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;   // its own light sits inside it
        var p = new VP(g, "Lamp Chain", at);
        p[_vIron].Box(at + Vector3.up * chain * 0.5f, new Vector3(0.03f, chain, 0.03f));
        p.Done(0);
        V2Light(g, "Lamp Light", at + Vector3.down * 0.45f, Warm, range, intensity, shadows);
    }

    static void V2Stove(Transform g, string name, Vector3 at, float pipeTop, bool lit)
    {
        var p = new VP(g, name, at);
        p[_vIron].Box(at + Vector3.up * 0.45f, new Vector3(0.8f, 0.9f, 0.7f));
        p[_vIron].Box(at + Vector3.up * 0.95f, new Vector3(0.9f, 0.08f, 0.8f));
        p[lit ? _vGlow : _vBlack].Box(at + new Vector3(0f, 0.4f, -0.36f), new Vector3(0.4f, 0.25f, 0.02f));
        p[_vIron].Cylinder(at + new Vector3(0f, 1f, 0.15f), 0.09f, pipeTop - 1f, 8);
        p.Done(1);
        if (lit) V2Light(g, name + " Glow", at + new Vector3(0f, 0.5f, -0.8f), Fire, 4.5f, 1.8f);
    }

    // =====================================================================================================  the goods warehouse

    static string V2Ware_Build(Scene scene, Transform gen, Transform logic)
    {
        Vector3 O = V2OWare;
        const float L = 34f, D = 20f, H = 8f;
        Transform b = Group(gen, "Building");
        Hall(b, "Warehouse", O, L, D, H, 1, 0f, new HallOpt
        {
            rise = 3.2f, monitor = true, litWindows = 0f, plinthDown = 0.3f,
            doors = new List<(int, float, float, float, int, float)> { (0, 0f, 4f, 4.2f, 1, 0f), (3, 0f, 3.6f, 4f, 1, 0f) },
        });
        V2Trusses(b, Vector3.zero, L, D, H, 3.2f, 4.25f);
        V2Floor(b, "Floor", Vector3.zero, new Vector2(L - 0.6f, D - 0.6f), _vPlanks);
        // a ceiling hoist rail with its hook, over the main aisle
        var hr = new VP(b, "Hoist Rail", new Vector3(0f, H - 0.6f, 0f));
        hr[_vIron].Box(new Vector3(0f, H - 0.5f, 0f), new Vector3(L - 2f, 0.3f, 0.2f));
        hr[_vIron].Box(new Vector3(4f, H - 0.9f, 0f), new Vector3(0.6f, 0.4f, 0.4f));
        hr[_vRail].Box(new Vector3(4f, H - 2.6f, 0f), new Vector3(0.03f, 3.2f, 0.03f));
        hr[_vIron].Box(new Vector3(4f, H - 4.3f, 0f), new Vector3(0.3f, 0.35f, 0.2f));
        hr.Done(0);

        // HIGH density: two long rows of racks with the main aisle between them, side aisles along the walls
        Transform r = Group(gen, "Racks");
        // four bays a side, an aisle straight in from the yard door (x -3..2)
        float[] bays = { -13.2f, -7.8f, 4.8f, 10.2f };
        for (int i = 0; i < 4; i++)
        {
            float x = bays[i];
            V2Rack(r, "Rack North " + (i + 1), new Vector3(x, 0f, 4.6f), 5f, i == 1 || i == 2 ? 0f : 0.75f, i == 1 || i == 2);   // the emptied bays
            V2Rack(r, "Rack South " + (i + 1), new Vector3(x, 0f, -4.6f), 5f, 0.7f);
        }
        // the emptied bay: torn sacks, spilled flour, a dropped medicine chest
        Transform em = Group(gen, "Emptied Bay");
        var sp = new VP(em, "Spilled Flour", new Vector3(-3f, 0f, 3.2f));
        sp[_vPlaster].Disk(new Vector3(-4.2f, 0.012f, 3.3f), 0.9f, 12, 0.6f, _v2Rnd);
        sp[_vPlaster].Disk(new Vector3(-1.4f, 0.012f, 3.6f), 0.6f, 12, 0.6f, _v2Rnd);
        sp[_vWood].OBox(new Vector3(0.6f, 0.15f, 3.1f), new Vector3(0.6f, 0.3f, 0.4f), Quaternion.Euler(0f, 28f, 8f));   // the broken medicine chest
        sp[_vRed].Box(new Vector3(0.6f, 0.31f, 3.1f), new Vector3(0.18f, 0.01f, 0.05f));
        sp.Done(0);
        Prop(em, "SM_Sack_02", "MedievalLakesideTown", new Vector3(-5.6f, 0f, 2.8f), 40f, 1f, false);
        // the rifle crates at the end of the same aisle: untouched, lids nailed
        for (int i = 0; i < 2; i++)
        {
            var rc = new VP(em, "Rifle Crate " + (i + 1), new Vector3(9.4f, 0.3f + i * 0.6f, 2.6f));
            rc[_vWood].Box(new Vector3(9.4f, 0.3f + i * 0.6f, 2.6f), new Vector3(1.6f, 0.56f, 0.6f));
            rc[_vBlack].Box(new Vector3(9.4f, 0.32f + i * 0.6f, 2.29f), new Vector3(0.8f, 0.12f, 0.01f));
            rc.Done(1);
        }
        // the repainted crate, by the east loading door with the paint pots and the brush
        Transform pc = Group(gen, "Paint Corner");
        var cr = new VP(pc, "Repainted Crate", new Vector3(13f, 0.5f, -6f));
        cr[_vWood].Box(new Vector3(13f, 0.5f, -6f), new Vector3(1.3f, 1f, 1f));
        cr[_vPaint].Box(new Vector3(13f, 0.55f, -6.51f), new Vector3(1.1f, 0.5f, 0.01f));
        cr[_vPaper].Box(new Vector3(13.48f, 0.55f, -6.512f), new Vector3(0.12f, 0.32f, 0.005f));     // the old letters peeking out
        cr.Done(1);
        var pots = new VP(pc, "Paint Pots", new Vector3(14.2f, 0f, -6.8f));
        pots[_vIron].Cylinder(new Vector3(14.2f, 0f, -6.8f), 0.14f, 0.24f, 10);
        pots[_vPaint].Cylinder(new Vector3(14.2f, 0.24f, -6.8f), 0.13f, 0.01f, 10);
        pots[_vIron].Cylinder(new Vector3(14.55f, 0f, -6.5f), 0.12f, 0.2f, 10);
        pots[_vWood].OBox(new Vector3(14.4f, 0.27f, -6.75f), new Vector3(0.03f, 0.03f, 0.3f), Quaternion.Euler(0f, 40f, 0f));
        pots.Done(0);
        V2Clutter(pc, "Crates by the Door", new Vector3(13.4f, 0f, 6.5f), 90f, 6, 1.8f);
        V2Clutter(pc, "Crates by the Entrance", new Vector3(-9f, 0f, -8.2f), 0f, 5, 2f);
        V2Clutter(pc, "Crates West", new Vector3(-15.2f, 0f, 0f), 90f, 6, 2.4f);
        // the storekeeper's corner: desk, lamp, stove
        Transform sk = Group(gen, "Storekeeper's Corner");
        Prop(sk, "SM_WW2_Table02_c1_LOD0", null, new Vector3(-14.4f, 0f, -7.4f), 90f, 1f, true);
        Prop(sk, "SM_WW2_WoodenChair_c1_LOD0", null, new Vector3(-13.2f, 0f, -7.2f), 270f, 1f, true);
        Prop(sk, "SM_Book_Open_01", null, new Vector3(-14.4f, 0.78f, -7.4f), 90f, 1f, false);
        V2Stove(sk, "Warehouse Stove", new Vector3(-15.6f, 0f, 6.8f), H + 2f, true);
        // the chalk mark on the east loading door's frame, low down
        V2Decal(gen, "Chalk Mark - Broken Chain", new Vector3(L * 0.5f - 0.42f, 1.05f, 2.35f), Vector3.left, new Vector2(0.55f, 0.55f), _vChalk, 8f);
        // lamps (warm), the moon through the windows (cold)
        Transform lt = Group(gen, "Lamps");
        foreach (float x in new[] { -11f, 0f, 11f }) V2HangLamp(lt, new Vector3(x, 4.4f, 0f), 17f, 26f, x == 0f, H - 4.5f);
        V2HangLamp(lt, new Vector3(-14f, 2.6f, -7.4f), 7f, 6f, false, H - 2.7f);
        V2HangLamp(lt, new Vector3(13.5f, 3f, -4f), 9f, 10f, false, H - 3.1f);   // over the paint corner and the east door
        V2HangLamp(lt, new Vector3(13.5f, 3f, 4f), 9f, 9f, false, H - 3.1f);
        foreach (float x in new[] { -12f, 0f, 12f }) V2Light(lt, "Moonlight", new Vector3(x, 5f, -D * 0.5f + 1.6f), Cold, 8f, 1.6f);
        // people
        Transform pp = Group(gen, "People");
        Talk(V2Npc(pp, "JB_WorkerOld", "Storekeeper", new Vector3(-12.4f, 0f, -6.2f), 120f), 2.2f, QE(3, 999, "Storekeeper - Warehouse"));
        V2Npc(pp, "JB_Guard", "Warehouse Guard", new Vector3(2.6f, 0f, -8.4f), 0f);
        // clues
        Transform cl = Group(gen, "Investigation");
        V2Clue(cl, "emptied_racks", new Vector3(-7.8f, 1.2f, 3.6f), 2.4f);
        V2Clue(cl, "repainted_crate", new Vector3(13f, 1.1f, -6.6f), 1.9f);
        V2Clue(cl, "chalk_mark", new Vector3(L * 0.5f - 0.9f, 1.05f, 2.35f), 1.8f);
        // logic
        V2District(logic, "GOODS WAREHOUSE", "ARMAZÉM DE CARGAS", "Jernborough", "Jernborough", true, false);
        V2Spawn(logic, "From Yard", new Vector3(0f, 0.05f, -7.6f), 0f);
        V2Door(gen, "Door - Station Yard", new Vector3(0f, 1.6f, -D * 0.5f + 0.4f), new Vector3(4f, 3.2f, 1.6f), 0f, V2Station, "From Warehouse", "STATION YARD", "PÁTIO DA ESTAÇÃO");
        V2Lighting(scene, logic, true);
        return "warehouse";
    }

    // =====================================================================================================  the dispatch office

    static string V2Office_Build(Scene scene, Transform gen, Transform logic)
    {
        Vector3 O = V2OOffice;
        const float L = 16f, D = 10f, H = 4.4f;
        Transform b = Group(gen, "Building");
        Hall(b, "Dispatch Office", O, L, D, H, 1, 0f, new HallOpt
        {
            rise = 2.2f, litWindows = 0f, archedWindows = true, plinthDown = 0.3f,
            doors = new List<(int, float, float, float, int, float)> { (0, -3f, 2f, 3f, 1, 0f) },
        });
        V2Floor(b, "Floor", Vector3.zero, new Vector2(L - 0.6f, D - 0.6f), _vDarkWood);
        // a plaster ceiling and wainscot panelling make it a room, not a shed
        var ce = new VP(b, "Ceiling", new Vector3(0f, H, 0f));
        ce[_vPlaster].Box(new Vector3(0f, H - 0.05f, 0f), new Vector3(L - 0.6f, 0.1f, D - 0.6f));
        for (float x = -L * 0.5f + 2f; x < L * 0.5f - 1f; x += 2f) ce[_vDarkWood].Box(new Vector3(x, H - 0.16f, 0f), new Vector3(0.2f, 0.2f, D - 0.6f));
        ce.Done(0);
        var wa = new VP(b, "Wainscot", new Vector3(0f, 0.5f, 0f));
        foreach (float z in new[] { -D * 0.5f + 0.32f, D * 0.5f - 0.32f }) wa[_vDarkWood].Box(new Vector3(0f, 0.55f, z), new Vector3(L - 0.6f, 1.1f, 0.04f));
        foreach (float x in new[] { -L * 0.5f + 0.32f, L * 0.5f - 0.32f }) wa[_vDarkWood].Box(new Vector3(x, 0.55f, 0f), new Vector3(0.04f, 1.1f, D - 0.6f));
        wa.Done(0);

        // the counter: the public side by the door, the clerks' side behind it
        var co = new VP(gen, "Counter", new Vector3(-3f, 0.55f, -1.6f));
        co[_vDarkWood].Box(new Vector3(-4.6f, 0.55f, -1.6f), new Vector3(6.2f, 1.1f, 0.6f));
        co[_vWood].Box(new Vector3(-4.6f, 1.13f, -1.6f), new Vector3(6.4f, 0.06f, 0.75f));
        co[_vDarkWood].Box(new Vector3(-1.2f, 0.55f, -1.6f), new Vector3(0.6f, 1.1f, 0.6f));
        co.Done(1);

        // HIGH density: the telegraph desk, the ledger desk, cabinets, the roster board, maps, the stove
        Transform f = Group(gen, "Furniture");
        Prop(f, "SM_WW2_Table02_c1_LOD0", null, new Vector3(5.2f, 0f, 3.6f), 0f, 1f, true);          // telegraph desk
        Prop(f, "SM_WW2_WoodenChair_c1_LOD0", null, new Vector3(5.2f, 0f, 2.6f), 0f, 1f, true);
        V2Telegraph(f, new Vector3(5.2f, 0.78f, 3.7f));
        Prop(f, "SM_WW2_Table02_c1_LOD0", null, new Vector3(-0.5f, 0f, 2.6f), 90f, 1f, true);         // ledger desk
        Prop(f, "SM_WW2_WoodenChair_c1_LOD0", null, new Vector3(-1.5f, 0f, 2.6f), 90f, 1f, true);
        Prop(f, "SM_Book_Open_01", null, new Vector3(-0.5f, 0.78f, 2.5f), 90f, 1.2f, false);
        Prop(f, "SM_BookStack01", null, new Vector3(-0.2f, 0.78f, 3.1f), 20f, 1f, false);
        string lp = Pf("SM_Lantern01", "UnderwaterShip");
        if (lp != null) Prop(f, "SM_Lantern01", "UnderwaterShip", new Vector3(-0.1f, 0.78f, 2.1f), 0f, 0.7f, false);
        V2Light(f, "Ledger Lamp", new Vector3(-0.1f, 1.3f, 2.1f), Warm, 5f, 4f, true);
        V2Light(f, "Telegraph Lamp", new Vector3(5.6f, 1.5f, 3.4f), Warm, 5f, 4f);
        foreach (float x in new[] { -7.2f, -6.2f }) Prop(f, "SM_FileCabinet01_Shelf01_LOD0", "RetroPoliceStation", new Vector3(x, 0f, 4.4f), 180f, 1f, true);
        Prop(f, "SM_Bookshelf", null, new Vector3(-7.4f, 0f, 1.4f), 90f, 1f, true);
        Prop(f, "SM_CS1_WallClock_03_c1_LOD0", null, new Vector3(1.8f, 2.6f, D * 0.5f - 0.36f), 180f, 1f, false);
        V2Stove(f, "Office Stove", new Vector3(7.2f, 0f, -3.6f), H, true);
        V2Clutter(f, "Parcels", new Vector3(-5.2f, 0f, -3.6f), 0f, 4, 1.4f);
        // the duty roster board and a line map on the north wall
        var bd = new VP(f, "Roster Board", new Vector3(2.4f, 1.8f, D * 0.5f - 0.33f));
        bd[_vDarkWood].Box(new Vector3(2.4f, 1.8f, D * 0.5f - 0.34f), new Vector3(1.6f, 1.1f, 0.04f));
        bd[_vLeather].Box(new Vector3(2.4f, 1.8f, D * 0.5f - 0.36f), new Vector3(1.48f, 0.98f, 0.01f));
        bd.Done(0);
        for (int i = 0; i < 5; i++)
            V2Decal(f, "Roster Sheet " + (i + 1), new Vector3(1.9f + (i % 3) * 0.48f, 2.05f - (i / 3) * 0.5f, D * 0.5f - 0.37f), Vector3.back, new Vector2(0.36f, 0.42f), _vPaper, VR(-4f, 4f));
        var mp = new VP(f, "Line Map", new Vector3(-3.4f, 2.1f, D * 0.5f - 0.33f));
        mp[_vDarkWood].Box(new Vector3(-3.4f, 2.1f, D * 0.5f - 0.34f), new Vector3(2.6f, 1.5f, 0.04f));
        mp.Done(0);
        V2Decal(f, "Line Map Paper", new Vector3(-3.4f, 2.1f, D * 0.5f - 0.37f), Vector3.back, new Vector2(2.4f, 1.3f), _vCanvas);
        var ln = new VP(f, "Line Map Lines", new Vector3(-3.4f, 2.1f, D * 0.5f - 0.38f));
        ln[_vRed].Box(new Vector3(-3.4f, 2.05f, D * 0.5f - 0.385f), new Vector3(2.1f, 0.03f, 0.005f));
        ln[_vRed].OBox(new Vector3(-2.75f, 2.3f, D * 0.5f - 0.385f), new Vector3(0.9f, 0.03f, 0.005f), Quaternion.Euler(0f, 0f, 28f));
        ln[_vBlack].Box(new Vector3(-4.3f, 2.05f, D * 0.5f - 0.388f), new Vector3(0.12f, 0.12f, 0.005f));
        ln[_vBlack].Box(new Vector3(-2.4f, 2.05f, D * 0.5f - 0.388f), new Vector3(0.12f, 0.12f, 0.005f));
        ln.Done(0);
        // lamps
        V2HangLamp(f, new Vector3(-3.8f, H - 1.1f, -0.4f), 10f, 9f, false, 1f);
        V2HangLamp(f, new Vector3(3.6f, H - 1.1f, 0.6f), 10f, 9f, false, 1f);
        V2Light(f, "Moonlight", new Vector3(0f, 2.6f, -D * 0.5f + 1.2f), Cold, 7f, 1.2f);
        // people
        Talk(V2Npc(gen, "JB_Clerk", "Telegraph Clerk", new Vector3(3.6f, 0f, 2.2f), 200f), 2.2f, QE(3, 999, "Clerk - Office"));
        // clues
        Transform cl = Group(gen, "Investigation");
        V2Clue(cl, "ledger", new Vector3(-0.5f, 1.1f, 2.5f), 1.8f);
        V2Clue(cl, "telegraph_tape", new Vector3(5.6f, 1.1f, 3.6f), 1.8f);
        V2Clue(cl, "duty_roster", new Vector3(2.4f, 1.8f, D * 0.5f - 0.7f), 1.9f);
        // logic
        V2District(logic, "DISPATCH OFFICE", "ESCRITÓRIO DE DESPACHO", "Jernborough", "Jernborough", true, false);
        V2Spawn(logic, "From Yard", new Vector3(-3f, 0.05f, -3.6f), 20f);
        V2Door(gen, "Door - Station Yard", new Vector3(-3f, 1.4f, -D * 0.5f + 0.4f), new Vector3(2.2f, 2.8f, 1.4f), 0f, V2Station, "From Office", "PLATFORM", "PLATAFORMA");
        V2Lighting(scene, logic, true);
        return "office";
    }

    static void V2Telegraph(Transform g, Vector3 at)
    {
        var p = new VP(g, "Telegraph", at);
        p[_vDarkWood].Box(at + new Vector3(0f, 0.03f, 0f), new Vector3(0.7f, 0.06f, 0.45f));                 // the base board
        p[_vBrass].Box(at + new Vector3(-0.12f, 0.12f, 0.05f), new Vector3(0.22f, 0.12f, 0.14f));            // the sounder
        p[_vBlack].Cylinder(at + new Vector3(-0.2f, 0.06f, 0.08f), 0.035f, 0.14f, 8);                          // coils
        p[_vBlack].Cylinder(at + new Vector3(-0.04f, 0.06f, 0.08f), 0.035f, 0.14f, 8);
        p[_vBrass].Box(at + new Vector3(0.18f, 0.08f, -0.08f), new Vector3(0.22f, 0.02f, 0.04f));            // the key lever
        p[_vBlack].Cylinder(at + new Vector3(0.28f, 0.09f, -0.08f), 0.025f, 0.03f, 8);                          // the knob
        p[_vBrass].Cylinder(at + new Vector3(0.24f, 0.06f, 0.12f), 0.07f, 0.04f, 12);                           // the tape reel
        p[_vPaper].OBox(at + new Vector3(0.36f, 0.065f, 0.12f), new Vector3(0.2f, 0.005f, 0.02f), Quaternion.Euler(0f, 12f, 0f));   // the tape
        p[_vPaper].OBox(at + new Vector3(0.5f, 0.07f, 0.18f), new Vector3(0.16f, 0.005f, 0.02f), Quaternion.Euler(0f, -30f, 0f));
        p[_vRail].Box(at + new Vector3(-0.32f, 0.3f, 0.2f), new Vector3(0.01f, 0.6f, 0.01f));                  // the wire up to the wall
        p.Done(0);
    }
}
