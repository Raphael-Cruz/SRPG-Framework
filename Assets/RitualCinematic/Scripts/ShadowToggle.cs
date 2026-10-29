using UnityEngine;
using UnityEngine.Rendering;

namespace Ritual
{
    /// <summary>
    /// Switches every mesh under this object between "seen" (a black silhouette) and "shadow only".
    /// "visible" is animated by Timeline: 1 = silhouette visible, 0 = only the cast shadow remains.
    /// Particle renderers are left alone so sparks stay visible.
    /// </summary>
    [ExecuteAlways]
    public class ShadowToggle : MonoBehaviour
    {
        [Range(0f, 1f)] public float visible = 1f;

        int _last = -1;

        void LateUpdate()
        {
            int v = visible > 0.5f ? 1 : 0;
            if (v == _last) return;
            _last = v;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                r.shadowCastingMode = v == 1 ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
            }
        }

        void OnEnable() { _last = -1; }
    }
}
