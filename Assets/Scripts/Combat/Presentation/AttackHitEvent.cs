using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// The ONE per-character script for the combat stage.
//
// Setup: just make sure it is on the object that has the Animator (add it by
// hand once per prefab so the Animation Event dropdown lists its functions;
// UnitVisual also adds it automatically at runtime if it is missing).
//
// Animation Events you can use in a clip:
//   OnHit                 - a hit lands (full strength)
//   OnHitWithIntensity    - a hit lands; Float = strength (1 = full, 0.4 = light)
//
// The same script also performs the visual work for this character, so nothing
// else needs to be set up:
//   - as the ATTACKER: runs to the enemy before the attack and walks back after;
//   - as the DEFENDER: plays the backstep and the hit glow.
public class AttackHitEvent : MonoBehaviour
{
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    // ------------------------------------------------------------------
    // Animation Event entry points
    // ------------------------------------------------------------------

    // Full-strength hit.
    public void OnHit()
    {
        if (ArrowDrivesHit()) return;
        if (CombatPresentationController.Instance != null)
            CombatPresentationController.Instance.NotifyHit(1f);
    }

    // Hit with a strength. In the Animation Event, pick this function and type
    // the strength in the "Float" field: 1 = full, 0.4 = light (no backstep).
    public void OnHitWithIntensity(float intensity)
    {
        if (ArrowDrivesHit()) return;
        if (CombatPresentationController.Instance != null)
            CombatPresentationController.Instance.NotifyHit(intensity);
    }

    // Archers: the hit happens when the arrow touches the enemy, so the clip's own OnHit events are ignored.
    // Same for a skill projectile (SkillPresentation > Projectile): the hit lands when it arrives.
    private bool ArrowDrivesHit()
    {
        if (CombatPresentationController.Instance != null && CombatPresentationController.Instance.ProjectileDrivesHit) return true;
        ArrowAnimationAttackEvent arrow = GetComponentInParent<UnitVisual>() != null
            ? GetComponentInParent<UnitVisual>().GetComponentInChildren<ArrowAnimationAttackEvent>(true)
            : GetComponent<ArrowAnimationAttackEvent>();
        return arrow != null && arrow.DrivesHit;
    }

    // ------------------------------------------------------------------
    // The character's root on the stage (the thing that gets moved)
    // ------------------------------------------------------------------

    private UnitVisual Visual => GetComponentInParent<UnitVisual>();

    private Transform Body
    {
        get
        {
            UnitVisual visual = Visual;
            return visual != null ? visual.transform : transform;
        }
    }

    // ------------------------------------------------------------------
    // Approach and return (attacker)
    // ------------------------------------------------------------------

    private Vector3 startPosition;
    private bool displaced;

    public bool IsDisplaced => displaced;

    // Runs to `target` at `speed` (world units per second) with the running
    // animation, facing the direction of the run. Remembers where it started.
    public IEnumerator RunToRoutine(Vector3 target, float speed, float timeout = 4f)
    {
        Transform body = Body;
        UnitVisual visual = Visual;

        if (!displaced)
        {
            startPosition = body.position;
            displaced = true;
        }

        Vector3 flat = target - body.position;
        flat.y = 0f;
        if (flat.sqrMagnitude > 0.0001f)
            body.rotation = Quaternion.LookRotation(flat.normalized);

        if (visual != null) visual.SetRunning(true);

        float elapsed = 0f;
        while (elapsed < timeout && (target - body.position).sqrMagnitude > 0.0004f)
        {
            elapsed += Time.deltaTime;
            body.position = Vector3.MoveTowards(body.position, target, Mathf.Max(0.1f, speed) * Time.deltaTime);
            yield return null;
        }

        body.position = target;
        if (visual != null)
        {
            visual.SetRunning(false);
            yield return visual.WaitUntilAnimatorSettled(); // finish Run -> Idle before the attack starts
        }
    }

    // Puts the attacker back at its starting spot immediately.
    public void SnapBack()
    {
        if (!displaced) return;

        Body.position = startPosition;
        displaced = false;
    }

