using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Timeline;

// ONE-TIME change (runs by itself once, the next time Unity compiles, then never again):
// delays the first-person "Head Look" animation of the ritual Timeline by DelaySeconds, so the glance at the assassin
// happens a little later. Everything after the first key is pushed later; the starting pose is kept.
// When the Console shows "[DelayHeadLookGlance] Done", this file is no longer needed and can be deleted.
[InitializeOnLoad]
public static class DelayHeadLookGlance
{
    const float DelaySeconds = 1.0f;
    const string TimelinePath = "Assets/RitualCinematic/Timeline/RitualSequence.playable";
    const string TrackName = "Head Look";
    const string DoneKey = "SRPG.DelayHeadLookGlance.v1";

    static DelayHeadLookGlance()
    {
        if (EditorPrefs.GetBool(DoneKey, false)) return;
        EditorApplication.delayCall += Apply;
    }

    static void Apply()
    {
        if (EditorPrefs.GetBool(DoneKey, false) || EditorApplication.isPlayingOrWillChangePlaymode) return;

        var timeline = AssetDatabase.LoadAssetAtPath<TimelineAsset>(TimelinePath);
        if (timeline == null) { Debug.LogWarning("[DelayHeadLookGlance] Timeline not found: " + TimelinePath); return; }

        var track = timeline.GetOutputTracks().OfType<AnimationTrack>().FirstOrDefault(t => t.name == TrackName);
        if (track == null) { Debug.LogWarning("[DelayHeadLookGlance] Track not found: " + TrackName); return; }

        Undo.RecordObject(timeline, "Delay Head Look");
        int shifted = 0;

        // Recorded animation on the track itself (infinite clip): push every key after the first one later.
        AnimationClip infinite = track.infiniteClip;
        if (infinite != null)
        {
            Undo.RecordObject(infinite, "Delay Head Look");
            foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(infinite))
            {
                AnimationCurve curve = AnimationUtility.GetEditorCurve(infinite, b);
                if (curve == null || curve.length == 0) continue;

                Keyframe[] keys = curve.keys;
                for (int i = keys.Length - 1; i >= 1; i--)          // keep key 0 (the starting pose)
                {
                    keys[i].time += DelaySeconds;
                    shifted++;
                }
                curve.keys = keys;
                AnimationUtility.SetEditorCurve(infinite, b, curve);
            }
            EditorUtility.SetDirty(infinite);
        }

        // Regular clips on the track: start them later.
        foreach (TimelineClip clip in track.GetClips())
        {
            if (clip.start <= 0.01) continue;
            clip.start += DelaySeconds;
            shifted++;
        }

        EditorUtility.SetDirty(track);
        EditorUtility.SetDirty(timeline);
        AssetDatabase.SaveAssets();

        EditorPrefs.SetBool(DoneKey, true);
        Debug.Log($"[DelayHeadLookGlance] Done: '{TrackName}' delayed by {DelaySeconds:0.0}s ({shifted} keys/clips moved). " +
                  "This file can now be deleted.");
    }
}
