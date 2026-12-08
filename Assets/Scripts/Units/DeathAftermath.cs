using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// What happens to a body after its death animation: a pool of blood spreads under it, then the body fades out.
/// The stain stays on the ground (its own object, not a child of the unit, no collider, never an occupant of a tile).
///
/// Build-safe: the blood material and the transparent "fade" templates live in Resources/Effects/Death, so their
/// shader variants are always in the build. A fading material is a clone of the template with only the base
/// texture/colour copied (the exact variant of the template, nothing that could be stripped).
/// </summary>
public static class DeathAftermath
{
    const string Folder = "Effects/Death/";
    static Material _blood, _fadeLit, _fadeSimple;
    static Transform _stainRoot;

    static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    static readonly int MainTex = Shader.PropertyToID("_MainTex");
    static readonly int Color_ = Shader.PropertyToID("_Color");

    // --- blood -------------------------------------------------------------------------------------------------

    /// <summary>Spreads a pool of blood under the body (grows over 'seconds'). Returns the stain.</summary>
    public static GameObject SpreadBlood(Unit unit, float seconds = 1.4f)
    {
        if (unit == null) return null;
        if (_blood == null) _blood = Resources.Load<Material>(Folder + "BloodPool");
        if (_blood == null) { Debug.LogWarning("[DeathAftermath] Missing Resources/" + Folder + "BloodPool.mat"); return null; }

        // where the body lies: the centre of its meshes (the fall moves it away from the unit's root)
        Vector3 c = unit.transform.position;
        bool any = false; Bounds b = default;
        foreach (var r in unit.GetComponentsInChildren<Renderer>())
        {
            if (!(r is SkinnedMeshRenderer || r is MeshRenderer) || !r.enabled) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        if (any) { c.x = b.center.x; c.z = b.center.z; }

        Vector3 pos = new Vector3(c.x, unit.transform.position.y, c.z);
        if (FloorY(pos, 1.2f, out float gy)) pos.y = gy;

        float cell = GridManager.Instance != null ? GridManager.Instance.CellSize : 1f;
        float size = cell * Random.Range(1.9f, 2.2f);       // the pool texture is mostly empty around the blood
        return Stain("BloodStain_" + unit.name, pos, new Vector2(size * Random.Range(0.9f, 1.1f), size),
                     Random.Range(0f, 360f), seconds, unit.gameObject);
    }

    /// <summary>A smaller stain where blood lands on the ground (a finisher's spray). 'size' is in metres
    /// (x across, y along 'along'); 'near' puts it in that object's scene.</summary>
    public static GameObject Splat(Vector3 at, Vector3 along, Vector2 size, float seconds, GameObject near)
    {
        if (FloorY(at, 1.2f, out float gy)) at.y = gy;
        along.y = 0f;
        float yaw = along.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(along).eulerAngles.y : Random.Range(0f, 360f);
        return Stain("BloodSplat", at, size, yaw, seconds, near);
    }

    static GameObject Stain(string name, Vector3 pos, Vector2 size, float yaw, float seconds, GameObject near)
    {
        if (_blood == null) _blood = Resources.Load<Material>(Folder + "BloodPool");
        if (_blood == null) return null;
        var go = new GameObject(name);
        if (near != null && near.scene.IsValid()) SceneManager.MoveGameObjectToScene(go, near.scene);
        go.transform.SetParent(StainRoot(near), true);
        go.transform.SetPositionAndRotation(pos, Quaternion.identity);
        go.transform.localScale = Vector3.one;

        var mf = go.AddComponent<MeshFilter>();
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = _blood;
        mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = true;
        mr.lightProbeUsage = LightProbeUsage.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

        var grow = go.AddComponent<BloodGrow>();
        grow.Init(mf, size, yaw, seconds);
        return go;
    }

    static Transform StainRoot(GameObject near)
    {
        Scene sc = near != null ? near.scene : SceneManager.GetActiveScene();
        if (_stainRoot != null && _stainRoot.gameObject.scene == sc) return _stainRoot;
        var root = new GameObject("BloodStains");
        if (sc.IsValid()) SceneManager.MoveGameObjectToScene(root, sc);
        _stainRoot = root.transform;
        return _stainRoot;
    }

    /// <summary>
    /// A body lying across a slope (stairs, a ramp): the death animation lays it flat at the height of the tile it
    /// stood on, so the part over the higher steps went into them. Tilts the whole body (around its hips) so head and
    /// feet follow the ground under them, over 'seconds'. Flat ground: nothing changes.
    /// </summary>
    public static IEnumerator LayOnSlope(Unit unit, float seconds = 0.35f)
    {
        if (unit == null) yield break;
        Animator an = unit.GetComponentInChildren<Animator>();
        if (an == null || !an.isHuman) yield break;
        Transform hips = an.GetBoneTransform(HumanBodyBones.Hips), head = an.GetBoneTransform(HumanBodyBones.Head);
        Transform lf = an.GetBoneTransform(HumanBodyBones.LeftFoot), rf = an.GetBoneTransform(HumanBodyBones.RightFoot);
        if (hips == null || head == null || lf == null || rf == null) yield break;

        Vector3 feet = (lf.position + rf.position) * 0.5f, h = head.position, pivot = hips.position;
        Vector3 axisFlat = h - feet; axisFlat.y = 0f;
        float run = axisFlat.magnitude;
        if (run < 0.5f) yield break;                                 // not lying (still standing / kneeling)
        if (!GroundY(h, out float gHead) || !GroundY(feet, out float gFeet) || !GroundY(pivot, out float gHips)) yield break;
        // the ground found must be near the body (a ray that hit a rock, a crate or a roof above it is not the ground
        // it lies on): otherwise the body stays as the animation left it
        float bodyY = unit.transform.position.y;
        if (Mathf.Abs(gHead - bodyY) > 0.9f || Mathf.Abs(gFeet - bodyY) > 0.9f || Mathf.Abs(gHips - bodyY) > 0.9f) yield break;
        float rise = gHead - gFeet;
        float lift = Mathf.Clamp(gHips - bodyY, -0.4f, 0.6f) + 0.06f;
        if (Mathf.Abs(rise) < 0.15f && Mathf.Abs(lift - 0.06f) < 0.1f) yield break;   // flat enough

        float angle = Mathf.Clamp(Mathf.Atan2(rise, run) * Mathf.Rad2Deg, -25f, 25f);   // a slope or steps, never a wall
        Vector3 axis = Vector3.Cross(Vector3.up, axisFlat.normalized);
        // the axis whose positive turn lifts the head when the ground rises toward it
        if ((Quaternion.AngleAxis(10f, axis) * (h - pivot)).y < (h - pivot).y) axis = -axis;

        Transform root = unit.transform;
        Vector3 p0 = root.position; Quaternion r0 = root.rotation;
        Quaternion turn = Quaternion.AngleAxis(angle, axis);
        Vector3 p1 = pivot + turn * (p0 - pivot) + Vector3.up * lift;
        Quaternion r1 = turn * r0;
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, seconds))
        {
            if (root == null) yield break;
            float k = Mathf.SmoothStep(0f, 1f, t);
            root.SetPositionAndRotation(Vector3.Lerp(p0, p1, k), Quaternion.Slerp(r0, r1, k));
            yield return null;
        }
        if (root != null) root.SetPositionAndRotation(p1, r1);
    }

    /// <summary>The height of the real ground (terrain, or the level's floor meshes) at a point: never the grid
    /// tiles (their colliders float above the ground), the units, or triggers.</summary>
    public static bool GroundY(Vector3 p, out float y)
    {
        // the nearest real surface (terrain collider or a floor mesh: a bridge, stones over the terrain)
        y = p.y;
        float best = float.MaxValue; bool found = false;
        foreach (var h in Physics.RaycastAll(new Vector3(p.x, p.y + 3f, p.z), Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.collider.GetComponentInParent<Unit>() != null || h.collider.GetComponentInParent<GridTile>() != null) continue;
            if (h.distance < best) { best = h.distance; y = h.point.y; found = true; }
        }
        if (found) return true;

        // no collider there: the terrain's height
        foreach (var t in Terrain.activeTerrains)
        {
            if (t == null || t.terrainData == null) continue;
            Vector3 tp = t.transform.position, sz = t.terrainData.size;
            if (p.x < tp.x || p.x > tp.x + sz.x || p.z < tp.z || p.z > tp.z + sz.z) continue;
            y = t.SampleHeight(p) + tp.y;
            return true;
        }
        return false;
    }

    /// <summary>
    /// The floor for blood: like GroundY, but only surfaces you can see (an invisible blocker or wall collider has
    /// no renderer: blood never climbs it) and only from a little above the point (never the top of a crate or a
    /// roof over it).
    /// </summary>
    public static bool FloorY(Vector3 p, float above, out float y)
    {
        y = p.y;
        float best = float.MaxValue; bool found = false;
        foreach (var h in Physics.RaycastAll(new Vector3(p.x, p.y + above, p.z), Vector3.down, above + 5f, ~0, QueryTriggerInteraction.Ignore))
        {
            var col = h.collider;
            if (col.GetComponentInParent<Unit>() != null || col.GetComponentInParent<GridTile>() != null) continue;
            if (!(col is TerrainCollider) && col.GetComponent<Renderer>() == null) continue;
            if (h.distance < best) { best = h.distance; y = h.point.y; found = true; }
        }
        if (found) return true;
        foreach (var t in Terrain.activeTerrains)
        {
            if (t == null || t.terrainData == null) continue;
            Vector3 tp = t.transform.position, sz = t.terrainData.size;
            if (p.x < tp.x || p.x > tp.x + sz.x || p.z < tp.z || p.z > tp.z + sz.z) continue;
            y = t.SampleHeight(p) + tp.y;
            return true;
        }
        return false;
    }

    // --- body fade ---------------------------------------------------------------------------------------------

    /// <summary>Fades every mesh of the unit to invisible over 'seconds'.</summary>
    public static IEnumerator FadeBody(Unit unit, float seconds = 1f)
    {
        if (unit == null) yield break;
        if (_fadeLit == null) _fadeLit = Resources.Load<Material>(Folder + "FadeLit");
        if (_fadeSimple == null) _fadeSimple = Resources.Load<Material>(Folder + "FadeSimpleLit");

        var fading = new List<Material>();
        var colors = new List<Color>();
        var shadowCasters = new List<Renderer>();
        foreach (var r in unit.GetComponentsInChildren<Renderer>())
        {
            if (!(r is SkinnedMeshRenderer || r is MeshRenderer)) { r.enabled = false; continue; }   // rings, sprites, trails
            var src = r.sharedMaterials;
            var dst = new Material[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                var m = src[i];
                if (m == null) continue;
                var template = m.shader != null && m.shader.name.Contains("Simple Lit") ? _fadeSimple : _fadeLit;
                if (template == null) { dst[i] = m; continue; }
                var f = new Material(template) { name = m.name + " (fade)" };
                Texture tex = m.HasProperty(BaseMap) ? m.GetTexture(BaseMap) : m.HasProperty(MainTex) ? m.GetTexture(MainTex) : null;
                Color col = m.HasProperty(BaseColor) ? m.GetColor(BaseColor) : m.HasProperty(Color_) ? m.GetColor(Color_) : Color.white;
                if (tex != null) f.SetTexture(BaseMap, tex);
                if (m.HasProperty(BaseMap)) { f.SetTextureScale(BaseMap, m.GetTextureScale(BaseMap)); f.SetTextureOffset(BaseMap, m.GetTextureOffset(BaseMap)); }
                f.SetColor(BaseColor, col);
                if (m.HasProperty("_Smoothness") && f.HasProperty("_Smoothness")) f.SetFloat("_Smoothness", m.GetFloat("_Smoothness"));
                if (m.HasProperty("_Metallic") && f.HasProperty("_Metallic")) f.SetFloat("_Metallic", m.GetFloat("_Metallic"));
                dst[i] = f; fading.Add(f); colors.Add(col);
            }
            r.sharedMaterials = dst;
            if (r.shadowCastingMode != ShadowCastingMode.Off) shadowCasters.Add(r);
        }

        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            float a = 1f - Mathf.SmoothStep(0f, 1f, t / seconds);
            for (int i = 0; i < fading.Count; i++) { var c = colors[i]; c.a *= a; fading[i].SetColor(BaseColor, c); }
            if (a < 0.5f) foreach (var r in shadowCasters) if (r != null) r.shadowCastingMode = ShadowCastingMode.Off;
            yield return null;
        }
        foreach (var r in unit.GetComponentsInChildren<Renderer>()) r.enabled = false;
        foreach (var f in fading) Object.Destroy(f);
    }
}

