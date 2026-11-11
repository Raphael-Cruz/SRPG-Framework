using System.Collections.Generic;
using System.Linq;
using ForestIntro;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tools > Cutscenes > Build Forest Intro: sets up the mountain-forest cutscene in IntroMontainScene.
/// Creates one root object, "ForestIntro", with the path, the party and bandit models (visual copies of the battle
/// prefabs, without game scripts), the camera shots, a "CityVistaAnchor" (where the light city copy goes) and the
/// ForestIntroDirector filled with the default dialogue (EN/PT). Everything is a plain object: move it by hand.
/// Nothing that already exists is deleted: an older ForestIntro is renamed "(old)" and turned off.
/// Also adds ChapelScene and IntroMontainScene to the Build Settings (needed for the chapel -> forest load).
/// </summary>
public static class ForestIntroBuilder
{
    const string ForestScenePath = "Assets/Scenes/IntroMontainScene.unity";
    const string ChapelScenePath = "Assets/Scenes/ChapelScene.unity";

    static readonly (string name, string prefab, float trail, float side)[] Party =
    {
        ("Mads",   "Assets/Prefabs/Player/Battle/Mads.prefab",       0.0f,  0.0f),   // Mads leads, Ivar closes the line
        ("Ingrid", "Assets/Prefabs/Player/Battle/Ingrid (1).prefab", 1.8f, -1.1f),
        ("Gunnar", "Assets/Prefabs/Player/Battle/Gunnar.prefab",     1.8f,  1.1f),
        ("Ivar",   "Assets/Prefabs/Player/Battle/Ivar.prefab",       3.6f,  0.0f),
    };

    const float DefaultFogDensity = 0.0006f;

    // armed models with their own Idle / Walking / Running controller, used until the battle
    static readonly (string name, string prefab)[] IntroModels =
    {
        ("Mads",   "Assets/Art/3D assets/3D Models/Mads/Intro/Mads_intro.prefab"),
        ("Ingrid", "Assets/Art/3D assets/3D Models/Ingrid/Intro/Ingrid_Intro.prefab"),
        ("Gunnar", "Assets/Art/3D assets/3D Models/Gunnar/IntroModel/Gunnar_Intro.prefab"),
        ("Ivar",   "Assets/Art/3D assets/3D Models/Ivar_World/Intro/Ivar_Intro.prefab"),
    };

    [MenuItem("Tools/Cutscenes/Forest Intro - Use Armed Intro Models (until the battle)")]
    static void ApplyIntroModels()
    {
        Scene scene = SceneManager.GetActiveScene();
        ForestIntroDirector director = null;
        foreach (var go in scene.GetRootGameObjects())
            if (go.name == "ForestIntro" && go.activeSelf) { director = go.GetComponent<ForestIntroDirector>(); break; }
        if (director == null) { EditorUtility.DisplayDialog("Forest Intro", "No active 'ForestIntro' in the open scene.", "OK"); return; }
        FixIntroAnimationImports();
        Undo.RecordObject(director, "Forest Intro models");
        int n = AttachIntroModels(director);
        EditorUtility.SetDirty(director);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[ForestIntro] {n} armed intro model(s) linked. They walk until the battle; the regular models take over after it.");
    }

