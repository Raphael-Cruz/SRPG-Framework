using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Skills that help an ally instead of hurting an enemy (TargetType Ally). For now: HEALING skills
/// (HealMultiplier > 0, e.g. the Priest's Mend). Played on the grid with the real units: the caster turns to the
/// ally and plays its attack / cast animation, the healing circle opens under the ally, the HP comes back (green
/// number + mini HP bar). Used by the healer AI; the player's skill window can call the same Run later.
///
/// Like a Fire Emblem staff: heal = the skill's own power + the staff's Heal Power, and the staff's Spell Range adds
/// tiles to the reach.
///   heal  = HealMultiplier x (STR + 2 x RES) of the caster (at least 1) + HealPower of what the caster holds
///           (Mend 0.6 at Einer's level 2 = 10; with the Staff of Healing +8 = 18)
///   reach = the skill's Min..Max range, Max + SpellRangeBonus (Staff of Healing: Mend 1-3 -> 1-4)
/// </summary>
public static class SupportSkills
{
    const string HealVfx = "Effects/HealPotion/HealPotion_Red";

    public static bool IsHeal(AbilityData a) =>
        a != null && a.SkillType == AbilityType.Active && a.TargetType == AbilityTargetType.Ally && a.HealMultiplier > 0f;

    public static int HealAmount(Unit caster, AbilityData a)
    {
        if (caster == null || caster.Data == null || a == null) return 0;
        return Mathf.Max(1, Mathf.RoundToInt(a.HealMultiplier * (caster.Data.Strength + 2 * caster.Data.Resistance))) + caster.Data.HealPower;
    }

    /// <summary>The skill's longest reach for this caster (a staff adds its Spell Range to magic skills).</summary>
    public static int MaxRange(Unit caster, AbilityData a)
    {
        int bonus = caster != null && caster.Data != null && caster.GetCostType(a) == AbilityCostType.SP ? caster.Data.SpellRangeBonus : 0;
        return Mathf.Max(1, a.MaxRange) + Mathf.Max(0, bonus);
    }

    /// <summary>Is 'target' inside the skill's range from the tile 'from' (same height rules as attacks)?</summary>
    public static bool InRange(Unit caster, GridTile from, GridTile target, AbilityData a)
    {
        if (from == null || target == null || a == null) return false;
        if (from == target) return a.MinRange <= 0;
        return Elevation.InReach(from, target, Mathf.Max(1, a.MinRange), MaxRange(caster, a));
    }

    /// <summary>Casts a healing skill on an ally: pays, spends the action, plays it all, then 'done'.</summary>
    public static IEnumerator Run(Unit caster, Unit target, AbilityData a, Action done)
    {
        if (caster == null || target == null || !target.IsAlive || !IsHeal(a) || !caster.CanAct || !caster.Pay(a))
        {
            done?.Invoke();
            yield break;
        }
        caster.ActionUsed();
        int amount = HealAmount(caster, a);

        CameraController.Instance?.FocusOnPosition((caster.transform.position + target.transform.position) * 0.5f);

        // turn to the ally (on the ground plane)
        if (target != caster)
        {
            Vector3 d = target.transform.position - caster.transform.position; d.y = 0f;
            if (d.sqrMagnitude > 0.0001f)
            {
                Quaternion from = caster.transform.rotation, to = Quaternion.LookRotation(d.normalized);
                for (float t = 0f; t < 1f; t += Time.deltaTime / 0.25f)
                {
                    caster.transform.rotation = Quaternion.Slerp(from, to, t);
                    yield return null;
                }
                caster.transform.rotation = to;
            }
        }

        UnitVisual v = caster.Visual;
        if (v != null) { if (a.Presentation != null) v.TriggerAttack(a.Presentation); else v.TriggerSpell(); }
        yield return new WaitForSeconds(0.9f);          // the staff rises...

        var prefab = Resources.Load<GameObject>(HealVfx);
        if (prefab != null) UnityEngine.Object.Destroy(UnityEngine.Object.Instantiate(prefab, target.transform.position + Vector3.up * 0.02f, Quaternion.identity), 3f);
        MiniHPBarsUI.ShowFor(target);
        int hpBefore = target.CurrentHP;
        target.Heal(amount);
        BattleStats.RecordHeal(caster, target, target.CurrentHP - hpBefore);   // the healer's EXP
        Debug.Log($"[SupportSkills] {caster.name} - {a.GetDisplayName()} -> {target.name} +{amount} HP");

        if (v != null) yield return v.WaitForTriggeredAnimation(4f);
        yield return new WaitForSeconds(0.3f);
        done?.Invoke();
    }
}
