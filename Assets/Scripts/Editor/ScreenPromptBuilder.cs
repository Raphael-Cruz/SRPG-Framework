using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// SRPG/UI/Build Screen Prompt: makes Resources/UI/Prompts/ScreenPrompt, the screen overlay every InteractPrompt (rest,
/// diary, plan, doors...) shows in play (see ScreenPromptFollow). Made from the world prompt prefab's own parts (Plate,
/// DPadGlow, DPad, DPad/Key, Label) inside a "Prompt" box at half size - the same look as the key items' TAKE prompt.
/// Never replaces a ScreenPrompt that already exists (it is yours to edit) unless you use Rebuild.
/// </summary>
public static class ScreenPromptBuilder
{
    const string Src = "Assets/Resources/UI/WarRoom/InteractPrompt.prefab";
    const string Dst = "Assets/Resources/UI/Prompts/ScreenPrompt.prefab";

    [MenuItem("SRPG/UI/Build Screen Prompt")]
    public static void BuildMenu() { Debug.Log("[ScreenPrompt] " + Build(false)); }
    [MenuItem("SRPG/UI/Build Screen Prompt (Rebuild, replaces edits)")]
    public static void RebuildMenu() { if (EditorUtility.DisplayDialog("Screen Prompt", "Replace the ScreenPrompt prefab (your edits to it are lost)?", "Replace", "Cancel")) Debug.Log("[ScreenPrompt] " + Build(true)); }

    public static string Build(bool rebuild)
    {
        if (File.Exists(Dst) && !rebuild) return "ScreenPrompt already there (kept)";
        if (!AssetDatabase.IsValidFolder("Assets/Resources/UI/Prompts")) AssetDatabase.CreateFolder("Assets/Resources/UI", "Prompts");
        var src = PrefabUtility.LoadPrefabContents(Src);
        var root = new GameObject("ScreenPrompt", typeof(RectTransform));
        try
        {
            root.layer = 5;
            var canvas = root.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 30300;
            var scaler = root.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight = 1f;   // ultrawide: by height
            var group = root.AddComponent<CanvasGroup>(); group.blocksRaycasts = false; group.interactable = false; group.alpha = 1f;   // visible in the prefab editor
            root.AddComponent<ScreenPromptFollow>();

            var box = new GameObject("Prompt", typeof(RectTransform), typeof(CanvasGroup)).transform as RectTransform;
            box.SetParent(root.transform, false); box.gameObject.layer = 5;
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0.5f);
            box.sizeDelta = new Vector2(640f, 140f); box.localScale = new Vector3(0.5f, 0.5f, 1f); box.anchoredPosition = Vector2.zero;
            box.GetComponent<CanvasGroup>().blocksRaycasts = false;
            foreach (Transform c in src.transform.Find("Canvas").Cast<Transform>().ToArray())
            {
                c.SetParent(box, false);
                foreach (Transform g in c.GetComponentsInChildren<Transform>(true)) g.gameObject.layer = 5;
            }
            var glow = box.Find("DPadGlow")?.GetComponent<Image>();
            if (glow != null) { var col = glow.color; col.a = 0.6f; glow.color = col; }   // seen while editing; the game drives it
            foreach (var gr in root.GetComponentsInChildren<Graphic>(true)) gr.raycastTarget = false;
            PrefabUtility.SaveAsPrefabAsset(root, Dst);
        }
        finally { Object.DestroyImmediate(root); PrefabUtility.UnloadPrefabContents(src); }
        return "ScreenPrompt built";
    }
}
