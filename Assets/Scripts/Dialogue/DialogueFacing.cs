using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// During a conversation the people in it turn to each other (yaw only, smoothly):
///   - everyone who is not speaking looks at the one speaking;
///   - the one speaking looks at whom he answers: with two people, the other one; with three or more, the one who
///     spoke before him (or the player, if that was himself).
/// When the talk ends the NPCs turn back to where they were facing; the player stays turned.
///
/// Who is who: the player for the player's lines; for the others, a DialogueActor with the line's Speaker ID, or else
/// the character in the scene whose object name is the Speaker ID ("Mads", "Mads (Meeting)", "Soldat_1"...), the
/// closest one to the player. The NPC that started the talk counts too. Nobody further than Max Distance turns.
/// DialogueManager drives it (Begin / Line / End); nothing to set up.
/// </summary>
public class DialogueFacing : MonoBehaviour
{
    public static float maxDistance = 14f;
    public static float turnSeconds = 0.35f;

    /// <summary>The NPC object that starts the next talk (set by NPCDialogueTrigger).</summary>
    public static Transform Initiator;

    /// <summary>ON during an interview (several short talks in a row): nobody turns back between two questions.</summary>
    public static bool Hold;
    bool _held;

    /// <summary>The interview is over: everyone turns back to where they were facing.</summary>
    public static void Release() { if (!Hold) return; Hold = false; if (_runner != null) _runner.DoEnd(); }

    static DialogueFacing _runner;
    readonly Dictionary<string, Transform> _who = new Dictionary<string, Transform>();
    readonly Dictionary<Transform, Quaternion> _start = new Dictionary<Transform, Quaternion>();
    readonly Dictionary<Transform, Coroutine> _turning = new Dictionary<Transform, Coroutine>();
    PlayerController _player;
    string _lastSpeaker;

