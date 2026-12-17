using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Canopy market stall on the north sidewalk of the Industrial upper street, in the bay between Furnace Hall
/// pilasters 2 and 3 (the bay without a furnace mouth). One object per piece: counter, top, 4 posts,
/// canvas canopy + front valance (M_Cloth_Red), goods from the Lakeside Town kit.
/// The first stall (the bare SM_Stall_01 frame) is switched off, not deleted; its crates move beside the new stall.
/// Remove destroys the "Canopy Stall" group and switches the old frame back on.
/// </summary>
public static class IndustrialUpperStreetStall
{
    const string MeshDir = "Assets/Art/IndustrialRebuild/UpperStreetMeshes";
    const string MLT = "Assets/LeartesStudios/MedievalLakesideTown/HDRP/Art/Prefabs/";
    const float W = 7.14f;                     // sidewalk
    const float X0 = -262.7f, X1 = -258.9f;    // between pilaster 2 (-263.64) and 3 (-258.03)
    const float ZB = -261.95f, ZF = -264.35f;  // back (wall) / front posts

    [MenuItem("SRPG/Additions/Industrial - Upper Street (Reference) - Canopy Stall Build")]
    public static void BuildMenu() { Debug.Log("[Stall] " + Build()); }
    [MenuItem("SRPG/Additions/Industrial - Upper Street (Reference) - Canopy Stall Remove (restore)")]
    public static void RemoveMenu() { Debug.Log("[Stall] " + Remove()); }

    static Transform StallGroup()
    {
        var s = SceneManager.GetSceneByName("Kirkestrand_Industrial");
        var root = s.GetRootGameObjects().FirstOrDefault(g => g.name == "Industrial Upper Street");
        return root ? root.transform.Find("Dressing/Market Stall") : null;
    }

    public static string Build()
    {
        var ms = StallGroup(); if (!ms) return "no Market Stall group";
        if (ms.Find("Canopy Stall")) return "already built";
        if (!AssetDatabase.IsValidFolder(MeshDir)) AssetDatabase.CreateFolder("Assets/Art/IndustrialRebuild", "UpperStreetMeshes");
        var wood = AssetDatabase.LoadAssetAtPath<Material>("Assets/LeartesStudios/MedievalLakesideTown/HDRP/Art/Materials/M_Wood.mat");
        var cloth = AssetDatabase.LoadAssetAtPath<Material>("Assets/LeartesStudios/MedievalLakesideTown/HDRP/Art/Materials/M_Cloth_Red.mat");

        var g = new GameObject("Canopy Stall"); Undo.RegisterCreatedObjectUndo(g, "Stall"); g.transform.SetParent(ms, false);
        var t = g.transform;
        float cx = (X0 + X1) / 2, wx = X1 - X0;

        // posts: back ones taller (canopy slopes toward the street)
        float yBack = W + 2.75f, yFront = W + 2.25f;
        foreach (var (x, z, ptop, n) in new[] { (X0 + 0.06f, ZB, yBack, "Post Back West"), (X1 - 0.06f, ZB, yBack, "Post Back East"), (X0 + 0.06f, ZF, yFront, "Post Front West"), (X1 - 0.06f, ZF, yFront, "Post Front East") })
            Box(t, n, new Vector3(x, (W + ptop) / 2, z), new Vector3(0.1f, ptop - W, 0.1f), wood, 1f, true);
        // front and back rails under the canopy
        Box(t, "Rail Front", new Vector3(cx, yFront - 0.05f, ZF), new Vector3(wx, 0.1f, 0.1f), wood, 1f, false);
        Box(t, "Rail Back", new Vector3(cx, yBack - 0.05f, ZB), new Vector3(wx, 0.1f, 0.1f), wood, 1f, false);

        // canopy: one sloped cloth panel overhanging the front by 0.45, plus a front valance
        float z0 = ZB + 0.05f, z1 = ZF - 0.45f, y0 = yBack + 0.04f, y1 = yFront + 0.04f - (0.45f * (yBack - yFront) / (ZB - ZF));
        float len = new Vector2(z0 - z1, y0 - y1).magnitude, ang = Mathf.Atan2(y0 - y1, z0 - z1) * Mathf.Rad2Deg;
        Box(t, "Canopy", new Vector3(cx, (y0 + y1) / 2, (z0 + z1) / 2), new Vector3(wx + 0.5f, 0.03f, len), cloth, 1.5f, false, Quaternion.Euler(-ang, 0, 0));
        Box(t, "Canopy Valance", new Vector3(cx, y1 - 0.17f, z1 - 0.01f), new Vector3(wx + 0.5f, 0.34f, 0.02f), cloth, 1.5f, false);

        // counter along the front
        Box(t, "Counter", new Vector3(cx, W + 0.45f, ZF + 0.45f), new Vector3(wx - 0.3f, 0.9f, 0.7f), wood, 1.2f, true);
        Box(t, "Counter Top", new Vector3(cx, W + 0.93f, ZF + 0.42f), new Vector3(wx - 0.15f, 0.06f, 0.85f), wood, 1.2f, false);

        // goods on the counter
        float top = W + 0.96f;
        P(t, "SM_basket01", new Vector3(cx - 1.2f, top, ZF + 0.45f), 10);
        P(t, "SM_BasketCloth01", new Vector3(cx - 0.4f, top, ZF + 0.4f), -20);
        P(t, "SM_Bread", new Vector3(cx + 0.35f, top, ZF + 0.5f), 30);
        P(t, "SM_Bread", new Vector3(cx + 0.5f, top, ZF + 0.35f), 75);
        P(t, "SM_basket02", new Vector3(cx + 1.2f, top, ZF + 0.45f), 0);
        // stock under the canopy
        P(t, "SM_SackSet01_LOD0", new Vector3(cx - 1.1f, W, ZB - 0.5f), 0);
        P(t, "SM_Box_fabric_1_01", new Vector3(cx + 1.0f, W, ZB - 0.45f), 90);

        // switch the bare frame off; move the old crates beside the new stall
        var log = "canopy stall built";
        foreach (Transform c in ms)
        {
            if (c.name == "SM_Stall_01" && c.gameObject.activeSelf) { Undo.RecordObject(c.gameObject, "Stall"); c.gameObject.SetActive(false); log += ", old SM_Stall_01 switched off"; }
            if (c.name == "SM_Crate_01" && c.position.z < -263.5f && c.position.x < -262f)
            { Undo.RecordObject(c, "Stall"); c.position = new Vector3(c.position.x + 4.95f, c.position.y, c.position.z + 1.5f); log += ", crate moved"; }
        }
        EditorSceneManager.MarkSceneDirty(ms.gameObject.scene);
        return log;
    }

