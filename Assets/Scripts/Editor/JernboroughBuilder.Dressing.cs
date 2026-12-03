using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Phase 2 of Jernborough: the dressing. Racks and crates (with the gaps the thieves left), the wrecked dock,
/// the security post with barricades and the wounded, lamps, telegraph poles, puddles, smoke and steam, and the people.
/// Everything is placed in the yard's local space (see the layout in Docs/Jernborough.md). Deterministic (fixed seed).
/// </summary>
public static partial class JernboroughBuilder
{
    // ---- props (all checked: they render in URP)
    const string P_WoodBox = L + "Dark_Fantasy_Church/HDRP/Art/Prefabs/SM_WoodBox_02.prefab";      // 0.6 x 0.6 x 0.8
    const string P_Crate = L + "UnderwaterShip/Art/Prefabs/SM_Crate.prefab";                         // 0.5 cube
    const string P_BigBox = L + "FireWatchTower/HDRP/Art/Prefabs/SM_Box01.prefab";                   // 1.0 x 0.9 x 1.1
    const string P_OpenCrate = L + "MedievalLakesideTown/HDRP/Art/Prefabs/SM_Wooden_Crate.prefab";
    const string P_Sack = L + "MedievalLakesideTown/HDRP/Art/Prefabs/SM_Sack_02.prefab";
    const string P_Barrel = L + "FireWatchTower/HDRP/Art/Prefabs/SM_Barrel.prefab";
    const string P_Pallet = L + "Cyberpunk Port City/HDRP/Art/Prefabs/SM_Pallet.prefab";
    const string P_FabricBox = L + "MedievalLakesideTown/HDRP/Art/Prefabs/SM_Box_fabric_2_01.prefab";
    const string P_Cart = L + "MedievalLakesideTown/HDRP/Art/Prefabs/SM_WoodCart01.prefab";
    const string P_Wheel = L + "Abandoned Village/Art/Prefabs/SM_WoodenWheel_01.prefab";
    const string P_StreetLamp = L + "MedievalLakesideTown/HDRP/Art/Prefabs/SM_DM_StreetLamp_01.prefab";
    const string P_CeilingLight = L + "Art/Prefabs/SM_Ceiling_Light.prefab";
    const string P_Lantern = L + "UnderwaterShip/Art/Prefabs/SM_Lantern01.prefab";
    const string P_Chain = L + "Dark_Fantasy_Church/HDRP/Art/Prefabs/SM_Chains_Rect_small.prefab";
    const string P_Pole = L + "FireWatchTower/HDRP/Art/Prefabs/SM_ElectricPole.prefab";
    const string P_Bench = L + "RetroPoliceStation/Art/Prefabs/SM_WoodenBench_02_LOD1.prefab";
    const string P_Table = L + "Art/Prefabs/SM_WW2_Table02_c1_LOD0.prefab";
    const string P_Chair = L + "Art/Prefabs/SM_WW2_WoodenChair_c1_LOD0.prefab";
    const string P_ToolCart = L + "Art/Prefabs/SM_ToolCart.prefab";
    const string P_Rope = L + "SpanishCottage/HDRP/Art/Prefabs/SM_Rope_Old_A.prefab";
    const string P_WoodPile = L + "FireWatchTower/HDRP/Art/Prefabs/SM_WoodPile_01.prefab";
    const string P_Fire = "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Fire/CFXR Fire.prefab";
    static readonly string[] P_Planks = { L + "FireWatchTower/HDRP/Art/Prefabs/SM_Plank01.prefab", L + "FireWatchTower/HDRP/Art/Prefabs/SM_Plank02.prefab", L + "FireWatchTower/HDRP/Art/Prefabs/SM_Plank03.prefab", L + "FireWatchTower/HDRP/Art/Prefabs/SM_Plank04.prefab" };
    static readonly string[] P_Tools = { L + "Art/Prefabs/SM_Hammer_01.prefab", L + "Art/Prefabs/SM_Hammer_02.prefab", L + "Art/Prefabs/SM_Wrench_01.prefab", L + "Art/Prefabs/SM_Wrench_02.prefab", L + "Art/Prefabs/SM_Screwdriver_01.prefab", L + "Art/Prefabs/SM_Wrench_03.prefab" };
    const string NpcDir = "Assets/Prefabs/NPC/Jernborough/";

    static Material _puddle, _scorch, _canvas, _rope, _smoke;
    static System.Random _rnd;

    static float R(float a, float b) => a + (float)_rnd.NextDouble() * (b - a);

    static void DressingMaterials()
    {
        _puddle = Mat("JB_Puddle", null, new Color(0.09f, 0.1f, 0.11f, 0.72f), 0.8f, 0f, true);
        _scorch = Mat("JB_Scorch", null, new Color(0.03f, 0.03f, 0.03f, 0.7f), 0.05f, 0f, true);
        _canvas = Mat("JB_Canvas", null, new Color(0.4f, 0.37f, 0.31f), 0.08f);
        _rope = Mat("JB_Rope", null, new Color(0.5f, 0.41f, 0.3f), 0.1f);
        _smoke = SmokeMaterial();
    }

    // =====================================================================================================  A - warehouse