    /// <summary>The intro animations must all be Humanoid with looping clips. A Generic one (e.g. Gunnar's Walking)
    /// plays twisted on a Humanoid model: it is switched to Humanoid, copying the avatar of a Humanoid file next to it.</summary>
    [MenuItem("Tools/Cutscenes/Forest Intro - Fix Intro Animation Imports")]
    static void FixIntroAnimationImports()
    {
        int fixedCount = 0;
        var report = new System.Text.StringBuilder();
        foreach (var im in IntroModels)
        {
            string folder = System.IO.Path.GetDirectoryName(im.prefab).Replace('\\', '/');
            var fbxs = AssetDatabase.FindAssets("t:Model", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath)
                                    .Where(x => x.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase) && System.IO.Path.GetDirectoryName(x).Replace('\\', '/') == folder).ToList();
            // a Humanoid avatar to copy from: the character model itself, else any Humanoid file in the folder
            Avatar source = null;
            foreach (var f in fbxs.OrderBy(x => x.ToLowerInvariant().Contains(im.name.ToLowerInvariant()) ? 0 : 1))
            {
                var mi = AssetImporter.GetAtPath(f) as ModelImporter;
                if (mi == null || mi.animationType != ModelImporterAnimationType.Human) continue;
                source = AssetDatabase.LoadAllAssetsAtPath(f).OfType<Avatar>().FirstOrDefault(av => av.isHuman);
                if (source != null) break;
            }
            foreach (var f in fbxs)
            {
                var mi = AssetImporter.GetAtPath(f) as ModelImporter;
                if (mi == null) continue;
                string lower = System.IO.Path.GetFileNameWithoutExtension(f).ToLowerInvariant();
                bool isAnim = lower.Contains("walk") || lower.Contains("waking") || lower.Contains("run") || lower.Contains("idle");
                if (!isAnim) continue;
                bool changed = false;
                if (mi.animationType != ModelImporterAnimationType.Human)
                {
                    if (source == null) { report.AppendLine(f + ": Generic, but no Humanoid avatar in the folder to copy."); continue; }
                    mi.animationType = ModelImporterAnimationType.Human;
                    mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                    mi.sourceAvatar = source;
                    changed = true;
                    report.AppendLine(f + ": Generic -> Humanoid (avatar from " + AssetDatabase.GetAssetPath(source) + ").");
                }
                var clips = mi.clipAnimations;
                if (clips == null || clips.Length == 0) clips = mi.defaultClipAnimations;
                foreach (var c in clips)
                {
                    if (!c.loopTime) { c.loopTime = true; changed = true; report.AppendLine(f + ": clip '" + c.name + "' set to loop."); }
                    // walk in place: rotation and height baked into the pose (the director moves the character)
                    if (!c.lockRootRotation || !c.lockRootHeightY) { c.lockRootRotation = true; c.lockRootHeightY = true; c.keepOriginalOrientation = true; c.keepOriginalPositionY = true; changed = true; }
                }
                if (!changed) continue;
                mi.clipAnimations = clips;
                mi.SaveAndReimport();
                fixedCount++;
            }
        }
        // IK Pass on the intro controllers, for the feet on the terrain (TerrainFootIK)
        foreach (var im in IntroModels)
        {
            string folder = System.IO.Path.GetDirectoryName(im.prefab).Replace('\\', '/');
            foreach (var g in AssetDatabase.FindAssets("t:AnimatorController", new[] { folder }))
            {
                var ac = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(AssetDatabase.GUIDToAssetPath(g));
                if (ac == null) continue;
                var layers = ac.layers;
                bool any = false;
                for (int i = 0; i < layers.Length; i++) if (!layers[i].iKPass) { layers[i].iKPass = true; any = true; }
                if (!any) continue;
                ac.layers = layers;
                EditorUtility.SetDirty(ac);
                report.AppendLine(AssetDatabase.GetAssetPath(ac) + ": IK Pass on.");
                fixedCount++;
            }
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[ForestIntro] Intro animation imports: " + fixedCount + " file(s) changed.\n" + report);
    }

    const string LogoPath = "Assets/Art/Logo/Logo.png";

    [MenuItem("Tools/Cutscenes/Forest Intro - Use Game Logo (When Heaven Falls)")]
    static void ApplyLogo()
    {
        Scene scene = SceneManager.GetActiveScene();
        ForestIntroDirector director = null;
        foreach (var go in scene.GetRootGameObjects())
            if (go.name == "ForestIntro" && go.activeSelf) { director = go.GetComponent<ForestIntroDirector>(); break; }
        if (director == null) { EditorUtility.DisplayDialog("Forest Intro", "No active 'ForestIntro' in the open scene.", "OK"); return; }
        Undo.RecordObject(director, "Game logo");
        SetupLogo(director);
        EditorUtility.SetDirty(director);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    /// <summary>Imports the logo as a sharp, transparent Sprite and puts it at the end of the intro.</summary>
    static void SetupLogo(ForestIntroDirector director)
    {
        // the user's own logo file: its import settings are left alone
        director.logo = AssetDatabase.LoadAllAssetsAtPath(LogoPath).OfType<Sprite>().OrderByDescending(x => x.rect.width * x.rect.height).FirstOrDefault();
        if (director.logo == null) Debug.LogWarning("[ForestIntro] No sprite in " + LogoPath + " (set its Texture Type to Sprite).");
        director.titlePlaceholder = new LocalizedText("WHEN HEAVEN FALLS", "WHEN HEAVEN FALLS");
        Debug.Log("[ForestIntro] Logo: " + (director.logo != null ? director.logo.name : "NOT LOADED"));
    }

    const string Models = "Assets/Art/3D assets/3D Models/";

    static AnimationClip Clip(string path)
    {
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(Models + path))
            if (o is AnimationClip c && !c.name.StartsWith("__preview") && c.isHumanMotion) return c;
        Debug.LogWarning("[ForestIntro] No Humanoid clip in " + path);
        return null;
    }

