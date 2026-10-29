using UnityEngine;

// Added at runtime to the combat camera. Shakes it with smooth noise and
// puts it back exactly where it was. Uses unscaled time so it also works
// during slow motion.
public class CameraShake : MonoBehaviour
{
    private Vector3 basePosition;
    private bool shaking;
    private float amplitude;
    private float duration;
    private float frequency;
    private float timeLeft;
    private float seed;

    public void Shake(float amp, float time, float freq)
    {
        if (amp <= 0f || time <= 0f) return;

        // A new shake only replaces the current one if it is stronger.
        float currentStrength = shaking ? amplitude * Mathf.Clamp01(timeLeft / duration) : 0f;
        if (amp < currentStrength) return;

        if (!shaking)
            basePosition = transform.localPosition;

        shaking = true;
        amplitude = amp;
        duration = time;
        timeLeft = time;
        frequency = freq;
        seed = Random.value * 100f;
    }

    private void LateUpdate()
    {
        if (!shaking) return;

        timeLeft -= Time.unscaledDeltaTime;

        if (timeLeft <= 0f)
        {
            transform.localPosition = basePosition;
            shaking = false;
            return;
        }

        float fade = Mathf.Clamp01(timeLeft / duration);
        fade *= fade; // strong at first, settles smoothly

        float t = Time.unscaledTime * frequency;
        Vector3 offset = new Vector3(Noise(t, seed), Noise(t, seed + 17f), 0f) * (amplitude * fade);

        // Shake in the camera's own screen plane.
        transform.localPosition = basePosition + transform.localRotation * offset;
    }

    private static float Noise(float t, float offset)
    {
        return (Mathf.PerlinNoise(t, offset) - 0.5f) * 2f;
    }

    private void OnDisable()
    {
        if (shaking)
        {
            transform.localPosition = basePosition;
            shaking = false;
        }
    }
}
