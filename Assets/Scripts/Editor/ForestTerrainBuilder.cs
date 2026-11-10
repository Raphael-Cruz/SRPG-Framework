using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Generates the mountain-forest terrain of the forest intro around the existing "ForestIntro" (run Build Forest Intro first):
/// a forest valley with the party's trail flattened into it, mountains on both sides and behind, the ground opening and
/// going down toward Kirkestrand, and a flat plateau where the city copy (CityVistaAnchor) sits.
/// Painted (grass / trail dirt / rock on slopes / forest floor), trees and grass placed so they never cover the trail,
/// the actors, the camera shots or the view of the city.
/// Never deletes anything: the terrains already in the scene are only switched off, an older generated one becomes "(old)".
/// </summary>
public class ForestTerrainBuilder : EditorWindow
{
    [Header("Size")]
    public float size = 1400f;
    [Tooltip("Heightmap resolution (513 / 1025 / 2049).")]
    public int heightmapResolution = 1025;
    public int seed = 7;

    [Header("Shape (metres)")]
    [Tooltip("Half width of the flat forest floor around the trail.")]
    public float valleyHalfWidth = 22f;
    [Tooltip("Half width of the opening in front of the city.")]
    public float openingHalfWidth = 380f;
    public float mountainHeight = 150f;
    [Tooltip("Radius of the flat ground under the city.")]
    public float cityPlateauRadius = 280f;

    [Header("Paint (taken from the scene's old terrain when empty)")]
    public TerrainLayer grassLayer;
    public TerrainLayer dirtLayer;
    public TerrainLayer rockLayer;
    [Tooltip("Optional: patches of forest floor among the grass.")]
    public TerrainLayer forestFloorLayer;

    [Header("Vegetation")]
    public List<GameObject> nearTrees = new List<GameObject>();
    [Tooltip("Cheap trees for far away (empty = the near trees).")]
    public List<GameObject> farTrees = new List<GameObject>();
    public List<GameObject> grassDetails = new List<GameObject>();
    [Range(0.1f, 3f)] public float treeDensity = 1f;
    [Range(0f, 3f)] public float grassDensity = 1f;

    const string OutFolder = "Assets/Cutscenes/ForestIntro/Terrain";
    SerializedObject _so;
    Vector2 _scroll;

    [MenuItem("Tools/Cutscenes/Build Forest Terrain")]
    static void Open() => GetWindow<ForestTerrainBuilder>("Forest Terrain");

    void OnEnable()
    {
        FillDefaults();
        _so = new SerializedObject(this);
    }

    void FillDefaults()
    {
        if (nearTrees.Count == 0)
        {
            foreach (var n in new[] { "SM_TreeLarge", "SM_TreeMid", "SM_TreeSmall" }) Add(nearTrees, FindPrefab(n, "FireWatchTower"));
            if (nearTrees.Count == 0) foreach (var n in new[] { "SM_TreeCascade_NM_01", "SM_TreeCascade_NM_02" }) Add(nearTrees, FindPrefab(n, "MedievalLakesideTown"));
        }
        if (farTrees.Count == 0) foreach (var n in new[] { "SM_TreeFar01", "SM_TreeFar02" }) Add(farTrees, FindPrefab(n, "FireWatchTower"));
        if (grassDetails.Count == 0)
        {
            Add(grassDetails, FindPrefab("SM_Wild_Grass foilage", "Abandoned Village"));
            Add(grassDetails, FindPrefab("SM_Fern", "FireWatchTower"));
        }
        Terrain old = FindOldTerrain();
        var layers = new List<TerrainLayer>();
        if (old != null && old.terrainData != null) foreach (var l in old.terrainData.terrainLayers) if (l != null) layers.Add(l);
        foreach (var g in AssetDatabase.FindAssets("t:TerrainLayer", new[] { "Assets/LeartesStudios/FireWatchTower" }))
            layers.Add(AssetDatabase.LoadAssetAtPath<TerrainLayer>(AssetDatabase.GUIDToAssetPath(g)));
        foreach (var l in layers)
        {
            if (l == null) continue;
            string k = (l.name + " " + (l.diffuseTexture != null ? l.diffuseTexture.name : "")).ToLowerInvariant();
            if (rockLayer == null && Has(k, "rock", "stone", "cliff", "gravel", "pebble")) rockLayer = l;
            else if (dirtLayer == null && Has(k, "dirt", "soil", "mud", "path", "earth", "ground", "sand")) dirtLayer = l;
            else if (grassLayer == null && Has(k, "grass", "meadow", "lawn")) grassLayer = l;
            else if (forestFloorLayer == null && Has(k, "moss", "forest", "leaf", "leaves", "needle", "fern")) forestFloorLayer = l;
        }
        // names that say nothing (NewLayer 2...): fill the empty roles in order
        foreach (var l in layers)
        {
            if (l == null || l == grassLayer || l == dirtLayer || l == rockLayer || l == forestFloorLayer) continue;
            if (grassLayer == null) grassLayer = l;
            else if (dirtLayer == null) dirtLayer = l;
            else if (rockLayer == null) rockLayer = l;
        }
    }

