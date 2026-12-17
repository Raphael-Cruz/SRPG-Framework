// Workers District (Kirkestrand) rebuilt from DemonicVillage module meshes, replacing the Meshy houses + chapel.
// Kitbash: every house is assembled wall by wall (3 m modules), stone ground floor, half-timber storeys above,
// gable to the street, kit modules scaled to 0.9 (people are 1.8-2 m); the chapel is a stone hall with a bell tower carrying the east door.
// Build() writes Assets/Prefabs/Structures/WorkersDistrict/WorkersDistrict_Houses.prefab (needs Kirkestrand open: it
// samples the terrain); Place() puts it in the open Kirkestrand and switches the replaced Meshy objects OFF (never deletes).
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class WorkersDistrictBuilder
{
    public const string InstanceName = "Workers District Houses (Kitbash)";
    public const string InstanceName2 = "Workers District Lower Street (Kitbash)";
    const string OutFolder = "Assets/Prefabs/Structures/WorkersDistrict";
    const string MatFolder = OutFolder + "/Materials";
    const string PrefabPath = OutFolder + "/WorkersDistrict_Houses.prefab";
    const string PrefabPath2 = OutFolder + "/WorkersDistrict_LowerStreet.prefab";
    const string KitFolder = "Assets/LeartesStudios/DemonicVillage/Art";
    static readonly string[] MeshyRoots = { "WorkersDistrictHouses", "Workers District Houses", "WorkerSDistrict 1" };

    // ------------------------------------------------------------------ layout
    // face: the way the facade looks (world yaw, 0 = +Z). 281 = west (east side of the street), 101 = east, 11 = north.
    class Unit
    {
        public string name; public Vector2 front; public float face; public int w, d, floors, door = -1; public int seed;
        public bool frontFloor;   // floor level taken from the street in front (sloped lots: the back digs into the bank)
        public float setback;     // metres the facade is pushed back from 'front' (doors that opened onto the canal edge)
        public int style;         // 0 house, 1 chapel hall (stone, tall windows), 2 chapel tower (stone, belfry)
        public Unit(string n, float fx, float fz, float face, int w, int d, int floors, int door, int seed)
        { name = n; front = new Vector2(fx, fz); this.face = face; this.w = w; this.d = d; this.floors = floors; this.door = door; this.seed = seed; }
    }

    static readonly string[] Replaced =
    {
        "Stonewash Tenement (3)", "Timberstone Cottage", "Stoneward Chapel", "Abandoned_Brick_Tenem", "Stonewash_Tenement (1)",
        "Hearth_Cottage (3)", "Hearth_Cottage (4)", "Hearth_Cottage (1)", "Stonewash_Tenement",
        "Meshy_AI_Timberstone_Cottage_0812124838_texture", "Hearth_Cottage (2)",
    };

    // ---- phase 2: the lower street by the Industrial gate (WorkerSDistrict 1). Street runs along U, 12 deg off east.
    static readonly string[] Replaced2 =
    {
        "Hearth_Cottage (6)", "Hearth_Cottage (5)", "Tudor_house (2)", "Tudor_house (1)", "Meshy_AI_Brickwork_Cottage_0914012259_texture",
    };
    static readonly Vector2 U2 = new Vector2(0.978f, -0.208f), V2 = new Vector2(0.208f, 0.978f);
    // a unit standing on an old Meshy footprint (centre c, depth vlen across the street); north = facade faces south
    static Unit OnLot(string n, float cx, float cz, float vlen, bool north, float along, int w, int d, int floors, int door, int seed)
    {
        var c = new Vector2(cx, cz) + U2 * along;
        var f = north ? c - V2 * (vlen * 0.5f) : c + V2 * (vlen * 0.5f);
        return new Unit(n, f.x, f.y, north ? 192f : 12f, w, d, floors, door, seed) { frontFloor = true };
    }
    static List<Unit> Units2()
    {
        var u = new List<Unit>();
        // north row, facades to the south
        u.Add(OnLot("Gate Row A", -304.2f, -326.9f, 7.9f, true, -3.1f, 6, 9, 3, 0, 31));
        u.Add(OnLot("Gate Row B", -304.2f, -326.9f, 7.9f, true, 3.1f, 6, 9, 2, 1, 32));
        u.Add(OnLot("Brick Lane House", -287.0f, -329.2f, 6.5f, true, 0f, 9, 6, 2, 1, 33));
        // (no house west of Gate Row D: Vintage Street Lamp (5) stands there - a small square instead)
        u.Add(OnLot("Gate Row D", -276.3f, -330.1f, 8.3f, true, 3.1f, 6, 9, 3, 1, 35));
        // south row, facades to the north
        // facades set back so the hand-placed Pipes run along them (the old Meshy porches stuck out 2 m)
        u.Add(OnLot("Tudor Row A", -286.7f, -341.8f, 5.4f, false, 0f, 9, 9, 3, 1, 36));
        u.Add(OnLot("Tudor Row B", -276.9f, -343.9f, 5.2f, false, 0f, 9, 6, 2, 1, 37));
        return u;
    }

    static List<Unit> Units()
    {
        var u = new List<Unit>();
        // east side of the street, facing west
        u.Add(new Unit("Tenement North", -260.25f, -383.13f, 281, 6, 12, 3, 0, 11));   // 6 wide: clear of the chapel steps
        u.Add(new Unit("War Room House", -239.50f, -388.73f, 281, 6, 9, 3, 0, 12));      // door module 0 = Door_To_WarRoom; north end clear of CameraHolder (1)
        u.Add(new Unit("Cottage Lane", -263.33f, -393.64f, 281, 9, 9, 2, 1, 13));       // 3 m lane to the church north of it; 9 deep keeps CameraHolder outside
        u.Add(new Unit("Smithy Row House", -267.64f, -416.53f, 281, 9, 6, 2, 1, 14));
        // courtyard south of the War Room, facing north
        u.Add(new Unit("Courtyard House A", -238.65f + 2.94f * -0.98f, -393.29f + 2.94f * 0.19f, 11, 6, 6, 3, 0, 15) { setback = 2.2f });
        u.Add(new Unit("Courtyard House B", -238.65f - 2.94f * -0.98f, -393.29f - 2.94f * 0.19f, 11, 6, 6, 2, 1, 16) { setback = 2.2f });
        // west side of the street, facing east
        u.Add(new Unit("Narrow House", -277.86f, -388.77f, 101, 6, 6, 3, 0, 17));
        u.Add(new Unit("Pair South A", -277.29f + 0.57f, -397.66f + 2.94f, 101, 6, 9, 2, 1, 18) { setback = 1.0f });
        u.Add(new Unit("Pair South B", -277.29f - 0.57f, -397.66f - 2.94f, 101, 6, 9, 3, 0, 19) { setback = 1.6f });
        u.Add(new Unit("Pair North A", -272.29f + 0.57f, -380.36f + 2.94f, 101, 6, 9, 3, 1, 20) { setback = 2.2f });
        u.Add(new Unit("Pair North B", -272.29f - 0.57f, -380.36f - 2.94f, 101, 6, 9, 2, 0, 21) { setback = 2.2f });
        u.Add(new Unit("Canal Row A", -282.36f + 0.57f, -410.37f + 2.94f, 101, 6, 6, 3, 0, 22));
        u.Add(new Unit("Canal Row B", -282.36f - 0.57f, -410.37f - 2.94f, 101, 6, 6, 2, 1, 23));
        u.Add(new Unit("Canal Row C", -284.56f + 0.57f, -421.47f + 2.94f, 101, 6, 6, 2, 0, 24));
        u.Add(new Unit("Canal Row D", -284.56f - 0.57f, -421.47f - 2.94f, 101, 6, 6, 3, 1, 25));
        return u;
    }
    // the chapel: the old Meshy chapel's door looked EAST (Clergyman At The Door / Door Lantern stand at x -245);
    // built from the kit's church pieces: a 4-bay stone nave, a square stone tower in front carrying the double door,
    // the kit's belfry with its bell on top. All at 0.85 so it fits the old footprint (yard wall to the west at x -256.5).
    static readonly Vector2 ChapelDoor = new Vector2(-245.9f, -366.3f);
    static readonly Vector3 ChapelFacing = new Vector3(1f, 0f, 0f);
    const float ChapelScale = 0.85f;

    // ------------------------------------------------------------------ module pools
    static readonly string[] GroundWalls = { "SM_Wall52", "SM_Wall53", "SM_Wall54" };
    static readonly string[] WindowWalls = { "SM_Wall18", "SM_Wall21", "SM_Wall22", "SM_Wall36", "SM_Wall37", "SM_Wall38", "SM_Wall48",
                                             "SM_WallWindowLarge01", "SM_WallWindowLarge03", "SM_WallWindowLarge05", "SM_WallWindowLarge06" };
    static readonly string[] BoardedWalls = { "SM_Wall39", "SM_Wall40", "SM_Wall46", "SM_Wall47", "SM_WallWindowLarge04" };
    static readonly string[] PlainWalls = { "SM_Wall13", "SM_Wall14", "SM_Wall15", "SM_Wall16", "SM_Wall28", "SM_Wall29", "SM_Wall31",
                                            "SM_Wall32", "SM_Wall34", "SM_Wall35", "SM_Wall42", "SM_Wall55", "SM_Wall56" };
    static readonly string[] ChapelWindows = { "SM_WallWindowLarge01", "SM_WallWindowLarge03", "SM_WallWindowLarge05" };
    static readonly Dictionary<string, string> Glass = new Dictionary<string, string>
    {
        { "SM_Wall01", "SM_WallGlass01" }, { "SM_Wall36", "SM_WallGlass01" }, { "SM_Wall37", "SM_WallGlass01" }, { "SM_Wall38", "SM_WallGlass01" },
        { "SM_Wall39", "SM_WallGlass01" }, { "SM_Wall40", "SM_WallGlass01" },
        { "SM_Wall18", "SM_WallGlass02" }, { "SM_Wall21", "SM_WallGlass02" }, { "SM_Wall22", "SM_WallGlass02" }, { "SM_Wall48", "SM_WallGlass02" },
        { "SM_Wall46", "SM_WallGlass02" }, { "SM_Wall47", "SM_WallGlass02" },
        { "SM_WallWindowLarge01", "SM_WallWindowLargeGlass01" }, { "SM_WallWindowLarge03", "SM_WallWindowLargeGlass01" },
        { "SM_WallWindowLarge04", "SM_WallWindowLargeGlass01" }, { "SM_WallWindowLarge05", "SM_WallWindowLargeGlass02" },
        { "SM_WallWindowLarge06", "SM_WallWindowLargeGlass01" },
    };

    // ------------------------------------------------------------------ menus
    [MenuItem("Tools/Kirkestrand/Workers District/Build Kitbash Houses Prefab")]
    public static void BuildMenu() { Debug.Log("[WorkersDistrictBuilder] " + Build()); }

    [MenuItem("Tools/Kirkestrand/Workers District/Place Kitbash Houses In Kirkestrand")]
    public static void PlaceMenu() { Debug.Log("[WorkersDistrictBuilder] " + Place()); }

    [MenuItem("Tools/Kirkestrand/Workers District/Show Meshy Houses Again (Undo Swap)")]
    public static void RevertMenu() { Debug.Log("[WorkersDistrictBuilder] " + Revert()); }

    // ------------------------------------------------------------------ build
    static Dictionary<string, string> _mods;
    static Dictionary<Material, Material> _mats;
    static Material _litGlass;

    [MenuItem("Tools/Kirkestrand/Workers District/Phase 2 - Build Lower Street Prefab")]
    public static void Build2Menu() { Debug.Log("[WorkersDistrictBuilder] " + Build2()); }

    [MenuItem("Tools/Kirkestrand/Workers District/Phase 2 - Place Lower Street In Kirkestrand")]
    public static void Place2Menu() { Debug.Log("[WorkersDistrictBuilder] " + Place2()); }

    [MenuItem("Tools/Kirkestrand/Workers District/Phase 2 - Show Meshy Again (Undo Swap)")]
    public static void Revert2Menu() { Debug.Log("[WorkersDistrictBuilder] " + Revert2()); }

    public static string Build() => BuildSet(Units(), true, PrefabPath, InstanceName);
    public static string Build2() => BuildSet(Units2(), false, PrefabPath2, InstanceName2);
    public static string Place() => PlaceSet(PrefabPath, InstanceName, Replaced);
    public static string Place2() => PlaceSet(PrefabPath2, InstanceName2, Replaced2);
    public static string Revert() => RevertSet(InstanceName, Replaced);
    public static string Revert2() => RevertSet(InstanceName2, Replaced2);

    static string BuildSet(List<Unit> units, bool chapel, string prefabPath, string instanceName)
    {
        var terrain = Terrain.activeTerrain;
        if (!terrain) return "no active terrain: open Kirkestrand first";
        EnsureFolder(OutFolder); EnsureFolder(MatFolder);
        _mods = null; _mats = new Dictionary<Material, Material>(); _litGlass = null;
        var root = new GameObject(instanceName);
        int pieces = 0;
        try
        {
            foreach (var u in units) pieces += BuildUnit(root.transform, u, terrain);
            if (chapel) pieces += BuildChapel(root.transform, terrain);
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath, out bool ok);
            if (!ok) return "save failed";
        }
        finally { Object.DestroyImmediate(root); }
        AssetDatabase.SaveAssets();
        return $"built {prefabPath}: {units.Count} houses{(chapel ? " + chapel" : "")}, {pieces} pieces";
    }

    // houses are built in 3 m kit modules and then scaled: 0.9 gives 2.7 m storeys and a 2.14 m door (people here are 1.8-2 m)
    public const float S = 0.9f;

    static int BuildUnit(Transform root, Unit u, Terrain terrain)
    {
        var rng = new System.Random(u.seed);
        var q = Quaternion.Euler(0, u.face + 180f, 0);
        Vector3 X = q * Vector3.right, Z = q * Vector3.forward, Out = -Z;
        float W = u.w * S, D = u.d * S;
        Vector3 f = new Vector3(u.front.x, 0, u.front.y) - Out * u.setback;
        Vector3 corner = f - X * (W * 0.5f);
        // ground along each wall (side 0 front, 1 right, 2 back, 3 left)
        float gMin = float.MaxValue, gMax = float.MinValue, frontMax = float.MinValue;
        var sideMin = new float[] { float.MaxValue, float.MaxValue, float.MaxValue, float.MaxValue };
        for (int k = 0; k <= 8; k++)
        {
            float a = k / 8f;
            var pts = new[] { corner + X * (W * a), corner + X * W + Z * (D * a), corner + X * (W * a) + Z * D, corner + Z * (D * a) };
            for (int side = 0; side < 4; side++)
            {
                float h = Ground(terrain, pts[side]);
                if (side == 0) frontMax = Mathf.Max(frontMax, h);
                sideMin[side] = Mathf.Min(sideMin[side], h); gMin = Mathf.Min(gMin, h); gMax = Mathf.Max(gMax, h);
            }
        }
        float floor = (u.frontFloor ? frontMax : gMax) + 0.15f;
        var go = new GameObject(u.name);
        go.transform.SetParent(root, false);
        go.transform.SetPositionAndRotation(new Vector3(corner.x, floor, corner.z), q);
        go.transform.localScale = Vector3.one * S;
        var t = go.transform; int n = 0;

        // plinth: stone courses from the floor down to the lowest ground under the walls (local units = world / S)
        float plinth = (floor - gMin + 0.25f) / S;
        int rows = Mathf.Max(1, Mathf.CeilToInt(plinth * S / 1.2f));
        float rowH = plinth / rows;
        for (int r = 0; r < rows; r++)
        {
            float y = -rowH * (r + 1);
            n += Edge(t, u, y, 2f, (s, side) => floor + (y + rowH) * S > sideMin[side] - 0.3f ? "SM_StoneWall" : null, new Vector3(1, rowH / 1.01f, 1), null);
        }
        // storeys
        for (int s = 0; s < u.floors; s++)
        {
            float y = 3f * s; bool ground = s == 0, top = s == u.floors - 1;
            n += Edge(t, u, y, 3f, (i, side) =>
            {
                if (ground && side == 0 && i == u.door) return "SM_WallDoorway03";
                if (u.style == 1) return !ground && (side == 1 || side == 3) ? Pick(rng, ChapelWindows) : Pick(rng, GroundWalls);
                if (u.style == 2) return top ? Pick(rng, ChapelWindows) : Pick(rng, GroundWalls);
                if (ground) return Pick(rng, GroundWalls);
                double r0 = rng.NextDouble();
                if (side == 0) return r0 < 0.15 ? Pick(rng, BoardedWalls) : Pick(rng, WindowWalls);
                if (side == 2) return r0 < 0.25 ? Pick(rng, WindowWalls) : Pick(rng, PlainWalls);
                return r0 < 0.45 ? (r0 < 0.07 ? Pick(rng, BoardedWalls) : Pick(rng, WindowWalls)) : Pick(rng, PlainWalls);
            }, Vector3.one, rng);
        }
        // the door leaf in the doorway, and steps down to the street where the floor stands above it
        if (u.door >= 0)
        {
            Piece(t, "SM_Door01", new Vector3(3f * u.door + 0.97f, 0.02f, 0.06f), 90f, Vector3.one);
            n++;
            var doorW = t.TransformPoint(new Vector3(3f * u.door + 1.5f, 0, 0));
            n += Steps(root, u.name, doorW, X, Out, floor, terrain);
        }
        // roof: SM_RoofClean02 is a whole gable section (ridge 3 m long along its X, 6 m span across its Z),
        // so it is laid in 3 m steps along the depth, its span stretched to the house width
        float roofY = 3f * u.floors, sx = u.w / 6f;
        for (int k = 0; k < Mathf.RoundToInt(u.d / 3f); k++)
        {
            Piece(t, "SM_RoofClean02", new Vector3(0, roofY, 3f * k), 90f, new Vector3(1, 1, sx));
            n++;
        }
        Piece(t, "SM_RoofEnd01", new Vector3(u.w, roofY, 0), 90f, new Vector3(1, 1, sx));
        Piece(t, "SM_RoofEnd01", new Vector3(0, roofY, u.d), 270f, new Vector3(1, 1, sx));
        n += 2;
        // one simple collider for the whole house (the module colliders are stripped)
        var bc = go.AddComponent<BoxCollider>();
        bc.center = new Vector3(u.w * 0.5f, (roofY + 2.5f - plinth) * 0.5f, u.d * 0.5f);
        bc.size = new Vector3(u.w, roofY + 2.5f + plinth, u.d);
        go.isStatic = true; foreach (var c in go.GetComponentsInChildren<Transform>(true)) c.gameObject.isStatic = true;
        return n;
    }

    // stone steps in front of a door whose sill stands more than ~25 cm above the ground outside
    static int Steps(Transform root, string house, Vector3 doorW, Vector3 X, Vector3 Out, float floor, Terrain terrain)
    {
        float g = Mathf.Min(Ground(terrain, doorW + Out * 0.6f), Ground(terrain, doorW + Out * 1.2f));
        float rise = floor - g;
        if (rise < 0.25f) return 0;
        int count = Mathf.Clamp(Mathf.CeilToInt(rise / 0.22f) - 1, 1, 8);
        float stepH = rise / (count + 1), depth = 0.32f;
        var holder = new GameObject(house + " Steps"); holder.transform.SetParent(root, false);
        for (int k = 0; k < count; k++)
        {
            float topY = floor - stepH * (k + 1);
            float bottom = g - 0.3f;
            // SM_StoneWall: 2 m long on its Z (pivot at one end), 1.01 m tall from its pivot, 0.48 m thick
            var p = Piece(holder.transform, "SM_StoneWall", Vector3.zero, 0f, Vector3.one);
            if (!p) break;
            p.transform.rotation = Quaternion.LookRotation(X);
            p.transform.localScale = new Vector3(depth / 0.48f, (topY - bottom) / 1.01f, 1.5f / 2f);
            p.transform.position = new Vector3(doorW.x, bottom, doorW.z) + Out * (0.18f + depth * (k + 0.5f)) - X * 0.75f;
        }
        foreach (var c in holder.GetComponentsInChildren<Transform>(true)) c.gameObject.isStatic = true;
        return count;
    }

    // ------------------------------------------------------------------ chapel
    // local frame: +Z = the way the door looks, X across. Kit church pieces: walls SM_Church01/02 run 2 m on their Z, 6 m tall;
    // roof SM_Church05/10 and gable SM_Church14 lie across the kit's own nave axis (its X), so they are turned -90.
    static int BuildChapel(Transform root, Terrain terrain)
    {
        const float L = 8f, Wh = 4f, T = 3f, towerH = 8f;   // nave length, half width, tower front beyond the nave, tower walls
        float k = ChapelScale;
        var door = new Vector3(ChapelDoor.x, 0, ChapelDoor.y);
        var origin = door - ChapelFacing * ((L + T) * k);
        float g0 = Ground(terrain, door + ChapelFacing * 0.8f), gMin = float.MaxValue;
        foreach (var dz in new[] { 0f, L * 0.5f, L })
            foreach (var dx in new[] { -Wh, 0f, Wh })
                gMin = Mathf.Min(gMin, Ground(terrain, origin + ChapelFacing * (dz * k) + Vector3.Cross(Vector3.up, ChapelFacing) * (-dx * k)));
        float floor = g0 + 0.12f;
        var go = new GameObject("Chapel"); go.transform.SetParent(root, false);
        go.transform.SetPositionAndRotation(new Vector3(origin.x, floor, origin.z), Quaternion.LookRotation(ChapelFacing));
        go.transform.localScale = Vector3.one * k;
        var t = go.transform; int n = 0;
        var rng = new System.Random(41);
        // nave side walls, a window in every other bay
        for (int i = 0; i < L / 2; i++)
        {
            string m = i % 2 == 1 ? "SM_Church02" : "SM_Church01";
            Piece(t, m, new Vector3(-Wh, 0, 2f * i), 0f, Vector3.one); Piece(t, m, new Vector3(Wh, 0, 2f * i), 0f, Vector3.one); n += 2;
            if (m == "SM_Church02") { Piece(t, "SM_Church02_Glass", new Vector3(-Wh, 0, 2f * i), 0f, Vector3.one); Piece(t, "SM_Church02_Glass", new Vector3(Wh, 0, 2f * i), 0f, Vector3.one); n += 2; }
            Piece(t, i % 2 == 0 ? "SM_Church05" : "SM_Church10", new Vector3(0, 0, 2f * i), -90f, Vector3.one); n++;
        }
        // gables, back and front (the tower stands in front of the front one)
        Piece(t, "SM_Church14", new Vector3(0, 0, 0), 90f, Vector3.one);
        Piece(t, "SM_Church14", new Vector3(0, 0, L), -90f, Vector3.one); n += 2;
        // the tower: 4 x 4 m, side walls 8 m, a front with the doorway and the double church door, the belfry on top
        float sy = towerH / 6f;
        foreach (var x in new[] { -2f, 2f })
            for (int j = 0; j < 2; j++) { Piece(t, "SM_Church01", new Vector3(x, 0, L - 1f + 2f * j), 0f, new Vector3(1, sy, 1)); n++; }
        float fz = L + T;
        Piece(t, "SM_Church01", new Vector3(-2f, 0, fz), 90f, new Vector3(1, sy, 0.55f));
        Piece(t, "SM_Church01", new Vector3(0.9f, 0, fz), 90f, new Vector3(1, sy, 0.55f));
        Piece(t, "SM_Church01", new Vector3(-0.9f, 3.3f, fz), 90f, new Vector3(1, (towerH - 3.3f) / 6f, 0.9f));
        Piece(t, "SM_ChurchDoor01", new Vector3(-0.92f, 0, fz - 0.02f), 90f, Vector3.one);
        Piece(t, "SM_ChurchDoor02", new Vector3(0.92f, 0, fz - 0.02f), 90f, Vector3.one);
        Piece(t, "SM_Church11", new Vector3(0.3f, towerH - 7.95f, L + 1f), -90f, Vector3.one);
        n += 6;
        // a stone plinth course down to the ground where it falls away
        float drop = (floor - gMin) / k;
        if (drop > 0.2f)
        {
            float h = drop + 0.3f;
            for (int i = 0; i < L / 2; i++)
            {
                Piece(t, "SM_StoneWall", new Vector3(-Wh, -h, 2f * i), 0f, new Vector3(1, h / 1.01f, 1));
                Piece(t, "SM_StoneWall", new Vector3(Wh, -h, 2f * i), 0f, new Vector3(1, h / 1.01f, 1)); n += 2;
            }
            for (int i = 0; i < 4; i++) { Piece(t, "SM_StoneWall", new Vector3(-Wh + 2f * i, -h, 0), 90f, new Vector3(1, h / 1.01f, 1)); n++; }
        }
        var hall = go.AddComponent<BoxCollider>(); hall.center = new Vector3(0, 4f, L * 0.5f); hall.size = new Vector3(2f * Wh, 8f, L);
        var tower = new GameObject("Tower Collider"); tower.transform.SetParent(t, false);
        var tc = tower.AddComponent<BoxCollider>(); tc.center = new Vector3(0, 6f, L + 1f); tc.size = new Vector3(4f, 12f, 4f);
        foreach (var c in go.GetComponentsInChildren<Transform>(true)) c.gameObject.isStatic = true;
        return n;
    }

    // ground height under p (Kirkestrand has several terrain tiles; activeTerrain alone samples the wrong one)
    static float Ground(Terrain fallback, Vector3 p)
    {
        // tiles overlap here, so trust the terrain colliders (what the player walks on): highest terrain hit wins
        float best = float.MinValue;
        foreach (var hit in Physics.RaycastAll(new Vector3(p.x, 200f, p.z), Vector3.down, 400f, ~0, QueryTriggerInteraction.Ignore))
            if (hit.collider is TerrainCollider) best = Mathf.Max(best, hit.point.y);
        return best > float.MinValue ? best : fallback.SampleHeight(p) + fallback.transform.position.y;
    }

    // walls (or plinth stones) around the footprint, module length len; side 0 front, 1 right, 2 back, 3 left
    static int Edge(Transform t, Unit u, float y, float len, System.Func<int, int, string> pick, Vector3 scale, System.Random rng)
    {
        // modules that don't divide the side evenly (2 m stones on a 9 m side) are stretched a little to close it
        int nw = Mathf.CeilToInt(u.w / len - 0.01f), nd = Mathf.CeilToInt(u.d / len - 0.01f);
        float lw = u.w / nw, ld = u.d / nd, n = 0;
        var sw = new Vector3(scale.x, scale.y, scale.z * lw / len); var sd = new Vector3(scale.x, scale.y, scale.z * ld / len);
        for (int i = 0; i < nw; i++) { Wall(t, pick(i, 0), new Vector3(lw * i, y, 0), 90f, sw, rng); n++; }
        for (int j = 0; j < nd; j++) { Wall(t, pick(j, 1), new Vector3(u.w, y, ld * j), 0f, sd, rng); n++; }
        for (int i = 0; i < nw; i++) { Wall(t, pick(i, 2), new Vector3(lw * (i + 1), y, u.d), 270f, sw, rng); n++; }
        for (int j = 0; j < nd; j++) { Wall(t, pick(j, 3), new Vector3(0, y, ld * (j + 1)), 180f, sd, rng); n++; }
        return (int)n;
    }

    static void Wall(Transform t, string mod, Vector3 lp, float rotY, Vector3 scale, System.Random rng)
    {
        if (mod == null) return;   // buried plinth course
        Piece(t, mod, lp, rotY, scale);
        if (Glass.TryGetValue(mod, out var g))
        {
            var gl = Piece(t, g, lp, rotY, scale);
            if (gl && rng != null && rng.NextDouble() < 0.35)
                foreach (var r in gl.GetComponentsInChildren<Renderer>(true)) r.sharedMaterials = r.sharedMaterials.Select(m => LitGlass(m)).ToArray();
        }
    }

    static GameObject Piece(Transform parent, string mod, Vector3 lp, float rotY, Vector3 scale)
    {
        var path = ModPath(mod);
        if (path == null) { Debug.LogWarning("[WorkersDistrictBuilder] missing module " + mod); return null; }
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(pf);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = lp; go.transform.localRotation = Quaternion.Euler(0, rotY, 0); go.transform.localScale = scale;
        Dress(go);
        return go;
    }

    static void Dress(GameObject go)
    {
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.sharedMaterials = r.sharedMaterials.Select(Tinted).ToArray();
    }

    static string Pick(System.Random rng, string[] pool) => pool[rng.Next(pool.Length)];

    static string ModPath(string name)
    {
        if (_mods == null)
        {
            _mods = new Dictionary<string, string>();
            foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { KitFolder }))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                var n = System.IO.Path.GetFileNameWithoutExtension(p);
                if (!_mods.ContainsKey(n) || p.Contains("/Prefabs/")) _mods[n] = p;
            }
        }
        return _mods.TryGetValue(name, out var path) ? path : null;
    }

    // ------------------------------------------------------------------ materials
    static Material Tinted(Material m)
    {
        if (!m) return m;
        if (_mats.TryGetValue(m, out var done)) return done;
        Color? tint = null;
        switch (m.name)
        {
            case "M_Daub": tint = new Color(0.66f, 0.56f, 0.44f, 0f); break;
            case "M_Wood": tint = new Color(0.50f, 0.42f, 0.36f, 0f); break;
            case "M_Cobblestone": tint = new Color(0.70f, 0.67f, 0.63f, 0f); break;
            case "M_Roof": tint = new Color(0.25f, 0.28f, 0.31f, 0f); break;
            case "M_Stone_Blocks": tint = new Color(0.82f, 0.77f, 0.72f, 0f); break;
        }
        if (tint == null || !m.HasProperty("_Albedo_Tint")) { _mats[m] = m; return m; }
        string path = MatFolder + "/" + m.name + "_WD.mat";
        var copy = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!copy) { copy = new Material(m) { name = m.name + "_WD" }; AssetDatabase.CreateAsset(copy, path); }
        else copy.CopyPropertiesFromMaterial(m);
        copy.SetColor("_Albedo_Tint", tint.Value);
        copy.enableInstancing = true;
        EditorUtility.SetDirty(copy);
        _mats[m] = copy;
        return copy;
    }

    static Material LitGlass(Material m)
    {
        if (!m || !m.name.StartsWith("M_Glass01")) return m;
        if (_litGlass) return _litGlass;
        string path = MatFolder + "/M_Glass01_WDLit.mat";
        var copy = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!copy) { copy = new Material(m) { name = "M_Glass01_WDLit" }; AssetDatabase.CreateAsset(copy, path); }
        else copy.CopyPropertiesFromMaterial(m);
        if (copy.HasProperty("_Use_Emission")) copy.SetFloat("_Use_Emission", 1f);
        if (copy.HasProperty("_Emission_Color")) copy.SetColor("_Emission_Color", new Color(1.6f, 0.85f, 0.38f, 1f));
        copy.EnableKeyword("_EMISSION");
        copy.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        copy.enableInstancing = true;
        EditorUtility.SetDirty(copy);
        _litGlass = copy;
        return copy;
    }

    // ------------------------------------------------------------------ place / revert
    static string PlaceSet(string prefabPath, string instanceName, string[] replaced)
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.name != "Kirkestrand") { scene = EditorSceneManager.GetSceneByName("Kirkestrand"); if (!scene.isLoaded) return "Kirkestrand is not open"; }
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (!pf) return "build the prefab first";
        foreach (var r in scene.GetRootGameObjects())
            if (r.name == instanceName || PrefabUtility.GetCorrespondingObjectFromSource(r) == pf) { Undo.DestroyObjectImmediate(r); }
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf, scene);
        inst.name = instanceName;
        Undo.RegisterCreatedObjectUndo(inst, "Place Workers District kitbash");
        var off = new List<string>();
        foreach (var r in scene.GetRootGameObjects())
        {
            if (!MeshyRoots.Contains(r.name)) continue;
            foreach (Transform c in r.transform)
                if (replaced.Contains(c.name) && c.gameObject.activeSelf) { Undo.RecordObject(c.gameObject, "Meshy off"); c.gameObject.SetActive(false); off.Add(c.name); }
        }
        EditorSceneManager.MarkSceneDirty(scene);
        return $"placed {instanceName}; Meshy switched off ({off.Count}): {string.Join(", ", off)}";
    }

    static string RevertSet(string instanceName, string[] replaced)
    {
        var scene = EditorSceneManager.GetSceneByName("Kirkestrand");
        if (!scene.isLoaded) return "Kirkestrand is not open";
        int on = 0;
        foreach (var r in scene.GetRootGameObjects())
        {
            if (r.name == instanceName) { Undo.RecordObject(r, "Kitbash off"); r.SetActive(false); }
            if (!MeshyRoots.Contains(r.name)) continue;
            foreach (Transform c in r.transform)
                if (replaced.Contains(c.name) && !c.gameObject.activeSelf) { Undo.RecordObject(c.gameObject, "Meshy on"); c.gameObject.SetActive(true); on++; }
        }
        EditorSceneManager.MarkSceneDirty(scene);
        return $"Meshy houses back on ({on}); {instanceName} switched off";
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        var parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
}
