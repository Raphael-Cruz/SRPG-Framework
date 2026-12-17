using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Paper posters on the Industrial walls, from the user's poster sheets in Resources/UI/General
/// (Cartazes-ingles / -portugues, sheets 1 and 2, 3x3 posters each; the same grid cell is the same poster in both languages).
/// Each poster is a LocalizedPoster: it shows the English or Portuguese version following the player's language.
///  Assets (made once, reused): Assets/Art/IndustrialRebuild/Posters/ - 4 materials (one per sheet) and Poster_Quads.asset
///  (36 quad meshes, one per poster per language, sized 0.85 m high with the poster's own aspect, UVs cut from the sheet).
///  Scene: own root "Industrial Posters" in Kirkestrand_Industrial; menus SRPG/Additions/Industrial - Posters Build / Remove.
/// Every poster is checked with rays before it is placed: all of it must lie flat on a wall (Wall Segment / Wall Front /
/// East Gate Wall) with nothing in front of it, otherwise it is skipped and named in the log. The sheets are not changed.
/// </summary>
public static class IndustrialPosters
{
    const string RootName = "Industrial Posters";
    const string Dir = "Assets/Art/IndustrialRebuild/Posters";
    const string SheetDir = "Assets/Resources/UI/General/";
    const float H = 0.85f;      // poster height in metres
    const float Off = 0.012f;   // distance off the wall

    static readonly string[] SheetEN = { "Cartazes-ingles.jpeg", "Cartazes-ingles2.jpeg" };
    static readonly string[] SheetPT = { "Cartazes-portugues.jpeg", "Cartazes-portugues2.jpeg" };

    // poster rectangles in pixels (x0, y0 from the top-left, x1, y1), grid order left->right, top->bottom; measured from the sheets
    static readonly int[][,] RectEN =
    {
        new int[,] { {46,13,295,327},{387,13,637,327},{729,13,979,327},{46,355,295,669},{387,355,637,669},{729,355,979,669},{46,697,295,1011},{387,697,636,1011},{729,697,979,1011} },
        new int[,] { {26,26,333,333},{358,26,666,333},{691,26,998,333},{26,358,333,666},{358,358,666,666},{691,358,998,665},{26,691,333,998},{358,691,666,998},{691,691,998,998} },
    };
    static readonly int[][,] RectPT =
    {
        new int[,] { {26,26,333,333},{358,26,666,333},{691,26,998,333},{26,358,333,666},{358,358,666,666},{691,358,998,666},{26,691,333,998},{358,691,666,998},{691,691,998,998} },
        new int[,] { {13,13,332,332},{353,13,671,332},{692,13,1011,332},{13,352,332,671},{353,352,671,671},{692,352,1011,671},{13,692,332,1011},{353,692,671,1011},{692,692,1011,1011} },
    };

    // one placement: wall point (centre), outward wall normal, poster id (sheet*9 + cell), tilt in degrees
    struct Spot { public Vector3 p; public Vector3 n; public int id; public float tilt; public bool visible; public Spot(Vector3 p, Vector3 n, int id, float tilt, bool visible = false) { this.p = p; this.n = n; this.id = id; this.tilt = tilt; this.visible = visible; } }

    [MenuItem("SRPG/Additions/Industrial - Posters Build")]
    public static void BuildMenu() { Debug.Log("[Posters] " + Build()); }
    [MenuItem("SRPG/Additions/Industrial - Posters Remove")]
    public static void RemoveMenu() { Debug.Log("[Posters] " + Remove()); }

    public static string Remove()
    {
        var s = SceneManager.GetSceneByName("Kirkestrand_Industrial");
        var r = s.isLoaded ? s.GetRootGameObjects().FirstOrDefault(g => g.name == RootName) : null;
        if (!r) return "nothing to remove";
        Undo.DestroyObjectImmediate(r); EditorSceneManager.MarkSceneDirty(s);
        return "removed";
    }

