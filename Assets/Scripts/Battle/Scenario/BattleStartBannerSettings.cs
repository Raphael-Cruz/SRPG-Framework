using UnityEngine;

/// <summary>
/// Look and timing of the "TO ARMS!" battle start banner (BattleStartBanner).
/// The asset lives in Resources/UI/Battle/BattleStartBanner so it also works in the built game.
/// </summary>
[CreateAssetMenu(menuName = "Battle/Battle Start Banner", fileName = "BattleStartBanner")]
public class BattleStartBannerSettings : ScriptableObject
{
    [Header("Logo")]
    public Sprite logoEnglish;
    [Tooltip("Portuguese version (ÀS ARMAS!). Empty = the English logo is shown in Portuguese too.")]
    public Sprite logoPortuguese;
    [Tooltip("Width of the logo on a 1920x1080 screen.")]
    public float logoWidth = 1300f;

    [Header("Sound")]
    [Tooltip("Plays at the impact.")]
    public AudioClip impactSound;
    [Range(0f, 1f)] public float impactVolume = 1f;

    [Header("Slam")]
    [Tooltip("The logo starts this big and falls onto the screen.")]
    public float slamFromScale = 1.6f;
    public float slamTime = 0.22f;
    [Tooltip("Screen-space shake at the impact, in pixels (1920x1080).")]
    public float shakePixels = 14f;
    public float shakeTime = 0.3f;

    [Header("Look")]
    [Range(0f, 1f)] public float backdropAlpha = 0.45f;
    public Color glowColor = new Color(1f, 0.5f, 0.18f, 1f);
    [Range(0f, 1f)] public float glowAfterImpact = 0.5f;
    [Tooltip("Strength of the light that crosses the logo after the impact.")]
    [Range(0f, 1f)] public float sweepStrength = 0.55f;
    public float sweepTime = 0.7f;

    [Header("Timing")]
    [Tooltip("Default seconds the logo stays after the impact (a scenario action can set its own).")]
    public float hold = 1.4f;
    public float exitTime = 0.35f;
    [Tooltip("Draw order over the rest of the battle UI.")]
    public int sortingOrder = 400;

    public Sprite LogoFor(GameLanguage language) =>
        language == GameLanguage.Portuguese && logoPortuguese != null ? logoPortuguese : logoEnglish;

    // Resources/UI/Battle/BattleStartBanner (the old folder UI/BattleStart still works)
    public static BattleStartBannerSettings Load() =>
        Resources.Load<BattleStartBannerSettings>("UI/Battle/BattleStartBanner")
        ?? Resources.Load<BattleStartBannerSettings>("UI/BattleStart/BattleStartBanner");
}
