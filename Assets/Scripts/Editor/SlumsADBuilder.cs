using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Rebuilds Kirkestrand's slums street from the hand-built street of the Abandoned District demo scene
/// (Assets/LeartesStudios/AbondonedDistrict/Scenes/OutdoorsScene.unity), pushed toward the project's references
/// (industrial-era slum: gas lamps, pipes on the facades, clotheslines over the alley, wet cobbles, smoke).
///  - copies the street block (AD x -2..58, z 16..56) without the modern pieces (AC, antennas, wires, lamp posts,
///    tyres, plastic barrels, fog planes); plastic trash bags become sacks, tyres crates/baskets, barrels wooden barrels;
///  - re-tints walls, cloths and doors with material copies (originals untouched);
///  - adds wall gas lamps with warm lights, facade pipes, clotheslines with laundry, chimneys with steam and a wet cobble floor;
///  - keeps the walk lane (RoadBounds "Cortiços", x -408.8..-401.2) free in the middle and gives colliders to what stays in it.
/// The block is rotated so its street (AD +X) runs along Kirkestrand's slums street (+Z, x = -405).
/// Output: Assets/Prefabs/Structures/SlumsAD/Slums_AbandonedDistrict.prefab (root carries the placement transform).
/// "Place" puts it in Kirkestrand and switches OFF (not deletes) the Meshy shacks it replaces.
/// </summary>
public static class SlumsADBuilder
{
    const string AdScene = "Assets/LeartesStudios/AbondonedDistrict/Scenes/OutdoorsScene.unity";
    const string KirkScene = "Assets/Scenes/Kirkestrand.unity";
    public const string Folder = "Assets/Prefabs/Structures/SlumsAD";
    const string MatFolder = Folder + "/Materials";
    public const string PrefabPath = Folder + "/Slums_AbandonedDistrict.prefab";
    public const string InstanceName = "Slums West Side (Abandoned District)";

    // AD block and its placement
    const float X0 = -2f, X1 = 58f, Z0 = 16f, Z1 = 56f;
    const float StreetZ = 34f;                         // AD street centre line
    static readonly Vector3 Target = new Vector3(-405f, 0.57f, -389f);
    static readonly Quaternion Rot = Quaternion.Euler(0f, -90f, 0f);
    // walk area in AD coordinates: the old lane (Kirk x -408.8..-401.2) widened west to the real walls (Kirk x -411.2)
    const float LaneZ0 = 30.2f, LaneZ1 = 40.2f;
    const float ClearZ0 = 32f, ClearZ1 = 36.5f;     // kept free of piles (Kirk x -407..-403)
    const float FloorZ0 = 24.5f, FloorZ1 = 44.5f;

    static readonly HashSet<string> Keep = new HashSet<string> { "Woods", "WindowsAndWalls", "TriangleFinishes", "Metals", "Doors", "CartonGarbages", "Clothes", "Foliage", "Bricks", "Dirt Decals", "ParticleSystems" };
    static readonly HashSet<string> Swap = new HashSet<string> { "TrashBags", "Tires", "WaterBarrels" };
    static readonly HashSet<string> Small = new HashSet<string> { "CartonGarbages", "Foliage", "Dirt Decals", "Bricks", "Props" };

    static readonly string[] Sacks = { "SM_Sack_01", "SM_Sack_02", "SM_Sack_03" };
    static readonly string[] Crates = { "SM_Crate_01", "SM_basket01", "SM_basket02", "SM_basket03", "SM_BasketCloth01", "SM_Bucket_01" };
    static readonly string[] Barrels = { "SM_Barrel_02", "SM_Barrel_3_01", "SM_Barrel_3_01" };
    static readonly string[] Laundry = { "SM_Cloth_A", "SM_Cloth_B", "SM_Cloth_E", "SM_Cloth_A" };

    [MenuItem("Tools/Kirkestrand/Slums/Build Abandoned District Street")]
    public static void BuildMenu() { Debug.Log("[SlumsADBuilder] " + Build()); }

    [MenuItem("Tools/Kirkestrand/Slums/Place Abandoned District Street In Kirkestrand")]
    public static void PlaceMenu() { Debug.Log("[SlumsADBuilder] " + Place()); }

    [MenuItem("Tools/Kirkestrand/Slums/Apply Atmosphere To Street Prefab")]
    public static void AtmosphereMenu() { Debug.Log("[SlumsADBuilder] " + ApplyAtmosphere()); }

    /// <summary>Re-applies only the mood pass (lit windows, street mist, URP steam, lamp colour) to the saved prefab.
    /// Touches the prefab asset and our own materials, never the Kirkestrand scene.</summary>
    public static string ApplyAtmosphere()
    {
        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        string log;
        try { log = Atmosphere(root.transform); PrefabUtility.SaveAsPrefabAsset(root, PrefabPath); }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        return log;
    }

    // ---------------------------------------------------------------- atmosphere
    // No camera in the game renders post-processing, so the mood is built from things that render on their own:
    // warm self-lit windows, low soft mist along the street, chimney steam on a URP particle material, warmer lamps.
    const string WinEmissive = "Color_80041a7351f84efebb9ff5c5ee32be98";
    static readonly Vector3 StreetA = new Vector3(-406f, 0.6f, -389f), StreetB = new Vector3(-406f, 0.6f, -330f);

