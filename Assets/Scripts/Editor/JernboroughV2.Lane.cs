// Jernborough v2 - 3. Railwaymen's Lane (exterior): the workers' alley behind the yard wall, half-timber houses (the
// Workers District kit), wet cobbles, lanterns and washing lines across the street; the guard house yard where the
// wounded guard lies (south), the cooper's yard with Voss's lodging (north), and at the east end the palisade with
// its gate onto the old service road. The rebel lookout waits on the palisade walk once the case is solved.
// Local metres from (6000, 0, 7000): the street runs east along z 0 from the yard gate (x -2) to the palisade (x 86).
// Density: MEDIUM in the street (facades, doors, stalls, people), HIGH in the two courtyards.
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static partial class JernboroughBuilder
{
    const float LnPal = 86f;   // the palisade line

    static float V2LaneHeight(float x, float z)
    {
        float n = Mathf.PerlinNoise(x * 0.014f + 3f, z * 0.014f + 11f);
        float az = Mathf.Abs(z);
        float h = 85f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(34f, 120f, az)) * (0.7f + 0.6f * n);
        h += 70f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-14f, -70f, x));                       // the yard side: a ridge behind the gate
        float keep = Inside(x, z, -8f, -26f, LnPal + 2f, 26f, 10f);
        float road = Inside(x, z, LnPal, -5f, 260f, 5f, 8f);                                            // the old service road east
        float r = Mathf.Lerp(h, (x - LnPal) * 0.03f, Mathf.Max(keep, road));
        return Mathf.Max(0f, r);
    }

    static float[] V2LanePaint(float x, float z, float h, float slope)
    {
        var w = new float[6];
        float n = Mathf.PerlinNoise(x * 0.1f, z * 0.1f);
        if (x > -6f && x < LnPal && Mathf.Abs(z) < 4.2f) { w[2] = 1f; w[0] = 0.15f * n; return w; }          // wet cobbles
        if (x > -8f && x < LnPal + 2f && Mathf.Abs(z) < 26f) { w[0] = 1f; w[1] = 0.4f * n; return w; }       // mud yards
        if (x >= LnPal && Mathf.Abs(z) < 4f) { w[0] = 1f; w[4] = 0.3f; return w; }                           // the old road
        if (slope > 38f) { w[4] = 1f; return w; }
        w[3] = 0.8f + n * 0.4f; w[0] = 0.25f; w[4] = Mathf.InverseLerp(22f, 40f, slope);
        return w;
    }

    static string V2Lane_Build(Scene scene, Transform gen, Transform logic)
    {
        Vector3 O = V2OLane;
        var log = new System.Text.StringBuilder();
        Transform land = Group(gen, "Land");
        Terrain terr = V2Terrain(scene, land, "JBV2_Lane_TerrainData", O, -110f, -170f, 380f, 340f, 10f, 140f, V2LaneHeight, V2LanePaint);
        int trees = V2Trees(terr, O, (x, z, h, s) =>
        {
            if (x > -10f && x < LnPal + 4f && Mathf.Abs(z) < 30f) return 0f;
            if (x >= LnPal && Mathf.Abs(z) < 6f) return 0f;
            return s > 42f ? 0.05f : 0.85f;
        }, 12000);
        Transform cliffs = Group(land, "Cliffs");
        int nc = 0;
        for (float x = -40f; x < 250f; x += 22f)
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 w = O + new Vector3(x + VR(-6f, 6f), 0f, s * VR(58f, 74f));
                float y = TerrainY(terr, w);
                V2Cliff(cliffs, "Cliff " + nc++, w, VR(0f, 360f), VR(2.4f, 3.2f), y - 8f, y + VR(18f, 34f), _v2Rnd.NextDouble() < 0.4);
            }
        log.Append($"terrain, {trees} trees, {nc} rocks; ");

        // --- the houses: two rows along the street, gaps for the courtyards
        Transform hs = Group(gen, "Houses");
        int seed = 500, nh = 0;
        foreach (var (x, w) in new[] { (3.5f, 6), (9.6f, 6), (16.9f, 9), (24.8f, 6), (31.7f, 9), (39.6f, 6), (46.5f, 9), (74.4f, 6), (80.2f, 6) })
        { WorkersDistrictBuilder.KitHouse(hs, "North House x" + x, new Vector2(O.x + x, O.z + 4.1f), 180f, w, 9, 2 + (seed % 2), w == 6 ? seed % 2 : 1, seed++, terr, true); nh++; }
        foreach (var (x, w) in new[] { (4.6f, 9), (12.4f, 6), (18.6f, 6), (26.2f, 9), (34f, 6), (56.6f, 9), (64.4f, 6), (70.6f, 6), (77.6f, 9) })
        { WorkersDistrictBuilder.KitHouse(hs, "South House x" + x, new Vector2(O.x + x, O.z - 4.1f), 0f, w, 9, 2 + (seed % 2), w == 6 ? seed % 2 : 1, seed++, terr, true); nh++; }
        // the guard house at the back of the south yard, the cooper's at the back of the north yard
        WorkersDistrictBuilder.KitHouse(hs, "Guard House", new Vector2(O.x + 45f, O.z - 19.5f), 0f, 9, 6, 2, 1, seed++, terr, true);
        WorkersDistrictBuilder.KitHouse(hs, "Cooper's House", new Vector2(O.x + 67.2f, O.z + 20.5f), 180f, 6, 6, 2, 0, seed++, terr, true);
        log.Append(nh + 2 + " houses; ");

        // --- the yard walls closing the two courtyards
        Transform yw = Group(gen, "Courtyard Walls");
        V2StoneWall(yw, "South Yard Wall W", new Vector3(37.4f, 0f, -4.6f), new Vector3(37.4f, 0f, -19f));
        V2StoneWall(yw, "South Yard Wall E", new Vector3(52.6f, 0f, -4.6f), new Vector3(52.6f, 0f, -19f));
        V2StoneWall(yw, "North Yard Wall W", new Vector3(50.4f, 0f, 4.6f), new Vector3(50.4f, 0f, 22f));
        V2StoneWall(yw, "North Yard Wall E", new Vector3(71.2f, 0f, 4.6f), new Vector3(71.2f, 0f, 22f));
        V2StoneWall(yw, "North Yard Wall Back", new Vector3(50.4f, 0f, 22f), new Vector3(63.8f, 0f, 22f));

        // --- the street: the gate back to the yard, lanterns, washing lines, signs, puddles, clutter
        Transform st = Group(gen, "Street (medium)");
        V2LaneYardGate(st);
        for (float x = 6f; x < LnPal - 4f; x += 12.5f)
            V2Lantern(st, "Lantern x" + x, new Vector3(x, 0f, ((int)(x / 12.5f) % 2 == 0 ? 3.2f : -3.2f)), (int)(x / 12.5f) % 2 == 0 ? 180f : 0f, 3.3f);
        foreach (float x in new[] { 12f, 28f, 42f, 60f, 76f }) V2Washing(st, x);
        for (int i = 0; i < 24; i++) V2Puddle(st, new Vector3(VR(0f, LnPal - 2f), 0f, VR(-3f, 3f)), VR(0.4f, 1.4f));
        foreach (var (x, z, r) in new[] { (8f, 3f, 180f), (21f, -3.1f, 0f), (36f, 3.1f, 180f), (58f, -3.1f, 0f), (73f, -3.1f, 0f) })
            V2Clutter(st, "Doorstep x" + x, new Vector3(x, 0f, z), r, 3, 0.9f);
        V2Stall(st, new Vector3(30f, 0f, -2.6f));
        foreach (var (x, z) in new[] { (14f, 3.5f), (44f, -3.5f), (68f, 3.5f) }) V2Sign(st, new Vector3(x, 3.6f, z), z > 0 ? 180f : 0f);

        // --- the south yard: the guard house, the wounded guard on a cot under a lean-to, the medic, a brazier
        Transform sy = Group(gen, "Guard House Yard (high)");
        var lean = new VP(sy, "Lean-to", new Vector3(45f, 0f, -13.4f));
        foreach (float x in new[] { 40.6f, 49.4f }) lean[_vDarkWood].Box(new Vector3(x, 1.4f, -11f), new Vector3(0.18f, 2.8f, 0.18f));
        lean[_vCanvas].SlopedSlab(new Vector3(45f, 3f, -13.2f), new Vector2(9.6f, 5f), 0.06f, -18f);
        lean.Done(0);
        var cot = new VP(sy, "Cot", new Vector3(44f, 0.4f, -14f));
        cot[_vDarkWood].Box(new Vector3(44f, 0.45f, -14f), new Vector3(2f, 0.08f, 0.8f));
        foreach (float x in new[] { 43.1f, 44.9f }) foreach (float z in new[] { -14.35f, -13.65f }) cot[_vDarkWood].Box(new Vector3(x, 0.22f, z), new Vector3(0.06f, 0.45f, 0.06f));
        cot[_vCanvas].Box(new Vector3(44f, 0.51f, -14f), new Vector3(1.9f, 0.04f, 0.76f));
        cot.Done(1);
        var wg = V2Npc(sy, "JB_Guard", "Wounded Guard", new Vector3(44f, 0.56f, -14f), 0f);
        if (wg != null) wg.transform.localRotation = Quaternion.Euler(-90f, 90f, 0f);
        var gt = QE(3, 3, "Guard - Wounded"); gt.clue = V2ClueAsset("guard_word"); gt.worldFlag = "clue:guard_word"; gt.flagMustBeSet = false;
        if (wg != null)
        {   // the talk zone stands upright beside the cot (the guard lies on his back)
            var tz = new GameObject("Talk - Wounded Guard"); tz.transform.SetParent(sy, false); tz.transform.localPosition = new Vector3(44f, 0f, -12.6f);
            var sc = tz.AddComponent<SphereCollider>(); sc.isTrigger = true; sc.radius = 2.4f; sc.center = new Vector3(0f, 1f, 0f);
            tz.AddComponent<NPCDialogueTrigger>();
            tz.AddComponent<QuestDialogue>().entries = new List<QuestDialogue.Entry> { gt, QE(3, 999, "Guard - Wounded (Again)") };
        }
        Talk(V2Npc(sy, "JB_WorkerWoman", "Medic", new Vector3(45.6f, 0f, -12.8f), 230f), 2f, QE(-1, 999, "Medic - Lane"));
        V2Npc(sy, "JB_Soldier", "Guard House Sentry", new Vector3(48.6f, 0f, -16.6f), 300f);
        V2Brazier(sy, new Vector3(41f, 0f, -8f));
        V2Clutter(sy, "Guard Yard Crates", new Vector3(50.6f, 0f, -9f), 90f, 5, 1.4f);
        Prop(sy, "SM_Rack", "FireWatchTower", new Vector3(39f, 0f, -16.4f), 90f, 1f, true);

        // --- the north yard: the cooper's barrels and Voss's lodging (a room you can walk into)
        Transform ny = Group(gen, "Cooper's Yard (high)");
        for (int i = 0; i < 9; i++)
            Prop(ny, i % 3 == 0 ? "SM_Barrel" : "SM_Barrel_01", i % 3 == 0 ? "FireWatchTower" : "MedievalLakesideTown", new Vector3(64f + (i % 3) * 1.1f, 0f, 8f + (i / 3) * 1.2f), VR(0f, 360f), 1f, true);
        Prop(ny, "SM_WoodPile_01", "FireWatchTower", new Vector3(69.4f, 0f, 12.6f), 90f, 1f, true);
        Prop(ny, "SM_WoodenWheel_01", "Abandoned Village", new Vector3(52.6f, 0f, 9f), 80f, 1f, true);
        V2VossRoom(ny, new Vector3(57f, 0f, 17.2f));
        V2Lantern(ny, "Cooper's Yard Lantern", new Vector3(60.5f, 0f, 9.5f), 30f, 3f);

        // --- the palisade and the gate onto the old service road; the lookout's walk
        Transform pal = Group(gen, "Palisade");
        V2Palisade(pal, logic);

        // --- people in the street
        Transform pp = Group(gen, "People");
        Talk(V2Npc(pp, "JB_Worker2", "Railwayman", new Vector3(19.4f, 0f, 2.4f), 200f), 2f, QE(-1, 999, "Lane Local - Evening"));
        V2Npc(pp, "JB_WorkerWoman", "Woman at the Door", new Vector3(9.8f, 0f, 3.4f), 180f);
        V2Npc(pp, "JB_Drifter", "Drifter", new Vector3(54f, 0f, -2.8f), 20f);
        V2Npc(pp, "JB_Worker3", "Railwayman 2", new Vector3(31f, 0f, -1.6f), 90f);

        // --- the case
        Transform cl = Group(gen, "Investigation");
        V2Clue(cl, "voss_room", new Vector3(57.8f, 0.7f, 18.6f), 1.8f);
        // the wagons' ruts carry on up the lane to the gate (Instinct footprints along them)
        var ruts = new VP(cl, "Wagon Ruts (lane)", new Vector3(40f, 0f, 0f));
        var tr = new VP(cl, "Instinct - Footprints (lane)", new Vector3(40f, 0f, 0f));
        for (float x = -1f; x < LnPal - 1f; x += 1.1f)
            foreach (float s in new[] { -0.72f, 0.72f })
                ruts[_vMud].Box(new Vector3(x + 0.55f, 0.025f, 0.8f + s + VR(-0.04f, 0.04f)), new Vector3(1.18f, 0.03f, 0.22f));
        for (float x = 0f; x < LnPal - 1f; x += 0.75f)
            tr[_vChalk].Box(new Vector3(x, 0.04f, 0.8f + (((int)(x / 0.75f)) % 2 == 0 ? 0.25f : -0.25f)), new Vector3(0.3f, 0.005f, 0.16f));
        ruts.Done(0).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        var tg = tr.Done(0);
        var fm = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Investigation/M_InstinctFootprint.mat");
        if (fm != null) tg.GetComponent<MeshRenderer>().sharedMaterial = fm;
        tg.AddComponent<InstinctTrace>().when = QC(3, 3);

        // --- logic
        V2District(logic, "RAILWAYMEN'S LANE", "RUA DOS FERROVIÁRIOS", "Jernborough", "Jernborough", false, false);
        V2Spawn(logic, "From Yard", new Vector3(1.6f, 0.05f, 0f), 90f);
        V2Lighting(scene, logic, false, true);
        V2Rain(logic, 1000f);
        V2Fence(logic, "Bounds", new[] { new Vector3(-3f, 0f, -4.5f), new Vector3(-3f, 0f, 4.5f), new Vector3(LnPal - 0.8f, 0f, 4.5f), new Vector3(LnPal - 0.8f, 0f, -4.5f) }, false);
        V2Fence(logic, "Bounds (courtyards)", new[] { new Vector3(37.2f, 0f, -4.4f), new Vector3(37.2f, 0f, -19.4f), new Vector3(52.8f, 0f, -19.4f), new Vector3(52.8f, 0f, -4.4f) }, false);
        V2Fence(logic, "Bounds (cooper)", new[] { new Vector3(50.2f, 0f, 4.4f), new Vector3(50.2f, 0f, 22.2f), new Vector3(71.4f, 0f, 22.2f), new Vector3(71.4f, 0f, 4.4f) }, false);
        V2Fence(logic, "Bounds (old road)", new[] { new Vector3(LnPal, 0f, -5f), new Vector3(140f, 0f, -5f), new Vector3(140f, 0f, 5f), new Vector3(LnPal, 0f, 5f) }, false);
        return log.ToString();
    }

    // =====================================================================================================  lane pieces

    static void V2StoneWall(Transform g, string name, Vector3 a, Vector3 b)
    {
        Vector3 d = b - a; float len = d.magnitude; Quaternion q = Quaternion.LookRotation(d / len);
        var p = new VP(g, name, (a + b) * 0.5f);
        p[_vStone].OBox((a + b) * 0.5f + Vector3.up * 1.2f, new Vector3(0.55f, 2.4f, len), q);
        p[_vGrime].OBox((a + b) * 0.5f + Vector3.up * 2.46f, new Vector3(0.7f, 0.14f, len + 0.1f), q);
        p.Done(1);
    }

    static void V2LaneYardGate(Transform g)
    {
        // the brick arch back into the station yard, the yard's glow beyond it
        var p = new VP(g, "Yard Gate Arch", new Vector3(-2.2f, 0f, 0f));
        foreach (float s in new[] { -1f, 1f }) p[_vBrick].Box(new Vector3(-2.2f, 2.6f, s * 3.1f), new Vector3(1.1f, 5.2f, 1f));
        for (int i = 0; i < 11; i++)
        {
            float a = Mathf.PI * (i + 0.5f) / 11f, r = 2.95f;
            p[_vStone].OBox(new Vector3(-2.2f, 3.4f + Mathf.Sin(a) * r, Mathf.Cos(a) * r), new Vector3(1.05f, 0.9f, 0.55f), Quaternion.Euler(-(a * Mathf.Rad2Deg - 90f), 0f, 0f));
        }
        p[_vBrick].Box(new Vector3(-2.2f, 6.4f, 0f), new Vector3(1f, 1.2f, 7.4f));
        p[_vBrickDark].Box(new Vector3(-2.2f, 1.6f, 9f), new Vector3(0.5f, 3.2f, 11f));
        p[_vBrickDark].Box(new Vector3(-2.2f, 1.6f, -9f), new Vector3(0.5f, 3.2f, 11f));
        p[_vLit].Box(new Vector3(-6f, 2.5f, 0f), new Vector3(0.1f, 5f, 5f));   // the lit yard beyond
        p.Done(1);
        V2Light(g, "Yard Glow", new Vector3(-3.5f, 3f, 0f), Warm, 9f, 2f);
        V2Door(g, "Door - Station Yard", new Vector3(-1.6f, 1.4f, 0f), new Vector3(1.8f, 2.8f, 5f), 0f, V2Station, "From Lane", "STATION YARD", "PÁTIO DA ESTAÇÃO");
    }

    static void V2Washing(Transform g, float x)
    {
        var p = new VP(g, "Washing Line x" + x, new Vector3(x, 5.4f, 0f));
        p[_vRope].OBox(new Vector3(x, 5.4f, 0f), new Vector3(0.02f, 0.02f, 8.4f), Quaternion.Euler(0f, VR(-8f, 8f), 0f));
        for (float z = -3.2f; z < 3.2f; z += VR(0.8f, 1.3f))
        {
            Material m = _v2Rnd.NextDouble() < 0.5 ? _vCanvas : _vPlaster;
            p[m].Box(new Vector3(x + VR(-0.05f, 0.05f), 5.4f - VR(0.35f, 0.6f) * 0.5f - 0.02f, z), new Vector3(0.02f, VR(0.45f, 0.8f), VR(0.4f, 0.75f)));
        }
        p.Done(0);
    }

    static void V2Stall(Transform g, Vector3 at)
    {
        var p = new VP(g, "Market Stall", at);
        p[_vDarkWood].Box(at + new Vector3(0f, 0.45f, 0f), new Vector3(2.4f, 0.9f, 0.9f));
        foreach (float x in new[] { -1.15f, 1.15f }) p[_vDarkWood].Box(at + new Vector3(x, 1.2f, -0.35f), new Vector3(0.08f, 2.4f, 0.08f));
        p[_vCanvas].SlopedSlab(at + new Vector3(0f, 2.35f, 0.1f), new Vector2(2.8f, 1.6f), 0.04f, 16f);
        p.Done(1);
        Prop(g, "SM_Box_fabric_2_01", "MedievalLakesideTown", at + new Vector3(-0.5f, 0.9f, 0f), 0f, 0.8f, false);
        Prop(g, "SM_Sack_02", "MedievalLakesideTown", at + new Vector3(0.6f, 0.9f, 0f), 30f, 0.7f, false);
        V2Light(g, "Stall Lamp", at + new Vector3(0f, 2f, 0.3f), Warm, 5f, 1.4f);
    }

    static void V2Sign(Transform g, Vector3 at, float rotY)
    {
        var q = Quaternion.Euler(0f, rotY, 0f);
        var p = new VP(g, "Hanging Sign", at);
        p[_vIron].OBox(at + q * new Vector3(0f, 0f, 0.55f), new Vector3(0.05f, 0.05f, 1.1f), q);
        p[_vDarkWood].OBox(at + q * new Vector3(0f, -0.4f, 0.75f), new Vector3(0.06f, 0.55f, 0.75f), q);
        p.Done(0);
    }

    static void V2VossRoom(Transform g, Vector3 c)
    {
        // a small timber room (walls 4.6 x 4.2 m), door to the south (the yard), a window, a cold stove, the bed, a packed bag
        float w = 4.6f, d = 4.2f, h = 2.7f;
        var p = new VP(g, "Voss's Lodging", c);
        float x0 = c.x - w * 0.5f, x1 = c.x + w * 0.5f, z0 = c.z - d * 0.5f, z1 = c.z + d * 0.5f;
        p[_vDarkWood].Box(new Vector3(c.x, h * 0.5f, z1), new Vector3(w, h, 0.15f));                                   // back
        p[_vDarkWood].Box(new Vector3(x0, h * 0.5f, c.z), new Vector3(0.15f, h, d));                                   // west
        p[_vDarkWood].Box(new Vector3(x1, h * 0.5f, c.z), new Vector3(0.15f, h, d));                                   // east
        p[_vDarkWood].Box(new Vector3(x0 + 0.9f, h * 0.5f, z0), new Vector3(1.8f, h, 0.15f));                          // front, west of the door
        p[_vDarkWood].Box(new Vector3(x1 - 1.3f, h * 0.5f, z0), new Vector3(2.6f, h, 0.15f));                          // front, east of the door
        p[_vDarkWood].Box(new Vector3(c.x - 0.4f, h - 0.3f, z0), new Vector3(1.2f, 0.6f, 0.15f));                      // over the door
        p[_vPlaster].Box(new Vector3(c.x, h * 0.5f, z1 - 0.09f), new Vector3(w - 0.3f, h - 0.1f, 0.02f));
        p[_vWin].Box(new Vector3(x1 - 1.3f, 1.6f, z0 - 0.08f), new Vector3(0.8f, 0.7f, 0.02f));
        p[_vPlanks].Box(new Vector3(c.x, 0.04f, c.z), new Vector3(w - 0.2f, 0.08f, d - 0.2f));
        p[_vSlate].SlopedSlab(new Vector3(c.x, h + 0.45f, c.z - 0.2f), new Vector2(w + 0.6f, d + 0.8f), 0.12f, -12f);
        p.Done(0);
        VCol(g, "Lodging Back", new Vector3(c.x, 1.3f, z1), new Vector3(w, 2.6f, 0.2f));
        VCol(g, "Lodging West", new Vector3(x0, 1.3f, c.z), new Vector3(0.2f, 2.6f, d));
        VCol(g, "Lodging East", new Vector3(x1, 1.3f, c.z), new Vector3(0.2f, 2.6f, d));
        VCol(g, "Lodging Front W", new Vector3(x0 + 0.9f, 1.3f, z0), new Vector3(1.8f, 2.6f, 0.2f));
        VCol(g, "Lodging Front E", new Vector3(x1 - 1.3f, 1.3f, z0), new Vector3(2.6f, 2.6f, 0.2f));
        Prop(g, "SM_bed", "FireWatchTower", new Vector3(c.x + 0.6f, 0.08f, z1 - 1.1f), 90f, 1f, true);
        Prop(g, "SM_Sack_01", "MedievalLakesideTown", new Vector3(x0 + 0.6f, 0.08f, z1 - 0.6f), 20f, 0.9f, false);
        Prop(g, "SM_WW2_WoodenChair_c1_LOD0", null, new Vector3(x0 + 0.8f, 0.08f, c.z), 90f, 1f, true);
        V2Stove(g, "Cold Stove", new Vector3(x1 - 0.6f, 0.08f, c.z - 0.6f), h, false);
        V2Decal(g, "Leaflet", new Vector3(c.x + 0.1f, 0.62f, z1 - 1.65f), Vector3.up, new Vector2(0.3f, 0.4f), _vPaper, 25f);
        V2Decal(g, "Chain Mark (leaflet)", new Vector3(c.x + 0.1f, 0.625f, z1 - 1.65f), Vector3.up, new Vector2(0.14f, 0.14f), _vChalk, 25f);
        V2Light(g, "Lodging Candle", new Vector3(c.x - 0.6f, 1.2f, c.z + 0.6f), Warm, 4f, 1f);
    }

    static void V2Palisade(Transform g, Transform logic)
    {
        // sharpened logs across the lane's end, a log gate in the middle, the walk behind at 2.6 m with a ladder
        var p = new VP(g, "Palisade Wall", new Vector3(LnPal, 0f, 0f));
        for (float z = -28f; z <= 28f; z += 0.42f)
        {
            if (Mathf.Abs(z) < 2.4f) continue;   // the gate
            float hgt = 4.6f + VR(-0.35f, 0.35f), r = VR(0.17f, 0.22f);
            var at = new Vector3(LnPal + VR(-0.05f, 0.05f), -0.5f, z);
            p[_vDarkWood].Cylinder(at, r, hgt, 7);
            p[_vDarkWood].Cone(at + Vector3.up * hgt, r, 0.5f, 7);
        }
        foreach (float y in new[] { 1.2f, 3.4f }) p[_vDarkWood].Box(new Vector3(LnPal - 0.3f, y, 0f), new Vector3(0.14f, 0.2f, 56f));
        // the walk and its posts, the ladder
        p[_vPlanks].Box(new Vector3(LnPal - 1.1f, 2.6f, 9f), new Vector3(1.4f, 0.1f, 14f));
        for (float z = 2.6f; z <= 15.5f; z += 2.6f) p[_vDarkWood].Box(new Vector3(LnPal - 1.7f, 1.3f, z), new Vector3(0.14f, 2.6f, 0.14f));
        for (int i = 0; i < 9; i++) p[_vDarkWood].Box(new Vector3(LnPal - 2f, 0.3f + i * 0.29f, 3.2f), new Vector3(0.05f, 0.05f, 0.6f));
        foreach (float z in new[] { 2.9f, 3.5f }) p[_vDarkWood].OBox(new Vector3(LnPal - 2.15f, 1.4f, z), new Vector3(0.06f, 2.9f, 0.06f), Quaternion.Euler(0f, 0f, -8f));
        // the gate posts and the lintel
        foreach (float z in new[] { -2.5f, 2.5f }) p[_vDarkWood].Cylinder(new Vector3(LnPal, -0.5f, z), 0.3f, 6f, 9);
        p[_vDarkWood].Box(new Vector3(LnPal, 5.2f, 0f), new Vector3(0.5f, 0.45f, 5.6f));
        p.Done(0);
        VCol(g, "Palisade Collider N", new Vector3(LnPal, 2f, 15.2f), new Vector3(0.8f, 4f, 25.6f));
        VCol(g, "Palisade Collider S", new Vector3(LnPal, 2f, -15.2f), new Vector3(0.8f, 4f, 25.6f));
        // the gate (closed until stage 5: then it is gone and the old road is open)
        var gate = new VP(g, "Palisade Gate (closed)", new Vector3(LnPal, 0f, 0f));
        for (float z = -2.2f; z <= 2.21f; z += 0.4f) gate[_vDarkWood].Cylinder(new Vector3(LnPal + 0.1f, 0f, z), 0.19f, 4.2f, 7);
        foreach (float y in new[] { 0.8f, 2.4f, 3.6f }) gate[_vIron].Box(new Vector3(LnPal - 0.12f, y, 0f), new Vector3(0.05f, 0.14f, 4.6f));
        gate[_vDarkWood].OBox(new Vector3(LnPal - 0.18f, 2.2f, 0f), new Vector3(0.1f, 0.18f, 5.4f), Quaternion.Euler(38f, 0f, 0f));
        var gateGo = gate.Done(1);
        V2Presence(logic, "Presence - Palisade gate opens (stage 5)", QC(5, 999), true, gateGo);
        V2Brazier(g, new Vector3(LnPal - 3f, 0f, -3.6f));
        V2Lantern(g, "Gate Lantern", new Vector3(LnPal - 1.2f, 0f, 3.2f), 270f, 3.6f);
        // the gate guard (the user's two talks)
        Talk(V2Npc(g, "JB_IronGuard", "Gate Guard", new Vector3(LnPal - 2.4f, 0f, -2f), 270f), 2.2f, QE(-1, 4, "Gate Guard - Closed"), QE(5, 999, "Gate Guard - Open"));
        V2Light(g, "Walk Lamp", new Vector3(LnPal - 1.4f, 4.4f, 8.6f), Warm, 6f, 1.2f);
    }
}
