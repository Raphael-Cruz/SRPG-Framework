// Workers District - phase 4: the smith's stone forge, kitbashed, replacing the Meshy "StoneForge" (1.7 M triangles).
// Same spot in the forge yard (north-east corner, behind the smith): a stone back wall and a west wall, a raised hearth
// with a glowing coal bed under a stone arch, a hood and a chimney stack with a chimney top, the anvil on its stump in
// front of the smith (he swings his hammer down onto it), bellows by the hearth driven from the mill shaft, a coal heap,
// tools on the wall. The anvil and the bellows are small meshes of our own (no pack has them); the rest are kit pieces.
// The Meshy forge is only switched off (menu brings it back), nothing is deleted.
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class WorkersDistrictBuilder
{
    const string MeshyForgePath = "WorkersDistrictHouses/StoneForge";
    const string AnvilMesh = OutFolder + "/Meshes/SM_WD_Anvil.fbx";
    const string BellowsMesh = OutFolder + "/Meshes/SM_WD_Bellows.fbx";

    // forge layout in the yard frame (a along the north wall, b into the yard)
    const float HearthA = 21.6f, HearthW = 3.0f, BackB = 0.45f, HearthB0 = 0.75f, HearthB1 = 2.55f, HearthH = 0.85f;
    const float WestA = 16.7f, EastA = 24.9f, WallH = 3.2f;

    [MenuItem("Tools/Kirkestrand/Workers District/Forge Yard - Show Meshy Forge Again")]
    public static void MeshyForgeBackMenu()
    {
        var scene = EditorSceneManager.GetSceneByName("Kirkestrand");
        var f = FindInScene(scene, MeshyForgePath); if (f) f.SetActive(true);
        foreach (var r in scene.GetRootGameObjects()) if (r.name == ForgeInstance) r.SetActive(false);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    static GameObject FindInScene(UnityEngine.SceneManagement.Scene scene, string path)
    {
        int i = path.IndexOf('/'); string root = i < 0 ? path : path.Substring(0, i);
        foreach (var r in scene.GetRootGameObjects())
        {
            if (r.name != root) continue;
            if (i < 0) return r.gameObject;
            var t = r.transform.Find(path.Substring(i + 1)); if (t) return t.gameObject;
        }
        return null;
    }

    static void StoneForge(Life c, float f)
    {
        Vector3 U = YardU, N = YardN; const string G = "Forge Yard/Stone Forge";
        float h0 = HearthA - HearthW * 0.5f, h1 = HearthA + HearthW * 0.5f;
        // walls: back wall along the yard wall, a lower west wall closing the forge towards the arms corner
        ForgeRun(c, G, YP(WestA, BackB), YP(EastA, BackB), f, WallH, 0.7f);
        ForgeRun(c, G, YP(WestA, BackB), YP(WestA, 3.4f), f, 2.3f, 0.6f);
        // the raised hearth
        ForgeRun(c, G, YP(h0, (HearthB0 + HearthB1) * 0.5f), YP(h1, (HearthB0 + HearthB1) * 0.5f), f, HearthH, HearthB1 - HearthB0);
        // cheeks up to the hood, the hood front over the arch
        ForgeRun(c, G, YP(h0 - 0.1f, BackB), YP(h0 - 0.1f, HearthB1 + 0.2f), f, 4.3f, 0.5f);
        ForgeRun(c, G, YP(h1 + 0.1f, BackB), YP(h1 + 0.1f, HearthB1 + 0.2f), f, 4.3f, 0.5f);
        ForgeRun(c, G, YP(h0 - 0.35f, HearthB1 + 0.2f), YP(h1 + 0.35f, HearthB1 + 0.2f), f + 2.85f, 1.45f, 0.5f);
        ForgeRun(c, G, YP(h0 - 0.1f, (BackB + HearthB1) * 0.5f), YP(h1 + 0.1f, (BackB + HearthB1) * 0.5f), f + 3.6f, 0.75f, HearthB1 - BackB + 0.2f);
        // the stack and its chimney top
        float stackTop = f + 5.3f;
        ForgeRun(c, G, YP(HearthA - 0.75f, 1.25f), YP(HearthA + 0.75f, 1.25f), f + 4.3f, stackTop - (f + 4.3f), 1.3f);
        var top = Spawn(c, "SM_Chimney_02", G);
        if (top)
        {
            top.transform.rotation = Quaternion.LookRotation(N); top.transform.localScale = Vector3.one * 1.05f;
            foreach (var r in top.GetComponentsInChildren<Renderer>(true)) r.sharedMaterials = System.Array.ConvertAll(r.sharedMaterials, Sooty);
            Sit(top, YP(HearthA, 1.25f) + Vector3.up * (stackTop - 0.05f));
        }
        _forgeChimneyTop = top ? new Vector3(YP(HearthA, 1.25f).x, BB(top).max.y + 0.2f, YP(HearthA, 1.25f).z) : YP(HearthA, 1.25f) + Vector3.up * (stackTop + 0.3f);
        // the arch over the hearth mouth
        var arch = Spawn(c, "SM_StoneEntranceArch_01", G);
        if (arch)
        {
            arch.transform.rotation = Quaternion.LookRotation(N);
            float s = (HearthW + 0.55f) / 4.68f; arch.transform.localScale = Vector3.one * s;
            Sit(arch, YP(HearthA, HearthB1 + 0.25f) + Vector3.up * f);
        }
        // coal bed: a flattened heap with glowing embers
        var coalMat = ForgeMat("M_WD_Coal", new Color(0.06f, 0.05f, 0.05f), 0.15f, 0f, new Color(1f, 0.32f, 0.06f) * 1.6f);
        var bed = Spawn(c, "SM_Mudpile", G);
        if (bed)
        {
            FitTo(bed, new Vector3(HearthW - 0.6f, 0.22f, HearthB1 - HearthB0 - 0.4f), U);
            Sit(bed, YP(HearthA, (HearthB0 + HearthB1) * 0.5f) + Vector3.up * (f + HearthH - 0.08f));
            foreach (var r in bed.GetComponentsInChildren<Renderer>(true)) r.sharedMaterials = new[] { coalMat };
        }
        _forgeHearth = YP(HearthA, (HearthB0 + HearthB1) * 0.5f + 0.4f) + Vector3.up * (f + HearthH + 0.55f);
        // coal heap beside the hearth (dark, no glow)
        var coalDark = ForgeMat("M_WD_CoalHeap", new Color(0.07f, 0.065f, 0.06f), 0.25f, 0f, Color.black);
        var heap = Spawn(c, "SM_Mudpile", G);
        if (heap)
        {
            FitTo(heap, new Vector3(1.3f, 0.6f, 1.4f), U);
            Sit(heap, YP(h1 + 1.2f, 1.6f) + Vector3.up * f);
            foreach (var r in heap.GetComponentsInChildren<Renderer>(true)) r.sharedMaterials = new[] { coalDark };
        }
        // bellows on a low trestle west of the hearth, nozzle into the hearth side
        var iron = ForgeMat("M_WD_Iron", new Color(0.13f, 0.13f, 0.14f), 0.42f, 0.85f, Color.black);
        var bellows = Model(c, BellowsMesh, G);
        if (bellows)
        {
            SetMats(bellows, ("M_WD_BellowsWood", ForgeMat("M_WD_BellowsWood", new Color(0.30f, 0.19f, 0.11f), 0.22f, 0f, Color.black)), ("M_WD_Leather", ForgeMat("M_WD_Leather", new Color(0.2f, 0.12f, 0.07f), 0.3f, 0f, Color.black)), ("M_WD_Iron", iron));
            bellows.transform.rotation = Quaternion.LookRotation(-N, Vector3.up);   // model X (nozzle) -> +U
            bellows.transform.localScale *= 1.5f;
            Sit(bellows, YP(h0 - 1.35f, 1.35f) + Vector3.up * (f + 0.45f));
            var tr = Spawn(c, "SM_bench", G);
            if (tr) { FitTo(tr, new Vector3(1.4f, 0.45f, 0.6f), U); Sit(tr, YP(h0 - 1.35f, 1.35f) + Vector3.up * f); }
        }
        // the anvil on its stump, in front of the smith
        var smith = GameObject.Find("NPC`S/BlackSmith");
        Vector3 face = smith ? Flat3(smith.transform.forward) : N;
        Vector3 at = smith ? smith.transform.position + face * 0.85f : YP(19.4f, 5.1f);
        var stump = Spawn(c, "SM_ChoppingLog_AA", G);
        float anvilBase = f + 0.45f;
        if (stump) { stump.transform.localScale = new Vector3(2.3f, 1.4f, 2.3f); Sit(stump, new Vector3(at.x, f, at.z)); anvilBase = BB(stump).max.y; }
        var anvil = Model(c, AnvilMesh, G);
        if (anvil)
        {
            SetMats(anvil, ("M_WD_Iron", iron));
            anvil.transform.rotation = Quaternion.LookRotation(-Vector3.Cross(Vector3.up, face));   // model X (horn) -> smith's left
            anvil.transform.localScale *= 1.15f;
            Sit(anvil, new Vector3(at.x, anvilBase, at.z));
        }
        // tools on the west wall's inner face
        string[] tools = { "SM_Hammer_01", "SM_Hammer_03", "SM_Hammer_02" };
        for (int i = 0; i < tools.Length; i++)
        {
            var t = Spawn(c, tools[i], G); if (!t) continue;
            t.transform.rotation = Quaternion.LookRotation(Vector3.down, U) * Quaternion.Euler(0, 0, 90f);
            t.transform.localScale = Vector3.one * 1.6f;
            OnWall(t, YP(WestA + 0.32f, 1.3f + i * 0.45f), U, f + 1.25f);
        }
        var shelf = Spawn(c, "SM_Shelf01", G);
        if (shelf) { shelf.transform.rotation = Quaternion.LookRotation(N); OnWall(shelf, YP(WestA + 0.32f, 1.75f), U, f + 1.85f); }
        var pot = Spawn(c, "SM_Pot_Steel", G);
        if (pot && shelf) Sit(pot, new Vector3(BB(shelf).center.x, BB(shelf).max.y, BB(shelf).center.z));
        GameObject sign = null;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
            if (t.name == "SM_MetalSign_01" && Flat(t.position - YP(WestA, 4.3f)) < 3f) { sign = t.gameObject; break; }
        if (sign)
        {
            var sb = BB(sign);
            var post = Spawn(c, "SM_WoodBeam_01", G);
            if (post)
            {
                post.transform.rotation = Quaternion.LookRotation(N);
                float hgt = sb.max.y + 0.25f - f; post.transform.localScale = new Vector3(1.4f, hgt / 3f, 1.4f);
                Sit(post, YP(WestA, 3.45f) + Vector3.up * f); Solid(post);
            }
            var arm = Spawn(c, "SM_WoodBeam_01", G);
            if (arm)
            {
                arm.transform.rotation = Quaternion.FromToRotation(Vector3.up, N);
                arm.transform.localScale = new Vector3(1.2f, 2.0f / 3f, 1.2f);
                var ab = BB(arm); var want = new Vector3(sb.center.x, sb.max.y + 0.12f, sb.center.z);
                var p0 = YP(WestA, 3.45f); var dirN = N;
                var mid = new Vector3(p0.x, sb.max.y + 0.12f, p0.z) + dirN * 0.9f;
                arm.transform.position += mid - ab.center;
            }
        }
        // the shaft drop of the mill drive ends at the bellows: a short run through the west wall
        PipeLine(c, "SM_Pipe_Medium_01", 4f, 0.45f, YP(16.4f, 0.05f) + Vector3.up * (f + 0.9f), YP(h0 - 1.9f, 1.35f) + Vector3.up * (f + 0.9f), G);
    }

    static Vector3 _forgeHearth = new Vector3(-242.7f, 4.9f, -422.0f), _forgeChimneyTop = new Vector3(-242.6f, 9.7f, -422.4f);
    static readonly System.Collections.Generic.Dictionary<Material, Material> _soot = new System.Collections.Generic.Dictionary<Material, Material>();
    static Material Sooty(Material m)
    {
        if (!m) return m;
        if (_soot.TryGetValue(m, out var done)) return done;
        var path = MatFolder + "/" + m.name.Replace(" (Instance)", "") + "_Soot.mat";
        var s = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!s) { s = new Material(m); AssetDatabase.CreateAsset(s, path); }
        // kit shaders name the tint differently (URP Lit _BaseColor, Leartes graphs _BaseColor_Value)
        var soot = new Color(0.4f, 0.36f, 0.34f, 1f);
        foreach (var prop in new[] { "_BaseColor", "_BaseColor_Value", "_Color" })
            if (s.HasProperty(prop) && m.HasProperty(prop)) s.SetColor(prop, m.GetColor(prop) * soot);
        EditorUtility.SetDirty(s);
        _soot[m] = s; return s;
    }
    static Vector3 Flat3(Vector3 v) { v.y = 0; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward; }

    // stone courses between A and B (like the yard walls), any thickness, with one collider
    static void ForgeRun(Life c, string group, Vector3 A, Vector3 B, float bottom, float height, float thick, float pieceLen = 2.6f, float courseH = 1.4f)
    {
        var dir = B - A; dir.y = 0; float L = dir.magnitude; if (L < 0.3f) return; dir /= L;
        var run = new GameObject("Stone Run"); run.transform.SetParent(Group(c, group), false);
        run.transform.SetPositionAndRotation(new Vector3(A.x, bottom, A.z), Quaternion.LookRotation(dir));
        int n = Mathf.Max(1, Mathf.CeilToInt(L / pieceLen - 0.01f)); float len = L / n;
        int rows = Mathf.Max(1, Mathf.RoundToInt(height / courseH)); float rowH = height / rows;
        for (int r = 0; r < rows; r++)
            for (int k = 0; k < n; k++)
                Piece(run.transform, "SM_StoneWall", new Vector3(-0.03f * thick / 0.58f, rowH * r, len * k), 0f, new Vector3(thick / 0.58f, rowH / 1.01f, len / 2f));
        var bc = run.AddComponent<BoxCollider>();
        bc.center = new Vector3(0, height * 0.5f, L * 0.5f); bc.size = new Vector3(thick, height, L);
    }

    // scale a prop so its bounds match size (x along 'along', z across it)
    static void FitTo(GameObject g, Vector3 size, Vector3 along)
    {
        g.transform.rotation = Quaternion.LookRotation(Vector3.Cross(along, Vector3.up) * -1f);
        g.transform.localScale = Vector3.one;
        var b = BB(g);
        var right = g.transform.right; float sx = Mathf.Abs(right.x) * b.size.x + Mathf.Abs(right.z) * b.size.z;
        var fwd = g.transform.forward; float sz = Mathf.Abs(fwd.x) * b.size.x + Mathf.Abs(fwd.z) * b.size.z;
        g.transform.localScale = new Vector3(size.x / Mathf.Max(0.01f, sx), size.y / Mathf.Max(0.01f, b.size.y), size.z / Mathf.Max(0.01f, sz));
    }

    static GameObject Model(Life c, string path, string group)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (!pf) { c.log.AppendLine("missing model " + path); return null; }
        var g = (GameObject)PrefabUtility.InstantiatePrefab(pf);
        PrefabUtility.UnpackPrefabInstance(g, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        g.transform.SetParent(Group(c, group), false);
        return g;
    }

    static void SetMats(GameObject g, params (string name, Material mat)[] map)
    {
        foreach (var r in g.GetComponentsInChildren<Renderer>(true))
        {
            var ms = r.sharedMaterials;
            for (int i = 0; i < ms.Length; i++)
                foreach (var (n, m) in map)
                    if (ms[i] && ms[i].name.StartsWith(n)) ms[i] = m;
            r.sharedMaterials = ms;
        }
    }

    static Material WoodMat()
    {
        var pf = PropPrefab("SM_Table");
        var r = pf ? pf.GetComponentInChildren<Renderer>() : null;
        return r ? Tinted(r.sharedMaterial) : ForgeMat("M_WD_BellowsWood", new Color(0.32f, 0.22f, 0.14f), 0.2f, 0f, Color.black);
    }

    static Material ForgeMat(string name, Color baseColor, float smooth, float metal, Color emission)
    {
        var path = MatFolder + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", baseColor); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
        if (emission.maxColorComponent > 0f)
        {
            m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
}
