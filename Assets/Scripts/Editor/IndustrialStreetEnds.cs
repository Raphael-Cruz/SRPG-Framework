using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// More fill at the two dead ends the user pointed at, own root "Industrial Street Ends (Fill)" in Kirkestrand_Industrial.
/// Nothing existing is moved, switched off or deleted; Remove destroys the root only.
///  Upper street east end (by the East Rail Gate, whose Gate Leaf East stands at x -188):
///    a parked wagon with cargo along the Works Office front (its big door x -199.5..-195.5 left clear), barrels, a guard at the
///    end gate and a carter, crates and sacks in the south-east corner beside the open gate leaf, a woodpile on the south wall.
///    Kept clear: the rail curve into the East Rail Gate, the road to the end gate (z -266..-273.6), the cutscene line z -267
///    and the crime-scene crowd west of x -202.
///  Lower street east end (by the scrap, canal side): logs, crates, barrels and an NPC between the south rail (z ~-310.3) and the
///    canal wall, plus a little more on the north strip. The open Office Gate leaf (x -210..-209) is kept clear.
/// </summary>
public static partial class IndustrialUpperStreetFill
{
    const string EndsRoot = "Industrial Street Ends (Fill)";

    [MenuItem("SRPG/Additions/Industrial - Street Ends Build")]
    public static void EndsBuildMenu() { Debug.Log("[StreetEnds] " + BuildEnds()); }
    [MenuItem("SRPG/Additions/Industrial - Street Ends Remove")]
    public static void EndsRemoveMenu() { Debug.Log("[StreetEnds] " + RemoveEnds()); }

    public static string BuildEnds()
    {
        var s = SceneManager.GetSceneByName("Kirkestrand_Industrial");
        if (!s.isLoaded) return "Kirkestrand_Industrial is not open";
        if (s.GetRootGameObjects().Any(r => r.name == EndsRoot)) return "already built (Remove first)";
        log = new System.Text.StringBuilder(); meshN = 0; meshPrefix = "US_Ends_"; rnd = new System.Random(1911);
        var root = new GameObject(EndsRoot); Undo.RegisterCreatedObjectUndo(root, "Street Ends");
        SceneManager.MoveGameObjectToScene(root, s);
        UpperEastEnd(Group(root.transform, "Upper Street East End"), s);
        LowerDeadEnd(Group(root.transform, "Lower Street Dead End"), s);
        EditorSceneManager.MarkSceneDirty(s);
        return "built" + log;
    }

    public static string RemoveEnds()
    {
        var s = SceneManager.GetSceneByName("Kirkestrand_Industrial");
        var r = s.isLoaded ? s.GetRootGameObjects().FirstOrDefault(g => g.name == EndsRoot) : null;
        if (!r) return "nothing to remove";
        Undo.DestroyObjectImmediate(r); EditorSceneManager.MarkSceneDirty(s);
        return "removed";
    }

    static void UpperEastEnd(Transform g, Scene s)
    {
        const float Y = 7.0f;
        // wagon parked along the Works Office front, east of its big door
        var w = Group(g, "Parked Wagon");
        P(w, DV + "SM_Wagon", new Vector3(-190.0f, Y, -263.0f), 0, Vector3.one);
        Physics.SyncTransforms();
        P(w, MLT + "SM_SackSet01_LOD0", new Vector3(-189.0f, Drop(-189.0f, -263.0f, 10f), -263.0f), 90, Vector3.one);
        P(w, MLT + "SM_Wooden_Crate", new Vector3(-187.3f, Drop(-187.3f, -263.3f, 10f), -263.3f), 80, Vector3.one * 1.4f);
        P(w, MLT + "SM_Wooden_Crate_02", new Vector3(-187.2f, Drop(-187.2f, -262.6f, 10f), -262.6f), 95, Vector3.one * 1.4f);
        P(w, MLT + "SM_Sack_01", new Vector3(-191.2f, Y, -264.6f), 20, Vector3.one * 1.3f);
        P(w, FWT + "SM_Bucket01", new Vector3(-192.3f, Y, -262.0f), 0, Vector3.one);

        var b = Group(g, "Barrels by the End Gate");
        P(b, MLT + "SM_Barrel_01", new Vector3(-185.2f, Y, -261.4f), 0, Vector3.one);
        P(b, MLT + "SM_Barrel_02", new Vector3(-184.0f, Y, -261.6f), 40, Vector3.one);
        P(b, MLT + "SM_Barrel_01", new Vector3(-184.7f, Y, -262.6f), 110, Vector3.one);
        P(b, MLT + "SM_Wooden_Crate", new Vector3(-186.4f, Y, -261.3f), 0, Vector3.one * 1.4f);

        // south-east corner beside the open East Rail Gate leaf (x -188.2..-187, z -276.1..-274.2)
        var c = Group(g, "Corner by the Rail Gate");
        P(c, MLT + "SM_Wooden_Crate", new Vector3(-185.6f, Y, -275.3f), 90, Vector3.one * 1.4f);
        P(c, MLT + "SM_Wooden_Crate_02", new Vector3(-184.4f, Y, -275.3f), 90, Vector3.one * 1.4f);
        P(c, MLT + "SM_Wooden_Crate", new Vector3(-185.0f, Y + 0.43f, -275.3f), 84, Vector3.one * 1.4f);
        P(c, MLT + "SM_Sack_01", new Vector3(-183.4f, Y, -275.0f), 0, Vector3.one * 1.3f);
        P(c, MLT + "SM_Sack_01", new Vector3(-183.5f, Y, -274.4f), 60, Vector3.one * 1.3f);
        P(c, FWT + "SM_WoodPile_02", new Vector3(-186.2f, Y, -274.3f), 15, Vector3.one * 0.8f);

        // south wall between the crates group (x -208..-206) and the rail curve
        var sw = Group(g, "Woodpile on the South Wall");
        P(sw, FWT + "SM_WoodPile_01", new Vector3(-201.6f, W, -275.2f), 0, new Vector3(0.7f, 0.9f, 0.9f));
        P(sw, MLT + "SM_ChoppingLog_AA", new Vector3(-199.6f, W, -274.5f), 0, Vector3.one);

        // copy of the street's brazier (drum + fire + light) beside the guard; group origin is 0, so shift by the offset
        var srcRoot = s.GetRootGameObjects().FirstOrDefault(r => r.name == "Industrial Upper Street");
        var braz = srcRoot ? srcRoot.transform.Find("Dressing/Brazier") : null;
        if (braz)
        {
            var bc = Object.Instantiate(braz.gameObject, g); bc.name = "Brazier by the End Gate";
            Undo.RegisterCreatedObjectUndo(bc, "Street Ends");
            var drum = braz.Find("Brazier Drum"); var d0 = drum ? drum.position : braz.position;
            // move the copy so its drum stands at the target on the street (the drum's ground is its pivot)
            bc.transform.position = braz.position + (new Vector3(-185.4f, 7.0f, -266.2f) - d0);
        }
        else log.Append(", missing Brazier");

        var pp = Group(g, "People");
        CopyNpc(s, pp, "Soldat_1", "Gate Guard", new Vector3(-184.2f, Y, -264.9f), 235);
        CopyNpc(s, pp, "Old_worker", "Carter (wagon)", new Vector3(-190.6f, Y, -264.9f), 10);
        log.Append(", upper east end");
    }