    static DialogueFacing Runner
    {
        get
        {
            if (_runner != null) return _runner;
            var go = new GameObject("DialogueFacing");
            DontDestroyOnLoad(go);
            _runner = go.AddComponent<DialogueFacing>();
            return _runner;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _runner = null; Initiator = null; Hold = false; }

    // ------------------------------------------------------------------ called by the DialogueManager

    // in a battle only the dialogue box shows: nobody turns (the units keep their battle facing)
    static bool InBattle => BattleManager.Instance != null;

    public static void Begin(List<DialogueLine> lines) { if (!InBattle) Runner.DoBegin(lines); }
    public static void Line(DialogueLine line) { if (!InBattle) Runner.DoLine(line); }
    public static void End() { if (!InBattle) Runner.DoEnd(); }

    void DoBegin(List<DialogueLine> lines)
    {
        _who.Clear(); _lastSpeaker = null;
        if (!_held) _start.Clear();
        _player = FindAnyObjectByType<PlayerController>();
        if (lines == null) return;
        Transform initiator = Initiator; Initiator = null;
        foreach (DialogueLine l in lines)
        {
            if (l == null || l.isPlayer || string.IsNullOrEmpty(l.speakerID) || _who.ContainsKey(l.speakerID)) continue;
            Transform t = Resolve(l.speakerID, initiator);
            if (t != null) { _who[l.speakerID] = t; if (!_start.ContainsKey(t)) _start[t] = t.rotation; }
        }
        // the NPC who started the talk is in it even when its lines use another name
        if (initiator != null && Near(initiator) && !_start.ContainsKey(initiator))
        {
            foreach (DialogueLine l in lines)
                if (l != null && !l.isPlayer && !string.IsNullOrEmpty(l.speakerID) && !_who.ContainsKey(l.speakerID)) { _who[l.speakerID] = initiator; break; }
            if (_who.ContainsValue(initiator)) _start[initiator] = initiator.rotation;
        }
    }

    void DoLine(DialogueLine line)
    {
        if (line == null) return;
        string id = line.isPlayer ? "@player" : line.speakerID;
        Transform speaker = Body(line);
        // the people in this talk, here now
        var people = new List<Transform>();
        if (_player != null) people.Add(_player.transform);
        foreach (var t in _who.Values) if (t != null && !people.Contains(t)) people.Add(t);

        if (speaker != null)
        {
            // listeners look at the speaker
            foreach (Transform t in people) if (t != speaker) Face(t, speaker.position);
            // the speaker looks at whom he answers
            Transform to = null;
            if (people.Count == 2) to = people[0] == speaker ? people[1] : people[0];
            else
            {
                Transform prev = BodyOf(_lastSpeaker);
                if (prev != null && prev != speaker) to = prev;
                else if (_player != null && _player.transform != speaker) to = _player.transform;
                else foreach (Transform t in people) if (t != speaker) { to = t; break; }
            }
            if (to != null) Face(speaker, to.position);
        }
        _lastSpeaker = id;
    }

    void DoEnd()
    {
        if (Hold) { _held = true; return; }
        _held = false;
        foreach (var kv in _start)
            if (kv.Key != null && (_player == null || kv.Key != _player.transform)) Turn(kv.Key, kv.Value);
        _who.Clear(); _start.Clear(); _lastSpeaker = null;
    }

    // ------------------------------------------------------------------ who

    Transform Body(DialogueLine line) => line.isPlayer ? (_player != null ? _player.transform : null) : BodyOf(line.speakerID);

    Transform BodyOf(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        if (id == "@player") return _player != null ? _player.transform : null;
        return _who.TryGetValue(id, out Transform t) ? t : null;
    }

    bool Near(Transform t) => _player == null || Vector3.Distance(t.position, _player.transform.position) <= maxDistance;

    Transform Resolve(string id, Transform initiator)
    {
        DialogueActor a = DialogueActor.Find(id);
        if (a != null && Near(a.transform)) return a.transform;
        // the closest character whose object (or one of its parents, up to 3) is named after the speaker
        Transform best = null; float bestD = float.MaxValue;
        foreach (Animator anim in FindObjectsByType<Animator>(FindObjectsInactive.Exclude))
        {
            if (_player != null && anim.transform.IsChildOf(_player.transform)) continue;
            Transform t = anim.transform;
            for (int up = 0; up < 4 && t != null; up++, t = t.parent)
            {
                if (!NamedAfter(t.name, id)) continue;
                float d = _player != null ? Vector3.Distance(t.position, _player.transform.position) : 0f;
                if (d <= maxDistance && d < bestD) { best = t; bestD = d; }
                break;
            }
        }
        if (best == null && initiator != null && NamedAfter(initiator.name, id)) best = initiator;
        return best;
    }

    static bool NamedAfter(string objectName, string id)
    {
        if (!objectName.StartsWith(id, System.StringComparison.OrdinalIgnoreCase)) return false;
        if (objectName.Length == id.Length) return true;
        char c = objectName[id.Length];
        return c == ' ' || c == '_' || c == '(' || c == '-' || char.IsDigit(c);
    }

    // ------------------------------------------------------------------ turning

    void Face(Transform who, Vector3 point)
    {
        Vector3 d = point - who.position; d.y = 0f;
        if (d.sqrMagnitude < 0.01f) return;
        if (_player != null && who == _player.transform) { _player.SetLastDirection(d.normalized); return; }   // the controller turns him
        if (who.GetComponentInParent<SeatedNPC>() != null || who.GetComponentInChildren<SeatedNPC>() != null) return;   // sitting: stays on the seat
        Turn(who, Quaternion.LookRotation(d.normalized));
    }

    void Turn(Transform who, Quaternion to)
    {
        if (_turning.TryGetValue(who, out Coroutine c) && c != null) StopCoroutine(c);
        _turning[who] = StartCoroutine(TurnRoutine(who, to));
    }

    IEnumerator TurnRoutine(Transform who, Quaternion to)
    {
        Quaternion from = who.rotation;
        // keep the body upright: only the yaw changes
        to = Quaternion.Euler(from.eulerAngles.x, to.eulerAngles.y, from.eulerAngles.z);
        for (float t = 0f; t < turnSeconds && who != null; t += Time.deltaTime)
        {
            who.rotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, t / turnSeconds));
            yield return null;
        }
        if (who != null) who.rotation = to;
        _turning.Remove(who);
    }
}
