using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// NPC colour variants, made to be cheap: ONE texture per character (the original), ONE small mask per character
/// (Assets/Art/NPCVariants/&lt;Base&gt;/&lt;Base&gt;_TintMask.png, 1024, R/G = two garments) and, per variant, only a tiny
/// material (shader "SRPG/Character Tint": the garment's colour is swapped keeping its folds and shading).
/// A new variant costs a few KB and no texture memory; every variant of a base shares the same textures.
///
/// Tools/SRPG/NPC Variants/Build Variants: masks import settings, the variant materials, a looping "sit and talk"
/// controller, and one prefab per variant in Assets/Prefabs/NPC/Variants (cloned from the base NPC in Kirkestrand, so
/// Kirkestrand must be open). Run again = rebuilt materials / prefabs (same files, same GUIDs).
/// To add a variant: add a line to Variants and run the menu again.
/// </summary>
public static class NPCVariantBuilder
{
    public const string ArtDir = "Assets/Art/NPCVariants";
    public const string PrefabDir = "Assets/Prefabs/NPC/Variants";
    const string ShaderName = "SRPG/Character Tint";
    const string SitClipFbx = "Assets/Art/3D assets/3D Models/NPCS/Workers_District/Regular_Woman2/sit n talk.fbx";
    const string SitClipName = "sit-talk-378925";

    // base: the NPC in Kirkestrand it is cloned from, and the garments' average brightness in its texture (R, G)
    struct Base { public string id, sceneNpc; public Vector2 refs; public string scene, folder; }   // scene/folder: where the source NPC is (default Kirkestrand, NPC`S)
    static readonly Base[] Bases =
    {
        // Old_Guy is the MAYOR: nobody else wears his face (no more Old Guy variants; the old ones are kept, unused)
        new Base { id = "Outlander", sceneNpc = "Regular_Guy", refs = new Vector2(0.387f, 0.877f) },       // R grey trousers (+ his grey hair: leave R off), G shirt
        new Base { id = "GreenJacket", sceneNpc = "Regular_Guy_by_the_river", refs = new Vector2(0.306f, 0.217f) }, // R jacket, G trousers
        new Base { id = "Woman", sceneNpc = "Regular_Woman2", refs = new Vector2(0.225f, 0.256f) },        // R bodice, G skirt
        new Base { id = "Worker3", sceneNpc = "Male_worker3", refs = new Vector2(0.301f, 0.198f), scene = "Kirkestrand_Industrial", folder = "NPC" }, // R orange shirt (drinking anim)
    };

    // a variant: base, name, the two garment colours (alpha 0 = keep the original), sitting or standing
    struct Variant { public string baseId, name; public Color r, g; public bool sit; }
    static Color C(float r, float g, float b, float a = 1f) => new Color(r, g, b, a);
    static readonly Color Keep = new Color(1f, 1f, 1f, 0f);
    static readonly Variant[] Variants =
    {
        new Variant { baseId = "Outlander", name = "Outlander_Forest", r = Keep, g = C(0.24f, 0.34f, 0.20f), sit = true },
        new Variant { baseId = "Outlander", name = "Outlander_Rust", r = Keep, g = C(0.50f, 0.22f, 0.12f), sit = true },
        new Variant { baseId = "GreenJacket", name = "Jacket_Ochre", r = C(0.52f, 0.40f, 0.16f), g = C(0.22f, 0.16f, 0.10f) },     // standing at the bar
        new Variant { baseId = "GreenJacket", name = "Jacket_Navy", r = C(0.13f, 0.17f, 0.32f), g = C(0.24f, 0.23f, 0.22f), sit = true },
        new Variant { baseId = "Woman", name = "Woman_Wine", r = C(0.42f, 0.10f, 0.10f), g = C(0.22f, 0.15f, 0.10f), sit = true },
        new Variant { baseId = "Woman", name = "Woman_Teal", r = C(0.52f, 0.42f, 0.17f), g = C(0.10f, 0.24f, 0.25f), sit = true },
        // standing patrons (tavern, 2026-12-18)
        new Variant { baseId = "Outlander", name = "Outlander_Slate", r = Keep, g = C(0.30f, 0.36f, 0.44f) },
        new Variant { baseId = "GreenJacket", name = "Jacket_Wine", r = C(0.36f, 0.09f, 0.09f), g = C(0.16f, 0.13f, 0.11f) },
        new Variant { baseId = "Woman", name = "Woman_Moss", r = C(0.24f, 0.30f, 0.16f), g = C(0.30f, 0.22f, 0.14f) },
        new Variant { baseId = "GreenJacket", name = "Jacket_Brown", r = C(0.33f, 0.23f, 0.14f), g = C(0.20f, 0.19f, 0.18f), sit = true },
        // industrial workers (male_worker3)
        new Variant { baseId = "Worker3", name = "Worker_Indigo", r = C(0.20f, 0.24f, 0.40f), g = Keep },
        new Variant { baseId = "Worker3", name = "Worker_Olive", r = C(0.38f, 0.38f, 0.18f), g = Keep },
    };

    [MenuItem("Tools/SRPG/NPC Variants/Build Variants")]
    public static void Build() => Build(null);

