// Jernborough v2 - 1. the station yard (exterior hub), after the user's first reference image: a coal hall with
// glowing furnace mouths, a conveyor up to the silos, a gantry crane over the coal sidings, a steel footbridge with
// pipes, the brick goods depot, a water tower, the river quay with a jib crane and a coal barge, pine-covered cliffs
// all round. The railway is the only way in: a tunnel portal in the west cliff, a stone viaduct over the gorge east.
//
// Local metres from (6000, 0, 6000), north = +Z, east = +X. Tracks run west-east: T1 z 0 (the train), T2 z 5,
// T3 z 14 and T4 z 19 (coal sidings). Platform south of T1, the station building behind it (door to the office),
// the river quay further south; the coal hall, silos and depot north of the tracks; the gate to Railwaymen's Lane
// in the north yard wall at x 112.
// Density: LOW by the tracks, the platform and the open apron; MEDIUM along the platform and the station front;
// HIGH at the coal hall, the silos, the crane sidings, the dock and the depot, where the clues are.
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static partial class JernboroughBuilder
{
    static readonly float[] V2TZ = { 0f, 5f, 14f, 19f };
    const float V2PH = 0.35f;                     // platform / dock height
    const float V2X0 = -176f, V2X1 = 236f;        // tunnel portal west .. tunnel portal east
    const float V2RiverZ = -50f, V2Quay = -37f, V2Water = -1.6f;
    const float V2WallZ = 66f;                    // the north yard wall
    static readonly Vector3 V2LaneGate = new Vector3(112f, 0f, V2WallZ);

    static readonly Vector2[] V2Gorge = { new Vector2(150f, -52f), new Vector2(176f, -34f), new Vector2(186f, 4f), new Vector2(190f, 60f), new Vector2(197f, 150f), new Vector2(205f, 260f) };

    static float DistPoly(Vector2 p, Vector2[] poly)
    {
        float best = float.MaxValue;
        for (int i = 0; i < poly.Length - 1; i++)
        {
            Vector2 a = poly[i], b = poly[i + 1], ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
        }
        return best;
    }

    static float V2StationHeight(float x, float z)
    {
        float ex = (x - 25f) / 215f, ez = (z - 10f) / 108f;
        float e = Mathf.Sqrt(ex * ex + ez * ez);
        float n1 = Mathf.PerlinNoise(x * 0.012f + 31f, z * 0.012f + 7f), n2 = Mathf.PerlinNoise(x * 0.045f, z * 0.045f);
        float h = 120f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.0f, 1.5f, e)) * (0.75f + 0.5f * n1)
                + 7f * Mathf.InverseLerp(0.8f, 1.05f, e) * n2;
        // the yard itself is flat; the track corridors run on into the two portals
        float yard = Inside(x, z, -168f, V2Quay + 0.5f, 166f, 100f, 10f);
        float west = Inside(x, z, -200f, -14f, -150f, 34f, 6f), east = Inside(x, z, 205f, -14f, 250f, 26f, 6f);
        float keep = Mathf.Max(yard, Mathf.Max(west, east));
        float lane = z > V2WallZ ? Mathf.Min(4f, (z - V2WallZ) * 0.08f) : 0f;   // north of the yard wall: the lane's houses on a gentle rise
        float r = Mathf.Lerp(h, lane, keep);
        // the rock the tunnels go into (the portal faces stand against it)
        float massif = 36f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-170f, -192f, x)) + 34f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(226f, 248f, x));
        if (Mathf.Abs(z - 2.5f) < 8f && (x < -178f || x > 232f)) massif = 0f;   // inside the tunnels
        if (massif > 0f) r = Mathf.Max(r, massif * (0.85f + 0.3f * n1));
        // the river along the quay (west of the gorge): its bed reaches right up to the quay wall
        float dr = Mathf.Abs(z - V2RiverZ);
        if (x < 162f && z < V2Quay - 0.2f)
        {
            float bank = z > V2RiverZ ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(11.5f, 13.2f, dr)) : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(10f, 18f, dr));
            float shore = z > V2RiverZ ? 0f : Mathf.Max(0.4f, r);
            float riverH = Mathf.Lerp(-3.6f, shore, bank);
            if (x > 150f) riverH = Mathf.Lerp(riverH, r, Mathf.InverseLerp(150f, 162f, x));
            r = z > V2RiverZ ? Mathf.Min(r, riverH) : riverH;
        }
        // the gorge east, crossed by the viaduct (the waterfall drops into it where the river ends)
        float dg = DistPoly(new Vector2(x, z), V2Gorge);
        if (dg < 30f && x > 146f) r = Mathf.Lerp(-24f + 2f * n2, r, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(8f, 30f, dg)));
        return r;
    }

    /// <summary>1 inside the rect, 0 beyond 'soft' metres outside it.</summary>
    static float Inside(float x, float z, float x0, float z0, float x1, float z1, float soft)
    {
        float dx = Mathf.Max(x0 - x, 0f, x - x1), dz = Mathf.Max(z0 - z, 0f, z - z1);
        return 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Sqrt(dx * dx + dz * dz) / soft));
    }

    static float[] V2StationPaint(float x, float z, float h, float slope)
    {
        var w = new float[6];
        float n = Mathf.PerlinNoise(x * 0.08f, z * 0.08f);
        bool yard = x > -170f && x < 170f && z > V2Quay - 1f && z < V2WallZ + 1f;
        if (yard)
        {
            float track = 0f;
            foreach (float tz in V2TZ) track = Mathf.Max(track, 1f - Mathf.InverseLerp(2.3f, 3.4f, Mathf.Abs(z - tz)));
            if (z > -3f && z < 22f) track = Mathf.Max(track, 0.55f);
            float cob = Mathf.Max(Inside(x, z, -120f, V2Quay, 150f, -10.5f, 2f), Mathf.Max(Inside(x, z, 0f, 23.5f, 165f, 36f, 2f), Inside(x, z, 104f, 36f, 120f, V2WallZ, 2f)));
            float coal = Mathf.Max(Inside(x, z, 58f, 21f, 104f, 34f, 4f) * (0.5f + n), Inside(x, z, 70f, 34f, 102f, 55f, 3f) * 0.8f);
            w[1] = track; w[2] = cob * (1f - track); w[5] = coal * (1f - track * 0.5f);
            w[0] = Mathf.Max(0.05f, 1f - w[1] - w[2] - w[5]) * (0.6f + n);
            return w;
        }
        if (h < -1f) { w[4] = 1f; w[0] = 0.5f; return w; }
        if (slope > 38f) { w[4] = 1f; return w; }
        w[3] = Mathf.InverseLerp(0.5f, 4f, h) * (0.7f + n * 0.6f);
        w[0] = 1f - Mathf.Clamp01(w[3]) + 0.1f;
        w[4] = Mathf.InverseLerp(22f, 40f, slope);
        return w;
    }

    // =====================================================================================================  build

    static string V2Station_Build(Scene scene, Transform gen, Transform logic)
    {
        var log = new System.Text.StringBuilder();
        Vector3 O = V2OStation;

        // --- ground, river, mountains
        Transform land = Group(gen, "Land");
        Terrain terr = V2Terrain(scene, land, "JBV2_Station_TerrainData", O, -330f, -260f, 680f, 540f, 30f, 170f, V2StationHeight, V2StationPaint);
        int trees = V2Trees(terr, O, (x, z, h, s) =>
        {
            if (x > -172f && x < 168f && z > V2Quay - 2f && z < V2WallZ + 30f) return 0f;   // the yard and the lane stay clear
            if (Mathf.Abs(z - 2.5f) < 16f) return 0f;                                           // the line out to both tunnels
            if (DistPoly(new Vector2(x, z), V2Gorge) < 11f || (h < 0.3f && z < -30f && x < 160f)) return 0f;
            if (s > 42f) return 0.05f;
            return h > 4f ? 0.8f : 0.35f;
        }, 26000);
        log.Append($"terrain + {trees} trees; ");
        V2River(land, "River", new[] { new Vector3(-340f, 0f, V2RiverZ), new Vector3(140f, 0f, V2RiverZ), new Vector3(156f, 0f, -48f) }, V2Water, 24f);
        V2River(land, "Gorge Water", new[] { new Vector3(162f, 0f, -46f), new Vector3(178f, 0f, -32f), new Vector3(186f, 0f, 4f), new Vector3(190f, 0f, 60f), new Vector3(197f, 0f, 150f), new Vector3(205f, 0f, 270f) }, -21.5f, 13f);
        var fall = Prop(land, "SM_Waterfall", "StylizedCastleRuins", new Vector3(158f, -21.6f, -47f), 125f, 2.2f, false);
        log.Append(V2Mountains(land, terr, O)).Append("; ");

        // --- the railway
        Transform rail = Group(gen, "Railway");
        V2Tracks(rail);
        V2Portal(rail, "West Tunnel Portal", V2X0, 1f, terr);
        V2Portal(rail, "East Tunnel Portal", V2X1 - 6f, -1f, terr);
        V2Viaduct(rail, terr);
        V2Signals(rail);

        // --- buildings
        Transform bld = Group(gen, "Buildings");
        V2StationHouse(bld);
        V2Platform(bld);
        V2CoalHall(bld);
        V2Silos(bld);
        V2GantryCrane(bld);
        V2Depot(bld);
        V2WaterTower(bld, new Vector3(-100f, 0f, 34f));
        V2SignalBox(bld, new Vector3(-118f, 0f, 30f));
        V2Footbridge(bld);
        V2YardWall(bld, terr);
        V2Quayside(bld);
        V2StationMore(bld);
        log.Append("buildings; ");

        // --- rolling stock
        Transform stock = Group(gen, "Rolling Stock");
        V2Train(stock);
        V2CoalWagons(stock);

        // --- dressing by density
        Transform dress = Group(gen, "Dressing");
        V2StationDressing(dress, terr);

        // --- people, the case, logic
        Transform people = Group(gen, "People");
        V2StationPeople(people, logic);
        Transform cl = Group(gen, "Investigation");
        V2StationClues(cl);

        V2District(logic, "JERNBOROUGH", "JERNBOROUGH", "Jernrail Station", "Estação da Jernrail", false, false);
        var comp = logic.gameObject.AddComponent<CompanionScenes>();
        comp.scenes = new List<string> { V2Ware, V2Lane, V2Office };
        V2Spawn(logic, "SpawnPoint", new Vector3(1.5f, V2PH + 0.02f, -3.8f), 250f);          // off the coach door, facing the station
        V2Spawn(logic, "Report Spawn", new Vector3(-20.5f, V2PH + 0.02f, -4.2f), 225f);     // by the party, after Gunnar's investigation
        V2Spawn(logic, "From Office", new Vector3(-28f, V2PH + 0.02f, -8.2f), 0f);
        V2Spawn(logic, "From Warehouse", new Vector3(140f, 0.05f, 34.6f), 180f);
        V2Spawn(logic, "From Lane", new Vector3(V2LaneGate.x, 0.05f, V2WallZ - 3f), 180f);
        V2Lighting(scene, logic, false);
        V2Rain(logic, 1100f);
        V2StationBounds(logic);
        return log.ToString();
    }

    // =====================================================================================================  mountains

    static string V2Mountains(Transform land, Terrain terr, Vector3 O)
    {
        Transform g = Group(land, "Cliffs");
        int n = 0;
        // the ring: big rocks where the slopes start, tall pillars in front, every ~26 m round the valley
        for (float a = 0f; a < 360f; a += 7.2f)
        {
            float r = a * Mathf.Deg2Rad;
            float k = VR(1.08f, 1.2f);
            float x = 25f + 215f * k * Mathf.Cos(r), z = 10f + 108f * k * Mathf.Sin(r);
            if (DistPoly(new Vector2(x, z), V2Gorge) < 20f) continue;
            if (Mathf.Abs(z - 9f) < 26f && (x < -150f || x > 200f)) continue;   // the portals carry these bits
            Vector3 w = O + new Vector3(x, 0f, z);
            float y = TerrainY(terr, w);
            V2Cliff(g, "Cliff " + n++, w, VR(0f, 360f), VR(2.6f, 3.4f), y - 8f, y + VR(26f, 48f), false);
            if (_v2Rnd.NextDouble() < 0.55)
            {
                float k2 = k - VR(0.05f, 0.1f);
                Vector3 w2 = O + new Vector3(25f + 215f * k2 * Mathf.Cos(r + 0.06f), 0f, 10f + 108f * k2 * Mathf.Sin(r + 0.06f));
                float y2 = TerrainY(terr, w2);
                V2Cliff(g, "Pillar " + n++, w2, VR(0f, 360f), VR(3.2f, 4.4f), y2 - 4f, y2 + VR(14f, 30f), true);
            }
        }
        // the gorge walls under the viaduct
        for (int i = 0; i < V2Gorge.Length - 1; i++)
        {
            Vector2 a = V2Gorge[i], b = V2Gorge[i + 1];
            float len = Vector2.Distance(a, b);
            Vector2 d = (b - a) / len, side = new Vector2(-d.y, d.x);
            for (float t = 0f; t < len; t += 15f)
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector2 p = a + d * t + side * s * VR(11f, 14f);
                    if (p.y > -6f && p.y < 13f) continue;   // keep the viaduct's view
                    Vector3 w = O + new Vector3(p.x, 0f, p.y);
                    V2Cliff(g, "Gorge Rock " + n++, w, VR(0f, 360f), VR(1.6f, 2.2f), -26f, TerrainY(terr, w) + VR(-2f, 6f), true);
                }
        }
        return n + " rocks";
    }

    // =====================================================================================================  railway

    static void V2Tracks(Transform g)
    {
        for (int i = 0; i < 4; i++)
        {
            float z = V2TZ[i];
            float x0 = i < 2 ? V2X0 - 4f : -140f, x1 = i < 2 ? V2X1 + 4f : 158f;
            var p = new VP(g, "Track T" + (i + 1), new Vector3((x0 + x1) * 0.5f, 0f, z));
            p[_vBallast].Box(new Vector3((x0 + x1) * 0.5f, 0.02f, z), new Vector3(x1 - x0, 0.14f, 3.6f));
            for (float x = x0 + 0.35f; x < x1; x += 0.68f)
                p[_vSleeper].Box(new Vector3(x + VR(-0.03f, 0.03f), 0.12f, z + VR(-0.04f, 0.04f)), new Vector3(0.24f, 0.12f, 2.6f));
            foreach (float s in new[] { -0.7175f, 0.7175f })
            {
                p[_vRail].Box(new Vector3((x0 + x1) * 0.5f, 0.2f, z + s), new Vector3(x1 - x0, 0.03f, 0.15f));
                p[_vRail].Box(new Vector3((x0 + x1) * 0.5f, 0.26f, z + s), new Vector3(x1 - x0, 0.1f, 0.03f));
                p[_vRail].Box(new Vector3((x0 + x1) * 0.5f, 0.32f, z + s), new Vector3(x1 - x0, 0.04f, 0.07f));
            }
            p.Done(0);
            if (i >= 2)
                foreach (var (bx, dir) in new[] { (x1 - 1f, 1f), (x0 + 1f, -1f) })
                {   // buffer stops at both ends of the coal sidings
                    var b = new VP(g, "Buffer Stop T" + (i + 1) + (dir > 0 ? " East" : " West"), new Vector3(bx, 0f, z));
                    b[_vDarkWood].Box(new Vector3(bx, 0.7f, z), new Vector3(0.6f, 1.3f, 3f));
                    b[_vIron].Box(new Vector3(bx - dir * 0.45f, 0.9f, z - 0.8f), new Vector3(0.35f, 0.35f, 0.35f));
                    b[_vIron].Box(new Vector3(bx - dir * 0.45f, 0.9f, z + 0.8f), new Vector3(0.35f, 0.35f, 0.35f));
                    b[_vRed].Box(new Vector3(bx, 1.45f, z), new Vector3(0.3f, 0.3f, 0.3f));
                    b.Done(1);
                }
        }
        // plank level crossings (the yard is walked across the rails)
        foreach (float cx in new[] { -46f, 76f, 132f })
        {
            var p = new VP(g, "Level Crossing x" + cx, new Vector3(cx, 0f, 9.5f));
            foreach (float z in V2TZ)
                for (float dz = -1.6f; dz <= 1.61f; dz += 0.4f)
                    if (Mathf.Abs(dz) < 0.6f || Mathf.Abs(dz) > 0.84f) p[_vPlanks].Box(new Vector3(cx, 0.31f, z + dz), new Vector3(4.4f, 0.06f, 0.36f));
            p.Done(0);
        }
    }

    /// <summary>A stone portal in the cliff where the line enters the mountain: dark tunnel mouth over T1/T2 (and the coal sidings' blind end).</summary>
    static void V2Portal(Transform g, string name, float x, float dir, Terrain terr)
    {
        var p = new VP(g, name, new Vector3(x, 0f, 9f));
        float zc = 2.5f, w = 12f, h = 7.6f;
        // the face: stone blocks around an arched opening, buttresses, a cornice
        for (float z = -34f; z <= 48f; z += 2f)
        {
            float dz = Mathf.Abs(z + 1f - zc);
            float bottom = dz < w * 0.5f ? (h - w * 0.5f) + Mathf.Sqrt(Mathf.Max(0f, w * w * 0.25f - dz * dz)) : -3f;
            p[_vStone].Box(new Vector3(x - dir * 1.2f, (bottom + 26f) * 0.5f, z + 1f), new Vector3(2.4f, 26f - bottom, 2f));
        }
        for (int i = 0; i < 13; i++)
        {   // voussoirs
            float a = Mathf.PI * (i + 0.5f) / 13f, rr = w * 0.5f + 0.5f;
            p[_vGrime].OBox(new Vector3(x - dir * 0.1f, h - w * 0.5f + Mathf.Sin(a) * rr, zc + Mathf.Cos(a) * rr), new Vector3(0.5f, 1.1f, 0.9f), Quaternion.Euler(-(a * Mathf.Rad2Deg - 90f), 0f, 0f));
        }
        p[_vGrime].Box(new Vector3(x - dir * 0.2f, 14f, 7f), new Vector3(1f, 1.2f, 60f));
        foreach (float z in new[] { -12f, 17f, 30f }) p[_vGrime].Box(new Vector3(x + dir * 0.6f, 6f, z), new Vector3(2.2f, 15f, 3f));
        // the dark inside (the tunnel goes on into blackness)
        p[_vBlack].Box(new Vector3(x - dir * 14f, h * 0.5f, zc), new Vector3(24f, h + 0.5f, w + 1f));
        p.Done(2);
        // the blind wall for the coal sidings (T3/T4 end before the portal)
        // a lamp each side of the mouth
        V2Light(g, name + " Lamp", new Vector3(x + dir * 2f, 6f, zc + 7.5f), Warm, 12f, 2.2f);
    }

    static void V2Viaduct(Transform g, Terrain terr)
    {
        Transform v = Group(g, "Viaduct");
        float x0 = 160f, x1 = 214f, z0 = -3.2f, z1 = 8.2f, zc = (z0 + z1) * 0.5f, w = z1 - z0;
        var deck = new VP(v, "Deck", new Vector3((x0 + x1) * 0.5f, 0f, zc));
        deck[_vStone].Box(new Vector3((x0 + x1) * 0.5f, -0.6f, zc), new Vector3(x1 - x0, 1.2f, w));
        foreach (float z in new[] { z0 + 0.3f, z1 - 0.3f })
        {
            deck[_vStone].Box(new Vector3((x0 + x1) * 0.5f, 0.55f, z), new Vector3(x1 - x0, 1.1f, 0.5f));
            deck[_vGrime].Box(new Vector3((x0 + x1) * 0.5f, 1.15f, z), new Vector3(x1 - x0 + 0.2f, 0.12f, 0.7f));
        }
        deck.Done(2);
        // piers and arches over the gorge
        float span = 13.5f;
        int k = 0;
        for (float x = x0 + 4f; x <= x1 - 4f + 0.1f; x += span)
        {
            float bottom = Mathf.Min(TerrainY(terr, V2OStation + new Vector3(x, 0f, zc)) - V2OStation.y, -2f) - 2f;
            var pier = new VP(v, "Pier " + (++k), new Vector3(x, bottom, zc));
            pier[_vStone].Box(new Vector3(x, (bottom - 1.2f) * 0.5f, zc), new Vector3(3.2f, -1.2f - bottom, w + 0.6f));
            pier[_vGrime].Box(new Vector3(x, bottom + 3f, zc), new Vector3(4f, 6f, w + 1.4f));
            pier.Done(1);
            if (x + span <= x1 - 4f + 0.1f)
            {
                var arch = new VP(v, "Arch " + k, new Vector3(x + span * 0.5f, -1.2f, zc));
                float r = (span - 3.2f) * 0.5f, cx = x + span * 0.5f, spring = -1.2f - r - 0.8f;
                for (int i = 0; i < 12; i++)
                {
                    float x0a = cx - r + i * (2f * r / 12f), x1a = x0a + 2f * r / 12f, xm = (x0a + x1a) * 0.5f - cx;
                    float yArc = spring + Mathf.Sqrt(Mathf.Max(0f, r * r - xm * xm));
                    arch[_vStone].Box(new Vector3((x0a + x1a) * 0.5f, (yArc - 1.2f) * 0.5f, zc), new Vector3(x1a - x0a + 0.02f, -1.2f - yArc, w));
                }
                arch.Done(0);
            }
        }
    }

    static void V2Signals(Transform g)
    {
        Transform s = Group(g, "Signals");
        foreach (var (x, z, rot) in new[] { (-150f, -3f, 90f), (-150f, 23f, 90f), (150f, -3.2f, 270f), (60f, 24f, 270f) })
        {
            var p = new VP(s, "Semaphore Signal x" + x, new Vector3(x, 0f, z));
            p[_vIron].Cylinder(new Vector3(x, 0f, z), 0.12f, 7.5f, 8);
            p[_vIron].Box(new Vector3(x, 0.2f, z), new Vector3(0.8f, 0.4f, 0.8f));
            p[_vWood].Box(new Vector3(x + (rot == 90f ? 0.5f : -0.5f), 6.6f, z), new Vector3(1.2f, 0.22f, 0.06f));
            p[_vRed].Box(new Vector3(x, 6.3f, z + 0.12f), new Vector3(0.22f, 0.22f, 0.06f));
            p[_vIron].Box(new Vector3(x, 5.1f, z), new Vector3(0.6f, 0.06f, 0.6f));
            p.Done(0);
            V2Light(s, "Signal Lamp x" + x, new Vector3(x, 6.3f, z + 0.4f), new Color(1f, 0.2f, 0.12f), 3.5f, 1.4f);
        }
    }

    // =====================================================================================================  buildings

    static void V2StationHouse(Transform g)
    {
        // brick, slate, lit windows; the office door (lit doorway) and the waiting room face the platform
        Hall(g, "Station House", V2OStation + new Vector3(-22f, 0f, -16.2f), 36f, 11.2f, 7.2f, 1, 180f, new HallOpt
        {
            rise = 3.4f, litWindows = 0.65f, archedWindows = true, downpipes = true, stacks = 2, plinthDown = 0.4f,
            doors = new List<(int, float, float, float, int, float)> { (0, 6f, 2.2f, 3.1f, 3, V2PH), (0, -6f, 2.2f, 3.1f, 3, V2PH), (1, 0f, 2f, 3f, 1, 0f) },
        });
        // a clock over the office door, a name board
        var b = new VP(g, "Station Name Board", new Vector3(-22f, 6.1f, -10.2f));
        b[_vDarkWood].Box(new Vector3(-22f, 6.1f, -10.15f), new Vector3(9f, 0.9f, 0.12f));
        b[_vPaper].Box(new Vector3(-22f, 6.1f, -10.08f), new Vector3(8.6f, 0.6f, 0.04f));
        b.Done(0);
        V2Door(g, "Door - Dispatch Office", new Vector3(-28f, V2PH + 1.4f, -10.1f), new Vector3(2.4f, 2.8f, 1.6f), 0f, V2Office, "From Yard", "DISPATCH OFFICE", "ESCRITÓRIO DE DESPACHO");
        // the west wing: a lower brick annex (parcels office), slate roof
        Hall(g, "Parcels Annex", V2OStation + new Vector3(-48f, 0f, -15.2f), 14f, 9f, 5f, 1, 180f, new HallOpt { rise = 2.2f, litWindows = 0.3f, frontDoor = true });
    }

    static void V2Platform(Transform g)
    {
        Transform pg = Group(g, "Platform");
        float x0 = -64f, x1 = 52f, z0 = -10.6f, z1 = -2.35f;
        var p = new VP(pg, "Passenger Platform", new Vector3((x0 + x1) * 0.5f, 0f, (z0 + z1) * 0.5f));
        p[_vPlatform].Box(new Vector3((x0 + x1) * 0.5f, V2PH - 0.02f, (z0 + z1) * 0.5f - 0.3f), new Vector3(x1 - x0, 0.04f, z1 - z0 - 0.6f));
        p[_vBrickDark].Box(new Vector3((x0 + x1) * 0.5f, V2PH * 0.5f - 0.03f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, V2PH - 0.06f, z1 - z0));
        p[_vStone].Box(new Vector3((x0 + x1) * 0.5f, V2PH - 0.02f, z1 - 0.25f), new Vector3(x1 - x0, 0.08f, 0.5f));
        // ramps down at both ends
        p[_vPlatform].Ramp(new Vector3(x1 + 3f, 0f, (z0 + z1) * 0.5f), new Vector3(x1, V2PH, (z0 + z1) * 0.5f), z1 - z0);
        p.Done(0);
        VCol(pg, "Platform Collider", new Vector3((x0 + x1) * 0.5f, V2PH * 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, V2PH, z1 - z0));
        var ramp = new GameObject("Platform Ramp Collider"); ramp.transform.SetParent(pg, false);
        ramp.transform.localPosition = new Vector3(x1 + 1.5f, V2PH * 0.5f - 0.15f, (z0 + z1) * 0.5f);
        ramp.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(V2PH, 3f) * Mathf.Rad2Deg);
        ramp.AddComponent<BoxCollider>().size = new Vector3(3.2f, 0.3f, z1 - z0);
        // the canopy: cast-iron columns with brackets, a ridged slate roof with a glazed strip
        var c = new VP(pg, "Platform Canopy", new Vector3(-12f, 4f, -6.4f));
        for (float x = -46f; x <= 22.1f; x += 6.8f)
        {
            c[_vIron].Cylinder(new Vector3(x, V2PH, -6.6f), 0.13f, 3.9f, 10);
            c[_vIron].Cylinder(new Vector3(x, V2PH, -6.6f), 0.22f, 0.5f, 10);
            c[_vIron].OBox(new Vector3(x, 4f, -5.4f), new Vector3(0.08f, 0.1f, 2.6f), Quaternion.Euler(-14f, 0f, 0f));
            c[_vIron].OBox(new Vector3(x, 4f, -7.8f), new Vector3(0.08f, 0.1f, 2.6f), Quaternion.Euler(14f, 0f, 0f));
        }
        c[_vSlate].SlopedSlab(new Vector3(-12f, 4.55f, -5.1f), new Vector2(70f, 3.2f), 0.1f, -10f);
        c[_vSlate].SlopedSlab(new Vector3(-12f, 4.55f, -8.1f), new Vector2(70f, 3.2f), 0.1f, 10f);
        c[_vGlass].SlopedSlab(new Vector3(-12f, 4.67f, -5.3f), new Vector2(66f, 1.2f), 0.04f, -10f);
        c[_vIron].Box(new Vector3(-12f, 4.3f, -6.6f), new Vector3(70f, 0.25f, 0.2f));
        // the valance (the saw-tooth wooden edge of old station canopies)
        for (float x = -46.5f; x < 22.5f; x += 0.5f)
        {
            c[_vDarkWood].Box(new Vector3(x, 4.1f, -3.55f), new Vector3(0.44f, 0.5f, 0.05f));
            c[_vDarkWood].Box(new Vector3(x, 4.1f, -9.65f), new Vector3(0.44f, 0.5f, 0.05f));
        }
        c.Done(0);
        for (float x = -42.6f; x <= 22.1f; x += 13.6f)
        {
            PlaceHang(Pf("SM_Lantern01", "UnderwaterShip"), pg, new Vector3(x, 3.95f, -6.6f), 0f, Vector3.one);
            V2Light(pg, "Canopy Lamp", new Vector3(x, 3.4f, -6.6f), Warm, 13f, 12f);
        }
    }

    static void V2CoalHall(Transform g)
    {
        Hall(g, "Coal Hall", V2OStation + new Vector3(38f, 0f, 44f), 56f, 24f, 10f, 2, 0f, new HallOpt
        {
            rise = 3.6f, monitor = true, mouthsFront = 4, litWindows = 0.45f, plinthDown = 0.4f, downpipes = true,
        });
        V2Chimney(g, "Coal Hall Chimney West", new Vector3(18f, 0f, 62f), 1.45f, 32f);
        V2Chimney(g, "Coal Hall Chimney East", new Vector3(54f, 0f, 61f), 1.2f, 27f);
        // coal heaps along the front, a barrow, shovels
        for (int i = 0; i < 4; i++)
        {
            var h = new VP(g, "Coal Heap " + (i + 1), new Vector3(16f + i * 15f, 0f, 28f));
            h[_vCoal].Cone(new Vector3(16f + i * 15f + VR(-2f, 2f), 0f, 28.4f), VR(1.6f, 2.4f), VR(0.9f, 1.4f), 12);
            h.Done(1);
        }
    }

    static void V2Silos(Transform g)
    {
        Transform s = Group(g, "Silos and Conveyor");
        float z = 45f;
        foreach (float x in new[] { 80f, 88f, 96f })
        {
            var p = new VP(s, "Silo x" + x, new Vector3(x, 0f, z));
            p[_vIron].Cylinder(new Vector3(x, 5.5f, z), 3.2f, 13.5f, 24);
            p[_vIron].Cone(new Vector3(x, 19f, z), 3.4f, 1.8f, 24);
            p[_vGrime].Cylinder(new Vector3(x, 2.2f, z), 1.1f, 3.4f, 12);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                p[_vIron].Box(new Vector3(x + Mathf.Cos(a) * 2.6f, 2.8f, z + Mathf.Sin(a) * 2.6f), new Vector3(0.4f, 5.6f, 0.4f));
            }
            for (float y = 8f; y < 19f; y += 3.6f) p[_vRail].Cylinder(new Vector3(x, y, z), 3.26f, 0.12f, 24);   // bands
            p.Done(0);
            var cc = new GameObject("Silo Collider x" + x); cc.transform.SetParent(s, false); cc.transform.localPosition = new Vector3(x, 3f, z);
            cc.AddComponent<BoxCollider>().size = new Vector3(5.6f, 6f, 5.6f);
        }
        // walkway across the silo tops, and the conveyor from the track hopper up to it
        var w = new VP(s, "Silo Walkway", new Vector3(88f, 20.6f, z));
        w[_vIron].Box(new Vector3(88f, 20.8f, z), new Vector3(22f, 0.15f, 1.4f));
        w[_vIron].Box(new Vector3(88f, 21.8f, z + 0.7f), new Vector3(22f, 0.06f, 0.06f));
        w[_vIron].Box(new Vector3(88f, 21.8f, z - 0.7f), new Vector3(22f, 0.06f, 0.06f));
        w.Done(0);
        Vector3 A = new Vector3(70f, 1.8f, 24.5f), B = new Vector3(79f, 21.2f, z);
        Vector3 d = B - A; float len = d.magnitude; Quaternion q = Quaternion.LookRotation(d / len);
        var cv = new VP(s, "Conveyor", (A + B) * 0.5f);
        cv[_vIron].OBox((A + B) * 0.5f, new Vector3(1.6f, 0.25f, len), q);                              // bed
        cv[_vCoal].OBox((A + B) * 0.5f + q * new Vector3(0f, 0.2f, 0f), new Vector3(1.1f, 0.12f, len), q); // coal on the belt
        cv[_vIron].OBox((A + B) * 0.5f + q * new Vector3(0.75f, 0.7f, 0f), new Vector3(0.08f, 0.08f, len), q);
        cv[_vIron].OBox((A + B) * 0.5f + q * new Vector3(-0.75f, 0.7f, 0f), new Vector3(0.08f, 0.08f, len), q);
        cv[_vSlate].OBox((A + B) * 0.5f + q * new Vector3(0f, 1.6f, 0f), new Vector3(2.2f, 0.08f, len), q);  // the covered gallery roof
        for (float t = 0.08f; t < 0.96f; t += 0.14f)
        {
            Vector3 pnt = A + d * t;
            cv[_vIron].Box(new Vector3(pnt.x, pnt.y * 0.5f, pnt.z), new Vector3(0.35f, pnt.y, 0.35f));
            cv[_vIron].OBox(pnt + q * new Vector3(0f, 0.8f, 0f), new Vector3(1.7f, 0.06f, 0.06f), q);
        }
        cv.Done(0);
        // the track hopper the wagons tip into
        var hp = new VP(s, "Track Hopper", new Vector3(70f, 0f, 24.5f));
        hp[_vIron].Box(new Vector3(70f, 1f, 24.5f), new Vector3(4f, 2f, 3f));
        hp[_vCoal].Box(new Vector3(70f, 2.05f, 24.5f), new Vector3(3.6f, 0.1f, 2.6f));
        hp.Done(1);
        V2Smoke(s, "Coal Dust", new Vector3(78f, 21.5f, z), 0.5f, true);
    }

    static void V2GantryCrane(Transform g)
    {
        Transform c = Group(g, "Gantry Crane");
        float zA = 9.6f, zB = 25.5f, top = 11.5f;
        foreach (float x in new[] { 112f, 128f })
        {
            var p = new VP(c, "Portal x" + x, new Vector3(x, 0f, (zA + zB) * 0.5f));
            foreach (float z in new[] { zA, zB })
            {
                p[_vIron].Box(new Vector3(x, top * 0.5f, z), new Vector3(0.7f, top, 0.7f));
                p[_vIron].Box(new Vector3(x, 0.3f, z), new Vector3(1.4f, 0.6f, 1.4f));
                p[_vIron].OBox(new Vector3(x, top - 1.6f, z + (z < 15f ? 1.1f : -1.1f)), new Vector3(0.16f, 3.2f, 0.16f), Quaternion.Euler(z < 15f ? 40f : -40f, 0f, 0f));
            }
            p[_vIron].Box(new Vector3(x, top + 0.45f, (zA + zB) * 0.5f), new Vector3(0.9f, 0.9f, zB - zA + 1.6f));
            p.Done(0);
            VCol(c, "Leg Collider A x" + x, new Vector3(x, 2f, zA), new Vector3(1.4f, 4f, 1.4f));
            VCol(c, "Leg Collider B x" + x, new Vector3(x, 2f, zB), new Vector3(1.4f, 4f, 1.4f));
        }
        // the two girders between the portals (the trolley runs on them), the trolley, cables and the grab
        var gd = new VP(c, "Girders and Trolley", new Vector3(120f, top + 1f, 17f));
        foreach (float z in new[] { 15.6f, 18.4f }) gd[_vIron].Box(new Vector3(120f, top + 1.2f, z), new Vector3(17f, 0.7f, 0.5f));
        gd[_vIron].Box(new Vector3(118f, top + 1.9f, 17f), new Vector3(2.6f, 1.1f, 3.4f));
        gd[_vDarkWood].Box(new Vector3(118f, top + 2.55f, 17f), new Vector3(2.8f, 0.15f, 3.6f));
        gd[_vRail].Box(new Vector3(117.6f, top - 2.4f, 17f), new Vector3(0.04f, 7f, 0.04f));
        gd[_vRail].Box(new Vector3(118.4f, top - 2.4f, 17f), new Vector3(0.04f, 7f, 0.04f));
        gd.Done(0);
        PlaceHang(Pf("SM_Crane_Claw_Top", null), c, new Vector3(118f, top - 5.8f, 17f), 0f, Vector3.one * 0.9f);
    }

    static void V2Depot(Transform g)
    {
        // the goods depot: its loading door is the way into the warehouse (lit, open), a loading bank in front
        Hall(g, "Goods Depot", V2OStation + new Vector3(140f, 0f, 47f), 30f, 18f, 8.5f, 1, 0f, new HallOpt
        {
            rise = 3.2f, litWindows = 0.35f, monitor = true, plinthDown = 0.4f, downpipes = true,
            doors = new List<(int, float, float, float, int, float)> { (0, 0f, 4f, 4.2f, 3, 0f), (0, 9f, 3.4f, 3.6f, 1, 0f), (0, -9f, 3.4f, 3.6f, 1, 0f) },
        });
        var b = new VP(g, "Depot Sign", new Vector3(140f, 6.2f, 37.55f));
        b[_vDarkWood].Box(new Vector3(140f, 6.2f, 37.6f), new Vector3(10f, 1f, 0.12f));
        b[_vPaper].Box(new Vector3(140f, 6.2f, 37.52f), new Vector3(9.6f, 0.7f, 0.04f));
        b.Done(0);
        V2Door(g, "Door - Goods Warehouse", new Vector3(140f, 1.6f, 37.2f), new Vector3(4f, 3.2f, 1.8f), 0f, V2Ware, "From Yard", "GOODS WAREHOUSE", "ARMAZÉM DE CARGAS");
        V2YardLamp(g, "Depot Lamp", new Vector3(132.5f, 0f, 35.4f), 180f);
    }

    static void V2WaterTower(Transform g, Vector3 at)
    {
        var p = new VP(g, "Water Tower", at);
        p[_vBrick].Cylinder(at, 3.2f, 7f, 20);
        p[_vStone].Cylinder(at + Vector3.up * 6.8f, 3.5f, 0.5f, 20);
        p[_vIron].Cylinder(at + Vector3.up * 7.3f, 4f, 4.6f, 24);
        for (float y = 7.8f; y < 11.8f; y += 1.1f) p[_vRail].Cylinder(at + Vector3.up * y, 4.05f, 0.1f, 24);
        p[_vSlate].Cone(at + Vector3.up * 11.9f, 4.3f, 2.2f, 24);
        p[_vWood].Box(at + new Vector3(0f, 2.1f, -3.15f), new Vector3(1.4f, 2.4f, 0.12f));
        // the swing spout over T3
        p[_vIron].Box(at + new Vector3(0f, 9f, -6.2f), new Vector3(0.45f, 0.45f, 5f));
        p[_vIron].OBox(at + new Vector3(0f, 8.2f, -8.8f), new Vector3(0.4f, 1.8f, 0.4f), Quaternion.Euler(20f, 0f, 0f));
        p.Done(0);
        var cc = new GameObject("Water Tower Collider"); cc.transform.SetParent(g, false); cc.transform.localPosition = at + Vector3.up * 3f;
        var cap = cc.AddComponent<CapsuleCollider>(); cap.radius = 3.3f; cap.height = 8f;
        V2Light(g, "Water Tower Lamp", at + new Vector3(0f, 3.8f, -3.6f), Warm, 8f, 2f);
    }

    static void V2SignalBox(Transform g, Vector3 at)
    {
        var p = new VP(g, "Signal Box", at);
        p[_vBrick].Box(at + new Vector3(0f, 2f, 0f), new Vector3(7f, 4f, 4.2f));
        p[_vDarkWood].Box(at + new Vector3(0f, 5.4f, 0f), new Vector3(7.4f, 2.8f, 4.6f));
        p[_vLit].Box(at + new Vector3(0f, 5.5f, -2.32f), new Vector3(6.4f, 1.5f, 0.05f));
        for (float x = -3f; x <= 3.01f; x += 1.2f) p[_vDarkWood].Box(at + new Vector3(x, 5.5f, -2.36f), new Vector3(0.1f, 1.6f, 0.06f));
        p[_vSlate].SlopedSlab(at + new Vector3(0f, 7.35f, -1.2f), new Vector2(8f, 2.8f), 0.12f, -24f);
        p[_vSlate].SlopedSlab(at + new Vector3(0f, 7.35f, 1.2f), new Vector2(8f, 2.8f), 0.12f, 24f);
        p[_vDarkWood].Box(at + new Vector3(4.6f, 2.6f, 0f), new Vector3(2.2f, 0.12f, 1.4f));   // the stair landing
        for (int i = 0; i < 10; i++) p[_vDarkWood].Box(at + new Vector3(5.9f + i * 0.28f, 2.4f - i * 0.26f, 0f), new Vector3(0.3f, 0.06f, 1.2f));
        p.Done(1);
        V2Light(g, "Signal Box Light", at + new Vector3(0f, 5.4f, -3.4f), Warm, 8f, 1.6f);
    }

    static void V2Footbridge(Transform g)
    {
        // steel footbridge over the tracks from the platform's east end to the coal hall, pipes carried along its west side
        Transform f = Group(g, "Footbridge");
        float x = 58f, y = 6.4f, z0 = -7f, z1 = 29f;
        var p = new VP(f, "Footbridge Deck", new Vector3(x, y, (z0 + z1) * 0.5f));
        p[_vPlanks].Box(new Vector3(x, y, (z0 + z1) * 0.5f), new Vector3(2.4f, 0.12f, z1 - z0));
        foreach (float s in new[] { -1.25f, 1.25f })
        {
            p[_vIron].Box(new Vector3(x + s, y - 0.4f, (z0 + z1) * 0.5f), new Vector3(0.14f, 0.7f, z1 - z0));   // side girders
            p[_vIron].Box(new Vector3(x + s, y + 1.05f, (z0 + z1) * 0.5f), new Vector3(0.08f, 0.08f, z1 - z0));
            for (float z = z0; z <= z1 + 0.01f; z += 1.2f)                                                          // lattice
                p[_vIron].OBox(new Vector3(x + s, y + 0.5f, z + 0.6f), new Vector3(0.05f, 1.4f, 0.05f), Quaternion.Euler(((int)((z - z0) / 1.2f) % 2 == 0 ? 40f : -40f), 0f, 0f));
        }
        p[_vSlate].SlopedSlab(new Vector3(x, y + 2.6f, (z0 + z1) * 0.5f), new Vector2(3.2f, z1 - z0), 0.08f, 0f);
        foreach (float z in new[] { z0, 9.5f, z1 })
            foreach (float s in new[] { -1.2f, 1.2f })
            {
                p[_vIron].Box(new Vector3(x + s, y * 0.5f, z), new Vector3(0.3f, y, 0.3f));
                p[_vIron].Box(new Vector3(x + s, y + 1.3f, z), new Vector3(0.14f, 2.6f, 0.14f));
            }
        // stairs down at both ends (east of the deck)
        foreach (var (zs, dirz) in new[] { (z0, -1f), (z1, 1f) })
        {
            p[_vIron].Box(new Vector3(x + 2.6f, y, zs), new Vector3(2.8f, 0.12f, 2.4f));
            for (int i = 0; i < 22; i++)
                p[_vPlanks].Box(new Vector3(x + 4.2f + i * 0.28f, y - 0.29f * (i + 1), zs), new Vector3(0.3f, 0.06f, 1.4f));
            p[_vIron].OBox(new Vector3(x + 7.3f, y * 0.5f, zs - 0.75f), new Vector3(0.1f, Mathf.Sqrt(6.2f * 6.2f + y * y), 0.1f), Quaternion.Euler(0f, 0f, Mathf.Atan2(6.2f, y) * Mathf.Rad2Deg));
            p[_vIron].OBox(new Vector3(x + 7.3f, y * 0.5f, zs + 0.75f), new Vector3(0.1f, Mathf.Sqrt(6.2f * 6.2f + y * y), 0.1f), Quaternion.Euler(0f, 0f, Mathf.Atan2(6.2f, y) * Mathf.Rad2Deg));
        }
        p.Done(0);
        foreach (float z in new[] { z0, 9.5f, z1 }) VCol(f, "Footbridge Leg z" + z, new Vector3(x, 1.5f, z), new Vector3(2.8f, 3f, 0.4f));
        // pipes along the west side (from the coal hall's boiler to the station house)
        var run = new[] { V2OStation + new Vector3(x - 1.8f, y + 0.4f, z1 + 1f), V2OStation + new Vector3(x - 1.8f, y + 0.4f, z0 - 1f) };
        PipeRun(f, run, "SM_Pipe_Medium_02", 0.32f);
        PipeRun(f, OffsetPolyline(run, 0.7f, -0.3f), "SM_Pipe_Medium_01", 0.24f);
        V2Smoke(f, "Pipe Steam", new Vector3(x - 1.8f, y + 0.6f, z0 - 1f), 0.6f, true);
        V2Light(f, "Footbridge Lamp", new Vector3(x, y + 2.2f, 9.5f), Warm, 10f, 1.8f);
    }

    static void V2YardWall(Transform g, Terrain terr)
    {
        // the north yard wall (brick, pillars every 6 m) with the arched gate to Railwaymen's Lane
        Transform w = Group(g, "North Yard Wall");
        float x0 = -150f, x1 = 168f, gate = V2LaneGate.x, gw = 5f;
        int k = 0;
        for (float x = x0; x < x1; x += 6f)
        {
            float a = x, b = Mathf.Min(x + 6f, x1);
            if (b > gate - gw * 0.5f && a < gate + gw * 0.5f)
            {
                if (a < gate - gw * 0.5f) Seg(a, gate - gw * 0.5f);
                if (b > gate + gw * 0.5f) Seg(gate + gw * 0.5f, b);
                continue;
            }
            Seg(a, b);
        }
        void Seg(float a, float b)
        {
            var p = new VP(w, "Wall " + (++k), new Vector3((a + b) * 0.5f, 0f, V2WallZ));
            p[_vBrickDark].Box(new Vector3((a + b) * 0.5f, 1.6f, V2WallZ), new Vector3(b - a, 3.2f, 0.5f));
            p[_vStone].Box(new Vector3((a + b) * 0.5f, 3.28f, V2WallZ), new Vector3(b - a + 0.05f, 0.18f, 0.66f));
            p[_vBrick].Box(new Vector3(a, 1.85f, V2WallZ), new Vector3(0.75f, 3.7f, 0.75f));
            p[_vStone].Box(new Vector3(a, 3.8f, V2WallZ), new Vector3(0.9f, 0.2f, 0.9f));
            p.Done(1);
        }
        // the gate arch
        var ga = new VP(w, "Lane Gate Arch", new Vector3(gate, 0f, V2WallZ));
        foreach (float s in new[] { -1f, 1f }) ga[_vBrick].Box(new Vector3(gate + s * (gw * 0.5f + 0.5f), 2.6f, V2WallZ), new Vector3(1f, 5.2f, 1.1f));
        ga[_vBrick].Box(new Vector3(gate, 6.4f, V2WallZ), new Vector3(gw + 2f, 1.2f, 1f));
        ga[_vDarkWood].Box(new Vector3(gate, 5.4f, V2WallZ - 0.62f), new Vector3(3.6f, 0.6f, 0.08f));
        ga[_vPaper].Box(new Vector3(gate, 5.4f, V2WallZ - 0.67f), new Vector3(3.3f, 0.38f, 0.03f));
        ga.Done(1);
        V2Lantern(w, "Lane Gate Lantern W", new Vector3(gate - 4f, 0f, V2WallZ - 1f), 180f);
        V2Lantern(w, "Lane Gate Lantern E", new Vector3(gate + 4f, 0f, V2WallZ - 1f), 180f);
        V2Door(w, "Door - Railwaymen's Lane", new Vector3(gate, 1.4f, V2WallZ), new Vector3(gw, 2.8f, 2.2f), 0f, V2Lane, "From Yard", "RAILWAYMEN'S LANE", "RUA DOS FERROVIÁRIOS");
        // the lane's houses rising behind the wall (the lane itself is its own scene)
        Transform hs = Group(w, "Lane Houses (backdrop)");
        int seed = 300;
        foreach (float x in new[] { 74f, 84f, 96f, 128f, 138f, 150f, 160f, -10f, -22f, -34f, -100f, -112f })
            WorkersDistrictBuilder.KitHouse(hs, "Backdrop House x" + x, new Vector2(V2OStation.x + x, V2OStation.z + V2WallZ + 6f), 180f, x > 0f && (int)x % 2 == 0 ? 9 : 6, 9, 2 + (seed % 2), -1, seed++, terr, false);
    }

    static void V2Quayside(Transform g)
    {
        Transform q = Group(g, "Quayside");
        // the quay wall down into the river, bollards, a railing (the edge of the walkable yard)
        float x0 = -124f, x1 = 150f;
        var p = new VP(q, "Quay Wall", new Vector3((x0 + x1) * 0.5f, -2f, V2Quay));
        p[_vStone].Box(new Vector3((x0 + x1) * 0.5f, -2.1f, V2Quay - 0.6f), new Vector3(x1 - x0, 4.4f, 1.6f));
        p[_vGrime].Box(new Vector3((x0 + x1) * 0.5f, 0.06f, V2Quay - 0.2f), new Vector3(x1 - x0, 0.2f, 0.9f));
        for (float x = x0 + 4f; x < x1; x += 9f) p[_vIron].Cylinder(new Vector3(x, 0.1f, V2Quay + 0.2f), 0.2f, 0.6f, 10);
        p.Done(0);
        VCol(q, "Quay Edge", new Vector3((x0 + x1) * 0.5f, 1.5f, V2Quay - 0.4f), new Vector3(x1 - x0, 3f, 0.6f));
        // steps down to a landing stage for the barge
        var st = new VP(q, "Barge Landing", new Vector3(104f, -0.8f, V2Quay - 3f));
        st[_vPlanks].Box(new Vector3(104f, -0.9f, V2Quay - 3.4f), new Vector3(10f, 0.2f, 3.2f));
        for (float x = 99.5f; x <= 108.6f; x += 3f) st[_vDarkWood].Box(new Vector3(x, -2.2f, V2Quay - 4.9f), new Vector3(0.3f, 3f, 0.3f));
        st.Done(0);
        // the jib crane on the quay
        V2JibCrane(q, new Vector3(114f, 0f, V2Quay + 1.8f));
        // the coal barge, moored
        V2Barge(q, new Vector3(104f, V2Water, V2Quay - 7.4f));
        Prop(q, "SM_Boat_01", "MedievalLakesideTown", new Vector3(30f, V2Water - 0.1f, V2Quay - 4.2f), 90f, 1.3f, false);
        Prop(q, "SM_Boat_01", "MedievalLakesideTown", new Vector3(-60f, V2Water - 0.1f, V2Quay - 4f), 85f, 1.3f, false);
        // quay lamps
        for (float x = -100f; x <= 140f; x += 30f) V2Lantern(q, "Quay Lantern x" + x, new Vector3(x, 0f, V2Quay + 1.2f), 180f);
    }

    static void V2JibCrane(Transform g, Vector3 at)
    {
        var p = new VP(g, "Jib Crane", at);
        p[_vStone].Cylinder(at, 1.6f, 1f, 16);
        p[_vIron].Cylinder(at + Vector3.up * 1f, 0.9f, 0.6f, 16);
        p[_vIron].Box(at + new Vector3(0f, 5f, 0f), new Vector3(0.6f, 8f, 0.6f));                                     // the post
        p[_vIron].Box(at + new Vector3(0.9f, 2.4f, 0.3f), new Vector3(1.4f, 1.4f, 1.2f));                             // the winch house
        p[_vBrass].Cylinder(at + new Vector3(0.9f, 1.9f, 0.95f), 0.55f, 0.12f, 16);                                     // the drive gear (jammed)
        p[_vRail].OBox(at + new Vector3(0.95f, 2.3f, 1.05f), new Vector3(0.06f, 0.55f, 0.06f), Quaternion.Euler(0f, 0f, 25f));   // the rail spike
        Vector3 boomA = at + new Vector3(0f, 2.2f, 0f), boomB = at + new Vector3(0f, 10.2f, -11f);
        Vector3 bd = boomB - boomA;
        p[_vIron].OBox((boomA + boomB) * 0.5f, new Vector3(0.5f, 0.5f, bd.magnitude), Quaternion.LookRotation(bd.normalized));
        Vector3 tieA = at + new Vector3(0f, 9f, 0f), td = boomB - tieA;
        p[_vRail].OBox((tieA + boomB) * 0.5f, new Vector3(0.08f, 0.08f, td.magnitude), Quaternion.LookRotation(td.normalized));
        p[_vRail].Box(boomB + new Vector3(0f, -3.2f, 0f), new Vector3(0.05f, 6.4f, 0.05f));                            // the cable
        p[_vIron].Box(boomB + new Vector3(0f, -6.5f, 0f), new Vector3(0.4f, 0.5f, 0.3f));                              // the hook block
        p.Done(0);
        VCol(g, "Jib Crane Collider", at + new Vector3(0.3f, 1.5f, 0f), new Vector3(3.2f, 3f, 3.2f));
    }

    static void V2Barge(Transform g, Vector3 at)
    {
        var p = new VP(g, "Coal Barge", at);
        p[_vDarkWood].Box(at + new Vector3(0f, -0.2f, 0f), new Vector3(20f, 1.6f, 5.2f));
        p[_vDarkWood].OBox(at + new Vector3(10.6f, -0.2f, 0f), new Vector3(2.4f, 1.55f, 3.6f), Quaternion.Euler(0f, 45f, 0f));
        p[_vDarkWood].OBox(at + new Vector3(-10.6f, -0.2f, 0f), new Vector3(2.4f, 1.55f, 3.6f), Quaternion.Euler(0f, 45f, 0f));
        p[_vIron].Box(at + new Vector3(0f, 0.62f, 0f), new Vector3(20.2f, 0.08f, 5.3f));
        for (float x = -7f; x <= 4.01f; x += 5.5f) p[_vCoal].Cone(at + new Vector3(x, 0.4f, 0f), 2.3f, 1.3f, 12);
        p[_vWood].Box(at + new Vector3(8f, 1.3f, 0f), new Vector3(3f, 1.8f, 3.4f));                                   // the cabin
        p[_vLit].Box(at + new Vector3(8f, 1.5f, 1.72f), new Vector3(1.2f, 0.6f, 0.04f));
        p[_vSlate].Box(at + new Vector3(8f, 2.3f, 0f), new Vector3(3.4f, 0.15f, 3.8f));
        p[_vIron].Cylinder(at + new Vector3(9f, 2.3f, -1f), 0.18f, 1.4f, 8);
        p.Done(0);
        V2Smoke(g, "Barge Stove Smoke", at + new Vector3(9f, 3.8f, -1f), 0.35f);
        V2Light(g, "Barge Cabin Light", at + new Vector3(8f, 1.6f, 2.4f), Warm, 6f, 1.4f);
    }

    // =====================================================================================================  rolling stock

    static void V2Train(Transform g)
    {
        // the train that brought the party: a coach rake on T1 at the platform, the engine at the east end facing east
        float z = V2TZ[0];
        for (int i = 0; i < 3; i++)
        {
            float cx = -32f + i * 15.4f;
            var p = new VP(g, "Coach " + (i + 1), new Vector3(cx, 0f, z));
            p[_vIron].Box(new Vector3(cx, 0.75f, z), new Vector3(14.6f, 0.5f, 2.6f));                             // frame
            p[_vDarkWood].Box(new Vector3(cx, 2.3f, z), new Vector3(14.4f, 2.6f, 2.8f));                          // body
            p[_vSlate].SlopedSlab(new Vector3(cx, 3.75f, z), new Vector2(14.6f, 3f), 0.12f, 0f);
            p[_vSlate].Box(new Vector3(cx, 3.95f, z), new Vector3(14.6f, 0.3f, 1.8f));
            for (float x = cx - 6f; x <= cx + 6.01f; x += 1.5f)
            {
                bool lit = _v2Rnd.NextDouble() < 0.65;
                p[lit ? _vLit : _vWin].Box(new Vector3(x, 2.6f, z - 1.405f), new Vector3(0.9f, 0.8f, 0.02f));
                p[lit ? _vLit : _vWin].Box(new Vector3(x, 2.6f, z + 1.405f), new Vector3(0.9f, 0.8f, 0.02f));
            }
            p[_vBrass].Box(new Vector3(cx, 1.7f, z - 1.43f), new Vector3(13.8f, 0.05f, 0.03f));
            foreach (float w in new[] { -5f, -3.6f, 3.6f, 5f })
                foreach (float s in new[] { -0.72f, 0.72f })
                    p[_vIron].OBox(new Vector3(cx + w, 0.5f, z + s), new Vector3(0.9f, 0.9f, 0.12f), Quaternion.identity);
            p.Done(1);
        }
        // the engine (the project's locomotive model, the placeholder from v1), with steam
        var loco = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/MeshyImports/Industrial District/LOCOMOTIVE.obj");
        if (loco != null)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(loco);
            go.name = "Locomotive"; go.transform.SetParent(g, false);
            go.transform.localPosition = new Vector3(14.6f, 0.3f, z);
            var rs = go.GetComponentsInChildren<Renderer>();
            Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            bool alongX = b.size.x > b.size.z;
            go.transform.localRotation = Quaternion.Euler(0f, alongX ? 0f : 90f, 0f);
            rs = go.GetComponentsInChildren<Renderer>(); b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            float s = 15f / Mathf.Max(b.size.x, b.size.z);
            go.transform.localScale *= s;
            rs = go.GetComponentsInChildren<Renderer>(); b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            Vector3 want = V2OStation + new Vector3(14.6f, 0.32f, z);
            go.transform.position += new Vector3(want.x - b.center.x, want.y - b.min.y, want.z - b.center.z);
            VCol(g, "Locomotive Collider", new Vector3(14.6f, 2.2f, z), new Vector3(15f, 4.4f, 3f));
        }
        V2Smoke(g, "Engine Steam (stack)", new Vector3(19.5f, 5f, z), 1.4f, true);
        V2Smoke(g, "Engine Steam (low)", new Vector3(16.5f, 0.6f, z - 1.5f), 0.8f, true);
    }

    static void V2CoalWagons(Transform g)
    {
        float z = V2TZ[2];
        for (int i = 0; i < 6; i++)
        {
            float cx = 64f + i * 9.2f;
            if (cx > 108f && cx < 132f) cx += 0f;
            var p = new VP(g, "Coal Wagon " + (i + 1), new Vector3(cx, 0f, z));
            p[_vIron].Box(new Vector3(cx, 0.75f, z), new Vector3(8.2f, 0.4f, 2.5f));
            p[_vIron].Box(new Vector3(cx, 1.9f, z), new Vector3(8f, 1.9f, 2.7f));
            p[_vGrime].Box(new Vector3(cx, 1.9f, z), new Vector3(7.7f, 1.8f, 2.4f));
            p[_vCoal].Cone(new Vector3(cx, 2.6f, z), 1.6f, 0.8f, 10);
            p[_vCoal].Box(new Vector3(cx, 2.7f, z), new Vector3(7.6f, 0.2f, 2.3f));
            foreach (float w in new[] { -2.6f, 2.6f }) foreach (float s in new[] { -0.72f, 0.72f })
                    p[_vIron].Box(new Vector3(cx + w, 0.5f, z + s), new Vector3(0.9f, 0.9f, 0.12f));
            p.Done(1);
        }
        // a second rake waiting under the crane on T4
        for (int i = 0; i < 3; i++)
        {
            float cx = 106f + i * 9.2f; float z4 = V2TZ[3];
            var p = new VP(g, "Empty Wagon " + (i + 1), new Vector3(cx, 0f, z4));
            p[_vIron].Box(new Vector3(cx, 0.75f, z4), new Vector3(8.2f, 0.4f, 2.5f));
            p[_vIron].Box(new Vector3(cx, 1.9f, z4), new Vector3(8f, 1.9f, 2.7f));
            p[_vBlack].Box(new Vector3(cx, 2.75f, z4), new Vector3(7.6f, 0.1f, 2.3f));
            foreach (float w in new[] { -2.6f, 2.6f }) foreach (float s in new[] { -0.72f, 0.72f })
                    p[_vIron].Box(new Vector3(cx + w, 0.5f, z4 + s), new Vector3(0.9f, 0.9f, 0.12f));
            p.Done(1);
        }
    }

    // =====================================================================================================  dressing

    static void V2StationDressing(Transform g, Terrain terr)
    {
        // MEDIUM: the platform - benches, luggage, lamps, the porter's barrow
        Transform pl = Group(g, "Platform (medium)");
        foreach (float x in new[] { -40f, -12f, 2f, 16f })
            Prop(pl, "SM_WoodenBench_02_LOD1", "RetroPoliceStation", new Vector3(x, V2PH, -9.3f), 0f, 1f, true);
        V2Clutter(pl, "Luggage", new Vector3(8f, V2PH, -4.2f), 0f, 4, 1.4f);
        Prop(pl, "SM_WoodCart01", "MedievalLakesideTown", new Vector3(30f, V2PH, -5.5f), 80f, 0.9f, true);
        for (float x = -58f; x <= 48f; x += 26.5f) V2Lantern(pl, "Platform Lantern x" + x, new Vector3(x, V2PH, -3.1f), 0f, 3.6f);
        // HIGH: the dock and the quay - crates, sacks, barrels, pallets, ropes
        Transform dk = Group(g, "Dock and Quay (high)");
        var dock = new VP(dk, "Freight Dock", new Vector3(100f, 0f, -6.4f));
        dock[_vPlanks].Box(new Vector3(100f, V2PH - 0.03f, -6.4f), new Vector3(70f, 0.06f, 7.8f));
        dock[_vBrickDark].Box(new Vector3(100f, V2PH * 0.5f - 0.03f, -6.4f), new Vector3(70f, V2PH - 0.06f, 8f));
        dock.Done(0);
        VCol(dk, "Freight Dock Collider", new Vector3(100f, V2PH * 0.5f, -6.4f), new Vector3(70f, V2PH, 8f));
        for (int i = 0; i < 7; i++) V2Clutter(dk, "Dock Stack " + (i + 1), new Vector3(70f + i * 9f + VR(-1f, 1f), V2PH, -6.8f + VR(-1f, 1f)), VR(0f, 360f), 5, 1.8f);
        for (int i = 0; i < 6; i++) V2Clutter(dk, "Quay Stack " + (i + 1), new Vector3(-90f + i * 34f + VR(-3f, 3f), 0f, V2Quay + 3.2f + VR(0f, 0.8f)), VR(0f, 360f), 4, 1.6f);
        Prop(dk, "SM_Tarp_Barrels", "Cyberpunk Port City", new Vector3(122f, 0f, V2Quay + 4f), 20f, 1f, true);
        // HIGH: the coal hall front - wheelbarrows, tools, a brazier
        Transform ch = Group(g, "Coal Hall Front (high)");
        V2Clutter(ch, "Coal Hall Stack W", new Vector3(8f, 0f, 29f), 0f, 5, 2f);
        V2Clutter(ch, "Coal Hall Stack E", new Vector3(66f, 0f, 28.5f), 0f, 4, 1.6f);
        Prop(ch, "SM_ToolCart", null, new Vector3(28f, 0f, 29f), 180f, 1f, true);
        V2Brazier(ch, new Vector3(36f, 0f, 27f));
        V2Brazier(ch, new Vector3(112f, 0f, 32f));
        V2Brazier(dk, new Vector3(88f, 0f, V2Quay + 6f));
        // LOW: the open apron and the tracks - puddles, a lamp at each crossing, nothing in the way
        Transform ap = Group(g, "Apron (low)");
        for (int i = 0; i < 60; i++)
        {
            float x = VR(-140f, 150f), z = VR(V2Quay + 2f, 62f);
            if (z > -11f && z < 23f && _v2Rnd.NextDouble() < 0.7) continue;
            V2Puddle(ap, new Vector3(x, 0f, z), VR(0.6f, 2.2f));
        }
        foreach (var (x, z) in new[] { (-46f, 26f), (76f, -12.5f), (132f, 26f), (-46f, -12.5f), (-100f, 26f), (20f, 26f), (100f, 26f) })
            V2YardLamp(ap, "Yard Lamp " + x + "," + z, new Vector3(x, 0f, z), z > 0f ? 180f : 0f);
        // nature inside the yard (the user's industrial style): pines, bushes and rocks along the walls and the quay
        Transform nat = Group(g, "Nature in the Yard");
        foreach (var (x, z) in new[] { (-140f, 58f), (-126f, 44f), (-92f, 61f), (-60f, 62f), (4f, 60f), (106f, 56f), (162f, 60f), (-140f, -26f), (-128f, -31f), (-150f, 36f), (160f, 22f), (158f, -28f) })
        {
            var t = Prop(nat, _v2Rnd.NextDouble() < 0.75 ? "SM_TreeMid" : "SM_Tree_02", _v2Rnd.NextDouble() < 0.75 ? "FireWatchTower" : "StylizedCastleRuins", new Vector3(x, 0f, z), VR(0f, 360f), VR(0.7f, 1f), false);
            if (t != null) { var cc = t.AddComponent<CapsuleCollider>(); float s = Mathf.Max(0.01f, t.transform.lossyScale.x); cc.radius = 0.45f / s; cc.height = 4f / s; cc.center = new Vector3(0f, 2f / s, 0f); }
            Prop(nat, "SM_Bush", "FireWatchTower", new Vector3(x + VR(-2f, 2f), 0f, z + VR(-2f, 2f)), VR(0f, 360f), VR(0.8f, 1.2f), false);
        }
        foreach (var (x, z) in new[] { (-150f, 50f), (-110f, -28f), (150f, 62f), (-20f, 62f), (60f, -30f) })
            Prop(nat, "SM_rock0" + (1 + _v2Rnd.Next(5)), "DemonicVillage", new Vector3(x, 0f, z), VR(0f, 360f), VR(1f, 1.8f), true);
    }

    static void V2Brazier(Transform g, Vector3 at)
    {
        var p = new VP(g, "Brazier", at);
        p[_vIron].Cylinder(at, 0.38f, 0.9f, 10);
        p[_vGlow].Cylinder(at + Vector3.up * 0.86f, 0.33f, 0.06f, 10);
        p.Done(1);
        var fire = Place("Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Fire/CFXR Fire.prefab", g, at + Vector3.up * 0.95f, 0f, Vector3.one * 0.45f);
        if (fire) fire.isStatic = false;
        V2Light(g, "Brazier Light", at + Vector3.up * 1.4f, Fire, 7f, 2.6f);
        V2Smoke(g, "Brazier Smoke", at + Vector3.up * 1.6f, 0.2f);
    }

    // =====================================================================================================  people

    static void V2StationPeople(Transform g, Transform logic)
    {
        float y = V2PH;
        // the Supervisor waits at the office door; the party got off the train with Ivar
        var sup = V2Npc(g, "JB_Clerk", "Supervisor", new Vector3(-25.6f, y, -8.0f), 15f);
        Talk(sup, 2.4f,
             QE(2, 2, "Supervisor - Arrival", QuestDialogue.Action.CompleteObjective, "meet_supervisor"),
             QE(3, 3, "Supervisor - While Gunnar Investigates"),
             QE(4, 4, "Supervisor - Report", QuestDialogue.Action.CompleteObjective, "report_supervisor"),
             QE(5, 999, "Supervisor - The Road East"));
        var mads = Party(g, "Mads", new Vector3(-23.6f, y, -5.8f), 200f);
        var lead = QE(3, 3, "Mads - Gunnar Takes the Lead"); lead.worldFlag = "jbv2_lead_talk"; lead.flagMustBeSet = false; lead.setFlag = "jbv2_lead_talk";
        Talk(mads, 2f, QE(2, 2, "Mads - Station"), lead, QE(3, 3, "Mads - While Gunnar Investigates"), QE(4, 4, "Mads - Report"), QE(5, 999, "Mads - East"));
        V2Chain(logic, "Chain - Mads hands over to Gunnar", mads, QC(3, 3), "jbv2_lead_talk");
        Talk(Party(g, "Ingrid", new Vector3(-27.6f, y, -5.2f), 150f), 2f, QE(2, 2, "Ingrid - Jernborough"), QE(3, 3, "Ingrid - While Gunnar Investigates"), QE(4, 999, "Ingrid - Jernborough"));
        var gun = Party(g, "Gunnar", new Vector3(-21.4f, y, -7.0f), 250f);
        var back = QE(4, 4, "Gunnar - Back with the Party"); back.worldFlag = "jbv2_back_talk"; back.flagMustBeSet = false; back.setFlag = "jbv2_back_talk";
        Talk(gun, 2f, back, QE(2, 999, "Gunnar - Jernborough"));
        V2Chain(logic, "Chain - Gunnar reports to the party", gun, QC(4, 4), "jbv2_back_talk");
        V2Presence(logic, "Presence - Gunnar (not while the player is Gunnar)", QC(3, 3), true, gun);
        var ivar = V2IvarNpc(g, new Vector3(-22.4f, y, -5.6f), 215f);
        Talk(ivar, 2f, QE(3, 3, "Ivar - While Gunnar Investigates"));
        V2Presence(logic, "Presence - Ivar waits (while Gunnar investigates)", QC(3, 3), false, ivar);
        // the yard's people (density: a few on the platform, more at the dock, the coal hall and the depot)
        Talk(V2Npc(g, "JB_DockWorker", "Porter", new Vector3(28f, y, -4.6f), 290f), 2f, QE(2, 999, "Porter - Platform"));
        V2Npc(g, "JB_Soldier", "Platform Guard", new Vector3(-6f, y, -3.4f), 180f);
        V2Npc(g, "JB_Guard", "Station Guard", new Vector3(-40f, y, -9.6f), 20f);
        var barge = V2Npc(g, "JB_OldWorker", "Bargeman", new Vector3(105.5f, 0f, V2Quay + 1.6f), 190f);
        var bt = QE(3, 3, "Bargeman - Testimony"); bt.clue = V2ClueAsset("bargeman"); bt.worldFlag = "clue:bargeman"; bt.flagMustBeSet = false;
        Talk(barge, 2.2f, bt, QE(3, 999, "Bargeman - Again"));
        V2Npc(g, "JB_Worker1", "Crane Hand", new Vector3(116.2f, 0f, V2Quay + 4.2f), 230f);
        V2Npc(g, "JB_Labourer", "Dock Worker", new Vector3(84f, y, -4.4f), 150f);
        V2Npc(g, "JB_Worker2", "Dock Worker 2", new Vector3(96.5f, y, -8.6f), 20f);
        V2Npc(g, "JB_Worker3", "Coal Heaver", new Vector3(22f, 0f, 28.6f), 160f);
        V2Npc(g, "JB_WorkerWoman", "Coal Sorter", new Vector3(47f, 0f, 27.4f), 200f);
        V2Npc(g, "JB_Labourer", "Coal Heaver 2", new Vector3(73f, 0f, 22.2f), 90f);
        V2Npc(g, "JB_IronGuard", "Depot Guard", new Vector3(135.6f, 0f, 35.2f), 160f);
        V2Npc(g, "JB_Guard", "Lane Gate Guard", new Vector3(108.6f, 0f, V2WallZ - 2.2f), 160f);
        V2Npc(g, "JB_WorkerOld", "Signalman", new Vector3(-112.8f, 0f, 27.2f), 160f);
    }

    static GameObject V2IvarNpc(Transform g, Vector3 pos, float rotY)
    {
        const string path = "Assets/Prefabs/Player/World/Ivar.prefab";
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (src == null) return null;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(src);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        go.transform.SetParent(g, false);
        go.transform.localPosition = pos; go.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);
        go.transform.localScale = src.transform.localScale;
        go.name = "Ivar (waiting)"; go.tag = "Untagged";
        // the player prefab carries its camera rig: an NPC copy must not
        foreach (var cam in go.GetComponentsInChildren<Camera>(true)) if (cam != null && cam.gameObject != go) Object.DestroyImmediate(cam.gameObject);
        foreach (var al in go.GetComponentsInChildren<AudioListener>(true)) if (al != null) Object.DestroyImmediate(al);
        foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(mb);
        foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);
        var an = go.GetComponent<Animator>(); if (an != null) an.applyRootMotion = false;
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
        return go;
    }

    static void V2Chain(Transform parent, string name, GameObject npc, QuestCondition when, string unlessFlag)
    {
        if (npc == null) return;
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        var c = go.AddComponent<QuestChainTalk>();
        c.npc = npc.GetComponentInChildren<NPCDialogueTrigger>(true);
        c.when = when; c.unlessFlag = unlessFlag; c.delay = 0.7f;
    }

    // =====================================================================================================  clues

    static void V2StationClues(Transform g)
    {
        // the wagon ruts: dark wet grooves from the depot door west along the apron and north into the lane gate
        var pts = new[] { new Vector3(139f, 0f, 36.6f), new Vector3(136f, 0f, 32.8f), new Vector3(120f, 0f, 31.6f), new Vector3(113f, 0f, 36f), new Vector3(112.3f, 0f, 50f), new Vector3(112f, 0f, V2WallZ - 0.5f) };
        var ruts = new VP(g, "Wagon Ruts", pts[0]);
        var trace = new VP(g, "Instinct - Footprints", pts[0]);
        for (int i = 0; i < pts.Length - 1; i++)
        {
            Vector3 a = pts[i], b = pts[i + 1], d = b - a; float len = d.magnitude; Quaternion q = Quaternion.LookRotation(d / len);
            foreach (float s in new[] { -0.72f, 0.72f })
                for (float t = 0f; t < len; t += 1.1f)
                {
                    Vector3 c = a + d / len * (t + 0.55f) + q * new Vector3(s + VR(-0.04f, 0.04f), 0.025f, 0f);
                    ruts[_vMud].OBox(c, new Vector3(0.22f, 0.03f, 1.18f), q * Quaternion.Euler(0f, VR(-2f, 2f), 0f));
                }
            for (float t = 0.4f; t < len; t += 0.75f)
            {
                float side = ((int)(t / 0.75f) % 2 == 0) ? 0.25f : -0.25f;
                Vector3 c = a + d / len * t + q * new Vector3(side, 0.04f, 0f);
                trace[_vChalk].OBox(c, new Vector3(0.16f, 0.005f, 0.3f), q);
            }
        }
        ruts.Done(0).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        var tr = trace.Done(0);
        var fm = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Investigation/M_InstinctFootprint.mat");
        if (fm != null) tr.GetComponent<MeshRenderer>().sharedMaterial = fm;
        tr.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        var it = tr.AddComponent<InstinctTrace>(); it.when = QC(3, 3);
        V2Clue(g, "wagon_ruts", new Vector3(116f, 0.2f, 32.6f), 2.4f);
        V2Clue(g, "jammed_crane", new Vector3(115.2f, 1.9f, V2Quay + 3.2f), 2.2f);
        // the cut padlock by the depot door, the bolt cutters on their hook
        var pl = new VP(g, "Cut Padlock", new Vector3(143.4f, 0f, 37.3f));
        pl[_vIron].Box(new Vector3(143.4f, 0.04f, 36.9f), new Vector3(0.12f, 0.06f, 0.09f));
        pl[_vRail].OBox(new Vector3(143.5f, 0.06f, 37f), new Vector3(0.12f, 0.02f, 0.02f), Quaternion.Euler(0f, 30f, 0f));
        pl[_vIron].OBox(new Vector3(144.2f, 1.6f, 37.4f), new Vector3(0.06f, 0.7f, 0.06f), Quaternion.Euler(0f, 0f, 12f));
        pl[_vIron].OBox(new Vector3(144.35f, 1.6f, 37.4f), new Vector3(0.06f, 0.7f, 0.06f), Quaternion.Euler(0f, 0f, -12f));
        pl.Done(0);
        V2Clue(g, "cut_padlock", new Vector3(143.6f, 0.3f, 36.6f), 1.8f);
    }

    static void V2StationBounds(Transform logic)
    {
        // invisible walls: the quay edge (collider in the quay), the north wall (its own colliders), the two ends
        V2Fence(logic, "Bounds", new[]
        {
            new Vector3(-150f, 0f, V2Quay + 0.2f), new Vector3(-150f, 0f, V2WallZ + 0.9f), new Vector3(162f, 0f, V2WallZ + 0.9f), new Vector3(162f, 0f, V2Quay + 0.2f),
        }, true);
    }
    // =====================================================================================================  more yard buildings

    static void V2TrackZ(Transform g, string name, float x, float z0, float z1)
    {
        var p = new VP(g, name, new Vector3(x, 0f, (z0 + z1) * 0.5f));
        p[_vBallast].Box(new Vector3(x, 0.02f, (z0 + z1) * 0.5f), new Vector3(3.4f, 0.14f, z1 - z0));
        for (float z = z0 + 0.35f; z < z1; z += 0.68f) p[_vSleeper].Box(new Vector3(x + VR(-0.04f, 0.04f), 0.12f, z), new Vector3(2.6f, 0.12f, 0.24f));
        foreach (float s in new[] { -0.7175f, 0.7175f })
        {
            p[_vRail].Box(new Vector3(x + s, 0.2f, (z0 + z1) * 0.5f), new Vector3(0.15f, 0.03f, z1 - z0));
            p[_vRail].Box(new Vector3(x + s, 0.26f, (z0 + z1) * 0.5f), new Vector3(0.03f, 0.1f, z1 - z0));
            p[_vRail].Box(new Vector3(x + s, 0.32f, (z0 + z1) * 0.5f), new Vector3(0.07f, 0.04f, z1 - z0));
        }
        p.Done(0);
    }

    static void V2BoxVan(Transform g, string name, Vector3 c, Material body)
    {
        var p = new VP(g, name, c);
        p[_vIron].Box(c + new Vector3(0f, 0.75f, 0f), new Vector3(7.4f, 0.4f, 2.5f));
        p[body].Box(c + new Vector3(0f, 2.1f, 0f), new Vector3(7.2f, 2.3f, 2.6f));
        p[_vSlate].SlopedSlab(c + new Vector3(0f, 3.32f, 0f), new Vector2(7.4f, 2.8f), 0.1f, 0f);
        p[_vDarkWood].Box(c + new Vector3(0f, 2f, -1.32f), new Vector3(2f, 2.1f, 0.05f));
        p[_vIron].Box(c + new Vector3(0f, 3.1f, -1.36f), new Vector3(2.4f, 0.08f, 0.05f));
        foreach (float w in new[] { -2.4f, 2.4f }) foreach (float s in new[] { -0.72f, 0.72f })
                p[_vIron].Box(c + new Vector3(w, 0.5f, s), new Vector3(0.9f, 0.9f, 0.12f));
        p.Done(1);
    }

    static void V2StationMore(Transform g)
    {
        Transform m = Group(g, "Engine Shed and Workshops");
        // the engine shed: three roads in, a smoke vent ridge; the shunting engine's stub tracks
        Hall(m, "Engine Shed", V2OStation + new Vector3(-62f, 0f, 48f), 42f, 18f, 9f, 1, 0f, new HallOpt
        {
            rise = 3.6f, monitor = true, litWindows = 0.4f, plinthDown = 0.4f, downpipes = true,
            doors = new List<(int, float, float, float, int, float)> { (0, -14f, 4.6f, 6.2f, 2, 0f), (0, 0f, 4.6f, 6.2f, 3, 0f), (0, 14f, 4.6f, 6.2f, 2, 0f) },
        });
        foreach (float x in new[] { -76f, -62f, -48f }) V2TrackZ(m, "Shed Road x" + x, x, 21f, 40.5f);
        V2Chimney(m, "Engine Shed Stack", new Vector3(-84f, 0f, 55f), 1.1f, 22f);
        V2BoxVan(m, "Shunter Tender", new Vector3(-62f, 0f, 30f), _vBlack);
        // the wagon repair shop between the engine shed and the coal hall
        Hall(m, "Wagon Repair Shop", V2OStation + new Vector3(-14f, 0f, 47f), 26f, 15f, 7.5f, 1, 0f, new HallOpt
        {
            rise = 3f, litWindows = 0.5f, plinthDown = 0.4f, stacks = 1,
            doors = new List<(int, float, float, float, int, float)> { (0, -5f, 4.2f, 5f, 3, 0f), (0, 6f, 2f, 3f, 1, 0f) },
        });
        V2Clutter(m, "Repair Shop Yard", new Vector3(-4f, 0f, 37.5f), 0f, 6, 2.2f);
        Prop(m, "SM_WagonBroken", "DemonicVillage", new Vector3(-24f, 0f, 36f), 20f, 1.2f, true);
        Prop(m, "SM_WagonWheel", "DemonicVillage", new Vector3(-20f, 0f, 35.4f), 80f, 1.3f, false);
        // sleeper and rail stacks west of the shed (high density by the work places, nothing on the running lines)
        for (int i = 0; i < 5; i++)
        {
            float x = -132f + i * 6.5f, z = 44f + VR(-1f, 1f);
            var st = new VP(m, "Sleeper Stack " + (i + 1), new Vector3(x, 0f, z));
            int layers = 4 + _v2Rnd.Next(4);
            for (int l = 0; l < layers; l++)
                for (int k = 0; k < 5; k++)
                    if (l % 2 == 0) st[_vSleeper].Box(new Vector3(x - 1.1f + k * 0.55f, 0.12f + l * 0.24f, z), new Vector3(0.24f, 0.24f, 2.6f));
                    else st[_vSleeper].Box(new Vector3(x, 0.12f + l * 0.24f, z - 1.1f + k * 0.55f), new Vector3(2.6f, 0.24f, 0.24f));
            st.Done(1);
        }
        var rs = new VP(m, "Rail Stack", new Vector3(-118f, 0f, 54f));
        for (int l = 0; l < 3; l++) for (int k = 0; k < 6; k++) rs[_vRail].Box(new Vector3(-118f, 0.2f + l * 0.16f, 52.5f + k * 0.5f), new Vector3(12f, 0.14f, 0.14f));
        foreach (float x in new[] { -123f, -113f }) rs[_vDarkWood].Box(new Vector3(x, 0.08f, 54f), new Vector3(0.25f, 0.16f, 3.6f));
        rs.Done(1);
        Prop(m, "SM_WoodPile_01", "FireWatchTower", new Vector3(-104f, 0f, 56f), 0f, 1.4f, true);
        V2YardLamp(m, "Shed Lamp", new Vector3(-90f, 0f, 36f), 180f);
        V2YardLamp(m, "Repair Shop Lamp", new Vector3(-30f, 0f, 36f), 180f);
        // a rake of box vans waiting on T2 (the train that will not leave)
        for (int i = 0; i < 6; i++) V2BoxVan(m, "Box Van " + (i + 1), new Vector3(-128f + i * 8.2f, 0f, V2TZ[1]), i % 3 == 1 ? _vRed : _vDarkWood);
        // the quay buildings: a bonded store and the customs house, their fronts to the river
        Hall(m, "Bonded Store", V2OStation + new Vector3(-92f, 0f, -26.2f), 30f, 8f, 6.5f, 1, 0f, new HallOpt
        {
            rise = 2.6f, litWindows = 0.25f, plinthDown = 0.4f,
            doors = new List<(int, float, float, float, int, float)> { (0, -8f, 3f, 3.6f, 1, 0f), (0, 4f, 3f, 3.6f, 3, 0f) },
        });
        Hall(m, "Customs House", V2OStation + new Vector3(36f, 0f, -26.2f), 18f, 8f, 8f, 1, 0f, new HallOpt
        {
            rise = 3f, litWindows = 0.6f, archedWindows = true, plinthDown = 0.4f, stacks = 2, frontDoor = true,
        });
        V2Clutter(m, "Bonded Store Front", new Vector3(-100f, 0f, -31.4f), 0f, 4, 1.4f);
    }
}
