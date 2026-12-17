using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Scenery around Kirkestrand: rock cliffs with fortress walls and towers on top, so the city reads as a valley
// inside a fortress. Pure backdrop: nothing here is walkable, no colliders.
// Kitbashed from meshes: Old Sea Port towers/walls (URP material of our own) and FireWatchTower cliffs.
// A rebuild switches the previous root off and renames it "(old)" - nothing is deleted.
public static class FortressBackdropBuilder
{
    const string SceneName = "Kirkestrand";
    const string RootName = "Fortress Backdrop (West Test)";
    const string StoneMat = "Assets/Materials/Fortress/M_Fortress_Stone_URP.mat";

    const string TowerFbx = "Assets/Old Sea Port/prefabs/tower.prefab";
    const string TowerShortFbx = "Assets/Old Sea Port/prefabs/tower_short.prefab";
    const string WallFbx = "Assets/Old Sea Port/prefabs/brick_wall_1.prefab";
    const string Cliff1 = "Assets/LeartesStudios/FireWatchTower/HDRP/Art/Prefabs/SM_Big_Cliff_1.prefab";
    const string Cliff2 = "Assets/LeartesStudios/FireWatchTower/HDRP/Art/Prefabs/SM_Big_Cliff_2.prefab";
    const string StoneBig = "Assets/LeartesStudios/FireWatchTower/HDRP/Art/Prefabs/SM_Big_Stone_1.prefab";

    // west test: the cliff line runs north-south behind the Abandoned District
    const float CliffX = -545f;
    const float ZStart = -520f, ZEnd = -250f;

    struct Piece { public Mesh mesh; public Material[] mats; public Quaternion rot; public Vector3 scale; }

    [MenuItem("SRPG/Fortress Backdrop/Build West Test")]
    public static void BuildMenu() { Debug.Log(Build()); }

    public static string Build()
    {
        Scene scene = SceneManager.GetSceneByName(SceneName);
        if (!scene.isLoaded) return "Kirkestrand is not loaded";

        Material stone = StoneMaterial();
        Piece tower = Load(TowerFbx, stone), towerShort = Load(TowerShortFbx, stone), wall = Load(WallFbx, stone);
        Piece c1 = Load(Cliff1, null), c2 = Load(Cliff2, null), sb1 = Load(StoneBig, null);

        foreach (GameObject g in scene.GetRootGameObjects())
            if (g.name == RootName) { g.SetActive(false); g.name = RootName + " (old)"; }

        var root = new GameObject(RootName);
        SceneManager.MoveGameObjectToScene(root, scene);
        var rocks = new GameObject("Cliffs").transform; rocks.SetParent(root.transform, false);
        var fort = new GameObject("Fortress").transform; fort.SetParent(root.transform, false);

        var rng = new System.Random(7);
        var temp = new List<Collider>();

        // ground under the cliffs: the outer landscape mesh has no collider, give it a temporary one to sample
        foreach (MeshFilter mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude))
            if (mf.gameObject.scene == scene && mf.name.StartsWith("Landscape") && mf.GetComponent<Collider>() == null)
                temp.Add(mf.gameObject.AddComponent<MeshCollider>());
        Physics.SyncTransforms();

