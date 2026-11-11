using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Brings an Unreal pack exported by export_for_unity.py (FBX + textures + materials.json + level_*.json) into Unity/URP.
///  Step 1  Tools > Import > Unreal Pack - 1 Import Files: copies Meshes/Textures into Assets/&lt;name&gt; and sets the
///          texture types (normal maps flipped from DirectX to OpenGL, ORM / masks linear).
///  Step 2  Tools > Import > Unreal Pack - 2 Build Materials: one URP/Lit material per Unreal material. Unreal's ORM
///          (R occlusion, G roughness, B metallic) becomes a URP mask (R metallic, G occlusion, A smoothness).
///          The FBX models are then remapped to these materials by name.
///  Step 3  Tools > Import > Unreal Pack - 3 Rebuild Level: places every mesh of a level_*.json in a new scene
///          (Unreal centimetres, Z-up, X-forward converted to Unity metres, Y-up, Z-forward).
/// Nothing in the project is deleted; running a step again only adds what is missing.
/// </summary>
public static class UnrealPackImporter
{
    const string Source = "C:/Users/rapha/Unity Assets Bundle/UNREAL/Darkfantasyalien_Export";
    const string Dest = "Assets/DarkFantasyAlien";

    // ------------------------------------------------------------------ 1. files

    [MenuItem("Tools/Import/Unreal Pack - 1 Import Files")]
    static void ImportFiles()
    {
        if (!Directory.Exists(Source)) { EditorUtility.DisplayDialog("Unreal Pack", "Export folder not found:\n" + Source, "OK"); return; }
        int n = 0;
        foreach (var sub in new[] { "Meshes", "Textures" })
        {
            string src = Path.Combine(Source, sub), dst = Path.Combine(Dest, sub);
            if (!Directory.Exists(src)) continue;
            Directory.CreateDirectory(dst);
            var files = Directory.GetFiles(src);
            for (int i = 0; i < files.Length; i++)
            {
                string to = Path.Combine(dst, Path.GetFileName(files[i]));
                if (File.Exists(to)) continue;
                if (EditorUtility.DisplayCancelableProgressBar("Unreal Pack", "Copying " + Path.GetFileName(files[i]), i / (float)files.Length)) break;
                File.Copy(files[i], to); n++;
            }
        }
        foreach (var f in new[] { "materials.json", "meshes.json" }.Concat(Directory.GetFiles(Source, "level_*.json").Select(Path.GetFileName)))
            if (File.Exists(Path.Combine(Source, f))) File.Copy(Path.Combine(Source, f), Path.Combine(Dest, f), true);
        EditorUtility.ClearProgressBar();

        AssetDatabase.StartAssetEditing();
        try
        {
            AssetDatabase.Refresh();
        }
        finally { AssetDatabase.StopAssetEditing(); }

        // texture types
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { Dest + "/Textures" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                if (ti == null) continue;
                string n2 = Path.GetFileNameWithoutExtension(p).ToUpperInvariant();
                bool changed = false;
                if (IsNormal(n2) && ti.textureType != TextureImporterType.NormalMap)
                { ti.textureType = TextureImporterType.NormalMap; ti.flipGreenChannel = true; changed = true; }   // Unreal = DirectX normals
                else if (IsData(n2) && ti.sRGBTexture) { ti.sRGBTexture = false; changed = true; }
                if (ti.maxTextureSize < 4096) { ti.maxTextureSize = 4096; changed = true; }
                if (changed) ti.SaveAndReimport();
            }
        }
        finally { AssetDatabase.StopAssetEditing(); }

