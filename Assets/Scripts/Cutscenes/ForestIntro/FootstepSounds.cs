using System.Collections.Generic;
using UnityEngine;

namespace ForestIntro
{
    /// <summary>
    /// Footstep sounds locked to the walk animation.
    /// For the first walk cycle it watches both feet against the animation's own phase (normalized time) and learns
    /// at which phase each foot touches down (its lowest point). After that a step plays every time the animation
    /// passes one of those two phases, so it stays in sync whatever the clip, the speed or the terrain.
    /// The recordings hold a few steps each: they are cut into single steps (shared by every walker), then played with
    /// small random pitch/volume changes so four people walking never sound like one sample repeated.
    /// Volume follows Settings > SFX Volume.
    /// </summary>
    public class FootstepSounds : MonoBehaviour
    {
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 0.8f;
        [Tooltip("0 = heard the same everywhere (2D), 1 = fully positional. Low keeps them audible from the camera.")]
        [Range(0f, 1f)] public float spatial = 0.35f;
        public float minDistance = 6f, maxDistance = 45f;
        [Tooltip("Shift the steps earlier (-) or later (+), in fractions of a walk cycle.")]
        [Range(-0.2f, 0.2f)] public float phaseOffset = 0f;

        const int Bins = 48;
        Animator _anim;
        Transform _l, _r;
        AudioSource _src;
        Vector3 _lastPos;
        float _speed, _lastPhase = -1f;
        readonly float[] _minL = new float[Bins], _minR = new float[Bins];
        readonly bool[] _seen = new bool[Bins];
        int _seenCount;
        float _contactL = -1f, _contactR = -1f;
        int _stateHash;
        int _next;

        void Awake()
        {
            _anim = GetComponentInChildren<Animator>();
            if (_anim != null && _anim.isHuman)
            {
                _l = _anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                _r = _anim.GetBoneTransform(HumanBodyBones.RightFoot);
            }
            _src = AudioManager.Route(gameObject.AddComponent<AudioSource>(), AudioCategory.SFX);
            _src.playOnAwake = false; _src.spatialBlend = spatial; _src.rolloffMode = AudioRolloffMode.Linear;
            _src.minDistance = minDistance; _src.maxDistance = maxDistance; _src.dopplerLevel = 0f;
            _lastPos = transform.position;
            ResetCalibration();
        }

        void ResetCalibration()
        {
            for (int i = 0; i < Bins; i++) { _minL[i] = _minR[i] = float.MaxValue; _seen[i] = false; }
            _seenCount = 0; _contactL = _contactR = -1f;
        }

        void LateUpdate()
        {
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            Vector3 d = transform.position - _lastPos; d.y = 0f;
            _speed = Mathf.Lerp(_speed, d.magnitude / dt, 1f - Mathf.Exp(-8f * dt));
            _lastPos = transform.position;
            if (_anim == null || _l == null || _r == null || clips == null || clips.Length == 0 || !_anim.isActiveAndEnabled) return;

            var st = _anim.GetCurrentAnimatorStateInfo(0);
            if (_anim.IsInTransition(0)) { _lastPhase = -1f; return; }
            if (st.fullPathHash != _stateHash) { _stateHash = st.fullPathHash; ResetCalibration(); _lastPhase = -1f; }
            float phase = st.normalizedTime - Mathf.Floor(st.normalizedTime);

            // learn: lowest point of each foot per phase bin (in the character's own space)
            if (_contactL < 0f)
            {
                int b = Mathf.Min(Bins - 1, (int)(phase * Bins));
                float yl = transform.InverseTransformPoint(_l.position).y, yr = transform.InverseTransformPoint(_r.position).y;
                if (!_seen[b]) { _seen[b] = true; _seenCount++; }
                _minL[b] = Mathf.Min(_minL[b], yl); _minR[b] = Mathf.Min(_minR[b], yr);
                if (_seenCount >= Bins * 0.8f) { _contactL = Lowest(_minL); _contactR = Lowest(_minR); }
                _lastPhase = phase;
                return;
            }

            if (_lastPhase >= 0f && _speed > 0.25f)
            {
                if (Crossed(_lastPhase, phase, Wrap(_contactL + phaseOffset))) Step();
                if (Crossed(_lastPhase, phase, Wrap(_contactR + phaseOffset))) Step();
            }
            _lastPhase = phase;
        }