    // Goes back to where the attacker started. Plays the "walking back" animation
    // (Animator bool IsWalkingBack) while facing the enemy; without that
    // parameter in the controller it just glides back.
    public IEnumerator WalkBackRoutine(float speed, float timeout = 6f)
    {
        if (!displaced) yield break;

        Transform body = Body;
        UnitVisual visual = Visual;
        bool animated = visual != null && visual.SetWalkingBack(true);

        float elapsed = 0f;
        while (elapsed < timeout && (startPosition - body.position).sqrMagnitude > 0.0004f)
        {
            elapsed += Time.deltaTime;
            body.position = Vector3.MoveTowards(body.position, startPosition, Mathf.Max(0.1f, speed) * Time.deltaTime);
            yield return null;
        }

        body.position = startPosition;
        displaced = false;

        if (animated)
        {
            visual.SetWalkingBack(false);
            yield return visual.WaitUntilAnimatorSettled();
        }
    }

    // ------------------------------------------------------------------
    // Hit reaction (defender): backstep + glow
    // ------------------------------------------------------------------

    private Vector3 backstepOrigin;
    private bool backstepRunning;
    private Coroutine backstepRoutine;
    private Coroutine flashRoutine;

    public void React(ImpactProfile profile, Vector3 awayDirection, float intensity, bool doBackstep)
    {
        if (profile == null) return;

        if (doBackstep && profile.backstepDistance > 0f && awayDirection.sqrMagnitude > 0.0001f)
        {
            if (backstepRoutine != null) StopCoroutine(backstepRoutine);
            if (backstepRunning) Body.position = backstepOrigin; // interrupted: snap back first

            backstepRoutine = StartCoroutine(BackstepRoutine(profile, awayDirection.normalized, intensity));
        }

        if (profile.exposureFlashStops > 0f)
            CameraExposureFlash.Play(profile.exposureFlashStops * intensity, profile.exposureFlashSeconds);   // instead of the glow
        else if (profile.flashDuration > 0f && profile.flashIntensity > 0f)
        {
            if (flashRoutine != null) StopCoroutine(flashRoutine);
            flashRoutine = StartCoroutine(FlashRoutine(profile.flashColor, profile.flashIntensity * intensity, profile.flashDuration));
        }
    }

    private IEnumerator BackstepRoutine(ImpactProfile p, Vector3 dir, float intensity)
    {
        Transform body = Body;
        backstepRunning = true;
        backstepOrigin = body.position;
        Vector3 target = backstepOrigin + dir * (p.backstepDistance * intensity);

        for (float t = 0f; t < p.backstepTime; t += Time.deltaTime)
        {
            float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / p.backstepTime), 3f);
            body.position = Vector3.Lerp(backstepOrigin, target, k);
            yield return null;
        }
        body.position = target;

        yield return new WaitForSeconds(p.holdTime);

        for (float t = 0f; t < p.returnTime; t += Time.deltaTime)
        {
            body.position = Vector3.Lerp(target, backstepOrigin, Mathf.SmoothStep(0f, 1f, t / p.returnTime));
            yield return null;
        }

        body.position = backstepOrigin;
        backstepRunning = false;
        backstepRoutine = null;
    }

    // Brightens every renderer's emission, then fades back to normal.
    private IEnumerator FlashRoutine(Color color, float intensity, float duration)
    {
        var materials = new List<Material>();
        var originals = new List<Color>();
        var hadEmission = new List<bool>();

        foreach (Renderer r in Body.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;

            foreach (Material m in r.materials) // per-renderer instances: safe on the cloned stage unit
            {
                if (!m.HasProperty(EmissionColorId)) continue;

                materials.Add(m);
                originals.Add(m.GetColor(EmissionColorId));
                hadEmission.Add(m.IsKeywordEnabled("_EMISSION"));
            }
        }

        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float k = 1f - t / duration;
            Color add = color * (intensity * k * k);

            for (int i = 0; i < materials.Count; i++)
            {
                if (materials[i] == null) continue;
                materials[i].EnableKeyword("_EMISSION");
                materials[i].SetColor(EmissionColorId, originals[i] + add);
            }
            yield return null;
        }

        for (int i = 0; i < materials.Count; i++)
        {
            if (materials[i] == null) continue;
            materials[i].SetColor(EmissionColorId, originals[i]);
            if (!hadEmission[i]) materials[i].DisableKeyword("_EMISSION");
        }

        flashRoutine = null;
    }

    private void OnDisable()
    {
        if (backstepRunning) Body.position = backstepOrigin;
        if (displaced) Body.position = startPosition;
        backstepRunning = false;
        displaced = false;
    }
}
