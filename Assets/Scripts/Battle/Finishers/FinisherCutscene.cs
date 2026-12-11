using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// The Execute of the Finishing Blow as a mini cutscene (when the attacker has a FinisherData for it):
///  1. cinema bars, the battle UI goes away, every other unit the camera sees fades out;
///  2. the camera flies off the battle view along a curve (it rises, swings round, dips in with a little roll) to a
///     side shot of the two - meanwhile the attacker steps back to the distance the paired clips need and the victim
///     gets up off its knees;
///  3. both clips play together: the first blow (impact, shake, a short freeze), the killing blow (the damage, blood
///     spraying from the throat, slow motion, a red flash, the camera pushes in), the body drops;
///  4. the camera flies back to exactly where it was, the attacker walks back to its tile, the bars go, the others
///     fade back in. The victim's death then runs as usual (blood pool, fade) holding the last pose of its clip.
/// Look of the bars / flash = prefab Resources/UI/Battle/FinisherCinema (children Top, Bottom, Flash, Vignette).
/// </summary>
public static class FinisherCutscene
{
    public const string CinemaResource = "UI/Battle/FinisherCinema";

    public static bool Playing { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Playing = false; }

    /// <summary>The finishing move 'attacker' plays on 'victim', or null (no finisher / not next to each other).</summary>
    public static FinisherData For(Unit attacker, Unit victim)
    {
        if (attacker == null || victim == null || attacker.Data == null) return null;
        var list = attacker.Data.Finishers;
        if (list == null || list.Length == 0) return null;
        if (attacker.CurrentTile == null || victim.CurrentTile == null) return null;
        int dist = Mathf.Abs(attacker.CurrentTile.X - victim.CurrentTile.X) + Mathf.Abs(attacker.CurrentTile.Y - victim.CurrentTile.Y);
        if (dist < 1) return null;
        if (Mathf.Abs(attacker.transform.position.y - victim.transform.position.y) > 0.35f) return null;   // a step / cliff between them
        Animator aa = attacker.GetComponentInChildren<Animator>(), va = victim.GetComponentInChildren<Animator>();
        if (aa == null || va == null || !aa.isHuman || !va.isHuman) return null;
        var ok = new List<FinisherData>();
        foreach (var f in list) if (f != null && f.attackerClip != null && dist <= Mathf.Max(1, f.maxTiles)) ok.Add(f);   // no victim clip: it dies its own death
        return ok.Count == 0 ? null : ok[UnityEngine.Random.Range(0, ok.Count)];
    }

    // ------------------------------------------------------------------ one actor (its own playable graph)

    class Actor
    {
        public Unit unit; public Animator anim; public PlayableGraph graph; public AnimationPlayableOutput output;
        public AnimationMixerPlayable mixer; public AnimationClipPlayable step, main, idle, ret, main2; bool rootMotion;
        float c2At, c2From, b2; bool on2;                                     // a combo: the second clip (input 4)

        public Actor(Unit u, AnimationClip stepClip, AnimationClip mainClip, AnimationClip idleClip = null, AnimationClip returnClip = null,
                     AnimationClip mainClip2 = null, float clip2At = 0f, float clip2From = 0f)
        {
            unit = u; anim = u.GetComponentInChildren<Animator>();
            rootMotion = anim.applyRootMotion; anim.applyRootMotion = false;
            graph = PlayableGraph.Create("Finisher_" + u.name);
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            output = AnimationPlayableOutput.Create(graph, "Finisher", anim);
            mixer = AnimationMixerPlayable.Create(graph, 7);
            if (stepClip != null) { step = AnimationClipPlayable.Create(graph, stepClip); graph.Connect(step, 0, mixer, 0); }
            main = AnimationClipPlayable.Create(graph, mainClip);
            main.SetApplyFootIK(true);
            graph.Connect(main, 0, mixer, 1);
            if (idleClip != null) { idle = AnimationClipPlayable.Create(graph, idleClip); graph.Connect(idle, 0, mixer, 2); mixer.SetInputWeight(2, 0f); }
            if (returnClip != null) { ret = AnimationClipPlayable.Create(graph, returnClip); graph.Connect(ret, 0, mixer, 3); mixer.SetInputWeight(3, 0f); }
            if (mainClip2 != null)
            {
                main2 = AnimationClipPlayable.Create(graph, mainClip2); main2.SetApplyFootIK(true);
                graph.Connect(main2, 0, mixer, 4); mixer.SetInputWeight(4, 0f); main2.Pause();
                c2At = clip2At; c2From = clip2From;
            }
            mixer.SetInputWeight(0, stepClip != null ? 1f : 0f);
            mixer.SetInputWeight(1, stepClip != null ? 0f : 1f);
            main.Pause(); main.SetTime(0);
            output.SetSourcePlayable(mixer);
            output.SetWeight(0f);
            graph.Play();
        }

