using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Easter egg: the 9 game-magazine covers from the user's sheets Resources/UI/General/gamepower-ingles / -portugues
/// (3x3, the same cell is the same cover in both languages), one of each, spread over the city:
///  1 blacksmith (Kirkestrand), 2 slums (Kirkestrand), 1 lower street houses between Door_To_Industrial and the slums bridge
///  (Kirkestrand), 2 War Room, 3 Industrial.
/// Castlevania, Front Mission, Metal Gear Solid and Xenogears are kept for later (their spots are commented out below).
/// Each is a LocalizedPoster (English cover or Brazilian cover, following the player's language).
/// Assets: Assets/Art/IndustrialRebuild/Posters/M_GamePower_EN.mat, M_GamePower_PT.mat and GamePower_Quads.asset.
/// Scene objects: one root "Easter Egg Posters (GamePower)" per scene; menus SRPG/Additions/Easter Egg Posters - Build / Remove.
/// Build works on every scene that is open (open WarRoom additively to include it) and skips scenes already built.
/// Every spot is checked with rays: the cover must lie flat on one collider; otherwise it is skipped and named in the log.
/// </summary>
public static class GamePowerPosters
{
    const string RootName = "Easter Egg Posters (GamePower)";
    const string Dir = "Assets/Art/IndustrialRebuild/Posters";
    const float H = 0.62f;     // cover height in metres
    const float Off = 0.012f;

    // column x and row y ranges of the covers in pixels (top-left origin), measured from the sheets
    internal static readonly int[,] ColEN = { { 50, 295 }, { 389, 635 }, { 729, 974 } }, RowEN = { { 19, 321 }, { 361, 664 }, { 703, 1006 } };
    internal static readonly int[,] ColPT = { { 90, 332 }, { 391, 633 }, { 692, 934 } }, RowPT = { { 26, 334 }, { 358, 667 }, { 691, 1000 } };

    struct Spot
    {
        public string scene, where; public Vector3 p, n; public int id; public float tilt;
        public Spot(string scene, string where, Vector3 p, Vector3 n, int id, float tilt) { this.scene = scene; this.where = where; this.p = p; this.n = n.normalized; this.id = id; this.tilt = tilt; }
    }

    // p = cover centre on (or within ~1 m of) the wall, n = the wall's outward normal; id = cell 0..8
    static IEnumerable<Spot> Spots()
    {
        const string K = "Kirkestrand", I = "Kirkestrand_Industrial", W = "WarRoom";
        yield return new Spot(K, "Blacksmith - Smithy Row House", new Vector3(-262.5f, 5.0f, -418.5f), new Vector3(0.98f, 0, -0.19f), 5, 2);          // Mega Man X
        yield return new Spot(K, "Slums - Gunnar Yard Tenement", new Vector3(-424.2f, 2.1f, -326.0f), new Vector3(-1, 0, 0), 0, -3);                    // Chrono Trigger
        // kept for later (user, 2026-12-17): yield return new Spot(K, "Slums - Yard House South", new Vector3(-438.0f, 2.1f, -340.0f), new Vector3(-1, 0, 0), 6, 2);                         // Castlevania SOTN
        // kept for later (user, 2026-12-17): yield return new Spot(K, "Lower Street - Gate Row B", new Vector3(-302.0f, 4.6f, -330.0f), new Vector3(-0.21f, 0, -0.98f), 1, -2);              // Front Mission
        yield return new Spot(W, "War Room - by the bunks", new Vector3(806.0f, 1.65f, 803.6f), new Vector3(-1, 0, 0), 3, 1);                           // FF VII
        // kept for later (user, 2026-12-17): yield return new Spot(W, "War Room - by the door", new Vector3(794.0f, 1.65f, 799.4f), new Vector3(1, 0, 0), 8, -2);                            // Metal Gear Solid
        yield return new Spot(I, "Industrial - South Wall West", new Vector3(-254.8f, 8.85f, -275.92f), new Vector3(0, 0, 1), 4, 3);                   // FF Tactics
        // kept for later (user, 2026-12-17): yield return new Spot(I, "Industrial - South Wall Middle", new Vector3(-224.3f, 8.85f, -275.92f), new Vector3(0, 0, 1), 7, -2);                // Xenogears
        yield return new Spot(I, "Industrial - Furnace Hall Front", new Vector3(-256.6f, 8.65f, -261.47f), new Vector3(0, 0, -1), 2, 2);               // FF VI
    }

    [MenuItem("SRPG/Additions/Easter Egg Posters - Build")]
    public static void BuildMenu() { Debug.Log("[GamePower] " + Build()); }
    [MenuItem("SRPG/Additions/Easter Egg Posters - Remove")]
    public static void RemoveMenu() { Debug.Log("[GamePower] " + Remove()); }

