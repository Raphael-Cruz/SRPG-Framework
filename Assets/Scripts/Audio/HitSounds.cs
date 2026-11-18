using UnityEngine;

/// <summary>
/// The default sound of a landed blow, by the attacker's damage type: Resources/Audio/HitSounds (swap the clips there).
/// Used for every unit that has no Hit Sounds of its own in its UnitData (the enemies, mostly).
/// Each type can have several clips that play TOGETHER (e.g. the weapon + the flesh impact).
/// Empty for a type = the ImpactProfile's sound.
/// </summary>
[CreateAssetMenu(menuName = "Audio/Hit Sounds", fileName = "HitSounds")]
public class HitSounds : ScriptableObject
{
    public AudioClip[] slashing;
    [Range(0f, 1f)] public float slashingVolume = 1f;
    public AudioClip[] piercing;
    [Range(0f, 1f)] public float piercingVolume = 1f;
    public AudioClip[] bludgeoning;
    [Range(0f, 1f)] public float bludgeoningVolume = 1f;

    static HitSounds _asset;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _asset = null; }

    static HitSounds Asset => _asset != null ? _asset : (_asset = Resources.Load<HitSounds>("Audio/HitSounds"));

    /// <summary>The default hit sounds for a damage type, played together (null when there are none).</summary>
    public static AudioClip[] For(DamageKind kind, out float volume)
    {
        volume = 1f;
        var a = Asset;
        if (a == null) return null;
        switch (kind)
        {
            case DamageKind.Slashing: volume = a.slashingVolume; return a.slashing;
            case DamageKind.Piercing: volume = a.piercingVolume; return a.piercing;
            case DamageKind.Bludgeoning: volume = a.bludgeoningVolume; return a.bludgeoning;
        }
        return null;
    }
}
