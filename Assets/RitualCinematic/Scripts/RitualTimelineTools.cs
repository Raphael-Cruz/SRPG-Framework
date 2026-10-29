using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace Ritual
{
    /// <summary>
    /// Runtime helpers for the ritual Timeline.
    /// </summary>
    public static class RitualTimelineTools
    {
        static readonly List<TrackAsset> _mutedAtRuntime = new List<TrackAsset>();
        static bool _restoreHooked;

        /// <summary>
        /// Silences a track (by name) from now on, while the Timeline keeps playing.
        /// An audio track bound to an AudioSource: that source is muted. Otherwise the track is muted for the rest
        /// of the run and un-muted again when the game stops, so the Timeline asset is left as it was.
        /// </summary>
        public static void MuteTrack(string trackName)
        {
            foreach (PlayableDirector director in Object.FindObjectsByType<PlayableDirector>(FindObjectsSortMode.None))
            {
                if (!(director.playableAsset is TimelineAsset timeline)) continue;

                TrackAsset track = null;
                foreach (TrackAsset t in timeline.GetOutputTracks())
                    if (t.name == trackName) { track = t; break; }
                if (track == null || track.muted) continue;

                if (track is AudioTrack && director.GetGenericBinding(track) is AudioSource source)
                {
                    source.mute = true;
                    continue;
                }

                double time = director.time;
                bool playing = director.state == PlayState.Playing;

                track.muted = true;
                _mutedAtRuntime.Add(track);
                HookRestore();

                director.RebuildGraph();
                director.time = time;
                director.Evaluate();
                if (playing) director.Play();
            }
        }

        /// <summary>The scene objects a track (by name) animates (its bindings), in every playing Timeline.</summary>
        public static List<Object> BindingsOf(string trackName)
        {
            var result = new List<Object>();
            foreach (PlayableDirector director in Object.FindObjectsByType<PlayableDirector>(FindObjectsSortMode.None))
            {
                if (!(director.playableAsset is TimelineAsset timeline)) continue;
                foreach (TrackAsset t in timeline.GetOutputTracks())
                    if (t.name == trackName)
                    {
                        Object b = director.GetGenericBinding(t);
                        if (b != null) result.Add(b);
                    }
            }
            return result;
        }

        static void HookRestore()
        {
            if (_restoreHooked) return;
            _restoreHooked = true;
            Application.quitting += Restore;
        }

        // Leaving Play Mode / quitting: the tracks muted at runtime are un-muted again.
        static void Restore()
        {
            foreach (TrackAsset t in _mutedAtRuntime)
                if (t != null) t.muted = false;
            _mutedAtRuntime.Clear();
            Application.quitting -= Restore;
            _restoreHooked = false;
        }
    }
}