        // 1) the cliff wall: big blocks, turned at random, two rows so the face is not a flat line
        int n = 0;
        for (float z = ZStart; z <= ZEnd; z += 36f)
        {
            float x = CliffX + (float)(rng.NextDouble() * 10 - 5);
            float ground = GroundY(x, z, -10f);
            float s = 3.0f + (float)rng.NextDouble() * 0.6f;
            float yaw = 90f * rng.Next(4) + (float)(rng.NextDouble() * 30 - 15);
            // the ends of the test stretch step down, so it does not stop like a cut block
            float t = (z - ZStart) / (ZEnd - ZStart);
            float endFall = Mathf.Clamp01(Mathf.Min(t, 1f - t) * 5f);
            float stretchY = Mathf.Lerp(0.45f, 1.1f + (float)rng.NextDouble() * 0.6f, endFall);
            Place(c1, rocks, "Cliff " + n++, new Vector3(x - 10f, ground - 4f, z), yaw, s, true, new Vector3(1f, stretchY, 1f));
            // front pillars break the line and hide the joins
            float zp = z + 18f + (float)(rng.NextDouble() * 6 - 3);
            float xp = CliffX + 26f + (float)(rng.NextDouble() * 8);
            float sp = 4.0f + (float)rng.NextDouble() * 1.2f;
            Place(c2, rocks, "Pillar " + n++, new Vector3(xp, GroundY(xp, zp, -10f) - 3f, zp), (float)(rng.NextDouble() * 360), sp, true);
            // boulders at the foot
            float xb = CliffX + 40f + (float)(rng.NextDouble() * 10);
            float zb = z + (float)(rng.NextDouble() * 30);
            Place(sb1, rocks, "Foot " + n++, new Vector3(xb, GroundY(xb, zb, -10f) - 1.5f, zb), (float)(rng.NextDouble() * 360), 1.4f + (float)rng.NextDouble() * 0.8f, true);
        }

        // the cliff tops are measured on the placed rocks themselves
        foreach (MeshFilter mf in rocks.GetComponentsInChildren<MeshFilter>()) temp.Add(mf.gameObject.AddComponent<MeshCollider>());
        Physics.SyncTransforms();

        // 2) the fortress on top: towers at both ends and the middle, a curtain wall between them
        float fx = CliffX + 14f;   // near the front edge, so the walls show from the streets
        float zA = ZStart + 40f, zB = ZEnd - 30f, zM = 0.5f * (zA + zB);
        var towerTops = new List<Vector3>();
        foreach (float tz in new[] { zA, zM, zB })
        {
            float top = TopY(fx, tz, 4f);
            Piece p = tz == zM ? towerShort : tower;
            float s = tz == zM ? 3.6f : 3.4f;
            Place(p, fort, "Tower " + towerTops.Count, new Vector3(fx, top - 3f, tz), 90f * rng.Next(4), s, false);
            towerTops.Add(new Vector3(fx, top, tz));
        }

        const float WallScale = 4.5f;
        float segLen = 5f * WallScale * 0.96f;   // a hair of overlap between segments
        int w = 0;
        for (float z = zA + 8f; z + segLen <= zB - 6f; z += segLen)
        {
            // the segment sits on the lowest rock under it, sunk in so it never floats
            float y = Mathf.Min(TopY(fx, z, 2f), Mathf.Min(TopY(fx, z + segLen * 0.5f, 2f), TopY(fx, z + segLen, 2f)));
            // the mesh runs along local +X from its pivot: turn it to run along +Z
            GameObject seg = Place(wall, fort, "Wall " + w++, new Vector3(fx, y - 3f, z), -90f, WallScale, false);
            // whichever way the pack's pivot points, line the segment up so it spans z .. z + length
            Bounds b = seg.GetComponent<MeshRenderer>().bounds;
            seg.transform.position += new Vector3(fx - b.center.x, 0f, z - b.min.z);
        }

        foreach (Collider c in temp) if (c != null) Object.DestroyImmediate(c);

