using UnityEngine;

/// <summary>
/// The game's menu click sounds, kept in one asset: Resources/Audio/UiSounds (swap the clips there).
///   UiSounds.Confirm() - a choice is confirmed (action menu, Confirm movement...)
///   UiSounds.Cancel()  - going back one step
///   UiSounds.TurnPass() - the turn passes to the next unit (the "roulette")
///   UiSounds.UpDown()  - the selection moved up / down in a menu
///   UiSounds.CritReveal() - the critical-hit comic banner comes in (CritCutIn)
///   UiSounds.QuestItem() - a quest item is picked up
/// They play on one 2D source routed to the SFX group (the Settings SFX slider controls them), alive in every scene.
/// </summary>
[CreateAssetMenu(menuName = "Audio/UI Sounds", fileName = "UiSounds")]
public class UiSounds : ScriptableObject
{
    public AudioClip confirm;
    [Range(0f, 1f)] public float confirmVolume = 1f;
    public AudioClip cancel;
    [Range(0f, 1f)] public float cancelVolume = 1f;
    [Tooltip("Plays every time the turn passes to the next unit (the roulette).")]
    public AudioClip wait;
    [Range(0f, 1f)] public float waitVolume = 1f;
    [Tooltip("Moving the selection up / down in a menu.")]
    public AudioClip upDown;
    [Range(0f, 1f)] public float upDownVolume = 1f;
    [Tooltip("The critical-hit comic banner comes in.")]
    public AudioClip critReveal;
    [Range(0f, 1f)] public float critRevealVolume = 1f;
    [Tooltip("A quest item is picked up.")]
    public AudioClip questItem;
    [Range(0f, 1f)] public float questItemVolume = 1f;

    static UiSounds _asset;
    static AudioSource _source;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _asset = null; _source = null; }

    static UiSounds Asset => _asset != null ? _asset : (_asset = Resources.Load<UiSounds>("Audio/UiSounds"));

    public static void Confirm() { var a = Asset; if (a != null) Play(a.confirm, a.confirmVolume); }
    public static void Cancel()  { var a = Asset; if (a != null) Play(a.cancel, a.cancelVolume); }
    public static void TurnPass() { var a = Asset; if (a != null) Play(a.wait, a.waitVolume); }
    public static void UpDown()  { var a = Asset; if (a != null) Play(a.upDown, a.upDownVolume); }
    public static void CritReveal() { var a = Asset; if (a != null) Play(a.critReveal, a.critRevealVolume); }
    public static void QuestItem() { var a = Asset; if (a != null) Play(a.questItem, a.questItemVolume); }
    /// <summary>Any clip on the UI sound source (e.g. the quest toast's own sound).</summary>
    public static void PlayClip(AudioClip clip, float volume = 1f) { Play(clip, volume); }

    static void Play(AudioClip clip, float volume)
    {
        if (clip == null) return;
        if (_source == null)
        {
            var go = new GameObject("UiSounds");
            DontDestroyOnLoad(go);
            _source = go.AddComponent<AudioSource>();
            _source.playOnAwake = false; _source.spatialBlend = 0f;
            AudioManager.Route(_source, AudioCategory.SFX);
        }
        _source.PlayOneShot(clip, volume);
    }
}
