using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Gera o blockout (caixas cinza) do Distrito Industrial numa cena nova.
// Eixos: u = leste (+X), v = norte (+Z). Origem = canto sudoeste, junto ao portao com os guardas.
public static class IndustrialDistrictBlockout
{
    const string ScenePath = "Assets/Scenes/Kirkestrand_Industrial.unity";
    const string MatFolder = "Assets/Blockout";

    static readonly Vector3 Origin = new Vector3(-262f, 0f, -330f);

    const float Block = 40f;
    const float Street = 8f;
    const float Pitch = 48f;   // bloco + rua
    const float Size = 200f;   // lado do distrito
    const int Grid = 4;

    static Transform root;
    static Transform[,] chunks = new Transform[Grid, Grid];
    static Dictionary<string, Material> mats = new Dictionary<string, Material>();

    [MenuItem("Tools/Kirkestrand/Generate Industrial Blockout")]
    public static void Generate()
    {
        if (System.IO.File.Exists(ScenePath))
        {
            Debug.LogError("[Blockout] A cena " + ScenePath + " ja existe; nada foi gerado.");
            return;
        }

        for (int i = 0; i < EditorSceneManager.sceneCount; i++)
        {
            if (EditorSceneManager.GetSceneAt(i).isDirty)
            {
                Debug.LogError("[Blockout] Ha cena com alteracoes nao salvas; salve antes de gerar.");
                return;
            }
        }

        EnsureMaterials();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        root = new GameObject("IndustrialDistrict").transform;
        root.position = Origin;

        for (int r = 0; r < Grid; r++)
        {
            for (int c = 0; c < Grid; c++)
            {
                var chunk = new GameObject("Chunk_r" + r + "_c" + c).transform;
                chunk.SetParent(root, false);
                chunk.localPosition = new Vector3(c * Pitch, 0f, r * Pitch);
                foreach (var sub in new[] { "Static", "Props", "NPCs" })
                {
                    var t = new GameObject(sub).transform;
                    t.SetParent(chunk, false);
                }
                chunks[r, c] = chunk;
            }
        }

        BuildGround();
        BuildBlocks();
        BuildCanal();
        BuildPerimeter();
        BuildContext();

        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("[Blockout] Distrito Industrial gerado em " + ScenePath);
    }

    // ---------- chunks ----------

    static Transform ChunkAt(float u, float v, string sub)
    {
        int c = Mathf.Clamp(Mathf.FloorToInt(u / Pitch), 0, Grid - 1);
        int r = Mathf.Clamp(Mathf.FloorToInt(v / Pitch), 0, Grid - 1);
        return chunks[r, c].Find(sub);
    }

    // ---------- primitivas ----------

