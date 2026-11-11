using UnityEngine;

/// <summary>Mutes the game while the window is not focused, when GameSettings.MuteOnFocusLoss is on.</summary>
public class GameSettingsFocus : MonoBehaviour
{
    void OnApplicationFocus(bool focus) { AudioListener.pause = !focus && GameSettings.MuteOnFocusLoss; }
}
