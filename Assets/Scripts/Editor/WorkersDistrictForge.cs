// Workers District - the blacksmith's yard (behind Smithy Row House, the walled yard with the forge and the smith).
// It was an empty dirt square with one small forge in the corner. Now it reads as a working forge yard:
//  - the canal mill drives it: a shaft along the north wall top with turning pinions, a pair of big gears on the wall;
//  - a copper steam boiler (ClockFactory) feeds a pipe to the forge hood; firebox glow, steam, gauge;
//  - an arms corner under a slate lean-to: weapons leaning on the wall, shields hung, workbench with tools, grindstone, lanterns;
//  - the back of the yard (outside the walkable RoadBounds) is the stockyard: wagon with cargo, twin steam tanks,
//    ore heaps, iron bar stack, barrels;
//  - the forge gets a flickering fire light, embers and chimney smoke.
// The path from the yard gate to the smith and the quest triggers stay clear. Built as its own prefab and scene
// object; the menu can switch it off again. Nothing of the scene is changed or deleted.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class WorkersDistrictBuilder
{
    const string ForgeInstance = "Workers District Forge Yard (Kitbash)";
    const string ForgePrefab = OutFolder + "/WorkersDistrict_ForgeYard.prefab";
    const string EmberMatPath = MatFolder + "/M_WD_Embers.mat";

    // yard frame: N0 on the north wall line at its west end, U along the wall (east), N into the yard (south)
    static readonly Vector3 YardN0 = new Vector3(-263.0f, 0f, -414.1f);
    static readonly Vector3 YardU = new Vector3(24.8f, 0f, -5.5f).normalized;
    static Vector3 YardN => new Vector3(YardU.z, 0f, -YardU.x);
    static Vector3 YP(float a, float b) => YardN0 + YardU * a + YardN * b;
    // the forge (old StoneForge): its hood and chimney top
    static Vector3 ForgeHearth => _forgeHearth;
    static Vector3 ForgeChimneyTop => _forgeChimneyTop;

    [MenuItem("Tools/Kirkestrand/Workers District/Forge Yard - Build & Place")]
    public static void ForgeMenu() { Debug.Log("[WorkersDistrictBuilder] " + BuildForgeYard()); }
    [MenuItem("Tools/Kirkestrand/Workers District/Forge Yard - Switch Off")]
    public static void ForgeOffMenu()
    {
        var scene = EditorSceneManager.GetSceneByName("Kirkestrand");
        foreach (var r in scene.GetRootGameObjects()) if (r.name == ForgeInstance) r.SetActive(false);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    public static string BuildForgeYard()
    {
        var scene = EditorSceneManager.GetSceneByName("Kirkestrand");
        if (!scene.isLoaded) return "Kirkestrand is not open";
        EnsureFolder(OutFolder); EnsureFolder(MatFolder); EnsureFolder(AnimFolder);
        _mods = null; _mats = new Dictionary<Material, Material>(); _litGlass = null; _props = new Dictionary<string, GameObject>();
        var c = new Life();
        ReadKeepClear(c, scene);
        var old = scene.GetRootGameObjects().Where(r => r.name == ForgeInstance).ToList();
        foreach (var r in old) r.SetActive(false);
        var root = new GameObject(ForgeInstance + " (building)");
        c.root = root.transform;
        int pieces;
        try
        {
            Physics.SyncTransforms();
            float floor = FloorAt(c, YP(8f, 8f), 3.5f);
            StoneForge(c, floor);
            ArmsCorner(c, floor);
            MillDrive(c, floor);
            Boiler(c, floor);
            Stockyard(c, floor);
            ForgeFire(c, floor);
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                bool moving = t.GetComponentInParent<Animator>() || t.GetComponent<ParticleSystem>() || t.GetComponent<Light>();
                t.gameObject.isStatic = !moving;
            }
            pieces = root.GetComponentsInChildren<MeshRenderer>(true).Length;
            root.name = ForgeInstance;
            PrefabUtility.SaveAsPrefabAsset(root, ForgePrefab, out bool ok);
            if (!ok) return "prefab save failed";
        }
        finally { Object.DestroyImmediate(root); }
        foreach (var r in old) Object.DestroyImmediate(r);
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ForgePrefab), scene);
        inst.name = ForgeInstance;
        // phase 4: the kitbashed stone forge replaces the Meshy one (switched off, not deleted)
        var meshyForge = FindInScene(scene, MeshyForgePath); if (meshyForge) meshyForge.SetActive(false);
        EditorSceneManager.MarkSceneDirty(scene);
        return $"forge yard placed: {pieces} renderers, steam {c.steam}\n{c.log}";
    }

    // ------------------------------------------------------------------ the arms corner under a lean-to
    static void ArmsCorner(Life c, float floor)
    {
        Vector3 U = YardU, N = YardN; const string G = "Forge Yard/Arms Corner";
        float postB = 3.5f, eave = 2.45f;
        // posts and the eave beam
        foreach (var a in new[] { 0.8f, 5.9f, 11.0f })
        {
            var post = Spawn(c, "SM_WoodBeam_01", G); if (!post) continue;
            post.transform.rotation = Quaternion.LookRotation(N);
            post.transform.localScale = new Vector3(1.5f, eave / 3f, 1.5f);
            Sit(post, YP(a, postB) + Vector3.up * floor); Solid(post);
        }
        var beam = Spawn(c, "SM_WoodBeam_01", G);
        if (beam)
        {
            beam.transform.rotation = Quaternion.FromToRotation(Vector3.up, U);
            beam.transform.localScale = new Vector3(1.4f, 10.8f / 3f, 1.4f);
            var bb = BB(beam); beam.transform.position += (YP(5.9f, postB) + Vector3.up * (floor + eave + 0.08f)) - bb.center;
        }
        // the slate lean-to: SM_RoofExtension01 is 6.76 long on its Z and slopes across its X
        var probe = PropPrefab("SM_RoofExtension01");
        bool highAtPlusX = probe && HighSidePlusX(probe);
        foreach (var a in new[] { 3.2f, 8.6f })
        {
            var roof = Spawn(c, "SM_RoofExtension01", G); if (!roof) continue;
            // local X has to point from the wall (high side) out into the yard (low side)
            roof.transform.rotation = Quaternion.LookRotation(highAtPlusX ? -U : U);
            roof.transform.localScale = new Vector3(1.75f, 0.33f, 5.5f / 6.76f);
            var rb = BB(roof);
            var want = YP(a, (postB + 0.35f) * 0.5f);
            roof.transform.position += new Vector3(want.x - rb.center.x, floor + eave - 0.05f - rb.min.y, want.z - rb.center.z);
        }
        // weapons leaning on the wall, shields hung above them
        string[] arms = { "SM_Halberd", "SM_Sword", "SM_Spear", "SM_Warhammer", "SM_Sword_Scabbard", "SM_Sword", "SM_Spear", "SM_Axe" };
        for (int i = 0; i < arms.Length; i++)
        {
            var w = Spawn(c, arms[i], G); if (!w) continue;
            var tilted = (Vector3.up * Mathf.Cos(13f * Mathf.Deg2Rad) - N * Mathf.Sin(13f * Mathf.Deg2Rad)).normalized;
            w.transform.rotation = Quaternion.FromToRotation(Vector3.up, tilted) * Quaternion.LookRotation(U) * Quaternion.Euler(0, (i % 2) * 180f, 0);
            float wb = BB(w).size.y;
            Sit(w, YP(1.4f + i * 0.55f, 0.36f + wb * 0.22f) + Vector3.up * floor);
        }
        string[] shields = { "SM_Round", "SM_Long", "SM_Round", "SM_Long" };
        for (int i = 0; i < shields.Length; i++)
        {
            var s = Spawn(c, shields[i], G); if (!s) continue;
            s.transform.rotation = Quaternion.LookRotation(U) * Quaternion.Euler(0, 0, (i - 1.5f) * 6f);
            OnWall(s, YP(1.9f + i * 1.15f, 0.31f), N, floor + 1.55f);
        }
        // workbench with tools
        var bench = Spawn(c, "SM_Table", G);
        if (bench)
        {
            bench.transform.rotation = Quaternion.LookRotation(-N);
            Sit(bench, YP(8.6f, 0.85f) + Vector3.up * floor); Solid(bench);
            float top = BB(bench).max.y;
            string[] tools = { "SM_Hammer_01", "SM_Hammer_02", "SM_Pot_Steel", "SM_Hammer_03", "SM_Bucket_01" };
            for (int i = 0; i < tools.Length; i++)
            {
                var t = Spawn(c, tools[i], G); if (!t) continue;
                t.transform.rotation = Quaternion.Euler(0, Yaw(U) + c.R() * 50f - 25f, 0);
                Sit(t, YP(7.6f + i * 0.48f, 0.8f + (i % 2) * 0.18f) + Vector3.up * top);
            }
        }
        var grind = Spawn(c, "SM_Grindstone", G);
        if (grind) { grind.transform.rotation = Quaternion.LookRotation(U); Sit(grind, YP(12.1f, 3.9f) + Vector3.up * floor); Solid(grind); }
        foreach (var a in new[] { 3.3f, 8.6f })
        {
            var l = Spawn(c, "SM_lantern", G); if (!l) continue;
            l.transform.localScale = Vector3.one * 1.6f;
            var lb = BB(l); var at = YP(a, postB - 0.05f) + Vector3.up * (floor + eave - 0.12f);
            l.transform.position += at - new Vector3(lb.center.x, lb.max.y, lb.center.z);
            AddLight(l, at + Vector3.down * 0.6f, 8f, 3.4f);
        }
        foreach (var (n, a, b) in new[] { ("SM_barrel", 11.9f, 1.0f), ("SM_Box02", 0.9f, 1.0f), ("SM_Wooden_Crate", 0.9f, 2.1f) })
        {
            var g = Spawn(c, n, G); if (!g) continue;
            g.transform.rotation = Quaternion.Euler(0, Yaw(U) + c.R() * 30f, 0);
            Sit(g, YP(a, b) + Vector3.up * floor); Solid(g);
        }
    }

    static bool HighSidePlusX(GameObject prefab)
    {
        var mf = prefab.GetComponentInChildren<MeshFilter>(); if (!mf || !mf.sharedMesh) return false;
        var v = mf.sharedMesh.vertices; float cx = mf.sharedMesh.bounds.center.x, hi = 0, lo = 0; int nh = 0, nl = 0;
        foreach (var p in v) { if (p.x > cx) { hi += p.y; nh++; } else { lo += p.y; nl++; } }
        return nh > 0 && nl > 0 && hi / nh > lo / nl;
    }

    // ------------------------------------------------------------------ the mill drive along the north wall
    static void MillDrive(Life c, float floor)
    {
        Vector3 U = YardU, N = YardN; const string G = "Forge Yard/Mill Drive";
        float shaftY = floor + 3.35f;
        var a0 = YP(0.3f, 0.05f) + Vector3.up * shaftY; var a1 = YP(16.4f, 0.05f) + Vector3.up * shaftY;
        PipeLine(c, "SM_Pipe_Medium_01", 4f, 0.55f, a0, a1, G);
        var fast = SpinController("WD_Spin_6s", 6f, 1f);
        var back = SpinController("WD_Spin_16s_Back", 16f, -1f);
        var mid = SpinController("WD_Spin_10s", 10f, 1f);
        // pinions on the shaft (axis along the wall)
        foreach (var a in new[] { 0.9f, 8.0f, 15.8f })
            YardSpinner(c, G, "Shaft Pinion", "SM_Pipe_Medium_Gear", YP(a, 0.05f) + Vector3.up * shaftY, U, Quaternion.Euler(0, 90f, 0), Vector3.one * 2f, fast);
        // the big gear pair on the yard face of the wall by the forge (axis into the wall), half of it above the wall top
        YardSpinner(c, G, "Wall Gear", "SM_BigClock_Gear_01", YP(13.4f, 0.48f) + Vector3.up * (floor + 2.75f), N, Quaternion.Euler(0, 90f, 0), Vector3.one * 0.78f, back);
        YardSpinner(c, G, "Wall Gear Small", "SM_BigClock_Gear_05", YP(15.45f, 0.42f) + Vector3.up * (floor + 3.45f), N, Quaternion.Euler(0, 90f, 0), Vector3.one * 0.85f, mid);
        // the drop from the shaft down into the forge's bellows
        PipeLine(c, "SM_Pipe_Medium_01", 4f, 0.55f, a1, YP(16.4f, 0.05f) + Vector3.up * (floor + 0.9f), G);
    }

    static void YardSpinner(Life c, string group, string name, string prefab, Vector3 at, Vector3 axis, Quaternion meshRot, Vector3 meshScale, RuntimeAnimatorController ctrl)
    {
        var pivot = new GameObject(name); pivot.transform.SetParent(Group(c, group), false);
        pivot.transform.SetPositionAndRotation(at, Quaternion.LookRotation(axis));
        var spin = new GameObject("Spin"); spin.transform.SetParent(pivot.transform, false);
        var an = spin.AddComponent<Animator>(); an.runtimeAnimatorController = ctrl; an.cullingMode = AnimatorCullingMode.CullCompletely;
        var g = Spawn(c, prefab, group); if (!g) return;
        g.transform.SetParent(spin.transform, false);
        g.transform.localRotation = meshRot; g.transform.localScale = meshScale; g.transform.localPosition = Vector3.zero;
        var b = BB(g); g.transform.position += at - b.center;
    }

    // ------------------------------------------------------------------ the boiler and its steam line to the forge
    static void Boiler(Life c, float floor)
    {
        Vector3 U = YardU, N = YardN; const string G = "Forge Yard/Boiler";
        var boiler = Spawn(c, "SM_Machinery_02", G); if (!boiler) return;
        boiler.transform.rotation = Quaternion.LookRotation(-N) * Quaternion.Euler(0, 35f, 0);
        boiler.transform.localScale = Vector3.one * 0.6f;
        var at = YP(22.4f, 11.2f) + Vector3.up * floor;
        Sit(boiler, at); Solid(boiler);
        var bb = BB(boiler);
        // firebox glow at its foot, facing the yard
        var fire = new GameObject("Firebox Glow"); fire.transform.SetParent(boiler.transform, true);
        fire.transform.position = new Vector3(bb.center.x, floor + 0.6f, bb.center.z) - N * (bb.extents.z + 0.4f) - U * 0.6f;
        var L = fire.AddComponent<Light>(); L.type = LightType.Point; L.color = new Color(1f, 0.42f, 0.14f); L.range = 5.5f; L.intensity = 3f; L.shadows = LightShadows.None;
        var ff = fire.AddComponent<Title.FireFlicker>(); ff.baseIntensity = 3f; ff.amount = 0.4f; ff.speed = 5f;
        Steam(c, new Vector3(bb.center.x, bb.max.y + 0.1f, bb.center.z), 0.6f, G);
        // the steam line overhead to the forge hood, with a gauge and a leak
        var p0 = new Vector3(bb.center.x, floor + 4.1f, bb.center.z) - N * 0.6f;
        var p1 = new Vector3(ForgeHearth.x, floor + 4.1f, ForgeHearth.z) + N * 0.8f;
        PipeLine(c, "SM_Pipe_Big_01", 4.04f, 0.32f, p0, p1, G);
        PipeLine(c, "SM_Pipe_Medium_01", 4f, 0.7f, new Vector3(p0.x, bb.max.y - 0.4f, p0.z), p0, G);
        var gauge = Spawn(c, "SM_Pipe_Big_Display", G);
        if (gauge) { gauge.transform.rotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, (p1 - p0).normalized)); gauge.transform.localScale = Vector3.one * 0.4f; gauge.transform.position = Vector3.Lerp(p0, p1, 0.45f); }
        Steam(c, Vector3.Lerp(p0, p1, 0.7f) + Vector3.up * 0.2f, 0.35f, G);
    }

    // ------------------------------------------------------------------ the stockyard along the back wall (outside the walkable bounds)
    static void Stockyard(Life c, float floor)
    {
        Vector3 U = YardU, N = YardN; const string G = "Forge Yard/Stockyard";
        var tanks = Spawn(c, "SM_Machinery_04", G);
        if (tanks)
        {
            tanks.transform.rotation = Quaternion.LookRotation(-N); tanks.transform.localScale = Vector3.one * 0.7f;
            Sit(tanks, YP(12.6f, 18.4f) + Vector3.up * floor); Solid(tanks);
            var tb = BB(tanks); Steam(c, new Vector3(tb.center.x, tb.max.y, tb.center.z) + U * 1.5f, 0.35f, G);
        }
        var wagon = Spawn(c, "SM_Wagon", G);
        if (wagon)
        {
            wagon.transform.rotation = Quaternion.LookRotation(-N) * Quaternion.Euler(0, 8f, 0);
            Sit(wagon, YP(4.6f, 18.0f) + Vector3.up * floor); Solid(wagon);
            var wb = BB(wagon); float bed = wb.min.y + 0.92f;
            string[] cargo = { "SM_Box01", "SM_Sack", "SM_Sack", "SM_Box02", "SM_Sack" };
            for (int i = 0; i < cargo.Length; i++)
            {
                var g = Spawn(c, cargo[i], G); if (!g) continue;
                g.transform.rotation = Quaternion.Euler(0, Yaw(U) + c.R() * 40f - 20f, 0);
                Sit(g, YP(3.2f + i * 0.62f, 17.8f + (i % 2) * 0.55f) + Vector3.up * bed);
            }
        }
        // ore heaps (the kit's mud pile, low and wide) and a stack of iron bars / beams
        foreach (var (a, b, s) in new[] { (18.6f, 17.4f, 0.42f), (20.4f, 18.6f, 0.32f) })
        {
            var heap = Spawn(c, "SM_Mudpile", G); if (!heap) continue;
            heap.transform.rotation = Quaternion.Euler(0, c.R() * 360f, 0); heap.transform.localScale = new Vector3(s, s * 0.8f, s);
            Sit(heap, YP(a, b) + Vector3.up * (floor - 0.15f));
        }
        for (int i = 0; i < 7; i++)
        {
            var bar = Spawn(c, "SM_Wood_01", G); if (!bar) continue;
            bar.transform.rotation = Quaternion.LookRotation(U);
            int row = i < 4 ? 0 : i < 6 ? 1 : 2; int k = i < 4 ? i : i < 6 ? i - 4 : 0;
            float off = (k - (row == 0 ? 1.5f : row == 1 ? 0.5f : 0f)) * 0.36f;
            var at = YP(23.0f, 18.9f + off) + Vector3.up * (floor + 0.11f + row * 0.21f);
            var bb = BB(bar); bar.transform.position += at - bb.center;
        }
        foreach (var (n, a, b) in new[] { ("SM_barrel", 16.2f, 18.0f), ("SM_barrel", 16.9f, 18.6f), ("PF_WaterBarrel_5", 9.0f, 16.6f), ("SM_Logs", 0.9f, 15.4f), ("SM_Box02", 24.6f, 16.6f) })
        {
            var g = Spawn(c, n, G); if (!g) continue;
            g.transform.rotation = Quaternion.Euler(0, c.R() * 360f, 0);
            var p = YP(a, b); if (!Free(c, p, 0.5f)) { Object.DestroyImmediate(g); continue; }
            Sit(g, p + Vector3.up * floor); Solid(g); c.used.Add((p, 0.6f));
        }
        // a lantern post over the stockyard
        var post = Spawn(c, "SM_WoodBeam_01", G);
        if (post)
        {
            post.transform.rotation = Quaternion.LookRotation(N); post.transform.localScale = new Vector3(1.5f, 1f, 1.5f);
            var pp = YP(9.0f, 15.6f); Sit(post, pp + Vector3.up * floor); Solid(post);
            var l = Spawn(c, "SM_lantern", G);
            if (l) { var lb = BB(l); var at = pp + Vector3.up * (floor + 2.9f) + N * 0.25f; l.transform.position += at - new Vector3(lb.center.x, lb.max.y, lb.center.z); AddLight(l, at + Vector3.down * 0.5f, 7f, 2.2f); }
        }
    }

    // ------------------------------------------------------------------ the forge itself: fire, embers, smoke, the quench barrel and the stump
    static void ForgeFire(Life c, float floor)
    {
        const string G = "Forge Yard/Forge";
        var fire = new GameObject("Forge Fire"); fire.transform.SetParent(Group(c, G), false); fire.transform.position = ForgeHearth;
        var L = fire.AddComponent<Light>(); L.type = LightType.Point; L.color = new Color(1f, 0.45f, 0.15f); L.range = 9f; L.intensity = 5f; L.shadows = LightShadows.None;
        var ff = fire.AddComponent<Title.FireFlicker>(); ff.baseIntensity = 5f; ff.amount = 0.35f; ff.speed = 6f;
        Embers(c, G, ForgeHearth + Vector3.down * 0.6f);
        Steam(c, ForgeChimneyTop, 0.8f, G);
        foreach (var (n, a, b) in new[] { ("PF_WaterBarrel_5", 22.6f, 6.6f), ("SM_ChoppingLog_AA", 21.4f, 7.3f) })
        {
            var g = Spawn(c, n, G); if (!g) continue;
            var p = YP(a, b); if (!Free(c, p, 0.4f)) { c.log.AppendLine("forge: " + n + " not free"); Object.DestroyImmediate(g); continue; }
            if (n == "SM_ChoppingLog_AA") g.transform.localScale = new Vector3(2.2f, 1.9f, 2.2f);
            Sit(g, p + Vector3.up * floor); Solid(g); c.used.Add((p, 0.5f));
            if (n == "SM_ChoppingLog_AA")
            {
                var hm = Spawn(c, "SM_Hammer_02", G);
                if (hm) { hm.transform.rotation = Quaternion.Euler(0, 40f, 0); Sit(hm, p + Vector3.up * BB(g).max.y); }
            }
        }
    }

    static void Embers(Life c, string group, Vector3 at)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(EmberMatPath);
        if (!mat)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            mat.SetFloat("_Surface", 1f); mat.SetFloat("_Blend", 2f);   // transparent, additive
            mat.SetColor("_BaseColor", new Color(1f, 0.55f, 0.18f, 1f));
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_ZWrite", 0f); mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); mat.renderQueue = 3000;
            AssetDatabase.CreateAsset(mat, EmberMatPath);
        }
        var go = new GameObject("Embers"); go.transform.SetParent(Group(c, group), false); go.transform.position = at;
        var ps = go.AddComponent<ParticleSystem>();
        var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.3f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.055f); m.maxParticles = 60; m.gravityModifier = -0.05f; m.simulationSpace = ParticleSystemSimulationSpace.World;
        m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.75f, 0.3f), new Color(1f, 0.35f, 0.08f));
        var em = ps.emission; em.rateOverTime = 9f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 18f; sh.radius = 0.35f; sh.rotation = new Vector3(-90f, 0, 0);
        var no = ps.noise; no.enabled = true; no.strength = 0.6f; no.frequency = 0.8f;
        var col = ps.colorOverLifetime; col.enabled = true;
        var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 0.6f), new GradientAlphaKey(0, 1) });
        col.color = gr;
        var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
    }
}