    // caixa em coordenadas do distrito (u0..u1, v0..v1, y0..y1); parent em espaco do root
    static GameObject Box(Transform parent, string name, float u0, float v0, float u1, float v1, float y0, float y1, string mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = root.position + new Vector3((u0 + u1) * 0.5f, (y0 + y1) * 0.5f, (v0 + v1) * 0.5f);
        go.transform.localScale = new Vector3(u1 - u0, y1 - y0, v1 - v0);
        go.GetComponent<MeshRenderer>().sharedMaterial = mats[mat];
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.BatchingStatic | StaticEditorFlags.NavigationStatic);
        return go;
    }

    static GameObject Cylinder(Transform parent, string name, float u, float v, float radius, float y0, float y1, string mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = root.position + new Vector3(u, (y0 + y1) * 0.5f, v);
        go.transform.localScale = new Vector3(radius * 2f, (y1 - y0) * 0.5f, radius * 2f);
        go.GetComponent<MeshRenderer>().sharedMaterial = mats[mat];
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.BatchingStatic);
        return go;
    }

    // ---------- terreno das ruas e quarteiroes ----------

    static void BuildGround()
    {
        for (int r = 0; r < Grid; r++)
        {
            for (int c = 0; c < Grid; c++)
            {
                float u0 = c * Pitch, v0 = r * Pitch;
                float u1 = c == Grid - 1 ? Size : u0 + Pitch;
                float v1 = r == Grid - 1 ? Size : v0 + Pitch;
                var st = chunks[r, c].Find("Static");
                // topo em 0,03 para nao brigar com o terreno nivelado em y = 0
                Box(st, "Ground_Street", u0, v0, u1, v1, -0.47f, 0.03f, "Street");
                Box(st, "Ground_Block", u0 + Street, v0 + Street, u0 + Pitch, v0 + Pitch, -0.5f, 0.06f, "Block");
            }
        }
    }

    // ---------- quarteiroes ----------

    static void BuildBlocks()
    {
        // linha r (sul->norte), coluna c (oeste->leste)
        string[,] kind = new string[Grid, Grid]
        {
            { "House",  "Office",   "Office",   "House"  },
            { "House",  "FactoryS", "FactoryS", "Depot"  },
            { "House",  "FactoryL", "FactoryL", "Depot"  },
            { "House",  "Foundry",  "Foundry",  "Tower"  },
        };

        for (int r = 0; r < Grid; r++)
        {
            for (int c = 0; c < Grid; c++)
            {
                float u0 = c * Pitch + Street, v0 = r * Pitch + Street;
                string k = kind[r, c];
                var rng = new System.Random(r * 31 + c * 7 + 5);
                string id = "r" + r + "c" + c;

                switch (k)
                {
                    case "House": BuildHouses(u0, v0, id, rng); break;
                    case "Office": BuildOffices(u0, v0, id, rng); break;
                    case "FactoryS": BuildFactory(u0, v0, id, 34f, 30f, 15f, 1); break;
                    case "FactoryL": BuildFactory(u0, v0, id, 36f, 36f, 20f, 2); break;
                    case "Depot": BuildDepot(u0, v0, id); break;
                    case "Tower": BuildWaterTower(u0, v0, id); break;
                    case "Foundry": if (c == 1) BuildFoundry(u0, v0); break; // ocupa c1 + c2
                }
            }
        }
    }

    // duas fileiras de casas, com um beco de 3 m no meio (ao longo de v)
    static void BuildHouses(float u0, float v0, string id, System.Random rng)
    {
        var st = ChunkAt(u0 + 1f, v0 + 1f, "Static");
        float lot = (Block - 3f) * 0.5f; // 18,5
        for (int side = 0; side < 2; side++)
        {
            float lu0 = u0 + side * (lot + 3f);
            for (int j = 0; j < 2; j++)
            {
                float lv0 = v0 + 1f + j * 19f;
                float h = 8f + (float)rng.NextDouble() * 4f;
                Box(st, "PH_Casa_" + id + "_" + (side * 2 + j), lu0 + 0.5f, lv0, lu0 + lot - 0.5f, lv0 + 18f, 0f, h, "House");
            }
        }
    }

    // duas fileiras de oficinas, com beco ao longo de u
    static void BuildOffices(float u0, float v0, string id, System.Random rng)
    {
        var st = ChunkAt(u0 + 1f, v0 + 1f, "Static");
        float lot = (Block - 3f) * 0.5f;
        for (int side = 0; side < 2; side++)
        {
            float lv0 = v0 + side * (lot + 3f);
            float h = 9f + (float)rng.NextDouble() * 3f;
            Box(st, "PH_Oficina_" + id + "_" + side, u0 + 1f, lv0 + 0.5f, u0 + Block - 1f, lv0 + lot - 0.5f, 0f, h, "Warehouse");
        }
    }

    static void BuildFactory(float u0, float v0, string id, float w, float d, float h, int chimneys)
    {
        var st = ChunkAt(u0 + 1f, v0 + 1f, "Static");
        float mu = u0 + (Block - w) * 0.5f, mv = v0 + (Block - d) * 0.5f;
        Box(st, "PH_Fabrica_" + id, mu, mv, mu + w, mv + d, 0f, h, "Factory");
        for (int i = 0; i < chimneys; i++)
        {
            Cylinder(st, "PH_Chamine_" + id + "_" + i, mu + w * (0.25f + 0.5f * i), mv + d * 0.5f, 1.4f, h, h + 28f, "Factory");
        }
    }

    static void BuildDepot(float u0, float v0, string id)
    {
        var st = ChunkAt(u0 + 1f, v0 + 1f, "Static");
        for (int i = 0; i < 3; i++)
        {
            float bu = u0 + 1.5f + i * 12.5f;
            Box(st, "PH_Deposito_" + id + "_" + i, bu, v0 + 4f, bu + 11f, v0 + Block - 4f, 0f, 7f, "Warehouse");
        }
    }

    static void BuildWaterTower(float u0, float v0, string id)
    {
        var st = ChunkAt(u0 + 1f, v0 + 1f, "Static");
        float cu = u0 + Block * 0.5f, cv = v0 + Block * 0.5f;
        Cylinder(st, "PH_TorreDagua_Tanque_" + id, cu, cv, 9f, 14f, 26f, "Factory");
        foreach (var o in new[] { new Vector2(-6f, -6f), new Vector2(6f, -6f), new Vector2(-6f, 6f), new Vector2(6f, 6f) })
        {
            Box(st, "PH_TorreDagua_Perna_" + id, cu + o.x - 0.75f, cv + o.y - 0.75f, cu + o.x + 0.75f, cv + o.y + 0.75f, 0f, 14f, "Rail");
        }
    }

    // ocupa os quarteiroes (3,1) e (3,2), com a boca da fornalha virada para a avenida (sul)
    static void BuildFoundry(float u0, float v0)
    {
        var st = ChunkAt(u0 + 1f, v0 + 1f, "Static");
        float fu0 = Pitch + Street;                 // 56
        float fu1 = 2f * Pitch + Block + Street - 0f; // 144
        float fv0 = 3f * Pitch + Street;            // 152
        float fv1 = fv0 + Block - 4f;
        Box(st, "PH_Fundicao", fu0, fv0, fu1, fv1, 0f, 24f, "Factory");
        for (int i = 0; i < 3; i++)
        {
            Cylinder(st, "PH_Fundicao_Chamine_" + i, fu0 + 18f + i * 24f, fv0 + 24f, 1.8f, 24f, 24f + 40f, "Factory");
        }
        // boca da fornalha, de frente para o fim da avenida principal (u = 96..104)
        Box(st, "PH_Fundicao_Fornalha", 95f, fv0 - 0.4f, 105f, fv0 + 0.6f, 0f, 11f, "Fire");

        var lightGo = new GameObject("PH_Fundicao_Luz");
        lightGo.transform.SetParent(ChunkAt(100f, fv0, "Props"), false);
        lightGo.transform.position = root.position + new Vector3(100f, 6f, fv0 - 3f);
        var l = lightGo.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.55f, 0.2f);
        l.intensity = 6f;
        l.range = 28f;
    }

    // ---------- canal derivado do rio ----------

    // entra pela muralha oeste (v = 148), segue para leste e volta ao sul por u = 148, saindo sob o muro sul
    static void BuildCanal()
    {
        float cw = 3f; // meia largura
        var parent = ChunkAt(10f, 148f, "Static");
        Box(parent, "Canal_Trecho_Oeste_Leste", -6f, 148f - cw, 148f + cw, 148f + cw, -0.3f, 0.07f, "Water");
        Box(ChunkAt(148f, 60f, "Static"), "Canal_Trecho_Norte_Sul", 148f - cw, -6f, 148f + cw, 148f - cw, -0.3f, 0.07f, "Water");

        // pontes onde as ruas cruzam o canal
        foreach (float bu in new[] { 52f, 100f })
        {
            Box(ChunkAt(bu, 148f, "Static"), "PH_Ponte_Canal_u" + (int)bu, bu - 4f, 148f - cw - 0.5f, bu + 4f, 148f + cw + 0.5f, -0.3f, 0.14f, "Bridge");
        }
        foreach (float bv in new[] { 52f, 100f })
        {
            Box(ChunkAt(148f, bv, "Static"), "PH_Ponte_Canal_v" + (int)bv, 148f - cw - 0.5f, bv - 4f, 148f + cw + 0.5f, bv + 4f, -0.3f, 0.14f, "Bridge");
        }
    }

    // ---------- muralha do distrito (com portoes) ----------

    static void WallSegments(string name, bool alongU, float fixedStart, float thickness, float height, params Vector2[] openings)
    {
        var cuts = new List<Vector2>(openings);
        cuts.Sort((a, b) => a.x.CompareTo(b.x));
        float cursor = -3f;
        int n = 0;
        foreach (var o in cuts)
        {
            if (o.x > cursor) PlaceWall(name + "_" + n++, alongU, fixedStart, thickness, height, cursor, o.x);
            cursor = o.y;
        }
        if (cursor < Size + 3f) PlaceWall(name + "_" + n, alongU, fixedStart, thickness, height, cursor, Size + 3f);
    }

    static void PlaceWall(string name, bool alongU, float fixedStart, float thickness, float height, float a, float b)
    {
        if (alongU)
        {
            Box(ChunkAt((a + b) * 0.5f, fixedStart, "Static"), name, a, fixedStart, b, fixedStart + thickness, 0f, height, "Wall");
        }
        else
        {
            Box(ChunkAt(fixedStart, (a + b) * 0.5f, "Static"), name, fixedStart, a, fixedStart + thickness, b, 0f, height, "Wall");
        }
    }

    static void BuildPerimeter()
    {
        float h = 8f;
        // sul: portao de entrada (guardas + Mads) e galeria do canal
        WallSegments("Muro_Sul", true, -3f, 3f, h, new Vector2(2f, 10f), new Vector2(145f, 151f));
        // norte: passagem para a estacao (rua u = 48..56)
        WallSegments("Muro_Norte", true, Size, 3f, h, new Vector2(48f, 56f));
        // oeste: comporta do canal (v = 145..151)
        WallSegments("Muro_Oeste", false, -3f, 3f, h, new Vector2(145f, 151f));
        // leste: portao do Quartel da Polyzia (v = 96..104)
        WallSegments("Muro_Leste", false, Size, 3f, h, new Vector2(96f, 104f));

        // marcadores de portao para as proximas etapas
        Marker("Marker_Portao_Entrada", 6f, 0f);
        Marker("Marker_Passagem_Estacao", 52f, Size);
        Marker("Marker_Portao_Polyzia", Size, 100f);
        Marker("Marker_Comporta_Canal", 0f, 148f);
    }

    static void Marker(string name, float u, float v)
    {
        var go = new GameObject(name);
        go.transform.SetParent(ChunkAt(Mathf.Min(u, Size - 1f), Mathf.Min(v, Size - 1f), "Props"), false);
        go.transform.position = root.position + new Vector3(u, 0f, v);
    }

    // ---------- contexto fora do distrito: estacao Jernrail (norte) e Quartel da Polyzia (leste) ----------

    static void BuildContext()
    {
        var north = new GameObject("Context_Estacao_Jernrail").transform;
        north.SetParent(root, false);
        Box(north, "PH_Viaduto_Ferroviario", -20f, 204f, 220f, 214f, 5f, 6.5f, "Rail");
        for (float u = -20f; u <= 220f; u += 20f)
        {
            Box(north, "PH_Viaduto_Pilar", u - 1.5f, 207f, u + 1.5f, 211f, 0f, 5f, "Rail");
        }
        Box(north, "PH_Estacao_Jernrail", 40f, 222f, 160f, 262f, 0f, 14f, "Civic");

        var east = new GameObject("Context_Quartel_Polyzia").transform;
        east.SetParent(root, false);
        Box(east, "PH_Quartel_Polyzia", 212f, 76f, 248f, 124f, 0f, 16f, "Civic");
        Box(east, "PH_Quartel_Patio", 206f, 90f, 212f, 110f, 0f, 0.06f, "Block");
    }

    // ---------- materiais ----------

    static void EnsureMaterials()
    {
        if (!AssetDatabase.IsValidFolder(MatFolder)) AssetDatabase.CreateFolder("Assets", "Blockout");

        Mat("Street", new Color(0.18f, 0.18f, 0.20f));
        Mat("Block", new Color(0.30f, 0.29f, 0.27f));
        Mat("House", new Color(0.45f, 0.50f, 0.56f));
        Mat("Warehouse", new Color(0.40f, 0.40f, 0.32f));
        Mat("Factory", new Color(0.55f, 0.36f, 0.26f));
        Mat("Civic", new Color(0.50f, 0.16f, 0.16f));
        Mat("Wall", new Color(0.52f, 0.52f, 0.54f));
        Mat("Water", new Color(0.10f, 0.35f, 0.60f));
        Mat("Bridge", new Color(0.80f, 0.50f, 0.15f));
        Mat("Rail", new Color(0.20f, 0.20f, 0.22f));
        var fire = Mat("Fire", new Color(1f, 0.45f, 0.1f));
        fire.EnableKeyword("_EMISSION");
        fire.SetColor("_EmissionColor", new Color(2f, 0.8f, 0.2f));
    }

    static Material Mat(string key, Color color)
    {
        string path = MatFolder + "/BO_" + key + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", 0.1f);
            AssetDatabase.CreateAsset(m, path);
        }
        mats[key] = m;
        return m;
    }
}
