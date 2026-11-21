using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Area skills (AbilityData Target Type = Area): the tiles an area covers, and the whole strike on the grid:
/// the user turns to the area and plays its animation, the strike starts (at the archer's release, or after the
/// presentation's delay), the marker and the rain appear, every unit inside gets its own hit roll (hit / crit / miss)
/// as its projectile lands, and the ground effect (if any) stays on the area.
/// Looks come from the skill's SkillPresentation (sections 1, 3, 5); rules from the AbilityData.
/// </summary>
public static class AreaSkillRunner
{
    /// <summary>The tiles of an area around a centre tile (only tiles that exist on the grid).</summary>
    public static List<GridTile> Tiles(GridTile center, int radius, AreaShape shape)
    {
        var tiles = new List<GridTile>();
        if (center == null || GridManager.Instance == null) return tiles;
        radius = Mathf.Max(0, radius);
        for (int dx = -radius; dx <= radius; dx++)
            for (int dy = -radius; dy <= radius; dy++)
            {
                if (shape == AreaShape.Diamond && Mathf.Abs(dx) + Mathf.Abs(dy) > radius) continue;
                GridTile t = GridManager.Instance.GetTile(center.X + dx, center.Y + dy);
                if (t != null) tiles.Add(t);
            }
        return tiles;
    }

    /// <summary>The units an area skill used by 'user' hits on these tiles (enemies; allies too when the skill says so).</summary>
    public static List<Unit> Targets(Unit user, AbilityData ability, List<GridTile> tiles)
    {
        var list = new List<Unit>();
        foreach (GridTile t in tiles)
        {
            Unit u = t.Occupant;
            if (u == null || !u.IsAlive || u == user) continue;
            if (user.IsAlliedWith(u) && (ability == null || !ability.AffectsAllies)) continue;
            list.Add(u);
        }
        return list;
    }

