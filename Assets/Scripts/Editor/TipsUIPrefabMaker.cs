using UnityEditor;
using UnityEngine;

/// <summary>Tools > Tips > Create Tips UI Prefab: makes Resources/UI/Tips/TipsUI.prefab with the default layout.
/// It never replaces an existing prefab (rename or move the old one first to make a fresh copy).</summary>
public static class TipsUIPrefabMaker
{
    const string PrefabPath = "Assets/Resources/UI/Tips/TipsUI.prefab";

    [MenuItem("Tools/Tips/Create Tips UI Prefab")]
    public static void Create()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
        {
            EditorUtility.DisplayDialog("Tips UI", "The prefab already exists:\n" + PrefabPath + "\n\nNothing was changed.", "OK");
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            return;
        }
        var s = TipsSettings.Load();
        if (s == null) { EditorUtility.DisplayDialog("Tips UI", "Resources/UI/Tips/TipsSettings is missing.", "OK"); return; }

        var dot = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/UI/Tips/TipDot.png");
        var root = TipsUI.BuildHierarchy(s, dot);

        // preview content, so the prefab shows a real tip while you edit it (replaced at runtime)
        var sample = AssetDatabase.LoadAssetAtPath<TipData>("Assets/Data/Tips/Tip_BattleBasics.asset");
        if (sample != null && sample.pages.Count > 0)
        {
            var p = sample.pages[0];
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Picture" && p.image != null)
                {
                    t.GetComponent<UnityEngine.UI.Image>().sprite = p.image;
                    t.GetComponent<UnityEngine.UI.AspectRatioFitter>().aspectRatio = p.image.rect.width / p.image.rect.height;
                }
                if (t.name == "Title") t.GetComponent<TMPro.TMP_Text>().text = p.title.en;
                if (t.name == "Body") t.GetComponent<TMPro.TMP_Text>().text = p.bodyEn;
            }
        }

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        Selection.activeObject = prefab;
        Debug.Log("[TipsUI] Prefab created: " + PrefabPath);
    }
}
