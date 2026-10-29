using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Animations inside an FBX are read-only. This window copies them out into
// normal .anim files you can edit (add Animation Events, change curves...).
//
//  1. Extract: for every model (FBX) in the list, every clip becomes
//     <Output Folder>/<ModelName>_<ClipName>.anim - all in ONE folder.
//     Existing files are NEVER overwritten - they are skipped.
//  2. (Optional) Replace in Controllers: swaps the FBX clips used by the
//     Animator Controllers you list for the extracted copies.
public class AnimationExtractorWindow : EditorWindow
{
    [SerializeField] private List<Object> sources = new List<Object>();
    [SerializeField] private List<AnimatorController> controllers = new List<AnimatorController>();
    [SerializeField] private string outputFolder = "Assets/Animation/Editable";

    // Keeps clips from different models apart when they share a name
    // (every model has an "Idle"). Turn off only if the names are already unique.
    [SerializeField] private bool prefixWithModelName = true;

    private Vector2 scroll;
    private string lastReport = "";

    [MenuItem("SRPG/Animation/Extract Editable Clips")]
    public static void Open()
    {
        GetWindow<AnimationExtractorWindow>("Extract Animations");
    }

    // Right-click an FBX (or a folder) in the Project window.
    [MenuItem("Assets/SRPG/Extract Editable Animations")]
    private static void OpenFromSelection()
    {
        AnimationExtractorWindow w = GetWindow<AnimationExtractorWindow>("Extract Animations");
        foreach (Object o in Selection.objects)
            if (o != null && !w.sources.Contains(o)) w.sources.Add(o);
    }

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.HelpBox(
            "Drag FBX models (or folders that contain them) here. Each animation clip is copied to an " +
            "editable .anim file. Existing files are never overwritten.", MessageType.Info);

        DrawDropList("Models / Folders", sources, o => o != null, "Drop FBX models or folders here");

        EditorGUILayout.Space();
        outputFolder = EditorGUILayout.TextField("Output Folder", outputFolder);
        prefixWithModelName = EditorGUILayout.Toggle(
            new GUIContent("Prefix With Model Name", "ON: Gunnar_Idle.anim. OFF: Idle.anim (a name already taken is skipped)."),
            prefixWithModelName);

        EditorGUILayout.Space();
        GUI.enabled = sources.Any(s => s != null);
        if (GUILayout.Button("1) Extract Editable Clips", GUILayout.Height(28)))
            Extract();
        GUI.enabled = true;

        EditorGUILayout.Space(12);
        EditorGUILayout.LabelField("Optional", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Animator Controllers listed below get their FBX clips replaced by the extracted copies " +
            "(same model name + clip name). This edits those controller assets.", MessageType.None);
        DrawControllerList();

        GUI.enabled = controllers.Any(c => c != null);
        if (GUILayout.Button("2) Replace Clips in Controllers", GUILayout.Height(24)))
        {
            if (EditorUtility.DisplayDialog("Replace clips in controllers",
                    "This changes the listed Animator Controllers to use the extracted .anim copies.\nContinue?",
                    "Replace", "Cancel"))
                ReplaceInControllers();
        }
        GUI.enabled = true;

        if (!string.IsNullOrEmpty(lastReport))
        {
            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(lastReport, MessageType.None);
        }