        // models: no embedded materials, real-world scale
        foreach (var g in AssetDatabase.FindAssets("t:Model", new[] { Dest + "/Meshes" }))
        {
            var mi = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(g)) as ModelImporter;
            if (mi == null) continue;
            if (mi.materialLocation != ModelImporterMaterialLocation.External || mi.animationType != ModelImporterAnimationType.None)
            {
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                mi.materialLocation = ModelImporterMaterialLocation.External;
                mi.animationType = ModelImporterAnimationType.None;
                mi.importCameras = false; mi.importLights = false;
                mi.SaveAndReimport();
            }
        }
        Debug.Log($"[UnrealPack] {n} files copied into {Dest}. Next: 2 Build Materials.");
    }

    static bool IsNormal(string n) => n.EndsWith("_N") || n.EndsWith("_NORMAL") || n.EndsWith("_NRM");
    static bool IsData(string n) => n.EndsWith("_ORM") || n.EndsWith("_M") || n.EndsWith("_MASK") || n.EndsWith("_R") || n.EndsWith("_AO") || n.EndsWith("_H");

    // ------------------------------------------------------------------ 2. materials

    [System.Serializable] class MatEntry { public string type, parent, blend; public bool two_sided; }

    [MenuItem("Tools/Import/Unreal Pack - 2 Build Materials")]
    static void BuildMaterials()
    {
        string json = Path.Combine(Dest, "materials.json");
        if (!File.Exists(json)) { EditorUtility.DisplayDialog("Unreal Pack", "Run step 1 first.", "OK"); return; }
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        var mats = MiniJson(File.ReadAllText(json));
        string matDir = Dest + "/Materials", maskDir = Dest + "/Textures/URP";
        Directory.CreateDirectory(matDir); Directory.CreateDirectory(maskDir);
        var textures = AssetDatabase.FindAssets("t:Texture2D", new[] { Dest + "/Textures" })
            .Select(AssetDatabase.GUIDToAssetPath).GroupBy(p => Path.GetFileNameWithoutExtension(p)).ToDictionary(g => g.Key, g => g.First());
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        int made = 0;
        foreach (var kv in mats)
        {
            var e = kv.Value as Dictionary<string, object>;
            string path = matDir + "/" + kv.Key + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);      // ours from an earlier run: rebuilt in place
            // the textures this material uses: its parameters, else the base material's textures
            var names = new List<string>();
            if (e.TryGetValue("textures", out var tp) && tp is Dictionary<string, object> td) names.AddRange(td.Values.Select(v => v as string));
            if (names.Count == 0 && e.TryGetValue("base_textures", out var bt) && bt is List<object> bl) names.AddRange(bl.Select(v => v as string));
            if (names.Count == 0 && e.TryGetValue("used_textures", out var ut) && ut is List<object> ul) names.AddRange(ul.Select(v => v as string));
            names = names.Where(n => n != null && textures.ContainsKey(n)).Distinct().ToList();

            string bc = Pick(names, "_BC", "_B", "_D", "_BASECOLOR", "_ALBEDO", "_DIFFUSE", "_COLOR");
            string nrm = names.FirstOrDefault(n => IsNormal(n.ToUpperInvariant()));
            string orm = Pick(names, "_ORM");
            string emi = Pick(names, "_E", "_EMISSIVE");

            var m = existing != null ? existing : new Material(lit) { name = kv.Key };
            if (existing != null) { m.shader = lit; m.shaderKeywords = new string[0]; }
            if (bc != null) m.SetTexture("_BaseMap", Load(textures[bc]));
            if (nrm != null) { m.SetTexture("_BumpMap", Load(textures[nrm])); m.EnableKeyword("_NORMALMAP"); }
            if (orm != null)
            {
                var mask = OrmToUrp(textures[orm], maskDir);
                if (mask != null)
                {
                    m.SetTexture("_MetallicGlossMap", mask); m.EnableKeyword("_METALLICSPECGLOSSMAP");
                    m.SetTexture("_OcclusionMap", mask); m.EnableKeyword("_OCCLUSIONMAP");
                    m.SetFloat("_Smoothness", 1f); m.SetFloat("_Metallic", 1f);
                }
            }
            else m.SetFloat("_Smoothness", 0.2f);
            if (emi != null) { m.SetTexture("_EmissionMap", Load(textures[emi])); m.SetColor("_EmissionColor", Color.white); m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive; }

            string blend = e.TryGetValue("blend", out var bo) ? bo as string ?? "" : "";
            bool twoSided = e.TryGetValue("two_sided", out var ts) && ts is bool b && b;
            if (blend.Contains("MASKED")) { m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.33f); m.EnableKeyword("_ALPHATEST_ON"); m.renderQueue = (int)RenderQueue.AlphaTest; }
            else if (blend.Contains("TRANSLUCENT") || blend.Contains("ADDITIVE"))
            {
                m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", blend.Contains("ADDITIVE") ? 2f : 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", blend.Contains("ADDITIVE") ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f); m.SetOverrideTag("RenderType", "Transparent"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
            }
            if (twoSided) m.SetFloat("_Cull", 0f);
            m.enableInstancing = true;
            if (existing == null) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
            made++;
        }
        AssetDatabase.SaveAssets();

        // models: use these materials (FBX materials are named after the Unreal materials)
        var ours = AssetDatabase.FindAssets("t:Material", new[] { matDir }).Select(AssetDatabase.GUIDToAssetPath)
            .ToDictionary(p => Path.GetFileNameWithoutExtension(p), p => AssetDatabase.LoadAssetAtPath<Material>(p));
        int remapped = 0;
        foreach (var g in AssetDatabase.FindAssets("t:Model", new[] { Dest + "/Meshes" }))
        {
            string mp = AssetDatabase.GUIDToAssetPath(g);
            var mi = AssetImporter.GetAtPath(mp) as ModelImporter;
            if (mi == null) continue;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            var used = AssetDatabase.LoadAllAssetsAtPath(mp).OfType<Renderer>().SelectMany(r => r.sharedMaterials).Where(x => x != null).Select(x => x.name).Distinct().ToList();
            foreach (var kv in mi.GetExternalObjectMap()) if (kv.Key.type == typeof(Material)) used.Add(kv.Key.name);
            foreach (var n in used.Distinct())
                if (ours.TryGetValue(n, out var mat)) { mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), n), mat); remapped++; }
            mi.SaveAndReimport();
        }
        Debug.Log($"[UnrealPack] {made} URP materials built in {matDir}; {remapped} model materials remapped. Next: 3 Rebuild Level.");
    }

    static string Pick(List<string> names, params string[] suffixes)
    {
        foreach (var s in suffixes)
        {
            var n = names.FirstOrDefault(x => x.ToUpperInvariant().EndsWith(s));
            if (n != null) return n;
        }
        return null;
    }

    static Texture2D Load(string p) => AssetDatabase.LoadAssetAtPath<Texture2D>(p);

    /// <summary>Unreal ORM (R occlusion, G roughness, B metallic) -> URP mask (R metallic, G occlusion, A smoothness).</summary>
    static Texture2D OrmToUrp(string ormPath, string outDir)
    {
        string outPath = outDir + "/" + Path.GetFileNameWithoutExtension(ormPath).Replace("_ORM", "") + "_URPMask.png";
        if (File.Exists(outPath)) return Load(outPath);
        var ti = (TextureImporter)AssetImporter.GetAtPath(ormPath);
        bool wasReadable = ti.isReadable;
        if (!wasReadable) { ti.isReadable = true; ti.SaveAndReimport(); }
        var src = Load(ormPath);
        var px = src.GetPixels();
        var o = new Color[px.Length];
        for (int i = 0; i < px.Length; i++) o[i] = new Color(px[i].b, px[i].r, 0f, 1f - px[i].g);
        var t = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
        t.SetPixels(o); t.Apply();
        File.WriteAllBytes(outPath, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        if (!wasReadable) { ti.isReadable = false; ti.SaveAndReimport(); }
        AssetDatabase.ImportAsset(outPath);
        var oi = (TextureImporter)AssetImporter.GetAtPath(outPath);
        oi.sRGBTexture = false; oi.maxTextureSize = 4096; oi.SaveAndReimport();
        return Load(outPath);
    }

    // ------------------------------------------------------------------ 3. level

    [MenuItem("Tools/Import/Unreal Pack - 3 Rebuild Level (L_Showcase)")]
    static void RebuildShowcase() => RebuildLevel("level_L_Showcase.json");

    [MenuItem("Tools/Import/Unreal Pack - 3 Rebuild Level (L_Overview)")]
    static void RebuildOverview() => RebuildLevel("level_L_Overview.json");

    static void RebuildLevel(string file)
    {
        string json = Path.Combine(Dest, file);
        if (!File.Exists(json)) { EditorUtility.DisplayDialog("Unreal Pack", file + " not found (run step 1).", "OK"); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var data = MiniJson(File.ReadAllText(json));
        var models = AssetDatabase.FindAssets("t:Model", new[] { Dest + "/Meshes" }).Select(AssetDatabase.GUIDToAssetPath)
            .ToDictionary(p => Path.GetFileNameWithoutExtension(p), p => AssetDatabase.LoadAssetAtPath<GameObject>(p));
        // per-placement material overrides, and the Unreal-only effects (fog sheets, light beams, sky) that have no URP
        // equivalent: those objects are placed but switched off (under "Unreal FX (off)")
        var ours = AssetDatabase.FindAssets("t:Material", new[] { Dest + "/Materials" }).Select(AssetDatabase.GUIDToAssetPath)
            .ToDictionary(p => Path.GetFileNameWithoutExtension(p), p => AssetDatabase.LoadAssetAtPath<Material>(p));
        var fxMaterials = new HashSet<string>();
        string mj = Path.Combine(Dest, "materials.json");
        if (File.Exists(mj))
        {
            var all = MiniJson(File.ReadAllText(mj));
            foreach (var kv in all)
            {
                string cur = kv.Key; int guard = 0;
                while (cur != null && guard++ < 12)
                {
                    if (cur.Contains("FogSheet") || cur.Contains("Lightbeam") || cur.Contains("MM_Sky")) { fxMaterials.Add(kv.Key); break; }
                    cur = all.TryGetValue(cur, out var o) && o is Dictionary<string, object> d && d.TryGetValue("parent", out var par) ? par as string : null;
                }
            }
        }
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        var root = new GameObject(Path.GetFileNameWithoutExtension(file).Replace("level_", ""));
        var fxRoot = new GameObject("Unreal FX (off)"); fxRoot.transform.SetParent(root.transform, false); fxRoot.SetActive(false);
        var parents = new Dictionary<string, Transform>();
        int placed = 0, missing = 0;
        var list = data["meshes"] as List<object>;
        for (int i = 0; i < list.Count; i++)
        {
            var e = list[i] as Dictionary<string, object>;
            string mesh = e["mesh"] as string;
            if (!models.TryGetValue(mesh, out var prefab) || prefab == null) { missing++; continue; }
            if (i % 200 == 0 && EditorUtility.DisplayCancelableProgressBar("Unreal Pack", "Placing " + mesh, i / (float)list.Count)) break;
            string group = e["actor"] as string;
            var overrides = (e.TryGetValue("materials", out var mo) ? mo as List<object> : null) ?? new List<object>();
            bool isFx = overrides.Any(x => x is string n && fxMaterials.Contains(n)) || mesh.Contains("Fog_Plane") || mesh.Contains("SkySphere");
            Transform holder = isFx ? fxRoot.transform : root.transform;
            string key = (isFx ? "fx/" : "") + group;
            if (!parents.TryGetValue(key, out var parent)) { parent = new GameObject(group).transform; parent.SetParent(holder, false); parents[key] = parent; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (overrides.Count > 0)
            {
                var r = go.GetComponentInChildren<MeshRenderer>();
                if (r != null)
                {
                    var arr = r.sharedMaterials;
                    for (int k = 0; k < arr.Length && k < overrides.Count; k++)
                        if (overrides[k] is string on && ours.TryGetValue(on, out var om)) arr[k] = om;
                    r.sharedMaterials = arr;
                }
            }
            Place(go.transform, e, prefab.transform.localRotation, prefab.transform.localScale);
            if (e.TryGetValue("visible", out var vis) && vis is bool v && !v) go.SetActive(false);
            placed++;
        }
        EditorUtility.ClearProgressBar();
        string scenePath = Dest + "/" + root.name + ".unity";
        EditorSceneManager.SaveScene(scene, scenePath);
        Debug.Log($"[UnrealPack] {root.name}: {placed} meshes placed ({missing} without a model) -> {scenePath}");
    }

    /// <summary>Unreal (cm, X forward, Y right, Z up) -> Unity (m, Z forward, X right, Y up).</summary>
    static void Place(Transform t, Dictionary<string, object> e, Quaternion modelRot, Vector3 modelScale)
    {
        var p = Vec(e["pos"]); var q = Vec4(e["quat"]); var s = Vec(e["scale"]);
        t.position = new Vector3(p.y, p.z, p.x) * 0.01f;
        // same axis swap for the rotation; Unreal is left-handed like Unity, so the sign stays
        var rot = new Quaternion(q.y, q.z, q.x, q.w);
        t.rotation = rot * ModelFix * modelRot;
        t.localScale = Vector3.Scale(new Vector3(s.y, s.z, s.x), modelScale);
    }

    /// <summary>The rotation Unity's FBX import already applies to an Unreal mesh (adjusted after a visual check).</summary>
    static Quaternion ModelFix = Quaternion.identity;

    static Vector3 Vec(object o) { var l = (List<object>)o; return new Vector3(F(l[0]), F(l[1]), F(l[2])); }
    static Vector4 Vec4(object o) { var l = (List<object>)o; return new Vector4(F(l[0]), F(l[1]), F(l[2]), F(l[3])); }
    static float F(object o) => System.Convert.ToSingle(o, System.Globalization.CultureInfo.InvariantCulture);

    // ------------------------------------------------------------------ tiny JSON reader (objects, arrays, strings, numbers, bools, null)

    static Dictionary<string, object> MiniJson(string s) { int i = 0; return (Dictionary<string, object>)Val(s, ref i); }

    static object Val(string s, ref int i)
    {
        Ws(s, ref i);
        char c = s[i];
        if (c == '{')
        {
            var d = new Dictionary<string, object>(); i++;
            while (true)
            {
                Ws(s, ref i); if (s[i] == '}') { i++; return d; }
                string k = Str(s, ref i); Ws(s, ref i); i++; // ':'
                d[k] = Val(s, ref i); Ws(s, ref i);
                if (s[i] == ',') i++;
            }
        }
        if (c == '[')
        {
            var l = new List<object>(); i++;
            while (true)
            {
                Ws(s, ref i); if (s[i] == ']') { i++; return l; }
                l.Add(Val(s, ref i)); Ws(s, ref i);
                if (s[i] == ',') i++;
            }
        }
        if (c == '"') return Str(s, ref i);
        if (string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
        if (string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
        if (string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
        int st = i; while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
        return double.Parse(s.Substring(st, i - st), System.Globalization.CultureInfo.InvariantCulture);
    }

    static string Str(string s, ref int i)
    {
        var sb = new System.Text.StringBuilder(); i++;
        while (s[i] != '"')
        {
            if (s[i] == '\\') { i++; char e = s[i]; sb.Append(e == 'n' ? '\n' : e == 't' ? '\t' : e == 'u' ? (char)System.Convert.ToInt32(s.Substring(i + 1, 4), 16) : e); if (e == 'u') i += 4; }
            else sb.Append(s[i]);
            i++;
        }
        i++; return sb.ToString();
    }

    static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }
}
