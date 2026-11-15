using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The voice lines of ONE character in battle (or the generic enemy voice).
/// Each list is a pool: when the moment comes, one clip of that list is picked at random (add as many as you want).
///   Battle Start  - the character's first turn of the battle (round 1 only)
///   Critical      - lands a critical hit
///   Dodge         - dodges an attack (the attack missed)
///   Dying         - the hit that kills
///   Win           - end of a won battle: one random line of one random party member
///   Enemy Killed  - kills an enemy
/// Party members: put the asset in their UnitData (Battle Voices). Enemies without one use the generic
/// Resources/Audio/BattleVoices/EnemyVoices. Create one with Create > SRPG > Audio > Battle Voice Set.
/// </summary>
[CreateAssetMenu(menuName = "SRPG/Audio/Battle Voice Set", fileName = "BattleVoices")]
public class BattleVoiceSet : ScriptableObject
{
    [Range(0f, 1.5f)] public float volume = 1f;

    [Tooltip("Plays at the start of the character's first turn (round 1 only). Random pick.")]
    public List<AudioClip> battleStart = new List<AudioClip>();
    [Tooltip("Every time the character lands a CRITICAL hit (a kill plays Enemy Killed instead).")]
    public List<AudioClip> critical = new List<AudioClip>();
    [Tooltip("Every time the character dodges an attack (the attack missed).")]
    public List<AudioClip> dodge = new List<AudioClip>();
    [Tooltip("When the character's HP reaches 0.")]
    public List<AudioClip> dying = new List<AudioClip>();
    [Tooltip("End of a won battle (one random party member says one of these).")]
    public List<AudioClip> win = new List<AudioClip>();
    [Tooltip("When the character kills an enemy.")]
    public List<AudioClip> enemyKilled = new List<AudioClip>();

    public static AudioClip Pick(List<AudioClip> pool)
    {
        if (pool == null || pool.Count == 0) return null;
        int n = 0;
        foreach (var c in pool) if (c != null) n++;
        if (n == 0) return null;
        int k = Random.Range(0, n);
        foreach (var c in pool)
            if (c != null && k-- == 0) return c;
        return null;
    }

    public static bool Has(List<AudioClip> pool) => Pick(pool) != null;
}
