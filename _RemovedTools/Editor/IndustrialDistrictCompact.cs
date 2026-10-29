using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Distrito Industrial compacto, pensado para a camera lateral (yaw 0: camera no -Z olhando para +Z,
// o jogador corre ao longo de X). As ruas correm em X, em tres niveis de profundidade e de altura,
// com fileiras de predios entre elas para dar camadas (parallax) e um canal afundado na frente.
//
//  z (sul -> norte, da camera para o fundo)      altura
//  -334..-328  borda / muro baixo (primeiro plano)
//  -328..-322  S1 Rua do Canal (cais)            3,5
//  -322..-314  canal (agua 0,95)
//  -314..-300  R1 corticos na margem norte       3,5
//  -300..-294  S2 Rua das Fabricas               3,5
//  -294..-276  R2 fabricas                       3,5
//  -276        muro de arrimo (sobe 3,5 m)
//  -272..-266  S3 Terraco da Fundicao            7,0
//  -266..-240  R3 fundicao / fabrica grande      7,0
//  -236..-226  fundo (aterro da ferrovia)        10,5
//
// Precisa das cenas Kirkestrand e Kirkestrand_Industrial abertas juntas.
public static class IndustrialDistrictCompact
{
    public const float X0 = -262f, X1 = -182f;       // 80 m ao longo da camera
    public const float ZSouth = -330f, ZNorth = -226f;

    public const float S1z0 = -328f, S1z1 = -322f, CanalZ = -318f, R1z0 = -313.2f, R1z1 = -300f;
    public const float S2z0 = -300f, S2z1 = -294f, R2z0 = -294f, TerraceZ = -276f;
    public const float S3z0 = -272f, S3z1 = -266f, R3z0 = -266f, R3z1 = -240f, BackZ = -236f;

    public const float Low = 3.5f, Mid = 7.0f, High = 10.5f;
    const float WaterY = 0.95f, HalfWater = 3.3f, CutHalf = 4.8f;
    const float TerrainH = 32f;

    // gaps (becos) em X
    static readonly Vector2[] R1Lots = { new Vector2(-262f, -246f), new Vector2(-243f, -226f), new Vector2(-223f, -205f), new Vector2(-202f, -182f) };
    static readonly Vector2[] R2Lots = { new Vector2(-262f, -238f), new Vector2(-235f, -210f), new Vector2(-207f, -182f) };
    static readonly float[] BridgeX = { -244.5f, -203.5f };
    static readonly float[] StairX = { -236.5f, -208.5f };

    static Scene industrial, kirk;
    static Transform root;
    static readonly List<string> report = new List<string>();
    static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

    [MenuItem("Tools/Kirkestrand/Build Compact Industrial District")]
    public static void Build()
    {
        report.Clear();
        industrial = SceneManager.GetSceneByName("Kirkestrand_Industrial");
        kirk = SceneManager.GetSceneByName("Kirkestrand");
        if (!industrial.isLoaded || !kirk.isLoaded) { Debug.LogError("[Compact] Abra Kirkestrand e Kirkestrand_Industrial juntas."); return; }

        // o distrito grande fica desativado (nao apagado), para referencia
        foreach (var r in industrial.GetRootGameObjects())
        {
            if (r.name == "IndustrialDistrict" && r.activeSelf) { r.SetActive(false); report.Add("distrito grande (200x200) desativado"); }
            if (r.name == "IndustrialCompact") Object.DestroyImmediate(r);
        }
        root = new GameObject("IndustrialCompact").transform;
        SceneManager.MoveGameObjectToScene(root.gameObject, industrial);

        LoadMaterials();
        Terrain terrain = null;
        foreach (var r in kirk.GetRootGameObjects()) { var t = r.GetComponentInChildren<Terrain>(); if (t != null) { terrain = t; break; } }
        ShapeTerrain(terrain);

        var ground = Group("Ground");
        var blocks = Group("Blocks");
        var canal = Group("Canal");
        var walls = Group("Walls");
        var walk = Group("Walkable");
        var over = Group("Overhead");
        var back = Group("Backdrop");

        BuildStreets(ground);
        BuildBlocks(blocks);
        BuildCanal(canal);
        BuildTerraceWalls(walls);
        BuildRamps(ground, walk);
        BuildRoadBounds(walk);
        BuildOverheadPlaceholders(over);
        BuildBackdrop(back);
        BuildCameraZones(Group("CameraZones"));

        EditorSceneManager.MarkSceneDirty(industrial);
        EditorSceneManager.SaveScene(industrial);
        Debug.Log("[Compact]\n" + string.Join("\n", report));
    }

    // ---------- util ----------

    static Transform Group(string n) { var t = new GameObject(n).transform; t.SetParent(root, false); return t; }

    static GameObject Box(Transform parent, string name, float x0, float z0, float x1, float z1, float y0, float y1, string mat, bool collider = true)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f);
        go.transform.localScale = new Vector3(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0), Mathf.Abs(z1 - z0));
        if (!collider) Object.DestroyImmediate(go.GetComponent<BoxCollider>());
        go.GetComponent<MeshRenderer>().sharedMaterial = mats[mat];
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.BatchingStatic | StaticEditorFlags.NavigationStatic);
        return go;
    }

    static Bounds Measure(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static void LoadMaterials()
    {
        foreach (var k in new[] { "Street", "Block", "House", "Warehouse", "Factory", "Civic", "Wall", "Water", "Bridge", "Rail", "StreetAsphalt", "BlockConcrete" })
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Blockout/BO_" + k + ".mat");
            if (m != null) mats[k] = m;
        }
        if (!mats.ContainsKey("StreetAsphalt")) mats["StreetAsphalt"] = mats["Street"];
        if (!mats.ContainsKey("BlockConcrete")) mats["BlockConcrete"] = mats["Block"];
        var water = AssetDatabase.LoadAssetAtPath<Material>("Assets/LeartesStudios/SpanishCottage/HDRP/Art/Materials/M_NormalWater.mat");
        if (water != null) mats["Water"] = water;
    }

    // altura do terreno desejada dentro do distrito
    static float ZoneHeight(float z)
    {
        if (z < TerraceZ) return Low;
        if (z < BackZ) return Mid;
        return High;
    }

    // ---------- terreno ----------

    static void ShapeTerrain(Terrain t)
    {
        var td = t.terrainData;
        string path = AssetDatabase.GetAssetPath(td);
        string name = System.IO.Path.GetFileNameWithoutExtension(path);
        string backup = "Assets/TerrainBackup/" + name + "_before_compact.asset";
        if (!System.IO.File.Exists(backup)) AssetDatabase.CopyAsset(path, backup);
        var original = AssetDatabase.LoadAssetAtPath<TerrainData>("Assets/TerrainBackup/" + name + "_before_flatten.asset");
        if (original == null) { report.Add("SEM backup original do terreno; nada feito no terreno"); return; }

        int res = td.heightmapResolution;
        var tp = t.transform.position;
        // regiao: distrito grande antigo + bordas + canal ate o rio
        float rx0 = -330f, rx1 = -30f, rz0 = -370f, rz1 = -100f;
        int ix0 = Mathf.Clamp(Mathf.FloorToInt((rx0 - tp.x) / td.size.x * (res - 1)), 0, res - 1);
        int ix1 = Mathf.Clamp(Mathf.CeilToInt((rx1 - tp.x) / td.size.x * (res - 1)), 0, res - 1);
        int iz0 = Mathf.Clamp(Mathf.FloorToInt((rz0 - tp.z) / td.size.z * (res - 1)), 0, res - 1);
        int iz1 = Mathf.Clamp(Mathf.CeilToInt((rz1 - tp.z) / td.size.z * (res - 1)), 0, res - 1);
        int w = ix1 - ix0 + 1, h = iz1 - iz0 + 1;
        var src = original.GetHeights(ix0, iz0, w, h);
        var dst = new float[h, w];
        const float blend = 14f;
        for (int j = 0; j < h; j++)
        {
            float z = tp.z + (iz0 + j) / (float)(res - 1) * td.size.z;
            for (int i = 0; i < w; i++)
            {
                float x = tp.x + (ix0 + i) / (float)(res - 1) * td.size.x;
                float dx = Mathf.Max(Mathf.Max(X0 - x, 0f), x - X1);
                float dz = Mathf.Max(Mathf.Max(ZSouth - z, 0f), z - ZNorth);
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                float zc = Mathf.Clamp(z, ZSouth, ZNorth);
                float target = ZoneHeight(zc) / TerrainH;
                float hgt = d <= 0f ? target : (d >= blend ? src[j, i] : Mathf.Lerp(target, src[j, i], Mathf.SmoothStep(0f, 1f, d / blend)));
                // canal: de dentro do rio (x -325) ate o fim do distrito
                if (x >= -325f && x <= X1 + 2f)
                {
                    float dc = Mathf.Abs(z - CanalZ);
                    if (dc < CutHalf) hgt = 0f;
                    else if (dc < CutHalf + 1.5f) hgt = Mathf.Lerp(0f, hgt, (dc - CutHalf) / 1.5f);
                }
                dst[j, i] = hgt;
            }
        }
        td.SetHeights(ix0, iz0, dst);

        // arvores: devolve as do backup fora do distrito novo e tira as de dentro
        var keep = new List<TreeInstance>();
        int restored = 0, removed = 0;
        var before = AssetDatabase.LoadAssetAtPath<TerrainData>(backup);
        foreach (var ti in (before != null ? before.treeInstances : td.treeInstances))
        {
            float wx = tp.x + ti.position.x * td.size.x, wz = tp.z + ti.position.z * td.size.z;
            if (wx >= X0 && wx <= X1 && wz >= ZSouth && wz <= ZNorth) { removed++; continue; }
            keep.Add(ti);
        }
        foreach (var ti in original.treeInstances)
        {
            float wx = tp.x + ti.position.x * td.size.x, wz = tp.z + ti.position.z * td.size.z;
            bool inOld = wx >= -262f && wx <= -62f && wz >= -330f && wz <= -130f;
            bool inNew = wx >= X0 && wx <= X1 && wz >= ZSouth && wz <= ZNorth;
            if (inOld && !inNew) { keep.Add(ti); restored++; }
        }
        td.SetTreeInstances(keep.ToArray(), true);
        EditorUtility.SetDirty(td);
        AssetDatabase.SaveAssets();
        t.Flush();
        report.Add("terreno: fora do distrito novo voltou ao original; niveis 3,5 / 7,0 / 10,5; canal ate o rio (x -325); arvores devolvidas " + restored + ", removidas " + removed + " (backup " + backup + ")");
    }

    // ---------- ruas ----------

    static void BuildStreets(Transform g)
    {
        // S1 entra pelo portao (oeste) e encosta na area do portao da cidade
        Box(g, "S1_RuaDoCanal", X0, ZSouth, X1, S1z1, Low - 0.5f, Low + 0.03f, "StreetAsphalt");
        Box(g, "S2_RuaDasFabricas", X0, S2z0, X1, S2z1, Low - 0.5f, Low + 0.03f, "StreetAsphalt");
        Box(g, "S3_TerracoFundicao", X0, S3z0, X1, S3z1, Mid - 0.5f, Mid + 0.03f, "StreetAsphalt");
        // patamar entre o muro de arrimo e S3
        Box(g, "Terraco_Borda", X0, TerraceZ, X1, S3z0, Mid - 0.5f, Mid + 0.03f, "BlockConcrete");
        // becos atraves de R1 (das pontes ate S2)
        foreach (var x in BridgeX) Box(g, "Beco_R1", x - 1.5f, R1z0, x + 1.5f, R1z1, Low - 0.5f, Low + 0.03f, "StreetAsphalt");
        report.Add("ruas: S1 cais (3,5), S2 fabricas (3,5), S3 terraco (7,0), 2 becos; largura 6 m");
    }

    // ---------- lotes (placeholders ate vestir com assets) ----------

    // Cada fileira: lado SUL alto (fundo da rua da frente) e lado NORTE baixo (primeiro plano da rua de tras),
    // para a camera lateral de cada rua passar por cima da fileira da frente.
    public const float R1Split = -309f, R1LowEnd = -303f;   // R1: alto -313..-309, baixo -309..-303, calcada -303..-300
    public const float R2Split = -286f, R2LowStart = -285f, R2LowEnd = -279f; // R2: alto -294..-286, baixo -285..-279

    static void BuildBlocks(Transform g)
    {
        int n = 0;
        var rng = new System.Random(7);
        foreach (var lot in R1Lots)
        {
            float hgt = 14f + (float)rng.NextDouble() * 6f;
            Box(g, "PH_R1_Cortico_Alto", lot.x, R1z0 + 0.6f, lot.y, R1Split, Low, Low + hgt, "House"); n++;
            Box(g, "PH_R1_Oficina_Baixa", lot.x, R1Split, lot.y, R1LowEnd, Low, Low + 3f, "Warehouse"); n++;
        }
        foreach (var lot in R2Lots)
        {
            float hgt = 12f + (float)rng.NextDouble() * 3f;
            Box(g, "PH_R2_Fabrica_Alta", lot.x, R2z0, lot.y, R2Split, Low, Low + hgt, "Factory"); n++;
            Box(g, "PH_R2_Galpao_Baixo", lot.x, R2LowStart, lot.y, R2LowEnd, Low, Low + 6f, "Warehouse"); n++;
        }
        Box(g, "PH_R3_Fundicao", X0, R3z0, -215f, R3z1, Mid, Mid + 15f, "Factory"); n++;
        Box(g, "PH_R3_FabricaGrande", -212f, R3z0, X1, R3z1, Mid, Mid + 12f, "Factory"); n++;
        // boca da fornalha virada para S3 (camera)
        var fire = Box(g, "PH_Fundicao_Fornalha", -242f, R3z0 - 0.4f, -234f, R3z0 + 0.3f, Mid, Mid + 8f, "Factory", false);
        var fm = AssetDatabase.LoadAssetAtPath<Material>("Assets/Blockout/BO_Fire.mat");
        if (fm != null) fire.GetComponent<MeshRenderer>().sharedMaterial = fm;
        var l = new GameObject("Fundicao_Luz").AddComponent<Light>();
        l.transform.SetParent(g, false);
        l.transform.position = new Vector3(-238f, Mid + 4f, R3z0 - 3f);
        l.type = LightType.Point; l.color = new Color(1f, 0.55f, 0.2f); l.intensity = 6f; l.range = 22f;
        report.Add("lotes: " + n + " placeholders (fileiras altas ao sul, baixas ao norte de cada rua)");
    }

    // ---------- canal (mesmo metodo do rio da cidade) ----------

    static GameObject FindKirk(string rootName, string childPrefix)
    {
        foreach (var r in kirk.GetRootGameObjects())
        {
            if (r.name != rootName) continue;
            if (childPrefix == null) return r;
            foreach (Transform k in r.transform) if (k.name.StartsWith(childPrefix)) return k.gameObject;
        }
        return null;
    }

    static void BuildCanal(Transform g)
    {
        var water = Box(g, "Canal_Agua", -325f, CanalZ - HalfWater, X1 + 1f, CanalZ + HalfWater, WaterY - 0.1f, WaterY, "Water", false);
        int walls = StoneWallRun(g, "Canal_Muro", -300f, X1, CanalZ - HalfWater, 0f, Low, 0f);
        walls += StoneWallRun(g, "Canal_Muro", -300f, X1, CanalZ + HalfWater, 0f, Low, 180f);
        // fim do canal: galeria fechada no leste
        Box(g, "Canal_Galeria_Fim", X1, CanalZ - CutHalf, X1 + 2f, CanalZ + CutHalf, 0f, Low + 0.5f, "Wall");

        var src = FindKirk("Bridge", null);
        int bridges = 0;
        if (src != null)
        {
            var deck = src.transform.Find("Stone Archway Bridge (1)");
            Vector3 axis = deck != null ? deck.right : src.transform.right;
            float srcYaw = Mathf.Atan2(axis.x, axis.z) * Mathf.Rad2Deg;
            foreach (var x in BridgeX)
            {
                var go = Object.Instantiate(src);
                SceneManager.MoveGameObjectToScene(go, industrial);
                go.transform.SetParent(g, true);
                go.name = "Canal_Ponte";
                go.transform.rotation = Quaternion.Euler(0f, 0f - srcYaw, 0f) * src.transform.rotation; // vao ao longo de Z
                go.transform.position = Vector3.zero;
                var b = Measure(go);
                go.transform.position = new Vector3(x - b.center.x, src.transform.position.y, CanalZ - b.center.z);
                bridges++;
            }
        }
        report.Add("canal: agua do rio a " + WaterY + " m, " + walls + " pecas de muro de pedra, " + bridges + " pontes de pedra");
    }

    // corre pecas da pedra rebitada (do rio da cidade) ao longo de X, do 'bottom' ao 'top'
    static int StoneWallRun(Transform g, string name, float xFrom, float xTo, float zLine, float bottom, float top, float faceYaw)
    {
        var src = FindKirk("WallAroundRiver", "Meshy_AI_Riveted_Stone_Wall");
        if (src == null) { report.Add("FALTA WallAroundRiver"); return 0; }
        var e = src.transform.eulerAngles;
        var probe = Object.Instantiate(src);
        SceneManager.MoveGameObjectToScene(probe, industrial);
        probe.transform.rotation = Quaternion.Euler(e.x, 0f, e.z);
        float k = (top - bottom) / Measure(probe).size.y;
        probe.transform.localScale = src.transform.localScale * k;
        var size = Measure(probe).size;
        Object.DestroyImmediate(probe);
        bool longX = size.x >= size.z;
        float len = longX ? size.x : size.z, thick = longX ? size.z : size.x;
        float step = len * 0.95f;
        float off = faceYaw == 0f ? -thick * 0.5f : thick * 0.5f;
        int n = 0;
        for (float x = xFrom + step * 0.5f; x < xTo; x += step)
        {
            var go = Object.Instantiate(src);
            SceneManager.MoveGameObjectToScene(go, industrial);
            go.transform.SetParent(g, true);
            go.name = name;
            go.transform.rotation = Quaternion.Euler(e.x, (longX ? 0f : 90f) + faceYaw, e.z);
            go.transform.localScale = src.transform.localScale * k;
            go.transform.position = Vector3.zero;
            var b = Measure(go);
            go.transform.position = new Vector3(x, bottom, zLine + off) - new Vector3(b.center.x, b.min.y, b.center.z);
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.BatchingStatic);
            n++;
        }
        return n;
    }

    // ---------- muros de arrimo dos niveis (mesma pedra, face para a camera) ----------

    static void BuildTerraceWalls(Transform g)
    {
        int n = StoneWallRun(g, "Arrimo_Terraco", X0, X1, TerraceZ, Low, Mid, 0f);
        n += StoneWallRun(g, "Arrimo_Fundo", X0, X1, BackZ, Mid, High, 0f);
        report.Add("muros de arrimo: " + n + " pecas (3,5 -> 7,0 em z " + TerraceZ + " e 7,0 -> 10,5 em z " + BackZ + ")");
    }

    // ---------- rampas/escadas de S2 ate S3 ----------

    static void BuildRamps(Transform g, Transform walk)
    {
        foreach (var x in StairX)
        {
            float z0 = S2z1, z1 = S3z0, len = z1 - z0, rise = Mid - Low;
            float ang = Mathf.Atan2(rise, len) * Mathf.Rad2Deg;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Escada_S2_S3";
            go.transform.SetParent(g, false);
            go.transform.position = new Vector3(x, (Low + Mid) * 0.5f, (z0 + z1) * 0.5f);
            go.transform.rotation = Quaternion.Euler(-ang, 0f, 0f);
            go.transform.localScale = new Vector3(3f, 0.25f, Mathf.Sqrt(len * len + rise * rise));
            go.GetComponent<MeshRenderer>().sharedMaterial = mats["BlockConcrete"];
            go.AddComponent<StairsRamp>();
        }
        report.Add("escadas: 2 rampas S2 -> S3 com StairsRamp (falta trocar pelo modelo de escada)");
    }

    // ---------- area caminhavel (RoadBounds) ----------

    static void Road(Transform walk, string name, float x0, float z0, float x1, float z1, float y)
    {
        var go = new GameObject(name);
        go.transform.SetParent(walk, false);
        go.transform.position = new Vector3((x0 + x1) * 0.5f, y, (z0 + z1) * 0.5f);
        var bc = go.AddComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.size = new Vector3(Mathf.Abs(x1 - x0), 3f, Mathf.Abs(z1 - z0));
        go.AddComponent<RoadBounds>();
    }

    static void BuildRoadBounds(Transform walk)
    {
        Road(walk, "RoadBounds (S1 Canal)", X0 - 6f, S1z0 - 6f, X1, S1z1, Low);
        Road(walk, "RoadBounds (S2 Fabricas)", X0, S2z0, X1, S2z1, Low);
        Road(walk, "RoadBounds (S3 Terraco)", X0, S3z0, X1, S3z1, Mid);
        foreach (var x in BridgeX) Road(walk, "RoadBounds (Ponte e Beco)", x - 1.5f, S1z1 - 0.5f, x + 1.5f, R1z1 + 0.5f, Low);
        foreach (var x in StairX) Road(walk, "RoadBounds (Escada)", x - 1.5f, S2z1 - 0.5f, x + 1.5f, S3z0 + 0.5f, (Low + Mid) * 0.5f);
        report.Add("RoadBounds: 3 ruas, 2 pontes+becos, 2 escadas");
    }

    // ---------- passarelas sobre as ruas (placeholders) ----------

    static void BuildOverheadPlaceholders(Transform g)
    {
        // sobre S2, ligando R1 e R2
        Box(g, "PH_Passarela_S2_a", -255f, R1z1 - 1f, -252f, R2z0 + 1f, Low + 9f, Low + 9.6f, "Rail", false);
        Box(g, "PH_Passarela_S2_b", -219f, R1z1 - 1f, -216f, R2z0 + 1f, Low + 11f, Low + 11.6f, "Rail", false);
        // sobre S3, do telhado de R2 para R3
        Box(g, "PH_Passarela_S3", -196f, TerraceZ - 2f, -193f, R3z0 + 1f, Mid + 7f, Mid + 7.6f, "Rail", false);
        // canos atravessando S2
        var pipe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pipe.name = "PH_Cano_S2";
        Object.DestroyImmediate(pipe.GetComponent<CapsuleCollider>());
        pipe.transform.SetParent(g, false);
        pipe.transform.position = new Vector3(-230f, Low + 7f, (R1z1 + R2z0) * 0.5f);
        pipe.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        pipe.transform.localScale = new Vector3(0.9f, 5f, 0.9f);
        pipe.GetComponent<MeshRenderer>().sharedMaterial = mats["Rail"];
        report.Add("passarelas: 3 + 1 cano atravessando as ruas (placeholders)");
    }

    // ---------- fundo: aterro da ferrovia e chamines distantes ----------

    static void BuildBackdrop(Transform g)
    {
        Box(g, "PH_Aterro_Ferrovia", X0 - 20f, BackZ, X1 + 20f, ZNorth, Mid, High + 0.5f, "Wall");
        Box(g, "PH_Viaduto", X0 - 20f, -232f, X1 + 20f, -228f, High + 0.5f, High + 1.8f, "Rail", false);
        var rng = new System.Random(3);
        for (int i = 0; i < 6; i++)
        {
            float x = X0 + 6f + i * 14f + (float)rng.NextDouble() * 4f;
            var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            c.name = "PH_Chamine_Fundo";
            Object.DestroyImmediate(c.GetComponent<CapsuleCollider>());
            c.transform.SetParent(g, false);
            float hgt = 30f + (float)rng.NextDouble() * 20f;
            c.transform.position = new Vector3(x, High + hgt * 0.5f, -222f - (float)rng.NextDouble() * 20f);
            c.transform.localScale = new Vector3(2.4f, hgt * 0.5f, 2.4f);
            var cm = AssetDatabase.LoadAssetAtPath<Material>("Assets/Blockout/BO_ChimneyBrick.mat");
            c.GetComponent<MeshRenderer>().sharedMaterial = cm != null ? cm : mats["Factory"];
        }
        report.Add("fundo: aterro da ferrovia (10,5 m), viaduto e 6 chamines distantes");
    }
    // ---------- uma CameraZone por rua (camera lateral, yaw 0) ----------

    static void Zone(Transform g, string name, float z0, float z1, float pitch, float distance, float height)
    {
        var go = new GameObject(name);
        go.transform.SetParent(g, false);
        go.transform.position = new Vector3((X0 + X1) * 0.5f, 10f, (z0 + z1) * 0.5f);
        var bc = go.AddComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.size = new Vector3(X1 - X0 + 12f, 24f, z1 - z0);
        var zone = go.AddComponent<CameraZone>();
        var so = new SerializedObject(zone);
        var p = so.FindProperty("preset");
        p.FindPropertyRelative("yaw").floatValue = 0f;
        p.FindPropertyRelative("pitch").floatValue = pitch;
        p.FindPropertyRelative("distance").floatValue = distance;
        p.FindPropertyRelative("height").floatValue = height;
        p.FindPropertyRelative("lateralOffset").floatValue = 0f;
        p.FindPropertyRelative("fov").floatValue = 28f;
        p.FindPropertyRelative("blendTime").floatValue = 1f;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    public static readonly float[] ZoneS1 = { 30f, 15f }, ZoneS2 = { 32f, 18f }, ZoneS3 = { 30f, 20f };

    static void BuildCameraZones(Transform g)
    {
        Zone(g, "CameraZone (S1 Canal)", ZSouth, R1z0, ZoneS1[0], ZoneS1[1], 1.6f);
        Zone(g, "CameraZone (S2 Fabricas)", R1z0, R2Split, ZoneS2[0], ZoneS2[1], 1.6f);
        Zone(g, "CameraZone (S3 Terraco)", R2Split, R3z1, ZoneS3[0], ZoneS3[1], 1.6f);
        report.Add("camera: 3 CameraZones (pitch/dist S1 18/16, S2 32/18, S3 30/20, fov 28)");
    }

}
