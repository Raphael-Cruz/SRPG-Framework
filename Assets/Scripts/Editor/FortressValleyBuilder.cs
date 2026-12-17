using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// The fortress valley around Kirkestrand + Industrial (user's concept, 2026-12-12): a ring of rock cliffs around the
// playable districts, crowned by ONE continuous castle wall at a single crest height, with towers rooted in the rock
// and arched bridges over the river where it enters and leaves the valley.
// Rules from the user's own edit of the west test: the wall runs along the crest near the front edge at one height;
// towers stand on the crest line, sunk into the rock, never perched.
// Pure scenery: no colliders. Kitbashed from meshes (Medieval Castle pack with our URP materials, FireWatchTower
// cliffs with generated mesh LODs). A rebuild switches the previous root off and renames it "(old)" - nothing deleted.
public static class FortressValleyBuilder
{
    const string SceneName = "Kirkestrand";
    const string RootName = "Fortress Valley";
    const string UserTestRoot = "Fortress Backdrop (West Test)";
    const string MatFolder = "Assets/Materials/Fortress/MedievalCastle";
    const string MeshFolder = "Assets/Prefabs/Structures/Fortress/Meshes";

    const string Castle = "Assets/Advance Studios/Medieval Castle/Prefabs/";
    const string Cliff1Fbx = "Assets/LeartesStudios/FireWatchTower/HDRP/Art/Meshes/SM_Big_Cliff_1.fbx";
    const string Cliff2Fbx = "Assets/LeartesStudios/FireWatchTower/HDRP/Art/Meshes/SM_Big_Cliff_2.fbx";
    const string Cliff1Prefab = "Assets/LeartesStudios/FireWatchTower/HDRP/Art/Prefabs/SM_Big_Cliff_1.prefab";
    const string Cliff2Prefab = "Assets/LeartesStudios/FireWatchTower/HDRP/Art/Prefabs/SM_Big_Cliff_2.prefab";
    const string StonePrefab = "Assets/LeartesStudios/FireWatchTower/HDRP/Art/Prefabs/SM_Big_Stone_1.prefab";

    const float Crest = 108f;        // the wall's foot, everywhere (the user's west test)
    const float WallScale = 9f;      // Medieval Castle Wall: 2 m -> 18 m long, ~19 m high
    const float TowerEvery = 115f;

    // the ring: corners clockwise from the south-west; each side's inward normal points at the city
    static readonly Vector2[] Corners = { new Vector2(-545f, -580f), new Vector2(-545f, 60f), new Vector2(-60f, 60f), new Vector2(-60f, -580f) };
    // river crossings on each side (along-side coordinate ranges are found from these world x/z spans)
    struct Gap { public int side; public float from, to; }
    static readonly Gap[] Gaps =
    {
        new Gap { side = 1, from = -310f, to = -235f },   // north: the river leaves the valley (x range)
        new Gap { side = 3, from = -545f, to = -345f },   // south: the river comes in (x range)
    };

    class Part { public Mesh mesh; public Material[] mats; public Matrix4x4 local; }
    class Kit { public List<Part> parts = new List<Part>(); }

    [MenuItem("SRPG/Fortress Backdrop/Build Fortress Valley")]
    public static void BuildMenu() { Debug.Log(Build()); }

    public static string Build()
    {
        Scene scene = SceneManager.GetSceneByName(SceneName);
        if (!scene.isLoaded) return "Kirkestrand is not loaded";

        Kit wall = KitFrom(Castle + "Wall.prefab", true), towerB = KitFrom(Castle + "Tower B.prefab", true),
            towerA = KitFrom(Castle + "Tower A.prefab", true), keep = KitFrom(Castle + "Castle.prefab", true),
            bridge = KitFrom(Castle + "Bridge Large.prefab", true);
        Kit cliff1 = KitFrom(Cliff1Prefab, false), cliff2 = KitFrom(Cliff2Prefab, false), stone = KitFrom(StonePrefab, false);
        cliff1.parts[0].mesh = LodMesh(Cliff1Fbx, cliff1.parts[0].mesh);
        cliff2.parts[0].mesh = LodMesh(Cliff2Fbx, cliff2.parts[0].mesh);

        foreach (GameObject g in scene.GetRootGameObjects())
        {
            if (g.name == RootName) { g.SetActive(false); g.name = RootName + " (old)"; }
            if (g.name == UserTestRoot) g.SetActive(false);   // the valley's west side replaces it (kept, only off)
        }

        var root = new GameObject(RootName);
        SceneManager.MoveGameObjectToScene(root, scene);
        Transform rocks = Child(root.transform, "Cliffs"), fort = Child(root.transform, "Fortress");

        var temp = new List<Collider>();
        foreach (MeshFilter mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude))
            if (mf.gameObject.scene == scene && mf.name.StartsWith("Landscape") && mf.GetComponent<Collider>() == null)
                temp.Add(mf.gameObject.AddComponent<MeshCollider>());
        Physics.SyncTransforms();