        EditorSceneManager.MarkSceneDirty(scene);
        int tris = 0, draws = 0;
        foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>()) { tris += r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3; draws += r.sharedMaterials.Length; }
        return "fortress test: rocks " + rocks.childCount + ", fortress pieces " + fort.childCount + ", triangles " + tris + ", draws " + draws;
    }

    static float GroundY(float x, float z, float fallback)
    {
        float best = float.MinValue;
        foreach (RaycastHit h in Physics.RaycastAll(new Vector3(x, 300f, z), Vector3.down, 600f))
            if (h.collider is TerrainCollider || h.collider.name.StartsWith("Landscape")) best = Mathf.Max(best, h.point.y);
        return best == float.MinValue ? fallback : best;
    }

    // highest rock surface around (x, z) - several rays so a crack between blocks does not read as a hole
    static float TopY(float x, float z, float r)
    {
        float best = float.MinValue;
        foreach (Vector2 o in new[] { Vector2.zero, new Vector2(r, 0), new Vector2(-r, 0), new Vector2(0, r), new Vector2(0, -r) })
            foreach (RaycastHit h in Physics.RaycastAll(new Vector3(x + o.x, 300f, z + o.y), Vector3.down, 600f))
                if (h.collider.transform.parent != null && h.collider.transform.parent.name == "Cliffs") best = Mathf.Max(best, h.point.y);
        return best == float.MinValue ? 40f : best;
    }

    static GameObject Place(Piece p, Transform parent, string name, Vector3 pos, float yaw, float scale, bool shadows, Vector3 stretch = default)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.position = pos;
        g.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * p.rot;
        g.transform.localScale = Vector3.Scale(p.scale * scale, stretch == Vector3.zero ? Vector3.one : stretch);
        g.AddComponent<MeshFilter>().sharedMesh = p.mesh;
        var mr = g.AddComponent<MeshRenderer>();
        mr.sharedMaterials = p.mats;
        mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.On;   // both cast for now (tuning)
        mr.receiveShadows = true;
        GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic);
        // pos.y is where the piece's bottom goes, whatever the mesh pivot
        Bounds b = mr.bounds;
        g.transform.position += new Vector3(0f, pos.y - b.min.y, 0f);
        return g;
    }

    // first renderer of a pack prefab: its mesh, materials and the rotation/scale its prefab gives it
    static Piece Load(string prefabPath, Material overrideMat)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        MeshFilter mf = null;
        foreach (MeshFilter f in pf.GetComponentsInChildren<MeshFilter>(true)) { if (!f.name.Contains("LOD") || f.name.EndsWith("LOD0")) { mf = f; break; } }
        var mr = mf.GetComponent<MeshRenderer>();
        Material[] mats = mr.sharedMaterials;
        if (overrideMat != null) { mats = new Material[mats.Length]; for (int i = 0; i < mats.Length; i++) mats[i] = overrideMat; }
        Quaternion rot = mf.transform.rotation;   // the prefab's own turn (the Old Sea Port meshes are Z-up)
        return new Piece { mesh = mf.sharedMesh, mats = mats, rot = rot, scale = mf.transform.lossyScale };
    }

    // URP copy of the Old Sea Port brick material (the pack ships Built-in Standard materials, pink in URP)
    static Material StoneMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(StoneMat);
        if (m != null) return m;
        if (!AssetDatabase.IsValidFolder("Assets/Materials/Fortress")) AssetDatabase.CreateFolder("Assets/Materials", "Fortress");
        var src = AssetDatabase.LoadAssetAtPath<Material>("Assets/Old Sea Port/Materials/Brick Wall_2_Shiny.mat");
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetTexture("_BaseMap", src.GetTexture("_MainTex"));
        m.SetColor("_BaseColor", new Color(0.62f, 0.58f, 0.54f));
        if (src.GetTexture("_BumpMap") != null) { m.SetTexture("_BumpMap", src.GetTexture("_BumpMap")); m.EnableKeyword("_NORMALMAP"); }
        var occ = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Old Sea Port/textures/Brick_Wall_Occlusion.png");
        if (occ != null) { m.SetTexture("_OcclusionMap", occ); m.EnableKeyword("_OCCLUSIONMAP"); }
        m.SetFloat("_Smoothness", 0.12f);
        m.SetFloat("_Metallic", 0f);
        m.enableInstancing = true;
        AssetDatabase.CreateAsset(m, StoneMat);
        return m;
    }
}
