using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Troca o blockout do Distrito Industrial por assets reais (Police Station URP, Cyberpunk Port City, CFXR).
// Tudo que este script cria fica em "<chunk>/Static/Dressing"; rodar de novo refaz so essas pastas.
// Os placeholders PH_* sao apenas desativados.
public static class IndustrialDistrictDresser
{
    const string Police = "Assets/LeartesStudios/RetroPoliceStation/Art/Prefabs/";
    const string Port = "Assets/LeartesStudios/Cyberpunk Port City/HDRP/Art/Prefabs/";
    const string Smoke = "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Misc/CFXR Smoke Source 3D.prefab";

    // prefixos dos predios de tijolo (frente = -Z local)
    const string Tower = "SM_BackgroundBuilding_01_LOD1";
    const string Tall = "SM_BackgroundBuilding_02_LOD1";
    const string Shops = "SM_BackgroundBuilding_03_LOD1";
    const string Long = "SM_BackgroundBuilding_04_LOD1";
    const string Block5 = "SM_BackgroundBuilding_05_LOD1";
    const string Hall = "SM_BackgroundBuilding_06_LOD1";

    const float WallH = 9f;

    static Transform root;
    static Scene scene;
    static Material chimneyMat;
    static readonly Dictionary<string, Transform> dressing = new Dictionary<string, Transform>();
    static readonly Dictionary<string, Transform> propDressing = new Dictionary<string, Transform>();
    static readonly List<string> report = new List<string>();

    [MenuItem("Tools/Kirkestrand/Dress Industrial District")]
    public static void Dress()
    {
        scene = EditorSceneManager.GetSceneByPath("Assets/Scenes/Kirkestrand_Industrial.unity");
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError("[Dresser] Abra a cena Kirkestrand_Industrial antes.");
            return;
        }

        root = null;
        foreach (var r in scene.GetRootGameObjects()) if (r.name == "IndustrialDistrict") root = r.transform;
        if (root == null) { Debug.LogError("[Dresser] IndustrialDistrict nao encontrado."); return; }

        report.Clear();
        dressing.Clear();
        chimneyMat = ChimneyMaterial();

        // limpa o que este script (e os testes anteriores de casas) criaram
        foreach (Transform chunk in root)
        {
            var st = chunk.Find("Static");
            if (st == null) continue;
            var toKill = new List<GameObject>();
            foreach (Transform t in st) if (t.name == "Dressing" || t.name.StartsWith("Casa_")) toKill.Add(t.gameObject);
            var pr = chunk.Find("Props");
            if (pr != null) foreach (Transform t in pr) if (t.name == "Dressing") toKill.Add(t.gameObject);
            foreach (var g in toKill) Object.DestroyImmediate(g);
        }
        propDressing.Clear();

        // quarteiroes de cortico (fileira oeste virada para o oeste, leste para o leste)
        Tenements("r0_c0", new[] { Shops, Block5 }, new[] { Long });
        Tenements("r1_c0", new[] { Block5, Tall }, new[] { Tall, Tall, Tall });
        Tenements("r2_c0", new[] { Long }, new[] { Shops, Block5 });
        Tenements("r3_c0", new[] { Tall, Tall, Tall }, new[] { Hall, Tall });
        Tenements("r0_c3", new[] { Hall, Tall }, new[] { Block5, Tall });
        // escritorios e lojas perto da entrada
        Tenements("r0_c1", new[] { Shops, Block5 }, new[] { Hall, Tall });
        Tenements("r0_c2", new[] { Hall, Tall }, new[] { Shops, Block5 });

