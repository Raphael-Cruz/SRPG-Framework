using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ForestIntro
{
    /// <summary>
    /// Retro "the screen shatters" battle transition, in 3D:
    ///  - the current frame is captured and put on a pane of glass that exactly fills the view of its own camera;
    ///  - the pane is cut into irregular Voronoi shards (smaller ones around the impact), each a thin slab with edges;
    ///  - impact: white flash, glass sound, the cracks open and the screen jolts;
    ///  - the shards burst toward the camera and outwards, tumbling in perspective, then fall away into black.
    /// Everything is built at runtime far below the world and removed at the end (nothing is left in the scene).
    /// Run it from a MonoBehaviour: yield return StartCoroutine(ScreenShatter.Play(settings)).
    /// </summary>
    public static class ScreenShatter
    {
        [System.Serializable]
        public class Settings
        {
            [Tooltip("Impact point on the screen (0..1).")]
            public Vector2 impact = new Vector2(0.5f, 0.55f);
            [Tooltip("Number of shards.")] [Range(12, 140)] public int shards = 64;
            [Tooltip("How much the shards crowd around the impact (1 = even, higher = smaller pieces near the impact).")]
            [Range(1f, 3f)] public float impactDensity = 1.8f;
            [Tooltip("Gap between shards right after the impact (fraction of the screen height).")]
            public float crackGap = 0.0025f;
            [Tooltip("Glass thickness (fraction of the screen height).")]
            public float thickness = 0.012f;
            public Color edgeColor = new Color(0.85f, 0.9f, 0.95f, 1f);
            [Tooltip("Seconds the cracked screen holds before it bursts.")] public float crackSeconds = 0.45f;
            [Tooltip("Seconds the shards fly before the effect ends.")] public float burstSeconds = 1.8f;
            [Tooltip("How hard the shards fly toward the camera.")] public float towardCamera = 6f;
            [Tooltip("How hard the shards fly away from the impact.")] public float outward = 3.5f;
            public float gravity = 9f;
            [Tooltip("Tumbling speed (degrees per second).")] public float spin = 420f;
            public float flashStrength = 0.8f;
            public float shake = 0.06f;
            [Tooltip("Material assets the shards are made from. They make the build include the right shader variants "
                   + "(Tools > Cutscenes > Forest Intro - Screen Shatter Setup creates them). Empty = built at runtime.")]
            public Material opaqueTemplate;
            public Material transparentTemplate;
            public AudioClip sound;
            [Range(0f, 1f)] public float soundVolume = 1f;
            public int seed = 7;
        }

        const float Dist = 10f;         // pane distance from the effect camera
        const float Fov = 40f;
        static readonly Vector3 Origin = new Vector3(0f, -20000f, 0f);

        class Shard
        {
            public Transform t;
            public Vector3 home, dir2D, vel, angVel;
            public float delay, near;
        }

        /// <param name="afterCapture">Called right after the frame is captured (e.g. to hide UI that would cover the shards).</param>
        public static IEnumerator Play(Settings s, System.Action afterCapture = null)
        {
            if (s == null) s = new Settings();
            yield return new WaitForEndOfFrame();
            Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
            afterCapture?.Invoke();
            float W = shot.width, H = shot.height;

            // camera and pane
            var root = new GameObject("ScreenShatter");
            root.transform.position = Origin;
            var camGo = new GameObject("ShatterCamera");
            camGo.transform.SetParent(root.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.fieldOfView = Fov;
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 60f;
            cam.depth = 100f;
            cam.allowHDR = false; cam.allowMSAA = true;
            float ph = 2f * Dist * Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad), pw = ph * (W / H);

            var front = MakeMaterial(s, shot, Color.white);
            var edge = MakeMaterial(s, null, s.edgeColor);
            var flash = MakeMaterial(s, null, new Color(1f, 1f, 1f, 0f), true);

            // Voronoi shards in screen space (0..W, 0..H)
            var rnd = new System.Random(s.seed);
            float R() => (float)rnd.NextDouble();
            Vector2 imp = new Vector2(W * s.impact.x, H * s.impact.y);
            float maxR = new Vector2(Mathf.Max(imp.x, W - imp.x), Mathf.Max(imp.y, H - imp.y)).magnitude;
            var sites = new List<Vector2>();
            int guard = 0;
            while (sites.Count < s.shards && guard++ < s.shards * 50)
            {
                float a = R() * Mathf.PI * 2f, r = maxR * Mathf.Pow(R(), s.impactDensity) * 1.05f;
                var p = imp + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if (p.x < 0 || p.y < 0 || p.x > W || p.y > H) continue;
                sites.Add(p);
            }
            float gapPx = s.crackGap * H, thick = s.thickness * ph;
            Vector3 ToPane(Vector2 q) => new Vector3((q.x / W - 0.5f) * pw, (q.y / H - 0.5f) * ph, Dist);

            var list = new List<Shard>();
            for (int i = 0; i < sites.Count; i++)
            {
                var poly = new List<Vector2> { new Vector2(0, 0), new Vector2(0, H), new Vector2(W, H), new Vector2(W, 0) };
                for (int j = 0; j < sites.Count && poly.Count >= 3; j++)
                    if (j != i) poly = Clip(poly, sites[i], sites[j]);
                if (poly.Count < 3) continue;

                Vector2 c = Vector2.zero; foreach (var p in poly) c += p; c /= poly.Count;
                var go = new GameObject("Shard");
                go.transform.SetParent(root.transform, false);
                Vector3 home = ToPane(c);
                go.transform.localPosition = home;
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = SlabMesh(poly, c, gapPx, thick, ToPane, W, H, home);
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = new[] { front, edge };
                mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;

                Vector2 d = c - imp; float dist = d.magnitude; Vector2 dn = dist > 1f ? d / dist : Vector2.up;
                float near = 1f - Mathf.Clamp01(dist / maxR);
                list.Add(new Shard
                {
                    t = go.transform, home = home, near = near,
                    dir2D = new Vector3(dn.x, dn.y, 0f),
                    vel = new Vector3(dn.x, dn.y, 0f) * s.outward * (0.4f + near) * (0.7f + 0.6f * R())
                          + Vector3.back * s.towardCamera * (0.3f + near) * (0.6f + 0.8f * R())
                          + Vector3.up * (0.5f + 1.5f * R()),
                    angVel = new Vector3(R() - 0.5f, R() - 0.5f, R() - 0.5f).normalized * s.spin * (0.5f + R()),
                    delay = (1f - near) * 0.18f + R() * 0.06f,
                });
            }

            // flash plane right in front of the camera
            var fl = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(fl.GetComponent<Collider>());
            fl.name = "Flash";
            fl.transform.SetParent(root.transform, false);
            fl.transform.localPosition = new Vector3(0, 0, 1f);
            float fh = 2.2f * Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad);       // a bit larger than the view at 1 m
            fl.transform.localScale = new Vector3(fh * (W / H), fh, 1f);
            fl.transform.localRotation = Quaternion.identity;
            var flr = fl.GetComponent<MeshRenderer>(); flr.sharedMaterial = flash; flr.shadowCastingMode = ShadowCastingMode.Off;

            if (s.sound != null)
            {
                var src = AudioManager.Route(root.AddComponent<AudioSource>(), AudioCategory.SFX);
                src.spatialBlend = 0f; src.volume = s.soundVolume; src.PlayOneShot(s.sound);
            }

            // 1. impact: flash, the cracks open, the glass jolts
            for (float t = 0f; t < s.crackSeconds; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(t / 0.08f);
                SetAlpha(flash, s.flashStrength * (1f - Mathf.Clamp01(t / 0.3f)));
                float shake = s.shake * (1f - Mathf.Clamp01(t / 0.35f));
                camGo.transform.localPosition = new Vector3((R() - 0.5f) * shake, (R() - 0.5f) * shake, 0f);
                foreach (var sh in list)
                {
                    // pieces pop a little: out from the impact and slightly toward the camera, each tipped a bit
                    sh.t.localPosition = sh.home + (sh.dir2D * 0.03f * (0.3f + sh.near) + Vector3.back * 0.08f * sh.near) * k;
                    sh.t.localRotation = Quaternion.Euler(sh.angVel * 0.004f * k);
                }
                yield return null;
            }
            SetAlpha(flash, 0f);
            camGo.transform.localPosition = Vector3.zero;

            // 2. burst: toward the camera and outwards, tumbling, then falling
            for (float t = 0f; t < s.burstSeconds; t += Time.unscaledDeltaTime)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                foreach (var sh in list)
                {
                    if (t < sh.delay) continue;
                    sh.vel += Vector3.down * s.gravity * dt;
                    sh.t.localPosition += sh.vel * dt;
                    sh.t.localRotation = Quaternion.Euler(sh.angVel * dt) * sh.t.localRotation;
                }
                yield return null;
            }

            Object.Destroy(root);
            Object.Destroy(shot);
            Object.Destroy(front); Object.Destroy(edge); Object.Destroy(flash);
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

        // a thin slab: front face with the screen picture (submesh 0), back and sides in the edge colour (submesh 1)
        static Mesh SlabMesh(List<Vector2> poly, Vector2 c, float gapPx, float thick, System.Func<Vector2, Vector3> toPane, float W, float H, Vector3 home)
        {
            int n = poly.Count;
            var shrunk = new Vector2[n];
            for (int i = 0; i < n; i++) { Vector2 d = poly[i] - c; float m = d.magnitude; shrunk[i] = m > gapPx ? poly[i] - d / m * gapPx : c; }

            var v = new List<Vector3>(); var uv = new List<Vector2>();
            var t0 = new List<int>(); var t1 = new List<int>();
            // front (faces the camera, which looks along +Z)
            v.Add(toPane(c) - home); uv.Add(new Vector2(c.x / W, c.y / H));
            for (int i = 0; i < n; i++) { v.Add(toPane(shrunk[i]) - home); uv.Add(new Vector2(shrunk[i].x / W, shrunk[i].y / H)); }
            for (int i = 0; i < n; i++) { t0.Add(0); t0.Add(1 + (i + 1) % n); t0.Add(1 + i); }
            // back
            int b0 = v.Count;
            v.Add(toPane(c) - home + Vector3.forward * thick); uv.Add(Vector2.zero);
            for (int i = 0; i < n; i++) { v.Add(toPane(shrunk[i]) - home + Vector3.forward * thick); uv.Add(Vector2.zero); }
            for (int i = 0; i < n; i++) { t1.Add(b0); t1.Add(b0 + 1 + i); t1.Add(b0 + 1 + (i + 1) % n); }
            // sides
            for (int i = 0; i < n; i++)
            {
                int s0 = v.Count;
                Vector3 a = toPane(shrunk[i]) - home, b = toPane(shrunk[(i + 1) % n]) - home;
                v.Add(a); v.Add(b); v.Add(b + Vector3.forward * thick); v.Add(a + Vector3.forward * thick);
                uv.Add(Vector2.zero); uv.Add(Vector2.zero); uv.Add(Vector2.zero); uv.Add(Vector2.zero);
                t1.Add(s0); t1.Add(s0 + 1); t1.Add(s0 + 2); t1.Add(s0); t1.Add(s0 + 2); t1.Add(s0 + 3);
            }
            var mesh = new Mesh { name = "Shard" };
            mesh.SetVertices(v); mesh.SetUVs(0, uv);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(t0, 0); mesh.SetTriangles(t1, 1);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Renders the shard materials once, off screen, so their shaders are compiled/loaded before the real effect
        /// (otherwise the first time shows the Editor's blue placeholder, or hitches in a build). Call it at scene start.
        /// </summary>
        public static IEnumerator Prewarm(Settings s, float maxSeconds = 15f)
        {
            if (s == null) yield break;
            var tex = Texture2D.whiteTexture;
            var mats = new[] { MakeMaterial(s, tex, Color.white), MakeMaterial(s, null, s.edgeColor), MakeMaterial(s, null, Color.clear, true) };
            var root = new GameObject("ScreenShatterPrewarm");
            root.transform.position = Origin + Vector3.right * 50f;
            var rt = new RenderTexture(32, 32, 16);
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.transform.SetParent(root.transform, false);
            cam.targetTexture = rt; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 20f; cam.depth = -100f;
            for (int i = 0; i < mats.Length; i++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.Destroy(q.GetComponent<Collider>());
                q.transform.SetParent(root.transform, false);
                q.transform.localPosition = new Vector3((i - 1) * 0.3f, 0f, 2f);
                q.transform.localScale = Vector3.one * 0.25f;
                var r = q.GetComponent<MeshRenderer>(); r.sharedMaterial = mats[i]; r.shadowCastingMode = ShadowCastingMode.Off;
            }
            float waited = 0f; int frames = 0;
            while (waited < maxSeconds)
            {
                bool compiling = false;
#if UNITY_EDITOR
                compiling = UnityEditor.ShaderUtil.anythingCompiling;
#endif
                if (!compiling && ++frames >= 3) break;
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            cam.targetTexture = null;
            Object.Destroy(root); rt.Release(); Object.Destroy(rt);
            foreach (var m in mats) Object.Destroy(m);
        }

        /// <summary>A template material for the shards (used by the Editor setup to save it as an asset).</summary>
        public static Material CreateTemplate(bool transparent) => MakeMaterial(null, null, Color.white, transparent);

        static Material MakeMaterial(Settings s, Texture tex, Color color, bool transparent = false)
        {
            Material template = s == null ? null : transparent ? s.transparentTemplate : s.opaqueTemplate;
            Material m;
            if (template != null) m = new Material(template);
            else
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
                if (sh == null) sh = Shader.Find("Unlit/Texture");
                if (!Application.isEditor) Debug.LogWarning("[ScreenShatter] No material templates assigned: the shader may be missing in the build (run Tools > Cutscenes > Forest Intro - Screen Shatter Setup).");
                m = new Material(sh);
            }
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);        // both sides: the pieces tumble
            if (transparent)
            {
                m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent + 100;
            }
            return m;
        }

        static void SetAlpha(Material m, float a)
        {
            if (m.HasProperty("_BaseColor")) { var c = m.GetColor("_BaseColor"); c.a = a; m.SetColor("_BaseColor", c); }
            if (m.HasProperty("_Color")) { var c = m.GetColor("_Color"); c.a = a; m.SetColor("_Color", c); }
        }
    }
}
