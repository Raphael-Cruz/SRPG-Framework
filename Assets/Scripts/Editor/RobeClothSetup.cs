using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > Cloth > Setup Robe Cloth on Selected. Select the character (scene object or prefab instance) that has the
/// "Clothes" SkinnedMeshRenderer and it adds a Unity Cloth to it, already set up:
///   - the robe is FIXED above the pelvis (shoulders, chest, sleeves follow the skinning) and gets more freedom the further
///     down it hangs (the hem moves the most), so the legs can no longer open the cloth around the body;
///   - capsule colliders are added on the thighs and shins (children called "RobeCollider", nothing existing is changed)
///     and connected to the Cloth, so the robe does not sink into the legs.
/// Run it again to rebuild: it reuses the Cloth and the colliders it made before. Everything is undoable (Ctrl+Z).
/// Unity Cloth costs a lot with big meshes (this robe has ~19,700 vertices): if it is slow, use a lower-poly copy of the
/// robe for the simulation, or a plugin such as Magica Cloth 2.
/// </summary>
public static class RobeClothSetup
{
    // how far the very bottom of the robe may move away from its skinned position, as a fraction of the pelvis-to-hem length
    const float HemFreedom = 0.30f;
    // robe vertices closer than this fraction of the robe length to the pelvis stay fixed
    const float FixedZone = 0.08f;
    const string ColliderName = "RobeCollider";

    [MenuItem("Tools/Cloth/Setup Robe Cloth on Selected")]
    static void Setup()
    {
        GameObject root = Selection.activeGameObject;
        if (root == null) { Debug.LogWarning("[RobeCloth] Select the character (the object that holds the Clothes mesh) first."); return; }

        SkinnedMeshRenderer smr = FindClothes(root);
        if (smr == null || smr.sharedMesh == null) { Debug.LogWarning("[RobeCloth] No SkinnedMeshRenderer named 'Clothes' under " + root.name + "."); return; }

        Mesh mesh = smr.sharedMesh;
        Transform[] bones = smr.bones;
        Matrix4x4[] bind = mesh.bindposes;
        int hipsIdx = IndexOfBone(bones, "Hips"), headIdx = IndexOfBone(bones, "Head");
        if (hipsIdx < 0 || headIdx < 0 || bind.Length != bones.Length)
        {
            Debug.LogWarning("[RobeCloth] Could not find the Hips and Head bones in the Clothes mesh. Is it skinned to the Mixamo skeleton?");
            return;
        }

        // bone origins in MESH space (the bind pose maps mesh space to bone space)
        Vector3 hips = bind[hipsIdx].inverse.MultiplyPoint3x4(Vector3.zero);
        Vector3 head = bind[headIdx].inverse.MultiplyPoint3x4(Vector3.zero);
        Vector3 up = (head - hips).normalized;

        Vector3[] verts = mesh.vertices;
        float[] h = new float[verts.Length];
        float lowest = 0f;
        for (int i = 0; i < verts.Length; i++)
        {
            h[i] = Vector3.Dot(verts[i] - hips, up);
            if (h[i] < lowest) lowest = h[i];
        }
        float robeLength = -lowest;
        if (robeLength < 0.05f) { Debug.LogWarning("[RobeCloth] The mesh has nothing below the pelvis."); return; }

        Cloth cloth = smr.GetComponent<Cloth>();
        if (cloth == null) cloth = Undo.AddComponent<Cloth>(smr.gameObject);
        else Undo.RecordObject(cloth, "Setup Robe Cloth");

        var coefficients = new ClothSkinningCoefficient[verts.Length];
        int free = 0;
        for (int i = 0; i < verts.Length; i++)
        {
            float t = h[i] < 0f ? Mathf.Clamp01(-h[i] / robeLength) : 0f;       // 0 at the pelvis, 1 at the hem
            float freedom = t <= FixedZone ? 0f : Mathf.Pow((t - FixedZone) / (1f - FixedZone), 1.4f);
            coefficients[i].maxDistance = freedom * HemFreedom * robeLength;
            coefficients[i].collisionSphereDistance = freedom > 0f ? 0.02f * robeLength : 0f;
            if (freedom > 0f) free++;
        }
        cloth.coefficients = coefficients;

        cloth.useGravity = true;
        cloth.stretchingStiffness = 0.9f;
        cloth.bendingStiffness = 0.35f;
        cloth.damping = 0.25f;
        cloth.worldVelocityScale = 0.35f;
        cloth.worldAccelerationScale = 0.6f;
        cloth.friction = 0.4f;
        cloth.collisionMassScale = 0.1f;
        cloth.enableContinuousCollision = true;
        cloth.sleepThreshold = 0.2f;

        cloth.capsuleColliders = BuildLegColliders(bones);

        EditorUtility.SetDirty(cloth);
        Debug.Log("[RobeCloth] Cloth set up on '" + smr.name + "': " + verts.Length + " vertices, " + free + " of them free (the rest follow the skinning), "
                  + cloth.capsuleColliders.Length + " leg colliders. Robe length " + robeLength.ToString("0.00") + " (mesh units)."
                  + (verts.Length > 8000 ? " The mesh is heavy for Unity Cloth: check the frame time, and see the note at the top of RobeClothSetup.cs." : ""), smr);
    }

