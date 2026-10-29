using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Sobe o distrito para o nivel da cidade (3,5 m, igual ao bairro do rio) e cava o canal
// no mesmo estilo do rio da Kirkestrand: vala no terreno, muro de pedra rebitada dos dois lados,
// agua com o material do rio e pontes de pedra clonadas da ponte existente.
// Precisa das cenas Kirkestrand e Kirkestrand_Industrial abertas juntas.
public static class IndustrialDistrictCanal
{
    const float Ground = 3.5f;      // nivel das ruas da cidade
    const float Bed = 0.0f;         // fundo da vala
    const float WaterY = 0.95f;     // superficie da agua (rio da cidade ~0,7-1,0)
    const float HalfWater = 3.3f;
    const float CutHalf = 4.8f;     // agua + muro
    const float TerrainHeight = 32f;
    const float Blend = 24f;

    // canal em coordenadas do distrito (u leste, v norte): entra pelo oeste e sai pelo sul
    static readonly Vector2[] Path = { new Vector2(-40f, 148f), new Vector2(148f, 148f), new Vector2(148f, -25f) };

    static Transform root;
    static Scene industrial, kirk;
    static readonly List<string> report = new List<string>();

    [MenuItem("Tools/Kirkestrand/Build Canal And Raise District")]
    public static void Build()
    {
        report.Clear();
        industrial = SceneManager.GetSceneByName("Kirkestrand_Industrial");
        kirk = SceneManager.GetSceneByName("Kirkestrand");
        if (!industrial.isLoaded || !kirk.isLoaded) { Debug.LogError("[Canal] Abra Kirkestrand e Kirkestrand_Industrial juntas."); return; }
        foreach (var r in industrial.GetRootGameObjects()) if (r.name == "IndustrialDistrict") root = r.transform;

        Terrain terrain = null;
        foreach (var r in kirk.GetRootGameObjects()) { var t = r.GetComponentInChildren<Terrain>(); if (t != null) { terrain = t; break; } }

        // 1. sobe o distrito
        var p = root.position;
        if (Mathf.Abs(p.y - Ground) > 0.01f) { root.position = new Vector3(p.x, Ground, p.z); report.Add("distrito subiu para y = " + Ground); }

        // 2. terreno: nivel 3,5 no distrito, vala do canal, borda suave a partir do terreno original
        ShapeTerrain(terrain);

        // 3. piso das ruas recortado onde passa o canal; placeholders antigos do canal desligados
        CutGround();

        // 4. agua, muros, pontes
        var built = Container("Canal_Construido");
        BuildWater(built);
        BuildWalls(built);
        BuildBridges(built);
        HidePropsInCanal();

        EditorSceneManager.MarkSceneDirty(industrial);
        EditorSceneManager.SaveScene(industrial);
        Debug.Log("[Canal]\n" + string.Join("\n", report));
    }

    // ---------- util ----------

    static Vector3 W(float u, float y, float v) { return new Vector3(root.position.x + u, y, root.position.z + v); }

