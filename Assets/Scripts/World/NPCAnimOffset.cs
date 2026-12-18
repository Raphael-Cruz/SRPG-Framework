using UnityEngine;

/// <summary>
/// Starts the NPC's idle / sit loop at a random moment and a slightly different speed, so a room full of the same
/// animation never moves in step.
/// </summary>
public class NPCAnimOffset : MonoBehaviour
{
    [Range(0f, 0.2f)] public float speedVariation = 0.08f;

    void Start()
    {
        var an = GetComponentInChildren<Animator>();
        if (an == null || an.runtimeAnimatorController == null) return;
        var st = an.GetCurrentAnimatorStateInfo(0);
        an.Play(st.fullPathHash, 0, Random.value);
        an.speed = 1f + Random.Range(-speedVariation, speedVariation);
    }
}