        public void StartMain(float at = 0f) { main.SetTime(at); main.Play(); }
        public void Speed(float s) { if (main.IsValid()) main.SetSpeed(s); }
        public bool HasClip2 => main2.IsValid();
        public bool OnClip2 => on2;
        /// <summary>The second clip takes over: it starts where it should be now; returns how far (horizontally) its
        /// hips sit from the first clip's now - move the transform by that to keep the body in place.</summary>
        public Vector3 StartClip2()
        {
            if (!main2.IsValid() || on2) return Vector3.zero;
            Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            Vector3 h1 = hips != null ? hips.position : anim.transform.position;
            main2.SetTime(c2From + Mathf.Max(0f, (float)main.GetTime() - c2At)); main2.Play();
            on2 = true;
            float w1 = mixer.GetInputWeight(1);
            mixer.SetInputWeight(1, 0f); mixer.SetInputWeight(4, w1);
            graph.Evaluate(0f);
            Vector3 h2 = hips != null ? hips.position : anim.transform.position;
            mixer.SetInputWeight(1, w1); mixer.SetInputWeight(4, 0f);
            b2 = 0f;
            Vector3 d = h1 - h2; d.y = 0f;
            return d;
        }
        /// <summary>The blend from the first clip into the second (0..1).</summary>
        public void Mix2(float b) { if (!on2) return; float w = mixer.GetInputWeight(1) + mixer.GetInputWeight(4) + mixer.GetInputWeight(6) + (walk.IsValid() ? mixer.GetInputWeight(5) : 0f); b2 = b; SetMain(w); }
        void SetMain(float w)
        {
            mixer.SetInputWeight(1, w * (1f - b2));
            float m = w * b2 * (1f - bw);
            if (main2.IsValid()) mixer.SetInputWeight(cur2, m * (1f - lf2));
            if (alt2.IsValid()) mixer.SetInputWeight(cur2 == 4 ? 6 : 4, m * lf2);
            if (walk.IsValid()) mixer.SetInputWeight(5, w * b2 * bw);
        }
        AnimationClipPlayable alt2; int cur2 = 4; float lf2; Vector3 loopD, loopShiftWas; bool fading2;   // clip 2 looping into a second copy of itself
        /// <summary>Clip 2 loops back to 'from' with a cross-fade (xf seconds) into a second copy of itself, so a tail
        /// shorter than one stride still loops without a pop. Returns this frame's move for the transform (the copy
        /// starts a stride back: the transform walks it forward as the fade goes).</summary>
        public Vector3 LoopClip2Blend(float from, float xf)
        {
            if (!on2) return Vector3.zero;
            float len = main2.GetAnimationClip().length, now = (float)main2.GetTime();
            float w = mixer.GetInputWeight(1) + mixer.GetInputWeight(4) + mixer.GetInputWeight(6) + (walk.IsValid() ? mixer.GetInputWeight(5) : 0f);
            if (!fading2)
            {
                if (now < len - xf) return Vector3.zero;
                int other = cur2 == 4 ? 6 : 4;
                if (!alt2.IsValid()) { alt2 = AnimationClipPlayable.Create(graph, main2.GetAnimationClip()); alt2.SetApplyFootIK(true); graph.Connect(alt2, 0, mixer, other); }
                Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips);
                float wc = mixer.GetInputWeight(cur2);
                // the stride between the two matching frames: clip 2 at its end, the copy at 'from'
                main2.SetTime(len); graph.Evaluate(0f); Vector3 h1 = hips.position;
                main2.SetTime(now);
                alt2.SetTime(from); alt2.Play();
                mixer.SetInputWeight(cur2, 0f); mixer.SetInputWeight(other, wc); graph.Evaluate(0f);
                Vector3 h2 = hips.position;
                alt2.SetTime(from - xf);                                     // fades in so it is at 'from' when clip 2 hits its end
                mixer.SetInputWeight(cur2, wc); mixer.SetInputWeight(other, 0f); graph.Evaluate(0f);
                loopD = h1 - h2; loopD.y = 0f;
                fading2 = true; lf2 = 0f; loopShiftWas = Vector3.zero;
            }
            lf2 = Mathf.Clamp01(((float)alt2.GetTime() - (from - xf)) / Mathf.Max(0.01f, xf));
            float sm = Mathf.SmoothStep(0f, 1f, lf2);
            Vector3 shiftNow;
            float oldT = (float)main2.GetTime();
            if (sm >= 1f || oldT >= len)
            {
                // the last frame: the ending clip is held at its end - carry it on by its own last step, onto the copy alone
                Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips);
                float over = Mathf.Max(0f, oldT - len), back = Mathf.Max(over, 1f / 60f);
                lf2 = 0f; SetMain(w);
                main2.SetTime(len); graph.Evaluate(0f); Vector3 a = hips.position;
                main2.SetTime(len - back); graph.Evaluate(0f); Vector3 b = hips.position;
                main2.SetTime(oldT);
                lf2 = 1f; SetMain(w); graph.Evaluate(0f); Vector3 c = hips.position;
                shiftNow = a + (a - b) * (over / back) - c; shiftNow.y = 0f;
                sm = 1f;
            }
            else
            {
                // the humanoid blend doesn't move the body linearly: keep it where the ending clip alone would put it
                Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips);
                lf2 = 0f; SetMain(w); graph.Evaluate(0f); Vector3 hOld = hips.position;
                lf2 = sm; SetMain(w); graph.Evaluate(0f); Vector3 hMix = hips.position;
                shiftNow = hOld - hMix; shiftNow.y = 0f;
            }
            lf2 = sm; SetMain(w);
            Vector3 step = shiftNow - loopShiftWas; loopShiftWas = shiftNow;
            if (sm >= 1f)
            {
                looped += (float)main2.GetTime() - (float)alt2.GetTime();   // the timeline carries on
                var old = main2; main2 = alt2; alt2 = old; alt2.Pause();
                cur2 = cur2 == 4 ? 6 : 4; lf2 = 0f; fading2 = false; SetMain(w);
            }
            return step;
        }
        AnimationClipPlayable walk; float bw, walkT0, walkMain0; int walkCycle;
        /// <summary>A walk cycle that moves on its own (root motion kept in the pose) jumps back a stride each loop:
        /// returns how far to move the transform so the body carries on (zero for an in-place walk).</summary>
        public Vector3 WalkLoopShift()
        {
            if (!walk.IsValid()) return Vector3.zero;
            float len = Mathf.Max(0.05f, walk.GetAnimationClip().length), t = (float)walk.GetTime();
            int c = Mathf.FloorToInt(t / len);
            if (c == walkCycle) return Vector3.zero;
            walkCycle = c;
            Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            walk.SetTime(c * len - 0.001f); graph.Evaluate(0f); Vector3 h1 = hips.position;
            walk.SetTime(c * len); graph.Evaluate(0f); Vector3 h2 = hips.position;
            walk.SetTime(t); graph.Evaluate(0f);
            Vector3 d = h1 - h2; d.y = 0f;
            return d;
        }
        public bool Walking => walk.IsValid();
        /// <summary>Clip 2 cuts to a walk cycle (in place) on the same step: the same foot forward, the unit turned so the
        /// walk faces where clip 2's body faces (a cross-fade can't: humanoid poses this far apart in yaw collapse mid-blend).
        /// Returns how far (horizontally) to move the transform so the hips stay put; dir = the way the body now faces.</summary>
        public Vector3 StartWalk(AnimationClip clip, float speed, out Vector3 dir)
        {
            dir = Vector3.zero;
            if (!on2 || walk.IsValid() || clip == null) return Vector3.zero;
            float w = mixer.GetInputWeight(1) + mixer.GetInputWeight(4);
            Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips), lf = anim.GetBoneTransform(HumanBodyBones.LeftFoot), rf = anim.GetBoneTransform(HumanBodyBones.RightFoot);
            Quaternion Facing() { Vector3 v = Vector3.ProjectOnPlane(hips.forward, Vector3.up); return Quaternion.LookRotation(v.sqrMagnitude > 1e-4f ? v : unit.transform.forward); }
            graph.Evaluate(0f);
            Vector3 h1 = hips.position; Quaternion y1 = Facing(); float foot1 = Mathf.Min(lf.position.y, rf.position.y);
            Vector3 legs = Quaternion.Inverse(y1) * (lf.position - rf.position);
            float main0 = MainTime;
            walk = AnimationClipPlayable.Create(graph, clip); walk.SetApplyFootIK(true);
            graph.Connect(walk, 0, mixer, 5);
            mixer.SetInputWeight(1, 0f); mixer.SetInputWeight(4, 0f); mixer.SetInputWeight(5, 1f);
            float best = 0f, bestD = float.MaxValue, len = clip.length;
            for (int i = 0; i < 30; i++)                                   // the same leg forward as clip 2 now
            {
                walk.SetTime(len * i / 30f); graph.Evaluate(0f);
                float d = ((Quaternion.Inverse(Facing()) * (lf.position - rf.position)) - legs).sqrMagnitude;
                if (d < bestD) { bestD = d; best = len * i / 30f; }
            }
            walk.SetTime(best); graph.Evaluate(0f);
            unit.transform.rotation = (y1 * Quaternion.Inverse(Facing())) * unit.transform.rotation;
            graph.Evaluate(0f);
            Vector3 h2 = hips.position; dir = Facing() * Vector3.forward;
            float foot2 = Mathf.Min(lf.position.y, rf.position.y);
            walk.SetSpeed(speed); walk.Play();
            walkT0 = best; walkMain0 = main0; walkCycle = 0; bw = 1f; SetMain(w);
            Vector3 d2 = h1 - h2; d2.y = foot1 - foot2;                     // a walk with its hips higher would float: feet down to where they were
            return d2;
        }
        public void RestartStep() { if (step.IsValid()) { step.SetTime(0); step.Play(); } }
        /// <summary>The way home (a jump back): held at clip time t, weight w over whatever was playing.</summary>
        public void ReturnAt(float t, float w)
        {
            if (!graph.IsValid() || !ret.IsValid()) return;
            if (!retStarted) { retStarted = true; w1 = mixer.GetInputWeight(1); w4 = main2.IsValid() ? mixer.GetInputWeight(4) : 0f; w2 = idle.IsValid() ? mixer.GetInputWeight(2) : 0f; ret.Pause(); }
            ret.SetTime(Mathf.Max(0f, t));
            mixer.SetInputWeight(0, 0f); mixer.SetInputWeight(1, w1 * (1f - w));
            if (main2.IsValid()) mixer.SetInputWeight(4, w4 * (1f - w));
            mixer.SetInputWeight(6, 0f);
            if (walk.IsValid()) mixer.SetInputWeight(5, 0f);
            if (idle.IsValid()) mixer.SetInputWeight(2, w2 * (1f - w));
            mixer.SetInputWeight(3, w);
        }
        public bool HasReturn => ret.IsValid();
        bool retStarted; float w1, w2, w4;
        /// <summary>The way home walking (the return clip = a walk backwards, looped by hand at clip time t), weight w over whatever was playing.</summary>
        public void WalkHome(float t, float w)
        {
            if (!graph.IsValid() || !ret.IsValid()) return;
            if (!walkStarted) { walkStarted = true; w1 = mixer.GetInputWeight(1); w4 = main2.IsValid() ? mixer.GetInputWeight(4) : 0f; w2 = idle.IsValid() ? mixer.GetInputWeight(2) : 0f; ret.Pause(); }
            float len = Mathf.Max(0.05f, ret.GetAnimationClip().length);
            ret.SetTime(Mathf.Repeat(Mathf.Max(0f, t), len));
            mixer.SetInputWeight(0, 0f); mixer.SetInputWeight(3, w); mixer.SetInputWeight(1, w1 * (1f - w));
            if (main2.IsValid()) mixer.SetInputWeight(4, w4 * (1f - w));
            mixer.SetInputWeight(6, 0f);
            if (idle.IsValid()) mixer.SetInputWeight(2, w2 * (1f - w));
        }
        bool walkStarted;
        /// <summary>Seconds on the move's timeline (with a combo: Clip 2 At + time into clip 2 - Clip 2 From).</summary>
        public float MainTime => walk.IsValid() ? walkMain0 + ((float)walk.GetTime() - walkT0) / Mathf.Max(0.01f, (float)walk.GetSpeed()) * 1f : on2 ? c2At + ((float)main2.GetTime() - c2From) + looped : (float)main.GetTime();
        float looped;
        /// <summary>Clip 2 loops back to 'from' at its end (a walk on and on): returns how far to move the transform so
        /// the body carries on from where it got to. The timeline (MainTime) keeps running.</summary>
        public Vector3 LoopClip2(float from)
        {
            if (!on2) return Vector3.zero;
            float len = main2.GetAnimationClip().length, now = (float)main2.GetTime();
            if (now < len) return Vector3.zero;
            Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            graph.Evaluate(0f);
            Vector3 h1 = hips != null ? hips.position : anim.transform.position;
            main2.SetTime(from + (now - len)); looped += len - from;
            graph.Evaluate(0f);
            Vector3 h2 = hips != null ? hips.position : anim.transform.position;
            Vector3 d = h1 - h2; d.y = 0f;
            return d;
        }
        public float RawMainTime => (float)main.GetTime();
        public void Weight(float w) { if (graph.IsValid()) output.SetWeight(w); }
        public void Blend(float toMain) { if (!graph.IsValid()) return; mixer.SetInputWeight(0, 1f - toMain); SetMain(toMain); }
        public bool HasIdle => idle.IsValid();
        /// <summary>From the end of the main clip into the idle (0..1).</summary>
        public void Idle(float w) { if (!graph.IsValid() || !idle.IsValid()) return; mixer.SetInputWeight(0, 0f); SetMain(1f - w); mixer.SetInputWeight(2, w); }

        public void Release()
        {
            if (graph.IsValid()) graph.Destroy();
            if (anim != null) anim.applyRootMotion = rootMotion;
        }

        /// <summary>The graph stays with the unit (the victim keeps its last pose until it is gone).</summary>
        public void Keep()
        {
            var keeper = unit.gameObject.AddComponent<FinisherPoseKeeper>();
            keeper.graph = graph;
        }
    }

    // ------------------------------------------------------------------ the cutscene

    /// <summary>Plays the finishing move. 'strike' applies the killing damage (called at the kill moment).</summary>
    public static IEnumerator Play(Unit attacker, Unit victim, FinisherData f, Action strike)
    {
        Playing = true;
        Camera cam = Camera.main;
        CameraController cc = CameraController.Instance;
        bool struck = false;
        float timeScale0 = Time.timeScale;

        // ---- where everything goes
        Vector3 P = attacker.transform.position, V = victim.transform.position;
        Quaternion attackerRot0 = attacker.transform.rotation;
        Vector3 fwd0 = V - P; fwd0.y = 0f;
        if (fwd0.sqrMagnitude < 0.0001f) fwd0 = attacker.transform.forward;
        fwd0.Normalize();
        bool tele = f.approach == FinisherApproach.TeleportBehind;
        Vector3 fwd, S;                                                  // the attacker's facing / start point for the clips
        if (tele)
        {
            Vector3 dir = PickLanding(attacker, victim, V, fwd0, f.distance);   // behind the victim, where there is room
            fwd = -dir;
            S = V + dir * f.distance;
            var gt = GridManager.Instance != null ? GridManager.Instance.GetTileFromWorldPosition(S) : null;
            S.y = gt != null && Mathf.Abs(gt.transform.position.y - V.y) < 0.4f ? gt.transform.position.y : V.y;
        }
        else { fwd = fwd0; S = V - fwd * f.distance - Vector3.Cross(Vector3.up, fwd) * f.sideOffset; S.y = P.y; }
        Quaternion faceA = Quaternion.LookRotation(fwd), faceV = Quaternion.LookRotation(tele ? fwd : -fwd);
        Quaternion victimRot0 = victim.transform.rotation;
        float stepDist = Vector3.Distance(new Vector3(P.x, 0f, P.z), new Vector3(S.x, 0f, S.z));
        // standing farther than the distance (an archer): it walks in to its start instead of stepping back
        bool walkIn = !tele && f.walkInClip != null && Vector3.Dot(S - P, fwd) > 0.05f;
        AnimationClip stepClip = walkIn ? f.walkInClip : f.stepClip;
        float stepSecs = stepClip != null ? stepDist / Mathf.Max(0.1f, walkIn ? f.walkInSpeed : f.stepSpeed) : 0.45f;
        // the teleport waits for the camera to settle on the shot: the clip starts then, the attacker vanishes in it
        float clipVanish = f.teleportClip != null ? f.teleportVanishTime : 0.15f;
        float teleStart = f.arcSeconds + f.teleportDelay;
        float vanishAt = teleStart + clipVanish, appearAt = vanishAt + f.teleportGap;
        if (tele) stepSecs = appearAt;

        // ---- the shot: from the side, on the side with a clear view (the camera's own side first)
        Vector3 camPos0 = cam != null ? cam.transform.position : P, camFwd0 = cam != null ? cam.transform.forward : fwd;
        Quaternion camRot0 = cam != null ? cam.transform.rotation : Quaternion.identity;
        float fov0 = cam != null ? cam.fieldOfView : 40f;
        Vector3 centre = S + fwd * (f.distance * f.centreAt) + Vector3.Cross(Vector3.up, fwd) * (f.sideOffset * f.centreAt); centre.y = V.y;      // the action happens between the two, nearer the victim
        Vector3 look = centre + Vector3.up * f.lookHeight;
        Vector3 side = Vector3.Cross(Vector3.up, fwd);
        if (Vector3.Dot(side, camPos0 - centre) < 0f) side = -side;
        if (f.sideOffset != 0f) side = -Vector3.Cross(Vector3.up, fwd) * Mathf.Sign(f.sideOffset);   // a move past the victim: seen from the attacker's side (the victim never hides it)
        if (f.shotSide != 0) side = Vector3.Cross(Vector3.up, fwd) * Mathf.Sign(f.shotSide);              // the move reads only from one side
        MarkAround(look, S + Vector3.up * 1f, V + Vector3.up * 1f, centre + Vector3.up * 0.4f);  // big boxes the two stand inside are not walls
        Vector3[] targets = { S + Vector3.up * 1.0f, S + Vector3.up * 1.5f, V + Vector3.up * 0.9f, V + Vector3.up * 1.3f, look };
        Vector3 shot = PickShot(centre, look, side, fwd, f, targets);
        side = Vector3.ProjectOnPlane(shot - centre, Vector3.up).normalized;
        Quaternion shotRot = Quaternion.LookRotation(look - shot);

        // ---- cinema on
        if (cc != null) cc.enabled = false;
        var hiddenCanvases = HideBattleUI();
        var hiddenMarks = HideMarkers(attacker, victim);
        Cinema cinema = Cinema.Open();
        // no selection glow on the attacker, no target highlight on the victim: it is a cutscene now
        UnitVisual visA = attacker.GetComponentInChildren<UnitVisual>(), visV = victim.GetComponentInChildren<UnitVisual>();
        bool supA = visA != null && visA.EffectsSuppressed, supV = visV != null && visV.EffectsSuppressed;
        if (visA != null) visA.SetEffectsSuppressed(true);
        if (visV != null) visV.SetEffectsSuppressed(true);
        var ghosts = new Dictionary<Unit, UnitGhost>();
        // a helper (another living party member) drops in later: it leaves its tile with the others in the shot
        Unit helper = f.helperCameo && f.helperLandClip != null ? PickHelper(attacker, victim) : null;
        Vector3 helperHome = Vector3.zero; Quaternion helperRot0 = Quaternion.identity;
        if (helper != null)
        {
            helperHome = helper.transform.position; helperRot0 = helper.transform.rotation;
            hiddenMarks.AddRange(HideMarkers(helper, null));
            ghosts[helper] = UnitGhost.FadeOut(helper, 0.35f);
        }
        Play2D(f.whooshSound, f.volume);

        // ---- the actors
        FinishingBlow.ReleaseKneel(victim);
        var A = new Actor(attacker, tele ? f.teleportClip : stepClip, f.attackerClip, f.endIdleClip,
                          tele ? null : f.returnJumpClip != null ? f.returnJumpClip : f.returnWalk ? f.stepClip : null,
                          f.attackerClip2, f.clip2At, f.clip2From);
        bool vanished = false, appeared = false, teleStarted = false;
        var Vi = f.victimClip != null ? new Actor(victim, null, f.victimClip) : null;   // null: its own animator (idle, then its death)
        Actor Vc = null; float vcAt = 0f;                                          // the victim's clip from the first blow on (contactVictimClip)

        // ---- 2. the flight + the step back + the victim gets up
        float pre = Mathf.Max(f.arcSeconds, stepSecs + 0.35f);
        Vector3 c1 = camPos0 + Vector3.up * 2.2f + (centre - camPos0) * 0.15f + side * 1.5f;    // rises and swings out
        Vector3 c2 = shot + side * 2.2f + Vector3.up * 1.4f - fwd * 0.6f;                      // comes in from further out
        ClearPath(camPos0, ref c1, ref c2, shot, look);                                              // never through a rock or a wall
        Quaternion rotA0 = attacker.transform.rotation, rotV0 = victim.transform.rotation;
        for (float e = 0f; e < pre; e += Time.unscaledDeltaTime)
        {
            float k = Mathf.Clamp01(e / f.arcSeconds);
            float s = EaseInOut(k);
            if (cam != null)
            {
                cam.transform.position = Bezier(camPos0, c1, c2, shot, s);
                Quaternion r = Quaternion.Slerp(camRot0, shotRot, EaseInOut(Mathf.Clamp01(k * 1.15f)));
                cam.transform.rotation = r * Quaternion.Euler(0f, 0f, Mathf.Sin(s * Mathf.PI) * 9f);   // a little roll in the swing
                cam.fieldOfView = Mathf.Lerp(fov0, f.shotFov, s);
            }
            cinema.Bars(Mathf.Clamp01(e / 0.4f));
            HideNewUI(hiddenCanvases);
            FadeOthersInView(cam, attacker, victim, ghosts);

            if (tele)
            {
                // the attacker faces the victim, plays the teleport, vanishes in a flash, appears behind it in its stance;
                // the victim gets up and turns round looking for it (its back to where the attacker appears)
                attacker.transform.rotation = Quaternion.Slerp(rotA0, Quaternion.LookRotation(fwd0), Mathf.SmoothStep(0f, 1f, e / 0.2f));
                if (e >= teleStart && !teleStarted) { teleStarted = true; A.RestartStep(); }
                if (f.teleportClip != null) A.Weight(teleStarted ? Mathf.SmoothStep(0f, 1f, (e - teleStart) / 0.15f) : 0f);
                else A.Weight(appeared ? 1f : 0f);                                       // its own idle until it is gone
                if (!vanished && e >= vanishAt)
                {
                    vanished = true;
                    Vanish(f, attacker.transform.position);
                    Play2D(f.teleportSound, f.volume);
                    Show(attacker, false);
                }
                if (!appeared && e >= appearAt)
                {
                    appeared = true;
                    attacker.transform.SetPositionAndRotation(S, faceA);
                    A.Blend(1f);
                    Flash(f, S + Vector3.up * 1f);
                    Show(attacker, true);
                }
                victim.transform.rotation = Quaternion.Slerp(rotV0, faceV, Mathf.SmoothStep(0f, 1f, (e - vanishAt) / 0.4f));
                Vi?.Weight(Mathf.SmoothStep(0f, 1f, e / 0.55f));
            }
            else
            {
                // the two turn to each other; the attacker backs off to its start point
                float turn = Mathf.SmoothStep(0f, 1f, e / 0.3f);
                attacker.transform.rotation = Quaternion.Slerp(rotA0, faceA, turn);
                victim.transform.rotation = Quaternion.Slerp(rotV0, faceV, turn);
                float w = Mathf.Clamp01((e - 0.05f) / stepSecs);
                attacker.transform.position = Vector3.Lerp(P, S, stepClip != null ? w : Mathf.SmoothStep(0f, 1f, w));
                A.Weight(Mathf.SmoothStep(0f, 1f, e / 0.25f));
                A.Blend(Mathf.SmoothStep(0f, 1f, (e - stepSecs) / 0.3f));          // the walk back settles into the stance
                Vi?.Weight(Mathf.SmoothStep(0f, 1f, e / 0.55f));                       // up off its knees
            }
            yield return null;
        }
        attacker.transform.SetPositionAndRotation(S, faceA);
        if (tele && !appeared) { Flash(f, S + Vector3.up * 1f); Show(attacker, true); }
        victim.transform.rotation = faceV;
        A.Blend(1f); A.Weight(1f); Vi?.Weight(1f);
        if (cam != null) { cam.transform.SetPositionAndRotation(shot, shotRot); cam.fieldOfView = f.shotFov; }

        // ---- 3. the move
        A.StartMain(); Vi?.StartMain();
        Vector3 hipsStart = Hips(A.anim);
        bool contact = false, contactSounded = false, killed = false, down = false, killSounded = false, trailed = false;
        int nHits = f.extraHits != null ? f.extraHits.Length : 0, nTrails = f.extraTrails != null ? f.extraTrails.Length : 0;
        bool[] hitsDone = new bool[nHits], hitSounded = new bool[nHits], trailsDone = new bool[nTrails];
        float strikeAt = float.MaxValue;
        bool[] kneeled = { false };
        bool idled = false; Vector3 idleShift = Vector3.zero; float idleAt = -1f;   // the end of the clip eases into the idle
        Animator vAnim = victim.GetComponentInChildren<Animator>();
        FinisherStabArrow arrow = null;
        float killAt = f.killTime, releasedAt = 0f;                                  // a bow shot moves the kill with its release
        float aLen = f.attackerClip2 != null ? f.clip2At + f.attackerClip2.length - f.clip2From : f.attackerClip.length;
        float length = aLen;
        float helperRest = f.helperEndAfter + f.helperFadeDelay + f.helperFadeSeconds;
        if (helper != null) { length = Mathf.Max(length, f.helperAttackAt + 4f + helperRest); killAt = float.MaxValue; }   // the kill comes with its hit
        bool left = false;                                                         // the attacker has walked off
        Vector3 loopShift = Vector3.zero;
        Actor H = null; Vector3 helperRoot = Vector3.zero, hShift = Vector3.zero, hIdleFrom = Vector3.zero, hIdleShift = Vector3.zero;
        bool hLanded = false, hAttacked = false, hIdle = false, hFading = false; float hAt = 0f, hIdleAt = 0f, hEndAt = float.MaxValue;
        Vector3 hFrom = Vector3.zero, hSlide = Vector3.zero; bool hMeasured = false; float hHit = 0.5f; ArrowAnimationAttackEvent hBow = null; bool[] hFired = { false }; System.Action onFired = () => hFired[0] = true;
        Vector3 vKillShift = Vector3.zero; float vKillAt = -1f, vKillB = 0f;       // the victim into its kill clip
        Vector3 comboShift = Vector3.zero; float comboAt = -1f;                    // the combo's second clip: the body carries on
        float liftAtKill = 0f, kbDist = f.victimKnockback, landDy = 0f;
        float shake = 0f, shakeAmp = 0f, push = 0f, slowLeft = 0f;
        Vector3 drift = fwd * f.shotDrift;                                               // the shot creeps along with the action
        Vector3 walkShift = Vector3.zero, walkDir = -fwd; float walkAt = 0f, walkGone = 0f;   // the walk off after clip 2's turn
        float clock = 0f;
        while (clock < length + f.holdAfter)
        {
            clock += Time.deltaTime;                                               // game time: follows the slow motion
            if (A.HasClip2 && !A.OnClip2 && A.RawMainTime >= f.clip2At) { comboShift = A.StartClip2(); comboAt = clock; }
            if (A.OnClip2 && !idled)
            {
                float b = Mathf.SmoothStep(0f, 1f, (clock - comboAt) / Mathf.Max(0.01f, f.clip2Blend));
                A.Mix2(b);
                if (f.leaveWalkClip != null && f.clip2LoopFrom > 0f && !A.Walking && A.MainTime - f.clip2At + f.clip2From >= f.clip2LoopFrom)
                { walkShift = A.StartWalk(f.leaveWalkClip, f.leaveWalkPlaySpeed, out walkDir); walkAt = clock;
                  }
                else if (f.clip2LoopFrom > 0f && !left && !A.Walking)
                    loopShift += f.clip2LoopBlend > 0f ? A.LoopClip2Blend(f.clip2LoopFrom, f.clip2LoopBlend) : A.LoopClip2(f.clip2LoopFrom);
                if (A.Walking) { walkGone += f.leaveWalkSpeed * Time.deltaTime; loopShift += A.WalkLoopShift(); }
                attacker.transform.position = S + comboShift * b + loopShift + walkShift + walkDir * walkGone;
            }
            float t = A.MainTime;
            Vc?.Weight(Mathf.SmoothStep(0f, 1f, (clock - vcAt) / 0.08f));
            HideNewUI(hiddenCanvases);
            if (!contactSounded && f.contactTime >= 0f && t >= f.contactTime - f.contactSoundLead)
            {
                contactSounded = true;
                Play2D(f.contactSound, f.volume);
            }
            if (!contact && f.contactTime >= 0f && t >= f.contactTime)
            {
                contact = true;
                if (!contactSounded) { contactSounded = true; Play2D(f.contactSound, f.volume); }
                if (Vi == null && f.contactVictimClip != null)
                {
                    // from the first blow on the victim plays this clip (e.g. a standing death): it is done for already
                    Vc = new Actor(victim, null, f.contactVictimClip, null, null, f.killVictimClip, 9999f, f.killVictimFrom); Vc.StartMain(f.contactVictimFrom); Vc.Speed(f.contactVictimSpeed); vcAt = clock;
                }
                else if (Vi == null && visV != null && f.contactKnockback > 0f) visV.TriggerHit();   // it reels from the first blow
                if (f.contactEffect != null)
                {
                    Vector3 to = attacker.transform.position - victim.transform.position; to.y = 0f;
                    SkillPresentation.PlayVfx(f.contactEffect, victim.transform.position + Vector3.up * f.contactEffectHeight,
                        to.sqrMagnitude > 0.001f ? Quaternion.LookRotation(to) : Quaternion.identity, f.contactEffectScale);
                }
                cinema.Exposure(cam, f.contactExposure, f.killExposureSeconds);
                if (f.contactBlood > 0f) SpawnBlood(f, A, victim.GetComponentInChildren<Animator>(), fwd, cam, f.contactBlood, f.bloodGroundSize * 0.6f);
                if (f.contactShake > 0f) { shake = 0.22f; shakeAmp = f.contactShake; }
                yield return HitStop(f.contactHitStop);
            }
            if (!trailed && f.trailEffect != null && t >= f.trailTime)
            {
                trailed = true;
                Trail(f, A.anim, fwd);
            }
            for (int i = 0; i < nTrails; i++)
            {
                var tr = f.extraTrails[i];
                if (trailsDone[i] || tr == null || tr.effect == null || t < tr.time) continue;
                trailsDone[i] = true;
                Trail(tr.effect, tr.rotation, tr.tilt, tr.height, tr.forward, tr.scale, tr.speed, tr.cut, A.anim, fwd);
            }
            // the combo's blows between the first and the kill
            for (int i = 0; i < nHits; i++)
            {
                var h = f.extraHits[i];
                if (h == null || hitsDone[i] || killed) continue;
                if (!hitSounded[i] && t >= h.time - h.soundLead) { hitSounded[i] = true; Play2D(h.sound, f.volume); }
                if (t < h.time) continue;
                hitsDone[i] = true;
                if (!hitSounded[i]) { hitSounded[i] = true; Play2D(h.sound, f.volume); }
                if (h.effect != null)
                {
                    Vector3 to = attacker.transform.position - victim.transform.position; to.y = 0f;
                    SkillPresentation.PlayVfx(h.effect, victim.transform.position + Vector3.up * h.effectHeight,
                        to.sqrMagnitude > 0.001f ? Quaternion.LookRotation(to) : Quaternion.identity, h.effectScale);
                }
                if (Vc != null)
                {
                    if (h.restartVictimClip) Vc.StartMain(f.contactVictimFrom);
                    Vc.Speed(h.victimClipSpeed);
                }
                else if (visV != null) visV.TriggerHit();
                cinema.Exposure(cam, h.exposure, f.killExposureSeconds);
                if (h.blood > 0f) SpawnBlood(f, A, victim.GetComponentInChildren<Animator>(), fwd, cam, h.blood, f.bloodGroundSize * 0.6f);
                shake = 0.22f; shakeAmp = Mathf.Max(0.04f, h.shake);
                yield return HitStop(h.hitStop, cam, h.shake);
            }
            // the attacker walks off: once its clip is over it is gone from the shot
            if (f.attackerLeaves && !left && t >= f.clip2At + 1f &&
                ((f.clip2LoopFrom <= 0f && t >= aLen) || t >= aLen + 8f || !InShot(cam, attacker))) { left = true; Show(attacker, false); }
            // the helper: drops in, lands, kills with its normal attack, shakes its head and fades away
            if (helper != null)
            {
                if (H == null && t >= f.helperTime)
                {
                    helperRoot = victim.transform.position - fwd * f.helperDistance; helperRoot.y = V.y;
                    helper.transform.SetPositionAndRotation(helperRoot, faceA);
                    H = new Actor(helper, null, f.helperLandClip, f.helperEndClip);
                    H.StartMain(); H.Weight(1f);
                    if (ghosts.TryGetValue(helper, out var hg) && hg != null) hg.Snap(1f);   // in full (its own materials back)
                }
                if (H != null)
                {
                    if (!hLanded && H.RawMainTime >= f.helperLandImpact)
                    {
                        hLanded = true;
                        Vector3 feet = Hips(H.anim); feet.y = V.y + 0.03f;
                        if (f.helperLandEffect != null) SkillPresentation.PlayVfx(f.helperLandEffect, feet, Quaternion.identity, f.helperLandEffectScale);
                        Play2D(f.helperLandSound, f.volume);
                        shake = 0.3f; shakeAmp = 0.07f;
                    }
                    if (!hAttacked && t >= f.helperAttackAt)
                    {
                        // out of the landing into its own Animator: the transform goes where the body is, then its normal attack
                        hAttacked = true; hAt = clock;
                        hFrom = helper.transform.position;
                        hShift = Hips(H.anim) - hFrom; hShift.y = 0f;
                        UnitVisual hv = helper.GetComponentInChildren<UnitVisual>();
                        if (hv != null)
                        {
                            // an arrow goes in at the bow's height (the neck), not into the belly
                            Transform aimAt = vAnim != null ? (vAnim.GetBoneTransform(HumanBodyBones.Neck) ?? vAnim.GetBoneTransform(HumanBodyBones.Chest)) : null;
                            hv.AttackTarget = aimAt != null ? aimAt : victim.transform;
                            hv.TriggerAttack();
                        }
                        hBow = helper.GetComponentInChildren<ArrowAnimationAttackEvent>(true);
                        if (hBow != null && hBow.DrivesHit) hBow.Fired += onFired; else hBow = null;
                    }
                    if (hAttacked && !hIdle)
                    {
                        float b = Mathf.SmoothStep(0f, 1f, (clock - hAt) / 0.25f);
                        H.Weight(1f - b);
                        // melee: once its attack clip is known, it steps in during the wind-up to where its weapon reaches
                        if (!hMeasured && hBow == null && AttackHit(H.anim, out AnimationClip atk, out float hitT))
                        {
                            hMeasured = true; hHit = hitT;
                            float reach = WeaponReach(helper, H.anim, atk, hitT, fwd);
                            Vector3 want = victim.transform.position - fwd * (reach + f.helperStrikeGap);
                            hSlide = Vector3.Project(want - (hFrom + hShift), fwd);
                            Debug.Log($"[Finisher] helper {helper.name}: {atk.name} hit {hitT:F2}s reach {reach:F2} m -> stands {reach + f.helperStrikeGap:F2} m off, steps {Vector3.Dot(hSlide, fwd):F2}");
                        }
                        float sl = hMeasured ? Mathf.SmoothStep(0f, 1f, (clock - hAt) / Mathf.Max(0.15f, hHit * 0.8f)) : 0f;
                        helper.transform.position = hFrom + hShift * b + hSlide * sl;
                        if (!killed && killAt == float.MaxValue)
                        {
                            // the kill: on the attack clip's hit - an archer's arrow: when it gets there
                            if (hBow != null)
                            {
                                if (hFired[0])
                                {
                                    Transform hand = H.anim.GetBoneTransform(HumanBodyBones.RightHand);
                                    Transform aimAt = helper.GetComponentInChildren<UnitVisual>()?.AttackTarget ?? victim.transform;
                                    killAt = t + (hand != null ? Vector3.Distance(hand.position, aimAt.position) : 1.4f) / Mathf.Max(1f, hBow.Speed);
                                }
                            }
                            else if (PastHit(H.anim)) killAt = t;
                            if (clock - hAt > 3.5f) killAt = t;                                   // never waits for ever
                        }
                    }
                    if (killed && hEndAt == float.MaxValue) { hEndAt = t + f.helperEndAfter; length = Mathf.Max(aLen, clock + helperRest); }
                    if (!hIdle && H.HasIdle && t >= hEndAt)
                    {
                        // back into the graph for its end clip (from its start), where the attack left the body
                        hIdle = true; hIdleAt = clock;
                        hIdleFrom = helper.transform.position;   // (the step in stays: it is where the body is)
                        hIdleShift = Hips(H.anim) - hIdleFrom; hIdleShift.y = 0f;
                        H.idle.SetTime(0); H.idle.Play(); H.Idle(1f);
                    }
                    if (hIdle)
                    {
                        float w = Mathf.SmoothStep(0f, 1f, (clock - hIdleAt) / 0.35f);
                        H.Weight(w);
                        helper.transform.position = hIdleFrom + hIdleShift * w;
                    }
                    if (!hFading && t >= hEndAt + f.helperFadeDelay)
                    {
                        hFading = true;
                        ghosts[helper] = UnitGhost.FadeOut(helper, f.helperFadeSeconds);
                    }
                }
            }
            if (arrow == null && f.stabArrow && !killed && t >= f.stabArrowTime && vAnim != null)
            {
                Transform aim = vAnim.GetBoneTransform(f.stabArrowBone) ?? vAnim.GetBoneTransform(HumanBodyBones.Spine);
                arrow = FinisherStabArrow.Spawn(A.anim, aim, f.stabArrowGrip, f.stabArrowMaxPitch, fwd);
                if (arrow != null) arrow.Nocked = f.stabArrowNocked;
            }
            if (arrow != null && f.stabArrowNocked && !killed && !arrow.Flying &&
                (t >= f.stabArrowReleaseTime ||
                 (t >= f.stabArrowReleaseTime - f.stabArrowReleaseWindow && arrow.BowOnTargetLine(f.stabArrowLineTolerance))))
            {
                Play2D(f.stabArrowReleaseSound, f.volume);
                arrow.Release();                                                  // off the string, from the middle of the bow
                releasedAt = t;
                killAt = t + Mathf.Max(0.01f, f.killTime - f.stabArrowReleaseTime);   // the flight takes the same time
            }
            if (arrow != null && arrow.Flying && !killed)
                arrow.Fly((t - releasedAt) / Mathf.Max(0.01f, killAt - releasedAt));
            if (!killSounded && t >= killAt - f.killSoundLead)
            {
                killSounded = true;
                Play2D(f.killSound, f.volume);
            }
            if (!killed && t >= killAt)
            {
                killed = true;
                // a victim with no clip of its own: it reels (its Impact) and dies its death a moment later
                if (Vi == null && f.victimImpactSeconds > 0f && visV != null) { visV.TriggerHit(); strikeAt = t + f.victimImpactSeconds; }
                else { struck = true; strike?.Invoke(); }
                if (arrow != null) arrow.Stick(f.stabArrowDepth);                   // in, and it stays there
                if (Vc != null && f.killVictimClipSpeed != 1f) Vc.Speed(f.killVictimClipSpeed);   // e.g. it drops to the ground fast
                if (Vc != null && Vc.HasClip2) { vKillShift = Vc.StartClip2(); vKillAt = clock; }
                if (f.killGroundEffect != null)
                    SkillPresentation.PlayVfx(f.killGroundEffect, victim.transform.position + Vector3.up * 0.05f, Quaternion.identity, f.killGroundEffectScale);
                SpawnBlood(f, A, victim.GetComponentInChildren<Animator>(), fwd, cam);
                HitEffect(f, victim, helper != null ? helper : attacker);
                bool shatters = f.killShatter && cam != null && CombatSystem.Instance != null;
                if (!shatters)
                {
                    cinema.Flash(f.killFlash);
                    cinema.Exposure(cam, f.killExposure, f.killExposureSeconds);
                    cinema.Vignette(f.killVignette);
                }
                // a big knockback: never through a wall, and it lands on the ground where it lands
                if (f.contactLift > 0f && f.contactTime >= 0f) liftAtKill = LiftAt(f, t - f.contactTime);
                if (f.victimKnockback > 0.5f) KnockbackRoom(attacker, victim, fwd, f.victimKnockback, V.y, out kbDist, out landDy);
                if (shatters)
                {
                    Animator va = victim.GetComponentInChildren<Animator>();
                    Transform chest = va != null ? va.GetBoneTransform(HumanBodyBones.Chest) : null;
                    Vector3 sp = cam.WorldToScreenPoint(chest != null ? chest.position : victim.transform.position + Vector3.up * f.hitEffectHeight);
                    if (sp.z > 0f)
                        CombatSystem.Instance.StartCoroutine(FinisherShatter.Play(cam, sp, f.shatterRadius, f.shatterMaterial, f.shatterSound,
                            f.volume, f.shatterCrackSeconds, 0.9f, f.shatterShards, Time.frameCount));
                }
                if (shatters)
                {
                    // the glass takes this frame as it is (clean): the flash and the exposure come on the next one, over the cracks
                    yield return null;
                    cinema.Flash(f.killFlash);
                    cinema.Exposure(cam, f.killExposure, f.killExposureSeconds);
                    cinema.Vignette(f.killVignette);
                }
                shake = Mathf.Max(f.killHitStop > 0f ? 0.3f : 0.18f, f.killHitStop * 0.6f + 0.2f); shakeAmp = f.killShake;
                yield return HitStop(f.killHitStop, cam, f.killShake);
                slowLeft = f.killSlowSeconds;
            }
            if (killed && !struck && t >= strikeAt)
            {
                struck = true; strike?.Invoke();
                // its common death: the fall sound starts when the knees reach the ground, wherever that lands
                if (Vi == null && f.downSound != null && CombatSystem.Instance != null)
                {
                    down = true;
                    CombatSystem.Instance.StartCoroutine(KneesDown(victim.GetComponentInChildren<Animator>(), victim.transform,
                        f.downSound, f.volume * 0.8f, f.downSoundLead, () => kneeled[0] = true));
                }
            }
            if (kneeled[0]) { kneeled[0] = false; shake = 0.2f; shakeAmp = 0.03f; }
            if (!down && t >= f.downTime)
            {
                down = true;
                Play2D(f.downSound, f.volume * 0.8f);
                shake = 0.2f; shakeAmp = 0.03f;
            }

            // the clip is done: into the idle. Its hips sit at the root, the clip's ended far from it - the transform
            // follows the blend so the body stays where the clip left it
            if (A.HasIdle && t >= aLen - f.endIdleBlend * 0.4f)
            {
                if (!idled) { idled = true; idleAt = clock; Vector3 d = Hips(A.anim) - hipsStart; d.y = 0f; idleShift = d; }
                float wI = Mathf.SmoothStep(0f, 1f, (clock - idleAt) / Mathf.Max(0.05f, f.endIdleBlend));
                A.Idle(wI);
                attacker.transform.position = Vector3.Lerp(S + comboShift, S + idleShift, wI);
            }
            else if (f.airDrop > 0f && f.airTo > f.airFrom)
            {
                float u = Mathf.Clamp01((t - f.airFrom) / (f.airTo - f.airFrom));
                attacker.transform.position = S + comboShift + Vector3.down * (f.airDrop * Mathf.Sin(u * Mathf.PI));
            }
            if (vKillAt >= 0f)
            {
                float b = Mathf.SmoothStep(0f, 1f, (clock - vKillAt) / 0.1f);
                Vc.Mix2(b);
                victim.transform.position += vKillShift * (b - vKillB); vKillB = b;
            }
            float extraKb = 0f;
            for (int i = 0; i < nHits; i++)
                if (hitsDone[i] && f.extraHits[i] != null && f.extraHits[i].knockback != 0f)
                {
                    float u = Mathf.Clamp01((t - f.extraHits[i].time) / 0.25f);
                    extraKb += f.extraHits[i].knockback * (1f - (1f - u) * (1f - u));
                }
            if ((contact && (f.contactKnockback > 0f || f.contactLift > 0f)) || (killed && f.victimKnockback > 0f) || extraKb != 0f)
            {
                float kc = contact ? Mathf.Clamp01((t - f.contactTime) / 0.25f) : 0f;
                kc = 1f - (1f - kc) * (1f - kc);
                float ku = killed ? Mathf.Clamp01((t - killAt) / Mathf.Max(0.05f, f.victimKnockbackSeconds)) : 0f;
                float kb = 1f - (1f - ku) * (1f - ku);
                Vector3 vp = V + fwd * (f.contactKnockback * kc + extraKb + kbDist * kb);
                bool flies = f.contactLift > 0f || (killed && f.victimFlyHeight > 0f);
                if (!flies) vp.y = victim.transform.position.y;
                else if (!killed) vp.y = V.y + (contact ? LiftAt(f, t - f.contactTime) : 0f);
                else vp.y = V.y + Mathf.Lerp(liftAtKill, landDy, ku * ku) + f.victimFlyHeight * 4f * ku * (1f - ku);   // up a little, then down hard
                victim.transform.position = vp;
            }

            // slow motion at the kill: eases in fast, back out slowly
            if (slowLeft > 0f)
            {
                slowLeft -= Time.unscaledDeltaTime;
                float u = 1f - Mathf.Clamp01(slowLeft / f.killSlowSeconds);
                Time.timeScale = timeScale0 * Mathf.Lerp(f.killSlowMo, 1f, u * u);
                push = Mathf.MoveTowards(push, 1f, Time.unscaledDeltaTime * 4f);
            }
            else if (killed) Time.timeScale = timeScale0;
            else if (f.contactSlowMo < 1f && f.contactTime >= 0f && t >= f.contactTime - f.contactSlowLead)
            {
                // from the first blow to the kill everything slows (eases in just before the blow)
                float u = Mathf.SmoothStep(0f, 1f, (t - (f.contactTime - f.contactSlowLead)) / Mathf.Max(0.01f, f.contactSlowLead));
                Time.timeScale = timeScale0 * Mathf.Lerp(1f, f.contactSlowMo, u);
            }
            cinema.Vignette(killed ? Mathf.MoveTowards(cinema.VignetteLevel, 0.35f, Time.unscaledDeltaTime * 0.8f) : 0f);

            if (cam != null)
            {
                float p01 = Mathf.Clamp01(t / length);
                Vector3 pos = shot + drift * p01 + (look - shot).normalized * f.killPushIn * EaseInOut(push);
                if (shake > 0f)
                {
                    shake -= Time.unscaledDeltaTime;
                    float a = shakeAmp * Mathf.Clamp01(shake / 0.2f);
                    pos += cam.transform.right * (Mathf.PerlinNoise(Time.unscaledTime * 40f, 1f) - 0.5f) * 2f * a
                         + cam.transform.up * (Mathf.PerlinNoise(1f, Time.unscaledTime * 40f) - 0.5f) * 2f * a;
                }
                cam.transform.position = pos;
                cam.transform.rotation = Quaternion.LookRotation(look + drift * p01 - pos);
            }
            FadeOthersInView(cam, attacker, victim, ghosts);
            yield return null;
        }
        Time.timeScale = timeScale0;
        if (arrow != null && !arrow.Stuck) UnityEngine.Object.Destroy(arrow.gameObject);   // never left floating in a fist
        if (hBow != null) hBow.Fired -= onFired;
        if (!struck) strike?.Invoke();                                             // never leave the victim alive by mistake

        // ---- 4. back: the attacker blends out of the clip (its body stays put), walks home; the camera flies back
        Vector3 e2 = idled ? idleShift : Hips(A.anim) - hipsStart; e2.y = 0f;
        Vector3 bodyEnd = S + e2;
        Vector3 shotNow = cam != null ? cam.transform.position : shot;
        Quaternion shotRotNow = cam != null ? cam.transform.rotation : shotRot;
        Vector3 r1 = shotNow + side * 1.8f + Vector3.up * 1.6f, r2 = camPos0 + Vector3.up * 1.8f + side * 1.0f;
        ClearPath(shotNow, ref r1, ref r2, camPos0, look);
        Vi?.Keep(); Vc?.Keep();
        bool jumpHome = !tele && A.HasReturn && f.returnJumpClip != null;                                      // a jump back home instead of gliding
        float back = Mathf.Max(f.returnSeconds, 0.9f);
        // a long way home: more time in the air (never faster than 5 m/s across the ground), the clip's flight stretched to it
        float clipAir = Mathf.Max(0.05f, f.returnJumpLand - f.returnJumpTakeoff), air = clipAir;
        if (jumpHome)
        {
            Vector3 from = S + e2; from.y = P.y;
            air = Mathf.Max(clipAir, Vector3.Distance(from, P) / 5f);
            back = Mathf.Max(back, f.returnJumpEnd + (air - clipAir) + 0.45f);
        }
        bool walkHome = !tele && !jumpHome && f.returnWalk && A.HasReturn;           // walks back home (backwards) instead of gliding
        float walkSecs = 0f;
        if (walkHome)
        {
            Vector3 from = idled ? S + e2 : S + comboShift; from.y = P.y;
            walkSecs = Mathf.Max(0.3f, Vector3.Distance(from, P) / Mathf.Max(0.1f, f.stepSpeed));
            back = Mathf.Max(back, walkSecs + 0.75f);
        }
        float tBlend = 0.25f, tVanish = tBlend + clipVanish, tAppear = tVanish + f.teleportGap;
        if (tele) { back = Mathf.Max(back, tAppear + 0.35f); A.RestartStep(); }
        vanished = appeared = false;
        for (float e = 0f; e < back; e += Time.unscaledDeltaTime)
        {
            float k = Mathf.Clamp01(e / back), s = EaseInOut(k);
            if (cam != null)
            {
                cam.transform.position = Bezier(shotNow, r1, r2, camPos0, s);
                cam.transform.rotation = Quaternion.Slerp(shotRotNow, camRot0, EaseInOut(Mathf.Clamp01(k * 1.1f)));
                cam.fieldOfView = Mathf.Lerp(f.shotFov, fov0, s);
            }
            cinema.Bars(1f - Mathf.Clamp01((e - back * 0.5f) / (back * 0.5f)));
            HideNewUI(hiddenCanvases);
            cinema.Vignette(Mathf.Lerp(0.35f, 0f, k));

            if (tele)
            {
                // into the teleport (in place, the body stays where the clip left it), vanish, appear home
                if (!vanished && f.teleportClip != null)
                {
                    float m = 1f - Mathf.SmoothStep(0f, 1f, e / tBlend);
                    A.Blend(m);
                    attacker.transform.position = S + e2 * (1f - m);
                }
                if (!vanished && e >= tVanish)
                {
                    vanished = true;
                    Vanish(f, attacker.transform.position);
                    Play2D(f.teleportSound, f.volume);
                    Show(attacker, false);
                }
                if (!appeared && e >= tAppear)
                {
                    appeared = true;
                    attacker.transform.SetPositionAndRotation(P, attackerRot0);
                    A.Weight(0f);                                                   // back in its own idle (no flash on the way home)
                    Show(attacker, true);
                }
            }
            else if (jumpHome)
            {
                // into the jump (the body stays where the move left it), across the ground only while in the air, then its own idle
                float into = Mathf.SmoothStep(0f, 1f, e / 0.2f);
                float u = Mathf.Clamp01((e - f.returnJumpTakeoff) / air);              // 0 = takeoff, 1 = landing
                float ct = e <= f.returnJumpTakeoff ? e : e < f.returnJumpTakeoff + air ? f.returnJumpTakeoff + u * clipAir : e - (air - clipAir);
                A.ReturnAt(ct, into);
                Vector3 body = idled ? S + e2 : Vector3.Lerp(S + comboShift, S + e2, into);
                attacker.transform.position = Vector3.Lerp(body, P, u);
                float settle = Mathf.SmoothStep(0f, 1f, (ct - f.returnJumpEnd) / 0.4f);
                A.Weight(1f - settle);
                attacker.transform.rotation = Quaternion.Slerp(faceA, attackerRot0, settle);
            }
            else if (walkHome)
            {
                // it walks back home (the step clip, backwards, still facing the fallen victim), then turns into its own idle
                Vector3 body = idled ? S + e2 : S + comboShift;
                float into = Mathf.SmoothStep(0f, 1f, (e - 0.1f) / 0.3f);
                float u = Mathf.Clamp01((e - 0.25f) / walkSecs);
                A.WalkHome(Mathf.Max(0f, e - 0.1f), into * (1f - Mathf.SmoothStep(0f, 1f, (e - 0.25f - walkSecs + 0.15f) / 0.3f)));
                attacker.transform.position = Vector3.Lerp(body, P, u);
                float settle = Mathf.SmoothStep(0f, 1f, (e - 0.25f - walkSecs) / 0.4f);
                A.Weight(1f - settle);
                attacker.transform.rotation = Quaternion.Slerp(faceA, attackerRot0, settle);
            }
            else
            {
                // blend out over the first 0.4 s: transform + pose offset keep the body where it is
                float w = 1f - Mathf.SmoothStep(0f, 1f, e / 0.4f);
                A.Weight(w);
                Vector3 body = idled ? S + e2 : Vector3.Lerp(S + e2, S + comboShift, w);   // in the idle the transform already stands there
                // then home to its tile
                float home = Mathf.SmoothStep(0f, 1f, (e - 0.35f) / Mathf.Max(0.2f, back - 0.45f));
                attacker.transform.position = Vector3.Lerp(body, P, home);
                attacker.transform.rotation = Quaternion.Slerp(faceA, attackerRot0, home);
            }
            yield return null;
        }
        A.Release();
        if (H != null) H.Release();
        if (helper != null)
        {
            // back on its tile, faded out: it fades in with the others
            helper.transform.SetPositionAndRotation(helperHome, helperRot0);
            if (!ghosts.TryGetValue(helper, out var hg) || hg == null) { hg = UnitGhost.FadeOut(helper, 0.01f); ghosts[helper] = hg; }
            hg.Snap(0f);
        }
        if (left)
        {
            // it walked off: it comes back faded in on its tile
            var g = UnitGhost.FadeOut(attacker, 0.01f); g.Snap(0f); ghosts[attacker] = g;
        }
        Show(attacker, true);
        attacker.transform.SetPositionAndRotation(P, attackerRot0);
        if (cam != null) { cam.transform.SetPositionAndRotation(camPos0, camRot0); cam.fieldOfView = fov0; }
        if (cc != null) cc.enabled = true;

        foreach (var g in ghosts.Values) if (g != null) g.FadeIn(0.45f);
        cinema.Close();
        if (visA != null) visA.SetEffectsSuppressed(supA);
        if (visV != null) visV.SetEffectsSuppressed(supV);
        ShowBattleUI(hiddenCanvases);
        foreach (var r in hiddenMarks) if (r != null) r.enabled = true;
        Playing = false;
    }

    // ------------------------------------------------------------------ pieces

    // ---- teleport

    static readonly List<Renderer> _hiddenAttacker = new List<Renderer>();

    static void Show(Unit u, bool on)
    {
        if (!on) { _hiddenAttacker.Clear(); foreach (var r in u.GetComponentsInChildren<Renderer>()) if (!r.forceRenderingOff) { r.forceRenderingOff = true; _hiddenAttacker.Add(r); } }
        else { foreach (var r in _hiddenAttacker) if (r != null) r.forceRenderingOff = false; _hiddenAttacker.Clear(); }
    }

    /// <summary>The flash where the attacker appears.</summary>
    static void Flash(FinisherData f, Vector3 at)
    {
        if (f.teleportFlash == null) return;
        var go = UnityEngine.Object.Instantiate(f.teleportFlash, at, Quaternion.identity);
        go.transform.localScale = Vector3.one * f.teleportFlashScale;
        foreach (var l in go.GetComponentsInChildren<Light>()) l.range *= f.teleportFlashScale;
        UnityEngine.Object.Destroy(go, 3f);
    }

    /// <summary>The effect where the attacker vanishes (at its feet); a looping one stops emitting after a while.</summary>
    static void Vanish(FinisherData f, Vector3 feet)
    {
        if (f.vanishEffect == null) return;
        var go = UnityEngine.Object.Instantiate(f.vanishEffect, feet, Quaternion.identity);
        if (CombatSystem.Instance != null) CombatSystem.Instance.StartCoroutine(StopAfter(go, f.vanishEffectSeconds));
        else UnityEngine.Object.Destroy(go, f.vanishEffectSeconds + 2f);
    }

    static IEnumerator StopAfter(GameObject go, float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        if (go == null) yield break;
        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>()) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        UnityEngine.Object.Destroy(go, 2.5f);
    }

    /// <summary>Which side of the victim the attacker appears on (unit vector from the victim): straight behind it as
    /// seen from the attacker first, else round it - a free spot on the same level, no rock or wall in between, room
    /// for the body to fall.</summary>
    static Vector3 PickLanding(Unit attacker, Unit victim, Vector3 V, Vector3 fwd0, float d)
    {
        float[] angles = { 0f, 45f, -45f, 90f, -90f, 135f, -135f, 180f };
        Vector3 best = fwd0; int bestScore = -1;
        MarkAround(V + Vector3.up * 1f, V + Vector3.up * 0.4f);
        ProbeBegin();
        try
        {
            foreach (float a in angles)
            {
                Vector3 dir = Quaternion.AngleAxis(a, Vector3.up) * fwd0;
                int score = LandingScore(attacker, victim, V, dir, d);
                if (score == 3) return dir;
                if (score > bestScore) { bestScore = score; best = dir; }
            }
        }
        finally { ProbeEnd(); }
        return best;
    }

    static int LandingScore(Unit attacker, Unit victim, Vector3 V, Vector3 dir, float d)
    {
        Vector3 S = V + dir * d, up = Vector3.up;
        var gm = GridManager.Instance;
        GridTile t = gm != null ? gm.GetTileFromWorldPosition(S) : null;
        float gy = t != null ? t.transform.position.y : V.y;
        if (Mathf.Abs(gy - V.y) > 0.4f) return 0;                                         // a step / a cliff
        S.y = V.y;
        if (Inside(S + up * 1.0f, V + up * 1.0f) || Inside(S + up * 0.4f, V + up * 0.4f)) return 0;   // rock in between / inside one
        foreach (var c in Physics.OverlapSphere(S + up * 1f, 0.3f, ~0, QueryTriggerInteraction.Ignore)) if (Scenery(c)) return 0;
        Vector3 fall = V - dir * 1.5f;                                                     // the body falls away from the attacker
        bool fallClear = !Inside(fall + up * 0.35f, V + up * 0.6f);
        bool tileOk = t != null && !t.IsBlocked && (t.Occupant == null || t.Occupant == attacker || t.Occupant == victim);
        return 1 + (fallClear ? 1 : 0) + (tileOk ? 1 : 0);
    }

    static Vector3 ShotPos(Vector3 centre, Vector3 side, FinisherData f) => centre + side * f.shotDistance + Vector3.up * f.shotHeight;

    // ---- the camera never goes into the scenery

    const float CamRadius = 0.35f;

    // colliders the action itself stands inside (big boxes round a group of rocks...): no walls for the camera
    static readonly HashSet<Collider> _around = new HashSet<Collider>();

    static bool Scenery(Collider c)
    {
        if (c == null || c.isTrigger || _around.Contains(c)) return false;
        if (CameraController.Instance != null && c == CameraController.Instance.BattlefieldBounds) return false;   // a volume
        return c.GetComponentInParent<Unit>() == null && c.GetComponentInParent<GridTile>() == null;
    }

    /// <summary>How far from 'from' towards 'to' the camera can go before it touches something solid
    /// (the full distance = nothing in the way; the terrain counts too).</summary>
    static float Clearance(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        float len = d.magnitude;
        if (len < 0.001f) return 0f;
        float free = len;
        foreach (var h in Physics.SphereCastAll(from, CamRadius, d / len, len, ~0, QueryTriggerInteraction.Ignore))
            if (Scenery(h.collider) && h.distance < free) free = h.distance;
        Terrain tr = Terrain.activeTerrain;
        if (tr != null)
            for (int i = 1; i <= 12; i++)
            {
                float k = i / 12f * free;
                Vector3 p = from + d / len * k;
                if (p.y < tr.SampleHeight(p) + tr.transform.position.y + 0.3f) { free = Mathf.Max(0f, k - len / 12f); break; }
            }
        return free;
    }

    /// <summary>Something solid between 'from' and 'to', or around 'to'.</summary>
    static bool Blocked(Vector3 from, Vector3 to)
    {
        if (Clearance(from, to) < (to - from).magnitude - 0.01f) return true;
        foreach (var c in Physics.OverlapSphere(to, CamRadius, ~0, QueryTriggerInteraction.Ignore))
            if (Scenery(c)) return true;
        return false;
    }

    /// <summary>The side shot: the preferred one if its view is clear, else the first clear one turning round the
    /// action, coming closer and higher. Nothing fully clear: the angle with the longest clear view, the camera stopping
    /// short of what is in the way (never inside it).</summary>
    static Vector3 PickShot(Vector3 centre, Vector3 look, Vector3 side, Vector3 fwd, FinisherData f, Vector3[] targets)
    {
        float[] yaws = { 0f, 20f, -20f, 40f, -40f, 60f, -60f, 80f, -80f };
        float[] dists = { 1f, 0.85f, 0.7f };
        float[] heights = { 0f, 0.5f, 1.1f, 2f, 3.5f };
        Vector3 drift = fwd * f.shotDrift;
        Vector3 best = Vector3.zero; float bestScore = -1f;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        ProbeBegin();
        try
        {
            foreach (float h in heights)
                foreach (float dm in dists)
                    foreach (float yaw in yaws)
                        foreach (Vector3 s in new[] { side, -side })
                        {
                            Vector3 dir = Quaternion.AngleAxis(yaw, Vector3.up) * s;
                            Vector3 p = centre + dir * f.shotDistance * dm + Vector3.up * (f.shotHeight + h);
                            float free = Clearance(look, p);
                            bool clear = !Blocked(look, p) && !Blocked(look + drift, p + drift);
                            if (!clear && free < MinShot + 0.25f) continue;                                  // too close to the bodies
                            if (!clear) p = look + (p - look).normalized * (free - 0.25f);                    // spring arm
                            if (watch.ElapsedMilliseconds > ProbeBudgetMs) { if (clear && bestScore < 0f) return p; continue; }
                            // what is really drawn: meshes without a collider (static-batched rocks), terrain trees...
                            float seen = Seen(p, look, targets, f.shotFov) * (Inside(p, look) ? 0f : 1f);
                            if (clear && seen >= 0.999f) return p;
                            float score = seen * 10f + (clear ? 1f : 0f) + Mathf.Min(free, f.shotDistance) * 0.2f;
                            if (score > bestScore) { bestScore = score; best = p; }
                        }
        }
        finally { ProbeEnd(); }
        return bestScore >= 0f ? best : centre + side * f.shotDistance + Vector3.up * (f.shotHeight + 3.5f);
    }

    // ---- render probe: a tiny off-screen camera that draws only the scenery (no units, tiles, effects, UI)
    const int ProbeW = 16, ProbeH = 16, ProbeBudgetMs = 150;
    const float MinShot = 2.4f;
    static readonly Color ProbeKey = new Color(1f, 0f, 1f, 1f);
    static Camera _probe;
    static RenderTexture _probeRT;
    static Texture2D _probeTex;
    static readonly List<Renderer> _probeHidden = new List<Renderer>();

    static void ProbeBegin()
    {
        if (_probe == null)
        {
            var go = new GameObject("FinisherProbe") { hideFlags = HideFlags.HideAndDontSave };
            _probe = go.AddComponent<Camera>();
            _probe.enabled = false;
            _probe.clearFlags = CameraClearFlags.SolidColor;
            _probe.backgroundColor = ProbeKey;
            _probe.allowHDR = false; _probe.allowMSAA = false;
            _probe.nearClipPlane = 0.05f;
            var ad = go.AddComponent<UniversalAdditionalCameraData>();
            ad.renderShadows = false; ad.renderPostProcessing = false;
            ad.antialiasing = AntialiasingMode.None;
            ad.requiresColorTexture = false; ad.requiresDepthTexture = false;
        }
        if (_probeRT == null) { _probeRT = new RenderTexture(ProbeW, ProbeH, 24, RenderTextureFormat.ARGB32) { hideFlags = HideFlags.HideAndDontSave }; _probeRT.Create(); }
        if (_probeTex == null) _probeTex = new Texture2D(ProbeW, ProbeH, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
        _probe.targetTexture = _probeRT;
        _probe.aspect = (float)ProbeW / ProbeH;
        int mask = Camera.main != null ? Camera.main.cullingMask : ~0;
        int ui = LayerMask.NameToLayer("UI"); if (ui >= 0) mask &= ~(1 << ui);
        _probe.cullingMask = mask;
        _probeHidden.Clear();
        foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
        {
            if (!r.enabled || r.forceRenderingOff) continue;
            bool scenery = r is MeshRenderer && r.GetComponentInParent<Unit>() == null && r.GetComponentInParent<GridTile>() == null
                           && !r.name.Contains("BloodStain") && !r.name.Contains("BloodSplat");
            if (scenery) continue;
            r.forceRenderingOff = true;
            _probeHidden.Add(r);
        }
    }

    static void ProbeEnd()
    {
        foreach (var r in _probeHidden) if (r != null) r.forceRenderingOff = false;
        _probeHidden.Clear();
        if (_probe != null) _probe.targetTexture = null;
    }

    static void ProbeRender(Vector3 from, Vector3 to, float fov, float far)
    {
        _probe.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
        _probe.fieldOfView = fov;
        _probe.farClipPlane = Mathf.Max(_probe.nearClipPlane + 0.05f, far);
        var req = new UniversalRenderPipeline.SingleCameraRequest { destination = _probeRT };
        if (UnityEngine.Rendering.RenderPipeline.SupportsRenderRequest(_probe, req)) UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(_probe, req);
        else _probe.Render();
        var prev = RenderTexture.active;
        RenderTexture.active = _probeRT;
        _probeTex.ReadPixels(new Rect(0, 0, ProbeW, ProbeH), 0, 0, false);
        RenderTexture.active = prev;
    }

    static bool IsKey(Color32 c) => c.r > 220 && c.g < 40 && c.b > 220;

    /// <summary>Share of the target points (the two bodies) nothing drawn stands in front of, seen from the shot:
    /// one narrow render per point, cut off just before it (so the ground behind it never counts).</summary>
    static float Seen(Vector3 cam, Vector3 look, Vector3[] targets, float fov)
    {
        int ok = 0;
        foreach (var q in targets)
        {
            float d = Vector3.Distance(cam, q);
            if (d < 0.5f) continue;
            ProbeRender(cam, q, 3f, d - 0.4f);
            Color32[] px = _probeTex.GetPixels32();
            int free = 0;
            foreach (var c in px) if (IsKey(c)) free++;
            if (free >= px.Length * 0.6f) ok++;
        }
        return ok / (float)targets.Length;
    }

    /// <summary>The shot is inside a rock / wall: seen from the action, a surface stands between (backfaces don't draw from inside).</summary>
    static bool Inside(Vector3 cam, Vector3 look)
    {
        float d = Vector3.Distance(look, cam);
        ProbeRender(look, cam, 10f, d + 0.3f);
        Color32[] px = _probeTex.GetPixels32();
        int hit = 0;
        for (int y = ProbeH / 4; y < ProbeH * 3 / 4; y++)
            for (int x = ProbeW / 4; x < ProbeW * 3 / 4; x++)
                if (!IsKey(px[y * ProbeW + x])) hit++;
        return hit > 1;
    }

    /// <summary>The flight's curve: lifted higher until no sample of it is inside the scenery.</summary>
    static void ClearPath(Vector3 a, ref Vector3 c1, ref Vector3 c2, Vector3 d, Vector3 look)
    {
        ProbeBegin();
        try
        {
            for (int tries = 0; tries < 4 && (PathBlocked(a, c1, c2, d) || PathThroughScenery(a, c1, c2, d, look)); tries++)
            {
                c1 += Vector3.up * 2f; c2 += Vector3.up * 2f;
            }
        }
        finally { ProbeEnd(); }
    }

    /// <summary>The flight passes through / behind a drawn rock or wall (no collider needed): seen from the action.</summary>
    static bool PathThroughScenery(Vector3 a, Vector3 c1, Vector3 c2, Vector3 d, Vector3 look)
    {
        for (int i = 3; i <= 13; i += 2)
        {
            Vector3 p = Bezier(a, c1, c2, d, i / 16f);
            if (Vector3.Distance(p, look) > 1f && Inside(p, look)) return true;
        }
        return false;
    }

    static bool PathBlocked(Vector3 a, Vector3 c1, Vector3 c2, Vector3 d)
    {
        Vector3 prev = a;
        for (int i = 1; i <= 16; i++)
        {
            Vector3 p = Bezier(a, c1, c2, d, i / 16f);
            if (i > 1 && i < 16 && Blocked(prev, p)) return true;
            prev = p;
        }
        return false;
    }

    /// <summary>Colliders the action stands inside (a rock group's coarse box) do not count as walls.</summary>
    static void MarkAround(params Vector3[] keepOut)
    {
        _around.Clear();
        foreach (Vector3 q in keepOut)
            foreach (var c in Physics.OverlapSphere(q, 0.05f, ~0, QueryTriggerInteraction.Ignore)) _around.Add(c);
    }

    static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
    {
        float u = 1f - t;
        return u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
    }

    static float EaseInOut(float t) => t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;

    static Vector3 Hips(Animator a)
    {
        Transform h = a != null ? a.GetBoneTransform(HumanBodyBones.Hips) : null;
        return h != null ? h.position : (a != null ? a.transform.position : Vector3.zero);
    }

    /// <summary>Watches a dying body's knees and plays the fall sound so its start lands as they reach the ground
    /// (lead = the silence at the head of the sound, looked ahead along the knees' fall).</summary>
    static IEnumerator KneesDown(Animator a, Transform root, AudioClip clip, float volume, float lead, Action done)
    {
        Transform l = a != null ? a.GetBoneTransform(HumanBodyBones.LeftLowerLeg) : null;
        Transform r = a != null ? a.GetBoneTransform(HumanBodyBones.RightLowerLeg) : null;
        if (l == null || r == null || root == null) { Play2D(clip, volume); done?.Invoke(); yield break; }
        float Knee() => Mathf.Min(l.position.y, r.position.y) - root.position.y;
        float level = Mathf.Max(0.06f, Knee() * 0.25f);                            // a standing knee ~0.46 m → kneeling ~0.11 m
        float prev = Knee(), waited = 0f;
        while (waited < 4f && root != null)
        {
            yield return null;
            float dt = Time.deltaTime;
            waited += dt;
            float h = Knee();
            float v = dt > 0f ? Mathf.Min(0f, (h - prev) / dt) : 0f;               // only a falling knee looks ahead
            prev = h;
            if (h + v * lead <= level) break;
        }
        Play2D(clip, volume);
        done?.Invoke();
    }

    static IEnumerator HitStop(float seconds, Camera cam = null, float shake = 0f)
    {
        if (seconds <= 0f) yield break;
        float before = Time.timeScale;
        Time.timeScale = 0.02f;
        if (cam == null || shake <= 0f) yield return new WaitForSecondsRealtime(seconds);
        else
        {
            // the world stands still, the screen shakes (a heavy blow)
            Vector3 p0 = cam.transform.position;
            for (float e = 0f; e < seconds; e += Time.unscaledDeltaTime)
            {
                float a = shake * (1f - 0.5f * e / seconds);
                cam.transform.position = p0 + cam.transform.right * (Mathf.PerlinNoise(Time.unscaledTime * 45f, 3f) - 0.5f) * 2f * a
                                            + cam.transform.up * (Mathf.PerlinNoise(3f, Time.unscaledTime * 45f) - 0.5f) * 2f * a;
                yield return null;
            }
            cam.transform.position = p0;
        }
        Time.timeScale = before;
    }

    /// <summary>The first blow's throw (FinisherData.contactLift): height above the ground dt clip seconds after it.</summary>
    static float LiftAt(FinisherData f, float dt)
    {
        float tp = Mathf.Max(0.05f, f.contactLiftPeak), q = (dt - tp) / tp;
        return dt <= 0f ? 0f : Mathf.Max(0f, f.contactLift * (1f - q * q));
    }

    /// <summary>How far the victim can fly back (stops short of a wall) and how high the ground is where it lands.</summary>
    static void KnockbackRoom(Unit attacker, Unit victim, Vector3 fwd, float want, float groundY, out float dist, out float landDy)
    {
        dist = want; landDy = 0f;
        bool Ours(Collider c) => c.isTrigger || c.GetComponentInParent<Unit>() != null;
        Vector3 from = victim.transform.position + Vector3.up * 1.0f;
        float best = float.MaxValue;
        foreach (var h in Physics.SphereCastAll(from, 0.25f, fwd, want + 0.4f, ~0, QueryTriggerInteraction.Ignore))
            if (!Ours(h.collider) && h.distance > 0.01f && h.distance < best) best = h.distance;
        if (best < float.MaxValue) dist = Mathf.Max(0f, best - 0.4f);
        Vector3 land = victim.transform.position + fwd * dist;
        var tile = GridManager.Instance != null ? GridManager.Instance.GetTileFromWorldPosition(land) : null;
        if (tile != null) { landDy = tile.transform.position.y - groundY; if (Mathf.Abs(landDy) <= 1.5f) return; landDy = 0f; }
        float bestY = float.MaxValue;
        foreach (var h in Physics.RaycastAll(land + Vector3.up * 2.5f, Vector3.down, 5f, ~0, QueryTriggerInteraction.Ignore))
            if (!Ours(h.collider) && h.distance < bestY) { bestY = h.distance; landDy = h.point.y - groundY; }
        if (Mathf.Abs(landDy) > 1.5f) landDy = 0f;
    }

    /// <summary>The swing trail: oriented on the attacker's facing, it rides along with its hips while it plays.</summary>
    static void Trail(FinisherData f, Animator a, Vector3 fwd) =>
        Trail(f.trailEffect, f.trailRotation, f.trailTilt, f.trailHeight, 0f, f.trailScale, f.trailSpeed, f.trailCut, a, fwd);

    static void Trail(GameObject fx, Vector3 rotation, float tilt, float height, float ahead, float scale, float speed, float cut, Animator a, Vector3 fwd)
    {
        if (a == null || fx == null) return;
        Transform hips = a.GetBoneTransform(HumanBodyBones.Hips);
        Vector3 feet = a.transform.position;
        Func<Vector3> at = () => { Vector3 h = hips != null ? hips.position : feet; return new Vector3(h.x, feet.y + height, h.z) + fwd * ahead; };
        var go = SkillPresentation.PlayVfx(fx, at(), Quaternion.LookRotation(fwd) * Quaternion.AngleAxis(tilt, Vector3.forward) * Quaternion.Euler(rotation), scale);
        if (go == null) return;
        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>()) { var m = ps.main; m.simulationSpeed *= speed; }
        if (CombatSystem.Instance != null) CombatSystem.Instance.StartCoroutine(Follow(go, at, cut));
    }

    // rides along; after 'cut' seconds (game time, like the clip) the trail fades out over a few frames
    static IEnumerator Follow(GameObject go, Func<Vector3> at, float cut)
    {
        const float fade = 0.07f;
        var systems = go.GetComponentsInChildren<ParticleSystem>();
        var buf = new ParticleSystem.Particle[8];
        for (float e = 0f; go != null; e += Time.deltaTime)
        {
            go.transform.position = at();
            if (cut > 0f && e >= cut)
            {
                float k = 1f - Mathf.Clamp01((e - cut) / fade);
                foreach (var ps in systems)
                {
                    if (ps == null) continue;
                    int n = ps.GetParticles(buf);
                    for (int i = 0; i < n; i++)
                    {
                        if (k <= 0f) { buf[i].remainingLifetime = 0f; continue; }
                        Color32 c = buf[i].startColor; c.a = (byte)(c.a * k); buf[i].startColor = c;
                    }
                    ps.SetParticles(buf, n);
                }
                if (k <= 0f) { UnityEngine.Object.Destroy(go); yield break; }
            }
            yield return null;
        }
    }

    /// <summary>The weapon's impact on the victim at the killing blow (facing the attacker).</summary>
    /// <summary>The attack clip its Animator plays now (or blends into) and the time of its first hit event (OnHit...).</summary>
    static bool AttackHit(Animator an, out AnimationClip clip, out float hit)
    {
        clip = null; hit = 0f;
        if (an == null) return false;
        for (int k = 0; k < 2; k++)
        {
            if (k == 1 && !an.IsInTransition(0)) break;
            var ci = k == 1 ? an.GetNextAnimatorClipInfo(0) : an.GetCurrentAnimatorClipInfo(0);
            if (ci.Length == 0 || ci[0].clip == null) continue;
            float h = float.MaxValue;
            foreach (var ev in ci[0].clip.events) if (ev.functionName.StartsWith("OnHit") && ev.time < h) h = ev.time;
            if (h < float.MaxValue) { clip = ci[0].clip; hit = h; return true; }
        }
        return false;
    }

    /// <summary>How far (m, along fwd from the unit's root) the middle of its weapon (the meshes under the right hand)
    /// is at clip time t - where a blade meets the body. Samples the clip on the rig for a moment: the Animator puts its
    /// own pose back the same frame.</summary>
    static float WeaponReach(Unit u, Animator an, AnimationClip clip, float t, Vector3 fwd)
    {
        Transform at = an.transform; Vector3 lp = at.localPosition; Quaternion lr = at.localRotation;
        clip.SampleAnimation(an.gameObject, t);
        at.localPosition = lp; at.localRotation = lr;
        Transform hand = an.GetBoneTransform(HumanBodyBones.RightHand);
        Vector3 root = u.transform.position;
        if (hand == null) return 0.9f;
        float best = Vector3.Dot(hand.position - root, fwd) + 0.25f;          // no weapon mesh: a fist / short blade
        bool any = false;
        foreach (var mf in hand.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null || !mf.gameObject.activeInHierarchy) continue;
            var r = mf.GetComponent<Renderer>(); if (r == null || !r.enabled) continue;
            float d = Vector3.Dot(mf.transform.TransformPoint(mf.sharedMesh.bounds.center) - root, fwd);
            best = any ? Mathf.Max(best, d) : d; any = true;
        }
        return best;
    }

    /// <summary>Its Animator's attack clip (now or the one it blends into) is past its first hit event (OnHit...).</summary>
    static bool PastHit(Animator an)
    {
        if (an == null) return false;
        for (int k = 0; k < 2; k++)
        {
            bool next = k == 1;
            if (next && !an.IsInTransition(0)) break;
            var st = next ? an.GetNextAnimatorStateInfo(0) : an.GetCurrentAnimatorStateInfo(0);
            var ci = next ? an.GetNextAnimatorClipInfo(0) : an.GetCurrentAnimatorClipInfo(0);
            if (ci.Length == 0 || ci[0].clip == null) continue;
            AnimationClip c = ci[0].clip;
            float hit = float.MaxValue;
            foreach (var ev in c.events) if (ev.functionName.StartsWith("OnHit") && ev.time < hit) hit = ev.time;
            if (hit < float.MaxValue && st.normalizedTime * c.length >= hit) return true;
        }
        return false;
    }

    /// <summary>Any of the unit's body meshes inside the camera's view.</summary>
    static bool InShot(Camera cam, Unit u)
    {
        if (cam == null) return false;
        Plane[] planes = GeometryUtility.CalculateFrustumPlanes(cam);
        foreach (var r in u.GetComponentsInChildren<SkinnedMeshRenderer>())
            if (r.enabled && GeometryUtility.TestPlanesAABB(planes, r.bounds)) return true;
        return false;
    }

    /// <summary>A living party member (not the attacker) with a humanoid rig, picked at random; null if none.</summary>
    static Unit PickHelper(Unit attacker, Unit victim)
    {
        var list = new List<Unit>();
        foreach (Unit u in UnityEngine.Object.FindObjectsByType<Unit>(FindObjectsInactive.Exclude))
        {
            if (u == attacker || u == victim || u.Team != attacker.Team || !u.IsAlive || !u.gameObject.activeInHierarchy) continue;
            var an = u.GetComponentInChildren<Animator>();
            if (an != null && an.isHuman) list.Add(u);
        }
        return list.Count == 0 ? null : list[UnityEngine.Random.Range(0, list.Count)];
    }

    static void HitEffect(FinisherData f, Unit victim, Unit attacker)
    {
        if (f.hitEffect == null || victim == null) return;
        Vector3 at = victim.transform.position + Vector3.up * f.hitEffectHeight;
        Vector3 d = attacker != null ? attacker.transform.position - victim.transform.position : -victim.transform.forward;
        d.y = 0f;
        SkillPresentation.PlayVfx(f.hitEffect, at, d.sqrMagnitude > 0.001f ? Quaternion.LookRotation(d) : Quaternion.identity, f.hitEffectScale);
    }

    static void SpawnBlood(FinisherData f, Actor a, Animator va, Vector3 fwd, Camera cam, float amount = -1f, float ground = -1f)
    {
        if (f.bloodPrefab == null) return;
        if (va == null) return;
        Transform bone = va.GetBoneTransform(f.bloodBone) ?? va.GetBoneTransform(HumanBodyBones.Head);
        if (bone == null) return;
        // the spray leaves the throat towards the attacker's side and along the cut (the blade crosses right to left)
        Transform hand = a.anim.GetBoneTransform(HumanBodyBones.RightHand);
        Vector3 across = hand != null ? Vector3.ProjectOnPlane(hand.position - bone.position, Vector3.up) : Vector3.zero;
        Vector3 toCam = cam != null ? Vector3.ProjectOnPlane(cam.transform.position - bone.position, Vector3.up).normalized : Vector3.zero;
        Vector3 dir = (-fwd * 0.55f + toCam * 0.6f + Vector3.up * 0.3f + across.normalized * 0.15f).normalized;   // out of the throat, towards the lens
        var b = BloodSpurt.Spawn(f.bloodPrefab, bone, Vector3.up * f.bloodUp - fwd * 0.05f, dir, amount > 0f ? amount : f.bloodAmount);
        if (b != null) b.SplatOnGround(ground >= 0f ? ground : f.bloodGroundSize, f.bloodGroundReach, f.bloodGroundDelay, va.gameObject);
    }

    static void FadeOthersInView(Camera cam, Unit a, Unit v, Dictionary<Unit, UnitGhost> ghosts)
    {
        if (cam == null) return;
        Plane[] planes = GeometryUtility.CalculateFrustumPlanes(cam);
        foreach (Unit u in UnityEngine.Object.FindObjectsByType<Unit>(FindObjectsInactive.Exclude))
        {
            if (u == a || u == v || ghosts.ContainsKey(u) || !u.gameObject.activeInHierarchy) continue;
            var b = new Bounds(u.transform.position + Vector3.up * 0.9f, new Vector3(0.9f, 1.9f, 0.9f));
            if (GeometryUtility.TestPlanesAABB(planes, b)) ghosts[u] = UnitGhost.FadeOut(u, 0.35f);
        }
    }

    static void Play2D(AudioClip clip, float volume)
    {
        if (clip != null) UiSounds.PlayClip(clip, volume);
    }

    // every battle overlay goes away during the cutscene (turned back on exactly as it was)
    static List<Canvas> HideBattleUI()
    {
        var list = new List<Canvas>();
        foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude))
        {
            if (!c.isRootCanvas || !c.enabled) continue;
            if (c.sortingOrder >= 500) continue;                 // faders / loading / system overlays stay
            c.enabled = false; list.Add(c);
        }
        return list;
    }

    // the tile selector, the target arrow, rings / decals on the two: hidden (turned back on as they were)
    static List<Renderer> HideMarkers(Unit a, Unit v)
    {
        var list = new List<Renderer>();
        void Off(Renderer r) { if (r != null && r.enabled) { r.enabled = false; list.Add(r); } }
        foreach (var m in UnityEngine.Object.FindObjectsByType<TileMarkerController>(FindObjectsInactive.Exclude))
            foreach (var r in m.GetComponentsInChildren<Renderer>()) Off(r);
        foreach (var m in UnityEngine.Object.FindObjectsByType<ArrowController>(FindObjectsInactive.Exclude))
            foreach (var r in m.GetComponentsInChildren<Renderer>()) Off(r);
        foreach (Unit u in new[] { a, v })
            if (u != null)
                foreach (var r in u.GetComponentsInChildren<Renderer>())
                    if (r is SpriteRenderer || r is LineRenderer) Off(r);
        return list;
    }

    // anything that pops up meanwhile (the damage number, the crit word) stays hidden too
    static void HideNewUI(List<Canvas> list)
    {
        foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude))
        {
            if (!c.isRootCanvas || !c.enabled || c.sortingOrder >= 400 || list.Contains(c)) continue;
            if (c.GetComponentInParent<UnitGhost>() != null) continue;
            c.enabled = false; list.Add(c);
        }
    }

    static void ShowBattleUI(List<Canvas> list) { foreach (var c in list) if (c != null) c.enabled = true; }

    // ------------------------------------------------------------------ cinema bars / flash / vignette

    class Cinema
    {
        GameObject _go; RectTransform _top, _bottom; UnityEngine.UI.Image _flash, _vignette; float _barH = 120f;
        public float VignetteLevel { get; private set; }

        public static Cinema Open()
        {
            var c = new Cinema();
            var prefab = Resources.Load<GameObject>(CinemaResource);
            if (prefab == null) return c;
            c._go = UnityEngine.Object.Instantiate(prefab); c._go.name = "FinisherCinema";
            c._top = c._go.transform.Find("Top") as RectTransform;
            c._bottom = c._go.transform.Find("Bottom") as RectTransform;
            c._flash = c._go.transform.Find("Flash")?.GetComponent<UnityEngine.UI.Image>();
            c._vignette = c._go.transform.Find("Vignette")?.GetComponent<UnityEngine.UI.Image>();
            if (c._top != null) c._barH = c._top.sizeDelta.y;
            c.Bars(0f); c.Vignette(0f);
            if (c._flash != null) c._flash.color = Color.clear;
            return c;
        }

        public void Bars(float k)
        {
            k = Mathf.SmoothStep(0f, 1f, k);
            if (_top != null) _top.anchoredPosition = new Vector2(0f, _barH * (1f - k));
            if (_bottom != null) _bottom.anchoredPosition = new Vector2(0f, -_barH * (1f - k));
        }

        public void Vignette(float k)
        {
            VignetteLevel = k;
            if (_vignette != null) { Color c = _vignette.color; c.a = k; _vignette.color = c; }
        }

        public void Flash(Color c)
        {
            if (_flash == null || _go == null) return;
            CombatSystem.Instance?.StartCoroutine(FlashRoutine(_flash, c));
        }

        static IEnumerator FlashRoutine(UnityEngine.UI.Image img, Color c)
        {
            for (float t = 0f; t < 0.45f && img != null; t += Time.unscaledDeltaTime)
            {
                Color x = c; x.a = c.a * (1f - t / 0.45f); img.color = x;
                yield return null;
            }
            if (img != null) img.color = Color.clear;
        }

        /// <summary>A camera exposure flash: the exposure jumps 'stops' up and comes back over 'seconds'.</summary>
        public void Exposure(Camera cam, float stops, float seconds) => CameraExposureFlash.Play(stops, seconds, cam);

        public void Close() { if (_go != null) UnityEngine.Object.Destroy(_go); }
    }
}

