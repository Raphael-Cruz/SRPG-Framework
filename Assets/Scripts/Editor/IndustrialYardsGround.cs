using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Suggestions 5 + 6 for the Industrial district, own root "Industrial Yards and Ground (Fill)" in Kirkestrand_Industrial.
/// Nothing existing is moved, switched off or deleted; Remove destroys the root only.
///  5. Yards: coal heap + ore heap + a wooden derrick crane in the empty cobbled pocket behind the upper street's south wall
///     (x -257..-247, z -280..-284), a scrap pile at the east dead end of the lower street (north side, rails left clear).
///     (The Armory yard and the lower street's north side are already dressed by hand - left alone.)
///  6. Ground: soot stains in front of the furnace mouths and under the coal tub, extra puddles (copies of the upper-street puddle
///     meshes) on both streets, weed tufts in the curb joints and at the wall bases.
/// Box meshes go to UpperStreetMeshes as US_Yard_*.
/// </summary>
public static partial class IndustrialUpperStreetFill
{
    const string YardRoot = "Industrial Yards and Ground (Fill)";

    [MenuItem("SRPG/Additions/Industrial - Yards and Ground Build")]
    public static void YardsBuildMenu() { Debug.Log("[YardsGround] " + BuildYards()); }
    [MenuItem("SRPG/Additions/Industrial - Yards and Ground Remove")]
    public static void YardsRemoveMenu() { Debug.Log("[YardsGround] " + RemoveYards()); }

    static Material soot;
    static System.Random rnd;

    public static string BuildYards()
    {
        var s = SceneManager.GetSceneByName("Kirkestrand_Industrial");
        if (!s.isLoaded) return "Kirkestrand_Industrial is not open";
        if (s.GetRootGameObjects().Any(r => r.name == YardRoot)) return "already built (Remove first)";
        var street = s.GetRootGameObjects().FirstOrDefault(r => r.name == "Industrial Upper Street");
        var puddles = street ? street.transform.Find("Dressing/Puddles") : null;
        if (!puddles) return "Industrial Upper Street/Dressing/Puddles not found (puddle meshes are copied from there)";

        log = new System.Text.StringBuilder(); meshN = 0; meshPrefix = "US_Yard_"; rnd = new System.Random(1907); pud = null;
        wood = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/IR_DoorWood.mat");
        iron = DarkIron(); coal = CoalMaterial();
        soot = SootMaterial(puddles);

        var root = new GameObject(YardRoot); Undo.RegisterCreatedObjectUndo(root, "Yards and Ground");
        SceneManager.MoveGameObjectToScene(root, s);
        Yards(Group(root.transform, "Yards"));
        Ground(Group(root.transform, "Ground Detail"), puddles);
        EditorSceneManager.MarkSceneDirty(s);
        return "built" + log;
    }

    public static string RemoveYards()
    {
        var s = SceneManager.GetSceneByName("Kirkestrand_Industrial");
        var r = s.isLoaded ? s.GetRootGameObjects().FirstOrDefault(g => g.name == YardRoot) : null;
        if (!r) return "nothing to remove";
        Undo.DestroyObjectImmediate(r); EditorSceneManager.MarkSceneDirty(s);
        return "removed";
    }

    // ------------------------------------------------------------------ 5. yards
    static void Yards(Transform g)
    {
        // coal yard in the empty cobbled pocket between the upper street's south wall (z -280) and the hall behind it
        // (wall at x -260); the two hall doors (x -259..-257 and -252.7..-250.4, z -286) keep a clear path
        var cy = Group(g, "Coal Yard");
        float cx = -255.2f, cz = -281.9f, y = GY(cx, cz);
        Heap(cy, "Coal Heap", new Vector3(cx, y, cz), new Vector3(3.6f, 1.7f, 2.8f), PileMat("M_IND_CoalPile", new Color(0.02f, 0.02f, 0.022f, 0), 0.35f), 8);
        Heap(cy, "Ore Heap", new Vector3(-249.0f, GY(-249f, -281.9f), -281.9f), new Vector3(2.8f, 1.4f, 2.6f), PileMat("M_IND_OrePile", new Color(0.36f, 0.14f, 0.06f, 0), 0.7f), 6);
        Stain(cy, "Coal Dust", new Vector3(cx, y + 0.02f, cz), 30, 1.0f);
        Derrick(Group(cy, "Derrick Crane"), new Vector3(-251.9f, GY(-251.9f, -281.0f), -281.0f), new Vector3(cx, 0, cz));
        P(cy, FWT + "SM_Bucket01", new Vector3(-253.0f, y, -283.4f), 0, Vector3.one);

        // scrap at the east dead end of the lower street, along the north wall (rails at z -307 and south kept clear)
        var sc = Group(g, "Scrap Pile");
        float sx = -203.6f, sz = -305.2f; y = GY(sx, sz);
        P(sc, DV + "SM_WagonBroken", new Vector3(sx, y, sz), 0, Vector3.one);
        P(sc, LS + "SpanishCottage/HDRP/Art/Prefabs/SM_Metal_Sheet_B", new Vector3(-206.4f, y + 0.12f, -305.3f), 90, Vector3.one * 0.6f, Quaternion.Euler(0, 0, 5));
        P(sc, DV + "SM_WagonWheel", new Vector3(-201.2f, y + 0.62f, -304.35f), 0, Vector3.one * 0.9f, Quaternion.Euler(-75, 0, 0));
        P(sc, DV + "SM_WagonWheel", new Vector3(-200.9f, y + 0.05f, -305.6f), 30, Vector3.one * 0.8f);
        Beam(sc, new Vector3(-202.4f, y, -306.15f));
        Stain(sc, "Rust Stain", new Vector3(sx, y + 0.02f, sz), 0, 0.9f);
        log.Append(", yards");
    }