    /// <summary>Builds only the named variants (null = all). The others' files are not touched.</summary>
    public static void Build(string[] only)
    {
        var shader = Shader.Find(ShaderName);
        if (shader == null) { Debug.LogError("[NPCVariants] Shader " + ShaderName + " not found."); return; }
        EnsureFolder(PrefabDir);
        var sit = EnsureSitController();
        var made = new List<string>();
        foreach (var b in Bases)
        {
            string maskPath = $"{ArtDir}/{b.id}/{b.id}_TintMask.png";
            ImportMask(maskPath);
            var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath);
            bool wanted = false;
            foreach (var v in Variants) if (v.baseId == b.id && (only == null || System.Array.IndexOf(only, v.name) >= 0)) wanted = true;
            if (!wanted) continue;
            string scene = b.scene ?? "Kirkestrand";
            GameObject src = FindSceneNpc(scene, b.folder ?? "NPC`S", b.sceneNpc);
            if (src == null) { Debug.LogWarning("[NPCVariants] NPC '" + b.sceneNpc + "' not found (is " + scene + " open?)"); continue; }
            var smr = src.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Material baseMat = smr.sharedMaterial;

            foreach (var v in Variants)
            {
                if (v.baseId != b.id) continue;
                if (only != null && System.Array.IndexOf(only, v.name) < 0) continue;
                // the material (a few KB): the base material's maps + the tint
                string matPath = $"{ArtDir}/{b.id}/NPC_{v.name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                bool isNew = mat == null;
                if (isNew) mat = new Material(shader);
                mat.shader = shader;
                mat.CopyPropertiesFromMaterial(baseMat);
                mat.shader = shader;
                mat.SetTexture("_TintMask", mask);
                mat.SetColor("_Tint1", v.r);
                mat.SetColor("_Tint2", v.g);
                mat.SetColor("_Tint3", Keep);
                mat.SetVector("_TintRef", new Vector4(b.refs.x, b.refs.y, 0.5f, 0f));
                mat.enableInstancing = false;
                if (isNew) AssetDatabase.CreateAsset(mat, matPath); else EditorUtility.SetDirty(mat);

                // the prefab: the base NPC's model + animator, the variant material
                var go = Object.Instantiate(src);
                go.name = "NPC_" + v.name;
                go.SetActive(true);                           // the source may be switched off in the city
                Strip(go);
                foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) if (mats[i] == baseMat) mats[i] = mat;
                    r.sharedMaterials = mats;
                    r.updateWhenOffscreen = false;
                }
                var an = go.GetComponentInChildren<Animator>(true);
                if (an != null)
                {
                    an.applyRootMotion = false;
                    an.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                    if (v.sit) an.runtimeAnimatorController = sit;
                }
                if (go.GetComponent<NPCAnimOffset>() == null) go.AddComponent<NPCAnimOffset>();
                go.transform.position = Vector3.zero; go.transform.rotation = Quaternion.identity;
                PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/NPC_{v.name}.prefab");
                Object.DestroyImmediate(go);
                made.Add(v.name);
            }
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[NPCVariants] Built: " + string.Join(", ", made));
    }

    /// <summary>The variant prefab by name (e.g. "Barkeeper").</summary>
    public static GameObject LoadVariant(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/NPC_{name}.prefab");

    // only what an NPC needs to stand / sit there: animator, renderers, transforms
    static void Strip(GameObject go)
    {
        // UI bits over the head (talk bubbles, prompts): whole objects away
        foreach (var rt in go.GetComponentsInChildren<RectTransform>(true))
            if (rt != null && rt.gameObject != go) Object.DestroyImmediate(rt.gameObject);
        // scripts first, then what they needed
        foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) if (mb != null) Object.DestroyImmediate(mb);
        bool removed = true;
        for (int pass = 0; pass < 4 && removed; pass++)
        {
            removed = false;
            foreach (var c in go.GetComponentsInChildren<Component>(true))
            {
                if (c == null || c is Transform || c is Animator || c is Renderer || c is MeshFilter) continue;
                Object.DestroyImmediate(c); removed = true;
            }
        }
    }

    static GameObject FindSceneNpc(string scene, string folder, string name)
    {
        var sc = UnityEngine.SceneManagement.SceneManager.GetSceneByName(scene);
        if (!sc.isLoaded) return null;
        foreach (var root in sc.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name && t.parent != null && t.parent.name == folder) return t.gameObject;
        return null;
    }

    static void ImportMask(string path)
    {
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) return;
        bool dirty = imp.sRGBTexture || imp.maxTextureSize != 1024 || imp.textureCompression != TextureImporterCompression.Compressed || imp.alphaSource != TextureImporterAlphaSource.None;
        if (!dirty) return;
        imp.textureType = TextureImporterType.Default;
        imp.sRGBTexture = false;
        imp.alphaSource = TextureImporterAlphaSource.None;
        imp.maxTextureSize = 1024;
        imp.textureCompression = TextureImporterCompression.Compressed;   // BC1: ~0.5 MB with mips
        imp.mipmapEnabled = true;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.SaveAndReimport();
    }

    // "sit and talk", looping (the clip itself does not loop: a self-transition at its end, cross-faded)
    static AnimatorController EnsureSitController()
    {
        string path = PrefabDir + "/NPC_SitTalk.controller";
        var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (ac != null) return ac;
        AnimationClip clip = null;
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(SitClipFbx)) if (o is AnimationClip c && c.name == SitClipName) clip = c;
        ac = AnimatorController.CreateAnimatorControllerAtPath(path);
        var sm = ac.layers[0].stateMachine;
        var st = sm.AddState("Sit Talk");
        st.motion = clip;
        var t = st.AddTransition(st);
        t.hasExitTime = true; t.exitTime = 0.96f; t.duration = 0.6f; t.hasFixedDuration = true;
        sm.defaultState = st;
        return ac;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
}
