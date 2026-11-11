using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// Makes a character available to dialogue animations (DialogueLine.animations) under an ID.
/// Put it on the character (anywhere above or on its Animator). Two models of the same person (e.g. unarmed / armed)
/// can share the ID: the one that is active is used.
///
/// A Clip is played OVER the character's own Animator Controller (a small playable graph blends it in and out), so
/// any Humanoid clip works without adding states. A State name is played on the controller itself.
/// </summary>
public class DialogueActor : MonoBehaviour
{
    [Tooltip("Name used by the dialogue lines (e.g. Ivar, Mads, Bandit_Leader). Usually the same as the line's Speaker ID.")]
    public string actorID;
    [Tooltip("State played after a State animation ends (empty = leave the controller alone).")]
    public string idleState = "Idle";

    static readonly Dictionary<string, List<DialogueActor>> _registry = new Dictionary<string, List<DialogueActor>>();

    Animator _anim;
    PlayableGraph _graph;
    AnimationMixerPlayable _mixer;
    AnimatorControllerPlayable _ctrl;
    Coroutine _routine;
    bool _stop;

    public static DialogueActor Find(string id)
    {
        if (string.IsNullOrEmpty(id) || !_registry.TryGetValue(id, out var list)) return null;
        for (int i = list.Count - 1; i >= 0; i--) if (list[i] != null && list[i].isActiveAndEnabled) return list[i];
        return null;
    }

    void OnEnable()
    {
        if (string.IsNullOrEmpty(actorID)) return;
        if (!_registry.TryGetValue(actorID, out var list)) _registry[actorID] = list = new List<DialogueActor>();
        if (!list.Contains(this)) list.Add(this);
    }

    void OnDisable()
    {
        if (!string.IsNullOrEmpty(actorID) && _registry.TryGetValue(actorID, out var list)) list.Remove(this);
        StopNow();
    }

    void OnDestroy() => StopNow();

    Animator Anim => _anim != null ? _anim : (_anim = GetComponentInChildren<Animator>());

    /// <summary>Plays a dialogue animation. whileSpeaking = keep looping until StopSpeaking().</summary>
    public void Play(DialogueAnimation a, bool whileSpeaking)
    {
        if (a == null || Anim == null || !isActiveAndEnabled) return;
        if (_routine != null) StopCoroutine(_routine);
        _routine = StartCoroutine(a.clip != null ? PlayClip(a, whileSpeaking) : PlayState(a, whileSpeaking));
    }

    /// <summary>Ends a "while speaking" animation (blends back to the controller).</summary>
    public void StopSpeaking() { _stop = true; }

    IEnumerator PlayState(DialogueAnimation a, bool whileSpeaking)
    {
        if (a.delay > 0f) yield return new WaitForSeconds(a.delay);
        int hash = FindState(Anim, a.stateName);
        if (hash == 0) { Debug.LogWarning($"[Dialogue] '{name}' has no state '{a.stateName}'.", this); yield break; }
        Anim.CrossFadeInFixedTime(hash, a.blend, 0);
        if (whileSpeaking) { _stop = false; while (!_stop) yield return null; }
        else
        {
            yield return null; yield return null;
            var st = Anim.GetCurrentAnimatorStateInfo(0);
            float t = 0f;
            while (t < 15f && (st.shortNameHash == hash || st.fullPathHash == hash) && st.normalizedTime < 0.97f) { t += Time.deltaTime; yield return null; st = Anim.GetCurrentAnimatorStateInfo(0); }
        }
        int idle = FindState(Anim, string.IsNullOrEmpty(a.thenState) ? idleState : a.thenState);
        if (idle != 0) Anim.CrossFadeInFixedTime(idle, a.blend, 0);
    }

    IEnumerator PlayClip(DialogueAnimation a, bool whileSpeaking)
    {
        if (a.delay > 0f) yield return new WaitForSeconds(a.delay);
        StopNow();
        _stop = false;
        // the controller inside the graph continues from the state the character is in right now
        // (otherwise it starts from the controller's default state, which shows during the blends)
        var now = Anim.GetCurrentAnimatorStateInfo(0);
        _graph = PlayableGraph.Create(name + "_Dialogue");
        _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        var output = AnimationPlayableOutput.Create(_graph, "Dialogue", Anim);
        _mixer = AnimationMixerPlayable.Create(_graph, 2);
        if (Anim.runtimeAnimatorController != null)
        {
            _ctrl = AnimatorControllerPlayable.Create(_graph, Anim.runtimeAnimatorController);
            _graph.Connect(_ctrl, 0, _mixer, 0);
            _ctrl.Play(now.fullPathHash, 0, now.normalizedTime - Mathf.Floor(now.normalizedTime));
        }
        var clipPlayable = AnimationClipPlayable.Create(_graph, a.clip);
        clipPlayable.SetSpeed(a.speed);
        _graph.Connect(clipPlayable, 0, _mixer, 1);
        _mixer.SetInputWeight(0, 1f); _mixer.SetInputWeight(1, 0f);
        output.SetSourcePlayable(_mixer);
        _graph.Play();

        float len = a.clip.length, blend = Mathf.Min(a.blend, len / Mathf.Max(0.01f, a.speed) * 0.4f), t = 0f;
        float blendClip = blend * a.speed;                       // the blend, in clip seconds
        while (true)
        {
            t += Time.deltaTime;
            float w = Mathf.Clamp01(t / Mathf.Max(0.01f, blend));
            double ct = clipPlayable.GetTime();
            // the gesture always plays to its end: it starts blending out just before its last frame
            bool atEnd = ct >= len - blendClip;
            if (whileSpeaking && !_stop && ct >= len - 0.02) { clipPlayable.SetTime(0); atEnd = false; }   // loop while talking
            if (atEnd && (!whileSpeaking || _stop)) break;
            _mixer.SetInputWeight(1, w); _mixer.SetInputWeight(0, 1f - w);
            yield return null;
        }
        int then = FindState(Anim, a.thenState);
        if (then != 0 && _ctrl.IsValid()) _ctrl.CrossFadeInFixedTime(then, blend, 0);
        // blend back to the character's own animation
        float from = _mixer.GetInputWeight(1);
        for (float f = 0f; f < blend; f += Time.deltaTime)
        {
            float w = Mathf.Lerp(from, 0f, f / Mathf.Max(0.01f, blend));
            _mixer.SetInputWeight(1, w); _mixer.SetInputWeight(0, 1f - w);
            yield return null;
        }
        // hand the pose back to the Animator, in the same state the graph was showing
        var shown = _ctrl.IsValid() ? _ctrl.GetCurrentAnimatorStateInfo(0) : default;
        bool hadCtrl = _ctrl.IsValid();
        StopNow();
        if (then != 0) Anim.CrossFadeInFixedTime(then, 0f, 0);
        else if (hadCtrl) Anim.Play(shown.fullPathHash, 0, shown.normalizedTime - Mathf.Floor(shown.normalizedTime));
    }

    void StopNow()
    {
        if (_graph.IsValid()) _graph.Destroy();
    }

    static int FindState(Animator a, string name)
    {
        if (a == null || string.IsNullOrEmpty(name)) return 0;
        string[] tries = { name, name.ToLowerInvariant(), char.ToUpperInvariant(name[0]) + name.Substring(1).ToLowerInvariant() };
        foreach (var n in tries)
        {
            int h = Animator.StringToHash(n); if (a.HasState(0, h)) return h;
            h = Animator.StringToHash("Base Layer." + n); if (a.HasState(0, h)) return h;
        }
        return 0;
    }
}