    static string Atmosphere(Transform root)
    {
        int lit = 0, dark = 0, steam = 0, lamps = 0;
        // 1) windows: a share of them lit from inside, the rest dark. Decided per building piece so LODs agree.
        var litCopies = new Dictionary<Material, Material>();
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            var ms = r.sharedMaterials; bool changed = false;
            for (int i = 0; i < ms.Length; i++)
            {
                var m = ms[i]; if (!m || !m.shader || m.shader.name != "Shader Graphs/S_Windows") continue;
                var basis = m.name.EndsWith("_SlumsLit") ? AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "/" + m.name.Replace("_SlumsLit", "") + ".mat") ?? m : m;
                Transform piece = r.transform; while (piece.parent && piece.parent.parent && piece.parent.parent != root) piece = piece.parent;
                bool on = (Mathf.Abs(piece.name.GetHashCode()) % 100) < 45;
                var want = on ? LitWindow(basis, litCopies) : basis;
                if (want != m) { ms[i] = want; changed = true; }
                if (on) lit++; else dark++;
            }
            if (changed) r.sharedMaterials = ms;
        }
        // 2) chimney steam: the AD prefab uses a legacy particle shader that URP does not draw
        Material steamMat = null;
        foreach (var pr in root.GetComponentsInChildren<ParticleSystemRenderer>(true))
        {
            var m = pr.sharedMaterial; if (!m || !m.shader || !m.shader.name.StartsWith("Legacy Shaders/Particles")) continue;
            if (!steamMat) steamMat = UrpParticle(MatFolder + "/M_SlumsAD_Steam.mat", m.mainTexture, new Color(0.78f, 0.74f, 0.7f, 0.55f), 1.5f, 1f, 4f);
            pr.sharedMaterial = steamMat; steam++;
        }
        // 3) lamps: warm sodium-free oil light, a bit stronger and wider so each one pools on the cobbles
        foreach (var L in root.GetComponentsInChildren<Light>(true))
        {
            if (L.type != LightType.Point) continue;
            L.color = new Color(1f, 0.66f, 0.36f); L.intensity = 6.5f; L.range = 11f; lamps++;
        }
        // 4) street mist: a low, slow bank of soft cards hugging the cobbles (rebuilt each time: it is generated content)
        for (int i = root.childCount - 1; i >= 0; i--) if (root.GetChild(i).name == "Atmosphere_StreetMist") Object.DestroyImmediate(root.GetChild(i).gameObject);
        var mistGo = new GameObject("Atmosphere_StreetMist");
        mistGo.transform.SetParent(root, false);
        mistGo.transform.position = (StreetA + StreetB) * 0.5f + Vector3.up * 0.9f;
        mistGo.transform.rotation = Quaternion.identity;
        var ps = mistGo.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true; main.prewarm = true; main.duration = 20f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(18f, 26f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.18f);
        main.startSize = new ParticleSystem.MinMaxCurve(5f, 9f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.66f, 0.64f, 0.62f, 0.16f), new Color(0.72f, 0.66f, 0.58f, 0.24f));
        main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 60; main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        var em = ps.emission; em.rateOverTime = 2.6f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(11f, 0.6f, Vector3.Distance(StreetA, StreetB) + 4f);
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                                          new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);
        var rend = mistGo.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Billboard; rend.alignment = ParticleSystemRenderSpace.View;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; rend.receiveShadows = false; rend.maxParticleSize = 3f;
        var mistTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Cutscenes/ForestIntro/CityFog/Mist.png");
        rend.sharedMaterial = UrpParticle(MatFolder + "/M_SlumsAD_Mist.mat", mistTex, Color.white, 2f, 1.5f, 7f);
        return $"atmosphere: windows lit {lit} / dark {dark}, steam {steam}, lamps {lamps}, mist on";
    }

    static Material LitWindow(Material basis, Dictionary<Material, Material> cache)
    {
        if (cache.TryGetValue(basis, out var c)) return c;
        string baseName = basis.name.EndsWith("_Slums") ? basis.name : basis.name + "_Slums";
        string path = MatFolder + "/" + baseName + "Lit.mat";
        var copy = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!copy) { copy = new Material(basis) { name = baseName + "Lit" }; AssetDatabase.CreateAsset(copy, path); }
        else copy.CopyPropertiesFromMaterial(basis);
        copy.SetColor(WinEmissive, new Color(1.35f, 0.72f, 0.3f, 1f));
        copy.enableInstancing = true; EditorUtility.SetDirty(copy);
        cache[basis] = copy; return copy;
    }

    // URP Particles/Unlit, alpha blended, soft against geometry and fading when the camera is close (build-safe asset)
    static Material UrpParticle(string path, Texture tex, Color tint, float softFar, float camNear, float camFar)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(mat, path); }
        mat.SetTexture("_BaseMap", tex); mat.SetColor("_BaseColor", tint);
        mat.SetFloat("_Surface", 1f); mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f); mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        mat.SetFloat("_SoftParticlesEnabled", 1f); mat.EnableKeyword("_SOFTPARTICLES_ON");
        mat.SetFloat("_SoftParticlesNearFadeDistance", 0f); mat.SetFloat("_SoftParticlesFarFadeDistance", softFar);
        mat.SetVector("_SoftParticleFadeParams", new Vector4(0f, 1f / softFar, 0f, 0f));
        mat.SetFloat("_CameraFadingEnabled", 1f); mat.EnableKeyword("_FADING_ON");
        mat.SetFloat("_CameraNearFadeDistance", camNear); mat.SetFloat("_CameraFarFadeDistance", camFar);
        mat.SetVector("_CameraFadeParams", new Vector4(camNear, 1f / (camFar - camNear), 0f, 0f));
        EditorUtility.SetDirty(mat); return mat;
    }

    [MenuItem("Tools/Kirkestrand/Slums/Fix Dark Materials In Street Prefab")]
    public static void FixDarkMenu() { Debug.Log("[SlumsADBuilder] " + FixDarkMaterials()); }

    // The AD shadergraphs were authored for HDRP. Cloth and some wood/frames carry Metallic = 1, which HDRP lit
    // from its sky; in URP (no reflection probe here) a fully metallic surface renders black. Non-metal surfaces
    // get Metallic 0 on our own _Slums copies (the AD originals stay untouched). Edits the prefab asset only.
    const string ClothMetal = "Vector1_D6CC3BBF", PbrMetal = "Vector1_119DBA34";

    public static string FixDarkMaterials()
    {
        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        int fixedRenderers = 0; var touched = new HashSet<string>();
        try
        {
            var map = new Dictionary<Material, Material>();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                var ms = r.sharedMaterials; bool changed = false;
                for (int i = 0; i < ms.Length; i++)
                {
                    var m = ms[i]; if (!m) continue;
                    if (!map.TryGetValue(m, out var copy)) { copy = NonMetal(m); map[m] = copy; }
                    if (copy != m) { ms[i] = copy; changed = true; }
                    if (BrightenCloth(copy) || copy != m) touched.Add(copy.name);
                }
                if (changed) { r.sharedMaterials = ms; fixedRenderers++; }
            }
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        return "dark fix: repointed " + fixedRenderers + " renderers; materials " + string.Join(", ", touched);
    }

    // AD cloth textures are very dark; under URP ambient the tarps read as black holes. Lift the cloth tint (ColorVar)
    // to a minimum luminance so they read as dirty canvas. Idempotent; T_Sadas cloth (M_Cloth_06) is already bright.
    const string ClothTint = "Color_E282DEFF";
    const string ClothBaseTex = "Texture2D_3066BF96", ClothGlowTex = "Texture2D_C3FED43F", ClothGlow = "Vector1_8A33701F";
    static bool BrightenCloth(Material m)
    {
        if (!m || !m.shader || m.shader.name != "Shader Graphs/S_Basic_Colored" || !m.name.EndsWith("_Slums") || !m.HasProperty(ClothTint)) return false;
        bool bright = m.name.StartsWith("M_Cloth_06"), changed = false;
        // thin canvas lit by the sky from above: a faint self-glow of its own texture keeps the shaded underside from going black
        float glow = bright ? 0.15f : 0.35f;
        if (m.HasProperty(ClothGlowTex) && m.GetTexture(ClothGlowTex) != m.GetTexture(ClothBaseTex)) { m.SetTexture(ClothGlowTex, m.GetTexture(ClothBaseTex)); changed = true; }
        if (m.HasProperty(ClothGlow) && Mathf.Abs(m.GetFloat(ClothGlow) - glow) > 0.001f) { m.SetFloat(ClothGlow, glow); changed = true; }
        if (!bright)
        {
            float target = m.name.StartsWith("M_Cloth_10") ? 0.7f : 0.82f;
            var c = m.GetColor(ClothTint); float l = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
            if (l < target - 0.01f)
            {
                c *= target / Mathf.Max(l, 0.01f); c.r = Mathf.Min(c.r, 1f); c.g = Mathf.Min(c.g, 1f); c.b = Mathf.Min(c.b, 1f); c.a = 1f;
                m.SetColor(ClothTint, c); changed = true;
            }
        }
        if (changed) EditorUtility.SetDirty(m);
        return changed;
    }

    static bool IsMetalSurface(Material m) => m.name.StartsWith("M_Metal") || m.name.StartsWith("M_Rust") || m.name.StartsWith("M_Pipe");

    // returns a non-metal version of m (a _Slums copy, or m itself when it already is one / needs nothing)
    static Material NonMetal(Material m)
    {
        string sh = m.shader ? m.shader.name : "";
        string prop = sh == "Shader Graphs/S_Basic_Colored" ? ClothMetal : sh == "Shader Graphs/S_PBR_OPAQUE_ORM" ? PbrMetal : null;
        if (prop == null || IsMetalSurface(m) || !m.HasProperty(prop) || m.GetFloat(prop) < 0.05f) return m;
        Material copy = m;
        if (!m.name.EndsWith("_Slums"))
        {
            string path = MatFolder + "/" + m.name + "_Slums.mat";
            copy = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!copy) { copy = new Material(m) { name = m.name + "_Slums" }; AssetDatabase.CreateAsset(copy, path); }
            else copy.CopyPropertiesFromMaterial(m);
        }
        copy.SetFloat(prop, 0f); copy.enableInstancing = true; EditorUtility.SetDirty(copy);
        return copy;
    }

    class Ctx
    {
        public Scene prev; public PhysicsScene phys; public Transform root; public float gy;
        public Terrain kirk;
        public System.Random rnd = new System.Random(1211);
        public Dictionary<string, Transform> groups = new Dictionary<string, Transform>();
        public Dictionary<string, GameObject> cache = new Dictionary<string, GameObject>();
        public List<Collider> temp = new List<Collider>();
        public System.Text.StringBuilder log = new System.Text.StringBuilder();
        public int removed, swapped, lamps, pipes, lines, chimneys, colliders, snapped;
        public float R() => (float)rnd.NextDouble();
    }

    // =====================================================================
    public static string Build()
    {
        var kirkScene = SceneManager.GetSceneByPath(KirkScene);
        if (!kirkScene.isLoaded) return "open Kirkestrand first (the floor and props follow its terrain)";
        var c = new Ctx();
        foreach (var t in Terrain.activeTerrains)
            if (t.gameObject.scene == kirkScene && Inside(t, -405f, -360f)) c.kirk = t;
        if (!c.kirk) return "Kirkestrand terrain not found under the slums";

        EnsureFolder(Folder); EnsureFolder(MatFolder);
        c.prev = EditorSceneManager.OpenPreviewScene(AdScene);
        try
        {
            c.phys = c.prev.GetPhysicsScene();
            Terrain adT = null;
            foreach (var r in c.prev.GetRootGameObjects()) foreach (var t in r.GetComponentsInChildren<Terrain>(true)) adT = t;
            c.gy = adT ? adT.SampleHeight(new Vector3(28f, 0f, StreetZ)) + adT.transform.position.y : -11.18f;

            var rootGo = new GameObject("Slums_AbandonedDistrict"); SceneManager.MoveGameObjectToScene(rootGo, c.prev);
            c.root = rootGo.transform;

            Collect(c);
            ClearLane(c);
            Retint(c);
            // temporary colliders so the dressing can find the real walls
            foreach (var mr in c.root.GetComponentsInChildren<MeshRenderer>(true))
                if (!mr.GetComponent<Collider>() && mr.GetComponent<MeshFilter>() && mr.GetComponent<MeshFilter>().sharedMesh)
                    c.temp.Add(mr.gameObject.AddComponent<MeshCollider>());
            Physics.SyncTransforms();
            WallLamps(c);
            Pipes(c);
            Clotheslines(c);
            Chimneys(c);
            foreach (var col in c.temp) if (col) Object.DestroyImmediate(col);

            // to Kirkestrand: the root carries the placement, children keep AD coordinates
            c.root.SetPositionAndRotation(Target - Rot * new Vector3(X0, c.gy, StreetZ), Rot);
            Floor(c);
            Walkable(c);
            SnapSmall(c);
            LaneColliders(c);
            Statics(c);
            Atmosphere(c.root);

            long tris = 0; int rends = 0;
            var lodded = new HashSet<Renderer>();
            foreach (var lg in c.root.GetComponentsInChildren<LODGroup>(true)) { var lods = lg.GetLODs(); for (int i = 1; i < lods.Length; i++) foreach (var r in lods[i].renderers) if (r) lodded.Add(r); }
            foreach (var r in c.root.GetComponentsInChildren<Renderer>(true)) { if (lodded.Contains(r)) continue; rends++; var mf = r.GetComponent<MeshFilter>(); if (mf && mf.sharedMesh) for (int s = 0; s < mf.sharedMesh.subMeshCount; s++) tris += mf.sharedMesh.GetIndexCount(s) / 3; }
            PrefabUtility.SaveAsPrefabAsset(rootGo, PrefabPath, out bool ok);
            return $"saved {ok}: removed {c.removed}, swapped {c.swapped}, lamps {c.lamps}, pipe runs {c.pipes}, clotheslines {c.lines}, chimneys {c.chimneys}, lane colliders {c.colliders}, snapped {c.snapped}, renderers {rends}, tris {tris}\n{c.log}";
        }
        finally { EditorSceneManager.ClosePreviewScene(c.prev); }
    }

    public static string Place()
    {
        var scene = SceneManager.GetSceneByPath(KirkScene);
        if (!scene.isLoaded) return "open Kirkestrand first";
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (!pf) return "build the prefab first";
        foreach (var r in scene.GetRootGameObjects()) if (r.name == InstanceName) Object.DestroyImmediate(r);   // our own previous instance
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf, scene);
        inst.name = InstanceName;

        // switch off (never delete) the Meshy shacks inside the new block's footprint
        var foot = Rect.MinMaxRect(-427.5f, -390.5f, -386.5f, -328.5f);
        var off = new List<string>();
        foreach (var r in scene.GetRootGameObjects())
        {
            if (r == inst) continue;
            if (r.name == "Slums West Side")
            {
                foreach (Transform ch in r.transform)
                    if (ch.gameObject.activeSelf && InFoot(ch.gameObject, foot)) { ch.gameObject.SetActive(false); off.Add(ch.name); }
            }
            else if (r.name.StartsWith("Meshy_AI") && r.activeSelf && InFoot(r, foot)) { r.SetActive(false); off.Add(r.name); }
        }
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        return $"placed, saved {saved}; switched off {off.Count} Meshy pieces: {string.Join(", ", off)}";
    }

    static bool InFoot(GameObject g, Rect foot)
    {
        var rs = g.GetComponentsInChildren<Renderer>(true); if (rs.Length == 0) return false;
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        return foot.Contains(new Vector2(b.center.x, b.center.z));
    }

    // ---------------------------------------------------------------- block
    static void Collect(Ctx c)
    {
        foreach (var r in c.prev.GetRootGameObjects())
        {
            if (r.transform == c.root) continue;
            bool keep = Keep.Contains(r.name), swap = Swap.Contains(r.name);
            if (!keep && !swap) continue;
            var kids = new List<Transform>(); foreach (Transform ch in r.transform) kids.Add(ch);
            foreach (var ch in kids)
            {
                if (ch.name.StartsWith("AirC")) { c.removed++; continue; }
                Vector3 p = ch.position; var rs = ch.GetComponentsInChildren<Renderer>(true);
                if (rs.Length > 0) { var b = rs[0].bounds; foreach (var x in rs) b.Encapsulate(x.bounds); if (!(rs[0] is ParticleSystemRenderer)) p = b.center; }
                if (p.x < X0 || p.x > X1 || p.z < Z0 || p.z > Z1) continue;
                if (ch.name.Contains("TrashBag")) { SwapProp(c, "TrashBags", ch); continue; }   // plastic bags hiding in other groups
                if (keep) { ch.SetParent(G(c, r.name), true); continue; }
                SwapProp(c, r.name, ch);
            }
        }
    }

    static void SwapProp(Ctx c, string group, Transform old)
    {
        var ob = BB(old.gameObject);
        string[] pool = group == "TrashBags" ? Sacks : group == "Tires" ? Crates : Barrels;
        var g = Spawn(c, pool[c.rnd.Next(pool.Length)], "Props", Quaternion.Euler(0, c.R() * 360f, 0), Vector3.one);
        if (!g) return;
        var nb = BB(g);
        float want = Mathf.Max(ob.size.x, ob.size.z), have = Mathf.Max(0.05f, Mathf.Max(nb.size.x, nb.size.z));
        float s = Mathf.Clamp(want / have, 0.75f, 1.5f);
        g.transform.localScale = Vector3.one * s;
        Anchor(g, new Vector3(ob.center.x, ob.min.y, ob.center.z), new Vector3(0, -1, 0));
        c.swapped++;
    }

    /// The street keeps its piles along the walls but the middle and both ends stay open to walk.
    static void ClearLane(Ctx c)
    {
        var kill = new List<GameObject>();
        foreach (Transform grp in c.root)
            foreach (Transform ch in grp)
            {
                var rs = ch.GetComponentsInChildren<Renderer>(true); if (rs.Length == 0 || rs[0] is ParticleSystemRenderer) continue;
                var b = BB(ch.gameObject);
                float low = b.min.y - c.gy;
                bool inLane = b.max.z > LaneZ0 && b.min.z < LaneZ1 && b.max.x > X0 - 4f && b.min.x < X1 + 4f;
                // loose boards / fallen frames lying in the walk area: they trip the player and read as black bars
                if (inLane && low < 1.2f && b.size.y < 0.5f && (grp.name == "Metals" || grp.name == "Woods")) { kill.Add(ch.gameObject); continue; }
                if (low > 1.9f || b.size.y < 0.5f) continue;                    // overhead or flat
                if (ch.name.StartsWith("SM_Window") || ch.name.StartsWith("SM_MERGED")) continue;   // part of a wall: removing it leaves a hole
                if ((grp.name == "Metals" || grp.name == "WindowsAndWalls" || grp.name == "Doors") && b.size.y > 3.2f) continue;
                bool ends = b.max.x > X0 - 4f && (b.min.x < X0 + 4f || b.max.x > X1 - 4f);
                float z0 = ends ? LaneZ0 : ClearZ0, z1 = ends ? LaneZ1 : ClearZ1;
                if (b.max.z > z0 && b.min.z < z1 && b.max.x > X0 - 4f && b.min.x < X1 + 4f) kill.Add(ch.gameObject);
            }
        foreach (var k in kill) { c.log.Append("lane-cleared ").Append(k.transform.parent.name).Append('/').Append(k.name).Append("; "); Object.DestroyImmediate(k); c.removed++; }
        if (kill.Count > 0) c.log.AppendLine();
    }

    // ---------------------------------------------------------------- materials
    static void Retint(Ctx c)
    {
        var map = new Dictionary<Material, Material>();
        var clothes = new HashSet<Renderer>();
        foreach (Transform g in c.root) if (g.name == "Clothes") foreach (var r in g.GetComponentsInChildren<Renderer>(true)) clothes.Add(r);
        foreach (var r in clothes)
        {
            var ms = r.sharedMaterials;
            for (int i = 0; i < ms.Length; i++) if (ms[i]) ms[i] = Earthy(ms[i]);
            r.sharedMaterials = ms;
        }
        foreach (var r in c.root.GetComponentsInChildren<Renderer>(true))
        {
            if (clothes.Contains(r)) continue;
            var ms = r.sharedMaterials; bool changed = false;
            for (int i = 0; i < ms.Length; i++)
            {
                var m = ms[i]; if (!m) continue;
                if (!map.TryGetValue(m, out var copy)) { copy = TintedCopy(m); map[m] = copy; }
                if (copy && copy != m) { ms[i] = copy; changed = true; }
            }
            if (changed) r.sharedMaterials = ms;
        }
        foreach (var r in c.root.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            var ms = r.sharedMaterials; bool changed = false;
            for (int i = 0; i < ms.Length; i++) { if (!ms[i]) continue; var nm = NonMetal(ms[i]); BrightenCloth(nm); if (nm != ms[i]) { ms[i] = nm; changed = true; } }
            if (changed) r.sharedMaterials = ms;
        }
    }

    static Material Earthy(Material m)
    {
        if (m.name.EndsWith("_Slums")) return m;
        string path = MatFolder + "/" + m.name + "_Slums.mat";
        var copy = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!copy) { copy = new Material(m) { name = m.name + "_Slums" }; AssetDatabase.CreateAsset(copy, path); }
        else copy.CopyPropertiesFromMaterial(m);
        var s = copy.shader; var earth = new Color(0.78f, 0.64f, 0.5f, 1f);
        for (int i = 0; i < s.GetPropertyCount(); i++)
        {
            if (s.GetPropertyType(i) != UnityEngine.Rendering.ShaderPropertyType.Color) continue;
            string p = s.GetPropertyName(i); var col = copy.GetColor(p);
            float l = col.r * 0.3f + col.g * 0.59f + col.b * 0.11f;
            col = Color.Lerp(col, new Color(l, l, l, col.a), 0.7f) * earth; col.a = 1f;
            copy.SetColor(p, col);
        }
        copy.enableInstancing = true; EditorUtility.SetDirty(copy);
        return copy;
    }

    static Material TintedCopy(Material m)
    {
        string sh = m.shader ? m.shader.name : "";
        bool wall = sh == "Shader Graphs/S_Wall", cloth = sh == "Shader Graphs/S_Basic_Colored", door = m.name.StartsWith("M_Door");
        if (!wall && !cloth && !door) { m.enableInstancing = m.enableInstancing; return m; }
        string path = MatFolder + "/" + m.name + "_Slums.mat";
        var copy = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!copy) { copy = new Material(m) { name = m.name + "_Slums" }; AssetDatabase.CreateAsset(copy, path); }
        else copy.CopyPropertiesFromMaterial(m);
        var s = copy.shader;
        for (int i = 0; i < s.GetPropertyCount(); i++)
        {
            if (s.GetPropertyType(i) != UnityEngine.Rendering.ShaderPropertyType.Color) continue;
            string p = s.GetPropertyName(i); var col = copy.GetColor(p);
            if (wall && p == "Color_af531e6563424d2fb65e578dbda26e5c") col = col * new Color(0.62f, 0.54f, 0.46f, 1f);
            else if (door) col = col * new Color(0.62f, 0.5f, 0.38f, 1f);
            else if (cloth) { float l = col.r * 0.3f + col.g * 0.59f + col.b * 0.11f; col = Color.Lerp(col, new Color(l * 1.05f, l * 0.95f, l * 0.8f, col.a), 0.65f) * 0.85f; col.a = 1f; }
            else continue;
            copy.SetColor(p, col);
        }
        copy.enableInstancing = true;
        EditorUtility.SetDirty(copy);
        return copy;
    }

    // ---------------------------------------------------------------- dressing (AD frame)
    static bool WallHit(Ctx c, Vector3 o, Vector3 d, float max, out RaycastHit hit)
    {
        if (c.phys.Raycast(o, d, out hit, max) && Mathf.Abs(hit.normal.y) < 0.35f && Vector3.Dot(hit.normal, -d) > 0.75f) return true;
        return false;
    }

    static void WallLamps(Ctx c)
    {
        int side = 0;
        for (float x = X0 + 2.5f; x < X1 - 1f; x += 5f, side++)
        {
            var d = side % 2 == 0 ? Vector3.back : Vector3.forward;
            for (float dx = 0; dx < 3f; dx += 0.75f)
            {
                var o = new Vector3(x + dx, c.gy + 3.1f, StreetZ);
                if (!WallHit(c, o, d, 9f, out var hit)) continue;
                if (Mathf.Abs(hit.point.z - StreetZ) < 2.6f) continue;
                var n = new Vector3(hit.normal.x, 0, hit.normal.z).normalized;
                var g = Spawn(c, "SM_DM_StreetLamp_01", "Dressing/Lamps", Quaternion.Euler(0, Yaw(n) - 90f, 0), Vector3.one);
                if (!g) return;
                OnWall(g, hit.point, n, c.gy + 2.4f);
                var b = BB(g);
                float reach = Mathf.Abs(n.x) * b.size.x + Mathf.Abs(n.z) * b.size.z;
                AddLight(g, new Vector3(hit.point.x, b.max.y - 0.6f, hit.point.z) + n * Mathf.Max(0.3f, reach - 0.5f), 9f, 4f);
                c.lamps++; break;
            }
        }
    }

    static void Pipes(Ctx c)
    {
        foreach (var d in new[] { Vector3.back, Vector3.forward })
        {
            // scan the facade at pipe height and find flat runs
            var runs = new List<(float x0, float x1, float z)>();
            float rx0 = 0, lastZ = 0, lastX = -999; bool open = false;
            for (float x = X0 + 1f; x <= X1 - 1f; x += 0.5f)
            {
                bool ok = WallHit(c, new Vector3(x, c.gy + 4.3f, StreetZ), d, 9f, out var hit) && Mathf.Abs(hit.normal.z) > 0.92f && Mathf.Abs(hit.point.z - StreetZ) > 2.8f;
                if (ok && open && Mathf.Abs(hit.point.z - lastZ) < 0.15f) { lastX = x; continue; }
                if (open && lastX - rx0 >= 3.5f) runs.Add((rx0, lastX, lastZ));
                open = ok; if (ok) { rx0 = x; lastX = x; lastZ = hit.point.z; }
            }
            if (open && lastX - rx0 >= 3.5f) runs.Add((rx0, lastX, lastZ));
            runs.Sort((a, b) => (b.x1 - b.x0).CompareTo(a.x1 - a.x0));
            for (int i = 0; i < runs.Count && i < 4; i++) PipeRun(c, runs[i].x0, runs[i].x1, runs[i].z - d.z * 0.28f, c.gy + 4.3f, i);
        }
    }

    static void PipeRun(Ctx c, float x0, float x1, float z, float y, int idx)
    {
        string name = idx % 2 == 0 ? "SM_Pipe_Medium_01_200m" : "SM_Pipe_Medium_02_200m";
        var probe = Spawn(c, name, "Dressing/Pipes", Quaternion.identity, Vector3.one); if (!probe) return;
        var pb = BB(probe);
        bool alongZ = pb.size.z > pb.size.x;
        float len = Mathf.Max(pb.size.x, pb.size.z), dia = Mathf.Min(Mathf.Min(pb.size.x, pb.size.z), pb.size.y);
        float scale = Mathf.Clamp(0.32f / Mathf.Max(0.05f, dia), 0.5f, 2f);
        Object.DestroyImmediate(probe);
        float seg = len * scale; int n = Mathf.Max(1, Mathf.FloorToInt((x1 - x0) / seg));
        float start = (x0 + x1) * 0.5f - n * seg * 0.5f;
        for (int k = 0; k < n; k++)
        {
            var g = Spawn(c, name, "Dressing/Pipes", Quaternion.Euler(0, alongZ ? 90f : 0f, 0), Vector3.one * scale);
            if (g) Anchor(g, new Vector3(start + (k + 0.5f) * seg, y, z), Vector3.zero);
        }
        // a drop to the ground at one end
        float dropX = idx % 2 == 0 ? start : start + n * seg;
        int drops = Mathf.Max(1, Mathf.RoundToInt((y - c.gy - 0.3f) / seg));
        for (int k = 0; k < drops; k++)
        {
            var v = Spawn(c, name, "Dressing/Pipes", Quaternion.Euler(alongZ ? 90f : 0f, 0, alongZ ? 0f : 90f), Vector3.one * scale);
            if (v) Anchor(v, new Vector3(dropX, y - (k + 0.5f) * ((y - c.gy - 0.2f) / drops), z), Vector3.zero);
        }
        var valve = Spawn(c, "SM_Pipe_Small_Valve_01", "Dressing/Pipes", Quaternion.identity, Vector3.one);
        if (valve) Anchor(valve, new Vector3(dropX, c.gy + 1.4f, z), Vector3.zero);
        c.pipes++;
    }

    static void Clotheslines(Ctx c)
    {
        float last = -99f;
        for (float x = X0 + 5f; x < X1 - 3f; x += 1f)
        {
            if (x - last < 7f) continue;
            float y = c.gy + 3.5f + c.R() * 0.8f;
            if (!WallHit(c, new Vector3(x, y, StreetZ), Vector3.back, 8f, out var a)) continue;
            if (!WallHit(c, new Vector3(x, y, StreetZ), Vector3.forward, 8f, out var b)) continue;
            float span = b.point.z - a.point.z; if (span < 4f || span > 20f) continue;
            Line(c, a.point + Vector3.forward * 0.25f, b.point + Vector3.back * 0.25f);
            last = x; c.lines++;
            if (c.lines >= 6) break;
        }
    }

    static void Line(Ctx c, Vector3 p0, Vector3 p1)
    {
        var rope = Spawn(c, "SM_ClothesRope", "Dressing/Clotheslines", Quaternion.identity, Vector3.one); if (!rope) return;
        var rb = BB(rope); bool alongZ = rb.size.z > rb.size.x; float len = Mathf.Max(rb.size.x, rb.size.z);
        float dist = Vector3.Distance(p0, p1);
        rope.transform.localScale = alongZ ? new Vector3(1, 1, dist / len) : new Vector3(dist / len, 1, 1);
        rope.transform.rotation = Quaternion.Euler(0, alongZ ? 0f : 90f, 0);
        Anchor(rope, (p0 + p1) * 0.5f, new Vector3(0, 1, 0));
        float sagY = BB(rope).min.y;
        for (float t = 0.9f; t < dist - 0.7f; t += 1.0f + c.R() * 0.6f)
        {
            if (c.R() < 0.18f) continue;
            float u = t / dist, y = Mathf.Lerp(p0.y, sagY, 1f - Mathf.Abs(u - 0.5f) * 2f);
            var cl = Spawn(c, Laundry[c.rnd.Next(Laundry.Length)], "Dressing/Clotheslines", Quaternion.Euler(0, 90f + (c.R() - 0.5f) * 10f, 0), Vector3.one * (0.5f + c.R() * 0.2f));
            if (cl) Anchor(cl, Vector3.Lerp(p0, p1, u) + Vector3.up * (y - Mathf.Lerp(p0.y, p1.y, u)) + Vector3.up * 0.05f, new Vector3(0, 1, 0));
        }
    }

    static void Chimneys(Ctx c)
    {
        var spots = new[] { new Vector2(8f, 46f), new Vector2(24f, 21f), new Vector2(38f, 47f), new Vector2(50f, 23f) };
        foreach (var s in spots)
        {
            if (!c.phys.Raycast(new Vector3(s.x, c.gy + 30f, s.y), Vector3.down, out var hit, 40f)) continue;
            if (hit.point.y - c.gy < 3f) continue;
            var ch = Put(c, "SM_Chimney_02", "Dressing/Chimneys", hit.point + Vector3.down * 0.3f, new Vector3(0, c.R() * 360f, 0), new Vector3(0, -1, 0), 0.7f);
            if (!ch) continue;
            var cb = BB(ch);
            Put(c, "PF_Steam", "Dressing/Chimneys", new Vector3(cb.center.x, cb.max.y, cb.center.z), Vector3.zero, Vector3.zero, 0.8f);
            c.chimneys++;
        }
    }

    // ---------------------------------------------------------------- Kirkestrand frame
    static Vector3 ToWorld(Ctx c, Vector3 local) => c.root.TransformPoint(local);
    static float Ground(Ctx c, Vector3 world) => c.kirk.SampleHeight(world) + c.kirk.transform.position.y;

    static void Floor(Ctx c)
    {
        string path = Folder + "/SlumsAD_Floor.asset";
        float fx0 = X0 - 3f, fx1 = X1 + 2f, fz0 = FloorZ0, fz1 = FloorZ1; const float step = 1f;
        int nx = Mathf.CeilToInt((fx1 - fx0) / step) + 1, nz = Mathf.CeilToInt((fz1 - fz0) / step) + 1;
        var v = new Vector3[nx * nz]; var uv = new Vector2[nx * nz]; var tri = new List<int>();
        for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++)
        {
            var l = new Vector3(fx0 + i * step, 0, fz0 + j * step);
            var w = ToWorld(c, l); float gy = Ground(c, w) + 0.05f;
            l.y = gy - c.root.position.y; v[i * nz + j] = l; uv[i * nz + j] = new Vector2(w.x, w.z) / 2.2f;
        }
        for (int i = 0; i < nx - 1; i++) for (int j = 0; j < nz - 1; j++)
        { int a = i * nz + j, b = a + 1, d = a + nz, e = d + 1; tri.AddRange(new[] { a, b, d, b, e, d }); }
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (!mesh) { mesh = new Mesh { name = "SlumsAD_Floor" }; AssetDatabase.CreateAsset(mesh, path); }
        mesh.Clear(); mesh.vertices = v; mesh.uv = uv; mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
        // face up whatever the winding came out as
        if (mesh.normals.Length > 0 && mesh.normals[0].y < 0) { tri.Reverse(); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateTangents(); }
        EditorUtility.SetDirty(mesh);
        var g = new GameObject("Floor_WetCobbles"); g.transform.SetParent(c.root, false);
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = CobbleMaterial();
    }

    /// Extra RoadBounds piece: the street is wider than the old Meshy lane, the union with the old piece stays.
    static void Walkable(Ctx c)
    {
        var g = new GameObject("Walkable_Street (RoadBounds)"); g.transform.SetParent(c.root, false);
        var bc = g.AddComponent<BoxCollider>(); bc.isTrigger = true;
        g.transform.localPosition = new Vector3((X0 + 1f + X1 - 1f) * 0.5f, c.gy + 1f, (LaneZ0 + LaneZ1) * 0.5f);
        bc.size = new Vector3(X1 - X0 - 2f, 2f, LaneZ1 - LaneZ0);
        g.AddComponent<RoadBounds>();
    }

    static Material CobbleMaterial()
    {
        string path = MatFolder + "/M_SlumsAD_WetCobbles.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "M_SlumsAD_WetCobbles" };
        const string tex = "Assets/LeartesStudios/MedievalLakesideTown/HDRP/Art/Textures/";
        var b = AssetDatabase.LoadAssetAtPath<Texture2D>(tex + "T_CobbleStone_01B_B.PNG");
        var n = AssetDatabase.LoadAssetAtPath<Texture2D>(tex + "T_CobbleStone_01B_N.PNG");
        if (b) m.SetTexture("_BaseMap", b);
        m.SetColor("_BaseColor", new Color(0.5f, 0.47f, 0.44f));
        if (n) { m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1.2f); }
        m.SetFloat("_Smoothness", 0.62f); m.SetFloat("_Metallic", 0f);
        m.enableInstancing = true;
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    /// Small loose props follow Kirkestrand's ground (the AD terrain under them is gone).
    static void SnapSmall(Ctx c)
    {
        foreach (Transform grp in c.root)
        {
            if (!Small.Contains(grp.name)) continue;
            foreach (Transform ch in grp)
            {
                var rs = ch.GetComponentsInChildren<Renderer>(true); if (rs.Length == 0) continue;
                var b = BB(ch.gameObject);
                float g = Ground(c, b.center);
                var l = c.root.InverseTransformPoint(b.center);
                if (l.x > X0 - 3f && l.x < X1 + 2f && l.z > FloorZ0 && l.z < FloorZ1) g += 0.05f;
                ch.position += Vector3.up * (g - b.min.y - (grp.name == "Dirt Decals" ? -0.01f : 0.02f));
                c.snapped++;
            }
        }
    }

    /// Whatever still stands inside the walk lane gets a box so the player can't walk through it.
    static void LaneColliders(Ctx c)
    {
        foreach (Transform grp in c.root)
            foreach (Transform ch in grp)
            {
                var rs = ch.GetComponentsInChildren<Renderer>(true); if (rs.Length == 0 || rs[0] is ParticleSystemRenderer) continue;
                if (ch.GetComponentInChildren<Collider>()) continue;
                var b = BB(ch.gameObject);
                if (b.size.y < 0.35f || b.min.y - Ground(c, b.center) > 1.9f) continue;
                if (b.max.x < -411.2f || b.min.x > -401.2f) continue;
                var bc = ch.gameObject.AddComponent<BoxCollider>();
                bc.center = ch.InverseTransformPoint(b.center);
                var s = ch.InverseTransformVector(b.size); bc.size = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
                c.colliders++;
            }
    }

    static void Statics(Ctx c)
    {
        var flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.ReflectionProbeStatic;
        foreach (var t in c.root.GetComponentsInChildren<Transform>(true))
        {
            if (t.GetComponent<ParticleSystem>() || t.GetComponentInParent<ParticleSystem>()) continue;
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);
        }
        // small clutter, laundry and decals do not need to cast shadows: cuts the shadow pass roughly in half
        var noShadowGroups = new HashSet<string> { "Foliage", "CartonGarbages", "Dirt Decals", "Bricks", "Clothes", "Floor_WetCobbles" };
        foreach (var r in c.root.GetComponentsInChildren<Renderer>(true))
        {
            string grp = r.transform == c.root ? "" : r.transform.GetComponentsInParent<Transform>(true) is var ps && ps.Length >= 2 ? ps[ps.Length - 2].name : "";
            if (noShadowGroups.Contains(grp) || r.bounds.size.magnitude < 1.4f || r.name.Contains("Cloth"))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    // ---------------------------------------------------------------- helpers
    static bool Inside(Terrain t, float x, float z)
    {
        var p = t.transform.position; var s = t.terrainData.size;
        return x >= p.x && x <= p.x + s.x && z >= p.z && z <= p.z + s.z;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int i = path.LastIndexOf('/'); AssetDatabase.CreateFolder(path.Substring(0, i), path.Substring(i + 1));
    }

    static Transform G(Ctx c, string path)
    {
        if (c.groups.TryGetValue(path, out var t)) return t;
        Transform parent = c.root; string name = path;
        int i = path.LastIndexOf('/');
        if (i > 0) { parent = G(c, path.Substring(0, i)); name = path.Substring(i + 1); }
        t = new GameObject(name).transform; t.SetParent(parent, false);
        c.groups[path] = t; return t;
    }

    static GameObject P(Ctx c, string name)
    {
        if (c.cache.TryGetValue(name, out var g)) return g;
        g = null;
        foreach (var guid in AssetDatabase.FindAssets(name + " t:Prefab"))
        {
            var p = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(p) != name) continue;
            g = AssetDatabase.LoadAssetAtPath<GameObject>(p); if (g) break;
        }
        if (!g) c.log.Append("missing prefab ").Append(name).AppendLine();
        c.cache[name] = g; return g;
    }

    static GameObject Spawn(Ctx c, string name, string group, Quaternion rot, Vector3 scale)
    {
        var pf = P(c, name); if (!pf) return null;
        var g = (GameObject)PrefabUtility.InstantiatePrefab(pf, c.prev);
        g.transform.SetParent(G(c, group), false);
        g.transform.SetPositionAndRotation(Vector3.zero, rot);
        g.transform.localScale = scale;
        return g;
    }

    static GameObject Put(Ctx c, string name, string group, Vector3 target, Vector3 euler, Vector3 anchor, float scale = 1f)
    {
        var g = Spawn(c, name, group, Quaternion.Euler(euler), Vector3.one * scale); if (!g) return null;
        Anchor(g, target, anchor); return g;
    }

    static Bounds BB(GameObject g)
    {
        var b = new Bounds(g.transform.position, Vector3.zero); bool first = true;
        foreach (var r in g.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
        }
        return b;
    }

    static void Anchor(GameObject g, Vector3 target, Vector3 anchor)
    {
        var b = BB(g);
        var a = new Vector3(Mathf.Lerp(b.min.x, b.max.x, (anchor.x + 1) / 2), Mathf.Lerp(b.min.y, b.max.y, (anchor.y + 1) / 2), Mathf.Lerp(b.min.z, b.max.z, (anchor.z + 1) / 2));
        g.transform.position += target - a;
    }

    static void OnWall(GameObject g, Vector3 point, Vector3 normal, float bottomY)
    {
        var b = BB(g);
        float ext = Mathf.Abs(normal.x) * b.extents.x + Mathf.Abs(normal.z) * b.extents.z;
        var want = point + normal * (ext + 0.02f);
        g.transform.position += new Vector3(want.x - b.center.x, bottomY - b.min.y, want.z - b.center.z);
    }

    static void AddLight(GameObject parent, Vector3 worldPos, float range, float intensity)
    {
        var lg = new GameObject("Glow"); lg.transform.SetParent(parent.transform, true); lg.transform.position = worldPos;
        var L = lg.AddComponent<Light>(); L.type = LightType.Point; L.color = new Color(1f, 0.6f, 0.28f);
        L.range = range; L.intensity = intensity; L.shadows = LightShadows.None;
    }

    static float Yaw(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
}
