// Worker animations for Jernborough's background workers (2026-12-21).
// "LiftingBox": legs/hips/spine of Animations/Standing.fbx (kneel -> stand), arms of CarryingBox-Idle.fbx, ending
// exactly on the carrying pose. Written as a separate .anim; the user's FBX files are only read.
// The controller holds every state WorkerRoutine asks for by name.
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

public static class WorkerAnimBuilder
{
    const string Src = "Assets/Animation/Animations/";
    const string LiftPath = Src + "LiftingBox.anim", StandPath = Src + "CarryingStand.anim";
    // the user's own carrying walk, made on Male_Worker02's rig (2026-12-24): the loaders' arms come from here
    const string CarryFbx = "Assets/Art/3D assets/3D Models/NPCS/Industrial_District/Male_Worker02/Walking_Carrying.fbx";
    public const string ControllerPath = "Assets/Prefabs/NPC/Jernborough/JB_WorkerRoutine.controller";

    static AnimationClip Clip(string file)
    {
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(file.StartsWith("Assets/") ? file : Src + file)) if (o is AnimationClip c && !c.name.StartsWith("__")) return c;
        return null;
    }

    static bool IsArm(string p) { return p.Contains("Arm ") || p.Contains("Forearm") || p.Contains("Hand") || p.Contains("Shoulder"); }

    static void SetSmooth(AnimationClip clip, EditorCurveBinding b, List<Keyframe> k)
    {
        var cur = new AnimationCurve(k.ToArray());
        for (int i = 0; i < cur.length; i++) cur.SmoothTangents(i, 0f);
        AnimationUtility.SetEditorCurve(clip, b, cur);
    }

    // Arms: start from the carrying pose and search the arm muscles until the hands follow a path from the box on the
    // ground up to the carrying height. Solved on JB_Worker2 (humanoid, so it fits the others too).
    static void SolveArms(AnimationClip clip, Dictionary<string, AnimationCurve> carry, float len, float hold)
    {
        var go = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/NPC/Jernborough/JB_Worker2.prefab"));
        try
        {
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var an = go.GetComponentInChildren<Animator>(); an.applyRootMotion = false;
            string[] names = HumanTrait.MuscleName;
            var keys = new Dictionary<string, List<Keyframe>>();
            string[] free = { "Arm Down-Up", "Arm Front-Back", "Arm Twist In-Out", "Forearm Stretch" };
            Transform[] hand = { an.GetBoneTransform(HumanBodyBones.LeftHand), an.GetBoneTransform(HumanBodyBones.RightHand) };
            string[] side = { "Left ", "Right " };
            var off = new float[2, 4];
            using (var h = new HumanPoseHandler(an.avatar, an.transform))
            {
                var pose = new HumanPose();
                // the carrying hands, as the end of the path
                Sample(an, Clip(CarryFbx), 0f);
                Vector3[] end = { hand[0].position, hand[1].position };
                const int steps = 10;
                for (int n = steps; n >= 0; n--)
                {
                    float t = len * n / steps, u = Mathf.Clamp01((t - hold) / (len - hold)), w = Mathf.SmoothStep(0f, 1f, u / 0.95f);
                    Sample(an, clip, t);
                    h.GetHumanPose(ref pose);
                    for (int m = 0; m < names.Length; m++) if (IsArm(names[m]) && carry.TryGetValue(names[m], out AnimationCurve c)) pose.muscles[m] = c.Evaluate(0f);
                    for (int s = 0; s < 2; s++)
                    {
                        Vector3 target = Vector3.Lerp(new Vector3(s == 0 ? -0.33f : 0.33f, 0.36f, 0.5f), end[s], w);
                        target.z = Mathf.Max(target.z, Mathf.Lerp(0.5f, end[s].z, Mathf.InverseLerp(0.6f, 1f, w)));   // clear of the knee
                        var id = new int[4]; var baseV = new float[4];
                        for (int j = 0; j < 4; j++) { id[j] = System.Array.IndexOf(names, side[s] + free[j]); baseV[j] = pose.muscles[id[j]]; pose.muscles[id[j]] = baseV[j] + off[s, j]; }
                        float Cost()
                        {
                            h.SetHumanPose(ref pose);
                            float reg = 0f; for (int j = 0; j < 4; j++) { float d = pose.muscles[id[j]] - baseV[j]; reg += d * d; }
                            return (hand[s].position - target).sqrMagnitude + reg * 0.002f;
                        }
                        float best = Cost();
                        for (float st = 0.2f; st > 0.004f; st *= 0.6f)
                            for (int it = 0; it < 6; it++)
                                for (int j = 0; j < 4; j++)
                                    foreach (float sg in new[] { 1f, -1f })
                                    {
                                        float old = pose.muscles[id[j]];
                                        pose.muscles[id[j]] = Mathf.Clamp(old + sg * st, -1.1f, 1.1f);
                                        float cst = Cost();
                                        if (cst < best) best = cst; else pose.muscles[id[j]] = old;
                                    }
                        for (int j = 0; j < 4; j++) off[s, j] = pose.muscles[id[j]] - baseV[j];
                    }
                    for (int m = 0; m < names.Length; m++)
                        if (IsArm(names[m]) && carry.ContainsKey(names[m])) { if (!keys.ContainsKey(names[m])) keys[names[m]] = new List<Keyframe>(); keys[names[m]].Insert(0, new Keyframe(t, pose.muscles[m])); }
                }
            }
            foreach (var kv in keys) SetSmooth(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), kv.Key), kv.Value);
        }
        finally { Object.DestroyImmediate(go); }
    }

    static void Sample(Animator an, AnimationClip c, float t)
    {
        var g = PlayableGraph.Create();
        var p = AnimationClipPlayable.Create(g, c);
        an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        AnimationPlayableOutput.Create(g, "o", an).SetSourcePlayable(p);
        p.SetTime(t); g.Evaluate(0.0001f); g.Destroy();
        an.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
    }

    // ---------------------------------------------------------------- reference pose of the FBX rigs

    /// <summary>These clips came with a reference pose that is not a T-pose (legs leaning forward), so every character
    /// that plays them gets bent legs. Straightens legs and arms in the import settings; the FBX itself is not changed.</summary>
    public static string FixTPose(string file)
    {
        string path = Src + file;
        var imp = (ModelImporter)AssetImporter.GetAtPath(path);
        HumanDescription hd = imp.humanDescription;
        if (hd.skeleton == null || hd.skeleton.Length == 0) return file + ": no skeleton in the import settings";
        var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
        try
        {
            var bone = new Dictionary<string, Transform>();
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) if (!bone.ContainsKey(t.name)) bone[t.name] = t;
            foreach (SkeletonBone b in hd.skeleton) if (bone.TryGetValue(b.name, out Transform t)) { t.localPosition = b.position; t.localRotation = b.rotation; t.localScale = b.scale; }
            var map = new Dictionary<string, Transform>();
            foreach (HumanBone h in hd.human) if (bone.TryGetValue(h.boneName, out Transform t)) map[h.humanName] = t;
            Vector3 right = (map["RightUpperLeg"].position - map["LeftUpperLeg"].position).normalized, up = Vector3.up;
            float worst = 0f;
            void Aim(string a, string b, Vector3 dir, string keep)
            {
                if (!map.TryGetValue(a, out Transform ta) || !map.TryGetValue(b, out Transform tb)) return;
                Quaternion k = keep != null && map.ContainsKey(keep) ? map[keep].rotation : Quaternion.identity;
                Vector3 now = (tb.position - ta.position).normalized;
                worst = Mathf.Max(worst, Vector3.Angle(now, dir));
                ta.rotation = Quaternion.FromToRotation(now, dir) * ta.rotation;
                if (keep != null && map.ContainsKey(keep)) map[keep].rotation = k;
            }
            foreach (string s in new[] { "Left", "Right" })
            {
                Vector3 o = s == "Left" ? -right : right;
                Aim(s + "UpperLeg", s + "LowerLeg", -up, s + "Foot");
                Aim(s + "LowerLeg", s + "Foot", -up, s + "Foot");
                Aim(s + "UpperArm", s + "LowerArm", o, null);
                Aim(s + "LowerArm", s + "Hand", o, null);
            }
            for (int i = 0; i < hd.skeleton.Length; i++) if (bone.TryGetValue(hd.skeleton[i].name, out Transform t)) hd.skeleton[i].rotation = t.localRotation;
            imp.humanDescription = hd;
            imp.SaveAndReimport();
            return file + ": corrected, worst limb was " + worst.ToString("F1") + " deg off";
        }
        finally { Object.DestroyImmediate(go); }
    }

    /// <summary>The same clips also came with twisted feet in the reference pose (one foot turned over 100 degrees and
    /// pointing down), so whoever plays them walks with that foot sideways. Feet and toes get the direction they have in
    /// the workers' own reference pose. Import settings only; the FBX itself is not changed.</summary>
    public static string FixFeet(string file)
    {
        string path = Src + file;
        var imp = (ModelImporter)AssetImporter.GetAtPath(path);
        HumanDescription hd = imp.humanDescription;
        var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
        var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/NPC/Jernborough/JB_Worker2.prefab"));
        try
        {
            Dictionary<string, Transform> Pose(GameObject g, HumanDescription d)
            {
                var bone = new Dictionary<string, Transform>();
                foreach (Transform t in g.GetComponentsInChildren<Transform>(true)) if (!bone.ContainsKey(t.name)) bone[t.name] = t;
                foreach (SkeletonBone b in d.skeleton) if (bone.TryGetValue(b.name, out Transform t) && t != g.transform) { t.localPosition = b.position; t.localRotation = b.rotation; }
                var map = new Dictionary<string, Transform>();
                foreach (HumanBone h in d.human) if (bone.TryGetValue(h.boneName, out Transform t)) map[h.humanName] = t;
                return map;
            }
            Quaternion Body(Dictionary<string, Transform> m)
            {
                Vector3 r = m["RightUpperLeg"].position - m["LeftUpperLeg"].position; r.y = 0f;
                return Quaternion.LookRotation(Vector3.Cross(r, Vector3.up), Vector3.up);
            }
            Dictionary<string, Transform> to = Pose(go, hd), from = Pose(model, model.GetComponentInChildren<Animator>().avatar.humanDescription);
            Quaternion turn = Body(to) * Quaternion.Inverse(Body(from));
            string log = file + ":";
            foreach (string n in new[] { "LeftFoot", "RightFoot", "LeftToes", "RightToes" })
            {
                if (!to.ContainsKey(n) || !from.ContainsKey(n)) continue;
                Quaternion want = turn * from[n].rotation;
                log += " " + n + " " + Quaternion.Angle(to[n].rotation, want).ToString("F0");
                to[n].rotation = want;
            }
            var bones = new Dictionary<string, Transform>();
            foreach (Transform t in to.Values) bones[t.name] = t;
            for (int i = 0; i < hd.skeleton.Length; i++) if (bones.TryGetValue(hd.skeleton[i].name, out Transform t) && (t == to["LeftFoot"] || t == to["RightFoot"] || t == to["LeftToes"] || t == to["RightToes"])) hd.skeleton[i].rotation = t.localRotation;
            imp.humanDescription = hd;
            imp.SaveAndReimport();
            return log + " deg corrected";
        }
        finally { Object.DestroyImmediate(go); Object.DestroyImmediate(model); }
    }

    [MenuItem("Tools/SRPG/Jernborough v2/Enrichment/0. Worker Animations (lift + controller)")]
    public static void BuildMenu() { Debug.Log(Build()); }

    public static string Build()
    {
        AnimationClip stand = Clip("Standing.fbx"), carry = Clip("CarryingBox-Idle.fbx");
        AnimationClip walk = Clip(CarryFbx);
        if (stand == null || carry == null || walk == null) return "clips missing";
        const float len = 2.1f, hold = 0.3f, srcEnd = 1.65f;
        var carryCurves = new Dictionary<string, AnimationCurve>();
        foreach (var b in AnimationUtility.GetCurveBindings(walk)) carryCurves[b.propertyName] = AnimationUtility.GetEditorCurve(walk, b);

        // standing with the box: body and legs of CarryingBox-Idle, arms of the carrying walk (still)
        var still = AssetDatabase.LoadAssetAtPath<AnimationClip>(StandPath);
        bool newStill = still == null;
        if (newStill) still = new AnimationClip(); else still.ClearCurves();
        still.frameRate = 30;
        foreach (var b in AnimationUtility.GetCurveBindings(carry))
        {
            AnimationCurve c = AnimationUtility.GetEditorCurve(carry, b);
            if (IsArm(b.propertyName) && carryCurves.TryGetValue(b.propertyName, out AnimationCurve w)) c = AnimationCurve.Constant(0f, carry.length, w.Evaluate(0f));
            AnimationUtility.SetEditorCurve(still, b, c);
        }
        AnimationClipSettings ss = AnimationUtility.GetAnimationClipSettings(carry); ss.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(still, ss);
        if (newStill) AssetDatabase.CreateAsset(still, StandPath); else EditorUtility.SetDirty(still);

        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(LiftPath);
        bool isNew = clip == null;
        if (isNew) clip = new AnimationClip(); else clip.ClearCurves();
        clip.frameRate = 30;
        // body, legs and spine straight from Standing (its feet stay planted); arms solved below
        int frames = Mathf.RoundToInt(len * 30);
        foreach (var b in AnimationUtility.GetCurveBindings(stand))
        {
            string p = b.propertyName;
            if (IsArm(p)) continue;
            AnimationCurve s = AnimationUtility.GetEditorCurve(stand, b);
            var k = new List<Keyframe>();
            for (int f = 0; f <= frames; f++) { float t = f / 30f; k.Add(new Keyframe(t, s.Evaluate(Mathf.Clamp01((t - hold) / (len - hold)) * srcEnd))); }
            SetSmooth(clip, b, k);
        }
        SolveArms(clip, carryCurves, len, hold);
        var set = AnimationUtility.GetAnimationClipSettings(carry);
        set.loopTime = false; set.startTime = 0f; set.stopTime = len;
        AnimationUtility.SetAnimationClipSettings(clip, set);
        if (isNew) AssetDatabase.CreateAsset(clip, LiftPath); else EditorUtility.SetDirty(clip);

        var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (ac == null) ac = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        AnimatorStateMachine sm = ac.layers[0].stateMachine;
        void State(string n, Motion m, float speed)
        {
            AnimatorState st = null;
            foreach (var x in sm.states) if (x.state.name == n) st = x.state;
            if (st == null) st = sm.AddState(n);
            st.motion = m; st.speed = speed; st.writeDefaultValues = true;
            if (n == "Idle") sm.defaultState = st;
        }
        State("Idle", AssetDatabase.LoadAssetAtPath<AnimationClip>(Src + "Idle/Idle.anim"), 1f);
        State("Walk", AssetDatabase.LoadAssetAtPath<AnimationClip>(Src + "Locomotion/walk_fwd.anim"), 0.8f);
        State("CarryIdle", still, 1f);
        State("CarryWalk", walk, 1f);
        State("CartIdle", carry, 1f);
        State("CartWalk", Clip("CarryingBox-Walking.fbx"), 1f);
        State("Lift", clip, 1f);
        State("PutDown", clip, -1f);
        State("StandUp", stand, srcEnd / (len - hold));      // empty hands: the inspector, a loader after putting the box down
        State("Kneel", stand, -srcEnd / (len - hold));
        State("Push", Clip("pushing-loop.fbx"), 1f);
        State("PushHold", Clip("pushing-loop.fbx"), 0f);
        State("PushHeavy", Clip("pushing-heavy.fbx"), 1f);
        EditorUtility.SetDirty(ac);
        AssetDatabase.SaveAssets();
        return "lift " + clip.length.ToString("F2") + " s, human " + clip.isHumanMotion + "; controller states " + sm.states.Length;
    }
}