    static float DistToPath(float u, float v)
    {
        float best = float.MaxValue;
        for (int i = 0; i < Path.Length - 1; i++)
        {
            Vector2 a = Path[i], b = Path[i + 1], pt = new Vector2(u, v);
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(pt - a, ab) / ab.sqrMagnitude);
            best = Mathf.Min(best, Vector2.Distance(pt, a + ab * t));
        }
        return best;
    }

    static Transform Container(string name)
    {
        var old = root.Find(name);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var t = new GameObject(name).transform;
        t.SetParent(root, false);
        return t;
    }

    static Bounds Measure(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    // ---------- terreno ----------

    static void ShapeTerrain(Terrain t)
    {
        var td = t.terrainData;
        string path = AssetDatabase.GetAssetPath(td);
        string backup = "Assets/TerrainBackup/" + System.IO.Path.GetFileNameWithoutExtension(path) + "_before_canal.asset";
        if (!System.IO.File.Exists(backup)) AssetDatabase.CopyAsset(path, backup);

        var original = AssetDatabase.LoadAssetAtPath<TerrainData>("Assets/TerrainBackup/" + System.IO.Path.GetFileNameWithoutExtension(path) + "_before_flatten.asset");
        int res = td.heightmapResolution;
        var tp = t.transform.position;
        float x0 = root.position.x, z0 = root.position.z;

        // area afetada: distrito + borda + trecho do canal fora do distrito
        float minU = -60f, maxU = 200f + Blend, minV = -45f, maxV = 200f + Blend;
        int ix0 = Mathf.Clamp(Mathf.FloorToInt((x0 + minU - tp.x) / td.size.x * (res - 1)), 0, res - 1);
        int ix1 = Mathf.Clamp(Mathf.CeilToInt((x0 + maxU - tp.x) / td.size.x * (res - 1)), 0, res - 1);
        int iz0 = Mathf.Clamp(Mathf.FloorToInt((z0 + minV - tp.z) / td.size.z * (res - 1)), 0, res - 1);
        int iz1 = Mathf.Clamp(Mathf.CeilToInt((z0 + maxV - tp.z) / td.size.z * (res - 1)), 0, res - 1);
        int w = ix1 - ix0 + 1, h = iz1 - iz0 + 1;
        var cur = td.GetHeights(ix0, iz0, w, h);
        var src = original != null ? original.GetHeights(ix0, iz0, w, h) : cur;

        float flat = Ground / TerrainHeight, bed = Bed / TerrainHeight;
        for (int j = 0; j < h; j++)
        {
            float wz = tp.z + (iz0 + j) / (float)(res - 1) * td.size.z;
            for (int i = 0; i < w; i++)
            {
                float wx = tp.x + (ix0 + i) / (float)(res - 1) * td.size.x;
                float u = wx - x0, v = wz - z0;
                float dx = Mathf.Max(Mathf.Max(-u, 0f), u - 200f);
                float dz = Mathf.Max(Mathf.Max(-v, 0f), v - 200f);
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                float baseH = d <= 0f ? flat : (d >= Blend ? src[j, i] : Mathf.Lerp(flat, src[j, i], Mathf.SmoothStep(0f, 1f, d / Blend)));
                float dc = DistToPath(u, v);
                if (dc < CutHalf) baseH = bed;
                else if (dc < CutHalf + 1.5f) baseH = Mathf.Lerp(bed, baseH, (dc - CutHalf) / 1.5f);
                cur[j, i] = baseH;
            }
        }
        td.SetHeights(ix0, iz0, cur);
        EditorUtility.SetDirty(td);
        AssetDatabase.SaveAssets();
        t.Flush();
        report.Add("terreno: distrito em " + Ground + " m, vala do canal a " + Bed + " m, borda suave de " + Blend + " m (backup: " + backup + ")");
    }

    // ---------- piso ----------

    static readonly Rect[] CanalRects =
    {
        Rect.MinMaxRect(-6f, 148f - CutHalf, 148f + CutHalf, 148f + CutHalf),
        Rect.MinMaxRect(148f - CutHalf, -6f, 148f + CutHalf, 148f + CutHalf)
    };

    static List<Rect> Subtract(Rect a, Rect cut)
    {
        var res = new List<Rect>();
        if (!a.Overlaps(cut)) { res.Add(a); return res; }
        if (cut.yMin > a.yMin) res.Add(Rect.MinMaxRect(a.xMin, a.yMin, a.xMax, cut.yMin));
        if (cut.yMax < a.yMax) res.Add(Rect.MinMaxRect(a.xMin, cut.yMax, a.xMax, a.yMax));
        float y0 = Mathf.Max(a.yMin, cut.yMin), y1 = Mathf.Min(a.yMax, cut.yMax);
        if (cut.xMin > a.xMin) res.Add(Rect.MinMaxRect(a.xMin, y0, cut.xMin, y1));
        if (cut.xMax < a.xMax) res.Add(Rect.MinMaxRect(cut.xMax, y0, a.xMax, y1));
        return res;
    }

    static void CutGround()
    {
        int cut = 0, made = 0;
        foreach (Transform chunk in root)
        {
            var st = chunk.Find("Static");
            if (st == null) continue;
            var old = new List<Transform>();
            foreach (Transform t in st) if (t.name == "Ground_Street_Cut") old.Add(t);
            foreach (var t in old) Object.DestroyImmediate(t.gameObject);

            foreach (Transform t in st)
            {
                if (t.name.StartsWith("Canal_Trecho") || t.name.StartsWith("PH_Ponte")) { t.gameObject.SetActive(false); continue; }
                if (t.name != "Ground_Street") continue;
                var lp = t.position - root.position;
                var s = t.lossyScale;
                var r = Rect.MinMaxRect(lp.x - s.x * 0.5f, lp.z - s.z * 0.5f, lp.x + s.x * 0.5f, lp.z + s.z * 0.5f);
                var pieces = new List<Rect> { r };
                foreach (var c in CanalRects)
                {
                    var next = new List<Rect>();
                    foreach (var pc in pieces) next.AddRange(Subtract(pc, c));
                    pieces = next;
                }
                if (pieces.Count == 1 && pieces[0] == r) { if (!t.gameObject.activeSelf) t.gameObject.SetActive(true); continue; }
                t.gameObject.SetActive(false);
                cut++;
                var mat = t.GetComponent<MeshRenderer>().sharedMaterial;
                foreach (var pc in pieces)
                {
                    if (pc.width < 0.05f || pc.height < 0.05f) continue;
                    var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    go.name = "Ground_Street_Cut";
                    go.transform.SetParent(st, true);
                    go.transform.position = new Vector3(root.position.x + pc.center.x, t.position.y, root.position.z + pc.center.y);
                    go.transform.localScale = new Vector3(pc.width, s.y, pc.height);
                    go.GetComponent<MeshRenderer>().sharedMaterial = mat;
                    GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.BatchingStatic | StaticEditorFlags.NavigationStatic);
                    made++;
                }
            }
        }
        report.Add("piso: " + cut + " lajes de rua recortadas em " + made + " pedacos em volta do canal");
    }

    // ---------- agua ----------

    static void BuildWater(Transform parent)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/LeartesStudios/SpanishCottage/HDRP/Art/Materials/M_NormalWater.mat");
        for (int i = 0; i < Path.Length - 1; i++)
        {
            Vector2 a = Path[i], b = Path[i + 1];
            float u0 = Mathf.Min(a.x, b.x) - HalfWater, u1 = Mathf.Max(a.x, b.x) + HalfWater;
            float v0 = Mathf.Min(a.y, b.y) - HalfWater, v1 = Mathf.Max(a.y, b.y) + HalfWater;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Canal_Agua_" + i;
            Object.DestroyImmediate(go.GetComponent<BoxCollider>());
            go.transform.SetParent(parent, true);
            go.transform.position = W((u0 + u1) * 0.5f, WaterY - 0.05f, (v0 + v1) * 0.5f);
            go.transform.localScale = new Vector3(u1 - u0, 0.1f, v1 - v0);
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }
        report.Add("agua: 2 trechos com o material do rio (M_NormalWater), superficie a " + WaterY + " m");
    }

    // ---------- muros (mesma pedra rebitada do rio) ----------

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

    static void BuildWalls(Transform parent)
    {
        var src = FindKirk("WallAroundRiver", "Meshy_AI_Riveted_Stone_Wall");
        if (src == null) { report.Add("FALTA muro de referencia (WallAroundRiver)"); return; }

        // mede a peca em pe, alinhada ao eixo X
        var probe = Object.Instantiate(src);
        SceneManager.MoveGameObjectToScene(probe, industrial);
        var e = src.transform.eulerAngles;
        probe.transform.rotation = Quaternion.Euler(e.x, 0f, e.z);
        float k = (Ground - Bed) / Measure(probe).size.y; // escala para cobrir do fundo ate a rua
        probe.transform.localScale = src.transform.localScale * k;
        var size = Measure(probe).size;
        Object.DestroyImmediate(probe);
        bool longX = size.x >= size.z;
        float len = longX ? size.x : size.z;
        float thick = longX ? size.z : size.x;
        float step = len * 0.95f;
        float off = HalfWater + thick * 0.5f;

        int n = 0;
        // trecho oeste-leste: margens norte e sul
        n += WallRun(parent, src, e, k, longX, true, 148f + off, -40f, 148f + off + thick * 0.5f, step, 180f);
        n += WallRun(parent, src, e, k, longX, true, 148f - off, -40f, 148f - off - thick * 0.5f, step, 0f);
        // trecho norte-sul: margens leste e oeste
        n += WallRun(parent, src, e, k, longX, false, 148f + off, 148f + off + thick * 0.5f, -25f, step, 180f);
        n += WallRun(parent, src, e, k, longX, false, 148f - off, 148f - off - thick * 0.5f, -25f, step, 0f);
        report.Add("muros: " + n + " pecas de pedra rebitada (mesma do rio), escala x" + k.ToString("F2"));
    }

    // corre ao longo de u (alongU) ou de v, na linha fixa, de 'from' ate 'to'
    static int WallRun(Transform parent, GameObject src, Vector3 e, float k, bool longX, bool alongU, float line, float from, float to, float step, float faceYaw)
    {
        int n = 0;
        float dir = Mathf.Sign(to - from);
        for (float s = from + dir * step * 0.5f; dir > 0 ? s < to : s > to; s += dir * step)
        {
            var go = Object.Instantiate(src);
            SceneManager.MoveGameObjectToScene(go, industrial);
            go.transform.SetParent(parent, true);
            go.name = "Canal_Muro";
            float yaw = (alongU == longX ? 0f : 90f) + faceYaw;
            go.transform.rotation = Quaternion.Euler(e.x, yaw, e.z);
            go.transform.localScale = src.transform.localScale * k;
            go.transform.position = Vector3.zero;
            var b = Measure(go);
            float u = alongU ? s : line, v = alongU ? line : s;
            go.transform.position = W(u, Bed, v) - new Vector3(b.center.x, b.min.y, b.center.z);
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.BatchingStatic);
            n++;
        }
        return n;
    }

    // ---------- pontes (clone da ponte de pedra da cidade) ----------

    static void BuildBridges(Transform parent)
    {
        var src = FindKirk("Bridge", null);
        if (src == null) { report.Add("FALTA ponte de referencia (Bridge)"); return; }
        var deck = src.transform.Find("Stone Archway Bridge (1)");
        Vector3 axis = deck != null ? deck.right : src.transform.right; // vao da ponte
        float srcYaw = Mathf.Atan2(axis.x, axis.z) * Mathf.Rad2Deg;
        float yOffset = src.transform.position.y;

        var spots = new List<(float u, float v, bool spanAlongV)>
        {
            (52f, 148f, true), (100f, 148f, true), (148f, 52f, false), (148f, 100f, false)
        };
        int n = 0;
        foreach (var s in spots)
        {
            var go = Object.Instantiate(src);
            SceneManager.MoveGameObjectToScene(go, industrial);
            go.transform.SetParent(parent, true);
            go.name = "Canal_Ponte";
            float targetYaw = s.spanAlongV ? 0f : 90f; // vao ao longo de +Z ou +X
            go.transform.rotation = Quaternion.Euler(0f, targetYaw - srcYaw, 0f) * src.transform.rotation;
            go.transform.position = Vector3.zero;
            var b = Measure(go);
            go.transform.position = W(s.u, 0f, s.v) - new Vector3(b.center.x, 0f, b.center.z) + new Vector3(0f, yOffset - src.transform.position.y + src.transform.position.y, 0f);
            n++;
        }
        report.Add("pontes: " + n + " pontes de pedra (clone da ponte da cidade) nos cruzamentos");
    }

    static void HidePropsInCanal()
    {
        int n = 0;
        foreach (Transform chunk in root)
        {
            var pr = chunk.Find("Props/Dressing");
            if (pr == null) continue;
            foreach (Transform t in pr)
            {
                var lp = t.position - root.position;
                if (DistToPath(lp.x, lp.z) < CutHalf + 0.3f) { t.gameObject.SetActive(false); n++; }
            }
        }
        report.Add("props dentro do canal desligados: " + n);
    }
}