    // a heap: the DemonicVillage mud-pile mesh (6 x 1.7 x 6 m, LODs) scaled to size and re-tinted, plus loose rocks round the foot
    static void Heap(Transform t, string name, Vector3 foot, Vector3 size, Material mat, int lumps)
    {
        var h = Group(t, name);
        P(h, DV + "SM_Mudpile", foot, (float)rnd.NextDouble() * 360f, new Vector3(size.x / 5.95f, size.y / 1.5f, size.z / 6.06f));
        var pile = h.GetChild(h.childCount - 1);
        foreach (var r in pile.GetComponentsInChildren<Renderer>()) { Undo.RecordObject(r, "Yards and Ground"); r.sharedMaterials = r.sharedMaterials.Select(_ => mat).ToArray(); }
        string[] rocks = { DV + "SM_rock01", DV + "SM_rock02", DV + "SM_rock03", DV + "SM_rock04" };
        for (int i = 0; i < lumps; i++)
        {
            float a = (float)rnd.NextDouble() * Mathf.PI * 2, r = 0.42f + (float)rnd.NextDouble() * 0.12f, sc = 1.0f + (float)rnd.NextDouble() * 1.2f;
            P(h, rocks[rnd.Next(rocks.Length)], foot + new Vector3(Mathf.Cos(a) * size.x * r, 0, Mathf.Sin(a) * size.z * r), rnd.Next(360), Vector3.one * sc);
            foreach (var rr in h.GetChild(h.childCount - 1).GetComponentsInChildren<Renderer>()) rr.sharedMaterials = rr.sharedMaterials.Select(_ => mat).ToArray();
        }
        // collider so the player walks round it
        var c = Undo.AddComponent<CapsuleCollider>(h.gameObject); c.direction = 0;
        c.center = foot - h.position + new Vector3(0, 0.4f, 0); c.radius = Mathf.Min(size.z, size.y) * 0.4f; c.height = size.x * 0.9f;
    }