        FactorySmall("r1_c1");
        FactorySmall("r1_c2");
        FactoryLarge("r2_c1");
        FactoryLarge("r2_c2");
        Depots("r1_c3");
        Depots("r2_c3");
        Foundry();
        WaterTower("r3_c3");
        AgePortCityMaterials();
        Streets();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Dresser] Distrito vestido:\n" + string.Join("\n", report));
    }

    // ---------- helpers ----------

    static Transform Dressing(string chunkId)
    {
        if (dressing.TryGetValue(chunkId, out var t)) return t;
        var st = root.Find("Chunk_" + chunkId + "/Static");
        var d = new GameObject("Dressing").transform;
        d.SetParent(st, false);
        dressing[chunkId] = d;
        return d;
    }

    static void HidePlaceholders(string chunkId, string token)
    {
        var st = root.Find("Chunk_" + chunkId + "/Static");
        foreach (Transform t in st)
        {
            if (t.name.StartsWith("PH_") && t.name.Contains(token) && !t.name.Contains("Fornalha")) t.gameObject.SetActive(false);
        }
    }

    static Vector3 W(float u, float y, float v) { return root.position + new Vector3(u, y, v); }

    static Bounds Measure(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        var b = rs.Length > 0 ? rs[0].bounds : new Bounds(go.transform.position, Vector3.zero);
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    // instancia o prefab, roda, e alinha o centro (u, v) e a base y
    static GameObject Place(string path, Transform parent, float cu, float cv, float baseY, float rotY, float scale = 1f)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (pf == null) { report.Add("FALTA prefab " + path); return null; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, scene);
        go.transform.SetParent(parent, true);
        go.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
        go.transform.localScale = Vector3.one * scale;
        go.transform.position = Vector3.zero;
        var b = Measure(go);
        go.transform.position = W(cu, baseY, cv) - new Vector3(b.center.x, b.min.y, b.center.z);
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.BatchingStatic);
        return go;
    }

    static Vector3 SizeRotated(string path, float rotY)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, scene);
        go.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
        go.transform.position = Vector3.zero;
        var s = Measure(go).size;
        Object.DestroyImmediate(go);
        return s;
    }

    static void ParseChunk(string id, out float bu, out float bv)
    {
        int r = id[1] - '0', c = id[4] - '0';
        bu = c * 48f + 8f;
        bv = r * 48f + 8f;
    }

    // ---------- corticos ----------

    static void Tenements(string id, string[] west, string[] east)
    {
        ParseChunk(id, out float bu, out float bv);
        HidePlaceholders(id, id.Replace("_", ""));
        var d = Dressing(id);
        int n = 0;
        n += Row(d, west, bu, bv, true);
        n += Row(d, east, bu + 40f, bv, false);
        report.Add(id + ": " + n + " predios de tijolo");
    }

    static int Row(Transform d, string[] seq, float edgeU, float bv, bool facesWest)
    {
        float rot = facesWest ? 90f : 270f; // frente (-Z local) para -X ou +X
        var sizes = new List<Vector3>();
        float total = 0f;
        foreach (var s in seq) { var sz = SizeRotated(Police + s + ".prefab", rot); sizes.Add(sz); total += sz.z; }
        float gap = seq.Length > 1 ? Mathf.Clamp((38f - total) / (seq.Length - 1), 0f, 2f) : 0f;
        float v = bv + 1f + (38f - (total + gap * (seq.Length - 1))) * 0.5f;
        for (int i = 0; i < seq.Length; i++)
        {
            var sz = sizes[i];
            float cu = facesWest ? edgeU + 0.5f + sz.x * 0.5f : edgeU - 0.5f - sz.x * 0.5f;
            var go = Place(Police + seq[i] + ".prefab", d, cu, v + sz.z * 0.5f, 0f, rot);
            if (go != null && seq[i] == Tall && i == seq.Length / 2)
            {
                var b = Measure(go);
                Place(Police + Tower + ".prefab", d, cu, v + sz.z * 0.5f, b.max.y - root.position.y, 0f);
            }
            v += sz.z + gap;
        }
        if (total > 38.5f) report.Add("  aviso: fileira com " + total.ToString("F1") + " m");
        return seq.Length;
    }

    // ---------- galpoes (kit Port City) ----------

    // galpao W x D (W multiplo de 12, D multiplo de 9) com portao de 9 m no lado sul, painel k
    static void Shed(Transform d, float u0, float v0, float w, float dep, int gatePanel)
    {
        int nu = Mathf.RoundToInt(w / 3f), nv = Mathf.RoundToInt(dep / 3f);
        for (int i = 0; i < nu; i++)
        {
            if (i < gatePanel || i >= gatePanel + 3)
                Place(Port + "SM_Wall_Basic.prefab", d, u0 + 1.5f + 3f * i, v0, 0f, 90f);
            Place(Port + "SM_Wall_Basic.prefab", d, u0 + 1.5f + 3f * i, v0 + dep, 0f, 270f);
        }
        Place(Port + "SM_Wall_Gate.prefab", d, u0 + 3f * gatePanel + 4.5f, v0, 0f, 90f);
        for (int j = 0; j < nv; j++)
        {
            Place(Port + "SM_Wall_Basic.prefab", d, u0, v0 + 1.5f + 3f * j, 0f, 180f);
            Place(Port + "SM_Wall_Basic.prefab", d, u0 + w, v0 + 1.5f + 3f * j, 0f, 0f);
        }
        for (int i = 0; i < Mathf.RoundToInt(w / 12f); i++)
            for (int j = 0; j < Mathf.RoundToInt(dep / 9f); j++)
                Place(Port + "SM_Roof_Large_01.prefab", d, u0 + 6f + 12f * i, v0 + 4.5f + 9f * j, WallH, 0f);
    }

    static void Chimney(Transform d, float u, float v, float baseY, float top, float radius)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = "Chamine";
        go.transform.SetParent(d, true);
        go.transform.position = W(u, (baseY + top) * 0.5f, v);
        go.transform.localScale = new Vector3(radius * 2f, (top - baseY) * 0.5f, radius * 2f);
        go.GetComponent<MeshRenderer>().sharedMaterial = chimneyMat;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.BatchingStatic);

        var smoke = AssetDatabase.LoadAssetAtPath<GameObject>(Smoke);
        if (smoke != null)
        {
            var s = (GameObject)PrefabUtility.InstantiatePrefab(smoke, scene);
            s.transform.SetParent(d, true);
            s.transform.position = W(u, top + 0.5f, v);
        }
    }

    static void FactorySmall(string id)
    {
        ParseChunk(id, out float bu, out float bv);
        HidePlaceholders(id, id.Replace("_", ""));
        var d = Dressing(id);
        Shed(d, bu + 1f, bv + 2f, 24f, 36f, 4);
        // escritorio de tijolo virado para a rua leste
        var sz = SizeRotated(Police + Shops + ".prefab", 270f);
        Place(Police + Shops + ".prefab", d, bu + 40f - 0.5f - sz.x * 0.5f, bv + 20f, 0f, 270f);
        Place(Port + "SM_Pipes_XLarge_Basic.prefab", d, bu + 26.6f, bv + 10f, 2f, 0f);
        Place(Port + "SM_Pipes_XLarge_Basic.prefab", d, bu + 26.6f, bv + 18.5f, 2f, 0f);
        Chimney(d, bu + 13f, bv + 30f, WallH, 38f, 1.6f);
        report.Add(id + ": fabrica pequena (galpao 24x36 + escritorio + chamine)");
    }

    static void FactoryLarge(string id)
    {
        ParseChunk(id, out float bu, out float bv);
        HidePlaceholders(id, id.Replace("_", ""));
        var d = Dressing(id);
        Shed(d, bu + 2f, bv + 2f, 36f, 36f, 4);
        Chimney(d, bu + 11f, bv + 29f, WallH, 42f, 1.8f);
        Chimney(d, bu + 29f, bv + 29f, WallH, 42f, 1.8f);
        Place(Port + "SM_AirConditionner_Roof.prefab", d, bu + 14f, bv + 12f, WallH + 0.8f, 0f);
        Place(Port + "SM_Roof_Box.prefab", d, bu + 26f, bv + 12f, WallH + 0.8f, 0f);
        Place(Port + "SM_Vent_Basic.prefab", d, bu + 20f, bv + 6f, WallH + 0.8f, 0f);
        Place(Port + "SM_Pipes_XLarge_Basic.prefab", d, bu + 20f, bv + 20f, WallH + 0.8f, 0f);
        report.Add(id + ": fabrica grande (galpao 36x36, 2 chamines, tanques e canos no telhado)");
    }

    static void Depots(string id)
    {
        ParseChunk(id, out float bu, out float bv);
        HidePlaceholders(id, id.Replace("_", ""));
        var d = Dressing(id);
        for (int i = 0; i < 3; i++) Shed(d, bu + 0.5f + 13.5f * i, bv + 2f, 12f, 36f, 0);
        report.Add(id + ": 3 depositos 12x36");
    }

    static void Foundry()
    {
        string id = "r3_c1";
        var d = Dressing(id);
        HidePlaceholders("r3_c1", "Fundicao_Chamine");
        var st = root.Find("Chunk_r3_c1/Static");
        var body = st.Find("PH_Fundicao");
        if (body != null) body.gameObject.SetActive(false);
        Shed(d, 56f, 154f, 84f, 36f, 13);
        for (int i = 0; i < 3; i++) Chimney(d, 74f + i * 24f, 178f, WallH, 52f, 2.4f);

        // fornalha e luz dentro do portao, visiveis da avenida
        var fire = st.Find("PH_Fundicao_Fornalha");
        if (fire != null)
        {
            fire.position = W(99.5f, 4.5f, 158f);
            fire.localScale = new Vector3(8f, 9f, 1f);
        }
        var lightT = root.Find("Chunk_r3_c2/Props/PH_Fundicao_Luz");
        if (lightT == null) lightT = root.Find("Chunk_r3_c1/Props/PH_Fundicao_Luz");
        if (lightT != null) lightT.position = W(99.5f, 5f, 155.5f);
        report.Add("r3_c1/c2: fundicao (galpao 84x36, 3 chamines); fornalha e luz mantidas");
    }

    static void WaterTower(string id)
    {
        ParseChunk(id, out float bu, out float bv);
        HidePlaceholders(id, id.Replace("_", ""));
        var d = Dressing(id);
        Place(Police + Tower + ".prefab", d, bu + 20f, bv + 20f, 0f, 0f, 2.6f);
        Place("Assets/LeartesStudios/Art/Prefabs/SM_Machinery_01.prefab", d, bu + 8f, bv + 8f, 0f, 0f);
        Place("Assets/LeartesStudios/Art/Prefabs/SM_Machinery_04.prefab", d, bu + 30f, bv + 6f, 0f, 0f);
        report.Add(id + ": caixa d'agua grande + tanques");
    }

    // ---------- ruas: chao, lampioes e lixo ----------

    const string Lamp = "Assets/LeartesStudios/MedievalLakesideTown/HDRP/Art/Prefabs/SM_DM_StreetLamp_01.prefab";
    static readonly string[] Trash =
    {
        Police + "SM_TrashBin01_LOD1.prefab", Police + "SM_TrashBin02_LOD1.prefab",
        Police + "SM_TrashBinBag01_LOD1.prefab", "Assets/LeartesStudios/MiamiViceCity/Art/Prefabs/SM_GarbageBag.prefab", Police + "SM_Dustbin_LOD1.prefab"
    };

    static Transform PropsAt(float u, float v)
    {
        int c = Mathf.Clamp(Mathf.FloorToInt(u / 48f), 0, 3), r = Mathf.Clamp(Mathf.FloorToInt(v / 48f), 0, 3);
        string id = "r" + r + "_c" + c;
        if (propDressing.TryGetValue(id, out var t)) return t;
        var pr = root.Find("Chunk_" + id + "/Props");
        var d = new GameObject("Dressing").transform;
        d.SetParent(pr, false);
        propDressing[id] = d;
        return d;
    }

    static bool InStreetBand(float x)
    {
        for (int k = 0; k <= 4; k++) if (x >= 48f * k - 0.5f && x <= 48f * k + 8.5f) return true;
        return false;
    }

    static void LampAt(float u, float v)
    {
        var p = PropsAt(u, v);
        var go = Place(Lamp, p, u, v, 0.03f, 0f);
        if (go == null) return;
        var top = Measure(go).max.y;
        var l = new GameObject("Luz_Lampiao").AddComponent<Light>();
        l.transform.SetParent(p, true);
        l.transform.position = new Vector3(go.transform.position.x, top - 0.6f, go.transform.position.z);
        l.type = LightType.Point;
        l.color = new Color(1f, 0.72f, 0.42f);
        l.intensity = 1.6f;
        l.range = 9f;
        l.shadows = LightShadows.None;
    }

    static void Streets()
    {
        var asphalt = TexturedMaterial("BO_StreetAsphalt", "Assets/LeartesStudios/RetroPoliceStation/Art/Textures/Props/T_Asphalt01", new Vector2(10f, 10f));
        var concrete = TexturedMaterial("BO_BlockConcrete", "Assets/LeartesStudios/Cyberpunk Port City/HDRP/Art/Textures/T_Concrete", new Vector2(8f, 8f));
        int ground = 0;
        foreach (Transform chunk in root)
        {
            var st = chunk.Find("Static");
            if (st == null) continue;
            foreach (Transform t in st)
            {
                var mr = t.GetComponent<MeshRenderer>();
                if (mr == null) continue;
                if (t.name == "Ground_Street" && asphalt != null) { mr.sharedMaterial = asphalt; ground++; }
                if (t.name == "Ground_Block" && concrete != null) { mr.sharedMaterial = concrete; ground++; }
            }
        }

        int lamps = 0;
        // ruas leste-oeste (v fixo) e norte-sul (u fixo), lampiao a cada 24 m, alternando os lados
        for (int k = 0; k <= 4; k++)
        {
            int i = 0;
            for (float u = 12f; u < 196f; u += 24f, i++)
            {
                if (InStreetBand(u)) continue;
                LampAt(u, 48f * k + (i % 2 == 0 ? 0.8f : 7.2f)); lamps++;
            }
            i = 0;
            for (float v = 12f; v < 196f; v += 24f, i++)
            {
                if (InStreetBand(v)) continue;
                LampAt(48f * k + (i % 2 == 0 ? 0.8f : 7.2f), v); lamps++;
            }
        }

        // lixo nas calcadas, deterministico
        var rng = new System.Random(1234);
        int trash = 0;
        for (int r = 0; r < 4; r++)
        {
            for (int c = 0; c < 4; c++)
            {
                float bu = c * 48f + 8f, bv = r * 48f + 8f;
                for (int n = 0; n < 3; n++)
                {
                    bool alongU = rng.NextDouble() < 0.5;
                    float u = alongU ? bu + 3f + (float)rng.NextDouble() * 34f : (rng.NextDouble() < 0.5 ? bu - 1.2f : bu + 41.2f);
                    float v = alongU ? (rng.NextDouble() < 0.5 ? bv - 1.2f : bv + 41.2f) : bv + 3f + (float)rng.NextDouble() * 34f;
                    if (u < 1f || u > 199f || v < 1f || v > 199f) continue;
                    if (v > 143f && v < 153f) continue; // canal
                    if (u > 143f && u < 153f && v < 153f) continue;
                    Place(Trash[rng.Next(Trash.Length)], PropsAt(u, v), u, v, 0.03f, (float)rng.Next(0, 360));
                    trash++;
                }
            }
        }
        report.Add("ruas: " + ground + " pisos texturizados, " + lamps + " lampioes com luz, " + trash + " lixeiras/sacos");
    }

    static Material TexturedMaterial(string name, string texBase, Vector2 tiling)
    {
        string path = "Assets/Blockout/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        Texture2D baseTex = null, nrm = null;
        foreach (var ext in new[] { ".png", ".PNG", ".tga" })
        {
            if (baseTex == null) baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texBase + "_B" + ext);
            if (nrm == null) nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(texBase + "_N" + ext);
        }
        if (baseTex == null) { report.Add("textura nao encontrada: " + texBase); return null; }
        m.SetTexture("_BaseMap", baseTex);
        m.SetTextureScale("_BaseMap", tiling);
        m.SetColor("_BaseColor", new Color(0.85f, 0.85f, 0.85f));
        if (nrm != null)
        {
            m.SetTexture("_BumpMap", nrm);
            m.EnableKeyword("_NORMALMAP");
        }
        m.SetFloat("_Smoothness", 0.15f);
        EditorUtility.SetDirty(m);
        return m;
    }

    // copias envelhecidas (escuras, enferrujadas) dos materiais do Port City, usadas so no distrito;
    // os originais continuam intactos (o beco da intro usa o kit)
    static void AgePortCityMaterials()
    {
        const string src = "Assets/LeartesStudios/Cyberpunk Port City/HDRP/Art/Materials/";
        const string dst = "Assets/Blockout/PortCityAged/";
        if (!AssetDatabase.IsValidFolder("Assets/Blockout/PortCityAged")) AssetDatabase.CreateFolder("Assets/Blockout", "PortCityAged");

        var swap = new Dictionary<Material, Material>();
        Material Copy(string name)
        {
            string srcPath = src + name + ".mat";
            var original = AssetDatabase.LoadAssetAtPath<Material>(srcPath);
            if (original == null)
            {
                foreach (var g in AssetDatabase.FindAssets(name + " t:Material", new[] { "Assets/LeartesStudios/Cyberpunk Port City" }))
                {
                    var p = AssetDatabase.GUIDToAssetPath(g);
                    if (System.IO.Path.GetFileNameWithoutExtension(p) == name) { srcPath = p; original = AssetDatabase.LoadAssetAtPath<Material>(p); break; }
                }
            }
            if (original == null) { report.Add("material nao encontrado: " + name); return null; }
            string path = dst + name + "_Aged.mat";
            var aged = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (aged == null)
            {
                AssetDatabase.CopyAsset(srcPath, path);
                aged = AssetDatabase.LoadAssetAtPath<Material>(path);
            }
            swap[original] = aged;
            return aged;
        }

        var wall = Copy("M_Wall");
        if (wall != null)
        {
            wall.SetColor("_BC_Overlay", new Color(0.30f, 0.15f, 0.09f));
            wall.SetColor("_colorWhite", new Color(0.30f, 0.15f, 0.09f));
            wall.SetFloat("_Luminosity", 1.1f);
            wall.SetFloat("_Rust_Strength", 3.5f);
            EditorUtility.SetDirty(wall);
        }
        var steel = Copy("M_Metal_Structure");
        if (steel != null)
        {
            steel.SetFloat("_Brightness", 0.9f);
            steel.SetFloat("_Enable_Rust_FX", 1f);
            EditorUtility.SetDirty(steel);
        }
        var plate = Copy("M_ExteriorPlate_");
        if (plate != null)
        {
            plate.SetColor("_Color", new Color(0.22f, 0.21f, 0.20f));
            plate.SetFloat("_Rust_Strength", 0.6f);
            EditorUtility.SetDirty(plate);
        }
        // telhados: estrutura azulada e chapa clara demais
        var roofFrame = Copy("M_Slums_Wall_MetalStructure");
        if (roofFrame != null)
        {
            roofFrame.SetFloat("_Brightness", 1.1f);
            roofFrame.SetColor("_BC_Overlay", new Color(0.24f, 0.21f, 0.19f));
            EditorUtility.SetDirty(roofFrame);
        }
        var roofPlate = Copy("M_Slums_Wall_MetalPlate_01");
        if (roofPlate != null)
        {
            roofPlate.SetFloat("_Brightness", 0.9f);
            roofPlate.SetFloat("_Rust_Strength", 2.6f);
            EditorUtility.SetDirty(roofPlate);
        }
        AssetDatabase.SaveAssets();

        int swapped = 0;
        foreach (var d in dressing.Values)
        {
            foreach (var r in d.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] != null && swap.TryGetValue(mats[i], out var aged)) { mats[i] = aged; changed = true; }
                }
                if (changed) { r.sharedMaterials = mats; swapped++; }
            }
        }
        report.Add("materiais envelhecidos aplicados em " + swapped + " pecas");
    }

    static Material ChimneyMaterial()
    {
        // tijolo da Police Station; tile alto para o cilindro da chamine
        var m = TexturedMaterial("BO_ChimneyBrick", "Assets/LeartesStudios/RetroPoliceStation/Art/Textures/Building/T_BrickWall01a", new Vector2(3f, 12f));
        if (m != null) m.SetColor("_BaseColor", new Color(0.7f, 0.62f, 0.58f));
        return m;
    }
}
