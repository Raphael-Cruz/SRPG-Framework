using System.Collections.Generic;
using UnityEngine;

namespace Title
{
    /// <summary>
    /// The scene's own lighting values from before "Press Start - Cinematic Lighting" changed them. The tool reads this
    /// to start from the original values every time (so running it again never stacks its changes), and you can read
    /// them here to put something back by hand.
    /// </summary>
    public class TitleLightingRecord : MonoBehaviour
    {
        public bool valid;
        public float ambientIntensity = 1f;
        public float reflectionIntensity = 1f;
        public bool fog;
        public FogMode fogMode;
        public float fogDensity;
        public Color fogColor;
        public List<Light> lights = new List<Light>();
        public List<float> intensities = new List<float>();

        public void CopyFrom(TitleLightingRecord o)
        {
            ambientIntensity = o.ambientIntensity; reflectionIntensity = o.reflectionIntensity;
            fog = o.fog; fogMode = o.fogMode; fogDensity = o.fogDensity; fogColor = o.fogColor;
            lights = new List<Light>(o.lights); intensities = new List<float>(o.intensities);
        }
    }
}
