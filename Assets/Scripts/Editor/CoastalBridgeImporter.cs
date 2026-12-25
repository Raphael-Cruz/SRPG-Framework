// CoastalBridge (an Unreal 5.3 pack) brought into the project.
// The meshes were exported from Unreal as FBX and the textures re-packed outside Unity
// (normal green flipped, Unreal ORM -> R metal, G occlusion, A smoothness, opacity in the base alpha); the material table
// coastal_materials.json says which textures and settings each Unreal material instance used.
// This step makes the URP Lit materials, points every FBX at them and makes one prefab per mesh.
// Safe to run again: it only (re)writes inside Assets/Art/CoastalBridge.

using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class CoastalBridgeImporter
{
    const string Root = "Assets/Art/CoastalBridge";

    [System.Serializable] class Mat { public string @base, normal, mask, emissive; public bool foliage, alpha, clip, decal; public float[] tint; public float[] rough; public float normalStrength = 1f; public float emissiveIntensity = 1f; }

    [MenuItem("Tools/SRPG/Coastal Bridge/Import (materials + prefabs)")]
    public static void ImportMenu() { Debug.Log("[CoastalBridge] " + Import()); }

    public static string Import()
    {
        var table = ReadTable();
        int texSet = SetTextureImporters();
        var mats = MakeMaterials(table);
        int remapped = RemapModels(mats);
        int prefabs = MakePrefabs();
        AssetDatabase.SaveAssets();
        return $"{texSet} textures set, {mats.Count} materials, {remapped} models remapped, {prefabs} prefabs";
    }

    // the json is a plain dictionary; JsonUtility cannot read those, so a tiny reader of exactly this shape
    static Dictionary<string, Mat> ReadTable()
    {
        var res = new Dictionary<string, Mat>();
        string json = File.ReadAllText(Root + "/coastal_materials.json");
        var root = MiniJson.Parse(json) as Dictionary<string, object>;
        foreach (var kv in (Dictionary<string, object>)root["materials"])
        {
            var d = (Dictionary<string, object>)kv.Value;
            var m = new Mat
            {
                @base = S(d, "base"), normal = S(d, "normal"), mask = S(d, "mask"), emissive = S(d, "emissive"),
                foliage = B(d, "foliage"), alpha = B(d, "alpha"), clip = B(d, "clip"), decal = B(d, "decal"),
                tint = F(d, "tint"), rough = F(d, "rough"),
                normalStrength = d.TryGetValue("normalStrength", out var ns) ? System.Convert.ToSingle(ns) : 1f,
                emissiveIntensity = d.TryGetValue("emissiveIntensity", out var ei) ? System.Convert.ToSingle(ei) : 1f,
            };
            res[kv.Key] = m;
        }
        return res;
        static string S(Dictionary<string, object> d, string k) => d.TryGetValue(k, out var v) ? v as string : null;
        static bool B(Dictionary<string, object> d, string k) => d.TryGetValue(k, out var v) && v is bool b && b;
        static float[] F(Dictionary<string, object> d, string k)
        {
            if (!d.TryGetValue(k, out var v) || !(v is List<object> l)) return null;
            var a = new float[l.Count]; for (int i = 0; i < l.Count; i++) a[i] = System.Convert.ToSingle(l[i]); return a;
        }
    }

    static int SetTextureImporters()
    {
        int n = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Root + "/Textures" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            var ti = AssetImporter.GetAtPath(p) as TextureImporter;
            if (ti == null) continue;
            string name = Path.GetFileNameWithoutExtension(p);
            bool normal = name.EndsWith("_N"), mask = name.EndsWith("_MASK");
            var want = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            bool srgb = !(normal || mask);
            if (ti.textureType == want && ti.sRGBTexture == srgb && ti.maxTextureSize == 2048 && ti.alphaIsTransparency == (!normal && !mask)) continue;
            ti.textureType = want; ti.sRGBTexture = srgb; ti.maxTextureSize = 2048;
            ti.alphaIsTransparency = !normal && !mask;
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.SaveAndReimport(); n++;
        }
        return n;
    }

    static Dictionary<string, Material> MakeMaterials(Dictionary<string, Mat> table)
    {
        string dir = Root + "/Materials";
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(Root, "Materials");
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        var res = new Dictionary<string, Material>();
        foreach (var kv in table)
        {
            Mat m = kv.Value;
            string p = dir + "/" + kv.Key + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (mat == null) { mat = new Material(lit); AssetDatabase.CreateAsset(mat, p); }
            mat.shader = lit;
            Texture2D T(string n) => n == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/" + n + ".png");
            void K(string k, bool on) { if (on) mat.EnableKeyword(k); else mat.DisableKeyword(k); }
            var baseTex = T(m.@base);
            mat.SetTexture("_BaseMap", baseTex); mat.SetTexture("_MainTex", baseTex);
            mat.SetColor("_BaseColor", m.tint != null ? new Color(m.tint[0], m.tint[1], m.tint[2], 1f) : Color.white);
            var nrm = T(m.normal);
            mat.SetTexture("_BumpMap", nrm);
            mat.SetFloat("_BumpScale", Mathf.Clamp(m.normalStrength, 0f, 2f));
            K("_NORMALMAP", nrm != null);
            // the mask map is R metal, G occlusion, A smoothness: URP reads metal+smoothness and occlusion(G) from it
            var msk = T(m.mask);
            mat.SetTexture("_MetallicGlossMap", msk);
            mat.SetTexture("_OcclusionMap", msk);
            mat.SetFloat("_OcclusionStrength", 1f);
            mat.SetFloat("_SmoothnessTextureChannel", 0f);
            float lo = m.rough != null ? m.rough[0] : 0f;
            mat.SetFloat("_Smoothness", Mathf.Clamp01(1f - Mathf.Max(0f, lo)));
            mat.SetFloat("_Metallic", 0f);
            K("_METALLICSPECGLOSSMAP", msk != null);
            K("_OCCLUSIONMAP", msk != null);
            K("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A", false);
            bool clip = m.clip;
            mat.SetFloat("_AlphaClip", clip ? 1f : 0f);
            mat.SetFloat("_Cutoff", 0.5f);
            K("_ALPHATEST_ON", clip);
            bool twoSided = m.foliage || clip;
            mat.SetFloat("_Cull", twoSided ? 0f : 2f);
            mat.doubleSidedGI = twoSided;
            mat.renderQueue = clip ? (int)UnityEngine.Rendering.RenderQueue.AlphaTest : -1;
            // Unreal mesh decals (leaks, rust streaks, stains): see-through layers over the concrete, no shadows
            bool see = m.decal && m.alpha;
            mat.SetFloat("_Surface", see ? 1f : 0f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", see ? (float)UnityEngine.Rendering.BlendMode.SrcAlpha : (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_DstBlend", see ? (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha : (float)UnityEngine.Rendering.BlendMode.Zero);
            mat.SetFloat("_SrcBlendAlpha", 1f);
            mat.SetFloat("_DstBlendAlpha", see ? (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha : 0f);
            mat.SetFloat("_ZWrite", see ? 0f : 1f);
            K("_SURFACE_TYPE_TRANSPARENT", see);
            mat.SetOverrideTag("RenderType", see ? "Transparent" : (clip ? "TransparentCutout" : "Opaque"));
            mat.SetShaderPassEnabled("ShadowCaster", !see);
            mat.SetShaderPassEnabled("DepthOnly", !see);
            if (see) { mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 50; mat.SetFloat("_Cull", 2f); mat.doubleSidedGI = false; }
            if (m.emissive != null)
            {
                mat.SetTexture("_EmissionMap", T(m.emissive));
                mat.SetColor("_EmissionColor", Color.white * Mathf.Max(1f, m.emissiveIntensity));
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                K("_EMISSION", true);
            }
            else K("_EMISSION", false);
            EditorUtility.SetDirty(mat);
            res[kv.Key] = mat;
        }
        return res;
    }

    // every FBX keeps Unreal's material names; point each at the URP material of the same name
    static int RemapModels(Dictionary<string, Material> mats)
    {
        int n = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { Root + "/Meshes" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            var mi = AssetImporter.GetAtPath(p) as ModelImporter;
            if (mi == null) continue;
            bool changed = false;
            if (mi.materialImportMode != ModelImporterMaterialImportMode.ImportStandard) { mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; changed = true; }
            if (mi.materialLocation != ModelImporterMaterialLocation.InPrefab) { mi.materialLocation = ModelImporterMaterialLocation.InPrefab; changed = true; }
            if (mi.importAnimation) { mi.importAnimation = false; changed = true; }
            if (!mi.bakeAxisConversion) { mi.bakeAxisConversion = true; changed = true; }   // Unreal is Z-up: no 270 deg on every prefab root
            if (changed) mi.SaveAndReimport();
            var map = mi.GetExternalObjectMap();
            foreach (var r in AssetDatabase.LoadAllAssetsAtPath(p))
            {
                if (!(r is Material em)) continue;
                string want = em.name == "WorldGridMaterial" ? "MI_PaintedMetal" : em.name;   // an unassigned slot in Unreal
                if (!mats.TryGetValue(want, out Material target)) continue;
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), em.name);
                if (map.TryGetValue(id, out var cur) && cur == target) continue;
                mi.AddRemap(id, target); changed = true;
            }
            if (changed) { mi.SaveAndReimport(); n++; }
        }
        return n;
    }

    // one prefab per mesh: static, with a mesh collider (not on grass, weeds and leaves)
    static int MakePrefabs()
    {
        int n = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { Root + "/Meshes" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (model == null) continue;
            string sub = Path.GetDirectoryName(p).Replace('\\', '/').Substring((Root + "/Meshes").Length).TrimStart('/');
            string dir = Root + "/Prefabs" + (sub.Length > 0 ? "/" + sub : "");
            Directory.CreateDirectory(dir);
            string pp = dir + "/" + model.name + ".prefab";
            bool foliage = sub.Contains("Foliage");
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                mf.gameObject.isStatic = true;
                if (!foliage && mf.GetComponent<Collider>() == null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                if (foliage) mf.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            inst.isStatic = true;
            PrefabUtility.SaveAsPrefabAsset(inst, pp);
            Object.DestroyImmediate(inst);
            n++;
        }
        AssetDatabase.Refresh();
        return n;
    }

    // minimal JSON reader (objects, arrays, strings, numbers, bools, null)
    static class MiniJson
    {
        public static object Parse(string s) { int i = 0; return Val(s, ref i); }
        static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }
        static object Val(string s, ref int i)
        {
            Ws(s, ref i);
            char c = s[i];
            if (c == '{') { i++; var d = new Dictionary<string, object>(); Ws(s, ref i); if (s[i] == '}') { i++; return d; }
                while (true) { Ws(s, ref i); string k = Str(s, ref i); Ws(s, ref i); i++; d[k] = Val(s, ref i); Ws(s, ref i); if (s[i++] == '}') return d; } }
            if (c == '[') { i++; var l = new List<object>(); Ws(s, ref i); if (s[i] == ']') { i++; return l; }
                while (true) { l.Add(Val(s, ref i)); Ws(s, ref i); if (s[i++] == ']') return l; } }
            if (c == '"') return Str(s, ref i);
            if (s.Substring(i).StartsWith("true")) { i += 4; return true; }
            if (s.Substring(i).StartsWith("false")) { i += 5; return false; }
            if (s.Substring(i).StartsWith("null")) { i += 4; return null; }
            int st = i; while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            return double.Parse(s.Substring(st, i - st), System.Globalization.CultureInfo.InvariantCulture);
        }
        static string Str(string s, ref int i)
        {
            var sb = new System.Text.StringBuilder(); i++;
            while (s[i] != '"') { if (s[i] == '\\') { i++; sb.Append(s[i] == 'n' ? '\n' : s[i]); } else sb.Append(s[i]); i++; }
            i++; return sb.ToString();
        }
    }
}
