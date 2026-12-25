// Jernborough v2 - the railway checkpoint where the user laid the "WallEnd" cross wall (user's reference, 2026-12-20).
// On the user's WallEnd line (from the North Yard Wall out to the water, crossing the main line):
//  - a brick wall with brick piers, stone copings and barbed wire coils, as one object per run/pier/cap;
//  - the rail gate: two tall stone-capped gate piers, iron gate leaves swung open, a striped barrier boom lowered over the track;
//  - raised stone platforms on both sides of the track through the gate (ramps at the ends), a pedestrian iron gate on the
//    south platform, an archway on the north platform;
//  - a guard tower on the quay end (stone base, lit timber booth, slate pyramid roof);
//  - a stone pier base into the water with an iron palisade + barbed wire, a timber landing stage with steps beside it;
//  - lamp posts (the station's Platform Lantern), a home signal, a notice board, blank enamel plaques, bench, crates, barrels.
// Left out on purpose (user): the waiting shelter, sunken tracks, modern props, overhead wires, the far bridge.
// The user's WallEnd is switched off (not deleted). Replaces only its own root; OPEN scene, not saved.
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class JernboroughBuilder
{
    const string CPRoot = "North Yard Checkpoint";

    [MenuItem("Tools/SRPG/Jernborough v2/9. Checkpoint at WallEnd (rail gate, guard tower)")]
    public static void V2CheckpointMenu() { Debug.Log("[Jernborough v2] " + V2Checkpoint()); }

    public static string V2Checkpoint()
    {
        Scene scene = SceneManager.GetSceneByName("Jernborough");
        if (!scene.isLoaded) return "open the Jernborough scene first";
        Transform wallEnd = null, rails = null, gen = null; Terrain terr = null;
        foreach (GameObject r in scene.GetRootGameObjects())
        {
            if (terr == null) terr = r.GetComponentInChildren<Terrain>(true);
            if (r.name == "Jernborough v2 (generated)") gen = r.transform;
            if (r.name == CRRoot) rails = r.transform;
            foreach (Transform t in r.GetComponentsInChildren<Transform>(true)) if (t.name == "WallEnd") wallEnd = t;
        }
        if (wallEnd == null) return "WallEnd not found";

        string M(string n) => V2Dir + "/Materials/" + n + ".mat";
        Material Mat(string n) => AssetDatabase.LoadAssetAtPath<Material>(M(n));
        Material brick = Mat("V2_Brick"), brickDark = Mat("V2_BrickDark"), stone = Mat("V2_Stone"), paving = Mat("V2_PlatformTop"),
                 iron = Mat("V2_Iron"), slate = Mat("V2_Slate"), lit = Mat("V2_WindowLit"), dark = Mat("V2_DarkWood"),
                 planks = Mat("V2_Planks"), paper = Mat("V2_Paper"), door = Mat("V2_DoorWood"), plaster = Mat("V2_Plaster"), signal = Mat("V2_SignalRed");
        // the boom's red must not glow: own copy of the signal red without emission
        Material boomRed = Mat("V2_BoomRed");
        if (boomRed == null) { boomRed = new Material(signal) { name = "V2_BoomRed" }; boomRed.DisableKeyword("_EMISSION"); boomRed.SetColor("_EmissionColor", Color.black); boomRed.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack; AssetDatabase.CreateAsset(boomRed, M("V2_BoomRed")); }

        // ---- the user's wall line (first and last piece of WallEnd), in world xz
        var pieces = new List<Renderer>(wallEnd.GetComponentsInChildren<Renderer>(true));
        if (pieces.Count < 2) return "WallEnd has too few pieces";
        pieces.Sort((a, b) => a.bounds.center.z.CompareTo(b.bounds.center.z));
        Vector3 La = pieces[0].bounds.center, Lb = pieces[pieces.Count - 1].bounds.center; La.y = Lb.y = 0f;
        Vector3 u = (Lb - La).normalized;                 // along the wall, towards the water
        float Ground(Vector3 q) => terr != null ? terr.SampleHeight(q) + terr.transform.position.y : 0f;

        // the track centre where it crosses the line: rail vertices near the line
        Vector3 O = Vector3.zero; int on = 0;
        if (rails != null)
            foreach (MeshFilter mf in rails.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.name.StartsWith("Rail ") || !mf.gameObject.activeInHierarchy) continue;
                Vector3[] vs = mf.sharedMesh.vertices;
                for (int i = 0; i < vs.Length; i += 3)
                {
                    Vector3 w = mf.transform.TransformPoint(vs[i]); Vector3 f = w; f.y = 0f;
                    Vector3 rel = f - La; float along = Vector3.Dot(rel, u);
                    if ((rel - u * along).magnitude < 0.6f && w.y > 0.1f) { O += f; on++; }
                }
            }
        if (on == 0) return "no rail crosses the WallEnd line";
        O /= on; O = La + u * Vector3.Dot(O - La, u);
        float gy = Ground(O);
        O.y = gy;

        // the quay edge along the line (the first terrain hole) and the yard wall (WallEnd's first piece start)
        TerrainData td = terr.terrainData; int hr = td.holesResolution; bool[,] solid = td.GetHoles(0, 0, hr, hr);
        bool Hole(Vector3 w)
        {
            int ix = Mathf.FloorToInt((w.x - terr.transform.position.x) / td.size.x * hr), iz = Mathf.FloorToInt((w.z - terr.transform.position.z) / td.size.z * hr);
            return ix >= 0 && iz >= 0 && ix < hr && iz < hr && !solid[iz, ix];
        }
        float zq = 14f;
        for (float z = 3f; z < 40f; z += 0.25f) if (Hole(O + u * z)) { zq = z - 0.6f; break; }   // stay on the quay coping
        float zs = Vector3.Dot(new Vector3(pieces[0].bounds.center.x, 0f, pieces[0].bounds.min.z) - O, u) + 0.35f;   // just in front of the yard wall
        zs = Mathf.Max(zs, -60f);

        // ---- root (replace only ours), frame: local +Z along the wall to the water, local +X down the line (outside)
        foreach (GameObject r in scene.GetRootGameObjects()) if (r.name == CPRoot) Object.DestroyImmediate(r);
        var rootGo = new GameObject(CPRoot);
        SceneManager.MoveGameObjectToScene(rootGo, scene);
        Transform root = rootGo.transform;
        root.position = O; root.rotation = Quaternion.LookRotation(u, Vector3.up);
        _dockDir = V2Dir + "/Meshes/Jernborough Checkpoint";
        if (AssetDatabase.IsValidFolder(_dockDir)) AssetDatabase.DeleteAsset(_dockDir);
        System.IO.Directory.CreateDirectory(_dockDir); AssetDatabase.Refresh();
        _dockMeshes.Clear(); _crMeshCount = 0;
        var rnd = new System.Random(1220);

        const float WH = 3.0f, WT = 0.6f, PH = 3.5f, PW = 0.9f;   // wall height/thickness, pier height/width
        const float PlatTop = 0.8f, PlatIn = 1.65f, PlatLen = 14f;   // platform top, edge from the track centre, half length
        float zGateS = -2.5f, zGateN = 2.5f;                           // rail gate pier centres
        float zSouthOuter = -8.6f;                                     // pedestrian gate's outer pier
        float zTower1 = zq - 0.4f, zTower0 = zTower1 - 4.2f;           // guard tower on the quay end
        float zArch0 = zTower0 - 3.0f;                                 // archway on the north platform

        // ---- walls
        var walls = Group(root, "Wall");
        void Run(string name, float z0, float z1)
        {
            if (z1 - z0 < 0.4f) return;
            var g = Group(walls, name);
            Box(g, "Plinth", stone, new Vector3(0f, 0.2f, (z0 + z1) * 0.5f), new Vector3(WT + 0.16f, 0.4f, z1 - z0), true);
            Box(g, "Brickwork", brickDark, new Vector3(0f, 0.4f + (WH - 0.55f) * 0.5f, (z0 + z1) * 0.5f), new Vector3(WT, WH - 0.55f, z1 - z0), true);
            Box(g, "Coping", stone, new Vector3(0f, WH - 0.075f, (z0 + z1) * 0.5f), new Vector3(WT + 0.14f, 0.15f, z1 - z0 + 0.02f), false);
            BarbedWire(g, "Barbed Wire", iron, new Vector3(0f, WH + 0.24f, z0), new Vector3(0f, WH + 0.24f, z1));
            // piers along the run
            int n = Mathf.Max(1, Mathf.RoundToInt((z1 - z0) / 3.6f));
            for (int i = 1; i < n; i++) Pier(g, "Pier " + i, z0 + (z1 - z0) * i / n, PH, PW);
        }
        void Pier(Transform parent, string name, float z, float h, float w)
        {
            var p = Group(parent, name); p.localPosition = new Vector3(0f, 0f, z);
            Box(p, "Shaft", brick, new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, w), true);
            Box(p, "Cap", stone, new Vector3(0f, h + 0.09f, 0f), new Vector3(w + 0.2f, 0.18f, w + 0.2f), false);
            Pyramid(p, "Cap Top", stone, new Vector3(0f, h + 0.18f, 0f), w + 0.05f, w + 0.05f, 0.3f);
        }
        Run("Run South", zs, zSouthOuter - PW * 0.5f);
        Pier(walls, "Yard Corner Pier", zs + 0.2f, PH + 0.3f, PW + 0.1f);
        Pier(walls, "Pedestrian Gate Pier S", zSouthOuter, PH, PW);
        Pier(walls, "Rail Gate Pier S", zGateS, PH + 0.9f, PW + 0.3f);
        Pier(walls, "Rail Gate Pier N", zGateN, PH + 0.9f, PW + 0.3f);
        Run("Run North", zGateN + 0.6f, zArch0);
        Pier(walls, "Archway Pier", zArch0, PH, PW);
        // archway lintel over the north platform passage
        var arch = Group(walls, "Archway");
        Box(arch, "Lintel", brick, new Vector3(0f, PlatTop + 2.75f, (zArch0 + zTower0) * 0.5f), new Vector3(WT + 0.1f, 0.6f, zTower0 - zArch0), false);
        Box(arch, "Lintel Coping", stone, new Vector3(0f, PlatTop + 3.12f, (zArch0 + zTower0) * 0.5f), new Vector3(WT + 0.24f, 0.14f, zTower0 - zArch0 + 0.1f), false);
        // blank enamel plaques (no text: every in-game text is localised)
        foreach (var (z, side, w) in new[] { (zGateS, 1f, PW + 0.3f), (zGateN, -1f, PW + 0.3f), (zSouthOuter, 1f, PW), (zArch0, -1f, PW) })
        {
            var pl = Group(walls, "Plaque"); pl.localPosition = new Vector3(side * (w * 0.5f + 0.03f), PlatTop + 1.5f, z);
            Box(pl, "Board", plaster, Vector3.zero, new Vector3(0.03f, 0.5f, 0.7f), false);
            Box(pl, "Border", boomRed, new Vector3(side * -0.005f, 0f, 0f), new Vector3(0.025f, 0.58f, 0.78f), false);
        }

        // ---- platforms (both sides of the track, through the gate)
        var plats = Group(root, "Platforms");
        void Platform(string name, float zIn, float zOut, bool rampBoth)
        {
            float w = Mathf.Abs(zOut - zIn), zc = (zIn + zOut) * 0.5f, s = Mathf.Sign(zOut - zIn);
            var g = Group(plats, name);
            Box(g, "Body", stone, new Vector3(0f, PlatTop * 0.5f - 0.1f, zc), new Vector3(PlatLen * 2f, PlatTop - 0.2f + 0.2f, w), true);
            Box(g, "Paving", paving, new Vector3(0f, PlatTop - 0.05f, zc), new Vector3(PlatLen * 2f, 0.1f, w), true);
            Box(g, "Edge Coping", stone, new Vector3(0f, PlatTop - 0.04f, zIn + s * 0.25f), new Vector3(PlatLen * 2f + 0.02f, 0.14f, 0.55f), false);
            foreach (float x in new[] { -1f, 1f })
                RampPiece(g, x < 0 ? "Ramp W" : "Ramp E", paving, new Vector3(x * PlatLen, PlatTop, zc), new Vector3(x * (PlatLen + 3.2f), 0.02f, zc), w);
        }
        Platform("Platform South", -PlatIn, -8.9f, true);
        Platform("Platform North", PlatIn, zq - 0.1f, true);

        // ---- rail gate: a two-leaf sliding iron gate, parked open against the outer face of the north wall, + lowered boom
        var gate = Group(root, "Rail Gate");
        for (int i = 0; i < 2; i++)
        {
            var leaf = Group(gate, i == 0 ? "Sliding Leaf 1" : "Sliding Leaf 2");
            leaf.localPosition = new Vector3(0.42f + i * 0.1f, PlatTop, zGateN + 0.5f + i * 0.55f);
            IronGrille(leaf, iron, 0f, 0f, 2.6f, 2.1f, alongZ: true);
        }
        Box(gate, "Guide Rail", iron, new Vector3(0.47f, PlatTop + 2.75f, zGateN + 0.3f), new Vector3(0.1f, 0.1f, 5.6f), false);
        var boom = Group(gate, "Barrier Boom");
        boom.localPosition = new Vector3(1.6f, PlatTop, -3.1f);
        Box(boom, "Post", iron, new Vector3(0f, 0.55f, 0f), new Vector3(0.25f, 1.1f, 0.25f), true);
        Box(boom, "Counterweight", iron, new Vector3(0f, 1.0f, -0.55f), new Vector3(0.22f, 0.3f, 0.45f), false);
        float boomLen = 6.0f;
        for (int i = 0; i < Mathf.RoundToInt(boomLen / 0.5f); i++)
            Box(boom, "Stripe " + (i + 1), i % 2 == 0 ? boomRed : plaster, new Vector3(0f, 1.0f, 0.25f + i * 0.5f + 0.25f), new Vector3(0.09f, 0.09f, 0.5f), false);
        var bc = boom.gameObject.AddComponent<BoxCollider>(); bc.center = new Vector3(0f, 1.0f, 0.25f + boomLen * 0.5f); bc.size = new Vector3(0.12f, 0.12f, boomLen);
        Box(boom, "Rest Post", iron, new Vector3(0f, 0.47f, 6.35f), new Vector3(0.12f, 0.94f, 0.12f), true);

        // pedestrian gate across the south platform, one leaf half open
        var ped = Group(root, "Pedestrian Gate");
        ped.localPosition = new Vector3(0f, PlatTop, 0f);
        float pz0 = zSouthOuter + PW * 0.5f, pz1 = zGateS - (PW + 0.3f) * 0.5f, half = (pz1 - pz0) * 0.5f;
        var leafA = Group(ped, "Leaf A"); leafA.localPosition = new Vector3(0f, 0f, pz0);
        IronGrille(leafA, iron, 0f, 0f, 2.1f, half - 0.05f, alongZ: true);
        var leafB = Group(ped, "Leaf B"); leafB.localPosition = new Vector3(0f, 0f, pz1); leafB.localRotation = Quaternion.Euler(0f, -60f, 0f);
        IronGrille(leafB, iron, 0f, 0f, 2.1f, -(half - 0.05f), alongZ: true);

        // ---- guard tower on the quay end
        var tower = Group(root, "Guard Tower");
        tower.localPosition = new Vector3(0f, PlatTop, (zTower0 + zTower1) * 0.5f);
        float tw = zTower1 - zTower0, bh = 3.2f, bw = tw - 0.5f;
        Box(tower, "Base", stone, new Vector3(0f, bh * 0.5f - 0.4f, 0f), new Vector3(tw, bh + 0.8f, tw), true);
        Box(tower, "Base Band", stone, new Vector3(0f, bh, 0f), new Vector3(tw + 0.2f, 0.2f, tw + 0.2f), false);
        Box(tower, "Door", door, new Vector3(-tw * 0.5f - 0.02f, 1.05f, 0f), new Vector3(0.06f, 2.1f, 1.0f), false);
        Box(tower, "Door Frame", stone, new Vector3(-tw * 0.5f - 0.01f, 1.12f, 0f), new Vector3(0.06f, 2.35f, 1.3f), false);
        Box(tower, "Base Window", lit, new Vector3(0f, 1.9f, -tw * 0.5f - 0.02f), new Vector3(0.6f, 0.7f, 0.04f), false);
        var booth = Group(tower, "Booth"); booth.localPosition = new Vector3(0f, bh + 0.1f, 0f);
        Box(booth, "Floor", dark, new Vector3(0f, 0.05f, 0f), new Vector3(bw + 0.3f, 0.1f, bw + 0.3f), false);
        Box(booth, "Sill Wall", planks, new Vector3(0f, 0.55f, 0f), new Vector3(bw, 0.9f, bw), false);
        Box(booth, "Windows", lit, new Vector3(0f, 1.55f, 0f), new Vector3(bw - 0.1f, 1.1f, bw - 0.1f), false);
        foreach (float cx in new[] { -1f, 1f }) foreach (float cz in new[] { -1f, 1f })
            Box(booth, "Corner Post", dark, new Vector3(cx * bw * 0.5f, 1.15f, cz * bw * 0.5f), new Vector3(0.16f, 2.3f, 0.16f), false);
        foreach (float c in new[] { -1f, 0f, 1f })
        {
            Box(booth, "Mullion X", dark, new Vector3(c * bw * 0.25f, 1.55f, bw * 0.5f + 0.01f), new Vector3(0.07f, 1.1f, 0.05f), false);
            Box(booth, "Mullion X", dark, new Vector3(c * bw * 0.25f, 1.55f, -bw * 0.5f - 0.01f), new Vector3(0.07f, 1.1f, 0.05f), false);
            Box(booth, "Mullion Z", dark, new Vector3(bw * 0.5f + 0.01f, 1.55f, c * bw * 0.25f), new Vector3(0.05f, 1.1f, 0.07f), false);
            Box(booth, "Mullion Z", dark, new Vector3(-bw * 0.5f - 0.01f, 1.55f, c * bw * 0.25f), new Vector3(0.05f, 1.1f, 0.07f), false);
        }
        Box(booth, "Top Beam", dark, new Vector3(0f, 2.2f, 0f), new Vector3(bw + 0.1f, 0.2f, bw + 0.1f), false);
        Box(booth, "Eaves", dark, new Vector3(0f, 2.33f, 0f), new Vector3(bw + 1.0f, 0.08f, bw + 1.0f), false);
        Pyramid(booth, "Roof", slate, new Vector3(0f, 2.37f, 0f), bw + 1.0f, bw + 1.0f, 1.5f);
        Box(booth, "Finial", iron, new Vector3(0f, 3.95f, 0f), new Vector3(0.06f, 0.4f, 0.06f), false);
        Box(booth, "Lamp", lit, new Vector3(bw * 0.5f + 0.25f, 2.0f, 0f), new Vector3(0.18f, 0.25f, 0.18f), false);
        var lgo = new GameObject("Booth Light"); lgo.transform.SetParent(booth, false); lgo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
        var bl = lgo.AddComponent<Light>(); bl.type = LightType.Point; bl.color = new Color(1f, 0.72f, 0.42f); bl.intensity = 2.2f; bl.range = 9f; bl.shadows = LightShadows.None;

        // ---- stone pier base into the water with an iron palisade on it, and a landing stage beside it
        var sea = Group(root, "Water Barrier");
        float zb0 = zq - 0.6f, zb1 = zq + 6.5f;
        Box(sea, "Stone Base", stone, new Vector3(0f, PlatTop * 0.5f - 1.6f, (zb0 + zb1) * 0.5f), new Vector3(2.6f, PlatTop + 3.2f, zb1 - zb0), true);
        Box(sea, "Base Coping", stone, new Vector3(0f, PlatTop + 0.06f, (zb0 + zb1) * 0.5f), new Vector3(2.8f, 0.12f, zb1 - zb0 + 0.2f), false);
        var pal = Group(sea, "Palisade"); pal.localPosition = new Vector3(0f, PlatTop + 0.12f, 0f);
        int panels = Mathf.Max(1, Mathf.RoundToInt((zb1 - 0.3f - zTower1) / 2.4f));
        float pstep = (zb1 - 0.3f - zTower1) / panels;
        for (int i = 0; i < panels; i++)
        {
            var pg = Group(pal, "Panel " + (i + 1)); pg.localPosition = new Vector3(0f, 0f, zTower1 + i * pstep);
            IronGrille(pg, iron, 0f, 0f, 2.6f, pstep, alongZ: true);
            Box(pg, "Post", iron, new Vector3(0f, 1.4f, pstep), new Vector3(0.1f, 2.8f, 0.1f), true);
        }
        var pc = pal.gameObject.AddComponent<BoxCollider>(); pc.center = new Vector3(0f, 1.3f, (zTower1 + zb1) * 0.5f); pc.size = new Vector3(0.2f, 2.6f, zb1 - zTower1);
        BarbedWire(pal, "Barbed Wire", iron, new Vector3(0f, 2.85f, zTower1), new Vector3(0f, 2.85f, zb1 - 0.3f));
        // landing stage (outside, +X side) with steps down from the quay
        var stage = Group(sea, "Landing Stage");
        // steps from the platform edge down to a deck just above the water
        float deckY = -0.35f - gy;
        const int steps = 6; const float run = 0.3f;
        float stairZ0 = zq - 0.1f, sx0 = 1.6f, sx1 = 5.6f, sz0 = stairZ0 + steps * run, sz1 = sz0 + 4.5f;
        for (int i = 0; i < steps; i++)
        {
            float top = PlatTop - (i + 1) * (PlatTop - deckY) / (steps + 1);
            Box(stage, "Step " + (i + 1), planks, new Vector3(2.6f, top - 0.04f, stairZ0 + (i + 0.5f) * run), new Vector3(1.6f, 0.08f, run + 0.02f), true);
            Box(stage, "Step Riser " + (i + 1), dark, new Vector3(2.6f, top - 0.5f, stairZ0 + (i + 0.5f) * run + run * 0.4f), new Vector3(1.5f, 0.9f, 0.05f), false);
        }
        foreach (float x in new[] { 1.75f, 3.45f })
            Box(stage, "Stair Rail", dark, new Vector3(x, PlatTop * 0.5f + 0.55f, stairZ0 + steps * run * 0.5f), new Vector3(0.07f, 0.07f, steps * run), false);
        Box(stage, "Deck", planks, new Vector3((sx0 + sx1) * 0.5f, deckY, (sz0 + sz1) * 0.5f), new Vector3(sx1 - sx0, 0.1f, sz1 - sz0), true);
        for (float x = sx0 + 0.3f; x <= sx1; x += 1.8f) foreach (float z in new[] { sz0 + 0.2f, sz1 - 0.2f })
            Box(stage, "Pile", dark, new Vector3(x, deckY - 0.8f, z), new Vector3(0.22f, 2.6f, 0.22f), false);
        Box(stage, "Bollard Pile", dark, new Vector3(sx1 - 0.2f, deckY + 0.5f, sz1 - 0.2f), new Vector3(0.26f, 1.0f, 0.26f), true);
        Box(stage, "Handrail", dark, new Vector3(sx1 - 0.05f, deckY + 0.9f, (sz0 + sz1) * 0.5f), new Vector3(0.08f, 0.08f, sz1 - sz0), true);
        for (float z = sz0; z <= sz1 + 0.01f; z += (sz1 - sz0) / 3f)
            Box(stage, "Handrail Post", dark, new Vector3(sx1 - 0.05f, deckY + 0.45f, z), new Vector3(0.1f, 0.9f, 0.1f), false);

        // ---- dressing: lamps, signal, notice board, bench, crates, barrels
        var dress = Group(root, "Dressing");
        int lamps = 0;
        Transform lantern = gen != null ? gen.Find("Dressing/Platform (medium)/Platform Lantern x-5") : null;
        if (lantern != null)
            foreach (var (x, z) in new[] { (-6.5f, 2.6f), (6.5f, 2.6f), (-6.5f, -2.6f), (6.5f, -2.6f), (-1.6f, zArch0 - 0.6f) })
            {
                var l = Object.Instantiate(lantern.gameObject, dress);
                l.name = "Checkpoint Lantern " + (++lamps);
                l.transform.position = root.TransformPoint(new Vector3(x, PlatTop, z));
                l.transform.rotation = root.rotation * Quaternion.Euler(0f, z > 0 ? 180f : 0f, 0f);
            }
        // home signal on the outside, beside the line
        var sig = Group(dress, "Home Signal"); sig.localPosition = new Vector3(16.5f, 0f, -2.6f);
        Box(sig, "Post", iron, new Vector3(0f, 2.4f, 0f), new Vector3(0.16f, 4.8f, 0.16f), true);
        Box(sig, "Head", iron, new Vector3(0f, 4.4f, 0.2f), new Vector3(0.4f, 0.7f, 0.3f), false);
        Box(sig, "Lamp Red", signal, new Vector3(-0.21f, 4.55f, 0.2f), new Vector3(0.02f, 0.18f, 0.18f), false);
        Box(sig, "Lamp Dark", iron, new Vector3(-0.21f, 4.25f, 0.2f), new Vector3(0.02f, 0.18f, 0.18f), false);
        Box(sig, "Ladder", iron, new Vector3(0.12f, 2.0f, 0f), new Vector3(0.04f, 4.0f, 0.3f), false);
        var sl = new GameObject("Signal Light"); sl.transform.SetParent(sig, false); sl.transform.localPosition = new Vector3(-0.5f, 4.55f, 0.2f);
        var sli = sl.AddComponent<Light>(); sli.type = LightType.Point; sli.color = new Color(1f, 0.15f, 0.08f); sli.intensity = 1.5f; sli.range = 4f; sli.shadows = LightShadows.None;
        // notice board on the north platform, against the wall (inside)
        var nb = Group(dress, "Notice Board"); nb.localPosition = new Vector3(-0.36f, PlatTop, (zGateN + zArch0) * 0.5f + 0.4f);
        Box(nb, "Board", dark, new Vector3(-0.05f, 1.45f, 0f), new Vector3(0.08f, 1.0f, 1.6f), false);
        Box(nb, "Hood", dark, new Vector3(-0.15f, 2.02f, 0f), new Vector3(0.3f, 0.06f, 1.75f), false);
        for (int i = 0; i < 4; i++)
            Box(nb, "Sheet " + (i + 1), paper, new Vector3(-0.11f, 1.3f + (i % 2) * 0.38f, -0.45f + (i / 2) * 0.85f + ((float)rnd.NextDouble() - 0.5f) * 0.08f), new Vector3(0.01f, 0.32f, 0.26f), false);
        // bench, crates, barrels (the station's own props)
        void Prop(string path, string name, Vector3 local, float yaw)
        {
            Transform src = gen != null ? gen.Find(path) : null; if (src == null) return;
            var p = Object.Instantiate(src.gameObject, dress); p.name = name;
            p.transform.position = root.TransformPoint(local); p.transform.rotation = root.rotation * Quaternion.Euler(0f, yaw, 0f);
        }
        Prop("Dressing/Platform (medium)/SM_WoodenBench_02_LOD1", "Bench", new Vector3(-9.5f, PlatTop, zq - 1.4f), 180f);
        Prop("Dressing/Platform (medium)/SM_WoodenBench_02_LOD1", "Bench", new Vector3(-9.5f, PlatTop, -7.9f), 0f);
        string crate = "Buildings/Engine Shed and Workshops/Repair Shop Yard/SM_Crate", barrel = "Buildings/Engine Shed and Workshops/Bonded Store Front/SM_Barrel_01";
        Prop(crate, "Crate", new Vector3(-12.0f, PlatTop, -6.8f), 8f);
        Prop(crate, "Crate", new Vector3(-12.1f, PlatTop + 0.62f, -6.8f), 33f);
        Prop(crate, "Crate", new Vector3(-12.9f, PlatTop, -5.6f), -12f);
        Prop(barrel, "Barrel", new Vector3(-3.0f, PlatTop, -7.6f), 0f);
        Prop(barrel, "Barrel", new Vector3(-3.7f, PlatTop, -7.9f), 40f);
        Prop(barrel, "Barrel", new Vector3(3.2f, PlatTop, zq - 1.0f), 15f);
        Prop(crate, "Crate", new Vector3(4.2f, PlatTop, zq - 1.2f), 5f);

        // the user's cross wall is replaced by this (switched off, not deleted)
        if (wallEnd.gameObject.activeSelf) { Undo.RecordObject(wallEnd.gameObject, "Checkpoint"); wallEnd.gameObject.SetActive(false); }

        AssetDatabase.SaveAssets();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        return $"checkpoint at {O:F1} (wall {zs:0.0} .. quay {zq:0.0} m along the WallEnd line); {lamps} lamps; WallEnd switched off (scene not saved)";
    }

    // an iron grille: frame + vertical bars (bars merged into one mesh), from (x0 or z0) spanning len along X (or Z), height h
    static void IronGrille(Transform parent, Material iron, float a0, float a1, float h, float len, bool alongZ = false)
    {
        float L = Mathf.Abs(len), s = Mathf.Sign(len);
        Vector3 Ax(float a, float y, float off) => alongZ ? new Vector3(off, y, a) : new Vector3(a, y, off);
        Vector3 Sz(float along, float y, float t) => alongZ ? new Vector3(t, y, along) : new Vector3(along, y, t);
        Box(parent, "Rail Top", iron, Ax(a0 + s * L * 0.5f, h - 0.05f, 0f), Sz(L, 0.07f, 0.06f), false);
        Box(parent, "Rail Mid", iron, Ax(a0 + s * L * 0.5f, h * 0.45f, 0f), Sz(L, 0.05f, 0.05f), false);
        Box(parent, "Rail Bottom", iron, Ax(a0 + s * L * 0.5f, 0.12f, 0f), Sz(L, 0.06f, 0.06f), false);
        Box(parent, "Stile", iron, Ax(a0, h * 0.5f, 0f), Sz(0.08f, h, 0.08f), false);
        Box(parent, "Stile End", iron, Ax(a0 + s * L, h * 0.5f, 0f), Sz(0.08f, h, 0.08f), false);
        // bars with spear tips, merged
        var combine = new List<CombineInstance>();
        Mesh bar = BoxMesh(new Vector3(0.025f, h + 0.15f, 0.025f)), tip = BoxMesh(new Vector3(0.05f, 0.1f, 0.05f));
        for (float t = 0.13f; t < L - 0.06f; t += 0.13f)
        {
            Vector3 c = Ax(a0 + s * t, (h + 0.15f) * 0.5f, 0f);
            combine.Add(new CombineInstance { mesh = bar, transform = Matrix4x4.Translate(c) });
            combine.Add(new CombineInstance { mesh = tip, transform = Matrix4x4.TRS(c + Vector3.up * ((h + 0.15f) * 0.5f + 0.03f), Quaternion.Euler(0f, 45f, 45f), Vector3.one) });
        }
        if (combine.Count == 0) return;
        var m = new Mesh { name = "Grille Bars", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.CombineMeshes(combine.ToArray(), true, true);
        AssetDatabase.CreateAsset(m, _dockDir + "/Grille_" + (_crMeshCount++) + ".asset");
        var g = new GameObject("Bars"); g.transform.SetParent(parent, false);
        g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterial = iron; g.isStatic = true;
    }

    // a coil of barbed wire (helix tube) from a to b in parent space, one object
    static void BarbedWire(Transform parent, string name, Material iron, Vector3 a, Vector3 b)
    {
        Vector3 d = b - a; float L = d.magnitude; if (L < 0.2f) return;
        Vector3 f = d / L, s = Vector3.Cross(Vector3.up, f).normalized; if (s.sqrMagnitude < 0.5f) s = Vector3.right;
        Vector3 up = Vector3.Cross(f, s);
        const float R = 0.22f, pitch = 0.16f, tube = 0.007f; const int seg = 10;
        int n = Mathf.CeilToInt(L / pitch * seg);
        var v = new List<Vector3>(); var t = new List<int>();
        for (int i = 0; i <= n; i++)
        {
            float k = i / (float)n, ang = k * (L / pitch) * Mathf.PI * 2f;
            Vector3 c = a + d * k + (s * Mathf.Cos(ang) + up * Mathf.Sin(ang)) * R;
            for (int j = 0; j < 3; j++) { float q = j * Mathf.PI * 2f / 3f; v.Add(c + (s * Mathf.Cos(q) + up * Mathf.Sin(q)) * tube + f * 0f); }
            // barbs every few steps
            if (i % 4 == 0) { int bi = v.Count; Vector3 dir = (s * Mathf.Cos(ang + 1.3f) + up * Mathf.Sin(ang + 1.3f)); v.Add(c); v.Add(c + dir * 0.035f + f * 0.005f); v.Add(c + f * 0.012f); t.Add(bi); t.Add(bi + 1); t.Add(bi + 2); t.Add(bi); t.Add(bi + 2); t.Add(bi + 1); }
        }
        // tube faces: rings are 3 verts at known positions; recompute indices skipping barb verts
        var rings = new List<int>(); int idx = 0;
        for (int i = 0; i <= n; i++) { rings.Add(idx); idx += 3; if (i % 4 == 0) idx += 3; }
        for (int i = 0; i < n; i++)
            for (int j = 0; j < 3; j++)
            {
                int a0 = rings[i] + j, a1 = rings[i] + (j + 1) % 3, b0 = rings[i + 1] + j, b1 = rings[i + 1] + (j + 1) % 3;
                t.Add(a0); t.Add(b0); t.Add(a1); t.Add(a1); t.Add(b0); t.Add(b1);
            }
        var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
        AssetDatabase.CreateAsset(m, _dockDir + "/Wire_" + (_crMeshCount++) + ".asset");
        var g = new GameObject(name); g.transform.SetParent(parent, false);
        g.AddComponent<MeshFilter>().sharedMesh = m;
        var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = iron; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        g.isStatic = true;
    }

    // a four-sided pyramid (roof, pier cap) standing on base centre c, one object
    static void Pyramid(Transform parent, string name, Material m, Vector3 c, float w, float d, float h)
    {
        Vector3 p0 = new Vector3(-w * 0.5f, 0f, -d * 0.5f), p1 = new Vector3(w * 0.5f, 0f, -d * 0.5f), p2 = new Vector3(w * 0.5f, 0f, d * 0.5f), p3 = new Vector3(-w * 0.5f, 0f, d * 0.5f), top = new Vector3(0f, h, 0f);
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        void Tri(Vector3 a, Vector3 b)
        {
            int i = v.Count; Vector3 nr = Vector3.Cross(top - a, b - a).normalized; if (Vector3.Dot(nr, (a + b) * 0.5f) < 0f) nr = -nr;
            v.Add(a); v.Add(b); v.Add(top); n.Add(nr); n.Add(nr); n.Add(nr);
            float sl = Vector3.Distance((a + b) * 0.5f, top);
            uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(Vector3.Distance(a, b) / 2.5f, 0f)); uv.Add(new Vector2(Vector3.Distance(a, b) / 5f, sl / 2.5f));
            if (Vector3.Dot(Vector3.Cross(b - a, top - a), nr) > 0f) { t.Add(i); t.Add(i + 1); t.Add(i + 2); } else { t.Add(i); t.Add(i + 2); t.Add(i + 1); }
        }
        Tri(p0, p1); Tri(p1, p2); Tri(p2, p3); Tri(p3, p0);
        var mesh = SaveDockMesh(parent.name + "_" + name + "_" + w.ToString("0.##") + "x" + h.ToString("0.##"), v, n, uv, t);
        var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.localPosition = c;
        g.AddComponent<MeshFilter>().sharedMesh = mesh; g.AddComponent<MeshRenderer>().sharedMaterial = m; g.isStatic = true;
    }
}