    static void LowerDeadEnd(Transform g, Scene s)
    {
        float y = GY(-205f, -312f);
        var c = Group(g, "Canal Side");
        P(c, DV + "SM_Logs", new Vector3(-206.6f, y, -312.0f), 90, Vector3.one);
        P(c, MLT + "SM_Wooden_Crate", new Vector3(-204.0f, y, -312.2f), 90, Vector3.one * 1.4f);
        P(c, MLT + "SM_Wooden_Crate_02", new Vector3(-202.9f, y, -312.2f), 90, Vector3.one * 1.4f);
        P(c, MLT + "SM_Wooden_Crate", new Vector3(-203.45f, y + 0.43f, -312.2f), 80, Vector3.one * 1.4f);
        P(c, MLT + "SM_Barrel_01", new Vector3(-201.5f, y, -312.3f), 0, Vector3.one);
        P(c, MLT + "SM_Barrel_02", new Vector3(-201.3f, y, -311.3f), 70, Vector3.one);
        P(c, MLT + "SM_Sack_01", new Vector3(-208.3f, y, -312.1f), 0, Vector3.one * 1.3f);
        P(c, FWT + "SM_Bucket01", new Vector3(-205.0f, y, -311.2f), 0, Vector3.one);
        // north strip: a few pieces beside the scrap
        var n = Group(g, "More Scrap");
        P(n, DV + "SM_WagonWheel", new Vector3(-200.9f, y + 0.18f, -305.6f), 75, Vector3.one * 0.7f);
        P(n, LA + "SM_Pipe_Medium_02", new Vector3(-204.2f, y + 0.32f, -306.25f), 0, Vector3.one * 0.6f);
        P(n, FWT + "SM_WoodPile", new Vector3(-207.6f, y + 0.25f, -304.4f), 30, Vector3.one * 0.6f);
        CopyNpc(s, Group(g, "People"), "Boy_worker", "Boy by the Canal", new Vector3(-205.4f, y, -310.8f), 180);
        log.Append(", lower dead end");
    }

    // highest collider top under (x,z), searched downward from 'from' (used to set cargo on the wagon bed)
    static float Drop(float x, float z, float from)
    {
        var hs = Physics.RaycastAll(new Vector3(x, from, z), Vector3.down, from).Where(h => !h.collider.isTrigger).OrderBy(h => h.distance).ToArray();
        return hs.Length > 0 ? hs[0].point.y : 7.0f;
    }

    static void CopyNpc(Scene s, Transform parent, string src, string name, Vector3 pos, float rotY)
    {
        var npc = s.GetRootGameObjects().FirstOrDefault(r => r.name == "NPC");
        var o = npc ? npc.transform.Find(src) : null; if (!o) { log.Append(", missing NPC " + src); return; }
        var c = Object.Instantiate(o.gameObject); c.name = name; Undo.RegisterCreatedObjectUndo(c, "Street Ends");
        c.transform.SetParent(parent, false); c.transform.localScale = o.localScale;
        c.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, rotY, 0)); c.SetActive(true);
    }
}