    public static string Build()
    {
        var s = SceneManager.GetSceneByName("Kirkestrand_Industrial");
        if (!s.isLoaded) return "Kirkestrand_Industrial is not open";
        if (s.GetRootGameObjects().Any(r => r.name == RootName)) return "already built (Remove first)";
        var log = new System.Text.StringBuilder();

        Material[] matEN, matPT; Mesh[] meshEN, meshPT;
        if (!MakeAssets(out matEN, out matPT, out meshEN, out meshPT, log)) return "assets failed" + log;

        var root = new GameObject(RootName); Undo.RegisterCreatedObjectUndo(root, "Posters");
        SceneManager.MoveGameObjectToScene(root, s);
        Physics.SyncTransforms();

        int placed = 0;
        foreach (var grp in Spots())
        {
            var g = new GameObject(grp.Key); g.transform.SetParent(root.transform, false);
            int k = 0;
            foreach (var sp0 in grp.Value)
            {
                var sp = sp0;
                k++;
                int sheet = sp.id / 9, cell = sp.id % 9;
                // check against the larger of the two versions so both languages fit
                float w = Mathf.Max(meshEN[sp.id].bounds.size.x, meshPT[sp.id].bounds.size.x);
                // facades whose collider is one big box over windows and doors are tested on the visible meshes instead
                Vector3 at = sp.p;
                string why = sp.visible ? GamePowerPosters.MountVisible(s.name, sp.p, sp.n, w, H, out at) : Check(sp, w);
                if (why != null) { log.Append("\n  skip " + grp.Key + " #" + k + ": " + why); continue; }
                sp.p = at;
                var o = new GameObject("Poster " + (sheet + 1) + "-" + (cell + 1));
                o.transform.SetParent(g.transform, false);
                o.transform.position = sp.p + sp.n * Off;
                o.transform.rotation = Quaternion.LookRotation(-sp.n, Vector3.up) * Quaternion.Euler(0, 0, sp.tilt);
                o.AddComponent<MeshFilter>(); var mr = o.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var lp = o.AddComponent<LocalizedPoster>();
                lp.meshEnglish = meshEN[sp.id]; lp.materialEnglish = matEN[sheet];
                lp.meshPortuguese = meshPT[sp.id]; lp.materialPortuguese = matPT[sheet];
                // OnEnable already ran before the fields were set: show the current language now
                bool pt = LocalizationManager.CurrentLanguage == GameLanguage.Portuguese;
                o.GetComponent<MeshFilter>().sharedMesh = pt ? lp.meshPortuguese : lp.meshEnglish;
                mr.sharedMaterial = pt ? lp.materialPortuguese : lp.materialEnglish;
                placed++;
            }
        }
        EditorSceneManager.MarkSceneDirty(s);
        return "built " + placed + " posters" + log;
    }

    // all five rays (centre + 4 corners, from 1 m out) must hit a wall piece at the same depth; anything closer is in the way
    static string Check(Spot sp, float w)
    {
        var right = Vector3.Cross(Vector3.up, sp.n).normalized; // along the wall
        var pts = new[] { Vector2.zero, new Vector2(-w / 2 + 0.04f, -H / 2 + 0.04f), new Vector2(w / 2 - 0.04f, -H / 2 + 0.04f), new Vector2(-w / 2 + 0.04f, H / 2 - 0.04f), new Vector2(w / 2 - 0.04f, H / 2 - 0.04f) };
        foreach (var q in pts)
        {
            var wp = sp.p + right * q.x + Vector3.up * q.y;
            RaycastHit h;
            if (!Physics.Raycast(wp + sp.n * 1.0f, -sp.n, out h, 1.3f, ~0, QueryTriggerInteraction.Ignore)) return "no wall at " + wp.ToString("F2");
            string nm = h.collider.name;
            bool wall = nm.StartsWith("Wall Segment") || nm.StartsWith("Wall Front") || nm.StartsWith("East Gate Wall");
            if (!wall) return "blocked by " + nm + " at " + wp.ToString("F2");
            if (Mathf.Abs(h.distance - 1.0f) > 0.05f) return "not flat (" + nm + " at " + (h.distance - 1f).ToString("F2") + ")";
        }
        return null;
    }

