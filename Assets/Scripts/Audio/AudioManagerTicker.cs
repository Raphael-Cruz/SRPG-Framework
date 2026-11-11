using UnityEngine;

/// <summary>Keeps the mixer in sync with the Settings and routes sources made after a scene loaded.</summary>
public class AudioManagerTicker : MonoBehaviour
{
    float _t;
    void Start() { AudioManager.ApplyVolumes(); }
    void Update()
    {
        _t += Time.unscaledDeltaTime;
        if (_t < 0.5f) return;
        _t = 0f;
        AudioManager.ApplyVolumes();
        AudioManager.RouteLoose();
    }
}
