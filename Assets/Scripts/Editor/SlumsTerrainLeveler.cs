using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Levels the Kirkestrand terrain to the slums cobble floor (Floor_WetCobbles), so the player, who walks on the
/// terrain collider, stands on the cobbles instead of inside them. Everything in the area then follows the ground:
/// each object moves by how much the terrain under it moved. Street pieces are moved in the street prefab, the
/// scene's own objects in the open scene (left unsaved, with Undo). The old heights are written to TerrainBackups/.
/// </summary>
public static class SlumsTerrainLeveler
{
    const float UnderFloor = 0.02f;   // terrain sits this far under the cobbles
    const float BlendMeters = 4f;     // soft edge around the floor so there is no step
    const float UnitMaxSize = 15f;    // bigger groups are split into their children

    [MenuItem("Tools/Kirkestrand/Slums/Level Terrain And Objects To Cobble Floor")]
    public static void Menu() { Debug.Log("[SlumsTerrainLeveler] " + Level(false)); }

    public static string Level(bool dryRun)
    {
        var scene = SceneManager.GetSceneByPath("Assets/Scenes/Kirkestrand.unity");
        if (!scene.isLoaded) return "Kirkestrand is not open";
        Transform floor = null;
        foreach (var r in scene.GetRootGameObjects())
            foreach (var t in r.GetComponentsInChildren<Transform>(true))
                if (t.name == "Floor_WetCobbles") floor = t;
        if (!floor) return "Floor_WetCobbles not found";
        var street = floor.parent;
        var fb = floor.GetComponent<Renderer>().bounds;

        Terrain ter = null;
        foreach (var t in Terrain.activeTerrains)
        {
            var p = t.transform.position; var s = t.terrainData.size;
            if (fb.center.x >= p.x && fb.center.x <= p.x + s.x && fb.center.z >= p.z && fb.center.z <= p.z + s.z) ter = t;
        }
        if (!ter) return "no terrain under the floor";
        var td = ter.terrainData; var tp = ter.transform.position; var size = td.size; int res = td.heightmapResolution;
        float cell = size.x / (res - 1);

        // floor surface via a hidden collider copy of the cobble mesh
        var probe = new GameObject("tmpFloorProbe") { hideFlags = HideFlags.HideAndDontSave };
        probe.transform.SetPositionAndRotation(floor.position, floor.rotation);
        probe.transform.localScale = floor.lossyScale;
        var mc = probe.AddComponent<MeshCollider>(); mc.sharedMesh = floor.GetComponent<MeshFilter>().sharedMesh;
        Physics.SyncTransforms();
        float FloorY(float x, float z) => mc.Raycast(new Ray(new Vector3(x, fb.max.y + 50f, z), Vector3.down), out var h, 200f) ? h.point.y : float.NaN;

        int ix0 = Mathf.Clamp(Mathf.FloorToInt((fb.min.x - BlendMeters - tp.x) / cell), 0, res - 1);
        int ix1 = Mathf.Clamp(Mathf.CeilToInt((fb.max.x + BlendMeters - tp.x) / cell), 0, res - 1);
        int iz0 = Mathf.Clamp(Mathf.FloorToInt((fb.min.z - BlendMeters - tp.z) / cell), 0, res - 1);
        int iz1 = Mathf.Clamp(Mathf.CeilToInt((fb.max.z + BlendMeters - tp.z) / cell), 0, res - 1);
        int w = ix1 - ix0 + 1, h = iz1 - iz0 + 1;
        var old = td.GetHeights(ix0, iz0, w, h);            // [z, x], normalised
        var delta = new float[h, w]; var inside = new bool[h, w];
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                float x = tp.x + (ix0 + i) * cell, z = tp.z + (iz0 + j) * cell;
                float fy = FloorY(x, z); if (float.IsNaN(fy)) continue;
                inside[j, i] = true;
                delta[j, i] = (fy - UnderFloor) - (tp.y + old[j, i] * size.y);
            }
        Object.DestroyImmediate(probe);