    /// <summary>The whole strike. Run it from a MonoBehaviour (CombatSystem). The cost is already paid.</summary>
    public static IEnumerator Run(Unit user, GridTile center, AbilityData ability, Action onComplete)
    {
        List<GridTile> tiles = Tiles(center, ability.AreaRadius, ability.AreaShape);
        List<Unit> targets = Targets(user, ability, tiles);
        SkillPresentation p = ability.Presentation != null ? ability.Presentation
                            : (user.Data != null ? user.Data.StandardAttack : null);
        float cell = GridManager.Instance != null ? GridManager.Instance.CellSize : 1f;

        // 1) turn to the area
        Vector3 dir = center.transform.position - user.transform.position; dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f)
        {
            Quaternion from = user.transform.rotation, to = Quaternion.LookRotation(dir.normalized);
            for (float t = 0f; t < 0.25f; t += Time.deltaTime)
            {
                user.transform.rotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, t / 0.25f));
                yield return null;
            }
            user.transform.rotation = to;
        }

        // 2) the animation; an archer aims high over the area (her own arrow flies up into the sky)
        var aim = new GameObject("AreaAim").transform;
        aim.position = center.transform.position + Vector3.up * 7f;
        ArrowAnimationAttackEvent archer = user.Visual != null
            ? user.Visual.GetComponentInChildren<ArrowAnimationAttackEvent>(true) : null;
        bool released = false;
        Action onFired = () => released = true;
        if (archer != null) archer.Fired += onFired;

        if (user.Visual != null)
        {
            user.Visual.AttackTarget = aim;
            if (p != null) user.Visual.TriggerAttack(p); else user.Visual.TriggerAttack();
        }
        // the upper body aims at the projectile's angle (e.g. into the sky), from the chosen frame
        SkillChargeEffect.Begin(user, p, aim);           // a charge-and-release effect on the user, if the skill has one
        AimPitchPose pose = null;
        if (p != null && p.aimPitchFromFrame >= 0 && user.Visual != null)
            pose = AimPitchPose.Begin(user.Visual.GetComponentInChildren<Animator>(), aim, p.aimPitchFromFrame,
                                      p.aimPitchUntilFrame, p.aimPitchBlendFrames, p.aimPitchExtraDegrees);
        if (p != null)
        {
            if (p.castVfx != null)
                SkillPresentation.PlayVfx(p.castVfx, SkillPresentation.AnchorPoint(user.transform, p.castVfxAnchor), user.transform.rotation, p.castVfxScale);
            PlaySfx(p.castSound, p.castSoundVolume);
        }

        // 3) the strike starts: at the archer's release, else after the presentation's delay
        bool waitRelease = archer != null && user.Visual != null && user.Visual.ClipsHaveEvent("FireArrow");
        float waited = 0f, delay = p != null ? p.areaStrikeDelay : 0.8f;
        while (waitRelease ? (!released && waited < 8f) : waited < delay) { waited += Time.deltaTime; yield return null; }
        if (archer != null) archer.Fired -= onFired;
        if (waitRelease) yield return new WaitForSeconds(0.35f);   // the arrow goes up first

        // marker on the ground, sized to the area
        if (p != null && p.areaMarkerVfx != null)
        {
            float size = (ability.AreaRadius * 2 + 1) * cell * p.areaMarkerScale;
            GameObject m = SkillPresentation.PlayVfx(p.areaMarkerVfx, center.transform.position + Vector3.up * 0.05f, Quaternion.identity);
            if (m != null) m.transform.localScale = p.areaMarkerVfx.transform.localScale * size;
        }

        // 4) the rain: some arrows strike the units inside (each unit rolls its hit ONCE, before they fall: a dodged
        //    arrow lands on the ground beside it), the rest stick in the ground; they fall out of step, slanted from
        //    the user's side, and stay stuck for a while
        int pending = 0;
        bool rain = p != null && p.areaRainProjectile != null;
        if (rain)
        {
            var rolls = new Dictionary<Unit, HitRoll>();
            foreach (Unit u in targets) rolls[u] = Roll(user, u, ability);
            var applied = new HashSet<Unit>();

            int onTargets = targets.Count == 0 ? 0 : Mathf.Max(targets.Count, p.areaRainOnTargets);
            int total = Mathf.Max(p.areaRainCount, onTargets);
            var assign = new List<Unit>();
            for (int i = 0; i < total; i++) assign.Add(i < onTargets ? targets[i % targets.Count] : null);
            for (int i = 0; i < assign.Count; i++) { int j = UnityEngine.Random.Range(i, assign.Count); (assign[i], assign[j]) = (assign[j], assign[i]); }

            // out of step: random moments over the duration
            var times = new List<float>();
            for (int i = 0; i < total; i++) times.Add(UnityEngine.Random.value * p.areaRainDuration);
            times.Sort();

            Vector3 fromUser = center.transform.position - user.transform.position; fromUser.y = 0f;
            fromUser = fromUser.sqrMagnitude > 0.001f ? fromUser.normalized : user.transform.forward;
            float jit = p.areaRainJitter;
            float clock = 0f;

            for (int n = 0; n < total; n++)
            {
                if (times[n] > clock) { yield return new WaitForSeconds(times[n] - clock); clock = times[n]; }

                Unit unit = assign[n];
                HitRoll roll = unit != null ? rolls[unit] : default;
                Transform stickIn = null;
                Vector3 land;
                if (unit != null && !roll.miss)
                {
                    // in the upper body (it stays stuck in the chest bone, moving with the body)
                    Animator anim = unit.Visual != null ? unit.Visual.GetComponentInChildren<Animator>() : null;
                    Transform chest = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Chest) : null;
                    land = (chest != null ? chest.position : ProjectileFlight.BodyCenter(unit.transform))
                         + new Vector3(UnityEngine.Random.Range(-0.12f, 0.12f), UnityEngine.Random.Range(-0.1f, 0.15f), UnityEngine.Random.Range(-0.12f, 0.12f));
                    stickIn = chest != null ? chest : unit.transform;
                }
                else
                {
                    if (unit != null)
                    {
                        // dodged: beside the unit
                        Vector2 off = UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(0.45f, 0.7f) * cell;
                        land = unit.transform.position + new Vector3(off.x, 0f, off.y);
                    }
                    else
                    {
                        GridTile t = tiles[UnityEngine.Random.Range(0, tiles.Count)];
                        land = t.transform.position + new Vector3(UnityEngine.Random.Range(-0.42f, 0.42f), 0f, UnityEngine.Random.Range(-0.42f, 0.42f)) * cell;
                    }
                    if (DeathAftermath.GroundY(land, out float gy)) land.y = gy;
                }

                float height = p.areaRainHeight * (1f + UnityEngine.Random.Range(-jit, jit));
                float lean = p.areaRainLean * (1f + UnityEngine.Random.Range(-jit, jit));
                Vector3 side = Vector3.Cross(Vector3.up, fromUser) * UnityEngine.Random.Range(-0.6f, 0.6f);
                Vector3 start = land + Vector3.up * height - fromUser * height * lean + side;
                GameObject proj = UnityEngine.Object.Instantiate(p.areaRainProjectile, start, Quaternion.LookRotation(land - start));
                proj.transform.localScale = p.areaRainProjectile.transform.localScale * p.areaRainScale;

                pending++;
                Unit captured = unit; Vector3 at = land; HitRoll r = roll;
                ProjectileFlight flight = ProjectileFlight.LaunchToPoint(proj, land, p.areaRainSpeed * (1f + UnityEngine.Random.Range(-jit, jit)), 0f,
                                                                         p.projectileTipAxis, () =>
                {
                    pending--;
                    if (captured != null && applied.Add(captured)) Apply(user, captured, ability, r, p);
                    else if (captured == null && p.areaRainLandVfx != null)
                        SkillPresentation.PlayVfx(p.areaRainLandVfx, at, Quaternion.identity, p.areaRainLandVfxScale);
                });
                if (flight != null)
                {
                    flight.ArriveWithTip(p.areaRainEmbed);
                    if (p.areaRainStickSeconds > 0f) flight.StickOnArrival(p.areaRainStickSeconds, stickIn);
                }
            }
            float guard = 0f;
            while (pending > 0 && guard < 5f) { guard += Time.deltaTime; yield return null; }
        }
        else
        {
            // no rain: everyone inside is hit together (a little apart, so it reads)
            foreach (Unit u in targets) { Apply(user, u, ability, Roll(user, u, ability), p); yield return new WaitForSeconds(0.08f); }
        }

        // 5) what the ground becomes
        if (ability.GroundEffect != null)
            GroundEffectSystem.Get(user).Place(ability.GroundEffect, tiles, user);

        if (pose == null) UnityEngine.Object.Destroy(aim.gameObject);
        else UnityEngine.Object.Destroy(aim.gameObject, 4f);     // the pose still looks at it until the animation ends

        // 6) let the animation end; the user's turn may go on
        if (user != null && user.Visual != null)
        {
            yield return user.Visual.WaitForTriggeredAnimation();
            if (pose != null) pose.Stop();
            if (user.IsAlive && TurnManager.Instance != null && TurnManager.Instance.CurrentUnit == user)
                yield return user.Visual.ReturnToIdleKeepingTurn();
        }
        yield return new WaitForSeconds(0.4f);
        onComplete?.Invoke();
    }

    struct HitRoll { public bool miss, crit; public int damage; }

    // one unit inside the area: its own hit roll (hit chance / crit of the skill), decided before the arrows fall
    static HitRoll Roll(Unit user, Unit target, AbilityData ability)
    {
        var r = new HitRoll();
        if (user == null || target == null || CombatSystem.Instance == null) { r.miss = true; return r; }
        r.damage = CombatSystem.Instance.CalculateDamage(user, target, out r.crit, out r.miss, ability);
        // (the skill's Damage Multiplier is already in it: CombatResolver)
        return r;
    }

    // ...and when its arrow lands: the damage (or MISS), reaction, effect and sound
    static void Apply(Unit user, Unit target, AbilityData ability, HitRoll r, SkillPresentation p)
    {
        if (user == null || target == null || !target.IsAlive) return;
        if (r.miss)
        {
            Unit.RaiseMiss(target);
            BattleVoices.OnDodged(target);
            target.Visual?.TriggerDodge();
            return;
        }
        if (p != null && p.hitVfx != null)
            SkillPresentation.PlayVfx(p.hitVfx, SkillPresentation.AnchorPoint(target.transform, p.hitVfxAnchor), Quaternion.identity, p.hitVfxScale);
        PlayHitSounds(user, p);
        CameraController.Instance?.Shake(r.crit ? 0.12f : 0.07f, 0.2f, 25f);

        target.Visual?.TriggerHit();
        target.TakeDamage(r.damage, r.crit);
        BattleStats.RecordHit(user, target, r.damage, !target.IsAlive);
        BattleVoices.OnAttackLanded(user, target, r.crit);
    }

    static void PlayHitSounds(Unit user, SkillPresentation p)
    {
        if (p != null && p.hitSounds != null && p.hitSounds.Length > 0)
        { foreach (AudioClip c in p.hitSounds) PlaySfx(c, p.hitSoundVolume); return; }
        UnitData d = user != null ? user.Data : null;
        if (d == null) return;
        if (d.HitSounds != null && d.HitSounds.Length > 0)
        { foreach (AudioClip c in d.HitSounds) PlaySfx(c, d.HitSoundVolume); return; }
        AudioClip[] byType = HitSounds.For(d.AttackDamageType, out float v);
        if (byType != null) foreach (AudioClip c in byType) PlaySfx(c, v);
    }

    static void PlaySfx(AudioClip clip, float volume)
    {
        if (clip == null) return;
        Vector3 at = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
        AudioManager.PlayAt(clip, at, volume, AudioCategory.SFX, 0f);
    }
}
