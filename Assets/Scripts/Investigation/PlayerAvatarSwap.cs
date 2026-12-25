using UnityEngine;

/// <summary>
/// Shows the player as another character: the player's own skinned meshes hide, the character's model (a child of
/// the player) gets the player's animator controller and copies its parameters and states every frame, so it walks,
/// runs and talks exactly like the player. Added to the player by InvestigationRuntime.
/// </summary>
[DefaultExecutionOrder(1000)]
public class PlayerAvatarSwap : MonoBehaviour
{
    public static string CurrentId { get; private set; } = "";
    public static bool IsInvestigator => CurrentId == "Gunnar";

    Animator _src, _dst;
    GameObject _model, _prefab;
    Renderer[] _own;

    public GameObject Prefab => _prefab;

    public void Show(string id, GameObject prefab)
    {
        if (prefab == _prefab && _model != null) return;
        Clear();
        _src = GetComponent<Animator>();
        _own = GetComponentsInChildren<Renderer>(true);
        _model = Instantiate(prefab, transform);
        _model.name = "PlayAs (" + id + ")";
        _model.transform.localPosition = Vector3.zero;
        _model.transform.localRotation = Quaternion.identity;
        Vector3 ps = transform.lossyScale, ms = prefab.transform.localScale;
        _model.transform.localScale = new Vector3(ms.x / ps.x, ms.y / ps.y, ms.z / ps.z);
        foreach (var c in _model.GetComponentsInChildren<Collider>(true)) Destroy(c);
        foreach (var mb in _model.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(mb);
        _dst = _model.GetComponent<Animator>();
        if (_dst == null) _dst = _model.GetComponentInChildren<Animator>();
        if (_dst != null && _src != null)
        {
            _dst.runtimeAnimatorController = _src.runtimeAnimatorController;
            _dst.applyRootMotion = false;
            _dst.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _dst.Rebind();
        }
        foreach (Renderer r in _own) if (r != null) r.enabled = false;
        _prefab = prefab;
        CurrentId = id;
    }

    public void Clear()
    {
        if (_model != null) Destroy(_model);
        _model = null; _dst = null; _prefab = null;
        if (_own != null) foreach (Renderer r in _own) if (r != null) r.enabled = true;
        _own = null;
        CurrentId = "";
    }

    void Update()
    {
        if (_src == null || _dst == null || _dst.runtimeAnimatorController == null) return;
        foreach (AnimatorControllerParameter p in _src.parameters)
        {
            switch (p.type)
            {
                case AnimatorControllerParameterType.Float: _dst.SetFloat(p.nameHash, _src.GetFloat(p.nameHash)); break;
                case AnimatorControllerParameterType.Int: _dst.SetInteger(p.nameHash, _src.GetInteger(p.nameHash)); break;
                case AnimatorControllerParameterType.Bool: _dst.SetBool(p.nameHash, _src.GetBool(p.nameHash)); break;
            }
        }
        for (int l = 0; l < _src.layerCount && l < _dst.layerCount; l++)
        {
            if (l > 0) _dst.SetLayerWeight(l, _src.GetLayerWeight(l));
            AnimatorStateInfo a = _src.GetCurrentAnimatorStateInfo(l), b = _dst.GetCurrentAnimatorStateInfo(l);
            if (a.fullPathHash != b.fullPathHash && !_dst.IsInTransition(l) && !_src.IsInTransition(l))
                _dst.CrossFade(a.fullPathHash, 0.1f, l, a.normalizedTime % 1f);
        }
        _dst.speed = _src.speed;
    }

    void OnDestroy() { if (CurrentId != "" && _model != null) CurrentId = ""; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { CurrentId = ""; }
}