    static void DressWarehouse(Transform g)
    {
        _rnd = new System.Random(101);
        var iron = new MB(1.5f); var shelves = new MB(1.2f);
        var cols = Group(g, "Rack Colliders");
        var items = Group(g, "Rack Goods");
        // rows of racks: (x from, bays, z, which bays were emptied by the thieves)
        Rack(iron, shelves, cols, items, 61f, 20, 103.05f, b => b >= 6 && b <= 13);
        Rack(iron, shelves, cols, items, 61f, 8, 74.95f, b => b >= 5);
        Rack(iron, shelves, cols, items, 91f, 8, 74.95f, b => false);
        Rack(iron, shelves, cols, items, 63f, 7, 80.5f, b => b == 2 || b == 3);
        Rack(iron, shelves, cols, items, 91.5f, 7, 80.5f, b => b <= 4);
        Rack(iron, shelves, cols, items, 63f, 18, 98f, b => b >= 4 && b <= 10);
        Visual(g, "Rack Frames", iron, _iron, "JB_RackFrames");
        Visual(g, "Rack Shelves", shelves, _planks, "JB_RackShelves");

        // the middle aisle: what the thieves dropped on the way out, pallets, a cart
        PlaceOn(P_Pallet, g, new Vector3(70f, 0.06f, 88f), Quaternion.Euler(0f, 90f, 0f), Vector3.one, true);
        Stack(g, new Vector3(70f, 0.26f, 88f), 2, 2);
        PlaceOn(P_Pallet, g, new Vector3(101f, 0.06f, 90.5f), Quaternion.Euler(0f, 10f, 0f), Vector3.one, true);
        PlaceOn(P_Pallet, g, new Vector3(78f, 0.06f, 91f), Quaternion.Euler(0f, 75f, 0f), Vector3.one, true);   // empty: the goods are gone
        PlaceOn(P_BigBox, g, new Vector3(84f, 0.06f, 86.5f), Quaternion.Euler(0f, 25f, 90f), Vector3.one * 0.85f, true);   // knocked over
        PlaceOn(P_OpenCrate, g, new Vector3(88.5f, 0.06f, 85.5f), Quaternion.Euler(0f, -30f, 0f), Vector3.one * 1.4f, true);
        PlaceOn(P_OpenCrate, g, new Vector3(92f, 0.06f, 87.5f), Quaternion.Euler(0f, 60f, 0f), Vector3.one * 1.4f, true);
        for (int i = 0; i < 7; i++)
            PlaceOn(P_Planks[i % P_Planks.Length], g, new Vector3(R(83f, 95f), 0.07f, R(84.5f, 92.5f)), Quaternion.Euler(0f, R(0f, 360f), 0f), Vector3.one * 0.6f, false);
        for (int i = 0; i < 5; i++)
            PlaceOn(P_Sack, g, new Vector3(R(86f, 93f), 0.06f, R(85f, 89f)), Quaternion.Euler(R(-80f, 80f) * (i % 2), R(0f, 360f), 0f), Vector3.one, false);
        PlaceOn(P_Cart, g, new Vector3(96f, 0.06f, 78f), Quaternion.Euler(0f, 0f, 0f), Vector3.one, true);
        PlaceOn(P_Lantern, g, new Vector3(87f, 0.06f, 77f), Quaternion.Euler(0f, 30f, 0f), Vector3.one * 0.6f, false);
        foreach (var p in new[] { new Vector3(108f, 0.06f, 86f), new Vector3(109f, 0.06f, 87f), new Vector3(108.4f, 0.06f, 88.1f), new Vector3(62.5f, 0.06f, 92f), new Vector3(63.5f, 0.06f, 92.6f) })
            PlaceOn(P_Barrel, g, p, Quaternion.Euler(0f, R(0f, 360f), 0f), Vector3.one, true);

        // lamps hanging from the trusses down the middle aisle, chains from the roof
        for (float x = 68f; x <= 108f; x += 8f)
        {
            var lamp = PlaceHang(P_CeilingLight, g, new Vector3(x, 8.7f, 89f), 0f, Vector3.one);
            if (lamp != null) AddLamp(lamp.transform, lamp.GetComponentInChildren<Renderer>().bounds.min + Vector3.up * 0.4f, new Color(1f, 0.8f, 0.58f), 22f, 45f);
        }
        foreach (var p in new[] { new Vector3(72f, 8.7f, 86.2f), new Vector3(88f, 8.7f, 92.4f), new Vector3(100f, 8.7f, 86.6f), new Vector3(80f, 8.7f, 92.2f) })
            PlaceHang(P_Chain, g, p, R(0f, 90f), new Vector3(1f, R(2f, 3.2f), 1f));
        // light through the skylight
        var sun = new GameObject("Skylight Fill"); sun.transform.SetParent(g, false);
        sun.transform.localPosition = new Vector3(86f, 7.5f, 89f);
        var l = sun.AddComponent<Light>(); l.type = LightType.Point; l.range = 40f; l.intensity = 22f; l.color = new Color(0.78f, 0.84f, 0.9f); l.shadows = LightShadows.None;
    }