        static float Wrap(float p) => p - Mathf.Floor(p);

        float Lowest(float[] mins)
        {
            int best = -1; float v = float.MaxValue;
            for (int i = 0; i < Bins; i++) if (_seen[i] && mins[i] < v) { v = mins[i]; best = i; }
            return best < 0 ? -1f : (best + 0.5f) / Bins;
        }

        // did the phase pass 'target' between the last frame and this one (with wrap-around)?
        static bool Crossed(float from, float to, float target)
        {
            if (to >= from) return target > from && target <= to;
            return target > from || target <= to;
        }

        void Step()
        {
            var steps = Slices(clips);
            if (steps.Count == 0) return;
            var c = steps[(_next + Random.Range(0, steps.Count)) % steps.Count]; _next++;
            if (c == null) return;
            _src.pitch = Random.Range(0.92f, 1.08f);
            _src.PlayOneShot(c, volume * Random.Range(0.85f, 1f));
        }

        // ------------------------------------------------------------------ cutting the recordings into single steps

        static readonly Dictionary<AudioClip, List<AudioClip>> _cut = new Dictionary<AudioClip, List<AudioClip>>();

        static List<AudioClip> Slices(AudioClip[] src)
        {
            var all = new List<AudioClip>();
            foreach (var c in src)
            {
                if (c == null) continue;
                if (!_cut.TryGetValue(c, out var list)) { list = Cut(c); _cut[c] = list; }
                all.AddRange(list);
            }
            return all;
        }

        static List<AudioClip> Cut(AudioClip c)
        {
            var res = new List<AudioClip>();
            int ch = c.channels, n = c.samples;
            var data = new float[n * ch];
            if (!c.GetData(data, 0)) { res.Add(c); return res; }      // can't read it: play it whole
            int win = Mathf.Max(1, c.frequency / 100);               // 10 ms
            int frames = n / win;
            var env = new float[frames]; float max = 0f;
            for (int f = 0; f < frames; f++)
            {
                float e = 0f;
                for (int k = f * win * ch; k < (f + 1) * win * ch; k++) e = Mathf.Max(e, Mathf.Abs(data[k]));
                env[f] = e; max = Mathf.Max(max, e);
            }
            var onsets = new List<int>();
            for (int f = 1; f < frames; f++)
                if (env[f] > max * 0.35f && env[f - 1] <= max * 0.35f && (onsets.Count == 0 || f - onsets[onsets.Count - 1] > 25)) onsets.Add(f);
            if (onsets.Count == 0) { res.Add(c); return res; }
            float gain = max > 0.01f ? Mathf.Min(1f / max, 3f) * 0.9f : 1f;   // normalise the steps to a healthy level
            for (int i = 0; i < onsets.Count; i++)
            {
                int start = Mathf.Max(0, onsets[i] - 2) * win;
                int end = Mathf.Min(n, Mathf.Min(i + 1 < onsets.Count ? (onsets[i + 1] - 3) * win : n, start + c.frequency * 40 / 100));
                int len = end - start; if (len < c.frequency / 20) continue;
                var part = new float[len * ch];
                System.Array.Copy(data, start * ch, part, 0, len * ch);
                for (int k = 0; k < part.Length; k++) part[k] *= gain;
                int fade = Mathf.Min(len, c.frequency / 20);          // 50 ms fade out, no click
                for (int s = 0; s < fade; s++) for (int k = 0; k < ch; k++) part[(len - 1 - s) * ch + k] *= s / (float)fade;
                var clip = AudioClip.Create(c.name + "_step" + i, len, ch, c.frequency, false);
                clip.SetData(part, 0);
                res.Add(clip);
            }
            if (res.Count == 0) res.Add(c);
            return res;
        }
    }
}
