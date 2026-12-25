// SM_Window_Roof (Leartes dormer) as an industrial variant: brick body + dirty roof (2026-12-20).
// The pack's mesh has 4 parts (wood frame, plaster, glass, roof). The new mesh keeps the shape but folds
// wood + plaster + glass into one brick part (T_IR_BrickDirty) and keeps the roof part (T_IR_RoofDirty).
// UVs are re-projected per triangle in metres (brick 2.5 m, roof 2 m tiles, same as the industrial builders),
// so the brick and tiles have the same size as the rebuilt industrial buildings. The pack files are untouched.
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class WindowRoofBrickVariant
{
    const string Src = "Assets/LeartesStudios/MedievalLakesideTown/HDRP/Art/Prefabs/SM_Window_Roof.prefab";
    const string Dir = "Assets/Art/IndustrialRebuild";
    const string MeshPath = Dir + "/Meshes/SM_Window_Roof_Brick.asset";
    const string PrefabPath = Dir + "/Prefabs/SM_Window_Roof_Brick.prefab";
    const float BrickTile = 2.5f, RoofTile = 2f;

    [MenuItem("SRPG/Additions/Industrial - Window Roof (brick variant)")]
    public static void Menu() { Debug.Log("[WindowRoofBrick] " + Build()); }

    public static string Build()
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(Src);
        if (!src) return "source prefab not found";
        var mf = src.GetComponentInChildren<MeshFilter>(true);
        var sm = mf ? mf.sharedMesh : null;
        if (!sm || sm.subMeshCount < 4) return "source mesh not as expected";
        var brick = AssetDatabase.LoadAssetAtPath<Material>(Dir + "/Materials/T_IR_BrickDirty.mat");
        var roof = AssetDatabase.LoadAssetAtPath<Material>(Dir + "/Materials/T_IR_RoofDirty.mat");
        if (!brick || !roof) return "materials not found";

        var sv = sm.vertices; var sn = sm.normals;
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
        var tBrick = new List<int>(); var tRoof = new List<int>();
        // source parts: 0 wood frame, 1 plaster, 2 glass -> brick; 3 roof -> roof
        for (int s = 0; s < 4; s++)
        {
            var idx = sm.GetTriangles(s);
            bool isRoof = s == 3; float tile = isRoof ? RoofTile : BrickTile;
            var dst = isRoof ? tRoof : tBrick;
            for (int i = 0; i < idx.Length; i += 3)
            {
                Vector3 a = sv[idx[i]], b = sv[idx[i + 1]], c = sv[idx[i + 2]];
                var fn = Vector3.Cross(b - a, c - a);
                if (fn.sqrMagnitude < 1e-12f) fn = sn[idx[i]];
                fn.Normalize();
                // u: horizontal in the face plane, v: up the face (downslope on the roof)
                var u = Vector3.Cross(Vector3.up, fn);
                if (u.sqrMagnitude < 1e-4f) u = Vector3.right; else u.Normalize();
                var w = Vector3.Cross(fn, u).normalized;
                for (int k = 0; k < 3; k++)
                {
                    var p = sv[idx[i + k]];
                    dst.Add(v.Count);
                    v.Add(p); n.Add(sn[idx[i + k]]);
                    uv.Add(new Vector2(Vector3.Dot(p, u) / tile, Vector3.Dot(p, w) / tile));
                }
            }
        }

        var m = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        bool isNew = !m;
        if (isNew) m = new Mesh();
        m.Clear(); m.name = "SM_Window_Roof_Brick";
        m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv);
        m.subMeshCount = 2; m.SetTriangles(tBrick, 0); m.SetTriangles(tRoof, 1);
        m.RecalculateTangents(); m.RecalculateBounds();
        if (isNew) AssetDatabase.CreateAsset(m, MeshPath); else EditorUtility.SetDirty(m);

        // prefab: same layout as the pack's (root with convex MeshCollider, child with the renderer)
        var root = new GameObject("SM_Window_Roof_Brick");
        var col = root.AddComponent<MeshCollider>(); col.sharedMesh = m; col.convex = true;
        var child = new GameObject("SM_Window_Roof_Brick");
        child.transform.SetParent(root.transform, false);
        child.AddComponent<MeshFilter>().sharedMesh = m;
        child.AddComponent<MeshRenderer>().sharedMaterials = new[] { brick, roof };
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        return $"{PrefabPath}: {tBrick.Count / 3} brick + {tRoof.Count / 3} roof tris";
    }
}