    [MenuItem("Tools/Cutscenes/Forest Intro - Dialogue Animations")]
    static void ApplyDialogueAnimations()
    {
        Scene scene = SceneManager.GetActiveScene();
        ForestIntroDirector director = null;
        foreach (var go in scene.GetRootGameObjects())
            if (go.name == "ForestIntro" && go.activeSelf) { director = go.GetComponent<ForestIntroDirector>(); break; }
        if (director == null) { EditorUtility.DisplayDialog("Forest Intro", "No active 'ForestIntro' in the open scene.", "OK"); return; }
        Undo.RecordObject(director, "Dialogue animations");
        SetupDialogueAnimations(director);
        EditorUtility.SetDirty(director);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    /// <summary>
    /// Gestures for the intro lines (the walk lines have none: they are spoken while walking).
    /// Ambush: Gunnar and Ivar talk, Ingrid nods to her order, Mads lets out a battle cry, the leader points at them.
    /// After the battle: whoever speaks talks with gestures; Gunnar nods at the end.
    /// Replaces only the animations of these lines; the texts are untouched.
    /// </summary>
    static void SetupDialogueAnimations(ForestIntroDirector d)
    {
        var talkGunnar = Clip("Gunnar/Gunnar@Talking (1).fbx");
        var talkGunnar2 = Clip("Gunnar/Talking.fbx");
        var talkIngrid = Clip("Ingrid 1/Talking.fbx");
        var talkMads = Clip("Mads/Talking.fbx");
        var talkMads2 = Clip("Mads/Talking2.fbx");          // also used for Ivar (his own talking clip is not Humanoid)
        var battlecry = Clip("Mads/Mads@Standing Taunt Battlecry.fbx");
        var point = Clip("NPCS/Slums/Raged_Woman/Angry Point.fbx");
        var nod = Clip("NPCS/Polyzia/Animation/Oversargent/yes_NOD.fbx");
        const DialogueAnimTiming Start = DialogueAnimTiming.LineStart, End = DialogueAnimTiming.LineEnd, Talk = DialogueAnimTiming.WhileSpeaking;

        DialogueAnimation Then(DialogueAnimation a, string state) { a.thenState = state; return a; }

        void Set(System.Collections.Generic.List<CutsceneLine> lines, string speakerEn, params DialogueAnimation[] anims)
        {
            foreach (var l in lines)
                if (l != null && l.speaker.en == speakerEn) { l.animations = new System.Collections.Generic.List<DialogueAnimation>(anims.Where(a => a.clip != null)); return; }
        }

        foreach (var l in d.walkLines) if (l != null) l.animations = new System.Collections.Generic.List<DialogueAnimation>();
        Set(d.ambushLines, "Bandit Leader", new DialogueAnimation("Bandit_Leader", point, Start, 2.2f));   // mid-line, once he has stopped
        Set(d.ambushLines, "Gunnar", Then(new DialogueAnimation("Gunnar", talkGunnar, Talk), "IdleAfterGesture"));
        Set(d.ambushLines, "Ivar", new DialogueAnimation("Ivar", talkMads2, Talk), new DialogueAnimation("Ingrid", nod, End));
        Set(d.ambushLines, "Mads", new DialogueAnimation("Mads", battlecry, Start));
        Set(d.afterLines, "Ingrid", new DialogueAnimation("Ingrid", talkIngrid, Talk));
        Set(d.afterLines, "Mads", new DialogueAnimation("Mads", talkMads, Talk));
        Set(d.afterLines, "Gunnar", Then(new DialogueAnimation("Gunnar", talkGunnar2, Talk), "IdleAfterGesture"));
        Set(d.afterLines, "Ivar", new DialogueAnimation("Ivar", talkMads2, Talk), Then(new DialogueAnimation("Gunnar", nod, End, 0.1f), "IdleAfterGesture"));
        Debug.Log("[ForestIntro] Dialogue animations set on the ambush and after-battle lines.");
    }

    [MenuItem("Tools/Cutscenes/Forest Intro - Screen Shatter Setup")]
    static void ApplyShatterSetup()
    {
        Scene scene = SceneManager.GetActiveScene();
        ForestIntroDirector director = null;
        foreach (var go in scene.GetRootGameObjects())
            if (go.name == "ForestIntro" && go.activeSelf) { director = go.GetComponent<ForestIntroDirector>(); break; }
        if (director == null) { EditorUtility.DisplayDialog("Forest Intro", "No active 'ForestIntro' in the open scene.", "OK"); return; }
        Undo.RecordObject(director, "Screen shatter setup");
        SetupShatter(director);
        EditorUtility.SetDirty(director);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    /// <summary>Saves the shard materials as assets (so the build keeps their shader variants) and sets the glass sound.</summary>
    static void SetupShatter(ForestIntroDirector director)
    {
        const string dir = "Assets/Cutscenes/ForestIntro/Shatter";
        if (!AssetDatabase.IsValidFolder("Assets/Cutscenes")) AssetDatabase.CreateFolder("Assets", "Cutscenes");
        if (!AssetDatabase.IsValidFolder("Assets/Cutscenes/ForestIntro")) AssetDatabase.CreateFolder("Assets/Cutscenes", "ForestIntro");
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/Cutscenes/ForestIntro", "Shatter");
        Material Get(string name, bool transparent)
        {
            string path = dir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { AssetDatabase.CreateAsset(ScreenShatter.CreateTemplate(transparent), path); m = AssetDatabase.LoadAssetAtPath<Material>(path); }
            return m;
        }
        director.shatterIntoBattle = true;
        director.shatter.opaqueTemplate = Get("Shatter_Opaque", false);
        director.shatter.transparentTemplate = Get("Shatter_Transparent", true);
        if (director.shatter.sound == null) director.shatter.sound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/OST/Glass-breaking.mp3");
        AssetDatabase.SaveAssets();
        Debug.Log("[ForestIntro] Screen shatter: materials in " + dir + ", sound " + (director.shatter.sound != null ? director.shatter.sound.name : "NONE") + ".");
    }

    [MenuItem("Tools/Cutscenes/Forest Intro - Dead Bandits After Battle")]
    static void ApplyDeadBandits()
    {
        Scene scene = SceneManager.GetActiveScene();
        ForestIntroDirector director = null;
        foreach (var go in scene.GetRootGameObjects())
            if (go.name == "ForestIntro" && go.activeSelf) { director = go.GetComponent<ForestIntroDirector>(); break; }
        if (director == null) { EditorUtility.DisplayDialog("Forest Intro", "No active 'ForestIntro' in the open scene.", "OK"); return; }
        Undo.RecordObject(director, "Dead bandits");
        SetupDeadBandits(director);
        EditorUtility.SetDirty(director);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    /// <summary>Blood materials (the Industrial District ones) and each bandit's death clip (from its own controller).</summary>
    static void SetupDeadBandits(ForestIntroDirector director)
    {
        director.deadBanditsAfterBattle = true;
        director.bloodPoolMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Blood/BloodPool.mat");
        director.bloodSplatterMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Blood/BloodSplatter.mat");
        var log = new System.Text.StringBuilder("[ForestIntro] Dead bandits after the battle:");
        foreach (var b in director.bandits)
        {
            if (b.actor == null) continue;
            var anim = b.actor.GetComponentInChildren<Animator>(true);
            if (b.deathClip == null && anim != null) b.deathClip = DeadBody.FindDeathClip(anim);
            log.Append("\n  " + b.actor.name + ": " + (b.deathClip != null ? b.deathClip.name + (b.deathClip.isHumanMotion ? " (Humanoid)" : " (Generic)") : "NO death clip found - drag one into its Death Clip"));
        }
        if (director.bloodPoolMaterial == null) log.Append("\n  Blood material not found in Assets/Art/Blood.");
        Debug.Log(log.ToString());
    }

    /// <summary>Links each party member to its *_Intro prefab: reuses an instance already in the scene, otherwise
    /// places one (as a prefab instance, so later edits to the prefab show up) where the member stands.</summary>
    static int AttachIntroModels(ForestIntroDirector director)
    {
        Scene scene = director.gameObject.scene;
        int count = 0;
        foreach (var im in IntroModels)
        {
            PartyMember m = director.party.FirstOrDefault(x => x.actor != null && x.actor.name.StartsWith(im.name));
            if (m == null) { Debug.LogWarning("[ForestIntro] No party member named " + im.name + "."); continue; }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(im.prefab);
            if (prefab == null) { Debug.LogWarning("[ForestIntro] Intro prefab not found: " + im.prefab); continue; }

            Transform inst = m.introActor;
            if (inst == null)
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var t in root.GetComponentsInChildren<Transform>(true))
                        if (PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)
                            && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject) == im.prefab) { inst = t; break; }
                    if (inst != null) break;
                }
            if (inst == null)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                Undo.RegisterCreatedObjectUndo(go, "Intro model");
                go.name = im.name + "_Intro";
                go.transform.SetParent(m.actor.parent, false);
                inst = go.transform;
            }
            Undo.RecordObject(inst, "Intro model");
            inst.SetPositionAndRotation(m.actor.position, m.actor.rotation);
            foreach (var a in inst.GetComponentsInChildren<Animator>(true)) { a.applyRootMotion = false; a.cullingMode = AnimatorCullingMode.AlwaysAnimate; }
            m.introActor = inst;
            count++;
        }
        return count;
    }

    /// <summary>Applies the latest tweaks to the ForestIntro already in the open scene (no rebuild needed):
    /// Ivar and Mads swap places in the line, and the fog is lighter (cutscene and scene Lighting).</summary>
    [MenuItem("Tools/Cutscenes/Forest Intro - Swap Ivar & Mads, Lighter Fog")]
    static void ApplyTweaks()
    {
        Scene scene = SceneManager.GetActiveScene();
        ForestIntroDirector director = null;
        foreach (var go in scene.GetRootGameObjects())
            if (go.name == "ForestIntro" && go.activeSelf) { director = go.GetComponent<ForestIntroDirector>(); break; }
        if (director == null) { EditorUtility.DisplayDialog("Forest Intro", "No active 'ForestIntro' in the open scene.", "OK"); return; }

        Undo.RecordObject(director, "Forest Intro tweaks");
        PartyMember ivar = director.party.FirstOrDefault(m => m.actor != null && m.actor.name.StartsWith("Ivar"));
        PartyMember mads = director.party.FirstOrDefault(m => m.actor != null && m.actor.name.StartsWith("Mads"));
        if (ivar != null && mads != null)
        {
            (ivar.trail, mads.trail) = (mads.trail, ivar.trail);
            (ivar.side, mads.side) = (mads.side, ivar.side);
            Undo.RecordObject(ivar.actor, "Swap"); Undo.RecordObject(mads.actor, "Swap");
            (ivar.actor.position, mads.actor.position) = (mads.actor.position, ivar.actor.position);
            Debug.Log($"[ForestIntro] Swapped: Ivar trail {ivar.trail}, Mads trail {mads.trail}.");
        }
        else Debug.LogWarning("[ForestIntro] Ivar or Mads not found in the director's party list.");

        director.overrideFog = true;
        director.fogMode = FogMode.ExponentialSquared;
        director.fogDensity = DefaultFogDensity;
        EditorUtility.SetDirty(director);

        // the Scene view shows the same as the game
        Debug.Log($"[ForestIntro] Scene fog was: {(RenderSettings.fog ? "on" : "off")}, {RenderSettings.fogMode}, density {RenderSettings.fogDensity}. Now: ExponentialSquared {DefaultFogDensity}.");
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = DefaultFogDensity;
        EditorSceneManager.MarkSceneDirty(scene);
    }

    const string MusicPath = "Assets/OST/Ambush at Dusk.mp3";

    /// <summary>Puts the soundtrack on the ForestIntro already in the open scene and makes the black bars
    /// tall enough for the captions. Safe to run more than once.</summary>
    [MenuItem("Tools/Cutscenes/Forest Intro - Music (Ambush at Dusk) + Caption Bars")]
    static void ApplyMusic()
    {
        Scene scene = SceneManager.GetActiveScene();
        ForestIntroDirector director = null;
        foreach (var go in scene.GetRootGameObjects())
            if (go.name == "ForestIntro" && go.activeSelf) { director = go.GetComponent<ForestIntroDirector>(); break; }
        if (director == null) { EditorUtility.DisplayDialog("Forest Intro", "No active 'ForestIntro' in the open scene.", "OK"); return; }

        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(MusicPath);
        if (clip == null) { EditorUtility.DisplayDialog("Forest Intro", "Music not found: " + MusicPath, "OK"); return; }

        Undo.RecordObject(director, "Forest Intro music");
        director.music = clip;
        director.footstepClips = new[] { "footsteps-on-the-nature-trail.mp3", "footsteps-on-the-nature-trail 2.mp3" }
            .Select(n => AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/OST/Sounds/" + n)).Where(c => c != null).ToArray();
        foreach (var g in AssetDatabase.FindAssets("bush t:AudioClip", new[] { "Assets/OST" }))
        { director.bushRustle = AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(g)); break; }
        foreach (var m in director.party)
        {
            string who = m.actor != null ? m.actor.name : m.introActor != null ? m.introActor.name : "";
            if (who.StartsWith("Ivar")) m.equipSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/OST/Sounds/draw-sword.mp3");
            if (who.StartsWith("Mads")) m.equipSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/OST/Sounds/draw-sword2.mp3");
        }
        director.letterboxSize = Mathf.Max(director.letterboxSize, 0.13f);
        EditorUtility.SetDirty(director);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[ForestIntro] Music set to '{clip.name}' ({clip.length:0.0} s), starts at {director.musicStartsAt}. Letterbox {director.letterboxSize}.");
    }

    static readonly (string name, string prefab, float ahead, float startSide, float stopSide, float startAhead)[] Bandits =
    {
        ("Bandit_Left",   "Assets/Prefabs/Units/Only_Mace/Bandit_Knight_Mace.prefab",      6.0f, -9f, -2.6f,  9f),
        ("Bandit_Leader", "Assets/Prefabs/Units/Mace n Shield/Bandit_Knight_Shield.prefab", 6.5f,  0f,  0.0f, 16f),
        ("Bandit_Right",  "Assets/Prefabs/Units/Only_Mace/Bandit_Knight_Mace2.prefab",     6.0f,  9f,  2.6f,  9f),
    };

    const float PathLength = 52f;     // ~27 s of walking to the ambush (the walk dialogue lasts about that long)
    const float AmbushAt = 0.8f;

    [MenuItem("Tools/Cutscenes/Build Forest Intro")]
    static void Build()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ForestScenePath)
        {
            if (!EditorUtility.DisplayDialog("Forest Intro", "Open IntroMontainScene to build the cutscene there?", "Open", "Cancel")) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ForestScenePath, OpenSceneMode.Single);
        }

        AddToBuildSettings(ChapelScenePath);
        AddToBuildSettings(ForestScenePath);

        foreach (var go in scene.GetRootGameObjects())
            if (go.name == "ForestIntro") { Undo.RegisterFullObjectHierarchyUndo(go, "Old Forest Intro"); go.name = "ForestIntro (old)"; go.SetActive(false); }

        // ---- layout from the terrain: the path goes north (+Z, toward the city), starting south of the terrain centre
        Terrain terrain = Terrain.activeTerrain;
        Vector3 tPos = terrain != null ? terrain.transform.position : Vector3.zero;
        Vector3 tSize = terrain != null ? terrain.terrainData.size : new Vector3(200, 0, 200);
        Vector3 center = tPos + new Vector3(tSize.x * 0.5f, 0, tSize.z * 0.5f);
        Vector3 start = center + new Vector3(0, 0, -PathLength * 0.6f);
        Vector3 fwd = Vector3.forward, right = Vector3.right;

        var root = new GameObject("ForestIntro");
        SceneManager.MoveGameObjectToScene(root, scene);
        Undo.RegisterCreatedObjectUndo(root, "Forest Intro");
        var director = root.AddComponent<ForestIntroDirector>();

        // path: gentle S-curve, 6 points
        var path = Child(root.transform, "Path");
        float[] sway = { 0f, 3.5f, -2.5f, 2.5f, -1.5f, 0f };
        for (int i = 0; i < sway.Length; i++)
        {
            float d = PathLength * i / (sway.Length - 1);
            Child(path, "P" + i).position = Ground(start + fwd * d + right * sway[i]);
        }
        director.pathRoot = path;
        director.ambushStopAt = AmbushAt;

        Vector3 ambush = Ground(start + fwd * PathLength * AmbushAt);

        // party
        var partyRoot = Child(root.transform, "Party");
        foreach (var p in Party)
        {
            var actor = VisualCopy(p.prefab, p.name, partyRoot);
            if (actor == null) continue;
            actor.position = Ground(start - fwd * p.trail + right * p.side);
            actor.rotation = Quaternion.LookRotation(fwd);
            director.party.Add(new PartyMember { actor = actor, trail = p.trail, side = p.side });
        }
        AttachIntroModels(director);
        SetupDeadBandits(director);
        SetupShatter(director);
        SetupLogo(director);

        // bandits: start in the woods at the sides, walk out onto the path in front of the party
        var banditRoot = Child(root.transform, "Bandits");
        var marks = Child(root.transform, "BanditStopPoints");
        foreach (var b in Bandits)
        {
            var actor = VisualCopy(b.prefab, b.name, banditRoot);
            if (actor == null) continue;
            actor.position = Ground(ambush + fwd * b.startAhead + right * b.startSide);
            var stop = Child(marks, b.name + "_Stop");
            stop.position = Ground(ambush + fwd * b.ahead + right * b.stopSide);
            actor.rotation = Quaternion.LookRotation(Flat(stop.position - actor.position, -fwd));
            director.bandits.Add(new BanditEntry { actor = actor, stopPoint = stop });
        }

        // where the light copy of Kirkestrand goes (CityVistaBuilder snaps to it): far ahead, down in the valley
        var anchor = Child(root.transform, "CityVistaAnchor");
        anchor.position = ambush + fwd * 650f + Vector3.down * 60f;

        // camera shots
        var shots = Child(root.transform, "CameraShots");
        Vector3 mid = (ambush + Ground(ambush + fwd * 6f)) * 0.5f;
        director.ambushShot = Shot(shots, "AmbushShot", mid + right * 8.5f + Vector3.up * 2.2f - fwd * 1.5f, mid + Vector3.up * 1.2f);
        director.afterShot = Shot(shots, "AfterShot", ambush + fwd * 4.8f + right * 1.0f + Vector3.up * 1.7f, ambush + Vector3.up * 1.3f);
        director.aerialShot = Shot(shots, "AerialShot", ambush + Vector3.up * 75f + fwd * 40f, anchor.position + Vector3.up * 40f);

        // camera + things to turn off
        director.cam = Camera.main;
        if (director.cam == null) director.cam = Object.FindAnyObjectByType<Camera>();
        foreach (var go in scene.GetRootGameObjects())
            if (go.name == "FreeCamera" && (director.cam == null || go != director.cam.gameObject)) director.disableDuringCutscene.Add(go);

        // fonts
        director.textFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Fonts/EBGaramond-VariableFont_wght SDF.asset");
        director.titleFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Fonts/IMFellEnglishSC-Regular SDF.asset");
        director.music = AssetDatabase.LoadAssetAtPath<AudioClip>(MusicPath);

        FillDialogue(director);
        SetupDialogueAnimations(director);

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root;
        Debug.Log("[ForestIntro] Built. Move the Path points / CameraShots / Bandits as you like, then build the city: Tools > Cutscenes > City Vista Builder. Save the scene.");
    }

    // ---------------------------------------------------------------- dialogue (EN / PT, editable in the Inspector)

    static void FillDialogue(ForestIntroDirector d)
    {
        d.walkLines = new List<CutsceneLine>
        {
            new CutsceneLine("Mads", "Mads", "Keep the pace. The mountain road is no place to be when the light goes.", "Mantenham o passo. A estrada da montanha não é lugar para se estar quando a luz some."),
            new CutsceneLine("Ingrid", "Ingrid", "There it is. Kirkestrand.", "Lá está. Kirkestrand."),
            new CutsceneLine("Gunnar", "Gunnar", "Smoke, bells and cathedral spires. You can smell the coin from up here.", "Fumaça, sinos e torres de catedral. Dá pra sentir o cheiro de moeda daqui de cima."),
            new CutsceneLine("Ivar", "Ivar", "We'll be inside the walls by nightfall. Stay sharp until then.", "Estaremos dentro das muralhas ao anoitecer. Fiquem atentos até lá."),
            new CutsceneLine("Mads", "Mads", "These woods are too quiet. I don't like it.", "Essa mata está quieta demais. Não gosto disso."),
        };
        d.ambushLines = new List<CutsceneLine>
        {
            new CutsceneLine("Bandit Leader", "Líder dos Bandidos", "That's far enough. Purses and weapons on the ground, and nobody bleeds.", "Já chega. Bolsas e armas no chão, e ninguém sangra."),
            new CutsceneLine("Gunnar", "Gunnar", "Funny. I was about to say the same thing.", "Engraçado. Eu ia dizer a mesma coisa."),
            new CutsceneLine("Ivar", "Ivar", "Ingrid, take the trees. Mads, with me.", "Ingrid, pras árvores. Mads, comigo."),
            new CutsceneLine("Mads", "Mads", "Finally, something to do.", "Finalmente, algo pra fazer."),
        };
        d.afterLines = new List<CutsceneLine>
        {
            new CutsceneLine("Ingrid", "Ingrid", "They won't rob anyone else on this road.", "Eles não vão roubar mais ninguém nesta estrada."),
            new CutsceneLine("Mads", "Mads", "Bandits this close to the city walls... the Watch has grown lazy.", "Bandidos tão perto das muralhas... a Guarda anda preguiçosa."),
            new CutsceneLine("Gunnar", "Gunnar", "Or someone is paying it to look the other way.", "Ou alguém está pagando pra ela olhar para o outro lado."),
            new CutsceneLine("Ivar", "Ivar", "Then we'll find out who. Come on. Kirkestrand is waiting.", "Então vamos descobrir quem. Vamos. Kirkestrand nos espera."),
        };
    }

    // ---------------------------------------------------------------- helpers

    /// <summary>A copy of a battle prefab that only shows the model and plays its animations (game scripts, colliders and physics removed).</summary>
    static Transform VisualCopy(string prefabPath, string name, Transform parent)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null) { Debug.LogWarning("[ForestIntro] Prefab not found: " + prefabPath); return null; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.gameObject.scene);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        go.name = name;
        go.transform.SetParent(parent, true);
        go.SetActive(true);

        foreach (var t in go.GetComponentsInChildren<Transform>(true)) GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
        for (int pass = 0; pass < 6; pass++)
        {
            bool left = false;
            foreach (var c in go.GetComponentsInChildren<Component>(true))
            {
                if (c == null || c is Transform || c is Animator || c is Renderer || c is MeshFilter) continue;
                bool remove = c is MonoBehaviour || c is Collider || c is Rigidbody || c is CharacterController
                              || c is Joint || c.GetType().Name == "NavMeshAgent" || c is AudioSource;
                if (!remove) continue;
                if (!CanRemove(c)) { left = true; continue; }
                Object.DestroyImmediate(c);
            }
            if (!left) break;
        }
        foreach (var a in go.GetComponentsInChildren<Animator>(true)) { a.applyRootMotion = false; a.cullingMode = AnimatorCullingMode.AlwaysAnimate; }
        return go.transform;
    }

    static bool CanRemove(Component c)
    {
        // a component that another one needs ([RequireComponent]) is removed on a later pass
        foreach (var other in c.GetComponents<Component>())
        {
            if (other == null || other == c) continue;
            foreach (RequireComponent rc in other.GetType().GetCustomAttributes(typeof(RequireComponent), true))
                if ((rc.m_Type0 != null && rc.m_Type0.IsInstanceOfType(c)) || (rc.m_Type1 != null && rc.m_Type1.IsInstanceOfType(c)) || (rc.m_Type2 != null && rc.m_Type2.IsInstanceOfType(c)))
                    return false;
        }
        return true;
    }

    static Transform Child(Transform parent, string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    static Transform Shot(Transform parent, string name, Vector3 pos, Vector3 lookAt)
    {
        var t = Child(parent, name);
        t.position = pos;
        t.rotation = Quaternion.LookRotation(lookAt - pos, Vector3.up);
        return t;
    }

    static Vector3 Ground(Vector3 p)
    {
        Terrain t = Terrain.activeTerrain;
        if (t != null) p.y = t.SampleHeight(p) + t.transform.position.y;
        return p;
    }

    static Vector3 Flat(Vector3 v, Vector3 fallback) { v.y = 0f; return v.sqrMagnitude > 0.0001f ? v.normalized : fallback; }

    static void AddToBuildSettings(string path)
    {
        var list = EditorBuildSettings.scenes.ToList();
        if (list.Any(s => s.path == path)) return;
        list.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = list.ToArray();
        Debug.Log("[ForestIntro] Added to Build Settings: " + path);
    }
}
