using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// A heavy impact that cracks the screen only around one point (FinisherData.killShatter): the frame is captured, a
/// circle of it around the victim is cut into glass shards (smaller near the centre) laid on a pane right in front of
/// the camera; the cracks show for a moment, then the shards burst toward the camera and outwards and fall away,
/// uncovering the live scene. Built at runtime as a child of the camera, removed at the end. Unscaled time (it plays
/// through the hit-stop). Run it with a MonoBehaviour: StartCoroutine(FinisherShatter.Play(...)).
/// </summary>
public static class FinisherShatter
{
    class Shard { public Transform t; public Vector3 home, dir, vel, ang; public float near, delay; }

    /// <param name="centre">Screen point of the impact (pixels).</param>
    /// <param name="radius">Radius of the cracked circle, as a fraction of the screen height.</param>
    /// <param name="template">An unlit material asset (build-safe shader); empty = URP Unlit found at runtime.</param>
    public static IEnumerator Play(Camera cam, Vector2 centre, float radius, Material template, AudioClip sound, float volume,
                                   float crackSeconds = 0.4f, float burstSeconds = 0.9f, int shards = 26, int seed = 11)
    {
        if (cam == null) yield break;
        yield return new WaitForEndOfFrame();
        Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
        float W = shot.width, H = shot.height;
        // the camera may draw to a smaller target than the screen capture (e.g. the Game view scale): work in capture pixels
        centre = new Vector2(centre.x / Mathf.Max(1, cam.pixelWidth) * W, centre.y / Mathf.Max(1, cam.pixelHeight) * H);
        float R = radius * H;

        float dist = Mathf.Max(cam.nearClipPlane * 3f, 0.35f);
        float ph = 2f * dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), pw = ph * cam.aspect;
        var root = new GameObject("FinisherShatter");
        root.transform.SetParent(cam.transform, false);
        Vector3 ToPane(Vector2 q) => new Vector3((q.x / W - 0.5f) * pw, (q.y / H - 0.5f) * ph, dist);

        var front = Make(template, shot, Color.white);
        var edge = Make(template, null, new Color(0.78f, 0.84f, 0.9f, 1f));