        var rng = new System.Random(11);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        int n = 0;

        for (int s = 0; s < 4; s++)
        {
            Vector3 a = V(Corners[s]), b = V(Corners[(s + 1) % 4]);
            Vector3 d = (b - a).normalized;
            float len = Vector3.Distance(a, b);
            Vector3 inward = Vector3.Cross(Vector3.up, d);          // clockwise ring: the left of the walk is inside
            Vector3 centre = new Vector3(-320f, 0f, -260f);
            if (Vector3.Dot(inward, centre - a) < 0f) inward = -inward;
            Vector3 outward = -inward;
            var gaps = GapsOn(s, a, d);

            // --- the rock: main blocks behind the line, lower pillars in front, boulders at the foot
            for (float t = -20f; t <= len + 20f; t += 34f)
            {
                bool inGap = InGap(gaps, t, 12f);
                Vector3 p = a + d * t;
                if (!inGap)
                {
                    Vector3 pc = p + outward * R(28f, 40f) + d * R(-5f, 5f);
                    float g = GroundY(pc);
                    float top = Crest + R(-1f, 9f);
                    PlaceTo(cliff1, rocks, "Cliff " + n++, pc, R(0f, 360f), R(3.1f, 3.6f), g - 4f, top);
                }
                // pillars stand in front of the face and stay lower, so the rock reads in layers
                if (!InGap(gaps, t + 17f, 4f))
                {
                    Vector3 pp = a + d * (t + 17f) + inward * R(4f, 16f);
                    float g = GroundY(pp);
                    PlaceTo(cliff2, rocks, "Pillar " + n++, pp, R(0f, 360f), R(4.2f, 5.4f), g - 3f, Crest - R(18f, 60f));
                }
                if (!InGap(gaps, t + 8f, 0f))
                {
                    Vector3 pb = a + d * (t + R(0f, 30f)) + inward * R(18f, 30f);
                    float g = GroundY(pb);
                    Place(stone, rocks, "Foot " + n++, pb, R(0f, 360f), R(1.4f, 2.3f), g - 1.5f);
                }
            }
            // the gap's banks: a full-height pillar on each side, the bridge lands on them
            foreach (Vector2 gp in gaps)
                foreach (float t in new[] { gp.x, gp.y })
                {
                    Vector3 pp = a + d * t + outward * 6f;
                    PlaceTo(cliff2, rocks, "Bank " + n++, pp, R(0f, 360f), 6.5f, GroundY(pp) - 3f, Crest + 2f);
                }

            // --- the wall: one height, along the crest a little behind the front edge
            Vector3 wallLine = outward * 8f;
            float seg = 2.0f * WallScale * 0.97f;
            for (float t = 0f; t + seg <= len; t += seg)
            {
                if (InGap(gaps, t, 0f) || InGap(gaps, t + seg, 0f)) continue;
                Vector3 p = a + d * (t + seg * 0.5f) + wallLine;
                Place(wall, fort, "Wall " + n++, p, Yaw(d, inward), WallScale, Crest - 2f);
            }
            // bridges over the river: arched spans at crest height, a rock pier between spans on a wide river
            foreach (Vector2 gp in gaps)
            {
                float width = gp.y - gp.x;
                int spans = Mathf.Max(1, Mathf.RoundToInt(width / 70f));
                float spanLen = width / spans;
                for (int i = 0; i < spans; i++)
                {
                    float t0 = gp.x + spanLen * i, tm = t0 + spanLen * 0.5f;
                    Vector3 p = a + d * tm + wallLine;
                    // Bridge Large is 6 m long: stretch it along its length to the span
                    float sc = spanLen / 6f;
                    Place(bridge, fort, "Bridge " + n++, p, Yaw(d, inward), sc, Crest - 18f, new Vector3(1f, 2.2f * WallScale / sc, 1.4f * WallScale / sc));
                    if (i > 0)
                    {
                        Vector3 pier = a + d * t0 + wallLine;
                        PlaceTo(cliff2, rocks, "Pier " + n++, pier, R(0f, 360f), 5f, GroundY(pier) - 3f, Crest - 4f);
                        Place(towerB, fort, "Pier Tower " + n++, pier, R(0f, 360f), 9f, Crest - 8f);
                    }
                }
            }
            // towers on the crest line, sunk into the rock; none in a gap
            for (float t = TowerEvery * 0.5f; t < len - 30f; t += TowerEvery + R(-15f, 15f))
            {
                if (InGap(gaps, t, 20f)) continue;
                Vector3 p = a + d * t + wallLine;
                if (rng.NextDouble() < 0.3)
                    Place(towerA, fort, "Tower " + n++, p, Yaw(d, inward), 9f, Crest - 14f);
                else
                    Place(towerB, fort, "Tower " + n++, p, R(0f, 360f), R(9.5f, 11f), Crest - 10f);
            }
        }

