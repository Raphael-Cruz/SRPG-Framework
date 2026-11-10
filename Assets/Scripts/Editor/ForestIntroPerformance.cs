using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Performance tools for heavy cutscene scenes (made for IntroMontainScene, work on any open scene):
///  - Performance Report: where the triangles come from (terrain trees per prototype, grass, biggest meshes,
///    shadow casters, lights, URP shadow settings) printed to the Console;
///  - Make Tree LODs: terrain trees that are a single full mesh (no LODGroup) are drawn at full detail out to the
///    tree distance, and again for the shadows. This gives each one a LOD prefab: the original mesh close up and a
///    baked "cross" billboard (4 triangles) far away. The terrain prototypes are switched to the new prefabs; a copy
///    of the terrain data is saved first. Nothing is deleted; the original prefabs are untouched.
/// </summary>
public static class ForestIntroPerformance
{
    const string Dir = "Assets/Cutscenes/ForestIntro/TreeLOD";
    const float FullDetailScreenHeight = 0.12f;   // ~100 m for a 15 m tree at 60° FOV
    const float CullScreenHeight = 0.004f;
    const int MinTrianglesForLod = 1500;
    const int MinLastLodTriangles = 300;          // a LODGroup tree whose farthest level is still heavier than this gets a billboard
    const float BillboardFromScreenHeight = 0.07f; // LODGroup trees: billboard below this (~120 m for a 15 m tree)

