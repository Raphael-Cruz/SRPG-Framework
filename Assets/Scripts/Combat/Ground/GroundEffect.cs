using UnityEngine;

/// <summary>
/// What the ground becomes where an area skill lands (burning ground, poison cloud...). Gameplay, not looks:
/// referenced by AbilityData > Ground Effect. Lasts some ROUNDS; whoever starts its turn standing on it takes damage.
/// Create > SRPG > Combat > Ground Effect.
/// </summary>
[CreateAssetMenu(fileName = "NewGroundEffect", menuName = "SRPG/Combat/Ground Effect")]
public class GroundEffect : ScriptableObject
{
    [Header("Name (shown in the damage popup / terrain panel)")]
    public LocalizedText DisplayName = new LocalizedText("Burning ground", "Chão em chamas");

    [Header("Rules")]
    [Tooltip("How many ROUNDS it stays (a round = every unit acted once). It ends at the start of the round after the last one.")]
    [Min(1)] public int Rounds = 2;
    [Tooltip("Damage to a unit that STARTS its turn on it (0 = no damage).")]
    [Min(0)] public int DamagePerTurn = 3;
    [Tooltip("Also hurts a unit the moment it is created under it (the skill's own hit already happened, so off by default).")]
    public bool DamageOnCreate = false;

    [Header("Looks")]
    [Tooltip("Effect placed on every tile while it lasts (e.g. a small looping fire). Removed when it ends.")]
    public GameObject TileVfx;
    [Min(0.01f)] public float TileVfxScale = 1f;
    [Tooltip("Effect played once on a unit when the ground hurts it.")]
    public GameObject DamageVfx;
    public AudioClip DamageSound;
    [Range(0f, 1f)] public float DamageSoundVolume = 1f;
}
