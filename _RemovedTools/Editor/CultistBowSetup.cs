using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// SRPG > Setup Cultist Bow
//  1. Sets the bow clip FBX (Church/Idle_Battle@Quick Formal Bow) and the rigged cultist FBX to HUMANOID, so the
//     bow made for another skeleton plays on the cultist.
//  2. Finds the deepest point of the bow (where the spine is bent the most).
//  3. Creates Caped_Cultist_Rigged/Cultist_Bow.controller (Stand -> Bow, trigger "Bow").
//  4. Creates the prefab Caped_Cultist_Rigged/Caped_Cultist_Bowing.prefab (Animator + material + BowWhenPassing).
// Existing controller/prefab are never overwritten.
public static class CultistBowSetup
{
    private const string Folder = "Assets/Art/3D assets/3D Models/NPCS/Caped_Cultist_Rigged";
    private const string CultistFbx = Folder + "/Caped_Cultist_Rigged.fbx";
    private const string BowFbx = "Assets/Art/3D assets/3D Models/NPCS/Church/Idle_Battle@Quick Formal Bow.fbx";
    private const string MaterialPath = "Assets/Art/3D assets/3D Models/NPCS/Materials/Caped_Cultist_Texture.mat";
    private const string ControllerPath = Folder + "/Cultist_Bow.controller";
    private const string PrefabPath = Folder + "/Caped_Cultist_Bowing.prefab";

    [MenuItem("SRPG/Setup Cultist Bow")]
    public static void Run()
    {
        if (!MakeHumanoid(BowFbx, true) || !MakeHumanoid(CultistFbx, false)) return;

        AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(BowFbx).OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        if (clip == null)
        {
            Debug.LogError("[CultistBowSetup] No animation clip found in " + BowFbx);
            return;
        }

        float holdAt = FindDeepestBow(clip);

        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null) controller = CreateController(clip);

        CreatePrefab(controller, holdAt);

        AssetDatabase.SaveAssets();
        Debug.Log($"[CultistBowSetup] Done. Bow holds at {holdAt:0.00} of the clip. Prefab: {PrefabPath}");
    }

    private static bool MakeHumanoid(string path, bool isClip)
    {
        ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null)
        {
            Debug.LogError("[CultistBowSetup] Model not found (or not imported yet): " + path);
            return false;
        }

        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;

        if (isClip)
        {
            importer.importAnimation = true;
            ModelImporterClipAnimation[] clips = importer.clipAnimations.Length > 0 ? importer.clipAnimations : importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation c in clips)
            {
                c.loopTime = false;
                // Bake the root into the pose: the cultist bows in place, without drifting or turning.
                c.lockRootRotation = true;
                c.lockRootHeightY = true;
                c.lockRootPositionXZ = true;
                c.keepOriginalOrientation = true;
                c.keepOriginalPositionY = true;
                c.keepOriginalPositionXZ = true;
            }
            importer.clipAnimations = clips;
        }
        else
        {
            importer.importAnimation = false;
        }

        importer.SaveAndReimport();
        return true;
    }

    // The moment the spine and chest are bent the most = the deepest point of the bow (0..1 of the clip).
    private static float FindDeepestBow(AnimationClip clip)
    {
        string[] muscles = { "Spine Front-Back", "Chest Front-Back", "UpperChest Front-Back" };

        var curves = AnimationUtility.GetCurveBindings(clip)
            .Where(b => muscles.Contains(b.propertyName))
            .Select(b => AnimationUtility.GetEditorCurve(clip, b))
            .Where(c => c != null)
            .ToList();

        if (curves.Count == 0 || clip.length <= 0f)
        {
            Debug.LogWarning("[CultistBowSetup] Could not read the spine curves; using the middle of the clip.");
            return 0.5f;
        }

        float start = curves.Sum(c => c.Evaluate(0f));
        float bestTime = clip.length * 0.5f, best = -1f;

        for (int i = 0; i <= 200; i++)
        {
            float t = clip.length * i / 200f;
            float bend = Mathf.Abs(curves.Sum(c => c.Evaluate(t)) - start);
            if (bend > best) { best = bend; bestTime = t; }
        }

        return Mathf.Clamp01(bestTime / clip.length);
    }

    private static AnimatorController CreateController(AnimationClip clip)
    {
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        controller.AddParameter("Bow", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;

        // Stand = the first frame of the bow clip, frozen (the cultist standing straight).
        AnimatorState stand = sm.AddState("Stand");
        stand.motion = clip;
        stand.speed = 0f;

        AnimatorState bow = sm.AddState("Bow");
        bow.motion = clip;
        bow.speed = 1f;

        sm.defaultState = stand;

        AnimatorStateTransition t = stand.AddTransition(bow);
        t.hasExitTime = false;
        t.duration = 0.15f;
        t.AddCondition(AnimatorConditionMode.If, 0f, "Bow");

        return controller;
    }

    private static void CreatePrefab(AnimatorController controller, float holdAt)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
        {
            Debug.Log("[CultistBowSetup] The prefab already exists, it was not replaced: " + PrefabPath);
            return;
        }

        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(CultistFbx);
        if (model == null)
        {
            Debug.LogError("[CultistBowSetup] Cultist model not found: " + CultistFbx);
            return;
        }

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(model);

        Animator animator = instance.GetComponent<Animator>();
        if (animator == null) animator = instance.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material != null)
            foreach (Renderer r in instance.GetComponentsInChildren<Renderer>())
                r.sharedMaterial = material;

        BowWhenPassing bow = instance.AddComponent<BowWhenPassing>();
        SerializedObject so = new SerializedObject(bow);
        so.FindProperty("holdAt").floatValue = holdAt;
        so.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
        Object.DestroyImmediate(instance);
    }
}