    public static string Remove()
    {
        int n = 0;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var s = SceneManager.GetSceneAt(i); if (!s.isLoaded) continue;
            foreach (var r in s.GetRootGameObjects().Where(g => g.name == RootName).ToArray()) { Undo.DestroyObjectImmediate(r); n++; EditorSceneManager.MarkSceneDirty(s); }
        }
        return "removed " + n + " roots";
    }

    public static string Build()
    {
        var log = new System.Text.StringBuilder();
        Material mEN, mPT; Mesh[] qEN, qPT;
        MakeAssets(out mEN, out mPT, out qEN, out qPT);
        if (!mEN || !mPT) return "missing gamepower sheets";
        Physics.SyncTransforms();
        var roots = new Dictionary<string, GameObject>();
        int placed = 0;
        foreach (var sp in Spots())
        {
            var s = SceneManager.GetSceneByName(sp.scene);
            if (!s.isLoaded) { log.Append("\n  scene not open: " + sp.scene + " (" + sp.where + ")"); continue; }
            GameObject root;
            if (!roots.TryGetValue(sp.scene, out root))
            {
                if (s.GetRootGameObjects().Any(r => r.name == RootName)) { log.Append("\n  already built in " + sp.scene); roots[sp.scene] = null; continue; }
                root = new GameObject(RootName); Undo.RegisterCreatedObjectUndo(root, "GamePower Posters");
                SceneManager.MoveGameObjectToScene(root, s); roots[sp.scene] = root;
            }
            if (!root) continue;
            float w = Mathf.Max(qEN[sp.id].bounds.size.x, qPT[sp.id].bounds.size.x);
            Vector3 at; string why = Mount(sp, w, out at);
            if (why != null) { log.Append("\n  skip " + sp.where + ": " + why); continue; }
            var o = new GameObject("GamePower Cover " + (sp.id + 1) + " - " + sp.where);
            o.transform.SetParent(root.transform, false);
            o.transform.position = at + sp.n * Off;
            o.transform.rotation = Quaternion.LookRotation(-sp.n, Vector3.up) * Quaternion.Euler(0, 0, sp.tilt);
            o.AddComponent<MeshFilter>(); var mr = o.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var lp = o.AddComponent<LocalizedPoster>();
            lp.meshEnglish = qEN[sp.id]; lp.materialEnglish = mEN; lp.meshPortuguese = qPT[sp.id]; lp.materialPortuguese = mPT;
            var pick = o.AddComponent<KeyItemPickup>();       // the cover is a key item: the action button takes it (KeyItemsBuilder)
            pick.itemId = KeyItemsBuilder.GamePowerIds[sp.id];
            bool pt = LocalizationManager.CurrentLanguage == GameLanguage.Portuguese;
            o.GetComponent<MeshFilter>().sharedMesh = pt ? lp.meshPortuguese : lp.meshEnglish;
            mr.sharedMaterial = pt ? mPT : mEN;
            EditorSceneManager.MarkSceneDirty(s);
            placed++;
        }
        return "placed " + placed + " covers" + log;
    }

    // Tests against the VISIBLE meshes (temporary mesh colliders on the renderers near the spot), because many house
    // colliders are boxes set inside the walls. Tries the spot and small shifts along the wall until the whole cover lies
    // flat on one mesh with nothing in front of it.
    static string Mount(Spot sp, float w, out Vector3 at) { return MountVisible(sp.scene, sp.p, sp.n, w, H, out at); }

    public static string MountVisible(string scene, Vector3 p, Vector3 n, float w, float hgt, out Vector3 at)
    {
        at = p;
        var temp = new List<GameObject>();
        var map = new Dictionary<Collider, Renderer>();
        try
        {
            var area = new Bounds(p, new Vector3(4f, 3f, 4f));
            var sc = SceneManager.GetSceneByName(scene);
            foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (mr.gameObject.scene != sc || !mr.enabled || !mr.gameObject.activeInHierarchy || !mr.bounds.Intersects(area)) continue;
                if (mr.GetComponent<LocalizedPoster>()) continue;
                var lg = mr.GetComponentInParent<LODGroup>(); // only the most detailed LOD stands for the wall
                if (lg && lg.GetLODs().Length > 0 && !lg.GetLODs()[0].renderers.Contains(mr)) continue;
                var mf = mr.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue;
                var g = new GameObject("__poster_probe") { hideFlags = HideFlags.HideAndDontSave };
                g.transform.SetPositionAndRotation(mr.transform.position, mr.transform.rotation); g.transform.localScale = mr.transform.lossyScale;
                var mc = g.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh;
                temp.Add(g); map[mc] = mr;
            }
            Physics.SyncTransforms();
            var right = Vector3.Cross(Vector3.up, n).normalized;
            string last = "no visible wall";
            foreach (float shift in new[] { 0f, 0.25f, -0.25f, 0.5f, -0.5f, 0.75f, -0.75f, 1f, -1f, 1.25f, -1.25f, 1.5f, -1.5f })
            {
                var p0 = p + right * shift;
                RaycastHit c;
                if (!Probe(p0 + n * 1.0f, -n, 2.0f, map, out c)) { last = "no visible wall near " + p0.ToString("F2"); continue; }
                bool ok = true;
                foreach (var q in new[] { Vector2.zero, new Vector2(-w / 2 + 0.03f, -hgt / 2 + 0.03f), new Vector2(w / 2 - 0.03f, -hgt / 2 + 0.03f), new Vector2(-w / 2 + 0.03f, hgt / 2 - 0.03f), new Vector2(w / 2 - 0.03f, hgt / 2 - 0.03f) })
                {
                    var wp = c.point + right * q.x + Vector3.up * q.y;
                    RaycastHit h;
                    if (!Probe(wp + n * 0.6f, -n, 1.0f, map, out h)) { ok = false; last = "edge off the wall"; break; }
                    if (map[h.collider] != map[c.collider]) { ok = false; last = "covered by " + map[h.collider].name; break; }
                    if (Mathf.Abs(h.distance - 0.6f) > 0.03f) { ok = false; last = "not flat on " + map[h.collider].name; break; }
                }
                if (!ok) continue;
                at = c.point;
                return null;
            }
            return last;
        }
        finally { foreach (var g in temp) Object.DestroyImmediate(g); Physics.SyncTransforms(); }
    }

    // nearest hit among the temporary probe colliders only
    static bool Probe(Vector3 from, Vector3 dir, float dist, Dictionary<Collider, Renderer> map, out RaycastHit best)
    {
        best = default(RaycastHit); bool any = false;
        foreach (var h in Physics.RaycastAll(from, dir, dist, ~0, QueryTriggerInteraction.Collide))
            if (map.ContainsKey(h.collider) && (!any || h.distance < best.distance)) { best = h; any = true; }
        return any;
    }

    static void MakeAssets(out Material en, out Material pt, out Mesh[] qEN, out Mesh[] qPT)
    {
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/Art/IndustrialRebuild", "Posters");
        en = Mat("M_GamePower_EN", "Assets/Resources/UI/General/gamepower-ingles.jpeg");
        pt = Mat("M_GamePower_PT", "Assets/Resources/UI/General/gamepower-portugues.jpeg");
        qEN = new Mesh[9]; qPT = new Mesh[9];
        string path = Dir + "/GamePower_Quads.asset";
        var existing = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToDictionary(m => m.name);
        for (int i = 0; i < 9; i++)
        {
            qEN[i] = Quad("GamePower_EN_" + (i + 1), ColEN, RowEN, i, existing, path);
            qPT[i] = Quad("GamePower_PT_" + (i + 1), ColPT, RowPT, i, existing, path);
        }
        AssetDatabase.SaveAssets();
    }

    static Material Mat(string name, string sheet)
    {
        string p = Dir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (m) return m;
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(sheet);
        if (!tex) return null;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", new Color(0.86f, 0.85f, 0.82f));
        m.SetFloat("_Smoothness", 0.22f); // glossy magazine paper, a bit worn
        m.SetFloat("_Metallic", 0f);
        AssetDatabase.CreateAsset(m, p);
        return m;
    }

    static Mesh Quad(string name, int[,] cols, int[,] rows, int cell, Dictionary<string, Mesh> existing, string path)
    {
        const float inset = 3f, px = 1024f;
        int c = cell % 3, r = cell / 3;
        float x0 = cols[c, 0] + inset, x1 = cols[c, 1] - inset, y0 = rows[r, 0] + inset, y1 = rows[r, 1] - inset;
        float w = H * (x1 - x0) / (y1 - y0);
        Mesh m;
        if (!existing.TryGetValue(name, out m))
        {
            m = new Mesh { name = name };
            if (!System.IO.File.Exists(path)) AssetDatabase.CreateAsset(m, path); else AssetDatabase.AddObjectToAsset(m, path);
            existing[name] = m;
        }
        m.Clear();
        m.vertices = new[] { new Vector3(-w / 2, -H / 2, 0), new Vector3(-w / 2, H / 2, 0), new Vector3(w / 2, H / 2, 0), new Vector3(w / 2, -H / 2, 0) };
        m.uv = new[] { new Vector2(x0 / px, 1 - y1 / px), new Vector2(x0 / px, 1 - y0 / px), new Vector2(x1 / px, 1 - y0 / px), new Vector2(x1 / px, 1 - y1 / px) };
        m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
        EditorUtility.SetDirty(m);
        return m;
    }
}
