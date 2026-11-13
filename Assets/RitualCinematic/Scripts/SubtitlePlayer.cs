using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace Ritual
{
    [Serializable]
    public class SubtitleCue
    {
        [Tooltip("Seconds into the narration audio.")] public float start;
        public float end;
        [TextArea(1, 3)] public string text;
        [Tooltip("Portuguese text of this subtitle (empty = the English one is shown).")]
        [TextArea(1, 3)] public string textPt;

        public string Get(GameLanguage language)
            => language == GameLanguage.Portuguese && !string.IsNullOrEmpty(textPt) ? textPt : text;
    }

    /// <summary>
    /// Subtitles for the narration, shown at the bottom of the screen and locked to the voice: they follow the
    /// narration audio clock, so they pause with it during the alley flash.
    ///
    /// Three ways to give it the text (use whichever is easiest):
    ///  1. "Srt File": drag a .srt subtitle file here (exact timings).
    ///  2. "Script": paste the narration text, then right-click this component's header and choose
    ///     "Generate cues from script". The timing is spread over the length of the audio by the size of each
    ///     sentence; adjust the Start/End of any cue afterwards.
    ///  3. Type the cues by hand in "Cues".
    /// </summary>
    public class SubtitlePlayer : MonoBehaviour
    {
        [Header("Source of the text")]
        [Tooltip("Optional: a .srt file. When set, it replaces the Cues list at startup.")] public TextAsset srtFile;
        [TextArea(4, 12)] public string script;
        public List<SubtitleCue> cues = new List<SubtitleCue>();

        public enum SubtitleLanguage { GameSetting, English, Portuguese }
        [Tooltip("GameSetting = the player's language option. English / Portuguese force it here only (the saved setting is not changed).")]
        public SubtitleLanguage languageOverride = SubtitleLanguage.GameSetting;

        GameLanguage CurrentLanguage =>
            languageOverride == SubtitleLanguage.English ? GameLanguage.English :
            languageOverride == SubtitleLanguage.Portuguese ? GameLanguage.Portuguese :
            LocalizationManager.CurrentLanguage;

        [Header("Look")]
        public Text label;
        public CanvasGroup group;
        public float fade = 0.25f;
        [Tooltip("Seconds added to every cue (negative = earlier).")] public float timeOffset = 0f;
        [Tooltip("Longest line before the script is cut into a new subtitle.")] public int maxCharactersPerCue = 84;

        [Header("Voice")]
        public AudioSource voice;
        public NarrationPlayer narration;
        public ChapelSpeech speech;

        void Awake()
        {
            if (voice == null) voice = GetComponent<AudioSource>();
            if (narration == null) narration = GetComponent<NarrationPlayer>();
            if (speech == null) speech = GetComponent<ChapelSpeech>();
            if (srtFile != null) { var parsed = ParseSrt(srtFile.text); if (parsed.Count > 0) cues = parsed; }
            if (group != null) group.alpha = 0f;
        }

        void Update()
        {
            if (voice == null || voice.clip == null || label == null) return;
            bool active = voice.isPlaying || (narration != null && narration.IsPausedByFlash) || (speech != null && speech.IsPausedByFlash);
            string shown = null;
            if (active && GameSettings.Subtitles)
            {
                float t = voice.time + timeOffset;
                for (int i = 0; i < cues.Count; i++) if (t >= cues[i].start && t < cues[i].end) { shown = cues[i].Get(CurrentLanguage); break; }
            }
            if (!string.IsNullOrEmpty(shown) && label.text != shown) label.text = shown;
            float target = string.IsNullOrEmpty(shown) ? 0f : 1f;
            if (group != null) group.alpha = Mathf.MoveTowards(group.alpha, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, fade));
        }

        // ---------------------------------------------------------------- helpers

        public static List<SubtitleCue> ParseSrt(string text)
        {
            var list = new List<SubtitleCue>();
            var blocks = Regex.Split(text.Replace("\r", ""), "\n\\s*\n");
            foreach (var b in blocks)
            {
                var lines = b.Trim().Split('\n');
                int ti = -1;
                for (int i = 0; i < lines.Length; i++) if (lines[i].Contains("-->")) { ti = i; break; }
                if (ti < 0) continue;
                var parts = lines[ti].Split(new[] { "-->" }, StringSplitOptions.None);
                if (parts.Length < 2) continue;
                var sb = new StringBuilder();
                for (int i = ti + 1; i < lines.Length; i++) { if (sb.Length > 0) sb.Append('\n'); sb.Append(lines[i].Trim()); }
                list.Add(new SubtitleCue { start = SrtTime(parts[0]), end = SrtTime(parts[1]), text = sb.ToString() });
            }
            return list;
        }

        static float SrtTime(string s)
        {
            s = s.Trim().Replace(',', '.');
            var p = s.Split(':');
            if (p.Length != 3) return 0f;
            return float.Parse(p[0], CultureInfo.InvariantCulture) * 3600f + float.Parse(p[1], CultureInfo.InvariantCulture) * 60f + float.Parse(p[2], CultureInfo.InvariantCulture);
        }

        [ContextMenu("Generate cues from script")]
        public void GenerateFromScript()
        {
            if (voice == null) voice = GetComponent<AudioSource>();
            if (narration == null) narration = GetComponent<NarrationPlayer>();
            var clip = narration != null ? narration.narrationClip : (voice != null ? voice.clip : null);
            float length = clip != null ? clip.length : 0f;
            if (string.IsNullOrWhiteSpace(script)) { Debug.LogWarning("SubtitlePlayer: the Script field is empty."); return; }
            if (length <= 0f) { Debug.LogWarning("SubtitlePlayer: put the narration mp3 in NarrationPlayer first, so the timing can be spread over its length."); return; }

            // cut into sentences, then merge/split to keep every subtitle readable
            var sentences = Regex.Split(script.Trim().Replace("\r", " ").Replace("\n", " "), @"(?<=[\.\!\?…])\s+");
            var chunks = new List<string>();
            foreach (var s0 in sentences)
            {
                var s = s0.Trim(); if (s.Length == 0) continue;
                while (s.Length > maxCharactersPerCue)
                {
                    int cut = s.LastIndexOf(' ', maxCharactersPerCue); if (cut < 20) cut = maxCharactersPerCue;
                    chunks.Add(s.Substring(0, cut).Trim()); s = s.Substring(cut).Trim();
                }
                if (s.Length > 0) chunks.Add(s);
            }
            float total = 0f; foreach (var c in chunks) total += c.Length + 8f;       // +8: every subtitle gets a small base time
            cues = new List<SubtitleCue>();
            float t = 0f;
            foreach (var c in chunks)
            {
                float d = length * ((c.Length + 8f) / total);
                cues.Add(new SubtitleCue { start = t, end = t + d - 0.05f, text = c });
                t += d;
            }
            Debug.Log("SubtitlePlayer: " + cues.Count + " subtitles generated over " + length.ToString("F1") + " s.");
        }
    }
}
