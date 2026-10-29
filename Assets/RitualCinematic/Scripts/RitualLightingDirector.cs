using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Ritual
{
    /// <summary>
    /// Church lighting for the end of the ritual:
    ///  - FlamesOut():  when the bishop stops, every fire goes out: the church candles (CandleLightingController) and
    ///                  all objects named "CFXR Fire", "Candle_flame" and "CandleLight".
    ///  - RelicRed():   the relic fills almost the whole place with red light. Only the LIGHT is used: the relic
    ///                  model itself is hidden (it is hidden from the start of the scene).
    /// Before FlamesOut() the Timeline keeps driving the lights as before. After it, the Timeline's own candle
    /// changes are ignored so they can't relight anything.
    ///
    /// Zero setup: created automatically when the scene has a CandleLightingController.
    /// </summary>
    [DefaultExecutionOrder(-50)] // after the Timeline writes the values, before the controller applies them
    public class RitualLightingDirector : MonoBehaviour
    {
        [Header("Fires going out")]
        [Tooltip("Seconds for every fire to go out.")]
        public float lightsOutTime = 1.5f;

        [Header("Relic red light")]
        public Color relicColor = new Color(1f, 0.07f, 0.03f);
        [Tooltip("Light intensity at full power.")]
        public float relicIntensity = 14f;
        [Tooltip("How far the red light reaches (metres). Large = almost the whole church.")]
        public float relicRange = 40f;
        [Tooltip("Seconds for the red light to rise.")]
        public float relicRiseTime = 3f;
        [Tooltip("Height above the relic where the light sits.")]
        public float relicLightHeight = 0.4f;

        public static RitualLightingDirector Instance { get; private set; }

        CandleLightingController _lights;
        bool _driving;
        float _flame = 1f, _flameSpeed = 1f;

        Light _relicLight;
        float _relicLevel, _relicTarget;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m)
        {
            if (Instance != null) return;
            CandleLightingController lights = FindAnyObjectByType<CandleLightingController>();
            if (lights == null) return;
            var d = lights.gameObject.AddComponent<RitualLightingDirector>();
            d._lights = lights;
        }

        void Awake() { Instance = this; }
        void Start() { HideRelicModel(); }
        void OnDestroy() { if (Instance == this) Instance = null; }

        // ------------------------------------------------------------------ fires

        /// <summary>Every fire goes out (and the candle-out sound plays). From now on this script drives the lights.</summary>
        public void FlamesOut()
        {
            if (_lights == null) _lights = GetComponent<CandleLightingController>();

            if (_lights != null && !_driving)
            {
                _driving = true;
                RitualEventRouter.CandlesScripted = true;      // the Timeline's candle signals no longer fire
                _flame = _lights.flame;
                _flameSpeed = 1f / Mathf.Max(0.05f, lightsOutTime);
                FindAnyObjectByType<RitualEventRouter>()?.ScriptedCandleExtinguish();
            }

            StartCoroutine(PutOutNamedFires());
            Debug.Log("[RitualLightingDirector] All fires out.", this);
        }

        static bool IsFire(string name)
        {
            string n = name.ToLowerInvariant();
            if (n.Contains("candlelighting")) return false;            // the lighting controller itself
            return n.Contains("cfxr fire") || n.Contains("candle_flame") || n.Contains("candleflame") || n.StartsWith("candlelight");
        }

        IEnumerator PutOutNamedFires()
        {
            var lights = new List<(Light l, float i)>();
            var systems = new List<ParticleSystem>();
            var roots = new List<GameObject>();

            foreach (Transform t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
            {
                if (!IsFire(t.name)) continue;
                roots.Add(t.gameObject);
                foreach (Light l in t.GetComponentsInChildren<Light>(false)) lights.Add((l, l.intensity));
                foreach (ParticleSystem p in t.GetComponentsInChildren<ParticleSystem>(false)) systems.Add(p);
            }

            foreach (ParticleSystem p in systems) p.Stop(true, ParticleSystemStopBehavior.StopEmitting);   // stop new flames

            for (float t = 0f; t < lightsOutTime; t += Time.deltaTime)
            {
                float k = 1f - Mathf.SmoothStep(0f, 1f, t / lightsOutTime);
                foreach (var (l, i) in lights) if (l != null) l.intensity = i * k;
                yield return null;
            }

            foreach (var (l, i) in lights) if (l != null) l.enabled = false;
            yield return new WaitForSeconds(1.5f);                      // let the last sparks die out
            foreach (GameObject g in roots) if (g != null) g.SetActive(false);
        }

        // ------------------------------------------------------------------ relic

        /// <summary>The relic floods the place with red light (the model itself stays hidden).</summary>
        public void RelicRed()
        {
            HideRelicModel();
            EnsureRelicLight();
            _relicTarget = 1f;
            Debug.Log("[RitualLightingDirector] Relic red light.", this);
        }

        Transform RelicTransform()
        {
            RelicController rc = FindAnyObjectByType<RelicController>(FindObjectsInactive.Include);
            if (rc != null) return rc.transform;
            RitualEventRouter router = FindAnyObjectByType<RitualEventRouter>();
            return router != null && router.relic != null ? router.relic.transform : null;
        }

        void EnsureRelicLight()
        {
            if (_relicLight != null) return;
            Transform relic = RelicTransform();

            var go = new GameObject("RelicRedLight");
            go.transform.position = (relic != null ? relic.position : transform.position) + Vector3.up * relicLightHeight;
            _relicLight = go.AddComponent<Light>();
            _relicLight.type = LightType.Point;
            _relicLight.color = relicColor;
            _relicLight.range = relicRange;
            _relicLight.intensity = 0f;
            _relicLight.shadows = LightShadows.None;   // the church already has many shadow maps
        }

        // The relic model is hidden: only its light stays (its own light is switched off, ours replaces it).
        bool _relicHidden;
        RelicController _rc;
        void HideRelicModel()
        {
            RelicController rc = _rc != null ? _rc : (_rc = FindAnyObjectByType<RelicController>(FindObjectsInactive.Include));
            if (rc != null)
            {
                rc.maxLightIntensity = 0f;
                if (rc.glowLight != null) rc.glowLight.enabled = false;
                if (rc.renderers != null) foreach (Renderer r in rc.renderers) if (r != null) r.enabled = false;
                foreach (Renderer r in rc.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                _relicHidden = true;
            }
        }

        // ------------------------------------------------------------------ per frame

        void LateUpdate()
        {
            if (_driving && _lights != null)
            {
                _flame = Mathf.MoveTowards(_flame, 0f, _flameSpeed * Time.deltaTime);
                _lights.flame = Smooth(_flame);        // overwrite what the Timeline wrote this frame
                _lights.ritualBlend = 0f;
            }

            // The relic model stays hidden even when the Timeline reveals/animates it.
            if (_relicHidden)
            {
                RelicController rc = _rc;
                if (rc != null)
                {
                    foreach (Renderer r in rc.GetComponentsInChildren<Renderer>(true)) if (r.enabled) r.enabled = false;
                    if (rc.glowLight != null && rc.glowLight.enabled) rc.glowLight.enabled = false;
                }
            }

            if (_relicLight != null)
            {
                _relicLevel = Mathf.MoveTowards(_relicLevel, _relicTarget, Time.deltaTime / Mathf.Max(0.05f, relicRiseTime));
                float k = Smooth(_relicLevel);
                _relicLight.intensity = relicIntensity * k;
                _relicLight.enabled = k > 0.001f;
            }
        }

        static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    }
}
