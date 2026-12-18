using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 2026-12-17 build fixes:
///  - SRPG/UI/Build Auto Save Indicator: Resources/UI/AutoSave/AutoSaveIndicator.prefab (bottom-right forge
///    medallion, made from Assets/Art/UI/AutoSave). Never overwrites an existing prefab (Rebuild asks first).
///  - SRPG/Key Items/Blacksmith Quest Items: the quest item 'The Blacksmith's Shipment' (KeyItemData, given when the
///    battle is won and taken when it is delivered) and the reward 'Favor of the Forge' (the old Blacksmith's Writ,
///    renamed in the item database with formerName so old saves keep it) in the quest's rewards; the blacksmith's
///    line changed to hand over a sealed document.
/// </summary>
public static class ForgeQuestItemsBuilder
{
    const string IndicatorPath = "Assets/Resources/UI/AutoSave/AutoSaveIndicator.prefab";
    const string ArtFolder = "Assets/Art/UI/AutoSave";

    [MenuItem("SRPG/UI/Build Auto Save Indicator")]
    public static void BuildIndicatorMenu() => BuildIndicator(false);

    [MenuItem("SRPG/UI/Rebuild Auto Save Indicator (overwrite)")]
    public static void RebuildIndicatorMenu()
    {
        if (EditorUtility.DisplayDialog("Auto Save Indicator", "Overwrite the AutoSaveIndicator prefab (your edits to it are lost)?", "Overwrite", "Cancel"))
            BuildIndicator(true);
    }

