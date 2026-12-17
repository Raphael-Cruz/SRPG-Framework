using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The gate at the east end of the Industrial upper street (where the flammable tank stood):
/// the tank and the two yard-wall segments + middle pillar in the street's axis are switched off (not deleted),
/// a new pillar + short wall close the gap, and a closed double iron gate (copy of the lower yard's Office Gate)
/// fills the opening between the new pillar and the existing pillar at z -265.5.
/// Remove switches everything back on and destroys only the "End Gate" group.
/// </summary>
public static class IndustrialUpperStreetEndGate
{
    const string StateFile = "TerrainBackups/IndustrialUpperStreet_endgate_state.json";
    const float X = -182.22f;   // centre line of the existing end wall

    [System.Serializable] class State { public List<string> off = new List<string>(); }

    [MenuItem("SRPG/Additions/Industrial - Upper Street (Reference) - End Gate Build")]
    public static void BuildMenu() { Debug.Log("[EndGate] " + Build()); }
    [MenuItem("SRPG/Additions/Industrial - Upper Street (Reference) - End Gate Remove (restore)")]
    public static void RemoveMenu() { Debug.Log("[EndGate] " + Remove()); }

    static Scene S => SceneManager.GetSceneByName("Kirkestrand_Industrial");
    static IEnumerable<Transform> All() => S.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true));

    static Transform FindAt(string name, Vector3 p, float tol = 0.4f) =>
        All().Where(t => t.name.StartsWith(name) && (t.position - p).sqrMagnitude < tol * tol).OrderBy(t => (t.position - p).sqrMagnitude).FirstOrDefault();

    public static string Build()
    {
        var root = S.GetRootGameObjects().FirstOrDefault(g => g.name == "Industrial Upper Street");
        if (!root) return "no upper street root";
        if (root.transform.Find("End Gate")) return "end gate already built";
        var log = new System.Text.StringBuilder();

        var tank = All().FirstOrDefault(t => t.name == "SM_FlammableTank" && t.parent && t.parent.name == "DesactivableObjects");
        var wallS = All().Where(t => t.name.StartsWith("Wall Segment") && Mathf.Abs(t.position.x - X) < 0.5f && t.position.y > 6.5f)
                         .Select(t => (t, b: t.GetComponentInChildren<Renderer>().bounds)).ToList();
        var segA = wallS.FirstOrDefault(w => w.b.min.z < -275.9f && w.b.max.z > -270.8f && w.b.max.z < -270.2f).t;   // -276.2..-270.5
        var segB = wallS.FirstOrDefault(w => w.b.min.z > -270.8f && w.b.min.z < -270.2f && w.b.max.z < -265.2f).t;   // -270.5..-265.5
        var pillars = All().Where(t => t.name.StartsWith("Pillar") && t.GetComponentInChildren<Renderer>() && Mathf.Abs(t.GetComponentInChildren<Renderer>().bounds.center.x - X) < 0.6f).ToList();
        Transform PillarAt(float z) => pillars.FirstOrDefault(p => Mathf.Abs(p.GetComponentInChildren<Renderer>().bounds.center.z - z) < 0.4f);
        var pMid = PillarAt(-270.45f); var pN = PillarAt(-265.5f); var pS = PillarAt(-276.25f);
        var gate = All().FirstOrDefault(t => t.name == "Office Gate");
        if (!segA || !segB || !pMid || !pN || !gate) return $"templates missing segA={segA} segB={segB} pMid={pMid} pN={pN} gate={gate}";

        var st = new State();
        foreach (var t in new[] { tank, segA, segB, pMid })
        {
            if (!t || !t.gameObject.activeSelf) continue;
            Undo.RecordObject(t.gameObject, "End gate"); t.gameObject.SetActive(false);
            st.off.Add(GlobalObjectId.GetGlobalObjectIdSlow(t.gameObject).ToString());
            log.Append("switched off " + t.name + "\n");
        }
        File.WriteAllText(StateFile, JsonUtility.ToJson(st, true));

        var grp = new GameObject("End Gate"); Undo.RegisterCreatedObjectUndo(grp, "End gate"); grp.transform.SetParent(root.transform, false);
        float zNorthOpen = pN.GetComponentInChildren<Renderer>().bounds.min.z;      // gate opening starts at the existing pillar
        const float zPost = -273.6f;                                                  // new pillar centre
        var post = Copy(pMid.gameObject, grp.transform, "End Gate Post South");
        post.transform.position = new Vector3(pMid.position.x, pMid.position.y, pMid.position.z + (zPost - -270.45f));
        float zPostS = post.GetComponentInChildren<Renderer>().bounds.min.z;
        // short wall from the south corner pillar to the new post: a copy of segment A shortened along its length
        var w = Copy(segA.gameObject, grp.transform, "End Gate Wall (short)");
        var ab = segA.GetComponentInChildren<Renderer>().bounds;
        float southEnd = pS ? pS.GetComponentInChildren<Renderer>().bounds.max.z : ab.min.z;
        float len = zPostS - southEnd, full = ab.size.z;
        Vector3 axisW = segA.TransformDirection(Vector3.right), axisZ = segA.TransformDirection(Vector3.forward);
        var sc = segA.localScale;
        if (Mathf.Abs(axisW.z) > Mathf.Abs(axisZ.z)) sc.x *= len / full; else sc.z *= len / full;
        w.transform.localScale = sc;
        // keep its pivot relation: shift so its bounds span southEnd..zPostS
        var wb = w.GetComponentInChildren<Renderer>().bounds;
        w.transform.position += new Vector3(0, 0, (southEnd + zPostS) / 2f - wb.center.z);

        // the gate: closed, scaled to the opening, height kept a bit taller than the lower-yard one
        float zOpen0 = post.GetComponentInChildren<Renderer>().bounds.max.z, width = zNorthOpen - zOpen0;
        var g = Copy(gate.gameObject, grp.transform, "End Gate");
        g.transform.SetPositionAndRotation(new Vector3(X, 7.04f, (zOpen0 + zNorthOpen) / 2f), Quaternion.Euler(0, 90, 0));
        g.transform.localScale = new Vector3(width / 4.16f, 1.2f, 1);
        foreach (Transform c in g.transform) if (c.name.StartsWith("Gate Leaf")) c.localRotation = Quaternion.identity;
        log.Append($"end gate: opening {width:F2} m, post + short wall {len:F2} m\n");

        // one lantern on each gate pillar, street side (copies of the lower yard's wall lantern)
        var lan = All().FirstOrDefault(t => t.name == "Wall Lantern" && !t.IsChildOf(root.transform));
        if (lan)
            foreach (var (z, n) in new[] { ((zPost), "South"), (pN.GetComponentInChildren<Renderer>().bounds.center.z, "North") })
            {
                var l = Copy(lan.gameObject, grp.transform, "Gate Lantern " + n);
                l.transform.SetPositionAndRotation(new Vector3(X - 0.6f, 10.1f, z), Quaternion.Euler(0, -90, 0) * Quaternion.Inverse(Quaternion.Euler(0, 0, 0)));
            }
        EditorSceneManager.MarkSceneDirty(S);
        return log.ToString();
    }

    static GameObject Copy(GameObject src, Transform parent, string name)
    {
        GameObject g;
        var pr = PrefabUtility.GetCorrespondingObjectFromSource(src);
        if (pr && PrefabUtility.IsOutermostPrefabInstanceRoot(src))
        {
            g = (GameObject)PrefabUtility.InstantiatePrefab(pr, parent.gameObject.scene);
            PrefabUtility.SetPropertyModifications(g, PrefabUtility.GetPropertyModifications(src));
        }
        else g = Object.Instantiate(src);
        Undo.RegisterCreatedObjectUndo(g, "End gate");
        g.transform.SetParent(parent, true);
        g.transform.SetPositionAndRotation(src.transform.position, src.transform.rotation);
        g.transform.localScale = src.transform.lossyScale;
        g.SetActive(true);
        g.name = name;
        return g;
    }

    public static string Remove()
    {
        var root = S.GetRootGameObjects().FirstOrDefault(g => g.name == "Industrial Upper Street");
        var grp = root ? root.transform.Find("End Gate") : null;
        if (grp) Undo.DestroyObjectImmediate(grp.gameObject);
        int n = 0;
        if (File.Exists(StateFile))
        {
            foreach (var id in JsonUtility.FromJson<State>(File.ReadAllText(StateFile)).off)
                if (GlobalObjectId.TryParse(id, out var gid) && GlobalObjectId.GlobalObjectIdentifierToObjectSlow(gid) is GameObject go)
                { Undo.RecordObject(go, "End gate"); go.SetActive(true); n++; }
            File.Move(StateFile, StateFile.Replace(".json", "_restored_" + System.DateTime.Now.ToString("HHmmss") + ".json"));
        }
        EditorSceneManager.MarkSceneDirty(S);
        return $"end gate removed, {n} objects back on";
    }
}
