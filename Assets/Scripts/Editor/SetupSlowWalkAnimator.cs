using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Menu: Tools > Setup Slow_Walking animator. Fixes the player's Animator (Assets/Art/3D assets/3D Models/Ivar_World/
// Ivar.controller) for the cutscene walk: adds the Bool parameter "SlowWalk", gives the Any State -> Slow_Walking
// transition the condition SlowWalk = true (no exit time, "Can Transition To Self" OFF, so the animation no longer
// restarts every frame), and adds the way out: Slow_Walking -> default state when SlowWalk = false.
// It changes only that controller. Safe to run twice. Afterwards this file can be deleted.
public static class SetupSlowWalkAnimator
{
    const string Path = "Assets/Art/3D assets/3D Models/Ivar_World/Ivar.controller";
    const string Param = "SlowWalk", StateName = "Slow_Walking";

    [MenuItem("Tools/Setup Slow_Walking animator")]
    static void Run()
    {
        var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(Path);
        if (c == null) { Debug.LogWarning("[SlowWalk] Controller not found: " + Path); return; }
        Undo.RecordObject(c, "Setup Slow_Walking");

        bool has = false;
        foreach (var p in c.parameters) if (p.name == Param) has = true;
        if (!has) c.AddParameter(Param, AnimatorControllerParameterType.Bool);

        var sm = c.layers[0].stateMachine;
        AnimatorState slow = null;
        foreach (var s in sm.states) if (s.state.name == StateName) slow = s.state;
        if (slow == null) { Debug.LogWarning("[SlowWalk] No state named " + StateName + " in layer 0."); return; }

        int fixedAny = 0;
        foreach (var t in sm.anyStateTransitions)
        {
            if (t.destinationState != slow) continue;
            t.conditions = new AnimatorCondition[0];
            t.AddCondition(AnimatorConditionMode.If, 0f, Param);
            t.hasExitTime = false; t.canTransitionToSelf = false; t.duration = 0.2f;
            fixedAny++;
        }
        if (fixedAny == 0)
        {
            var t = sm.AddAnyStateTransition(slow);
            t.AddCondition(AnimatorConditionMode.If, 0f, Param);
            t.hasExitTime = false; t.canTransitionToSelf = false; t.duration = 0.2f;
        }

        // The way out: Slow_Walking -> Breathing Idle when SlowWalk = false.
        AnimatorState idle = null;
        foreach (var s in sm.states) if (s.state.name.ToLowerInvariant().Contains("breathing idle")) idle = s.state;
        if (idle == null) { Debug.LogWarning("[SlowWalk] No state named 'Breathing Idle' in layer 0; using the default state."); idle = sm.defaultState; }
        if (idle != null && idle != slow)
        {
            bool ok = false;
            foreach (var t in slow.transitions)
                if (t.conditions.Length > 0 && t.conditions[0].parameter == Param && t.destinationState == idle) ok = true;
            if (!ok)
            {
                // an exit made by an earlier run of this menu, going somewhere else, is replaced
                foreach (var t in slow.transitions)
                    if (t.conditions.Length > 0 && t.conditions[0].parameter == Param) slow.RemoveTransition(t);
                var nt = slow.AddTransition(idle);
                nt.AddCondition(AnimatorConditionMode.IfNot, 0f, Param);
                nt.hasExitTime = false; nt.duration = 0.25f;
            }
        }


        EditorUtility.SetDirty(c);
        AssetDatabase.SaveAssets();
        Debug.Log("[SlowWalk] Done. Parameter '" + Param + "', Any State -> " + StateName + " fixed (" + fixedAny + "), exit to '" 
            + (idle != null ? idle.name : "?") + "'.");
    }
}