    // ------------------------------------------------------------------ colliders

    static CapsuleCollider[] BuildLegColliders(Transform[] bones)
    {
        var list = new List<CapsuleCollider>();
        AddLeg(list, bones, "LeftUpLeg", "LeftLeg", 0.22f);
        AddLeg(list, bones, "LeftLeg", "LeftFoot", 0.17f);
        AddLeg(list, bones, "RightUpLeg", "RightLeg", 0.22f);
        AddLeg(list, bones, "RightLeg", "RightFoot", 0.17f);
        return list.ToArray();
    }

    static void AddLeg(List<CapsuleCollider> list, Transform[] bones, string boneName, string childName, float radiusPerLength)
    {
        Transform bone = FindBone(bones, boneName), child = FindBone(bones, childName);
        if (bone == null || child == null) return;

        Transform holder = bone.Find(ColliderName);
        if (holder == null)
        {
            var go = new GameObject(ColliderName);
            Undo.RegisterCreatedObjectUndo(go, "Setup Robe Cloth");
            go.transform.SetParent(bone, false);
            holder = go.transform;
        }
        CapsuleCollider cap = holder.GetComponent<CapsuleCollider>();
        if (cap == null) cap = Undo.AddComponent<CapsuleCollider>(holder.gameObject);

        Vector3 d = bone.InverseTransformPoint(child.position);   // the bone's axis, in the bone's own units
        float length = d.magnitude;
        int axis = 0;
        if (Mathf.Abs(d.y) > Mathf.Abs(d[axis])) axis = 1;
        if (Mathf.Abs(d.z) > Mathf.Abs(d[axis])) axis = 2;

        cap.direction = axis;
        cap.center = d * 0.5f;
        cap.radius = length * radiusPerLength;
        cap.height = length + 2f * cap.radius;
        cap.isTrigger = true;           // only the Cloth uses it: it must not push the character around
        list.Add(cap);
    }

    // ------------------------------------------------------------------ helpers

    static SkinnedMeshRenderer FindClothes(GameObject root)
    {
        foreach (SkinnedMeshRenderer s in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (s.name.ToLowerInvariant().Contains("clothes")) return s;
        return null;
    }

    static int IndexOfBone(Transform[] bones, string endsWith)
    {
        for (int i = 0; i < bones.Length; i++)
            if (bones[i] != null && bones[i].name.EndsWith(endsWith)) return i;
        return -1;
    }

    static Transform FindBone(Transform[] bones, string endsWith)
    {
        int i = IndexOfBone(bones, endsWith);
        return i >= 0 ? bones[i] : null;
    }
}