        // soft ring: outside samples take the nearest floor sample's change, fading to zero over BlendMeters
        int R = Mathf.CeilToInt(BlendMeters / cell);
        var ring = new float[h, w];
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                if (inside[j, i]) { ring[j, i] = delta[j, i]; continue; }
                float best = float.MaxValue, d0 = 0f;
                for (int dj = -R; dj <= R; dj++)
                    for (int di = -R; di <= R; di++)
                    {
                        int jj = j + dj, ii = i + di;
                        if (jj < 0 || ii < 0 || jj >= h || ii >= w || !inside[jj, ii]) continue;
                        float d = Mathf.Sqrt(di * di + dj * dj) * cell;
                        if (d < best) { best = d; d0 = delta[jj, ii]; }
                    }
                if (best <= BlendMeters) ring[j, i] = d0 * Mathf.SmoothStep(1f, 0f, best / BlendMeters);
            }

        var neu = new float[h, w]; float dMin = 0, dMax = 0; int changed = 0;
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                neu[j, i] = Mathf.Clamp01(old[j, i] + ring[j, i] / size.y);
                if (Mathf.Abs(ring[j, i]) > 0.001f) { changed++; dMin = Mathf.Min(dMin, ring[j, i]); dMax = Mathf.Max(dMax, ring[j, i]); }
            }

        // objects in the area, measured against the old ground before the terrain changes
        float OldGround(Vector3 p) => ter.SampleHeight(p) + tp.y;
        var units = new List<Transform>();
        var area = new Bounds(fb.center, fb.size + new Vector3(BlendMeters * 2f, 1000f, BlendMeters * 2f));
        foreach (var r in scene.GetRootGameObjects()) Collect(r.transform, floor, ter, area, units);
        var before = new Dictionary<Transform, float>();
        foreach (var u in units) before[u] = OldGround(Center(u));

        string summary = $"terrain samples changed {changed} ({dMin:F2}..{dMax:F2} m), objects in area {units.Count}";
        if (dryRun) return "DRY RUN " + summary;

        // backup of the old heights (raw floats, outside Assets so Unity does not import it)
        string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "TerrainBackups");
        Directory.CreateDirectory(dir);
        string stamp = System.DateTime.Now.ToString("yyyy-MM-dd_HHmmss");
        string bak = Path.Combine(dir, $"{td.name}_slums_{stamp}.heights");
        using (var bw = new BinaryWriter(File.Create(bak)))
        {
            bw.Write(ix0); bw.Write(iz0); bw.Write(w); bw.Write(h);
            for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) bw.Write(old[j, i]);
        }

        Undo.RegisterCompleteObjectUndo(td, "Level slums terrain to cobble floor");
        td.SetHeights(ix0, iz0, neu);
        ter.Flush();
        EditorUtility.SetDirty(td);
        AssetDatabase.SaveAssetIfDirty(td);

        // move each object by the change of the ground under it
        var log = new StringBuilder();
        var moves = new List<KeyValuePair<Transform, float>>();
        int sceneMoved = 0; float oMin = 0, oMax = 0;
        foreach (var u in units)
        {
            float d = ter.SampleHeight(Center(u)) + tp.y - before[u];
            if (Mathf.Abs(d) < 0.003f) continue;
            oMin = Mathf.Min(oMin, d); oMax = Mathf.Max(oMax, d);
            moves.Add(new KeyValuePair<Transform, float>(u, d));
        }
        var (inPrefab, inScene) = MoveStreetPieces(street, moves, log);
        sceneMoved = inScene;
        summary += $", street pieces moved in prefab {inPrefab}";
        if (sceneMoved > 0) EditorSceneManager.MarkSceneDirty(scene);
        File.WriteAllText(Path.ChangeExtension(bak, ".objects.txt"), log.ToString());
        return summary + $", scene objects moved {sceneMoved} (object change {oMin:F2}..{oMax:F2} m), backup {bak}";
    }

    // ------------------------------------------------------------------ structures onto the floor
    static readonly string[] StructureGroups = { "Woods", "WindowsAndWalls", "TriangleFinishes", "Metals", "Doors", "Clothes", "Dressing" };
    static readonly HashSet<string> FoundationGroups = new HashSet<string> { "Woods", "WindowsAndWalls", "Doors", "Metals" };

    [MenuItem("Tools/Kirkestrand/Slums/Seat Street Buildings On Cobble Floor")]
    public static void SeatMenu() { Debug.Log("[SlumsTerrainLeveler] " + SeatStructures(false)); }

    /// <summary>The AD buildings stood on raised pavements, so on the flat cobbles they float. Every wall, door and
    /// post that hangs above the cobbles drops onto them; the pieces it carries (roofs, upper floors, awnings, lamps)
    /// drop by the weighted gap of the feet around them, so buildings stay together. Moves go into the street prefab.</summary>
    public static string SeatStructures(bool dryRun)
    {
        var scene = SceneManager.GetSceneByPath("Assets/Scenes/Kirkestrand.unity");
        Transform floor = null;
        foreach (var r in scene.GetRootGameObjects())
            foreach (var t in r.GetComponentsInChildren<Transform>(true))
                if (t.name == "Floor_WetCobbles") floor = t;
        if (!floor) return "Floor_WetCobbles not found";
        var street = floor.parent;

        var probe = new GameObject("tmpFloorProbe") { hideFlags = HideFlags.HideAndDontSave };
        probe.transform.SetPositionAndRotation(floor.position, floor.rotation);
        probe.transform.localScale = floor.lossyScale;
        var mc = probe.AddComponent<MeshCollider>(); mc.sharedMesh = floor.GetComponent<MeshFilter>().sharedMesh;
        Physics.SyncTransforms();
        float FloorY(float x, float z) => mc.Raycast(new Ray(new Vector3(x, 100f, z), Vector3.down), out var h, 300f) ? h.point.y : float.NaN;

        var units = new List<Transform>(); var group = new List<string>();
        foreach (var gName in StructureGroups)
        {
            var g = street.Find(gName); if (!g) continue;
            int before = units.Count; Units(g, units);
            for (int i = before; i < units.Count; i++) group.Add(gName);
        }
        int n = units.Count;
        var bounds = new Bounds[n]; var has = new bool[n];
        for (int i = 0; i < n; i++)
        {
            var rs = units[i].GetComponentsInChildren<MeshRenderer>(true);
            if (rs.Length == 0) continue;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            bounds[i] = b; has[i] = true;
        }

        // feet: walls, doors and posts standing near the cobbles; each drops by its own gap
        var dropOf = new float[n]; var isFoot = new bool[n];
        var footPos = new List<Vector2>(); var footGap = new List<float>(); var dbg = new StringBuilder();
        for (int i = 0; i < n; i++)
        {
            if (!has[i] || !FoundationGroups.Contains(group[i])) continue;
            var b = bounds[i];
            if (b.size.y < (group[i] == "WindowsAndWalls" ? 2.5f : group[i] == "Metals" ? 1.5f : 1f)) continue;   // short wall bits are windows/sills, short metal is railings/frames
            float fy = float.MaxValue;
            foreach (var p in new[] { b.center, new Vector3(b.min.x, 0, b.min.z), new Vector3(b.max.x, 0, b.max.z), new Vector3(b.min.x, 0, b.max.z), new Vector3(b.max.x, 0, b.min.z) })
            { float y = FloorY(p.x, p.z); if (!float.IsNaN(y)) fy = Mathf.Min(fy, y); }
            if (fy == float.MaxValue) continue;
            float gap = b.min.y - fy;
            if (gap < -0.05f || gap > 0.6f) continue;   // deep in the ground, or a piece meant to hang (window, beam)
            gap = Mathf.Max(0f, gap);                    // seated feet still hold their neighbours in place
            isFoot[i] = true; dropOf[i] = gap;
            if (group[i] == "Metals") continue;          // leaning sheets drop alone, they carry nothing
            footPos.Add(new Vector2(b.center.x, b.center.z)); footGap.Add(gap);
            if (dryRun && gap > 0.05f) dbg.Append($"{units[i].name}:{gap:F2} ");
        }
        Object.DestroyImmediate(probe);

        // everything else (roofs, upper floors, awnings, lamps, laundry) follows the feet around it
        const float Reach = 5f;
        int followers = 0;
        for (int i = 0; i < n; i++)
        {
            if (!has[i] || isFoot[i]) continue;
            var b = bounds[i]; float wsum = 0, gsum = 0;
            // nearest point of the piece to each foot, so long beams and roofs take their supports into account
            for (int k = 0; k < footPos.Count; k++)
            {
                var fp = footPos[k];
                float dx = Mathf.Max(0, Mathf.Max(b.min.x - fp.x, fp.x - b.max.x)), dz = Mathf.Max(0, Mathf.Max(b.min.z - fp.y, fp.y - b.max.z));
                float d = Mathf.Sqrt(dx * dx + dz * dz); if (d > Reach) continue;
                float w = 1f / (0.25f + d * d); wsum += w; gsum += w * footGap[k];
            }
            if (wsum > 0) { dropOf[i] = gsum / wsum; followers++; }
        }

        float dMin = 9, dMax = 0; int moving = 0;
        for (int i = 0; i < n; i++) if (dropOf[i] > 0.005f) { moving++; dMin = Mathf.Min(dMin, dropOf[i]); dMax = Mathf.Max(dMax, dropOf[i]); }
        string summary = $"pieces {n}, feet {footPos.Count}, followers {followers}, moving {moving} (drop {dMin:F2}..{dMax:F2} m)";
        if (dryRun) return "DRY RUN " + summary + "\n" + dbg;

        var moves = new List<KeyValuePair<Transform, float>>();
        for (int i = 0; i < n; i++) if (has[i] && dropOf[i] > 0.005f) moves.Add(new KeyValuePair<Transform, float>(units[i], -dropOf[i]));
        var log = new StringBuilder();
        var (moved, movedScene) = MoveStreetPieces(street, moves, log);
        string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "TerrainBackups");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, $"slums_seat_buildings_{System.DateTime.Now:yyyy-MM-dd_HHmmss}.txt"), log.ToString());
        return summary + $", moved in prefab {moved}, in scene {movedScene}";
    }

    /// <summary>Moves street pieces up/down. A piece goes through its own source object in the street prefab (the
    /// scene instance has added/removed children, so sibling order does not match the asset); pieces the scene added
    /// or whose position the scene overrides are moved in the scene, with Undo.</summary>
    public static (int prefab, int scene) MoveStreetPieces(Transform street, List<KeyValuePair<Transform, float>> moves, StringBuilder log)
    {
        string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(street.gameObject);
        var root = PrefabUtility.LoadPrefabContents(path);
        int inPrefab = 0, inScene = 0;
        foreach (var m in moves)
        {
            var u = m.Key; float d = m.Value;
            var src = PrefabUtility.GetCorrespondingObjectFromSource(u);
            Transform target = null; string ip = null;
            if (src && AssetDatabase.GetAssetPath(src) == path && !HasPositionOverride(u))
            {
                ip = IndexPath(src.root, src);
                target = FromIndexPath(root.transform, ip);
                if (target && target.name != src.name) target = null;
            }
            if (target)
            {
                target.position += Vector3.up * d; inPrefab++;   // the street is only yawed, so world up is prefab up
                log.AppendLine($"prefab\t{ip}\t{u.name}\t{d:F4}");
            }
            else
            {
                Undo.RecordObject(u, "Move slums piece");
                u.position += Vector3.up * d; inScene++;
                log.AppendLine($"scene\t{u.GetHierarchyPathSafe()}\t{d:F4}");
            }
        }
        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        if (inScene > 0) EditorSceneManager.MarkSceneDirty(street.gameObject.scene);
        return (inPrefab, inScene);
    }

    static void Units(Transform t, List<Transform> list)
    {
        foreach (Transform c in t)
        {
            if (c.GetComponent<Renderer>() || c.GetComponent<LODGroup>()) list.Add(c);
            else if (c.childCount > 0) Units(c, list);
        }
    }

    static void Collect(Transform t, Transform floor, Terrain ter, Bounds area, List<Transform> units)
    {
        if (t == floor || t.name == "Atmosphere_StreetMist") return;
        var rs = t.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return;
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        if (b.max.x < area.min.x || b.min.x > area.max.x || b.max.z < area.min.z || b.min.z > area.max.z) return;
        bool holdsGround = t.GetComponentInChildren<Terrain>(true) || t.Find("Floor_WetCobbles");
        bool small = b.size.x <= UnitMaxSize && b.size.z <= UnitMaxSize;
        if (small && !holdsGround)
        {
            if (area.Contains(new Vector3(b.center.x, area.center.y, b.center.z))) units.Add(t);
            return;
        }
        foreach (Transform c in t) Collect(c, floor, ter, area, units);
    }

    static Vector3 Center(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>(true);
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        return b.center;
    }

    static bool HasPositionOverride(Transform t)
    {
        var src = PrefabUtility.GetCorrespondingObjectFromSource(t);
        var root = PrefabUtility.GetNearestPrefabInstanceRoot(t);
        var mods = root ? PrefabUtility.GetPropertyModifications(root) : null;
        if (mods == null) return false;
        foreach (var m in mods) if (m.target == src && m.propertyPath.StartsWith("m_LocalPosition")) return true;
        return false;
    }

    static string IndexPath(Transform root, Transform t)
    {
        var parts = new List<string>();
        for (var c = t; c != root; c = c.parent) parts.Insert(0, c.GetSiblingIndex().ToString());
        return string.Join("/", parts);
    }

    static Transform FromIndexPath(Transform root, string path)
    {
        var t = root;
        foreach (var p in path.Split('/'))
        {
            int i = int.Parse(p);
            if (i >= t.childCount) return null;
            t = t.GetChild(i);
        }
        return t;
    }

    static string GetHierarchyPathSafe(this Transform t)
    {
        var s = t.name;
        for (var c = t.parent; c; c = c.parent) s = c.name + "/" + s;
        return s;
    }
}