        // sites inside the circle, crowding the centre
        var rnd = new System.Random(seed);
        float Rn() => (float)rnd.NextDouble();
        var sites = new List<Vector2>();
        for (int i = 0; i < shards * 30 && sites.Count < shards; i++)
        {
            float a = Rn() * Mathf.PI * 2f, r = R * Mathf.Pow(Rn(), 1.7f);
            sites.Add(centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
        }
        // a ragged circle: 20 sides, each a little in or out
        var rim = new List<Vector2>();
        for (int i = 0; i < 20; i++)
        {
            float a = i / 20f * Mathf.PI * 2f;
            rim.Add(centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * R * (0.82f + 0.3f * Rn()));
        }
        float gap = 0.0022f * H, thick = 0.01f * ph;
        var list = new List<Shard>();
        for (int i = 0; i < sites.Count; i++)
        {
            var poly = new List<Vector2>(rim);
            for (int j = 0; j < sites.Count && poly.Count >= 3; j++) if (j != i) poly = Clip(poly, sites[i], sites[j]);
            if (poly.Count < 3) continue;
            Vector2 c = Vector2.zero; foreach (var p in poly) c += p; c /= poly.Count;
            var go = new GameObject("Shard");
            go.transform.SetParent(root.transform, false);
            Vector3 home = ToPane(c);
            go.transform.localPosition = home;
            go.AddComponent<MeshFilter>().sharedMesh = Slab(poly, c, gap, thick, ToPane, W, H, home);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { front, edge };
            mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
            Vector2 d = c - centre; float m = d.magnitude; Vector2 dn = m > 1f ? d / m : Vector2.up;
            float near = 1f - Mathf.Clamp01(m / R);
            list.Add(new Shard
            {
                t = go.transform, home = home, near = near, dir = new Vector3(dn.x, dn.y, 0f),
                vel = (new Vector3(dn.x, dn.y, 0f) * (0.5f + near) * (0.7f + 0.6f * Rn()) * 0.9f
                      + Vector3.back * (0.4f + near) * (0.6f + 0.8f * Rn()) * 0.6f + Vector3.up * 0.25f * Rn()) * ph,
                ang = new Vector3(Rn() - 0.5f, Rn() - 0.5f, Rn() - 0.5f).normalized * 520f * (0.5f + Rn()),
                delay = (1f - near) * 0.08f + Rn() * 0.04f,
            });
        }
        if (sound != null)
        {
            var src = AudioManager.Route(root.AddComponent<AudioSource>(), AudioCategory.SFX);
            src.spatialBlend = 0f; src.volume = volume; src.PlayOneShot(sound);
        }

        // 1. the cracks: the pieces pop a little out of the pane
        for (float t = 0f; t < crackSeconds; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.Clamp01(t / 0.06f);
            foreach (var s in list)
            {
                s.t.localPosition = s.home + (s.dir * 0.004f * (0.3f + s.near) * ph + Vector3.back * 0.01f * s.near * ph) * k;
                s.t.localRotation = Quaternion.Euler(s.ang * 0.005f * k);
            }
            yield return null;
        }
        // 2. the burst: toward the camera and out, tumbling and falling, the scene behind shows again
        for (float t = 0f; t < burstSeconds; t += Time.unscaledDeltaTime)
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            foreach (var s in list)
            {
                if (t < s.delay || s.t == null) continue;
                s.vel += Vector3.down * 1.6f * ph * dt;
                s.t.localPosition += s.vel * dt;
                s.t.localRotation = Quaternion.Euler(s.ang * dt) * s.t.localRotation;
                if (s.t.localPosition.z < cam.nearClipPlane * 1.2f) s.t.gameObject.SetActive(false);   // never through the lens
            }
            yield return null;
        }
        Object.Destroy(root);
        Object.Destroy(shot); Object.Destroy(front); Object.Destroy(edge);
    }

    static Material Make(Material template, Texture tex, Color color)
    {
        Material m;
        if (template != null) m = new Material(template);
        else
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) sh = Shader.Find("Unlit/Texture");
            m = new Material(sh);
        }
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
        if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Color")) m.SetColor("_Color", color);
        if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
        m.renderQueue = (int)RenderQueue.Overlay;           // over the scene and its effects
        if (m.HasProperty("_ZTest")) m.SetFloat("_ZTest", (float)CompareFunction.Always);
        return m;
    }

    // keep the side of the bisector of (a, b) that holds a
    static List<Vector2> Clip(List<Vector2> poly, Vector2 a, Vector2 b)
    {
        Vector2 m = (a + b) * 0.5f, n = b - a;
        var res = new List<Vector2>(poly.Count + 2);
        for (int i = 0; i < poly.Count; i++)
        {
            Vector2 p = poly[i], q = poly[(i + 1) % poly.Count];
            float dp = Vector2.Dot(p - m, n), dq = Vector2.Dot(q - m, n);
            if (dp <= 0f) res.Add(p);
            if ((dp <= 0f) != (dq <= 0f)) res.Add(p + (q - p) * (dp / (dp - dq)));
        }
        return res;
    }

    // front: the picture, a hair smaller than the cell (submesh 0); back: the full cell in the glass colour, so the
    // cracks between the pieces show as bright lines (submesh 1); sides in the glass colour too
    static Mesh Slab(List<Vector2> poly, Vector2 c, float gap, float thick, System.Func<Vector2, Vector3> toPane, float W, float H, Vector3 home)
    {
        int n = poly.Count;
        var shr = new Vector2[n];
        for (int i = 0; i < n; i++) { Vector2 d = poly[i] - c; float m = d.magnitude; shr[i] = m > gap ? poly[i] - d / m * gap : c; }
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t0 = new List<int>(); var t1 = new List<int>();
        v.Add(toPane(c) - home); uv.Add(new Vector2(c.x / W, c.y / H));
        for (int i = 0; i < n; i++) { v.Add(toPane(shr[i]) - home); uv.Add(new Vector2(shr[i].x / W, shr[i].y / H)); }
        for (int i = 0; i < n; i++) { t0.Add(0); t0.Add(1 + (i + 1) % n); t0.Add(1 + i); }
        int b0 = v.Count;
        v.Add(toPane(c) - home + Vector3.forward * thick); uv.Add(Vector2.zero);
        for (int i = 0; i < n; i++) { v.Add(toPane(poly[i]) - home + Vector3.forward * thick); uv.Add(Vector2.zero); }
        for (int i = 0; i < n; i++) { t1.Add(b0); t1.Add(b0 + 1 + (i + 1) % n); t1.Add(b0 + 1 + i); }
        for (int i = 0; i < n; i++)
        {
            int s0 = v.Count;
            Vector3 a = toPane(shr[i]) - home, b = toPane(shr[(i + 1) % n]) - home;
            v.Add(a); v.Add(b); v.Add(b + Vector3.forward * thick); v.Add(a + Vector3.forward * thick);
            uv.Add(Vector2.zero); uv.Add(Vector2.zero); uv.Add(Vector2.zero); uv.Add(Vector2.zero);
            t1.Add(s0); t1.Add(s0 + 1); t1.Add(s0 + 2); t1.Add(s0); t1.Add(s0 + 2); t1.Add(s0 + 3);
        }
        var mesh = new Mesh { name = "Shard" };
        mesh.SetVertices(v); mesh.SetUVs(0, uv);
        mesh.subMeshCount = 2; mesh.SetTriangles(t0, 0); mesh.SetTriangles(t1, 1);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        return mesh;
    }
}