    public static string Remove()
    {
        var ms = StallGroup(); if (!ms) return "no group";
        var c = ms.Find("Canopy Stall"); if (c) Undo.DestroyObjectImmediate(c.gameObject);
        foreach (Transform k in ms)
        {
            if (k.name == "SM_Stall_01") { Undo.RecordObject(k.gameObject, "Stall"); k.gameObject.SetActive(true); }
            if (k.name == "SM_Crate_01" && k.position.z > -262.6f && k.position.x > -258.5f)
            { Undo.RecordObject(k, "Stall"); k.position = new Vector3(k.position.x - 4.95f, k.position.y, k.position.z - 1.5f); }
        }
        EditorSceneManager.MarkSceneDirty(ms.gameObject.scene);
        return "canopy stall removed, old frame back on";
    }

    static void P(Transform parent, string prefab, Vector3 pos, float rotY)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(MLT + prefab + ".prefab"); if (!pf) { Debug.LogWarning("missing " + prefab); return; }
        var g = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent.gameObject.scene);
        Undo.RegisterCreatedObjectUndo(g, "Stall"); g.transform.SetParent(parent, false);
        g.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, rotY, 0));
    }

    static int meshN;
    static void Box(Transform parent, string name, Vector3 center, Vector3 size, Material mat, float tile, bool collider, Quaternion? rot = null)
    {
        var h = size * 0.5f; var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tr = new List<int>();
        void Face(Vector3 nrm, Vector3 u, Vector3 w, float su, float sw)
        {
            int i = v.Count; var c = Vector3.Scale(nrm, h); var hu = u * (su / 2); var hw = w * (sw / 2);
            v.Add(c - hu - hw); v.Add(c + hu - hw); v.Add(c + hu + hw); v.Add(c - hu + hw);
            for (int k = 0; k < 4; k++) n.Add(nrm);
            uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(su / tile, 0)); uv.Add(new Vector2(su / tile, sw / tile)); uv.Add(new Vector2(0, sw / tile));
            tr.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });   // clockwise seen from outside (Unity front face)
        }
        Face(Vector3.back, Vector3.left, Vector3.up, size.x, size.y); Face(Vector3.forward, Vector3.right, Vector3.up, size.x, size.y);
        Face(Vector3.left, Vector3.forward, Vector3.up, size.z, size.y); Face(Vector3.right, Vector3.back, Vector3.up, size.z, size.y);
        Face(Vector3.up, Vector3.left, Vector3.forward, size.x, size.z); Face(Vector3.down, Vector3.right, Vector3.forward, size.x, size.z);
        var m = new Mesh { name = "US_Stall_" + name.Replace(' ', '_') + "_" + (++meshN) };
        m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tr, 0); m.RecalculateTangents(); m.RecalculateBounds();
        AssetDatabase.CreateAsset(m, AssetDatabase.GenerateUniqueAssetPath($"{MeshDir}/{m.name}.asset"));
        var g = new GameObject(name); Undo.RegisterCreatedObjectUndo(g, "Stall");
        g.transform.SetParent(parent, false); g.transform.SetPositionAndRotation(center, rot ?? Quaternion.identity);
        g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterial = mat;
        if (collider) g.AddComponent<BoxCollider>().size = size;
    }
}
