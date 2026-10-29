using UnityEngine;

public static class FrameRateLimiter
{
    // Limite de FPS aplicado em todas as cenas (reduz o uso da GPU e o consumo de energia)
    public const int TargetFrameRate = 60;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Apply()
    {
        // Com vSync ligado o Unity ignora targetFrameRate, entao desligamos o vSync
        // para o limite de 60 FPS valer em monitores de 120/144 Hz tambem
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = TargetFrameRate;
    }
}
