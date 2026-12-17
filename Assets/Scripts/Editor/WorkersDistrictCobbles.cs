// Workers District cobbles (2026-12-14): the district ground is the terrain layer "WorkersGround" painted on the main
// Kirkestrand terrain. Paint() hands that layer's weight, inside the district only, to a new terrain layer using the slums'
// cobble textures, dry (low smoothness, no wet look). Because it is terrain paint it follows every slope and ramp.
// The district's alphamaps are saved to TerrainBackups/WDCobbles_*.alpha first; Restore() writes them back exactly.
using System.IO;
using UnityEditor;
using UnityEngine;

public static class WorkersDistrictCobbles
{
    const string LayerPath = "Assets/Prefabs/Structures/WorkersDistrict/Materials/TL_WD_Cobbles.terrainlayer";
    const string SourceLayer = "WorkersGround";
    const float X0 = -345f, X1 = -215f, Z0 = -445f, Z1 = -318f;
    const string BackupDir = "TerrainBackups";

    [MenuItem("SRPG/Additions/Workers District - Cobble Ground - Paint")]
    public static void PaintMenu() { Debug.Log("[WorkersDistrictCobbles] " + Paint()); }

    [MenuItem("SRPG/Additions/Workers District - Cobble Ground - Restore Old Ground")]
    public static void RestoreMenu() { Debug.Log("[WorkersDistrictCobbles] " + Restore()); }

    static Terrain Main()
    {
        foreach (var t in Object.FindObjectsByType<Terrain>(FindObjectsInactive.Exclude))
            if (t.terrainData.size.x > 1000f && t.terrainData.size.z > 1000f && t.gameObject.scene.name == "Kirkestrand") return t;
        return null;
    }

    public static TerrainLayer Layer()
    {
        var l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(LayerPath);
        if (!l)
        {
            l = new TerrainLayer();
            AssetDatabase.CreateAsset(l, LayerPath);
        }
        l.diffuseTexture = Tex("T_CobbleStone_01B_B");
        l.normalMapTexture = Tex("T_CobbleStone_01B_N");
        l.tileSize = new Vector2(3.5f, 3.5f);          // same stone size as the slums floor
        l.normalScale = 1.4f;
        l.metallic = 0f;
        l.smoothness = 0.08f;                          // dry
        l.diffuseRemapMin = Vector4.zero;
        l.diffuseRemapMax = new Vector4(0.95f, 0.9f, 0.85f, 1f);   // warm grey, about as bright as the slums floor
        EditorUtility.SetDirty(l);
        AssetDatabase.SaveAssets();
        return l;
    }

    static Texture2D Tex(string name)
    {
        foreach (var g in AssetDatabase.FindAssets(name + " t:Texture2D"))
        {
            var p = AssetDatabase.GUIDToAssetPath(g);
            if (Path.GetFileNameWithoutExtension(p) == name) return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }
        Debug.LogWarning("[WorkersDistrictCobbles] texture not found " + name);
        return null;
    }

    static void Region(Terrain t, out int ax, out int az, out int w, out int h)
    {
        var d = t.terrainData; int res = d.alphamapResolution; var o = t.transform.position;
        ax = Mathf.Clamp(Mathf.FloorToInt((X0 - o.x) / d.size.x * res), 0, res - 1);
        az = Mathf.Clamp(Mathf.FloorToInt((Z0 - o.z) / d.size.z * res), 0, res - 1);
        int bx = Mathf.Clamp(Mathf.CeilToInt((X1 - o.x) / d.size.x * res), 0, res);
        int bz = Mathf.Clamp(Mathf.CeilToInt((Z1 - o.z) / d.size.z * res), 0, res);
        w = bx - ax; h = bz - az;
    }

    public static string Paint()
    {
        var t = Main(); if (!t) return "Kirkestrand terrain not found";
        var d = t.terrainData;
        var layers = d.terrainLayers;
        int src = System.Array.FindIndex(layers, l => l && l.name == SourceLayer);
        if (src < 0) return "layer " + SourceLayer + " not on the terrain";
        Region(t, out int ax, out int az, out int w, out int h);
        // backup BEFORE anything changes (the layer list as it is now + the weights)
        Directory.CreateDirectory(BackupDir);
        string bpath = Path.Combine(BackupDir, "WDCobbles_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".alpha");
        var before = d.GetAlphamaps(ax, az, w, h);
        Write(bpath, before, ax, az, layers.Length);
        // add the cobble layer if missing
        var cob = Layer();
        int dst = System.Array.IndexOf(layers, cob);
        if (dst < 0)
        {
            var nl = new TerrainLayer[layers.Length + 1]; layers.CopyTo(nl, 0); nl[layers.Length] = cob;
            d.terrainLayers = nl; dst = layers.Length; layers = nl;
        }
        var a = d.GetAlphamaps(ax, az, w, h);
        int moved = 0;
        for (int z = 0; z < h; z++)
            for (int x = 0; x < w; x++)
            {
                float s = a[z, x, src]; if (s <= 0f) continue;
                a[z, x, dst] += s; a[z, x, src] = 0f; moved++;
            }
        d.SetAlphamaps(ax, az, a);
        EditorUtility.SetDirty(d);
        AssetDatabase.SaveAssets();
        return $"cobbles painted on {moved} texels ({w}x{h} region); backup {bpath}";
    }

    public static string Restore()
    {
        var t = Main(); if (!t) return "Kirkestrand terrain not found";
        if (!Directory.Exists(BackupDir)) return "no backup";
        var files = Directory.GetFiles(BackupDir, "WDCobbles_*.alpha"); if (files.Length == 0) return "no backup";
        System.Array.Sort(files);
        string f = files[0];   // the oldest one = the ground before the first paint
        Read(f, out var saved, out int ax, out int az, out int layersAtSave);
        var d = t.terrainData;
        int L = d.alphamapLayers, h = saved.GetLength(0), w = saved.GetLength(1);
        var a = new float[h, w, L];
        for (int z = 0; z < h; z++) for (int x = 0; x < w; x++) for (int l = 0; l < Mathf.Min(L, layersAtSave); l++) a[z, x, l] = saved[z, x, l];
        d.SetAlphamaps(ax, az, a);
        EditorUtility.SetDirty(d); AssetDatabase.SaveAssets();
        return "old ground restored from " + f + " (the cobble layer stays in the list with no paint)";
    }

    static void Write(string path, float[,,] a, int ax, int az, int layers)
    {
        using (var bw = new BinaryWriter(File.Create(path)))
        {
            int h = a.GetLength(0), w = a.GetLength(1), l = a.GetLength(2);
            bw.Write(ax); bw.Write(az); bw.Write(w); bw.Write(h); bw.Write(l);
            for (int z = 0; z < h; z++) for (int x = 0; x < w; x++) for (int k = 0; k < l; k++) bw.Write(a[z, x, k]);
        }
    }

    static void Read(string path, out float[,,] a, out int ax, out int az, out int l)
    {
        using (var br = new BinaryReader(File.OpenRead(path)))
        {
            ax = br.ReadInt32(); az = br.ReadInt32(); int w = br.ReadInt32(), h = br.ReadInt32(); l = br.ReadInt32();
            a = new float[h, w, l];
            for (int z = 0; z < h; z++) for (int x = 0; x < w; x++) for (int k = 0; k < l; k++) a[z, x, k] = br.ReadSingle();
        }
    }
}
