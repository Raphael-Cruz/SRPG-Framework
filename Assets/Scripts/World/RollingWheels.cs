using UnityEngine;

/// <summary>
/// Turns the wheels of a cart by the distance each one really travels, forwards or backwards, whoever moves the cart.
/// In a bend the outer wheel turns more than the inner one; tipping the cart on its axle does not turn them.
/// The cart's local Z is the axle. Runs after the script that moves the cart.
/// </summary>
[DefaultExecutionOrder(100)]
public class RollingWheels : MonoBehaviour
{
    public Transform[] wheels;
    [Tooltip("Wheel radius in the cart's own scale.")]
    public float radius = 0.355f;

    Vector3[] _last;
    float[] _turn;

    void OnEnable() { _last = null; }

    void LateUpdate()
    {
        if (wheels == null) return;
        if (_turn == null || _turn.Length != wheels.Length) { _turn = new float[wheels.Length]; _last = null; }
        bool first = _last == null;
        if (first) _last = new Vector3[wheels.Length];

        Vector3 axle = transform.forward, ahead = Vector3.Cross(axle, Vector3.up).normalized;
        float tipped = Vector3.SignedAngle(Vector3.ProjectOnPlane(transform.right, Vector3.up), transform.right, axle);
        float r = Mathf.Max(0.01f, radius * Mathf.Abs(transform.lossyScale.y));
        for (int i = 0; i < wheels.Length; i++)
        {
            if (wheels[i] == null) continue;
            Vector3 at = wheels[i].position, moved = at - _last[i];
            _last[i] = at;
            if (!first && moved.sqrMagnitude < 1f)   // further than that in one frame: it was moved, it did not roll
                _turn[i] = Mathf.Repeat(_turn[i] + Vector3.Dot(moved, ahead) / r * Mathf.Rad2Deg, 360f);
            wheels[i].localRotation = Quaternion.AngleAxis(_turn[i] - tipped, Vector3.forward);
        }
    }
}
