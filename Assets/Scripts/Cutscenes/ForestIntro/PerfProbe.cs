using System.Text;
using Unity.Profiling;
using UnityEngine;

namespace ForestIntro
{
    /// <summary>
    /// Writes what limits the frame rate to the Console every few seconds while it is enabled:
    /// FPS, CPU main thread / render thread / GPU milliseconds, batches, SetPass calls, triangles, shadow casters.
    /// The slowest of CPU main, CPU render and GPU is the bottleneck. Counters are only available in the Editor and
    /// development builds; in a normal build only the FPS is shown.
    /// </summary>
    public class PerfProbe : MonoBehaviour
    {
        public float interval = 4f;
        public string label = "ForestIntro";

        ProfilerRecorder _main, _render, _gpu, _batches, _setPass, _tris, _shadows, _draws;
        float _t, _frames, _sumDt, _worst;

        void OnEnable()
        {
            _main = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "CPU Main Thread Frame Time", 30);
            _render = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "CPU Render Thread Frame Time", 30);
            _gpu = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "GPU Frame Time", 30);
            _batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count", 30);
            _setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count", 30);
            _tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count", 30);
            _shadows = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Shadow Casters Count", 30);
            _draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count", 30);
        }

        void OnDisable()
        {
            _main.Dispose(); _render.Dispose(); _gpu.Dispose(); _batches.Dispose();
            _setPass.Dispose(); _tris.Dispose(); _shadows.Dispose(); _draws.Dispose();
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _t += dt; _frames++; _sumDt += dt; _worst = Mathf.Max(_worst, dt);
            if (_t < interval) return;

            var sb = new StringBuilder($"[Perf {label}] {_frames / _sumDt:0.0} fps (worst frame {_worst * 1000f:0} ms)");
            Ms(sb, " | CPU main ", _main);
            Ms(sb, " | CPU render ", _render);
            Ms(sb, " | GPU ", _gpu);
            Count(sb, " | batches ", _batches);
            Count(sb, " | draw calls ", _draws);
            Count(sb, " | SetPass ", _setPass);
            Count(sb, " | tris ", _tris);
            Count(sb, " | shadow casters ", _shadows);
#if UNITY_EDITOR
            sb.Append(" | Scene views open: " + UnityEditor.SceneView.sceneViews.Count + " (each one renders the scene again)");
#endif
            Debug.Log(sb.ToString());
            _t = 0f; _frames = 0f; _sumDt = 0f; _worst = 0f;
        }

        static double Avg(ProfilerRecorder r)
        {
            int n = r.Count; if (n == 0) return 0;
            double s = 0; for (int i = 0; i < n; i++) s += r.GetSample(i).Value;
            return s / n;
        }

        static void Ms(StringBuilder sb, string name, ProfilerRecorder r)
        {
            if (!r.Valid || r.Count == 0) return;
            sb.Append(name).Append((Avg(r) * 1e-6).ToString("0.0")).Append(" ms");
        }

        static void Count(StringBuilder sb, string name, ProfilerRecorder r)
        {
            if (!r.Valid || r.Count == 0) return;
            sb.Append(name).Append(((long)Avg(r)).ToString("N0"));
        }
    }
}
