using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tools/SRPG/UI/Restyle Info Banners: the quest toast ("NEW QUEST / A Day of Rest") and the tips ("TIP / Press [Tab]
/// to open the menu") in the banner look: a dark band that fades out at both sides, the gold header between hairlines
/// and diamonds (they follow the header's width - HeaderOrnaments), the text, and a gold underline fading at the ends.
/// Edits the two prefabs in place (same part names, so the scripts keep working); the old straight lines are only
/// switched off. Run again = nothing (already styled).
/// </summary>
public static class InfoBannerStyler
{
    const string Art = "Assets/Art/UI/InfoBanner/";
    static readonly string[] Prefabs = { "Assets/Resources/UI/Quests/QuestToast.prefab", "Assets/Resources/UI/Hints/MenuHint.prefab" };
    static readonly Color Gold = new Color(0.86f, 0.70f, 0.38f, 1f);

    [MenuItem("Tools/SRPG/UI/Restyle Info Banners (quest toast, tips)")]
    public static void Restyle()
    {
        PrepareArt();
        foreach (string path in Prefabs)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var panel = root.transform.Find("Panel") as RectTransform;
                var header = root.transform.Find("Panel/Header") as RectTransform;
                var text = root.transform.Find("Panel/Text") as RectTransform;
                if (panel == null || header == null || text == null) { Debug.LogWarning("[InfoBanner] " + path + ": Panel/Header/Text not found, skipped."); continue; }
                if (panel.Find("Underline") != null) { Debug.Log("[InfoBanner] " + path + ": already styled."); continue; }

                panel.sizeDelta = new Vector2(940f, 124f);
                var bg = panel.GetComponent<Image>();
                if (bg != null) { bg.sprite = Load("InfoBanner_BandCenter"); bg.type = Image.Type.Simple; bg.color = new Color(1f, 1f, 1f, 0.95f); }
                foreach (string old in new[] { "TopLine", "BottomLine" })
                {
                    var t = panel.Find(old);
                    if (t != null) t.gameObject.SetActive(false);
                }

                header.anchorMin = new Vector2(0.05f, 0.62f); header.anchorMax = new Vector2(0.95f, 0.92f);
                header.offsetMin = header.offsetMax = Vector2.zero;
                text.anchorMin = new Vector2(0.06f, 0.2f); text.anchorMax = new Vector2(0.94f, 0.64f);
                text.offsetMin = text.offsetMax = Vector2.zero;

                // gold underline under the text, fading at both ends
                var under = Img("Underline", panel, Load("InfoBanner_Line"), Gold);
                under.anchorMin = new Vector2(0.18f, 0.13f); under.anchorMax = new Vector2(0.82f, 0.13f);
                under.sizeDelta = new Vector2(0f, 4f); under.anchoredPosition = Vector2.zero;

                // ---<> HEADER <>---
                var orn = header.gameObject.GetComponent<HeaderOrnaments>() ?? header.gameObject.AddComponent<HeaderOrnaments>();
                orn.leftLine = Img("HeaderLineLeft", panel, Load("InfoBanner_LineFade"), Gold);
                orn.rightLine = Img("HeaderLineRight", panel, Load("InfoBanner_LineFade"), Gold);
                orn.rightLine.localScale = new Vector3(-1f, 1f, 1f);
                orn.leftDiamond = Img("HeaderDiamondLeft", panel, Load("InfoBanner_Diamond"), Color.white);
                orn.rightDiamond = Img("HeaderDiamondRight", panel, Load("InfoBanner_Diamond"), Color.white);
                foreach (var r in new[] { orn.leftLine, orn.rightLine }) r.sizeDelta = new Vector2(110f, 4f);
                foreach (var r in new[] { orn.leftDiamond, orn.rightDiamond }) r.sizeDelta = new Vector2(12f, 12f);
                orn.gap = 16f; orn.lineLength = 110f;

                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log("[InfoBanner] " + path + " restyled.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }

    static void PrepareArt()
    {
        foreach (string n in new[] { "InfoBanner_BandCenter", "InfoBanner_Line", "InfoBanner_LineFade", "InfoBanner_Diamond" })
        {
            string p = Art + n + ".png";
            AssetDatabase.ImportAsset(p);
            var imp = AssetImporter.GetAtPath(p) as TextureImporter;
            if (imp == null || imp.textureType == TextureImporterType.Sprite) continue;
            imp.textureType = TextureImporterType.Sprite; imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true; imp.mipmapEnabled = false; imp.wrapMode = TextureWrapMode.Clamp;
            imp.SaveAndReimport();
        }
    }

    static Sprite Load(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(Art + name + ".png");

    static RectTransform Img(string name, RectTransform parent, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        var img = go.AddComponent<Image>();
        img.sprite = sprite; img.color = color; img.raycastTarget = false;
        return rt;
    }
}