    // copy of the mud-pile material with another albedo tint (keeps its texture, normal and roughness)
    static Material PileMat(string name, Color tint, float brightness)
    {
        var path = MatDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m) return m;
        m = new Material(AssetDatabase.LoadAssetAtPath<Material>(LS + "DemonicVillage/Art/Materials/M_Mudpile.mat")) { name = name };
        m.SetColor("_Albedo_Tint", tint);
        var ctl = m.GetColor("_Albedo_Controls"); ctl.r = brightness; m.SetColor("_Albedo_Controls", ctl);
        AssetDatabase.CreateAsset(m, path); return m;
    }

    // wooden derrick: crossed sills, mast, two side stays, a jib reaching over the coal heap, rope, hook and a hanging skip
    static void Derrick(Transform t, Vector3 foot, Vector3 over)
    {
        float mastH = 7.5f;
        Box(t, "Sill X", foot + new Vector3(0, 0.15f, 0), new Vector3(3.2f, 0.3f, 0.3f), wood, 1f, false);
        Box(t, "Sill Z", foot + new Vector3(0, 0.15f, -0.4f), new Vector3(0.3f, 0.3f, 2.0f), wood, 1f, false);
        var top = foot + Vector3.up * mastH;
        Box(t, "Mast", foot + Vector3.up * (mastH / 2), new Vector3(0.36f, mastH, 0.36f), wood, 1f, true);
        Box(t, "Mast Cap", top + Vector3.up * 0.1f, new Vector3(0.5f, 0.2f, 0.5f), iron, 1f, false);
        Strut(t, "Stay West", foot + new Vector3(-1.5f, 0.3f, 0), top - Vector3.up * 1.2f, 0.2f, wood);
        Strut(t, "Stay East", foot + new Vector3(1.5f, 0.3f, 0), top - Vector3.up * 1.2f, 0.2f, wood);
        // jib from low on the mast to a point above the heap
        var jibFoot = foot + Vector3.up * 1.6f;
        var flat = over - foot; flat.y = 0; var dir = flat.normalized;
        var tip = foot + dir * (flat.magnitude + 0.2f) + Vector3.up * 6.6f;
        Strut(t, "Jib", jibFoot, tip, 0.26f, wood);
        Strut(t, "Jib Tie", top, tip, 0.06f, iron);
        var hookY = foot.y + 3.4f;
        var hang = new Vector3(tip.x, hookY, tip.z);
        Strut(t, "Rope", tip, hang + Vector3.up * 0.3f, 0.04f, iron);
        Box(t, "Hook Block", hang + Vector3.up * 0.3f, new Vector3(0.2f, 0.3f, 0.12f), iron, 1f, false);
        // skip (iron bucket) of coal on the hook, chains to its rim
        var skip = hang - Vector3.up * 0.45f;
        Box(t, "Skip", skip, new Vector3(0.9f, 0.6f, 0.9f), iron, 1f, false);
        Box(t, "Skip Coal", skip + Vector3.up * 0.31f, new Vector3(0.8f, 0.04f, 0.8f), coal, 1f, false);
        Prim(t, PrimitiveType.Sphere, "Skip Coal Heap", skip + Vector3.up * 0.32f, Quaternion.identity, new Vector3(0.75f, 0.3f, 0.75f), coal);
        foreach (var sx in new[] { -0.4f, 0.4f })
            Strut(t, "Chain", hang + Vector3.up * 0.15f, skip + new Vector3(sx, 0.3f, 0), 0.025f, iron);
    }

    // a square beam between two points (box along its own z)
    static void Strut(Transform t, string name, Vector3 a, Vector3 b, float thick, Material mat)
    {
        var d = b - a;
        Box(t, name, (a + b) / 2, new Vector3(thick, thick, d.magnitude), mat, 1f, false, Quaternion.LookRotation(d.normalized, Mathf.Abs(d.normalized.y) > 0.99f ? Vector3.forward : Vector3.up));
    }

    // ------------------------------------------------------------------ 6. ground
    static Transform[] pud;
    static void Ground(Transform g, Transform puddles)
    {
        pud = puddles.Cast<Transform>().Where(p => p.GetComponent<MeshFilter>()).ToArray();
        var st = Group(g, "Soot Stains");
        foreach (var x in new[] { -266.4f, -224.9f, -216.6f }) Stain(st, "Soot (furnace mouth)", new Vector3(x, 7.155f, -262.7f), rnd.Next(360), 0.55f);
        Stain(st, "Soot (under coal tub)", new Vector3(-251.2f, 7.015f, -270f), 90, 0.75f);
        Stain(st, "Soot (by the brazier)", new Vector3(-234.4f, 7.155f, -263.0f), 40, 0.4f);

        var pu = Group(g, "Puddles");
        void Pud(int i, float x, float z, float y, float rot, float sc)
        {
            var src = pud[i % pud.Length];
            var o = new GameObject("Puddle (copy of " + src.name + ")"); Undo.RegisterCreatedObjectUndo(o, "Yards and Ground");
            o.transform.SetParent(pu, false); o.transform.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(0, rot, 0)); o.transform.localScale = Vector3.one * sc;
            o.AddComponent<MeshFilter>().sharedMesh = src.GetComponent<MeshFilter>().sharedMesh;
            o.AddComponent<MeshRenderer>().sharedMaterial = src.GetComponent<MeshRenderer>().sharedMaterial;
        }
        // upper street (clear of the wagons x -253..-243)
        Pud(2, -262.6f, -268.1f, 7.01f, 40, 0.8f);
        Pud(0, -234.2f, -273.0f, 7.01f, 200, 0.7f);
        Pud(3, -221.2f, -267.6f, 7.01f, 75, 0.75f);
        Pud(1, -209.5f, -272.8f, 7.01f, 300, 0.7f);
        // lower street (tram x -253.6..-243.5 left dry)
        foreach (var (i, x, z, r, s) in new[] { (4, -239.6f, -308.6f, 20f, 0.85f), (5, -228.4f, -306.2f, 110f, 0.8f), (6, -219.6f, -310.4f, 250f, 0.9f), (0, -207.6f, -306.0f, 160f, 0.7f), (2, -263.0f, -309.4f, 60f, 0.8f), (3, -232.0f, -311.4f, 330f, 0.6f) })
            Pud(i, x, z, GY(x, z) + 0.01f, r, s);

        // weeds: curb joints of the upper street, foot of the south wall pillars, lower wall and canal edge
        var wd = Group(g, "Weeds");
        string[] tufts = { DV + "SM_weed01", DV + "SM_Weed03", DV + "SM_Weed05", DV + "SM_Weed07", DV + "SM_Grass02" };
        void Tuft(float x, float y, float z)
        {
            var sc = 0.8f + (float)rnd.NextDouble() * 0.6f;
            P(wd, tufts[rnd.Next(tufts.Length)], new Vector3(x, y, z), rnd.Next(360), Vector3.one * sc);
        }
        for (float x = -267.5f; x < -217f; x += 3.2f + (float)rnd.NextDouble() * 2.4f)
            if (x < -253.5f || x > -243f) Tuft(x, ST, -266.2f);            // north curb, street side (wagons left clear)
        for (float x = -267.5f; x < -199f; x += 3.0f + (float)rnd.NextDouble() * 2.6f)
            if (x < -253.5f || x > -243f) Tuft(x, ST, -273.8f);            // south curb, street side
        foreach (var px in new[] { -266.9f, -262.1f, -257.2f, -252.5f, -247.8f, -243f, -238.1f, -233.4f, -226.9f, -221.8f, -216.1f, -210.3f, -205.3f, -200.5f })
            Tuft(px + (rnd.Next(2) == 0 ? -0.75f : 0.75f), W, -275.65f);   // at the foot of the south wall pillars
        for (float x = -233.5f; x < -200f; x += 3.5f + (float)rnd.NextDouble() * 2f)
            if (x < -215f || x > -208f) Tuft(x, GY(x, -304.1f), -304.1f);   // outside the lower wall, gate left clear
        for (float x = -268f; x < -200f; x += 4f + (float)rnd.NextDouble() * 2.5f)
            Tuft(x, GY(x, -312.7f), -312.7f);                                // canal edge
        log.Append(", ground");
    }

    // a soft dark stain: a puddle mesh with the soot material
    static void Stain(Transform t, string name, Vector3 pos, float rot, float sc)
    {
        var src = pud != null && pud.Length > 0 ? pud[rnd.Next(pud.Length)] : null;
        if (!src)
        {
            var s = SceneManager.GetSceneByName("Kirkestrand_Industrial");
            var st = s.GetRootGameObjects().First(r => r.name == "Industrial Upper Street").transform.Find("Dressing/Puddles");
            pud = st.Cast<Transform>().Where(p => p.GetComponent<MeshFilter>()).ToArray(); src = pud[0];
        }
        var o = new GameObject(name); Undo.RegisterCreatedObjectUndo(o, "Yards and Ground");
        o.transform.SetParent(t, false); o.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, rot, 0)); o.transform.localScale = Vector3.one * sc;
        o.AddComponent<MeshFilter>().sharedMesh = src.GetComponent<MeshFilter>().sharedMesh;
        o.AddComponent<MeshRenderer>().sharedMaterial = soot;
    }

    // ground height: highest terrain or "Ground" collider under the point (props ignored), 3.5 if none
    static float GY(float x, float z)
    {
        float best = float.MinValue;
        foreach (var h in Physics.RaycastAll(new Vector3(x, 12f, z), Vector3.down, 20f))
            if ((h.collider is TerrainCollider || h.collider.name.Contains("Ground")) && h.point.y > best) best = h.point.y;
        return best > float.MinValue ? best : 3.5f;
    }

    static Material Tint(string name, Color c, float smooth)
    {
        var path = MatDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m) return m;
        m = new Material(AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/IR_Iron.mat")) { name = name };
        m.SetColor("_BaseColor", c); if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
        AssetDatabase.CreateAsset(m, path); return m;
    }

    static Material SootMaterial(Transform puddles)
    {
        var path = MatDir + "/M_IND_Soot.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m) return m;
        var src = puddles.Cast<Transform>().Select(p => p.GetComponent<MeshRenderer>()).First(r => r).sharedMaterial;
        m = new Material(src) { name = "M_IND_Soot" };
        m.SetColor("_BaseColor", new Color(0.025f, 0.022f, 0.02f, 0.75f));
        m.SetFloat("_Smoothness", 0.05f); m.SetFloat("_Metallic", 0f);
        m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        AssetDatabase.CreateAsset(m, path); return m;
    }
}
