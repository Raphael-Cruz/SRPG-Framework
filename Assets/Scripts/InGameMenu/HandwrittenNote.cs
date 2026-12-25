using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace InGameMenu.UI
{
    /// <summary>
    /// A text that writes itself by hand, as if a hot point burned it into the paper: each letter appears from left to
    /// right, glowing, and cools down to ink, with a glow and a few sparks at the point. Burn() takes it away again.
    /// Put it on a TMP text; "Tip" is the glow at the point, "Spark" the sprite of the sparks. No shader of its own.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public class HandwrittenNote : MonoBehaviour
    {
        [Tooltip("Seconds of each letter.")] public float letterSeconds = 0.026f;
        [Tooltip("Pause after a comma / at the end of a sentence.")] public float commaPause = 0.12f, sentencePause = 0.32f;
        [Tooltip("Seconds a letter takes to cool down to ink.")] public float coolSeconds = 1.1f;
        public Color ink = new Color(0.13f, 0.08f, 0.05f, 1f), hot = new Color(1f, 0.58f, 0.16f, 1f), whiteHot = new Color(1f, 0.93f, 0.68f, 1f);
        public Image tip;
        public Sprite spark;
        [Tooltip("Sparks per second while writing.")] public float sparkRate = 26f;
        public AudioClip sound;
        [Range(0f, 1f)] public float volume = 0.5f;

        TMP_Text _text;
        float[] _start = new float[0];
        float _time, _end, _sparkDue;
        int _mode;                       // 0 nothing to animate, 1 writing / cooling, 2 burning away
        AudioSource _audio;

        class Spark { public Image img; public Vector2 v; public float life, max; }
        readonly System.Collections.Generic.List<Spark> _sparks = new System.Collections.Generic.List<Spark>();

        /// <summary>True until the last letter is on the paper.</summary>
        public bool Writing => _mode == 1 && _time < _end;

        void Awake() { Init(); }
        void Init() { if (_text == null) { _text = GetComponent<TMP_Text>(); if (tip != null) tip.enabled = false; } }

        public void Write(string s)
        {
            Init();
            _text.text = s; _text.color = ink; _text.ForceMeshUpdate();
            TMP_TextInfo ti = _text.textInfo;
            _start = new float[ti.characterCount];
            float t = 0.15f;
            for (int i = 0; i < ti.characterCount; i++)
            {
                char c = ti.characterInfo[i].character;
                _start[i] = t;
                t += c == ' ' ? letterSeconds * 0.6f : c == '\n' ? 0f : letterSeconds;
                if (c == ',') t += commaPause; else if (c == '.' || c == '?' || c == '!') t += sentencePause;
            }
            _time = 0f; _end = t; _mode = 1; _sparkDue = 0f;
            if (sound != null)
            {
                if (_audio == null) { _audio = gameObject.AddComponent<AudioSource>(); _audio.playOnAwake = false; _audio.loop = true; _audio.spatialBlend = 0f; _audio.ignoreListenerPause = true; }
                _audio.clip = sound; _audio.volume = volume; _audio.Play();
            }
            Paint();
        }

        /// <summary>The rest of the text at once.</summary>
        public void Finish() { if (Writing) { for (int i = 0; i < _start.Length; i++) _start[i] = Mathf.Min(_start[i], _time); _end = _time; } }

        /// <summary>The text burns away, letter by letter.</summary>
        public void Burn()
        {
            if (_text == null || string.IsNullOrEmpty(_text.text)) return;
            Hush();
            _start = new float[_text.textInfo.characterCount];
            for (int i = 0; i < _start.Length; i++) _start[i] = Random.value * 0.45f;
            _time = 0f; _end = 1f; _mode = 2; _sparkDue = 0f;
        }

        public void Clear()
        {
            Init(); Hush();
            _mode = 0; _text.text = "";
            foreach (Spark s in _sparks) s.img.enabled = false;
        }

        void OnDisable() { Hush(); }
        void Hush() { if (_audio != null) _audio.Stop(); if (tip != null) tip.enabled = false; }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            Sparks(dt);
            if (_mode == 0) return;
            _time += dt;
            Paint();
            if (_mode == 1 && _time >= _end) Hush();
            if (_mode == 1 && _time >= _end + coolSeconds) _mode = 0;
            else if (_mode == 2 && _time >= _end) Clear();
        }

        void Paint()
        {
            TMP_TextInfo ti = _text.textInfo;
            int n = Mathf.Min(ti.characterCount, _start.Length), last = -1; bool pausing = false;
            for (int i = 0; i < n; i++)
            {
                TMP_CharacterInfo ci = ti.characterInfo[i];
                float age = _time - _start[i];
                if (_mode == 1 && age >= 0f && ci.isVisible) { last = i; pausing = age > letterSeconds * 2f; }
                if (!ci.isVisible) continue;
                Color left, right;
                if (_mode == 1)
                {
                    float w = age / (letterSeconds * 2f);                                   // a letter overlaps the next one a little
                    Color c = age < coolSeconds * 0.25f ? Color.Lerp(whiteHot, hot, age / (coolSeconds * 0.25f)) : Color.Lerp(hot, ink, (age / coolSeconds - 0.25f) / 0.75f);
                    left = right = c; left.a = Mathf.Clamp01(w * 1.7f); right.a = Mathf.Clamp01(w * 1.7f - 0.7f);
                }
                else
                {
                    float k = Mathf.Clamp01(age / 0.45f);
                    left = right = Color.Lerp(ink, hot, Mathf.Clamp01(k * 2.2f)); left.a = right.a = 1f - Mathf.Clamp01(k * 1.6f - 0.6f);
                }
                Color32[] col = ti.meshInfo[ci.materialReferenceIndex].colors32; int v = ci.vertexIndex;
                if (col == null || v + 3 >= col.Length) continue;
                col[v] = col[v + 1] = left; col[v + 2] = col[v + 3] = right;
            }
            _text.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);

            if (_mode == 1 && last >= 0 && _time < _end)
            {
                TMP_CharacterInfo ci = ti.characterInfo[last];
                float k = Mathf.Clamp01((_time - _start[last]) / letterSeconds);
                Vector2 p = Vector2.Lerp(ci.bottomLeft, ci.bottomRight, k); p.y += (ci.topLeft.y - ci.bottomLeft.y) * (0.35f + 0.3f * Mathf.Sin(_time * 42f));
                if (tip != null)
                {
                    tip.enabled = true; tip.rectTransform.position = _text.transform.TransformPoint(p);
                    Color c = hot; c.a = pausing ? 0.25f : 0.75f + 0.2f * Mathf.Sin(_time * 31f); tip.color = c;
                }
                if (_audio != null) _audio.volume = pausing ? 0f : volume;                  // the pen is lifted between sentences
                if (!pausing) Emit(p, Mathf.Min(Time.unscaledDeltaTime, 0.05f) * sparkRate);
            }
            else if (_mode == 2 && n > 0 && _time < 0.8f)
            {
                TMP_CharacterInfo ci = ti.characterInfo[Random.Range(0, n)];
                if (ci.isVisible) Emit((ci.bottomLeft + ci.topRight) * 0.5f, Mathf.Min(Time.unscaledDeltaTime, 0.05f) * sparkRate * 2f);
            }
        }

        // ------------------------------------------------------------------ sparks (plain UI images, reused)

        void Emit(Vector2 at, float amount)
        {
            _sparkDue += amount;
            while (_sparkDue >= 1f)
            {
                _sparkDue -= 1f;
                Spark s = _sparks.Find(x => !x.img.enabled);
                if (s == null)
                {
                    if (_sparks.Count >= 40) return;
                    var go = new GameObject("Spark", typeof(RectTransform), typeof(Image)); go.transform.SetParent(transform, false);
                    s = new Spark { img = go.GetComponent<Image>() }; s.img.sprite = spark; s.img.raycastTarget = false;
                    _sparks.Add(s);
                }
                s.img.enabled = true; s.life = s.max = Random.Range(0.35f, 0.85f);
                s.v = new Vector2(Random.Range(-46f, 60f), Random.Range(24f, 110f));
                s.img.rectTransform.sizeDelta = Vector2.one * Random.Range(5f, 11f);
                s.img.rectTransform.localPosition = at;
            }
        }

        void Sparks(float dt)
        {
            foreach (Spark s in _sparks)
            {
                if (!s.img.enabled) continue;
                s.life -= dt;
                if (s.life <= 0f) { s.img.enabled = false; continue; }
                s.v.y -= 120f * dt;
                s.img.rectTransform.localPosition += (Vector3)(s.v * dt);
                float k = s.life / s.max; Color c = Color.Lerp(hot, whiteHot, k * k); c.a = k; s.img.color = c;
            }
        }
    }
}