    static bool Has(string s, params string[] keys) { foreach (var k in keys) if (s.Contains(k)) return true; return false; }
    static void Add(List<GameObject> list, GameObject go) { if (go != null && !list.Contains(go)) list.Add(go); }

    static GameObject FindPrefab(string name, string prefer)
    {
        GameObject best = null;
        foreach (var g in AssetDatabase.FindAssets(name + " t:Prefab"))
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (System.IO.Path.GetFileNameWithoutExtension(p) != name) continue;
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (go == null) continue;
            if (best == null || p.Contains(prefer)) best = go;
        }
        return best;
    }

    void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "Builds the forest terrain around the ForestIntro of the open scene (run Tools > Cutscenes > Build Forest Intro first). " +
            "The trail, actors and camera shots are kept; the old terrains are only switched off. " +
            "Then run the City Vista Builder again if the city is not there yet.", MessageType.Info);
        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        _so.Update();
        var it = _so.GetIterator();
        it.NextVisible(true);
        while (it.NextVisible(false)) if (it.name != "m_Script") EditorGUILayout.PropertyField(it, true);
        _so.ApplyModifiedProperties();
        EditorGUILayout.EndScrollView();
        if (GUILayout.Button("Build Forest Terrain", GUILayout.Height(32))) Build();
    }

    // ===================================================================== build

    struct Ctx
    {
        public Vector3 O, f, r, city;
        public float tEnd, tCity, yEnd, Hc;
        public List<Vector3> path;      // dense samples of the trail (world)
        public List<float> pathT;       // their t along f
    }

    void Build()
    {
        Scene scene = SceneManager.GetActiveScene();
        Transform root = null;
        foreach (var go in scene.GetRootGameObjects()) if (go.name == "ForestIntro" && go.activeSelf) { root = go.transform; break; }
        if (root == null) { EditorUtility.DisplayDialog("Forest Terrain", "No 'ForestIntro' in the open scene. Run Tools > Cutscenes > Build Forest Intro first.", "OK"); return; }
        Transform pathRoot = root.Find("Path");
        if (pathRoot == null || pathRoot.childCount < 2) { EditorUtility.DisplayDialog("Forest Terrain", "ForestIntro/Path needs at least 2 points.", "OK"); return; }
        if (grassLayer == null) { EditorUtility.DisplayDialog("Forest Terrain", "Set at least the Grass Layer.", "OK"); return; }

        Terrain old = FindOldTerrain();
        var ctx = MakeContext(root, pathRoot);

        // old ground under the camera shots, to keep their height above the ground
        var shots = new List<(Transform t, float oldGround)>();
        Transform shotRoot = root.Find("CameraShots");
        if (shotRoot != null) foreach (Transform s in shotRoot) shots.Add((s, old != null ? old.SampleHeight(s.position) + old.transform.position.y : float.NaN));

        try
        {
            int res = Mathf.ClosestPowerOfTwo(Mathf.Max(257, heightmapResolution) - 1) + 1;
            var rnd = new System.Random(seed);
            float sx = (float)rnd.NextDouble() * 1000f, sz = (float)rnd.NextDouble() * 1000f;

            // terrain square around the trail and the city
            Vector3 mid = (ctx.O + ctx.city) * 0.5f;
            Vector3 origin = new Vector3(mid.x - size * 0.5f, 0f, mid.z - size * 0.5f);

            // ---- heights (world metres)
            var hw = new float[res, res];
            float minH = float.MaxValue, maxH = float.MinValue;
            for (int z = 0; z < res; z++)
            {
                if (z % 32 == 0 && EditorUtility.DisplayCancelableProgressBar("Forest Terrain", "Shaping the mountains", z / (float)res)) return;
                for (int x = 0; x < res; x++)
                {
                    Vector3 p = origin + new Vector3(x / (float)(res - 1) * size, 0, z / (float)(res - 1) * size);
                    float h = HeightAt(p, ctx, sx, sz, out _);
                    hw[z, x] = h;
                    if (h < minH) minH = h;
                    if (h > maxH) maxH = h;
                }
            }
            float baseY = minH - 2f, range = Mathf.Max(20f, maxH - baseY + 5f);
            var hn = new float[res, res];
            for (int z = 0; z < res; z++) for (int x = 0; x < res; x++) hn[z, x] = (hw[z, x] - baseY) / range;

            EnsureFolder(OutFolder);
            var data = new TerrainData();
            data.heightmapResolution = res;
            data.size = new Vector3(size, range, size);
            data.SetHeights(0, 0, hn);
            string assetPath = $"{OutFolder}/ForestTerrain_{System.DateTime.Now:yyyyMMdd_HHmmss}.asset";
            AssetDatabase.CreateAsset(data, assetPath);

            // ---- paint
            var layers = new List<TerrainLayer> { grassLayer };
            int iDirt = dirtLayer != null ? Push(layers, dirtLayer) : -1;
            int iRock = rockLayer != null ? Push(layers, rockLayer) : -1;
            int iFloor = forestFloorLayer != null ? Push(layers, forestFloorLayer) : -1;
            data.terrainLayers = layers.ToArray();
            int ares = 1024;
            data.alphamapResolution = ares;
            data.baseMapResolution = 1024;
            var alpha = new float[ares, ares, layers.Count];
            for (int z = 0; z < ares; z++)
            {
                if (z % 32 == 0 && EditorUtility.DisplayCancelableProgressBar("Forest Terrain", "Painting", z / (float)ares)) return;
                for (int x = 0; x < ares; x++)
                {
                    float u = (x + 0.5f) / ares, v = (z + 0.5f) / ares;
                    Vector3 p = origin + new Vector3(u * size, 0, v * size);
                    float dp = PathDistance(p, ctx);
                    float steep = data.GetSteepness(u, v);
                    float dirt = iDirt >= 0 ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.6f, 3.6f, dp + Fbm(p.x * 0.4f + sx, p.z * 0.4f + sz, 2) * 0.8f)) : 0f;
                    float rock = iRock >= 0 ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(27f, 38f, steep)) : 0f;
                    float floor = iFloor >= 0 ? Mathf.Clamp01(Fbm(p.x * 0.02f + sz, p.z * 0.02f + sx, 3) * 1.6f + 0.1f) * (1f - rock) : 0f;
                    float rest = Mathf.Max(0f, 1f - dirt - rock);
                    float grass = rest * (1f - floor);
                    alpha[z, x, 0] = grass;
                    if (iDirt >= 0) alpha[z, x, iDirt] = Mathf.Min(dirt, 1f - rock);
                    if (iRock >= 0) alpha[z, x, iRock] = rock;
                    if (iFloor >= 0) alpha[z, x, iFloor] = rest * floor;
                    float sum = 0f;
                    for (int l = 0; l < layers.Count; l++) sum += alpha[z, x, l];
                    if (sum <= 0.0001f) alpha[z, x, 0] = 1f;
                    else for (int l = 0; l < layers.Count; l++) alpha[z, x, l] /= sum;
                }
            }
            data.SetAlphamaps(0, 0, alpha);

            // ---- trees
            var protos = new List<TreePrototype>();
            var nearIdx = new List<int>(); var farIdx = new List<int>();
            foreach (var t in nearTrees) if (ValidTree(t)) { nearIdx.Add(protos.Count); protos.Add(new TreePrototype { prefab = t }); }
            foreach (var t in farTrees) if (ValidTree(t)) { farIdx.Add(protos.Count); protos.Add(new TreePrototype { prefab = t }); }
            if (farIdx.Count == 0) farIdx = nearIdx;
            data.treePrototypes = protos.ToArray();

            var keepClear = KeepClearZones(root);
            var trees = new List<TreeInstance>();
            if (nearIdx.Count > 0)
            {
                float step = 4.5f / Mathf.Sqrt(treeDensity);
                int n = Mathf.CeilToInt(size / step);
                for (int gz = 0; gz < n; gz++)
                {
                    if (gz % 16 == 0 && EditorUtility.DisplayCancelableProgressBar("Forest Terrain", "Planting trees", gz / (float)n)) return;
                    for (int gx = 0; gx < n; gx++)
                    {
                        Vector3 p = origin + new Vector3((gx + (float)rnd.NextDouble()) * step, 0, (gz + (float)rnd.NextDouble()) * step);
                        float u = (p.x - origin.x) / size, v = (p.z - origin.z) / size;
                        if (u <= 0.002f || u >= 0.998f || v <= 0.002f || v >= 0.998f) continue;
                        float dp = PathDistance(p, ctx);
                        // fewer trees the further from the trail (still a full forest seen from the camera)
                        float keep = dp < 110f ? 0.36f : dp < 330f ? 0.15f : 0.07f;
                        if (rnd.NextDouble() > keep) continue;
                        if (!TreeAllowed(p, dp, ctx, data, u, v, keepClear, baseY, rnd)) continue;
                        bool far = dp >= 330f;
                        var list = far ? farIdx : nearIdx;
                        float s = Mathf.Lerp(0.8f, 1.3f, (float)rnd.NextDouble());
                        trees.Add(new TreeInstance
                        {
                            prototypeIndex = list[rnd.Next(list.Count)],
                            position = new Vector3(u, data.GetInterpolatedHeight(u, v) / range, v),
                            widthScale = s * Mathf.Lerp(0.9f, 1.1f, (float)rnd.NextDouble()),
                            heightScale = s,
                            rotation = (float)(rnd.NextDouble() * Mathf.PI * 2),
                            color = Color.Lerp(Color.white, new Color(0.85f, 0.9f, 0.8f), (float)rnd.NextDouble()),
                            lightmapColor = Color.white,
                        });
                    }
                }
            }
            data.SetTreeInstances(trees.ToArray(), true);

            // ---- grass / ferns (only near the trail, where the camera is)
            var details = new List<DetailPrototype>();
            foreach (var g in grassDetails)
                if (g != null) details.Add(new DetailPrototype
                {
                    prototype = g, usePrototypeMesh = true, useInstancing = true, renderMode = DetailRenderMode.VertexLit,
                    minWidth = 0.8f, maxWidth = 1.3f, minHeight = 0.8f, maxHeight = 1.3f,
                    healthyColor = Color.white, dryColor = new Color(0.85f, 0.85f, 0.7f), noiseSpread = 0.3f,
                });
            int dres = 1024;
            data.SetDetailResolution(dres, 32);
            data.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
            data.detailPrototypes = details.ToArray();
            for (int d = 0; d < details.Count; d++)
            {
                if (EditorUtility.DisplayCancelableProgressBar("Forest Terrain", "Grass", d / (float)Mathf.Max(1, details.Count))) return;
                var layer = new int[dres, dres];
                bool isFern = details[d].prototype.name.ToLowerInvariant().Contains("fern");
                for (int z = 0; z < dres; z++)
                    for (int x = 0; x < dres; x++)
                    {
                        float u = (x + 0.5f) / dres, v = (z + 0.5f) / dres;
                        Vector3 p = origin + new Vector3(u * size, 0, v * size);
                        float dp = PathDistance(p, ctx);
                        if (dp < 2.2f || dp > 120f) continue;
                        if (data.GetSteepness(u, v) > 32f) continue;
                        float patch = Mathf.Clamp01(Fbm(p.x * 0.08f + sx + d * 31f, p.z * 0.08f + sz, 2) * 1.5f + (isFern ? -0.2f : 0.35f));
                        float fade = 1f - Mathf.InverseLerp(60f, 120f, dp);
                        float want = patch * fade * grassDensity * (isFern ? 0.35f : 1.6f);
                        int count = Mathf.FloorToInt(want + (float)rnd.NextDouble());
                        layer[z, x] = Mathf.Clamp(count, 0, 4);
                    }
                data.SetDetailLayer(0, 0, d, layer);
            }
            data.RefreshPrototypes();
            EditorUtility.SetDirty(data);

            // ---- the terrain object (the old ones are only switched off)
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.name == "ForestTerrain") { Undo.RegisterFullObjectHierarchyUndo(go, "Old Forest Terrain"); go.name = "ForestTerrain (old)"; go.SetActive(false); }
                foreach (var t in go.GetComponentsInChildren<Terrain>(false))
                    if (t.gameObject.activeSelf) { Undo.RecordObject(t.gameObject, "Old terrain"); t.gameObject.SetActive(false); Debug.Log($"[ForestTerrain] Switched off the old terrain '{t.name}' (not deleted)."); }
            }
            var tgo = Terrain.CreateTerrainGameObject(data);
            tgo.name = "ForestTerrain";
            SceneManager.MoveGameObjectToScene(tgo, scene);
            tgo.transform.position = new Vector3(origin.x, baseY, origin.z);
            Undo.RegisterCreatedObjectUndo(tgo, "Forest Terrain");
            var terrain = tgo.GetComponent<Terrain>();
            if (old != null && old.materialTemplate != null) terrain.materialTemplate = old.materialTemplate;
            terrain.drawInstanced = true;
            terrain.heightmapPixelError = 5f;
            terrain.basemapDistance = 400f;
            terrain.treeDistance = 1500f;
            terrain.treeBillboardDistance = 120f;
            terrain.treeCrossFadeLength = 20f;
            terrain.treeMaximumFullLODCount = 60;
            terrain.detailObjectDistance = 90f;
            terrain.detailObjectDensity = 1f;
            GameObjectUtility.SetStaticEditorFlags(tgo, StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.BatchingStatic);

            // ---- actors on the new ground, camera shots keep their height above the ground
            foreach (var name in new[] { "Party", "Bandits", "BanditStopPoints" })
            {
                var g = root.Find(name);
                if (g == null) continue;
                foreach (Transform c in g)
                {
                    Undo.RecordObject(c, "Snap to terrain");
                    var p = c.position; p.y = terrain.SampleHeight(p) + tgo.transform.position.y; c.position = p;
                }
            }
            foreach (var (t, oldGround) in shots)
            {
                if (float.IsNaN(oldGround)) continue;
                Undo.RecordObject(t, "Camera shot height");
                float newGround = terrain.SampleHeight(t.position) + tgo.transform.position.y;
                t.position += Vector3.up * (newGround - oldGround);
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = tgo;
            Debug.Log($"[ForestTerrain] Built {size:0} x {size:0} m, {res} heightmap, {layers.Count} layers, {trees.Count} trees, {details.Count} grass types ({assetPath}). " +
                      "Save the scene. Re-running makes a new terrain and keeps the old one switched off.");
        }
        finally { EditorUtility.ClearProgressBar(); }
    }

    static int Push(List<TerrainLayer> l, TerrainLayer x) { int i = l.IndexOf(x); if (i >= 0) return i; l.Add(x); return l.Count - 1; }

    static bool ValidTree(GameObject t)
    {
        if (t == null) return false;
        if (t.GetComponent<LODGroup>() != null || t.GetComponent<MeshRenderer>() != null) return true;
        Debug.LogWarning($"[ForestTerrain] '{t.name}' has no LODGroup/MeshRenderer on its root; a terrain cannot use it as a tree. Skipped.");
        return false;
    }

    // ===================================================================== shape

    Ctx MakeContext(Transform root, Transform pathRoot)
    {
        var pts = new List<Vector3>();
        foreach (Transform c in pathRoot) pts.Add(c.position);
        var ctx = new Ctx();
        ctx.O = pts[0];
        Transform anchor = root.Find("CityVistaAnchor");
        Vector3 last = pts[pts.Count - 1];
        Vector3 dir = Flat(last - pts[0]);
        ctx.city = anchor != null ? anchor.position : last + dir * 650f + Vector3.down * 60f;
        ctx.f = Flat(ctx.city - ctx.O);
        ctx.r = new Vector3(ctx.f.z, 0, -ctx.f.x);
        ctx.tCity = Vector3.Dot(ctx.city - ctx.O, ctx.f);
        ctx.Hc = ctx.city.y;

        // dense Catmull-Rom samples, extended 12 m backwards (the party starts behind P0) and 6 m forwards
        ctx.path = new List<Vector3>();
        Vector3 back = ctx.O - Flat(pts[1] - pts[0]) * 12f;
        ctx.path.Add(back);
        for (int i = 0; i < pts.Count - 1; i++)
        {
            Vector3 p0 = pts[Mathf.Max(0, i - 1)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Mathf.Min(pts.Count - 1, i + 2)];
            for (int k = 0; k < 8; k++) ctx.path.Add(CatmullRom(p0, p1, p2, p3, k / 8f));
        }
        ctx.path.Add(last);
        ctx.path.Add(last + Flat(last - pts[pts.Count - 2]) * 6f);
        ctx.pathT = new List<float>();
        foreach (var p in ctx.path) ctx.pathT.Add(Vector3.Dot(p - ctx.O, ctx.f));
        ctx.tEnd = ctx.pathT[ctx.pathT.Count - 1];
        ctx.yEnd = last.y;
        return ctx;
    }

    static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }

    float HeightAt(Vector3 p, Ctx c, float sx, float sz, out float dp)
    {
        Vector3 q = p - c.O;
        float t = Vector3.Dot(q, c.f), d = Vector3.Dot(q, c.r);

        // ground level along the way: the trail's own height, then down to the city plateau
        float baseH;
        if (t <= c.tEnd) baseH = PathYAt(t, c);
        else baseH = Mathf.Lerp(c.yEnd, c.Hc, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(c.tEnd + 30f, c.tCity - cityPlateauRadius, t)));

        // valley width: narrow forest around the trail, opening wide toward the city
        float w = Mathf.Lerp(valleyHalfWidth, openingHalfWidth, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(c.tEnd, c.tCity - cityPlateauRadius * 0.5f, t)));
        float e = Mathf.Max(0f, Mathf.Abs(d) - w);
        float rise = mountainHeight * (1f - Mathf.Exp(-e / 120f)) + 0.12f * e;
        float s = Mathf.Max(0f, -(t + 45f));                                     // behind the start
        rise += mountainHeight * 0.8f * (1f - Mathf.Exp(-s / 100f));
        float n = Mathf.Max(0f, t - (c.tCity + cityPlateauRadius + 120f));        // backdrop behind the city
        rise += mountainHeight * 1.5f * (1f - Mathf.Exp(-n / 160f));

        float h = baseH + rise;
        h += (3f + rise * 0.35f) * Fbm(p.x / 190f + sx, p.z / 190f + sz, 4);
        h += 1.1f * Fbm(p.x / 30f + sz, p.z / 30f + sx, 2);

        // trail carved flat at its own height
        dp = PathDistance(p, c);
        if (dp < 14f)
        {
            float m = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3.5f, 14f, dp));
            h = Mathf.Lerp(h, NearestPathY(p, c) - 0.03f, m);
        }
        // flat ground under the city
        float dc = Vector3.Distance(Flat0(p), Flat0(c.city));
        float mc = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(cityPlateauRadius, cityPlateauRadius + 180f, dc));
        h = Mathf.Lerp(h, c.Hc - 0.2f, mc);
        return h;
    }

    static float PathYAt(float t, Ctx c)
    {
        var T = c.pathT;
        if (t <= T[0]) return c.path[0].y;
        for (int i = 1; i < T.Count; i++)
            if (t <= T[i]) return Mathf.Lerp(c.path[i - 1].y, c.path[i].y, Mathf.InverseLerp(T[i - 1], T[i], t));
        return c.path[c.path.Count - 1].y;
    }

    static float PathDistance(Vector3 p, Ctx c)
    {
        Vector3 q = p - c.O;
        float t = Vector3.Dot(q, c.f), d = Vector3.Dot(q, c.r);
        // cheap reject: far from the trail's box -> approximate distance
        float tMin = c.pathT[0] - 1f, tMax = c.tEnd + 1f;
        float boxT = t < tMin ? tMin - t : t > tMax ? t - tMax : 0f;
        float boxD = Mathf.Max(0f, Mathf.Abs(d) - 8f);
        if (boxT > 40f || boxD > 40f) return Mathf.Sqrt(boxT * boxT + boxD * boxD);
        float best = float.MaxValue;
        Vector2 P = new Vector2(p.x, p.z);
        for (int i = 1; i < c.path.Count; i++)
        {
            Vector2 a = new Vector2(c.path[i - 1].x, c.path[i - 1].z), b = new Vector2(c.path[i].x, c.path[i].z);
            Vector2 ab = b - a;
            float k = Mathf.Clamp01(Vector2.Dot(P - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
            float dist = (a + ab * k - P).sqrMagnitude;
            if (dist < best) best = dist;
        }
        return Mathf.Sqrt(best);
    }

    static float NearestPathY(Vector3 p, Ctx c)
    {
        float best = float.MaxValue, y = c.path[0].y;
        Vector2 P = new Vector2(p.x, p.z);
        for (int i = 1; i < c.path.Count; i++)
        {
            Vector2 a = new Vector2(c.path[i - 1].x, c.path[i - 1].z), b = new Vector2(c.path[i].x, c.path[i].z);
            Vector2 ab = b - a;
            float k = Mathf.Clamp01(Vector2.Dot(P - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
            float dist = (a + ab * k - P).sqrMagnitude;
            if (dist < best) { best = dist; y = Mathf.Lerp(c.path[i - 1].y, c.path[i].y, k); }
        }
        return y;
    }

    // ===================================================================== trees

    struct Seg { public Vector2 a, b; public float r; }

    static List<Seg> KeepClearZones(Transform root)
    {
        var z = new List<Seg>();
        void Dot(Vector3 p, float r) { var v = new Vector2(p.x, p.z); z.Add(new Seg { a = v, b = v, r = r }); }
        void Line(Vector3 a, Vector3 b, float r) { z.Add(new Seg { a = new Vector2(a.x, a.z), b = new Vector2(b.x, b.z), r = r }); }

        var party = root.Find("Party");
        if (party != null) foreach (Transform c in party) Dot(c.position, 5f);
        var bandits = root.Find("Bandits");
        var stops = root.Find("BanditStopPoints");
        if (bandits != null)
            foreach (Transform b in bandits)
            {
                Dot(b.position, 4f);
                var s = stops != null ? stops.Find(b.name + "_Stop") : null;
                if (s != null) { Line(b.position, s.position, 3f); Dot(s.position, 5f); }
            }
        var shots = root.Find("CameraShots");
        if (shots != null)
            foreach (Transform s in shots)
            {
                Vector3 fw = s.forward; fw.y = 0f;
                if (fw.sqrMagnitude < 0.01f) { Dot(s.position, 5f); continue; }
                Line(s.position, s.position + fw.normalized * 25f, 4f);   // nothing right in front of the lens
            }
        return z;
    }

    bool TreeAllowed(Vector3 p, float dp, Ctx c, TerrainData data, float u, float v, List<Seg> clear, float baseY, System.Random rnd)
    {
        if (dp < 5.5f) return false;                                              // the trail
        if (data.GetSteepness(u, v) > 38f) return false;
        Vector3 q = p - c.O;
        float t = Vector3.Dot(q, c.f), d = Vector3.Dot(q, c.r);
        // the view of the city: a wedge from the end of the trail to the plateau
        if (t > c.tEnd + 4f && t < c.tCity && Mathf.Abs(d) < 22f + 0.45f * (t - c.tEnd)) return false;
        if (Vector3.Distance(Flat0(p), Flat0(c.city)) < cityPlateauRadius + 40f) return false;
        // high peaks: thinner forest
        float height = data.GetInterpolatedHeight(u, v) + baseY;
        if (height > c.yEnd + mountainHeight * 1.1f && rnd.NextDouble() < 0.6) return false;
        Vector2 P = new Vector2(p.x, p.z);
        foreach (var s in clear)
        {
            Vector2 ab = s.b - s.a;
            float k = ab.sqrMagnitude < 1e-4f ? 0f : Mathf.Clamp01(Vector2.Dot(P - s.a, ab) / ab.sqrMagnitude);
            if ((s.a + ab * k - P).sqrMagnitude < s.r * s.r) return false;
        }
        return true;
    }

    // ===================================================================== helpers

    static Terrain FindOldTerrain()
    {
        var scene = SceneManager.GetActiveScene();
        foreach (var go in scene.GetRootGameObjects())
            foreach (var t in go.GetComponentsInChildren<Terrain>(false))
                if (t.name != "ForestTerrain") return t;
        foreach (var go in scene.GetRootGameObjects())
            foreach (var t in go.GetComponentsInChildren<Terrain>(false)) return t;
        return null;
    }

    static float Fbm(float x, float z, int oct)
    {
        float sum = 0f, amp = 1f, norm = 0f, f = 1f;
        for (int i = 0; i < oct; i++) { sum += amp * (Mathf.PerlinNoise(x * f, z * f) * 2f - 1f); norm += amp; amp *= 0.5f; f *= 2.03f; }
        return sum / norm;
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude < 1e-6f ? Vector3.forward : v.normalized; }
    static Vector3 Flat0(Vector3 v) { v.y = 0f; return v; }

    static void EnsureFolder(string path)
    {
        string[] parts = path.Split('/');
        string cur = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = cur + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
            cur = next;
        }
    }
}
