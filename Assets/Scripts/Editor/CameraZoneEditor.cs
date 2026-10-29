using UnityEditor;
using UnityEngine;

// Scene view handles of a CameraZone:
//  - the GREEN and RED entry points (when Use Entry Sides is on),
//  - for every view in Third Person mode: a handle for the CAMERA behind the player and one for the point it
//    LOOKS AT. Drag them in the Scene and Distance / Height / Lateral / Look At Height are updated for you.
// The third person preview stands in for the player at the view's point (green point, red point, or the zone
// center) facing the front of the zone object.
[CustomEditor(typeof(CameraZone))]
public class CameraZoneEditor : Editor
{
    private static readonly Color Green = new Color(0.2f, 1f, 0.3f);
    private static readonly Color Red = new Color(1f, 0.25f, 0.25f);
    private const int ThirdPersonMode = 2; // CameraZone.ZoneMode.ThirdPerson

    private void OnSceneGUI()
    {
        CameraZone zone = (CameraZone)target;
        BoxCollider box = zone.GetComponent<BoxCollider>();

        SerializedObject so = new SerializedObject(zone);
        so.Update();

        bool entrySides = so.FindProperty("useEntrySides").boolValue;

        Vector3 center = zone.transform.TransformPoint(box != null ? box.center : Vector3.zero);
        Vector3 greenStand = entrySides ? zone.GreenWorld : center;

        if (entrySides)
        {
            DrawPointHandle(zone, so.FindProperty("greenPoint"), Green, "Green");
            DrawPointHandle(zone, so.FindProperty("redPoint"), Red, "Red");
        }

        // Third person camera handles for the default view and (if used) the red one.
        DrawThirdPerson(zone, so, "mode", "thirdPerson", greenStand, entrySides ? Green : new Color(0.2f, 0.6f, 1f));

        if (entrySides)
            DrawThirdPerson(zone, so, "redSide.mode", "redSide.thirdPerson", zone.RedWorld, Red);

        so.ApplyModifiedProperties();
    }

    private static void DrawPointHandle(CameraZone zone, SerializedProperty point, Color color, string label)
    {
        Transform t = zone.transform;
        Vector3 world = t.TransformPoint(point.vector3Value);

        Handles.color = color;
        Handles.Label(world + Vector3.up * 0.5f, label);

        EditorGUI.BeginChangeCheck();
        Vector3 moved = Handles.PositionHandle(world, Tools.pivotRotation == PivotRotation.Local ? t.rotation : Quaternion.identity);

        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(zone, "Move camera zone point");
            point.vector3Value = t.InverseTransformPoint(moved);
        }
    }

    // The camera behind the player and the point it looks at, as draggable handles.
    private static void DrawThirdPerson(CameraZone zone, SerializedObject so, string modePath, string settingsPath,
                                        Vector3 stand, Color color)
    {
        SerializedProperty mode = so.FindProperty(modePath);
        if (mode == null || mode.enumValueIndex != ThirdPersonMode) return;

        SerializedProperty distance = so.FindProperty(settingsPath + ".distance");
        SerializedProperty height = so.FindProperty(settingsPath + ".height");
        SerializedProperty lateral = so.FindProperty(settingsPath + ".lateral");
        SerializedProperty lookAt = so.FindProperty(settingsPath + ".lookAtHeight");
        if (distance == null || height == null || lateral == null || lookAt == null) return;

        // The stand-in player faces the front of the zone object (its Y rotation).
        Quaternion facing = Quaternion.Euler(0f, zone.transform.eulerAngles.y, 0f);

        Handles.color = color;

        // Player marker.
        Handles.DrawWireDisc(stand, Vector3.up, 0.35f);
        Handles.DrawLine(stand, stand + facing * Vector3.forward * 0.8f);

        // --- Camera handle
        Vector3 camWorld = stand + facing * new Vector3(lateral.floatValue, height.floatValue, -distance.floatValue);
        Handles.Label(camWorld + Vector3.up * 0.4f, "Camera behind the player");

        EditorGUI.BeginChangeCheck();
        Vector3 movedCam = Handles.PositionHandle(camWorld, facing);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(zone, "Move third person camera");
            Vector3 local = Quaternion.Inverse(facing) * (movedCam - stand);
            lateral.floatValue = local.x;
            height.floatValue = local.y;
            distance.floatValue = -local.z; // negative = the camera in FRONT of the player, looking back at him
        }

        // --- Look-at handle (only its height changes)
        Vector3 lookWorld = stand + Vector3.up * lookAt.floatValue;
        Handles.Label(lookWorld + Vector3.right * 0.3f, "Look at");

        EditorGUI.BeginChangeCheck();
        Vector3 movedLook = Handles.Slider(lookWorld, Vector3.up, HandleUtility.GetHandleSize(lookWorld) * 0.12f, Handles.SphereHandleCap, 0f);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(zone, "Move third person look-at");
            lookAt.floatValue = Mathf.Max(0f, movedLook.y - stand.y);
        }

        Handles.DrawDottedLine(camWorld, lookWorld, 4f);
    }
}