    static Dictionary<string, Spot[]> Spots()
    {
        var S = new Vector3(0, 0, 1);   // south yard wall, street face z -275.92, faces north
        var N = new Vector3(0, 0, -1);  // Furnace Hall front z -261.47 / lower wall street face, face south
        const float zs = -275.92f, zh = -261.47f, zl = -304.1f;
        System.Func<float, float, int, float, Spot> s = (x, y, id, t) => new Spot(new Vector3(x, y, zs), S, id, t);
        System.Func<float, float, int, float, Spot> h = (x, y, id, t) => new Spot(new Vector3(x, y, zh), N, id, t);
        System.Func<float, float, int, float, Spot> l = (x, y, id, t) => new Spot(new Vector3(x, y, zl), N, id, t);
        System.Func<float, float, int, float, Spot> lv = (x, y, id, t) => new Spot(new Vector3(x, y, zl), N, id, t, true);
        System.Func<float, float, int, float, Spot> v = (x, y, id, t) => new Spot(new Vector3(x, y, -299.07f), N, id, t, true);
        // ids: sheet 1 = 0..8, sheet 2 = 9..17 (cell order left->right, top->bottom)
        return new Dictionary<string, Spot[]>
        {
            { "South Wall - West Bay",      new[] { s(-260.6f, 9.00f, 0, 3), s(-259.6f, 8.75f, 10, -4), s(-258.6f, 9.10f, 6, 2) } },
            { "South Wall - Gate Road",     new[] { s(-235.2f, 8.90f, 4, -1), s(-234.3f, 9.05f, 13, 3) } },
            { "South Wall - Middle Bay",    new[] { s(-230.0f, 8.95f, 9, -2), s(-228.9f, 9.20f, 7, 3) } },
            { "South Wall - Furnace Bay",   new[] { s(-218.9f, 9.00f, 12, 1) } },
            { "South Wall - Office Bay",    new[] { s(-213.0f, 8.90f, 8, -3), s(-212.0f, 9.10f, 15, 2) } },
            { "South Wall - East Notices",  new[] { s(-203.9f, 9.00f, 16, 0), s(-202.9f, 8.80f, 1, 4), s(-201.9f, 9.05f, 17, -2), s(-198.6f, 8.85f, 3, 3) } },
            { "South Wall - By the Gate",   new[] { s(-194.3f, 8.90f, 2, -2), s(-185.2f, 9.00f, 5, 2) } },
            { "Furnace Hall Front",         new[] { h(-243.4f, 8.70f, 13, -2), h(-242.4f, 8.55f, 14, 3), h(-233.6f, 8.70f, 11, 0), h(-229.0f, 8.60f, 10, 2), h(-219.4f, 8.70f, 7, -3) } },
            // lower street by the canal: the yard wall between its pillars (bays x -233..-229.3, -228..-224.3, -223..-219.8, -218.2..-214.8)
            { "Lower Wall - Canal Street",  new[] { lv(-232.1f, 5.35f, 7, -2), lv(-231.1f, 5.55f, 9, 3), lv(-230.1f, 5.30f, 12, -1),
                                                    lv(-226.9f, 5.45f, 11, 2), lv(-225.5f, 5.30f, 4, -3),
                                                    lv(-221.4f, 5.40f, 17, 1),
                                                    lv(-217.4f, 5.30f, 0, -2), lv(-216.4f, 5.55f, 13, 3), lv(-215.5f, 5.35f, 8, -1) } },
            // Rail Works Hall front (z -299.07), between its windows; checked on the visible meshes, the spot may shift up to 1.5 m
            { "Rail Works Hall Front",      new[] { v(-268.0f, 5.25f, 2, 2), v(-262.4f, 5.30f, 14, -2), v(-257.8f, 5.20f, 16, 1), v(-256.9f, 5.40f, 10, -3),
                                                    v(-253.2f, 5.25f, 5, 2), v(-250.4f, 5.30f, 15, -1), v(-242.6f, 5.20f, 1, 3), v(-239.4f, 5.30f, 6, -2) } },
            { "Lower Wall - Dead End",      new[] { l(-206.6f, 5.45f, 16, -2), l(-205.6f, 5.70f, 6, 3), l(-202.0f, 5.65f, 15, 1) } },
        };
    }

