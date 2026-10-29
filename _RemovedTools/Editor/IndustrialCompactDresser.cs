using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Veste o distrito compacto (IndustrialCompact) com assets reais, respeitando as alturas maximas que a camera
// lateral de cada rua permite (ver IndustrialDistrictCompact). Tudo fica em "IndustrialCompact/Dressing";
// rodar de novo refaz so essa pasta. Os placeholders PH_* sao desativados (a fornalha e a luz ficam).
public static class IndustrialCompactDresser
{
    const string Police = "Assets/LeartesStudios/RetroPoliceStation/Art/Prefabs/SM_BackgroundBuilding_0{0}_LOD1.prefab";
    const string Port = "Assets/LeartesStudios/Cyberpunk Port City/HDRP/Art/Prefabs/";
    const string Smoke = "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Misc/CFXR Smoke Source 3D.prefab";
    const string Lamp = "Assets/LeartesStudios/MedievalLakesideTown/HDRP/Art/Prefabs/SM_DM_StreetLamp_01.prefab";
    const string PoliceProps = "Assets/LeartesStudios/RetroPoliceStation/Art/Prefabs/";

    const float Low = IndustrialDistrictCompact.Low, Mid = IndustrialDistrictCompact.Mid;
    const float X0 = IndustrialDistrictCompact.X0, X1 = IndustrialDistrictCompact.X1;

    static Scene scene;
    static Transform dress;
    static readonly List<string> report = new List<string>();
    static readonly Dictionary<string, Material> aged = new Dictionary<string, Material>();

    [MenuItem("Tools/Kirkestrand/Dress Compact Industrial District")]
    public static void Dress()
    {
        report.Clear();
        scene = SceneManager.GetSceneByName("Kirkestrand_Industrial");
        Transform root = null;
        foreach (var r in scene.GetRootGameObjects()) if (r.name == "IndustrialCompact") root = r.transform;
        if (root == null) { Debug.LogError("[CompactDress] Gere o distrito compacto primeiro."); return; }

        var old = root.Find("Dressing");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        dress = new GameObject("Dressing").transform;
        dress.SetParent(root, false);

        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith("PH_") && !t.name.Contains("Fornalha")) t.gameObject.SetActive(false);

        LoadAged();