/// <summary>Grows a blood stain from nothing to its size (fast at first, then slowly, like a spreading pool).
/// The stain is a small grid mesh whose every vertex sits on the ground under it, so it hugs bumps and slopes
/// instead of floating over them.</summary>
public class BloodGrow : MonoBehaviour
{
    const int N = 9;                       // vertices per side
    const float Lift = 0.02f;              // just above the ground (no z-fighting)

    Vector2 _size; float _seconds = 1.4f, _t; Quaternion _yaw;
    Mesh _mesh; Vector3[] _v;

    public void Init(MeshFilter mf, Vector2 size, float yawDegrees, float seconds)
    {
        _size = size; _seconds = Mathf.Max(0.01f, seconds); _yaw = Quaternion.Euler(0f, yawDegrees, 0f);
        _mesh = new Mesh { name = "BloodStain" };
        _v = new Vector3[N * N];
        var uv = new Vector2[N * N]; var nrm = new Vector3[N * N]; var tan = new Vector4[N * N];
        var tri = new int[(N - 1) * (N - 1) * 6];
        for (int j = 0, k = 0; j < N; j++)
            for (int i = 0; i < N; i++, k++)
            {
                uv[k] = new Vector2(i / (N - 1f), j / (N - 1f));
                nrm[k] = Vector3.up; tan[k] = new Vector4(1, 0, 0, 1);
            }
        for (int j = 0, t = 0; j < N - 1; j++)
            for (int i = 0; i < N - 1; i++)
            {
                int a = j * N + i;
                tri[t++] = a; tri[t++] = a + N; tri[t++] = a + 1;
                tri[t++] = a + 1; tri[t++] = a + N; tri[t++] = a + N + 1;
            }
        _mesh.vertices = _v; _mesh.uv = uv; _mesh.normals = nrm; _mesh.tangents = tan; _mesh.triangles = tri;
        _mesh.bounds = new Bounds(Vector3.zero, new Vector3(size.x * 1.5f, 4f, size.y * 1.5f));
        mf.sharedMesh = _mesh;
        Apply(0f);
    }

