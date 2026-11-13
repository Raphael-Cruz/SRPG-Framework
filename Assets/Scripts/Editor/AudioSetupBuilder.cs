using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

/// <summary>
/// Tools > Audio > Build Audio Setup
///  1. Assets/Resources/Audio/GameMixer.mixer: Master > Music, SFX, Ambience, Voice, each volume exposed as
///     MasterVolume / MusicVolume / SFXVolume / AmbienceVolume / VoiceVolume (the Settings sliders drive them).
///  2. Assets/Resources/Audio/MusicManager.prefab: a copy of Kirkestrand's Managers/MusicManager (same playlist), routed
///     to the Music group. The AudioManager creates it at game start, so the music works in EVERY scene.
/// Kirkestrand is opened additively only to copy the MusicManager; it is closed without saving. Nothing is deleted.
/// Unity has no public API to build a mixer: the editor's own AudioMixerController is used through reflection.
/// </summary>
public static class AudioSetupBuilder
{
    const string Dir = "Assets/Resources/Audio";
    const string MixerPath = Dir + "/GameMixer.mixer";
    const string MusicPrefabPath = Dir + "/MusicManager.prefab";
    static readonly string[] Groups = { "Music", "SFX", "Ambience", "Voice" };

    [MenuItem("Tools/Audio/Build Audio Setup")]
    public static void Build()
    {
        System.IO.Directory.CreateDirectory(Dir);
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
        if (mixer == null) mixer = CreateMixer();
        if (mixer == null) return;
        BuildMusicPrefab(mixer);
        AssetDatabase.SaveAssets();
        Debug.Log("[Audio] Mixer and MusicManager prefab ready in " + Dir);
    }

    static AudioMixer CreateMixer()
    {
        var asm = typeof(EditorWindow).Assembly;
        var ctrlType = asm.GetType("UnityEditor.Audio.AudioMixerController");
        var groupType = asm.GetType("UnityEditor.Audio.AudioMixerGroupController");
        var pathType = asm.GetType("UnityEditor.Audio.AudioGroupParameterPath");
        var exposedType = asm.GetType("UnityEditor.Audio.ExposedAudioParameter");
        if (ctrlType == null || groupType == null) { Debug.LogError("[Audio] This Unity version has no AudioMixerController: create the mixer by hand."); return null; }

        var create = ctrlType.GetMethod("CreateMixerControllerAtPath", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        var ctrl = create.Invoke(null, new object[] { MixerPath });
        AssetDatabase.Refresh();
        var master = ctrlType.GetProperty("masterGroup").GetValue(ctrl);

        var createGroup = ctrlType.GetMethod("CreateNewGroup", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        var addChild = ctrlType.GetMethod("AddChildToParent", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        var addExposed = ctrlType.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).First(m => m.Name == "AddExposedParameter");
        var getVolGuid = groupType.GetMethod("GetGUIDForVolume", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        // each exposed parameter is named after the group whose volume it drives. NEVER by creation order: the
        // controller does not keep that order (that once crossed them: "SFXVolume" was moving the Music group).
        var volumeOwner = new System.Collections.Generic.Dictionary<string, string>();
        void Expose(object group, string groupName)
        {
            var guid = getVolGuid.Invoke(group, null);
            volumeOwner[guid.ToString()] = groupName;
            var p = Activator.CreateInstance(pathType, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { group, guid }, null);
            addExposed.Invoke(ctrl, new[] { p });
        }

        Expose(master, "Master");
        foreach (var g in Groups)
        {
            var grp = createGroup.Invoke(ctrl, new object[] { g, false });
            addChild.Invoke(ctrl, new[] { grp, master });
            Expose(grp, g);
        }

        var prop = ctrlType.GetProperty("exposedParameters");
        var arr = (Array)prop.GetValue(ctrl);
        var nameField = exposedType.GetField("name");
        var guidField = exposedType.GetField("guid");
        for (int i = 0; i < arr.Length; i++)
        {
            var e = arr.GetValue(i);
            if (!volumeOwner.TryGetValue(guidField.GetValue(e).ToString(), out string owner)) continue;
            nameField.SetValue(e, owner + "Volume");
            arr.SetValue(e, i);
        }
        prop.SetValue(ctrl, arr);
        EditorUtility.SetDirty((UnityEngine.Object)ctrl);
        AssetDatabase.SaveAssets();
        return AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
    }

    static void BuildMusicPrefab(AudioMixer mixer)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(MusicPrefabPath) != null) { Debug.Log("[Audio] MusicManager prefab already exists."); return; }
        const string kirk = "Assets/Scenes/Kirkestrand.unity";
        var sc = EditorSceneManager.GetSceneByPath(kirk);
        bool opened = false;
        if (!sc.isLoaded) { sc = EditorSceneManager.OpenScene(kirk, OpenSceneMode.Additive); opened = true; }
        MusicManager src = null;
        foreach (var r in sc.GetRootGameObjects()) { src = r.GetComponentInChildren<MusicManager>(true); if (src != null) break; }

        GameObject go;
        if (src != null)
        {
            go = UnityEngine.Object.Instantiate(src.gameObject);
            go.name = "MusicManager";
            SceneManager.MoveGameObjectToScene(go, SceneManager.GetActiveScene());
            go.transform.SetParent(null, false);
        }
        else
        {
            go = new GameObject("MusicManager");
            var mm = go.AddComponent<MusicManager>();
            mm.audioSource = go.AddComponent<AudioSource>();
            mm.playlist = new System.Collections.Generic.List<MusicManager.SceneTrack>();
        }
        var m = go.GetComponent<MusicManager>();
        if (m.audioSource == null) m.audioSource = go.GetComponent<AudioSource>() ?? go.AddComponent<AudioSource>();
        m.audioSource.playOnAwake = false; m.audioSource.loop = true; m.audioSource.spatialBlend = 0f;
        var music = mixer.FindMatchingGroups("Music").FirstOrDefault();
        if (music != null) m.audioSource.outputAudioMixerGroup = music;
        PrefabUtility.SaveAsPrefabAsset(go, MusicPrefabPath);
        UnityEngine.Object.DestroyImmediate(go);
        if (opened) EditorSceneManager.CloseScene(sc, true);
    }
}
