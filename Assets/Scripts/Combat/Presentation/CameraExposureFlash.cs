using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// The hit "flash": the camera's exposure jumps up for an instant and comes back (a camera exposure flash, not a
/// white overlay: the scene itself brightens, highlights blow out, colours stay).
///
/// The battle camera may render without post-processing: it is turned on for the flash only, and then the camera
/// sees nothing but this flash's volume (on its own layer), so the scene's usual look never changes. A new flash
/// while one is playing takes over (the stronger of the two, from its peak).
/// </summary>
public static class CameraExposureFlash
{
    const int FlashLayer = 2;          // Ignore Raycast: the volume has no collider
    const float Rise = 0.03f;

    static Runner _runner;

    /// <summary>Exposure up 'stops' (2 = four times as bright), back to normal over 'seconds' (real time).</summary>
    public static void Play(float stops, float seconds, Camera cam = null)
    {
        if (stops <= 0f) return;
        if (cam == null) cam = Camera.main;
        if (cam == null) return;
        if (_runner == null)
        {
            var go = new GameObject("CameraExposureFlash") { layer = FlashLayer, hideFlags = HideFlags.DontSave };
            Object.DontDestroyOnLoad(go);
            _runner = go.AddComponent<Runner>();
        }
        _runner.Flash(cam, stops, Mathf.Max(0.05f, seconds));
    }

    class Runner : MonoBehaviour
    {
        Volume _vol; VolumeProfile _profile; ColorAdjustments _ca;
        Camera _cam; UniversalAdditionalCameraData _data; bool _post0; LayerMask _mask0;
        float _stops, _seconds, _t = -1f;

        void Awake()
        {
            _vol = gameObject.AddComponent<Volume>();
            _vol.isGlobal = true; _vol.priority = 1000f; _vol.weight = 0f;
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _ca = _profile.Add<ColorAdjustments>(true);
            _vol.sharedProfile = _profile;
        }

        public void Flash(Camera cam, float stops, float seconds)
        {
            if (_t >= 0f && cam == _cam)
            {
                float now = Weight() * _stops;                      // what is on screen right now
                _stops = Mathf.Max(stops, now);
            }
            else
            {
                Restore();
                _cam = cam; _data = cam.GetComponent<UniversalAdditionalCameraData>();
                if (_data != null)
                {
                    _post0 = _data.renderPostProcessing; _mask0 = _data.volumeLayerMask;
                    _data.volumeLayerMask = _post0 ? (_mask0 | (1 << FlashLayer)) : (LayerMask)(1 << FlashLayer);
                    _data.renderPostProcessing = true;
                }
                _stops = stops;
            }
            _seconds = seconds; _t = 0f;
            _ca.postExposure.Override(_stops);
        }

        float Weight() => _t < Rise ? _t / Rise : 1f - Mathf.SmoothStep(0f, 1f, (_t - Rise) / _seconds);

        void Update()
        {
            if (_t < 0f) return;
            _t += Time.unscaledDeltaTime;
            if (_t >= Rise + _seconds || _cam == null) { Restore(); return; }
            _vol.weight = Weight();
        }

        void Restore()
        {
            if (_t >= 0f && _data != null) { _data.renderPostProcessing = _post0; _data.volumeLayerMask = _mask0; }
            _t = -1f; _vol.weight = 0f; _data = null; _cam = null;
        }

        void OnDestroy() { Restore(); if (_profile != null) Destroy(_profile); }
    }
}