        R1Facades();
        R1Workshops();
        R2Factories();
        R2Sheds();
        R3Foundry();
        Overheads();
        StreetProps();
        ApplyAged();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[CompactDress]\n" + string.Join("\n", report));
    }

    // ---------- util ----------

    static Transform Group(string n) { var t = new GameObject(n).transform; t.SetParent(dress, false); return t; }

    static Bounds Measure(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        var b = rs.Length > 0 ? rs[0].bounds : new Bounds(go.transform.position, Vector3.zero);
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static GameObject Spawn(string path, Transform parent)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (pf == null) { report.Add("FALTA " + path); return null; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, scene);
        go.transform.SetParent(parent, true);
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.BatchingStatic);
        return go;
    }

    // coloca com a frente (-Z local) para a camera, centro em x, face da frente em zFront, base em y
    static GameObject Facade(string path, Transform parent, float cx, float zFront, float y, float scale, float maxDepth, float yaw = 0f)
    {
        var go = Spawn(path, parent);
        if (go == null) return null;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = Vector3.one * scale;
        go.transform.position = Vector3.zero;
        var b = Measure(go);
        if (b.size.z > maxDepth)
        {
            var s = go.transform.localScale;
            go.transform.localScale = new Vector3(s.x, s.y, s.z * maxDepth / b.size.z);
            b = Measure(go);
        }
        go.transform.position += new Vector3(cx - b.center.x, y - b.min.y, zFront - b.min.z);
        return go;
    }

    // peca alinhada pelo centro do bounds
    static GameObject Piece(string path, Transform parent, Vector3 center, float baseY, float yaw, Vector3 scale)
    {
        var go = Spawn(path, parent);
        if (go == null) return null;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = scale;
        go.transform.position = Vector3.zero;
        var b = Measure(go);
        go.transform.position += new Vector3(center.x - b.center.x, baseY - b.min.y, center.z - b.center.z);
        return go;
    }

    static string P(int n) { return string.Format(Police, n); }

    // ---------- R1: fachadas de tijolo na margem do canal (altura max ~8,5 m) ----------

    static void R1Facades()
    {
        var g = Group("R1_Fachadas");
        // lotes: (-262,-246) (-243,-226) (-223,-205) (-202,-182); frente em z -313,2 (beira do canal)
        float z = IndustrialDistrictCompact.R1z0 + 0.6f, depth = IndustrialDistrictCompact.R1Split - z;
        Facade(P(3), g, -254f, z, Low, 0.79f, depth);
        Facade(P(6), g, -234.5f, z, Low, 0.64f, depth);
        Facade(P(4), g, -214f, z, Low, 0.52f, depth);
        Facade(P(3), g, -192f, z, Low, 0.79f, depth);
        report.Add("R1: 4 fachadas de tijolo (Police) na beira do canal, 8,5 m, 4 m de fundo");
    }

    // ---------- R1 norte: oficinas de 3 m viradas para a Rua das Fabricas ----------

    static void Shed(Transform g, float x0, float x1, float zBack, float zFront, float h, bool facesNorth)
    {
        string wall = h <= 3.1f ? "SM_Wall_Basic_Small" : "SM_Wall_Basic_Medium";
        float sy = h <= 3.1f ? h / 3f : h / 6f;
        int n = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / 3f));
        float step = (x1 - x0) / n;
        float zf = facesNorth ? zFront : zBack;
        for (int i = 0; i < n; i++)
        {
            float cx = x0 + step * (i + 0.5f);
            string front = wall;
            if (h <= 3.1f) front = (i % 3 == 1) ? "SM_Wall_Door_Small" : (i % 3 == 2 ? "SM_Wall_Window_01_Small" : wall);
            Piece(Port + front + ".prefab", g, new Vector3(cx, 0f, zf), Low, 90f, new Vector3(1f, sy, step / 3f));
        }
        float d = Mathf.Abs(zFront - zBack);
        int nz = Mathf.Max(1, Mathf.RoundToInt(d / 3f));
        float sz = d / nz;
        for (int j = 0; j < nz; j++)
        {
            float cz = Mathf.Min(zBack, zFront) + sz * (j + 0.5f);
            Piece(Port + wall + ".prefab", g, new Vector3(x0, 0f, cz), Low, 0f, new Vector3(1f, sy, sz / 3f));
            Piece(Port + wall + ".prefab", g, new Vector3(x1, 0f, cz), Low, 0f, new Vector3(1f, sy, sz / 3f));
            for (int i = 0; i < n; i++)
                Piece(Port + "SM_Floor_Ceiling_Large.prefab", g, new Vector3(x0 + step * (i + 0.5f), 0f, cz), Low + h, 0f, new Vector3(step / 3f, 1f, sz / 3f));
        }
    }

    static void R1Workshops()
    {
        var g = Group("R1_Oficinas");
        float zb = IndustrialDistrictCompact.R1Split, zf = IndustrialDistrictCompact.R1LowEnd;
        Shed(g, -262f, -246f, zb, zf, 3f, true);
        Shed(g, -243f, -226f, zb, zf, 3f, true);
        Shed(g, -223f, -205f, zb, zf, 3f, true);
        Shed(g, -202f, -182f, zb, zf, 3f, true);
        report.Add("R1 norte: 4 oficinas baixas (3 m) de chapa, com portas e janelas para a Rua das Fabricas");
    }

    // ---------- R2: fabricas de tijolo (fundo da Rua das Fabricas, max ~12 m) ----------

    static void R2Factories()
    {
        var g = Group("R2_Fabricas");
        float z = IndustrialDistrictCompact.R2z0, depth = IndustrialDistrictCompact.R2Split - z;
        Facade(P(4), g, -250f, z, Low, 0.72f, depth);
        var mid = Facade(P(3), g, -222.5f, z, Low, 1.0f, depth);
        if (mid != null) { var b = Measure(mid); Facade(P(1), g, -226f, b.min.z + 1f, b.max.y, 1f, 6f); }
        Facade(P(5), g, -199f, z, Low, 0.6f, depth);
        Facade(P(2), g, -187f, z, Low, 0.6f, depth);
        report.Add("R2: fabricas de tijolo (Police) de 10-12 m, caixa d'agua no telhado");
    }

    static void R2Sheds()
    {
        var g = Group("R2_Galpoes");
        float zb = IndustrialDistrictCompact.R2LowStart, zf = IndustrialDistrictCompact.R2LowEnd;
        Shed(g, -262f, -238f, zb, zf, 6f, true);
        Shed(g, -235f, -210f, zb, zf, 6f, true);
        Shed(g, -207f, -182f, zb, zf, 6f, true);
        report.Add("R2 norte: 3 galpoes de 6 m (chapa enferrujada) virados para o terraco");
    }

    // ---------- R3: fundicao e fabrica grande no terraco ----------

    static void Chimney(Transform g, float x, float z, float baseY, float top, float r)
    {
        var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        c.name = "Chamine";
        Object.DestroyImmediate(c.GetComponent<CapsuleCollider>());
        c.transform.SetParent(g, false);
        c.transform.position = new Vector3(x, (baseY + top) * 0.5f, z);
        c.transform.localScale = new Vector3(r * 2f, (top - baseY) * 0.5f, r * 2f);
        var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Blockout/BO_ChimneyBrick.mat");
        if (m != null) c.GetComponent<MeshRenderer>().sharedMaterial = m;
        var sp = AssetDatabase.LoadAssetAtPath<GameObject>(Smoke);
        if (sp != null)
        {
            var s = (GameObject)PrefabUtility.InstantiatePrefab(sp, scene);
            s.transform.SetParent(g, true);
            s.transform.position = new Vector3(x, top + 0.5f, z);
        }
    }

    static void R3Foundry()
    {
        var g = Group("R3_Fundicao");
        float zf = IndustrialDistrictCompact.R3z0, zb = IndustrialDistrictCompact.R3z1;
        // fachada sul de chapa (9 m) com portao na frente da fornalha (x -238)
        for (float x = X0 + 1.5f; x < -215f; x += 3f)
        {
            if (x > -243f && x < -233f) continue;
            Piece(Port + "SM_Wall_Basic.prefab", g, new Vector3(x, 0f, zf), Mid, 90f, Vector3.one);
            Piece(Port + "SM_Wall_Basic.prefab", g, new Vector3(x, 0f, zb), Mid, 90f, Vector3.one);
        }
        Piece(Port + "SM_Wall_Gate.prefab", g, new Vector3(-238f, 0f, zf), Mid, 90f, Vector3.one);
        for (float z = zf + 1.5f; z < zb; z += 3f)
        {
            Piece(Port + "SM_Wall_Basic.prefab", g, new Vector3(X0, 0f, z), Mid, 0f, Vector3.one);
            Piece(Port + "SM_Wall_Basic.prefab", g, new Vector3(-215f, 0f, z), Mid, 0f, Vector3.one);
        }
        for (float x = X0 + 6f; x < -215f; x += 12f)
            for (float z = zf + 4.5f; z < zb; z += 9f)
                Piece(Port + "SM_Roof_Large_01.prefab", g, new Vector3(x, 0f, z), Mid + 9f, 0f, Vector3.one);
        Chimney(g, -253f, -250f, Mid + 9f, Mid + 40f, 2.2f);
        Chimney(g, -238f, -246f, Mid + 9f, Mid + 46f, 2.4f);
        Chimney(g, -223f, -250f, Mid + 9f, Mid + 38f, 2.0f);

        // fabrica grande de tijolo a leste
        Facade(P(6), g, -197f, zf, Mid, 0.95f, zb - zf);
        Chimney(g, -190f, -244f, Mid + 13f, Mid + 36f, 1.6f);
        report.Add("R3: fundicao de chapa 47x26 (9 m) com portao na fornalha, 3 chamines com fumaca; fabrica de tijolo a leste");
    }

    // ---------- passarelas e canos sobre as ruas ----------

    static void Walkway(Transform g, float x, float z0, float z1, float y)
    {
        for (float z = z0 + 1.5f; z < z1; z += 3f)
        {
            Piece(Port + "SM_Floor_Ceiling_Large.prefab", g, new Vector3(x, 0f, z), y, 0f, Vector3.one);
            Piece(Port + "SM_Barrier_Balcony.prefab", g, new Vector3(x - 1.45f, 0f, z), y + 0.1f, 90f, new Vector3(2f, 1f, 1f));
            Piece(Port + "SM_Barrier_Balcony.prefab", g, new Vector3(x + 1.45f, 0f, z), y + 0.1f, 90f, new Vector3(2f, 1f, 1f));
        }
        Piece(Port + "SM_Beam_Large_01.prefab", g, new Vector3(x - 1.4f, 0f, (z0 + z1) * 0.5f), y - 3f, 0f, Vector3.one);
        Piece(Port + "SM_Beam_Large_01.prefab", g, new Vector3(x + 1.4f, 0f, (z0 + z1) * 0.5f), y - 3f, 0f, Vector3.one);
    }

    static void PipeRun(Transform g, float x, float z0, float z1, float y)
    {
        for (float z = z0 + 2f; z < z1; z += 4f)
            Piece(Port + "SM_Pipes_Large_Basic.prefab", g, new Vector3(x, 0f, z), y, 0f, Vector3.one);
    }

    static void Overheads()
    {
        var g = Group("Passarelas");
        // sobre a Rua das Fabricas, do telhado das oficinas ao segundo andar das fabricas
        Walkway(g, -253.5f, IndustrialDistrictCompact.R1LowEnd - 1f, IndustrialDistrictCompact.R2z0 + 1f, Low + 7.5f);
        Walkway(g, -217.5f, IndustrialDistrictCompact.R1LowEnd - 1f, IndustrialDistrictCompact.R2z0 + 1f, Low + 9f);
        // sobre o terraco, dos galpoes para a fundicao
        Walkway(g, -194.5f, IndustrialDistrictCompact.R2LowEnd - 1f, IndustrialDistrictCompact.R3z0 + 1f, Mid + 5.5f);
        // canos atravessando as ruas
        PipeRun(g, -231f, IndustrialDistrictCompact.R1LowEnd - 1f, IndustrialDistrictCompact.R2z0 + 1f, Low + 6.5f);
        PipeRun(g, -230f, IndustrialDistrictCompact.R1LowEnd - 1f, IndustrialDistrictCompact.R2z0 + 1f, Low + 7.6f);
        PipeRun(g, -205f, IndustrialDistrictCompact.R2LowEnd - 1f, IndustrialDistrictCompact.R3z0 + 1f, Mid + 4.5f);
        report.Add("passarelas: 3 de chapa com guarda-corpo + 3 linhas de cano grosso cruzando as ruas");
    }

    // ---------- lampioes e lixo ----------

    static void StreetProps()
    {
        var g = Group("Rua_Props");
        int lamps = 0;
        foreach (var row in new[] { (z: IndustrialDistrictCompact.S1z1 - 0.6f, y: Low), (z: IndustrialDistrictCompact.S2z0 + 0.6f, y: Low), (z: IndustrialDistrictCompact.S3z0 + 0.6f, y: Mid) })
        {
            for (float x = X0 + 8f; x < X1; x += 16f)
            {
                var go = Piece(Lamp, g, new Vector3(x, 0f, row.z), row.y + 0.03f, 0f, Vector3.one);
                if (go == null) continue;
                var l = new GameObject("Luz_Lampiao").AddComponent<Light>();
                l.transform.SetParent(g, true);
                l.transform.position = new Vector3(x, Measure(go).max.y - 0.6f, row.z);
                l.type = LightType.Point; l.color = new Color(1f, 0.72f, 0.42f); l.intensity = 1.6f; l.range = 9f; l.shadows = LightShadows.None;
                lamps++;
            }
        }
        var trash = new[] { PoliceProps + "SM_TrashBin01_LOD1.prefab", PoliceProps + "SM_TrashBin02_LOD1.prefab", PoliceProps + "SM_TrashBinBag01_LOD1.prefab", "Assets/LeartesStudios/MiamiViceCity/Art/Prefabs/SM_GarbageBag.prefab" };
        var rng = new System.Random(11);
        int n = 0;
        foreach (var row in new[] { (z: IndustrialDistrictCompact.S2z1 - 0.8f, y: Low), (z: IndustrialDistrictCompact.S3z1 - 0.8f, y: Mid), (z: IndustrialDistrictCompact.S1z1 - 1.5f, y: Low) })
        {
            for (int i = 0; i < 5; i++)
            {
                float x = X0 + 4f + (float)rng.NextDouble() * (X1 - X0 - 8f);
                Piece(trash[rng.Next(trash.Length)], g, new Vector3(x, 0f, row.z), row.y + 0.03f, rng.Next(0, 360), Vector3.one);
                n++;
            }
        }
        report.Add("ruas: " + lamps + " lampioes com luz, " + n + " lixeiras/sacos");
    }

    // ---------- materiais envelhecidos do Port City (copias ja criadas pelo outro script) ----------

    static void LoadAged()
    {
        aged.Clear();
        foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { "Assets/Blockout/PortCityAged" }))
        {
            var p = AssetDatabase.GUIDToAssetPath(g);
            var name = System.IO.Path.GetFileNameWithoutExtension(p);
            if (name.EndsWith("_Aged")) aged[name.Substring(0, name.Length - 5)] = AssetDatabase.LoadAssetAtPath<Material>(p);
        }
    }

    static void ApplyAged()
    {
        int n = 0;
        foreach (var r in dress.GetComponentsInChildren<Renderer>(true))
        {
            var m = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < m.Length; i++)
                if (m[i] != null && aged.TryGetValue(m[i].name, out var a)) { m[i] = a; changed = true; }
            if (changed) { r.sharedMaterials = m; n++; }
        }
        report.Add("materiais envelhecidos em " + n + " pecas");
    }
}
