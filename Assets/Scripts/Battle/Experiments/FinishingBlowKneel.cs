using System.Collections;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// EXPERIMENT (Finishing Blow): an enemy knocked to its knees. Plays BattleExperiments' 'Injured Idle' clip over its
/// own Animator (a humanoid clip, so it fits every unit; blended in and out, the Animator Controller underneath is
/// untouched) and puts the Dazed effect (Resources/Effects/Dazed) over its head. Without the clip: the Animator's own
/// kneel state, else a slump (the body sinks and bends forward). Release() puts everything back as it was.
/// Added at runtime by FinishingBlow; nothing to set up.
/// </summary>
public class FinishingBlowKneel : MonoBehaviour
{
    public const string DazedResource = "Effects/Dazed";
    static readonly string[] KneelStates = { "Injured Idle", "InjuredIdle", "Injured", "Kneel", "Kneeling", "KneelIdle", "Wounded" };

    Unit _unit;
    Animator _anim;
    PlayableGraph _graph;
    AnimationPlayableOutput _output;
    Transform _body; Vector3 _bodyPos; Quaternion _bodyRot; bool _slumped;
    string _stateBefore;
    GameObject _dazed;
    Transform _head;
    Coroutine _fade;
    bool _released;

    public static FinishingBlowKneel Begin(Unit u, float delay)
    {
        var k = u.gameObject.AddComponent<FinishingBlowKneel>();
        k._unit = u;
        k._anim = u.GetComponentInChildren<Animator>();
        k.StartCoroutine(k.KneelRoutine(delay));
        return k;
    }

    IEnumerator KneelRoutine(float delay)
    {
        yield return new WaitForSeconds(delay);               // the hit reaction plays first
        if (_released || _unit == null || !_unit.IsAlive) yield break;

        var x = BattleExperiments.Get();
        AnimationClip clip = x.injuredIdle;
        if (clip != null && _anim != null && _anim.avatar != null && (_anim.avatar.isHuman || !clip.isHumanMotion))
        {
            _graph = PlayableGraph.Create("Injured_" + _unit.name);
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            _output = AnimationPlayableOutput.Create(_graph, "Injured", _anim);
            var play = AnimationClipPlayable.Create(_graph, clip);
            play.SetApplyFootIK(true);
            _output.SetSourcePlayable(play);
            _output.SetWeight(0f);
            _graph.Play();
            _fade = StartCoroutine(FadeOutput(0f, 1f, 0.35f, false));
        }
        else if (!PlayState())
            Slump();

        GameObject fx = Resources.Load<GameObject>(DazedResource);
        if (fx != null)
        {
            _dazed = Instantiate(fx);
            _dazed.name = "Dazed_" + _unit.name;
            _head = _anim != null && _anim.isHuman ? _anim.GetBoneTransform(HumanBodyBones.Head) : null;
            PlaceDazed();
        }
    }

    bool PlayState()
    {
        if (_anim == null) return false;
        foreach (string s in KneelStates)
            if (_anim.HasState(0, Animator.StringToHash(s)))
            {
                _stateBefore = "Idle";
                _anim.CrossFadeInFixedTime(s, 0.25f, 0);
                return true;
            }
        return false;
    }

    void Slump()
    {
        Transform body = _anim != null ? _anim.transform : (_unit.transform.childCount > 0 ? _unit.transform.GetChild(0) : null);
        if (body == null || body == _unit.transform) return;
        var x = BattleExperiments.Get();
        _body = body; _bodyPos = body.localPosition; _bodyRot = body.localRotation; _slumped = true;
        StartCoroutine(Move(body, _bodyPos, _bodyRot, _bodyPos + Vector3.down * x.kneelSink, _bodyRot * Quaternion.Euler(x.kneelTilt, 0f, 0f), 0.35f));
    }

    static IEnumerator Move(Transform t, Vector3 p0, Quaternion r0, Vector3 p1, Quaternion r1, float secs)
    {
        for (float e = 0f; e < secs && t != null; e += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, e / secs);
            t.localPosition = Vector3.Lerp(p0, p1, k); t.localRotation = Quaternion.Slerp(r0, r1, k);
            yield return null;
        }
        if (t != null) { t.localPosition = p1; t.localRotation = r1; }
    }

    IEnumerator FadeOutput(float from, float to, float secs, bool destroyAfter)
    {
        for (float e = 0f; e < secs; e += Time.deltaTime)
        {
            if (!_graph.IsValid()) yield break;
            _output.SetWeight(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, e / secs)));
            yield return null;
        }
        if (!_graph.IsValid()) yield break;
        _output.SetWeight(to);
        if (destroyAfter) { _graph.Destroy(); Destroy(this); }
    }

    void LateUpdate() => PlaceDazed();

    void PlaceDazed()
    {
        if (_dazed == null || _unit == null) return;
        Vector3 top = _head != null ? _head.position + Vector3.up * 0.3f : _unit.transform.position + Vector3.up * 1.6f;
        _dazed.transform.position = top;
    }

    /// <summary>Back to normal. dying = the unit is falling: the death animation takes over quickly.</summary>
    public void Release(bool dying)
    {
        if (_released) return;
        _released = true;
        if (_dazed != null) Destroy(_dazed);
        if (_fade != null) StopCoroutine(_fade);
        if (_slumped && _body != null)
            StartCoroutine(Move(_body, _body.localPosition, _body.localRotation, _bodyPos, _bodyRot, dying ? 0.1f : 0.3f));
        if (_stateBefore != null && !dying && _anim != null && _anim.HasState(0, Animator.StringToHash(_stateBefore)))
            _anim.CrossFadeInFixedTime(_stateBefore, 0.3f, 0);
        if (_graph.IsValid()) StartCoroutine(FadeOutput(_output.GetWeight(), 0f, dying ? 0.15f : 0.4f, true));
        else Destroy(this, 0.5f);
    }

    void OnDestroy()
    {
        if (_graph.IsValid()) _graph.Destroy();
        if (_dazed != null) Destroy(_dazed);
    }
}