    Vector3 Offset(Vector2 uv, float grow) => _yaw * new Vector3((uv.x - 0.5f) * _size.x * grow, 0f, (uv.y - 0.5f) * _size.y * grow);

    // every vertex sits on the ground right under it
    void Apply(float grow)
    {
        Vector3 c = transform.position;
        for (int j = 0, k = 0; j < N; j++)
            for (int i = 0; i < N; i++, k++)
            {
                Vector3 o = Offset(new Vector2(i / (N - 1f), j / (N - 1f)), grow);
                // the floor under the vertex, close to the stain's own height: a step or a kerb bends it a little,
                // never a wall (the vertex then stays flat at the centre's height)
                float dy = DeathAftermath.FloorY(c + o, 0.5f, out float gy) ? gy - c.y : 0f;
                o.y = (Mathf.Abs(dy) <= 0.35f ? dy : 0f) + Lift;
                _v[k] = o;
            }
        _mesh.vertices = _v;
    }

    void Update()
    {
        if (_mesh == null) { enabled = false; return; }
        _t += Time.deltaTime;
        float k = Mathf.Clamp01(_t / _seconds);
        Apply(1f - Mathf.Pow(1f - k, 3f));                    // ease-out
        if (k >= 1f) enabled = false;
    }

    void OnDestroy() { if (_mesh != null) Destroy(_mesh); }
}
