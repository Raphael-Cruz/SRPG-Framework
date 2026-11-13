using UnityEngine;

/// <summary>
/// Keeps the mixer in sync with the Settings, routes sources made after a scene loaded, and keeps exactly ONE
/// AudioListener working: the one on the main camera. Without a listener nothing is heard at all (e.g. a battle
/// loaded on top of a cutscene, whose camera - and listener - is hidden while the battle runs); with two, Unity
/// warns and the sound is doubled. Other listeners are only switched off, never removed.
/// </summary>
public class AudioManagerTicker : MonoBehaviour
{
    float _t, _listenerCheck;
    AudioListener _listener;
    Camera _listenerCamera;

    void Start() { AudioManager.ApplyVolumes(); KeepOneListener(); }

    void Update()
    {
        _t += Time.unscaledDeltaTime;
        if (_t >= 0.5f)
        {
            _t = 0f;
            AudioManager.ApplyVolumes();
            AudioManager.RouteLoose();
        }
    }

    void LateUpdate()
    {
        // cheap every frame: only rescans when the listener is gone / off or the main camera changed;
        // a full duplicate check twice a second
        _listenerCheck += Time.unscaledDeltaTime;
        var cam = Camera.main;
        if (_listener == null || !_listener.isActiveAndEnabled || cam != _listenerCamera || _listenerCheck >= 0.5f)
        {
            _listenerCheck = 0f;
            KeepOneListener();
        }
    }

    void KeepOneListener()
    {
        var cam = Camera.main;
        AudioListener keep = null;
        if (cam != null)
        {
            keep = cam.GetComponent<AudioListener>();
            if (keep == null) keep = cam.gameObject.AddComponent<AudioListener>();
            if (!keep.enabled) keep.enabled = true;
        }

        foreach (var l in Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (!l.enabled) continue;
            if (keep == null) { keep = l; continue; }          // no main camera: the first working one stays
            if (l != keep) l.enabled = false;
        }
        _listener = keep;
        _listenerCamera = cam;
    }
}