    static Sprite SpriteAt(string path)
    {
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp != null && (imp.textureType != TextureImporterType.Sprite || imp.mipmapEnabled))
        {
            imp.textureType = TextureImporterType.Sprite; imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true; imp.mipmapEnabled = false; imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    public static void BuildIndicator(bool rebuild)
    {
        if (!rebuild && File.Exists(IndicatorPath)) { Debug.Log("[AutoSave] prefab already there (use Rebuild to overwrite): " + IndicatorPath); return; }
        Directory.CreateDirectory(Path.GetDirectoryName(IndicatorPath));
        Sprite badge = SpriteAt(ArtFolder + "/AutoSave_Badge.png");
        Sprite glow = SpriteAt(ArtFolder + "/AutoSave_Glow.png");
        var toast = Resources.Load<GameObject>("UI/Quests/QuestToast");
        TMP_Text style = toast != null ? toast.transform.Find("Panel/Header")?.GetComponent<TMP_Text>() : null;

        var root = new GameObject("AutoSaveIndicator", typeof(RectTransform));
        var canvas = root.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 30450;
        var scaler = root.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 1f;
        var group = root.AddComponent<CanvasGroup>(); group.alpha = 0f; group.blocksRaycasts = false; group.interactable = false;
        root.AddComponent<AutoSaveIndicator>();

        RectTransform Ui(string n, Transform parent)
        {
            var go = new GameObject(n, typeof(RectTransform)); go.transform.SetParent(parent, false); return (RectTransform)go.transform;
        }

        var mark = Ui("Mark", root.transform);
        mark.anchorMin = mark.anchorMax = mark.pivot = new Vector2(1f, 0f);
        mark.anchoredPosition = new Vector2(-48f, 40f); mark.sizeDelta = new Vector2(132f, 132f);

        var g = Ui("Glow", mark); g.anchorMin = Vector2.zero; g.anchorMax = Vector2.one; g.offsetMin = g.offsetMax = Vector2.zero;
        var gi = g.gameObject.AddComponent<Image>(); gi.sprite = glow; gi.preserveAspect = true; gi.raycastTarget = false;
        var b = Ui("Badge", mark); b.anchorMin = Vector2.zero; b.anchorMax = Vector2.one; b.offsetMin = b.offsetMax = Vector2.zero;
        var bi = b.gameObject.AddComponent<Image>(); bi.sprite = badge; bi.preserveAspect = true; bi.raycastTarget = false;

        var l = Ui("Label", mark); l.anchorMin = new Vector2(0.5f, 1f); l.anchorMax = new Vector2(0.5f, 1f); l.pivot = new Vector2(0.5f, 0f);
        l.anchoredPosition = new Vector2(0f, -10f); l.sizeDelta = new Vector2(190f, 26f);
        var lt = l.gameObject.AddComponent<TextMeshProUGUI>();
        if (style != null) { lt.font = style.font; lt.fontSharedMaterial = style.fontSharedMaterial; }
        lt.text = "AUTO SAVE"; lt.fontStyle = FontStyles.Bold; lt.characterSpacing = 4f;
        lt.enableAutoSizing = true; lt.fontSizeMax = 17f; lt.fontSizeMin = 10f;
        lt.color = new Color(0.95f, 0.80f, 0.48f, 1f); lt.alignment = TextAlignmentOptions.Center;
        lt.textWrappingMode = TextWrappingModes.NoWrap; lt.raycastTarget = false;
        lt.outlineWidth = 0.2f; lt.outlineColor = new Color32(0, 0, 0, 200);

        PrefabUtility.SaveAsPrefabAsset(root, IndicatorPath);
        Object.DestroyImmediate(root);
        Debug.Log("[AutoSave] built " + IndicatorPath);
    }

    // ------------------------------------------------------------------ the blacksmith's quest items

    const string ShipmentId = "blacksmith_shipment_cargo";
    const string ShipmentAsset = "Assets/Resources/KeyItems/Quest/KI_blacksmith_shipment_cargo.asset";
    const string ShipmentIcon = "Assets/Art/KeyItems/Icons/Forge_Shipment.png";
    const string QuestPath = "Assets/Data/Quests/The Blacksmith's Shipment.asset";
    const string ReturnedDialogue = "Assets/Data/Dialogues/Quests/The Blacksmith's Shipment/Blacksmith - Returned.asset";
    public const string FavorName = "Favor of the Forge";

    [MenuItem("SRPG/Key Items/Blacksmith Quest Items")]
    public static void BlacksmithQuestItems()
    {
        // 1. the shipment: a quest item carried from the battle to the forge
        Directory.CreateDirectory(Path.GetDirectoryName(ShipmentAsset));
        var item = AssetDatabase.LoadAssetAtPath<KeyItemData>(ShipmentAsset);
        if (item == null)
        {
            item = ScriptableObject.CreateInstance<KeyItemData>();
            AssetDatabase.CreateAsset(item, ShipmentAsset);
        }
        item.id = ShipmentId;
        item.kind = KeyItemKind.Quest;
        item.stackable = false;
        item.displayName = new LocalizedText("The Blacksmith's Shipment", "Carregamento do Ferreiro");
        item.description = new LocalizedText(
            "The crate of iron bars taken from the blacksmith's cart on the mountain road. Heavy, still sealed with his mark. Bring it back to the forge in the Workers District.",
            "O caixote de barras de ferro levado da carroça do ferreiro na estrada da montanha. Pesado, ainda lacrado com a marca dele. Leve-o de volta à forja no Distrito dos Trabalhadores.");
        if (item.icon == null) item.icon = SpriteAt(ShipmentIcon);
        EditorUtility.SetDirty(item);

        // 2. the quest: the shipment comes with the last stage (after the battle), the favor is the reward
        var q = AssetDatabase.LoadAssetAtPath<QuestData>(QuestPath);
        if (q != null)
        {
            Undo.RecordObject(q, "Blacksmith quest items");
            int ret = q.stages.FindIndex(s => s.objectives.Exists(o => o.id == "return"));
            if (ret >= 0) q.stages[ret].receiveKeyItem = ShipmentId;
            if (!q.rewardItems.Contains(FavorName)) { q.rewardItems.Remove("Blacksmith's Writ"); q.rewardItems.Add(FavorName); }
            EditorUtility.SetDirty(q);
        }
        else Debug.LogWarning("[Forge] quest not found: " + QuestPath);

        // 3. the blacksmith hands over a sealed document instead of 'this writ'
        var d = AssetDatabase.LoadAssetAtPath<DialogueSequence>(ReturnedDialogue);
        if (d != null)
        {
            Undo.RecordObject(d, "Favor of the Forge line");
            foreach (DialogueLine line in d.firstTimeLines)
            {
                if (line.localizedText.en == null || !line.localizedText.en.Contains("writ")) continue;
                line.localizedText = new LocalizedText(
                    "And I meant it. Keep this document - it bears my seal. Bring me any one of your weapons and I'll reforge it in good carbon steel. No charge.",
                    "E falei sério. Fique com este documento, ele leva o meu selo. Me traga qualquer uma das suas armas e eu a reforjo em bom aço carbono. Sem custo.");
                line.text = line.localizedText.en;
            }
            EditorUtility.SetDirty(d);
        }
        else Debug.LogWarning("[Forge] dialogue not found: " + ReturnedDialogue);

        // 4. the forge reads the new name
        var cat = Resources.Load<ForgeCatalog>("Forge/ForgeCatalog");
        if (cat != null) { Undo.RecordObject(cat, "Favor of the Forge"); cat.writItem = FavorName; EditorUtility.SetDirty(cat); }

        // 5. the reward's icon
        SpriteAt("Assets/Resources/ItemIcons/" + FavorName + ".png");

        AssetDatabase.SaveAssets();
        Debug.Log("[Forge] shipment key item, Favor of the Forge reward, blacksmith line and forge catalog updated.");
    }
}
