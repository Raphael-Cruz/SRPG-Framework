using UnityEngine;
using UnityEngine.Events;

namespace Ritual
{
    /// <summary>
    /// Target of the Timeline SignalReceiver. One public method per signal; each raises a
    /// UnityEvent so any object can listen, and a few defaults are wired to exposed references.
    /// Nothing here knows about a specific scene.
    /// </summary>
    public class RitualEventRouter : MonoBehaviour
    {
        public GameObject relic;
        public RelicController relicController;

        public UnityEvent onFootstep, onCongregationReaction, onRelicReveal, onRelicActivate,
            onCandleExtinguish, onRelicGlow, onCandleReignite, onCongregationBow, onRitualChant, onFadeToBlack;

        public bool logEvents;
        int _step;
        public int StepCount => _step;

        void Log(string n) { if (logEvents) Debug.Log("[Ritual] " + n + " @" + Time.time.ToString("F2")); }

        // Set when the walker lines up with the cultists: his Timeline footsteps no longer sound.
        public static bool FootstepsMuted;
        // Set when the candles are driven by the script (RitualLightingDirector): the Timeline's own candle
        // signals are then ignored, and only the script triggers them (with their sounds) at its own moments.
        public static bool CandlesScripted;
        void OnEnable() { FootstepsMuted = false; CandlesScripted = false; }

        public void Footstep() { if (FootstepsMuted) return; _step++; Log("Footstep " + _step); onFootstep.Invoke(); }
        public void CongregationReaction() { Log(nameof(CongregationReaction)); onCongregationReaction.Invoke(); }
        public void RelicReveal() { Log(nameof(RelicReveal)); if (relic) relic.SetActive(true); onRelicReveal.Invoke(); }
        public void RelicActivate() { Log(nameof(RelicActivate)); onRelicActivate.Invoke(); }
        public void CandleExtinguish() { if (CandlesScripted) return; ScriptedCandleExtinguish(); }
        public void ScriptedCandleExtinguish() { Log(nameof(CandleExtinguish)); onCandleExtinguish.Invoke(); }
        public void RelicGlow() { Log(nameof(RelicGlow)); onRelicGlow.Invoke(); }
        public void CandleReignite() { if (CandlesScripted) return; ScriptedCandleReignite(); }
        public void ScriptedCandleReignite() { Log(nameof(CandleReignite)); onCandleReignite.Invoke(); }
        public void CongregationBow() { Log(nameof(CongregationBow)); onCongregationBow.Invoke(); }
        public void RitualChant() { Log(nameof(RitualChant)); onRitualChant.Invoke(); }
        public void FadeToBlack() { Log(nameof(FadeToBlack)); onFadeToBlack.Invoke(); }
    }
}