    /// <summary>A row of shelving racks along X (bays of 2.5 m, 1.2 m deep, 4 levels) filled with goods - except the emptied bays.</summary>
    static void Rack(MB iron, MB shelves, Transform cols, Transform items, float x0, int bays, float z, System.Func<int, bool> emptied)
    {
        const float bay = 2.5f, depth = 1.2f, top = 4.05f;
        float[] levels = { 0.15f, 1.4f, 2.65f, 3.9f };
        float x1 = x0 + bays * bay;
        for (int b = 0; b <= bays; b++)
            foreach (float dz in new[] { -depth * 0.5f + 0.04f, depth * 0.5f - 0.04f })
                iron.Box(new Vector3(x0 + b * bay, top * 0.5f, z + dz), new Vector3(0.08f, top, 0.08f));
        foreach (float y in levels)
        {
            shelves.Box(new Vector3((x0 + x1) * 0.5f, y, z), new Vector3(x1 - x0, 0.05f, depth));
            foreach (float dz in new[] { -depth * 0.5f + 0.04f, depth * 0.5f - 0.04f })
                iron.Box(new Vector3((x0 + x1) * 0.5f, y - 0.06f, z + dz), new Vector3(x1 - x0, 0.08f, 0.06f));
        }
        AddBoxAt(cols, new Vector3((x0 + x1) * 0.5f, top * 0.5f, z), new Vector3(x1 - x0, top, depth + 0.1f));

        for (int b = 0; b < bays; b++)
        {
            bool gone = emptied(b);
            for (int li = 0; li < levels.Length; li++)
            {
                float y = levels[li] + 0.025f;
                if (gone)
                {
                    // an emptied bay: at most one thing left behind, often knocked askew
                    if (_rnd.NextDouble() < 0.22)
                        PlaceOn(P_Crate, items, new Vector3(x0 + b * bay + R(0.5f, 2f), y, z + R(-0.2f, 0.2f)), Quaternion.Euler(0f, R(-35f, 35f), 0f), Vector3.one, false);
                    continue;
                }
                float cx = x0 + b * bay + 0.12f, end = x0 + (b + 1) * bay - 0.1f;
                while (true)
                {
                    int kind = _rnd.Next(li == 0 ? 4 : 3);
                    float w = kind == 0 ? 0.6f : kind == 1 ? 0.5f : kind == 2 ? 0.36f : 0.85f;
                    if (cx + w > end) break;
                    if (_rnd.NextDouble() > 0.1)
                    {
                        Vector3 p = new Vector3(cx + w * 0.5f, y, z + R(-0.12f, 0.12f));
                        Quaternion q = Quaternion.Euler(0f, R(-6f, 6f) + (kind == 0 ? 90f : 0f), 0f);
                        if (kind == 0) PlaceOn(P_WoodBox, items, p, q, Vector3.one, false);
                        else if (kind == 1)
                        {
                            PlaceOn(P_Crate, items, p, q, Vector3.one, false);
                            if (_rnd.NextDouble() < 0.5) PlaceOn(P_Crate, items, p + Vector3.up * 0.5f, Quaternion.Euler(0f, R(-10f, 10f), 0f), Vector3.one, false);
                        }
                        else if (kind == 2) PlaceOn(P_Sack, items, p, Quaternion.Euler(0f, R(0f, 360f), 0f), Vector3.one, false);
                        else PlaceOn(P_BigBox, items, p, q, Vector3.one * 0.85f, false);
                    }
                    cx += w + 0.06f;
                }
            }
        }
    }