        EditorGUILayout.EndScrollView();
    }

    // ------------------------------------------------------------------
    // Drag & drop lists
    // ------------------------------------------------------------------

    // Generic list of assets with a drop box, per-item remove and clear.
    private void DrawDropList(string title, List<Object> list, System.Func<Object, bool> accept, string hint)
    {
        EditorGUILayout.LabelField(title, EditorStyles.boldLabel);

        for (int i = 0; i < list.Count; i++)
        {
            EditorGUILayout.BeginHorizontal();
            list[i] = EditorGUILayout.ObjectField(list[i], typeof(Object), false);
            if (GUILayout.Button("X", GUILayout.Width(22)))
            {
                list.RemoveAt(i);
                i--;
            }
            EditorGUILayout.EndHorizontal();
        }

        Rect drop = GUILayoutUtility.GetRect(0, 38, GUILayout.ExpandWidth(true));
        GUI.Box(drop, hint, EditorStyles.helpBox);

        foreach (Object dropped in HandleDrop(drop))
            if (accept(dropped) && !list.Contains(dropped)) list.Add(dropped);

        if (list.Count > 0 && GUILayout.Button("Clear list", GUILayout.Width(90)))
            list.Clear();
    }

    private void DrawControllerList()
    {
        for (int i = 0; i < controllers.Count; i++)
        {
            EditorGUILayout.BeginHorizontal();
            controllers[i] = (AnimatorController)EditorGUILayout.ObjectField(controllers[i], typeof(AnimatorController), false);
            if (GUILayout.Button("X", GUILayout.Width(22)))
            {
                controllers.RemoveAt(i);
                i--;
            }
            EditorGUILayout.EndHorizontal();
        }

        Rect drop = GUILayoutUtility.GetRect(0, 38, GUILayout.ExpandWidth(true));
        GUI.Box(drop, "Drop Animator Controllers (or a folder with them) here", EditorStyles.helpBox);

        foreach (Object dropped in HandleDrop(drop))
        {
            string path = AssetDatabase.GetAssetPath(dropped);

            if (dropped is AnimatorController c)
            {
                if (!controllers.Contains(c)) controllers.Add(c);
            }
            else if (!string.IsNullOrEmpty(path) && AssetDatabase.IsValidFolder(path))
            {
                foreach (string guid in AssetDatabase.FindAssets("t:AnimatorController", new[] { path }))
                {
                    var found = AssetDatabase.LoadAssetAtPath<AnimatorController>(AssetDatabase.GUIDToAssetPath(guid));
                    if (found != null && !controllers.Contains(found)) controllers.Add(found);
                }
            }
        }

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Add selected in Project"))
        {
            foreach (Object o in Selection.objects)
                if (o is AnimatorController c && !controllers.Contains(c)) controllers.Add(c);
        }
        if (controllers.Count > 0 && GUILayout.Button("Clear list", GUILayout.Width(90)))
            controllers.Clear();
        EditorGUILayout.EndHorizontal();
    }

    // Returns the dragged objects once they are dropped inside `area`.
    private static Object[] HandleDrop(Rect area)
    {
        Event e = Event.current;
        if (!area.Contains(e.mousePosition))
            return new Object[0];

        if (e.type == EventType.DragUpdated)
        {
            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            e.Use();
        }
        else if (e.type == EventType.DragPerform)
        {
            DragAndDrop.AcceptDrag();
            e.Use();
            return DragAndDrop.objectReferences;
        }

        return new Object[0];
    }

    // ------------------------------------------------------------------
    // Extract
    // ------------------------------------------------------------------

    private void Extract()
    {
        List<string> modelPaths = CollectModelPaths();
        if (modelPaths.Count == 0)
        {
            lastReport = "No models (FBX) found in the list.";
            return;
        }

        EnsureFolder(outputFolder);

        int created = 0, skipped = 0;
        var lines = new List<string>();

        foreach (string modelPath in modelPaths)
        {
            string modelName = Path.GetFileNameWithoutExtension(modelPath);

            List<AnimationClip> clips = LoadClips(modelPath);
            if (clips.Count == 0) { lines.Add($"{modelName}: no animation clips."); continue; }

            foreach (AnimationClip clip in clips)
            {
                string dest = ClipPath(modelName, clip.name);

                if (File.Exists(dest))
                {
                    skipped++;
                    continue;
                }

                AnimationClip copy = new AnimationClip();
                EditorUtility.CopySerialized(clip, copy);
                copy.name = clip.name;
                AssetDatabase.CreateAsset(copy, dest);
                created++;
            }

            lines.Add($"{modelName}: {clips.Count} clip(s)");
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        lastReport = $"Created {created} clip(s), skipped {skipped} that already existed.\n" + string.Join("\n", lines);
        Debug.Log("[AnimationExtractor] " + lastReport);
    }

    private List<string> CollectModelPaths()
    {
        var result = new List<string>();

        foreach (Object o in sources)
        {
            if (o == null) continue;
            string path = AssetDatabase.GetAssetPath(o);
            if (string.IsNullOrEmpty(path)) continue;

            if (AssetDatabase.IsValidFolder(path))
            {
                foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { path }))
                    result.Add(AssetDatabase.GUIDToAssetPath(guid));
            }
            else if (AssetImporter.GetAtPath(path) is ModelImporter)
            {
                result.Add(path);
            }
        }

        return result.Distinct().ToList();
    }

    private static List<AnimationClip> LoadClips(string modelPath)
    {
        return AssetDatabase.LoadAllAssetsAtPath(modelPath)
                            .OfType<AnimationClip>()
                            .Where(c => !c.name.StartsWith("__preview__"))
                            .ToList();
    }

    // ------------------------------------------------------------------
    // Replace in controllers
    // ------------------------------------------------------------------

    private void ReplaceInControllers()
    {
        int replaced = 0, missing = 0;

        foreach (AnimatorController controller in controllers)
        {
            if (controller == null) continue;

            Undo.RecordObject(controller, "Replace animation clips");
            foreach (AnimatorControllerLayer layer in controller.layers)
                ReplaceInStateMachine(layer.stateMachine, ref replaced, ref missing);

            EditorUtility.SetDirty(controller);
        }

        AssetDatabase.SaveAssets();
        lastReport = $"Replaced {replaced} clip reference(s). {missing} FBX clip(s) had no extracted copy yet (run step 1 first).";
        Debug.Log("[AnimationExtractor] " + lastReport);
    }

    private void ReplaceInStateMachine(AnimatorStateMachine sm, ref int replaced, ref int missing)
    {
        foreach (ChildAnimatorState child in sm.states)
        {
            Motion newMotion = ReplaceMotion(child.state.motion, ref replaced, ref missing);
            if (newMotion != child.state.motion)
                child.state.motion = newMotion;
        }

        foreach (ChildAnimatorStateMachine sub in sm.stateMachines)
            ReplaceInStateMachine(sub.stateMachine, ref replaced, ref missing);
    }

    private Motion ReplaceMotion(Motion motion, ref int replaced, ref int missing)
    {
        if (motion is AnimationClip clip)
        {
            string path = AssetDatabase.GetAssetPath(clip);
            if (!(AssetImporter.GetAtPath(path) is ModelImporter)) return motion; // already an .anim

            string modelName = Path.GetFileNameWithoutExtension(path);
            string dest = ClipPath(modelName, clip.name);
            AnimationClip extracted = AssetDatabase.LoadAssetAtPath<AnimationClip>(dest);

            if (extracted == null) { missing++; return motion; }

            replaced++;
            return extracted;
        }

        if (motion is BlendTree tree)
        {
            ChildMotion[] children = tree.children;
            for (int i = 0; i < children.Length; i++)
                children[i].motion = ReplaceMotion(children[i].motion, ref replaced, ref missing);
            tree.children = children;
        }

        return motion;
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------

    // Single folder: <Output Folder>/<Model>_<Clip>.anim (prefix optional).
    private string ClipPath(string modelName, string clipName)
    {
        string file = prefixWithModelName
            ? Sanitize(modelName) + "_" + Sanitize(clipName)
            : Sanitize(clipName);
        return outputFolder + "/" + file + ".anim";
    }

    private static string Sanitize(string name)
    {
        foreach (char c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        return name.Trim();
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;

        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }
}