        // corners: the keep at the north-west (the concept's high castle), big round towers elsewhere
        for (int c = 0; c < 4; c++)
        {
            Vector3 p = V(Corners[c]);
            Vector3 toCity = (new Vector3(-320f, 0f, -260f) - p); toCity.y = 0f; toCity.Normalize();
            if (c == 1) Place(keep, fort, "Keep", p - toCity * 25f, Mathf.Atan2(toCity.x, toCity.z) * Mathf.Rad2Deg + 180f, 13f, Crest - 6f);
            else Place(towerB, fort, "Corner Tower " + c, p - toCity * 6f, 0f, 14f, Crest - 12f);
        }

        foreach (Collider c in temp) if (c != null) Object.DestroyImmediate(c);
        EditorSceneManager.MarkSceneDirty(scene);

        int tris = 0, draws = 0;
        foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>())
        {
            Mesh m = r.GetComponent<MeshFilter>().sharedMesh;
            tris += (int)m.GetIndexCount(0) / 3 * 1 + (m.subMeshCount > 1 ? 0 : 0);
            for (int i = 1; i < m.subMeshCount; i++) tris += (int)m.GetIndexCount(i) / 3;
            draws += r.sharedMaterials.Length;
        }
        return "fortress valley: rocks " + rocks.childCount + ", fortress " + fort.childCount + ", triangles (LOD0) " + tris + ", draws " + draws;
    }

    static Vector3 V(Vector2 p) => new Vector3(p.x, 0f, p.y);
    static Transform Child(Transform p, string name) { var t = new GameObject(name).transform; t.SetParent(p, false); return t; }

    // the pieces' show face is local -Z (as the pack's demo shows them): turn it toward the city
    static float Yaw(Vector3 along, Vector3 inward) => Mathf.Atan2(-inward.x, -inward.z) * Mathf.Rad2Deg;

    static List<Vector2> GapsOn(int side, Vector3 a, Vector3 d)
    {
        var list = new List<Vector2>();
        foreach (Gap g in Gaps)
        {
            if (g.side != side) continue;
            // the gap is given as an x range on a north/south side: convert to the along-side coordinate
            float t0 = (g.from - a.x) / d.x, t1 = (g.to - a.x) / d.x;
            list.Add(new Vector2(Mathf.Min(t0, t1), Mathf.Max(t0, t1)));
        }
        return list;
    }

    static bool InGap(List<Vector2> gaps, float t, float pad)
    {
        foreach (Vector2 g in gaps) if (t > g.x - pad && t < g.y + pad) return true;
        return false;
    }

    static float GroundY(Vector3 p)
    {
        float best = float.MinValue;
        foreach (RaycastHit h in Physics.RaycastAll(new Vector3(p.x, 400f, p.z), Vector3.down, 800f))
            if (h.collider is TerrainCollider || h.collider.name.StartsWith("Landscape")) best = Mathf.Max(best, h.point.y);
        return best == float.MinValue ? 0f : best;
    }

    // a piece whose bottom sits at baseY and whose top is stretched to reach topY
    static GameObject PlaceTo(Kit k, Transform parent, string name, Vector3 pos, float yaw, float scale, float baseY, float topY)
    {
        GameObject g = Place(k, parent, name, pos, yaw, scale, baseY);
        Bounds b = Bounds(g);
        float want = Mathf.Max(4f, topY - baseY);
        Vector3 s = g.transform.localScale;
        g.transform.localScale = new Vector3(s.x, s.y * want / Mathf.Max(0.1f, b.size.y), s.z);
        b = Bounds(g);
        g.transform.position += new Vector3(0f, baseY - b.min.y, 0f);
        return g;
    }

    static GameObject Place(Kit k, Transform parent, string name, Vector3 pos, float yaw, float scale, float baseY, Vector3 stretch = default)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.position = pos;
        g.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        g.transform.localScale = Vector3.Scale(Vector3.one * scale, stretch == Vector3.zero ? Vector3.one : stretch);
        foreach (Part p in k.parts)
        {
            var c = new GameObject(p.mesh.name);
            c.transform.SetParent(g.transform, false);
            c.transform.localPosition = p.local.GetColumn(3);
            c.transform.localRotation = p.local.rotation;
            c.transform.localScale = p.local.lossyScale;
            c.AddComponent<MeshFilter>().sharedMesh = p.mesh;
            var mr = c.AddComponent<MeshRenderer>();
            mr.sharedMaterials = p.mats;
            mr.shadowCastingMode = ShadowCastingMode.On;
            GameObjectUtility.SetStaticEditorFlags(c, StaticEditorFlags.BatchingStatic);
        }
        // centre it on pos across, bottom at baseY
        Bounds b = Bounds(g);
        g.transform.position += new Vector3(pos.x - b.center.x, baseY - b.min.y, pos.z - b.center.z);
        return g;
    }

    static Bounds Bounds(GameObject g)
    {
        var rs = g.GetComponentsInChildren<MeshRenderer>();
        Bounds b = rs[0].bounds;
        foreach (MeshRenderer r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    // every mesh of a pack prefab with its transform relative to the prefab root; Built-in materials -> our URP copies
    static Kit KitFrom(string prefabPath, bool convert)
    {
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        var k = new Kit();
        Matrix4x4 inv = pf.transform.worldToLocalMatrix;
        foreach (MeshFilter mf in pf.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            if (mf.name.Contains("_LOD") && !mf.name.EndsWith("_LOD0")) continue;
            var mr = mf.GetComponent<MeshRenderer>();
            if (mr == null) continue;
            Material[] mats = (Material[])mr.sharedMaterials.Clone();
            if (convert) for (int i = 0; i < mats.Length; i++) mats[i] = Urp(mats[i]);
            k.parts.Add(new Part { mesh = mf.sharedMesh, mats = mats, local = inv * mf.transform.localToWorldMatrix });
        }
        return k;
    }

    static Material Urp(Material src)
    {
        if (src == null || src.shader.name != "Standard") return src;
        if (!AssetDatabase.IsValidFolder("Assets/Materials/Fortress")) AssetDatabase.CreateFolder("Assets/Materials", "Fortress");
        if (!AssetDatabase.IsValidFolder(MatFolder)) AssetDatabase.CreateFolder("Assets/Materials/Fortress", "MedievalCastle");
        string path = MatFolder + "/" + src.name + "_URP.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        if (src.GetTexture("_MainTex") != null) m.SetTexture("_BaseMap", src.GetTexture("_MainTex"));
        m.SetTextureScale("_BaseMap", src.GetTextureScale("_MainTex"));
        m.SetColor("_BaseColor", src.GetColor("_Color") * new Color(0.82f, 0.8f, 0.78f, 1f));
        if (src.GetTexture("_BumpMap") != null) { m.SetTexture("_BumpMap", src.GetTexture("_BumpMap")); m.EnableKeyword("_NORMALMAP"); }
        m.SetFloat("_Smoothness", 0.1f);
        m.SetFloat("_Metallic", 0f);
        m.enableInstancing = true;
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    // a copy of the cliff FBX with Unity's mesh LODs generated (the pack's own file stays untouched)
    static Mesh LodMesh(string fbx, Mesh fallback)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs/Structures/Fortress")) AssetDatabase.CreateFolder("Assets/Prefabs/Structures", "Fortress");
        if (!AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.CreateFolder("Assets/Prefabs/Structures/Fortress", "Meshes");
        string copy = MeshFolder + "/" + System.IO.Path.GetFileNameWithoutExtension(fbx) + "_MeshLOD.fbx";
        if (AssetDatabase.LoadMainAssetAtPath(copy) == null)
        {
            AssetDatabase.CopyAsset(fbx, copy);
            var imp = (ModelImporter)AssetImporter.GetAtPath(copy);
            imp.generateMeshLods = true;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.SaveAndReimport();
        }
        Mesh best = null;
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(copy))
            if (o is Mesh m && (best == null || m.vertexCount > best.vertexCount)) best = m;
        return best != null ? best : fallback;
    }
}
