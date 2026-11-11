using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>When a dialogue animation plays, relative to its line.</summary>
public enum DialogueAnimTiming
{
    [InspectorName("Line start")] LineStart,
    [InspectorName("Line end")] LineEnd,
    [InspectorName("While speaking (loops until the line ends)")] WhileSpeaking
}

/// <summary>
/// One animation attached to a dialogue line. Put as many as you want on a line: the speaker can gesture while
/// the others react. The character is found by its DialogueActor ID (empty = the line's speaker).
/// Give either a Clip (any Humanoid clip, played over the character's Animator: no controller changes needed)
/// or a State name (a state that already exists in the character's Animator Controller).
/// </summary>
[Serializable]
public class DialogueAnimation
{
    [Tooltip("DialogueActor ID of who plays it. Empty = the speaker of the line.")]
    public string actorID;
    [Tooltip("Animation clip to play (Humanoid clips work on any Humanoid character). Takes priority over State.")]
    public AnimationClip clip;
    [Tooltip("Or: name of a state in the character's Animator Controller.")]
    public string stateName;
    public DialogueAnimTiming timing = DialogueAnimTiming.LineStart;
    [Tooltip("Seconds to blend in and out.")]
    public float blend = 0.25f;
    [Tooltip("Seconds to wait after the moment (line start / end) before playing.")]
    public float delay = 0f;
    [Range(0.25f, 2f)] public float speed = 1f;
    [Tooltip("State of the character's Animator Controller to go to when the animation ends (e.g. IdleAfterGesture). Empty = back to what it was doing.")]
    public string thenState;

    public DialogueAnimation() { }
    public DialogueAnimation(string actor, AnimationClip c, DialogueAnimTiming t, float d = 0f) { actorID = actor; clip = c; timing = t; delay = d; }
}

/// <summary>Plays the animations of a line at its start and end. Used by every dialogue player in the game.</summary>
public static class DialogueAnimator
{
    /// <summary>Call when a line appears.</summary>
    public static void LineStarted(List<DialogueAnimation> anims, string speakerID)
    {
        if (anims == null) return;
        foreach (var a in anims)
        {
            if (a == null || a.timing == DialogueAnimTiming.LineEnd) continue;
            var actor = DialogueActor.Find(string.IsNullOrEmpty(a.actorID) ? speakerID : a.actorID);
            if (actor != null) actor.Play(a, a.timing == DialogueAnimTiming.WhileSpeaking);
        }
    }

    /// <summary>Call when a line is closed (the player advanced past it).</summary>
    public static void LineEnded(List<DialogueAnimation> anims, string speakerID)
    {
        if (anims == null) return;
        foreach (var a in anims)
        {
            if (a == null) continue;
            var actor = DialogueActor.Find(string.IsNullOrEmpty(a.actorID) ? speakerID : a.actorID);
            if (actor == null) continue;
            if (a.timing == DialogueAnimTiming.WhileSpeaking) actor.StopSpeaking();
            else if (a.timing == DialogueAnimTiming.LineEnd) actor.Play(a, false);
        }
    }
}