    static void Stack(Transform g, Vector3 c, int nx, int nz)
    {
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                Vector3 p = c + new Vector3((i - (nx - 1) * 0.5f) * 0.66f, 0f, (j - (nz - 1) * 0.5f) * 0.86f);
                PlaceOn(P_WoodBox, g, p, Quaternion.Euler(0f, R(-4f, 4f), 0f), Vector3.one, false);
                if (_rnd.NextDouble() < 0.6) PlaceOn(P_WoodBox, g, p + Vector3.up * 0.6f, Quaternion.Euler(0f, R(-8f, 8f), 0f), Vector3.one, false);
            }
    }

    // =====================================================================================================  B - loading dock

    static void DressDock(Transform g)
    {
        _rnd = new System.Random(202);
        float y = DockH;
        // the wreck around x135: scorch, smashed crates, planks, spilled sacks, tools, a toppled tool cart
        var scorch = new MB(4f); scorch.Disk(new Vector3(132f, y + 0.012f, 34.2f), 3.2f, 20, 0.35f, _rnd);
        Visual(g, "Scorch", scorch, _scorch, "JB_DockScorch");
        PlaceOn(P_OpenCrate, g, new Vector3(127.5f, y, 32.4f), Quaternion.Euler(0f, 20f, 0f), Vector3.one * 1.4f, true);
        PlaceOn(P_OpenCrate, g, new Vector3(134.8f, y, 35.8f), Quaternion.Euler(0f, 0f, 75f), Vector3.one * 1.4f, true);
        PlaceOn(P_BigBox, g, new Vector3(136.4f, y, 32.2f), Quaternion.Euler(0f, 40f, 0f), Vector3.one * 0.85f, true);
        for (int i = 0; i < 9; i++)
            PlaceOn(P_Planks[i % P_Planks.Length], g, new Vector3(R(126f, 137f), y + 0.01f, R(31.6f, 36.9f)), Quaternion.Euler(0f, R(0f, 360f), 0f), Vector3.one * 0.6f, false);
        for (int i = 0; i < 6; i++)
            PlaceOn(P_Sack, g, new Vector3(R(128f, 136f), y, R(32f, 36.5f)), Quaternion.Euler(i % 2 == 0 ? 80f : 0f, R(0f, 360f), 0f), Vector3.one, false);
        for (int i = 0; i < 10; i++)
            PlaceOn(P_Tools[i % P_Tools.Length], g, new Vector3(R(125.6f, 137f), y + 0.005f, R(31.6f, 36.9f)), Quaternion.Euler(0f, R(0f, 360f), 0f), Vector3.one, false);
        PlaceOn(P_ToolCart, g, new Vector3(126.4f, y, 35.2f), Quaternion.Euler(0f, 70f, 90f), Vector3.one, true);
        PlaceOn(P_Wheel, g, new Vector3(136.8f, y, 34.4f), Quaternion.Euler(90f, R(0f, 360f), 0f), Vector3.one, false);

        // a rope cordon around the wreck
        var posts = new MB(1f); var rope = new MB(1f);
        Vector3[] corners = { new Vector3(125f, 0f, 31.2f), new Vector3(137.6f, 0f, 31.2f), new Vector3(137.6f, 0f, 37.2f), new Vector3(125f, 0f, 37.2f) };
        for (int i = 0; i < 4; i++)
        {
            Vector3 a = corners[i], b = corners[(i + 1) % 4];
            int n = Mathf.CeilToInt(Vector3.Distance(a, b) / 3.5f);
            for (int k = 0; k < n; k++)
            {
                Vector3 p = Vector3.Lerp(a, b, k / (float)n);
                posts.Box(new Vector3(p.x, y + 0.5f, p.z), new Vector3(0.09f, 1f, 0.09f));
            }
            Vector3 mid = (a + b) * 0.5f; Vector3 d = b - a;
            rope.Box(new Vector3(mid.x, y + 0.9f, mid.z), new Vector3(Mathf.Abs(d.x) + 0.03f, 0.025f, Mathf.Abs(d.z) + 0.03f));
        }
        Visual(g, "Cordon Posts", posts, _darkWood, "JB_DockCordonPosts");
        Visual(g, "Cordon Rope", rope, _rope, "JB_DockCordonRope");
        var cordon = Group(g, "Cordon Colliders");
        AddBoxAt(cordon, new Vector3(131.3f, y + 0.6f, 31.2f), new Vector3(12.6f, 1.2f, 0.2f));
        AddBoxAt(cordon, new Vector3(131.3f, y + 0.6f, 37.2f), new Vector3(12.6f, 1.2f, 0.2f));
        AddBoxAt(cordon, new Vector3(125f, y + 0.6f, 34.2f), new Vector3(0.2f, 1.2f, 6f));
        AddBoxAt(cordon, new Vector3(137.6f, y + 0.6f, 34.2f), new Vector3(0.2f, 1.2f, 6f));

        // the untouched end of the dock: goods waiting for the train
        Stack(g, new Vector3(103f, y, 32f), 3, 2);
        Stack(g, new Vector3(111f, y, 31.5f), 2, 2);
        PlaceOn(P_FabricBox, g, new Vector3(107f, y, 35.5f), Quaternion.Euler(0f, 15f, 0f), Vector3.one, true);
        foreach (var p in new[] { new Vector3(118f, y, 31f), new Vector3(119f, y, 31.4f), new Vector3(118.5f, y, 32.2f) })
            PlaceOn(P_Barrel, g, p, Quaternion.Euler(0f, R(0f, 360f), 0f), Vector3.one, true);
        PlaceOn(P_Cart, g, new Vector3(150f, y, 31.5f), Quaternion.Euler(0f, 180f, 0f), Vector3.one, true);
        Stack(g, new Vector3(157f, y, 32f), 2, 2);

        // the water tower east of the dock, by Track 1
        var tank = new MB(2f); var ironw = new MB(1.5f); var top = new MB(2f);
        Vector3 c = new Vector3(172f, 0f, 31f);
        foreach (var o in new[] { new Vector3(-1.9f, 0f, -1.9f), new Vector3(1.9f, 0f, -1.9f), new Vector3(1.9f, 0f, 1.9f), new Vector3(-1.9f, 0f, 1.9f) })
        {
            ironw.Box(c + o + Vector3.up * 4f, new Vector3(0.3f, 8f, 0.3f));
        }
        ironw.Box(c + Vector3.up * 3.5f, new Vector3(4.1f, 0.18f, 0.18f));
        ironw.Box(c + Vector3.up * 3.5f, new Vector3(0.18f, 0.18f, 4.1f));
        ironw.Box(c + Vector3.up * 8f, new Vector3(4.4f, 0.25f, 4.4f));
        tank.Cylinder(c + Vector3.up * 8.1f, 2.6f, 3.6f, 20);
        foreach (float h in new[] { 8.6f, 9.9f, 11.2f }) ironw.Cylinder(c + Vector3.up * h, 2.66f, 0.12f, 20);
        top.Cone(c + Vector3.up * 11.7f, 2.95f, 1.5f, 20);
        ironw.OBox(c + new Vector3(0f, 9f, 4.1f), new Vector3(0.35f, 0.35f, 3.2f), Quaternion.Euler(-28f, 0f, 0f));   // the spout to the tender
        var tankGo = Visual(g, "Water Tower Tank", tank, _darkWood, "JB_WaterTank");
        Visual(g, "Water Tower Iron", ironw, _iron, "JB_WaterTowerIron");
        Visual(g, "Water Tower Roof", top, _roof, "JB_WaterTowerRoof");
        AddBoxAt(g, c + Vector3.up * 4f, new Vector3(4.2f, 8f, 4.2f));
        tankGo.transform.SetAsLastSibling();
    }

    // =====================================================================================================  C - security post

    static void DressSecurityPost(Transform g)
    {
        _rnd = new System.Random(303);
        // sawhorse barricades across the closed east gate, and two more on the way to it
        var gateHorses = new MB(1.2f); var horses = new MB(1.2f);
        foreach (float z in new[] { 71.6f, 74.6f, 77.6f }) Sawhorse(gateHorses, new Vector3(196.3f, 0f, z), 90f);
        Sawhorse(horses, new Vector3(188f, 0f, 66.5f), 20f);
        Sawhorse(horses, new Vector3(190.5f, 0f, 81f), -25f);
        Visual(g, "Barricades", horses, _planks, "JB_Barricades");
        var gateBar = Visual(g, "Gate Barricades", gateHorses, _planks, "JB_GateBarricades");
        AddBoxAt(gateBar.transform, new Vector3(196.3f, 0.6f, 74.6f), new Vector3(0.6f, 1.2f, 9.5f));
        OpensAtStage5(g, "Quest - Barricades Cleared (stage 5)", gateBar);
        AddBoxAt(g, new Vector3(188f, 0.6f, 66.5f), new Vector3(2.4f, 1.2f, 0.8f));

        // the wounded: a canvas lean-to with cots west of the guardhouse
        var frame = new MB(1f); var canvas = new MB(2f);
        float x0 = 158.6f, x1 = 164f, z0 = 75f, z1 = 81.5f;
        foreach (var p in new[] { new Vector3(x0, 0f, z0), new Vector3(x1, 0f, z0), new Vector3(x0, 0f, z1), new Vector3(x1, 0f, z1) })
            frame.Box(p + Vector3.up * (p.x < 160f ? 1.1f : 1.35f), new Vector3(0.12f, p.x < 160f ? 2.2f : 2.7f, 0.12f));
        canvas.OBox(new Vector3((x0 + x1) * 0.5f, 2.55f, (z0 + z1) * 0.5f), new Vector3(x1 - x0 + 0.6f, 0.03f, z1 - z0 + 0.4f), Quaternion.Euler(0f, 0f, 5.5f));
        foreach (float z in new[] { 76.3f, 78.3f, 80.3f })
        {
            frame.Box(new Vector3(161.3f, 0.5f, z - 0.38f), new Vector3(2f, 0.06f, 0.06f));
            frame.Box(new Vector3(161.3f, 0.5f, z + 0.38f), new Vector3(2f, 0.06f, 0.06f));
            foreach (float dx in new[] { -0.95f, 0.95f }) foreach (float dz in new[] { -0.36f, 0.36f })
                frame.Box(new Vector3(161.3f + dx, 0.25f, z + dz), new Vector3(0.05f, 0.5f, 0.05f));
            canvas.Box(new Vector3(161.3f, 0.53f, z), new Vector3(1.95f, 0.04f, 0.74f));
        }
        canvas.Box(new Vector3(161f, 0.6f, 80.3f), new Vector3(1.3f, 0.08f, 0.7f));   // a blanket over the empty one
        Visual(g, "Lean-to Frame and Cots", frame, _darkWood, "JB_LeanToFrame");
        Visual(g, "Lean-to Canvas", canvas, _canvas, "JB_LeanToCanvas");
        AddBoxAt(g, new Vector3(161.3f, 0.4f, 78.3f), new Vector3(2.2f, 0.8f, 5f));

        // the fire barrel, a table outside the guardhouse, supplies
        var barrel = PlaceOn(P_Barrel, g, new Vector3(181f, 0.04f, 70f), Quaternion.identity, Vector3.one, true);
        if (barrel != null)
        {
            var fire = Place(P_Fire, g, new Vector3(181f, 1.0f, 70f), 0f, Vector3.one * 0.55f);
            if (fire != null) { fire.isStatic = false; fire.name = "Barrel Fire"; }
            AddLamp(g, g.TransformPoint(new Vector3(181f, 1.6f, 70f)), new Color(1f, 0.55f, 0.25f), 8f, 8f);
        }
        PlaceOn(P_Table, g, new Vector3(177.5f, 0.04f, 71.8f), Quaternion.Euler(0f, 5f, 0f), Vector3.one, true);
        PlaceOn(P_Chair, g, new Vector3(176.5f, 0.04f, 70.8f), Quaternion.Euler(0f, 160f, 0f), Vector3.one, false);
        PlaceOn(P_Chair, g, new Vector3(178.8f, 0.04f, 70.9f), Quaternion.Euler(0f, 215f, 0f), Vector3.one, false);
        PlaceOn(P_Lantern, g, new Vector3(177.2f, 0.95f, 71.9f), Quaternion.identity, Vector3.one * 0.45f, false);
        Stack(g, new Vector3(166f, 0.04f, 72.8f), 2, 1);
        PlaceOn(P_WoodPile, g, new Vector3(184f, 0.04f, 80.8f), Quaternion.identity, Vector3.one * 0.6f, true);
        PlaceOn(P_Rope, g, new Vector3(179.3f, 0.95f, 72.2f), Quaternion.identity, Vector3.one, false);
    }

    static void Sawhorse(MB mb, Vector3 c, float rotY)
    {
        Quaternion q = Quaternion.Euler(0f, rotY, 0f);
        mb.OBox(c + q * new Vector3(0f, 1.0f, 0f), new Vector3(2.4f, 0.16f, 0.06f), q);
        mb.OBox(c + q * new Vector3(0f, 0.62f, 0f), new Vector3(2.2f, 0.12f, 0.05f), q);
        foreach (float x in new[] { -0.95f, 0.95f })
            foreach (float s in new[] { -1f, 1f })
                mb.OBox(c + q * new Vector3(x, 0.5f, s * 0.13f), new Vector3(0.07f, 1.05f, 0.07f), q * Quaternion.Euler(s * 15f, 0f, 0f));
    }

    // =====================================================================================================  yard

    static void DressYard(Transform g)
    {
        _rnd = new System.Random(404);
        float y = PlatformH;
        // passenger platform: lamps, benches, luggage and goods by the train doors
        foreach (float x in new[] { 6f, 72f, 84f }) PlaceOn(P_StreetLamp, g, new Vector3(x, y, 30.3f), Quaternion.Euler(0f, 180f, 0f), Vector3.one, true);
        foreach (float x in new[] { 22f, 34f, 46f }) PlaceOn(P_Bench, g, new Vector3(x, y, 30.4f), Quaternion.Euler(0f, 90f, 0f), Vector3.one, true);
        Stack(g, new Vector3(62f, y, 35.6f), 2, 1);
        PlaceOn(P_FabricBox, g, new Vector3(66.5f, y, 35.4f), Quaternion.Euler(0f, -10f, 0f), Vector3.one * 0.85f, true);
        PlaceOn(P_Cart, g, new Vector3(71f, y, 34.5f), Quaternion.Euler(0f, 90f, 0f), Vector3.one, true);
        for (int i = 0; i < 4; i++) PlaceOn(P_Sack, g, new Vector3(R(58f, 60.5f), y, R(35f, 36.6f)), Quaternion.Euler(0f, R(0f, 360f), 0f), Vector3.one, false);

        // island platform
        foreach (float x in new[] { 60f, 80f, 112f, 130f }) PlaceOn(P_StreetLamp, g, new Vector3(x, y, 51.5f), Quaternion.Euler(0f, 90f, 0f), Vector3.one, true);
        Stack(g, new Vector3(70f, y, 51.5f), 2, 2);
        Stack(g, new Vector3(121f, y, 52f), 3, 1);
        foreach (var p in new[] { new Vector3(102f, y, 50f), new Vector3(103f, y, 50.5f) })
            PlaceOn(P_Barrel, g, p, Quaternion.Euler(0f, R(0f, 360f), 0f), Vector3.one, true);

        // apron: carts and barrels, lamps
        foreach (float x in new[] { 40f, 125f, 155f }) PlaceOn(P_StreetLamp, g, new Vector3(x, 0.04f, 66.6f), Quaternion.identity, Vector3.one, true);
        PlaceOn(P_Cart, g, new Vector3(131f, 0.04f, 70.5f), Quaternion.Euler(0f, 100f, 0f), Vector3.one, true);
        Stack(g, new Vector3(118f, 0.04f, 72.4f), 2, 1);
        foreach (var p in new[] { new Vector3(148f, 0.04f, 72.8f), new Vector3(149f, 0.04f, 73.2f), new Vector3(148.4f, 0.04f, 73.9f) })
            PlaceOn(P_Barrel, g, p, Quaternion.Euler(0f, R(0f, 360f), 0f), Vector3.one, true);
        PlaceOn(P_WoodPile, g, new Vector3(52f, 0.04f, 72.5f), Quaternion.identity, Vector3.one * 0.7f, true);

        // telegraph poles: along the north wall, then out along the old service road beyond the east gate
        foreach (float x in new[] { 15f, 40f, 125f, 150f, 175f }) Place(P_Pole, g, new Vector3(x, 0f, 108f), 0f, Vector3.one);
        foreach (float x in new[] { 212f, 236f, 260f }) Place(P_Pole, g, new Vector3(x, 0f, 82f), 0f, Vector3.one);

        // puddles on the apron and the yard
        var pud = new MB(3f);
        for (int i = 0; i < 16; i++)
        {
            Vector3 p = i < 11 ? new Vector3(R(42f, 190f), 0.015f, R(66.6f, 73.6f)) : new Vector3(R(160f, 192f), 0.015f, R(65f, 70f));
            pud.Disk(p, R(0.7f, 2.1f), 14, 0.3f, _rnd);
        }
        for (int i = 0; i < 6; i++) pud.Disk(new Vector3(R(-30f, 200f), 0.012f, R(5f, 14f)), R(1f, 2.5f), 14, 0.3f, _rnd);
        Visual(g, "Puddles", pud, _puddle, "JB_Puddles");
    }

    // =====================================================================================================  smoke and steam

    static void BuildSmoke(Transform g)
    {
        foreach (Vector3 p in new[] { new Vector3(70f, 0f, 140f), new Vector3(100f, 0f, 138f), new Vector3(175f, 0f, 135f), new Vector3(250f, 0f, 95f), new Vector3(-30f, 0f, 130f), new Vector3(130f, 0f, -22f) })
            Smoke(g, "Chimney Smoke", p + Vector3.up * 32.8f, new Color(0.3f, 0.29f, 0.28f, 0.6f), 11f, 2f, 3.5f, 9f, 3.5f, 1.2f);
        // the train: steam from the engine and low puffs from under it
        Transform col = g.parent.Find("The Train (placeholder)/Train Collider");
        float half = col != null ? col.GetComponent<BoxCollider>().size.x * 0.5f : 12f;
        Smoke(g, "Train Steam (stack)", new Vector3(30f + half - 3f, 5f, TrackZ[0]), new Color(0.92f, 0.92f, 0.94f, 0.55f), 4.5f, 2.5f, 1.2f, 4.5f, 7f, 0.6f);
        Smoke(g, "Train Steam (low)", new Vector3(30f + half - 5f, 0.6f, TrackZ[0] - 1.4f), new Color(0.95f, 0.95f, 0.96f, 0.4f), 2.5f, 0.8f, 0.8f, 2.6f, 5f, 0.4f);
        // the wreck on the dock still smoulders
        Smoke(g, "Wreck Smoulder", new Vector3(132f, DockH + 0.3f, 34.2f), new Color(0.2f, 0.2f, 0.2f, 0.32f), 6f, 1f, 0.8f, 3f, 1.4f, 0.6f);
    }

    static void Smoke(Transform g, string name, Vector3 localPos, Color col, float life, float speed, float size0, float size1, float rate, float radius)
    {
        var go = new GameObject(name);
        go.transform.SetParent(g, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.duration = 5f; main.loop = true; main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.8f, life * 1.1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.7f, speed * 1.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(size0 * 0.8f, size0 * 1.3f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = col;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = Mathf.CeilToInt(rate * life * 1.4f);
        main.gravityModifier = -0.02f;
        var em = ps.emission; em.rateOverTime = rate;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 10f; sh.radius = radius;
        var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0.9f, 1.6f); vel.y = new ParticleSystem.MinMaxCurve(0f, 0f); vel.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
        var sz = ps.sizeOverLifetime; sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, size1 / Mathf.Max(0.01f, size0))));
        var co = ps.colorOverLifetime; co.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                     new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
        co.color = grad;
        var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
                var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = _smoke; r.sortMode = ParticleSystemSortMode.Distance; r.maxParticleSize = 4f;
        r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
    }

    static Material SmokeMaterial()
    {
        string path = ArtDir + "/Materials/JB_Smoke.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;   // made once: yours to tweak
        m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(m, path);
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Hovl Studio/Magic effects pack/Textures/SmokeFree1.png");
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f); m.renderQueue = (int)RenderQueue.Transparent;
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        EditorUtility.SetDirty(m);
        return m;
    }

    // =====================================================================================================  people

    static void BuildPeople(Transform g)
    {
        float y = PlatformH;
        // the platform: the Supervisor waits at the head of the platform by the office (talks come with the quest)
        var sup = Npc(g, "JB_Clerk", "Supervisor (name to be decided)", new Vector3(27f, y, 31.6f), 20f);
        Talk(sup, 2.4f,
             QE(2, 2, "Supervisor - Arrival", QuestDialogue.Action.CompleteObjective, "meet_supervisor"),
             QE(3, 3, "Supervisor - Investigating"),
             QE(4, 4, "Supervisor - Report", QuestDialogue.Action.CompleteObjective, "report_supervisor", _intel),
             QE(5, 999, "Supervisor - The Road East"));
        // the party got off the train with Ivar and waits by the supervisor (they talk about the investigation)
        Talk(Party(g, "Mads", new Vector3(26.2f, y, 33.7f), 150f), 2f,
             QE(2, 2, "Mads - Station"), QE(3, 3, "Mads - Investigation"), QE(4, 4, "Mads - Report"), QE(5, 999, "Mads - East"));
        Talk(Party(g, "Ingrid", new Vector3(28.8f, y, 34.4f), 215f), 2f, QE(2, 999, "Ingrid - Jernborough"));
        Talk(Party(g, "Gunnar", new Vector3(24.6f, y, 31.6f), 75f), 2f, QE(2, 999, "Gunnar - Jernborough"));
        Npc(g, "JB_Soldier", "Platform Guard", new Vector3(41f, y, 36.4f), 200f);
        Npc(g, "JB_Guard", "Platform Guard 2", new Vector3(78f, y, 31.4f), 250f);
        Npc(g, "JB_DockWorker", "Porter", new Vector3(60.5f, y, 34.2f), 70f);
        // the dock: workers looking at the wreck, one carrying on
        Npc(g, "JB_Worker1", "Dock Worker (wreck)", new Vector3(122.6f, y, 33.6f), 95f);
        Npc(g, "JB_Worker2", "Dock Worker (wreck 2)", new Vector3(143.5f, y, 34f), 260f);
        Npc(g, "JB_Labourer", "Dock Worker", new Vector3(108.5f, y, 34.5f), 200f);
        // island platform
        Npc(g, "JB_Worker3", "Island Worker", new Vector3(118f, y, 50.6f), 300f);
        Npc(g, "JB_OldWorker", "Island Foreman", new Vector3(73.5f, y, 50.2f), 150f);
        // the warehouse: guards at the forced doorway, the storekeeper inside by the empty racks
        Npc(g, "JB_Guard", "Warehouse Guard", new Vector3(82.6f, 0.04f, 72.4f), 180f);
        Npc(g, "JB_Soldier", "Warehouse Guard 2", new Vector3(89.4f, 0.04f, 72.4f), 165f);
        Npc(g, "JB_WorkerOld", "Storekeeper", new Vector3(82f, 0.06f, 99.8f - 2.4f), 10f);
        // the apron
        Npc(g, "JB_Labourer", "Carter", new Vector3(128.8f, 0.04f, 69.3f), 80f);
        // the security post
        Talk(Npc(g, "JB_IronGuard", "Gate Guard", new Vector3(194.2f, 0.04f, 73f), 270f), 2.2f,
             QE(-1, 4, "Gate Guard - Closed"), QE(5, 999, "Gate Guard - Open"));
        Talk(Npc(g, "JB_Guard", "Gate Guard 2", new Vector3(194.2f, 0.04f, 76.6f), 250f), 2.2f,
             QE(-1, 4, "Gate Guard - Closed"), QE(5, 999, "Gate Guard - Open"));
        // the guard who fought them (section C of the investigation)
        Talk(Npc(g, "JB_Soldier", "Post Sergeant", new Vector3(179.5f, 0.04f, 70.6f), 220f), 2.4f,
             QE(3, 3, "Guard - Security Post", QuestDialogue.Action.CompleteObjective, "talk_guards"),
             QE(3, 999, "Guard - Security Post (Again)"));
        Npc(g, "JB_Clerk", "Medic", new Vector3(162.8f, 0.04f, 77.3f), 270f);
        var w = Npc(g, "JB_Guard", "Wounded Guard", new Vector3(162.15f, 0.66f, 78.3f), 0f);
        if (w != null) w.transform.localRotation = Quaternion.Euler(-90f, 90f, 0f);
    }

    static GameObject Party(Transform g, string who, Vector3 pos, float rotY)
    {
        string path = "Assets/Prefabs/Player/World/" + who + ".prefab";
        var go = Place(path, g, pos, rotY, Vector3.one);
        if (go == null) return null;
        go.transform.localScale = AssetDatabase.LoadAssetAtPath<GameObject>(path).transform.localScale;
        go.name = who;   // DialogueFacing finds the speaker by this name
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
        var cc = go.AddComponent<CapsuleCollider>(); float s = go.transform.localScale.y;
        cc.height = 1.8f / s; cc.radius = 0.3f / s; cc.center = new Vector3(0f, 0.9f / s, 0f);
        return go;
    }

    static GameObject Npc(Transform g, string prefab, string name, Vector3 pos, float rotY)
    {
        var go = Place(NpcDir + prefab + ".prefab", g, pos, rotY, Vector3.one);
        if (go == null) return null;
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(NpcDir + prefab + ".prefab");
        go.transform.localScale = src.transform.localScale;
        go.name = name;
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
        return go;
    }

    // =====================================================================================================  helpers

    /// <summary>Places a prefab so its renderers' bottom sits at pos.y and their centre is at pos.xz (pivots differ per pack).</summary>
    static GameObject PlaceOn(string path, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, bool collide)
    {
        var go = Place(path, parent, pos, 0f, scale);
        if (go == null) return null;
        go.transform.localRotation = rot;
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return go;
        Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        Vector3 want = parent.TransformPoint(pos);
        go.transform.position += new Vector3(want.x - b.center.x, want.y - b.min.y, want.z - b.center.z);
        if (collide && go.GetComponentInChildren<Collider>() == null && b.size.y > 0.3f)
        {
            var c = go.AddComponent<BoxCollider>();
            c.center = go.transform.InverseTransformPoint(b.center + new Vector3(want.x - b.center.x, want.y - b.min.y, want.z - b.center.z));
            Vector3 s = go.transform.InverseTransformVector(b.size);
            c.size = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
        }
        return go;
    }

    /// <summary>Places a prefab so its renderers' top is at pos.y (hanging things).</summary>
    static GameObject PlaceHang(string path, Transform parent, Vector3 pos, float rotY, Vector3 scale)
    {
        var go = Place(path, parent, pos, rotY, scale);
        if (go == null) return null;
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return go;
        Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        Vector3 want = parent.TransformPoint(pos);
        go.transform.position += new Vector3(want.x - b.center.x, want.y - b.max.y, want.z - b.center.z);
        return go;
    }

    static void AddLamp(Transform parent, Vector3 worldPos, Color col, float range, float intensity)
    {
        var go = new GameObject("Lamp Light");
        go.transform.SetParent(parent, true);
        go.transform.position = worldPos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point; l.color = col; l.range = range; l.intensity = intensity; l.shadows = LightShadows.None;
    }

    partial class MB
    {
        /// <summary>An oriented box.</summary>
        public void OBox(Vector3 c, Vector3 s, Quaternion q)
        {
            Vector3 h = s * 0.5f;
            Vector3 P(float x, float y, float z) => c + q * new Vector3(x * h.x, y * h.y, z * h.z);
            Quad(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), q * Vector3.up);
            Quad(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), q * Vector3.down);
            Quad(P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1), q * Vector3.back);
            Quad(P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1), q * Vector3.forward);
            Quad(P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1), q * Vector3.left);
            Quad(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), q * Vector3.right);
        }

        /// <summary>An upright cylinder standing on c (sides and caps).</summary>
        public void Cylinder(Vector3 c, float radius, float height, int seg)
        {
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 b0 = c + d0 * radius, b1 = c + d1 * radius, t0 = b0 + Vector3.up * height, t1 = b1 + Vector3.up * height;
                int k = v.Count;
                v.Add(b0); v.Add(t0); v.Add(t1); v.Add(b1);
                n.Add(d0); n.Add(d0); n.Add(d1); n.Add(d1);
                float u0 = a0 * radius / _tile, u1 = a1 * radius / _tile;
                uv.Add(new Vector2(u0, 0f)); uv.Add(new Vector2(u0, height / _tile)); uv.Add(new Vector2(u1, height / _tile)); uv.Add(new Vector2(u1, 0f));
                t.Add(k); t.Add(k + 1); t.Add(k + 2); t.Add(k); t.Add(k + 2); t.Add(k + 3);
                Tri(c + Vector3.up * height, t1, t0, Vector3.up);
                Tri(c, b0, b1, Vector3.down);
            }
        }

        /// <summary>A cone (roof) with its base circle at c.</summary>
        public void Cone(Vector3 c, float radius, float height, int seg)
        {
            Vector3 apex = c + Vector3.up * height;
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                Vector3 b0 = c + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * radius, b1 = c + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * radius;
                Vector3 nn = Vector3.Cross(b0 - apex, b1 - apex).normalized; if (nn.y < 0) nn = -nn;
                Tri(apex, b1, b0, nn);
                Tri(c, b0, b1, Vector3.down);
            }
        }

        /// <summary>A flat irregular disk (puddles, scorch marks).</summary>
        public void Disk(Vector3 c, float radius, int seg, float jitter, System.Random rnd)
        {
            var pts = new Vector3[seg];
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                float r = radius * (1f - jitter * 0.5f + (float)rnd.NextDouble() * jitter);
                pts[i] = c + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r * 0.75f);
            }
            for (int i = 0; i < seg; i++) Tri(c, pts[(i + 1) % seg], pts[i], Vector3.up);
        }

        void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
        {
            // winding: make the face point along 'normal'
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f) { Vector3 tmp = b; b = c; c = tmp; }
            int k = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            for (int i = 0; i < 3; i++) n.Add(normal);
            Vector3 an = new Vector3(Mathf.Abs(normal.x), Mathf.Abs(normal.y), Mathf.Abs(normal.z));
            foreach (Vector3 p in new[] { a, b, c })
                uv.Add((an.y >= an.x && an.y >= an.z ? new Vector2(p.x, p.z) : an.x >= an.z ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y)) / _tile);
            t.Add(k); t.Add(k + 1); t.Add(k + 2);
        }
    }
}