    static bool MakeAssets(out Material[] mEN, out Material[] mPT, out Mesh[] qEN, out Mesh[] qPT, System.Text.StringBuilder log)
    {
        mEN = new Material[2]; mPT = new Material[2]; qEN = new Mesh[18]; qPT = new Mesh[18];
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/Art/IndustrialRebuild", "Posters");
        for (int i = 0; i < 2; i++)
        {
            mEN[i] = Mat("M_Poster_EN" + (i + 1), SheetEN[i], log);
            mPT[i] = Mat("M_Poster_PT" + (i + 1), SheetPT[i], log);
            if (!mEN[i] || !mPT[i]) return false;
        }
        string mp = Dir + "/Poster_Quads.asset";
        var existing = AssetDatabase.LoadAllAssetsAtPath(mp).OfType<Mesh>().ToDictionary(m => m.name);
        Mesh holder = null;
        for (int id = 0; id < 18; id++)
        {
            int sheet = id / 9, cell = id % 9;
            qEN[id] = Quad("Poster_EN_" + (sheet + 1) + "_" + (cell + 1), RectEN[sheet], cell, existing, mp, ref holder);
            qPT[id] = Quad("Poster_PT_" + (sheet + 1) + "_" + (cell + 1), RectPT[sheet], cell, existing, mp, ref holder);
        }
        AssetDatabase.SaveAssets();
        return true;
    }

    static Material Mat(string name, string sheet, System.Text.StringBuilder log)
    {
        string p = Dir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (m) return m;
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(SheetDir + sheet);
        if (!tex) { log.Append("\n  missing sheet " + sheet); return null; }
        m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", new Color(0.82f, 0.80f, 0.76f)); // a little aged and dimmer than the raw scan
        m.SetFloat("_Smoothness", 0.08f);
        m.SetFloat("_Metallic", 0f);
        AssetDatabase.CreateAsset(m, p);
        return m;
    }

    static Mesh Quad(string name, int[,] rects, int cell, Dictionary<string, Mesh> existing, string path, ref Mesh holder)
    {
        const float inset = 3f, px = 1024f;
        float x0 = rects[cell, 0] + inset, y0 = rects[cell, 1] + inset, x1 = rects[cell, 2] - inset, y1 = rects[cell, 3] - inset;
        float w = H * (x1 - x0) / (y1 - y0);
        Mesh m;
        if (!existing.TryGetValue(name, out m))
        {
            m = new Mesh { name = name };
            if (holder == null && !System.IO.File.Exists(path)) AssetDatabase.CreateAsset(m, path);
            else AssetDatabase.AddObjectToAsset(m, path);
            holder = m;
        }
        m.Clear();
        // front face looks along -Z (Unity quad convention); clockwise seen from the front
        m.vertices = new[] { new Vector3(-w / 2, -H / 2, 0), new Vector3(-w / 2, H / 2, 0), new Vector3(w / 2, H / 2, 0), new Vector3(w / 2, -H / 2, 0) };
        m.uv = new[] { new Vector2(x0 / px, 1 - y1 / px), new Vector2(x0 / px, 1 - y0 / px), new Vector2(x1 / px, 1 - y0 / px), new Vector2(x1 / px, 1 - y1 / px) };
        m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
        EditorUtility.SetDirty(m);
        return m;
    }
}