    static int LastLodTriangles(LODGroup g)
    {
        var lods = g.GetLODs();
        if (lods.Length == 0) return 0;
        int n = 0;
        foreach (var r in lods[lods.Length - 1].renderers)
        {
            if (r == null) continue;
            var mf = r.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null) n += Triangles(mf.sharedMesh);
            else if (r is BillboardRenderer) return 0;
        }
        return n;
    }

    // ------------------------------------------------------------------ report

    [MenuItem("Tools/Cutscenes/Performance Report (open scene)")]
    static void Report()
    {
        var sb = new StringBuilder("[Performance] " + SceneManager.GetActiveScene().name + "\n");
        long total = 0;

        foreach (var t in Object.FindObjectsByType<Terrain>())
        {
            if (!t.isActiveAndEnabled || t.terrainData == null) continue;
            var d = t.terrainData;
            sb.AppendLine($"Terrain '{t.name}': size {d.size}, heightmap {d.heightmapResolution}, pixel error {t.heightmapPixelError}, " +
                          $"tree distance {t.treeDistance}, billboard {t.treeBillboardDistance}, detail distance {t.detailObjectDistance} x density {t.detailObjectDensity}, instanced {t.drawInstanced}");
            var counts = new int[d.treePrototypes.Length];
            foreach (var ti in d.treeInstances) if (ti.prototypeIndex < counts.Length) counts[ti.prototypeIndex]++;
            for (int i = 0; i < d.treePrototypes.Length; i++)
            {
                var pf = d.treePrototypes[i].prefab;
                int tris = pf != null ? Triangles(pf) : 0;
                bool lod = pf != null && pf.GetComponentInChildren<LODGroup>() != null;
                long all = (long)tris * counts[i];
                if (!lod) total += all;
                sb.AppendLine($"   tree {i} {(pf ? pf.name : "?")}: {counts[i]} trees x {tris:N0} tris = {all:N0}{(lod ? " (has LODs)" : "  <-- NO LOD: full mesh at every distance")}");
            }
            var dps = d.detailPrototypes;
            float cell = d.size.x / Mathf.Max(1, d.detailResolution);
            float near = Mathf.PI * t.detailObjectDistance * t.detailObjectDistance;      // area drawn around the camera
            for (int i = 0; i < dps.Length; i++)
            {
                var dp = dps[i];
                long inst = 0;
                var layer = d.GetDetailLayer(0, 0, d.detailWidth, d.detailHeight, i);
                foreach (var v in layer) inst += v;
                float perM2 = inst / Mathf.Max(1f, d.size.x * d.size.z);
                long visible = (long)(perM2 * near * t.detailObjectDensity);
                int tris = dp.prototype ? Triangles(dp.prototype) : 2;
                sb.AppendLine($"   grass/detail {(dp.prototype ? dp.prototype.name : dp.prototypeTexture ? dp.prototypeTexture.name : "?")}: {tris:N0} tris each, {inst:N0} placed, " +
                              $"~{visible:N0} drawn around the camera = ~{visible * tris:N0} tris{(tris > 400 ? "  <-- heavy grass mesh" : "")}");
            }
        }

        // biggest meshes in the scene (active renderers)
        var meshOwner = new Dictionary<Mesh, string>();
        var byMesh = new Dictionary<Mesh, (int count, int tris, int shadows)>();
        foreach (var r in Object.FindObjectsByType<MeshRenderer>())
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            var m = mf.sharedMesh;
            if (!meshOwner.ContainsKey(m)) meshOwner[m] = Path(r.transform);
            byMesh.TryGetValue(m, out var e);
            e.count++; e.tris = Triangles(m); if (r.shadowCastingMode != ShadowCastingMode.Off) e.shadows++;
            byMesh[m] = e;
        }
        long sceneTris = byMesh.Sum(kv => (long)kv.Value.tris * kv.Value.count);
        total += sceneTris;
        sb.AppendLine($"Scene meshes: {byMesh.Count} different, {sceneTris:N0} tris in total (each one counted once, before culling). Biggest:");
        foreach (var kv in byMesh.OrderByDescending(kv => (long)kv.Value.tris * kv.Value.count).Take(15))
            sb.AppendLine($"   {kv.Key.name}: {kv.Value.count} x {kv.Value.tris:N0} = {(long)kv.Value.tris * kv.Value.count:N0}  (casting shadows: {kv.Value.shadows})  e.g. '{meshOwner[kv.Key]}'");

        var colliders = Object.FindObjectsByType<MeshCollider>().Count(c => c.enabled);
        sb.AppendLine($"Mesh colliders: {colliders} (they cost memory/CPU, not triangles on screen)");

        foreach (var l in Object.FindObjectsByType<Light>())
            if (l.isActiveAndEnabled && l.shadows != LightShadows.None)
                sb.AppendLine($"Light with shadows: {l.name} ({l.type}, {l.shadows})");
        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            sb.AppendLine($"URP '{urp.name}': shadow distance {urp.shadowDistance}, cascades {urp.shadowCascadeCount}, render scale {urp.renderScale}, MSAA {urp.msaaSampleCount}, SRP Batcher {urp.useSRPBatcher}");
        sb.AppendLine($"Quality '{QualitySettings.names[QualitySettings.GetQualityLevel()]}': LOD bias {QualitySettings.lodBias} (above 1 keeps the detailed LODs farther away)");
        var cam = Camera.main;
        if (cam != null) sb.AppendLine($"Main camera far clip: {cam.farClipPlane}");
        sb.AppendLine($"Rough total (no-LOD trees + scene meshes, before culling): {total:N0} tris. Shadows draw the shadow casters again for every cascade.");
        Debug.Log(sb.ToString());
    }

    static string Path(Transform t)
    {
        string p = t.name;
        for (var x = t.parent; x != null; x = x.parent) p = x.name + "/" + p;
        return p;
    }

    static int Triangles(GameObject go)
    {
        // the most detailed level only (what a tree without LODs always draws)
        var lg = go.GetComponentInChildren<LODGroup>();
        IEnumerable<Renderer> rs = lg != null && lg.GetLODs().Length > 0 ? lg.GetLODs()[0].renderers : go.GetComponentsInChildren<Renderer>(true);
        int n = 0;
        foreach (var r in rs)
        {
            if (r == null) continue;
            var mf = r.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null) n += Triangles(mf.sharedMesh);
        }
        return n;
    }

    static int Triangles(Mesh m)
    {
        long n = 0;
        for (int s = 0; s < m.subMeshCount; s++) n += m.GetIndexCount(s) / 3;
        return (int)n;
    }

    // ------------------------------------------------------------------ tree LODs

    [MenuItem("Tools/Cutscenes/Make Tree LODs (terrain trees without LOD)")]
    static void MakeTreeLods()
    {
        var terrains = Object.FindObjectsByType<Terrain>().Where(t => t.isActiveAndEnabled && t.terrainData != null).ToList();
        if (terrains.Count == 0) { EditorUtility.DisplayDialog("Tree LODs", "No active terrain in the open scene.", "OK"); return; }
        Directory.CreateDirectory(Dir);
        var made = new Dictionary<GameObject, GameObject>();
        var log = new StringBuilder("[Tree LODs]\n");
        try
        {
            foreach (var t in terrains)
            {
                var d = t.terrainData;
                var protos = d.treePrototypes;
                bool changed = false;
                for (int i = 0; i < protos.Length; i++)
                {
                    var pf = protos[i].prefab;
                    if (pf == null || pf.name.EndsWith("_LOD")) continue;
                    int tris = Triangles(pf);
                    var group = pf.GetComponent<LODGroup>();
                    if (group == null && pf.GetComponentInChildren<LODGroup>() != null) continue;   // LODs deeper inside: leave it
                    if (group == null ? tris < MinTrianglesForLod : LastLodTriangles(group) < MinLastLodTriangles) continue;
                    EditorUtility.DisplayProgressBar("Tree LODs", "Baking " + pf.name, i / (float)protos.Length);
                    if (!made.TryGetValue(pf, out var lodPrefab)) { lodPrefab = MakeLodPrefab(pf); made[pf] = lodPrefab; }
                    if (lodPrefab == null) { log.AppendLine("   " + pf.name + ": failed"); continue; }
                    if (!changed) BackupTerrainData(d, log);
                    protos[i].prefab = lodPrefab;
                    changed = true;
                    log.AppendLine($"   {t.name}: {pf.name} ({tris:N0} tris, last LOD {(group != null ? LastLodTriangles(group) : tris):N0}) -> {lodPrefab.name} (its own LODs close, 4-triangle billboard far)");
                }
                if (!changed) continue;
                Undo.RegisterCompleteObjectUndo(d, "Tree LODs");
                d.treePrototypes = protos;
                d.RefreshPrototypes();
                EditorUtility.SetDirty(d);
                t.Flush();
            }
        }
        finally { EditorUtility.ClearProgressBar(); }
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log(made.Count == 0 ? "[Tree LODs] Nothing to do: every terrain tree already has LODs (or is light)." : log.ToString());
    }

    static void BackupTerrainData(TerrainData d, StringBuilder log)
    {
        string src = AssetDatabase.GetAssetPath(d);
        if (string.IsNullOrEmpty(src)) return;
        string dir = Dir + "/Backups";
        Directory.CreateDirectory(dir);
        string dst = $"{dir}/{d.name}_before-treeLOD_{System.DateTime.Now:yyyyMMdd_HHmmss}.asset";
        if (AssetDatabase.CopyAsset(src, dst)) log.AppendLine("   terrain data copy: " + dst);
    }

    static GameObject MakeLodPrefab(GameObject tree)
    {
        string name = tree.name + "_LOD";
        string path = Dir + "/" + name + ".prefab";
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null) return existing;

        // bounds of the tree at the origin, unrotated
        var temp = (GameObject)PrefabUtility.InstantiatePrefab(tree);
        temp.transform.SetPositionAndRotation(new Vector3(0, -30000, 0), Quaternion.identity);
        temp.transform.localScale = Vector3.one;
        var srcGroup = temp.GetComponent<LODGroup>();
        if (srcGroup != null)
        {
            // only the most detailed level is photographed
            var lods = srcGroup.GetLODs();
            var keep = new HashSet<Renderer>(lods.Length > 0 ? lods[0].renderers : new Renderer[0]);
            foreach (var r in temp.GetComponentsInChildren<Renderer>()) if (!keep.Contains(r)) r.enabled = false;
            srcGroup.enabled = false;
        }
        var rs = temp.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
        if (rs.Length == 0) { Object.DestroyImmediate(temp); return null; }
        Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        Vector3 off = b.center - temp.transform.position;

        // two views: front (x across) and side (z across), each baked twice to get the transparency
        const int Res = 512;
        float h = b.size.y, wFront = b.size.x, wSide = b.size.z;
        var front = Bake(b, Vector3.forward, wFront, h, Res);
        var side = Bake(b, Vector3.left, wSide, h, Res);
        Object.DestroyImmediate(temp);

        var atlas = new Texture2D(front.width + side.width, Res, TextureFormat.RGBA32, true);
        atlas.SetPixels(0, 0, front.width, Res, front.GetPixels());
        atlas.SetPixels(front.width, 0, side.width, Res, side.GetPixels());
        atlas.Apply();
        string texPath = Dir + "/" + tree.name + "_Billboard.png";
        File.WriteAllBytes(texPath, atlas.EncodeToPNG());
        Object.DestroyImmediate(atlas); Object.DestroyImmediate(front.tex); Object.DestroyImmediate(side.tex);
        AssetDatabase.ImportAsset(texPath);
        var ti = (TextureImporter)AssetImporter.GetAtPath(texPath);
        ti.alphaIsTransparency = true; ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Clamp; ti.maxTextureSize = 2048;
        ti.SaveAndReimport();
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

        // material: URP Lit, alpha clipped, both sides
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = tree.name + "_Billboard" };
        mat.SetTexture("_BaseMap", tex);
        mat.SetFloat("_AlphaClip", 1f); mat.SetFloat("_Cutoff", 0.45f); mat.EnableKeyword("_ALPHATEST_ON");
        mat.SetFloat("_Cull", 0f); mat.SetFloat("_Smoothness", 0f); mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_SpecularHighlights", 0f); mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        mat.SetFloat("_EnvironmentReflections", 0f); mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        mat.renderQueue = (int)RenderQueue.AlphaTest;
        mat.enableInstancing = true;
        AssetDatabase.CreateAsset(mat, Dir + "/" + tree.name + "_Billboard.mat");

        // mesh: two crossed quads (front view on the X plane, side view on the Z plane), normals up = soft foliage light
        float uSplit = front.width / (float)(front.width + side.width);
        float y0 = off.y - h * 0.5f, y1 = off.y + h * 0.5f;
        var v = new List<Vector3>
        {
            new Vector3(off.x - wFront * 0.5f, y0, off.z), new Vector3(off.x + wFront * 0.5f, y0, off.z),
            new Vector3(off.x + wFront * 0.5f, y1, off.z), new Vector3(off.x - wFront * 0.5f, y1, off.z),
            new Vector3(off.x, y0, off.z - wSide * 0.5f), new Vector3(off.x, y0, off.z + wSide * 0.5f),
            new Vector3(off.x, y1, off.z + wSide * 0.5f), new Vector3(off.x, y1, off.z - wSide * 0.5f),
        };
        var uv = new List<Vector2>
        {
            new Vector2(0, 0), new Vector2(uSplit, 0), new Vector2(uSplit, 1), new Vector2(0, 1),
            new Vector2(uSplit, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(uSplit, 1),
        };
        var mesh = new Mesh { name = tree.name + "_Billboard" };
        mesh.SetVertices(v); mesh.SetUVs(0, uv);
        mesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2, 4, 6, 5, 4, 7, 6 }, 0);
        mesh.SetNormals(Enumerable.Repeat(Vector3.up, 8).ToList());
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, Dir + "/" + tree.name + "_Billboard.asset");

        // prefab. No LODGroup: LOD0 = the original tree (nested prefab), LOD1 = billboard.
        // With a LODGroup: a copy of the tree keeps all its levels, the billboard is added as the last one.
        GameObject root, lod0 = null;
        LOD[] keepLods = null;
        if (tree.GetComponent<LODGroup>() != null)
        {
            root = (GameObject)PrefabUtility.InstantiatePrefab(tree);
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            root.name = name;
            root.transform.position = Vector3.zero;
            keepLods = root.GetComponent<LODGroup>().GetLODs();
        }
        else
        {
            root = new GameObject(name);
            lod0 = (GameObject)PrefabUtility.InstantiatePrefab(tree);
            lod0.name = "LOD0"; lod0.transform.SetParent(root.transform, false);
            lod0.transform.localPosition = Vector3.zero; lod0.transform.localRotation = Quaternion.identity; lod0.transform.localScale = Vector3.one;
        }
        var bb = new GameObject("LOD_Billboard");
        bb.transform.SetParent(root.transform, false);
        bb.AddComponent<MeshFilter>().sharedMesh = mesh;
        var bbr = bb.AddComponent<MeshRenderer>();
        bbr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Dir + "/" + tree.name + "_Billboard.mat");
        bbr.shadowCastingMode = ShadowCastingMode.Off;      // far trees: no shadow pass at all
        bbr.receiveShadows = true;
        var lg = root.GetComponent<LODGroup>();
        if (lg == null) lg = root.AddComponent<LODGroup>();
        if (keepLods != null)
        {
            // the tree's own levels, then the billboard from BillboardFromScreenHeight down to the cull height
            var list = new List<LOD>(keepLods);
            var last = list[list.Count - 1];
            last.screenRelativeTransitionHeight = Mathf.Max(last.screenRelativeTransitionHeight, BillboardFromScreenHeight);
            list[list.Count - 1] = last;
            for (int i = list.Count - 2; i >= 0; i--)
            {
                var l = list[i];
                l.screenRelativeTransitionHeight = Mathf.Max(l.screenRelativeTransitionHeight, list[i + 1].screenRelativeTransitionHeight + 0.01f);
                list[i] = l;
            }
            list.Add(new LOD(CullScreenHeight, new Renderer[] { bbr }));
            lg.SetLODs(list.ToArray());
        }
        else
        {
            lg.SetLODs(new[]
            {
                new LOD(FullDetailScreenHeight, lod0.GetComponentsInChildren<Renderer>()),
                new LOD(CullScreenHeight, new Renderer[] { bbr }),
            });
            lg.fadeMode = LODFadeMode.None;
        }
        lg.RecalculateBounds();
        var saved = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return saved;
    }

    struct Baked { public Texture2D tex; public int width; public Color[] GetPixels() => tex.GetPixels(); }

    /// <summary>Orthographic picture of the tree looking along 'dir', with real transparency
    /// (rendered over black and over white: what changes between the two is the background showing through).</summary>
    static Baked Bake(Bounds b, Vector3 dir, float width, float height, int res)
    {
        int w = Mathf.Clamp(Mathf.RoundToInt(res * width / Mathf.Max(0.01f, height)), 16, 2048);
        var camGo = new GameObject("TreeBakeCam");
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = height * 0.5f;
        cam.aspect = w / (float)res;
        cam.transform.position = b.center - dir * (b.extents.magnitude + 5f);
        cam.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
        cam.nearClipPlane = 0.1f; cam.farClipPlane = b.extents.magnitude * 2f + 10f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.allowHDR = false; cam.allowMSAA = false;
        var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
        camData.renderPostProcessing = false; camData.renderShadows = false;
        var rt = RenderTexture.GetTemporary(w, res, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        cam.targetTexture = rt;
        bool fog = RenderSettings.fog; RenderSettings.fog = false;

        Color[] Shoot(Color bg)
        {
            cam.backgroundColor = bg;
            cam.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var t = new Texture2D(w, res, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, w, res), 0, 0); t.Apply();
            RenderTexture.active = prev;
            var px = t.GetPixels(); Object.DestroyImmediate(t);
            return px;
        }
        var onBlack = Shoot(Color.black);
        var onWhite = Shoot(Color.white);
        RenderSettings.fog = fog;
        cam.targetTexture = null; RenderTexture.ReleaseTemporary(rt); Object.DestroyImmediate(camGo);

        var outPx = new Color[onBlack.Length];
        for (int i = 0; i < outPx.Length; i++)
        {
            Color k = onBlack[i], wh = onWhite[i];
            float a = 1f - ((wh.r - k.r) + (wh.g - k.g) + (wh.b - k.b)) / 3f;
            a = Mathf.Clamp01(a);
            outPx[i] = a > 0.01f ? new Color(Mathf.Clamp01(k.r / a), Mathf.Clamp01(k.g / a), Mathf.Clamp01(k.b / a), a) : new Color(0.1f, 0.15f, 0.08f, 0f);
        }
        var tex = new Texture2D(w, res, TextureFormat.RGBA32, false);
        tex.SetPixels(outPx); tex.Apply();
        return new Baked { tex = tex, width = w };
    }
}
