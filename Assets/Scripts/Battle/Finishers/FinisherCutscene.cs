using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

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
        if (dist != 1) return null;
        if (Mathf.Abs(attacker.transform.position.y - victim.transform.position.y) > 0.35f) return null;   // a step / cliff between them
        Animator aa = attacker.GetComponentInChildren<Animator>(), va = victim.GetComponentInChildren<Animator>();
        if (aa == null || va == null || !aa.isHuman || !va.isHuman) return null;
        var ok = new List<FinisherData>();
        foreach (var f in list) if (f != null && f.attackerClip != null && f.victimClip != null) ok.Add(f);
        return ok.Count == 0 ? null : ok[UnityEngine.Random.Range(0, ok.Count)];
    }

    // ------------------------------------------------------------------ one actor (its own playable graph)

    class Actor
    {
        public Unit unit; public Animator anim; public PlayableGraph graph; public AnimationPlayableOutput output;
        public AnimationMixerPlayable mixer; public AnimationClipPlayable step, main; bool rootMotion;

        public Actor(Unit u, AnimationClip stepClip, AnimationClip mainClip)
        {
            unit = u; anim = u.GetComponentInChildren<Animator>();
            rootMotion = anim.applyRootMotion; anim.applyRootMotion = false;
            graph = PlayableGraph.Create("Finisher_" + u.name);
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            output = AnimationPlayableOutput.Create(graph, "Finisher", anim);
            mixer = AnimationMixerPlayable.Create(graph, 2);
            if (stepClip != null) { step = AnimationClipPlayable.Create(graph, stepClip); graph.Connect(step, 0, mixer, 0); }
            main = AnimationClipPlayable.Create(graph, mainClip);
            main.SetApplyFootIK(true);
            graph.Connect(main, 0, mixer, 1);
            mixer.SetInputWeight(0, stepClip != null ? 1f : 0f);
            mixer.SetInputWeight(1, stepClip != null ? 0f : 1f);
            main.Pause(); main.SetTime(0);
            output.SetSourcePlayable(mixer);
            output.SetWeight(0f);
            graph.Play();
        }

        public void StartMain() { main.SetTime(0); main.Play(); }
        public float MainTime => (float)main.GetTime();
        public void Weight(float w) { if (graph.IsValid()) output.SetWeight(w); }
        public void Blend(float toMain) { if (!graph.IsValid()) return; mixer.SetInputWeight(0, 1f - toMain); mixer.SetInputWeight(1, toMain); }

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
        Vector3 fwd = V - P; fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.0001f) fwd = attacker.transform.forward;
        fwd.Normalize();
        Vector3 S = V - fwd * f.distance; S.y = P.y;                    // the attacker's start point for the clips
        Quaternion faceA = Quaternion.LookRotation(fwd), faceV = Quaternion.LookRotation(-fwd);
        Quaternion victimRot0 = victim.transform.rotation;
        float stepDist = Vector3.Distance(new Vector3(P.x, 0f, P.z), new Vector3(S.x, 0f, S.z));
        float stepSecs = f.stepClip != null ? stepDist / Mathf.Max(0.1f, f.stepSpeed) : 0.45f;

        // ---- the shot: from the side, on the side with a clear view (the camera's own side first)
        Vector3 camPos0 = cam != null ? cam.transform.position : P, camFwd0 = cam != null ? cam.transform.forward : fwd;
        Quaternion camRot0 = cam != null ? cam.transform.rotation : Quaternion.identity;
        float fov0 = cam != null ? cam.fieldOfView : 40f;
        Vector3 centre = S + fwd * (f.distance * 0.62f); centre.y = V.y;      // the action happens between the two, nearer the victim
        Vector3 look = centre + Vector3.up * f.lookHeight;
        Vector3 side = Vector3.Cross(Vector3.up, fwd);
        if (Vector3.Dot(side, camPos0 - centre) < 0f) side = -side;
        Vector3 shot = ShotPos(centre, side, f);
        if (Blocked(look, shot) && !Blocked(look, ShotPos(centre, -side, f))) { side = -side; shot = ShotPos(centre, side, f); }
        Quaternion shotRot = Quaternion.LookRotation(look - shot);

        // ---- cinema on
        if (cc != null) cc.enabled = false;
        var hiddenCanvases = HideBattleUI();
        Cinema cinema = Cinema.Open();
        var ghosts = new Dictionary<Unit, UnitGhost>();
        Play2D(f.whooshSound, f.volume);

        // ---- the actors
        FinishingBlow.ReleaseKneel(victim);
        var A = new Actor(attacker, f.stepClip, f.attackerClip);
        var Vi = new Actor(victim, null, f.victimClip);

        // ---- 2. the flight + the step back + the victim gets up
        float pre = Mathf.Max(f.arcSeconds, stepSecs + 0.35f);
        Vector3 c1 = camPos0 + Vector3.up * 2.2f + (centre - camPos0) * 0.15f + side * 1.5f;    // rises and swings out
        Vector3 c2 = shot + side * 2.2f + Vector3.up * 1.4f - fwd * 0.6f;                      // comes in from further out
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
            FadeOthersInView(cam, attacker, victim, ghosts);

            // the two turn to each other; the attacker backs off to its start point
            float turn = Mathf.SmoothStep(0f, 1f, e / 0.3f);
            attacker.transform.rotation = Quaternion.Slerp(rotA0, faceA, turn);
            victim.transform.rotation = Quaternion.Slerp(rotV0, faceV, turn);
            float w = Mathf.Clamp01((e - 0.05f) / stepSecs);
            attacker.transform.position = Vector3.Lerp(P, S, f.stepClip != null ? w : Mathf.SmoothStep(0f, 1f, w));
            A.Weight(Mathf.SmoothStep(0f, 1f, e / 0.25f));
            A.Blend(Mathf.SmoothStep(0f, 1f, (e - stepSecs) / 0.3f));          // the walk back settles into the stance
            Vi.Weight(Mathf.SmoothStep(0f, 1f, e / 0.55f));                       // up off its knees
            yield return null;
        }
        attacker.transform.SetPositionAndRotation(S, faceA);
        victim.transform.rotation = faceV;
        A.Blend(1f); A.Weight(1f); Vi.Weight(1f);
        if (cam != null) { cam.transform.SetPositionAndRotation(shot, shotRot); cam.fieldOfView = f.shotFov; }

        // ---- 3. the move
        A.StartMain(); Vi.StartMain();
        Vector3 hipsStart = Hips(A.anim);
        bool contact = false, killed = false, down = false;
        float length = f.attackerClip.length;
        float shake = 0f, shakeAmp = 0f, push = 0f, slowLeft = 0f;
        Vector3 drift = fwd * 0.25f;                                               // the shot creeps along with the action
        float clock = 0f;
        while (clock < length + f.holdAfter)
        {
            clock += Time.deltaTime;                                               // game time: follows the slow motion
            float t = A.MainTime;
            HideNewUI(hiddenCanvases);
            if (!contact && t >= f.contactTime)
            {
                contact = true;
                Play2D(f.contactSound, f.volume);
                shake = 0.22f; shakeAmp = 0.06f;
                yield return HitStop(f.contactHitStop);
            }
            if (!killed && t >= f.killTime)
            {
                killed = true; struck = true;
                strike?.Invoke();
                Play2D(f.killSound, f.volume);
                SpawnBlood(f, A, Vi, fwd, cam);
                cinema.Flash(new Color(0.8f, 0.04f, 0.04f, 0.22f));
                cinema.Vignette(0.75f);
                shake = 0.18f; shakeAmp = 0.035f;
                slowLeft = f.killSlowSeconds;
            }
            if (!down && t >= f.downTime)
            {
                down = true;
                Play2D(f.downSound, f.volume * 0.8f);
                shake = 0.2f; shakeAmp = 0.03f;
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
        if (!struck) strike?.Invoke();                                             // never leave the victim alive by mistake

        // ---- 4. back: the attacker blends out of the clip (its body stays put), walks home; the camera flies back
        Vector3 e2 = Hips(A.anim) - hipsStart; e2.y = 0f;
        Vector3 bodyEnd = S + e2;
        Vector3 shotNow = cam != null ? cam.transform.position : shot;
        Quaternion shotRotNow = cam != null ? cam.transform.rotation : shotRot;
        Vector3 r1 = shotNow + side * 1.8f + Vector3.up * 1.6f, r2 = camPos0 + Vector3.up * 1.8f + side * 1.0f;
        Vi.Keep();
        float back = Mathf.Max(f.returnSeconds, 0.9f);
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
            cinema.Vignette(Mathf.Lerp(0.35f, 0f, k));

            // blend out over the first 0.4 s: transform + pose offset keep the body where it is
            float w = 1f - Mathf.SmoothStep(0f, 1f, e / 0.4f);
            A.Weight(w);
            Vector3 body = S + e2 * (1f - w);
            // then home to its tile
            float home = Mathf.SmoothStep(0f, 1f, (e - 0.35f) / Mathf.Max(0.2f, back - 0.45f));
            attacker.transform.position = Vector3.Lerp(body, P, home);
            attacker.transform.rotation = Quaternion.Slerp(faceA, attackerRot0, home);
            yield return null;
        }
        A.Release();
        attacker.transform.SetPositionAndRotation(P, attackerRot0);
        if (cam != null) { cam.transform.SetPositionAndRotation(camPos0, camRot0); cam.fieldOfView = fov0; }
        if (cc != null) cc.enabled = true;

        foreach (var g in ghosts.Values) if (g != null) g.FadeIn(0.45f);
        cinema.Close();
        ShowBattleUI(hiddenCanvases);
        Playing = false;
    }

    // ------------------------------------------------------------------ pieces

    static Vector3 ShotPos(Vector3 centre, Vector3 side, FinisherData f) => centre + side * f.shotDistance + Vector3.up * f.shotHeight;

    static bool Blocked(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        foreach (var h in Physics.SphereCastAll(from, 0.2f, d.normalized, d.magnitude, ~0, QueryTriggerInteraction.Ignore))
            if (h.collider.GetComponentInParent<Unit>() == null && h.collider.GetComponentInParent<GridTile>() == null) return true;
        return false;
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

    static IEnumerator HitStop(float seconds)
    {
        if (seconds <= 0f) yield break;
        float before = Time.timeScale;
        Time.timeScale = 0.02f;
        yield return new WaitForSecondsRealtime(seconds);
        Time.timeScale = before;
    }

    static void SpawnBlood(FinisherData f, Actor a, Actor v, Vector3 fwd, Camera cam)
    {
        if (f.bloodPrefab == null) return;
        Transform bone = v.anim.GetBoneTransform(f.bloodBone) ?? v.anim.GetBoneTransform(HumanBodyBones.Head);
        if (bone == null) return;
        // the spray leaves the throat towards the attacker's side and along the cut (the blade crosses right to left)
        Transform hand = a.anim.GetBoneTransform(HumanBodyBones.RightHand);
        Vector3 across = hand != null ? Vector3.ProjectOnPlane(hand.position - bone.position, Vector3.up) : Vector3.zero;
        Vector3 toCam = cam != null ? Vector3.ProjectOnPlane(cam.transform.position - bone.position, Vector3.up).normalized : Vector3.zero;
        Vector3 dir = (-fwd * 0.55f + toCam * 0.6f + Vector3.up * 0.3f + across.normalized * 0.15f).normalized;   // out of the throat, towards the lens
        BloodSpurt.Spawn(f.bloodPrefab, bone, Vector3.up * f.bloodUp - fwd * 0.05f, dir);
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

        public void Close() { if (_go != null) UnityEngine.Object.Destroy(_go); }
    }
}

