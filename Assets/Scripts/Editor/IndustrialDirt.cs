// Industrial dirt pass (2026-12-15, user's reference): sooty, salt-bloomed brick on the rebuild's brick materials, and a
// lime/moss + mud cobble terrain layer (TL_IND_CobblesLime) that takes over the Workers District cobbles inside the
// industrial yard only. The texture copies are new files; the pack originals are untouched. Revert puts back the old
// brick texture and the yard's paint from the backup.
using System.IO;
using UnityEditor;
using UnityEngine;

public static class IndustrialDirt
{
    const string Dir = "Assets/Art/IndustrialRebuild";
    const string BrickTex = Dir + "/Textures/T_IR_BrickDirty.png";
    const string CobbleTex = Dir + "/Textures/T_IR_CobblesLime.png";
    const string LayerPath = Dir + "/Materials/TL_IND_CobblesLime.terrainlayer";
    const string Backup = "TerrainBackups/IndustrialCobblesLime_alpha.bin";
    const float X0 = -280f, X1 = -176f, Z0 = -316f, Z1 = -222f;   // the industrial yard (world)

    [MenuItem("SRPG/Additions/Industrial - Dirt Pass - Apply (dirty brick + lime cobbles)")]
    public static void ApplyMenu() { Debug.Log("[IndustrialDirt] " + Apply()); }

    [MenuItem("SRPG/Additions/Industrial - Dirt Pass - Revert")]
    public static void RevertMenu() { Debug.Log("[IndustrialDirt] " + Revert()); }

    static Terrain FindTerrain()
    {
        foreach (var t in Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name == "Terrain" && t.gameObject.scene.name == "Kirkestrand" && t.terrainData) return t;
        return null;
    }

    public static string Apply()
    {
        var log = new System.Text.StringBuilder();
        // --- brick
        var bt = AssetDatabase.LoadAssetAtPath<Texture2D>(BrickTex);
        foreach (var mn in new[] { "IR_Brick", "IR_BrickDark" })
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(Dir + "/Materials/" + mn + ".mat");
            if (!m || !bt) continue;
            Undo.RecordObject(m, "Dirt pass"); m.SetTexture("_BaseMap", bt); m.SetTexture("_MainTex", bt); EditorUtility.SetDirty(m);
            log.Append(mn + " dirty; ");
        }
        // --- terrain layer
        var l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(LayerPath);
        if (!l) { l = new TerrainLayer(); AssetDatabase.CreateAsset(l, LayerPath); }
        l.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(CobbleTex);
        l.normalMapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/LeartesStudios/MedievalLakesideTown/HDRP/Art/Textures/T_CobbleStone_01B_N.PNG");
        l.tileSize = new Vector2(3.5f, 3.5f); l.normalScale = 1.4f; l.smoothness = 0.05f; l.metallic = 0f;
        EditorUtility.SetDirty(l);
        var t = FindTerrain(); if (!t) return log + "terrain not found";
        var d = t.terrainData;
        var layers = d.terrainLayers;
        int dst = System.Array.IndexOf(layers, l);
        if (dst < 0)
        {
            dst = System.Array.FindIndex(layers, x => x == null);   // reuse the empty slot (no extra terrain pass)
            Undo.RegisterCompleteObjectUndo(d, "Dirt pass layer");
            if (dst >= 0) layers[dst] = l; else { System.Array.Resize(ref layers, layers.Length + 1); dst = layers.Length - 1; layers[dst] = l; }
            d.terrainLayers = layers;
        }
        int src = System.Array.FindIndex(layers, x => x && x.name == "TL_WD_Cobbles");
        if (src < 0) return log + "TL_WD_Cobbles not on the terrain";
        Vector3 o = t.transform.position, s = d.size;
        int ax0 = Mathf.FloorToInt((X0 - o.x) / s.x * d.alphamapWidth), ax1 = Mathf.CeilToInt((X1 - o.x) / s.x * d.alphamapWidth);
        int az0 = Mathf.FloorToInt((Z0 - o.z) / s.z * d.alphamapHeight), az1 = Mathf.CeilToInt((Z1 - o.z) / s.z * d.alphamapHeight);
        int w = ax1 - ax0, h = az1 - az0;
        var a = d.GetAlphamaps(ax0, az0, w, h);
        int nl = a.GetLength(2);
        if (!File.Exists(Backup))
        {   // first run: keep the yard's paint as it was
            Directory.CreateDirectory("TerrainBackups");
            using (var bw = new BinaryWriter(File.Open(Backup, FileMode.Create)))
            {
                bw.Write(ax0); bw.Write(az0); bw.Write(w); bw.Write(h); bw.Write(nl);
                for (int i = 0; i < h; i++) for (int j = 0; j < w; j++) for (int k = 0; k < nl; k++) bw.Write(a[i, j, k]);
            }
        }
        int moved = 0;
        for (int i = 0; i < h; i++)
            for (int j = 0; j < w; j++)
            {
                float v = a[i, j, src]; if (v <= 0f) continue;
                a[i, j, dst] += v; a[i, j, src] = 0f; moved++;
            }
        Undo.RegisterCompleteObjectUndo(d, "Dirt pass paint");
        d.SetAlphamaps(ax0, az0, a);
        EditorUtility.SetDirty(d);
        AssetDatabase.SaveAssets();
        return log + $"lime cobbles on {moved} texels of the industrial yard (layer slot {dst})";
    }

    public static string Revert()
    {
        var bt = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/LeartesStudios/RetroPoliceStation/Art/Textures/Building/T_BrickWall01a_B.png");
        foreach (var mn in new[] { "IR_Brick", "IR_BrickDark" })
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(Dir + "/Materials/" + mn + ".mat");
            if (m && bt) { Undo.RecordObject(m, "Dirt revert"); m.SetTexture("_BaseMap", bt); m.SetTexture("_MainTex", bt); EditorUtility.SetDirty(m); }
        }
        var t = FindTerrain(); if (!t || !File.Exists(Backup)) { AssetDatabase.SaveAssets(); return "brick back; no terrain backup"; }
        var d = t.terrainData;
        using (var br = new BinaryReader(File.OpenRead(Backup)))
        {
            int ax0 = br.ReadInt32(), az0 = br.ReadInt32(), w = br.ReadInt32(), h = br.ReadInt32(), nl = br.ReadInt32();
            var a = new float[h, w, d.alphamapLayers];
            for (int i = 0; i < h; i++) for (int j = 0; j < w; j++) for (int k = 0; k < nl; k++) { float v = br.ReadSingle(); if (k < d.alphamapLayers) a[i, j, k] = v; }
            Undo.RegisterCompleteObjectUndo(d, "Dirt revert paint");
            d.SetAlphamaps(ax0, az0, a);
        }
        File.Move(Backup, Backup + ".restored." + System.DateTime.Now.ToString("yyyyMMdd_HHmmss"));
        EditorUtility.SetDirty(d); AssetDatabase.SaveAssets();
        return "brick and the yard's cobble paint back as before (the lime layer stays in the palette)";
    }
}
