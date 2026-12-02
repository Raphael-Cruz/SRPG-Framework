using UnityEngine;

namespace InGameMenu.UI
{
    /// <summary>The art of the item action menu prefab (Resources/UI/Menu/ItemActionMenu): the option row when
    /// selected / not selected, and the label colours. ItemActionPopup reads it.</summary>
    public class ItemActionMenuArt : MonoBehaviour
    {
        public Sprite rowActive, rowIdle;
        public Color textOn = new Color(1f, 0.92f, 0.70f, 1f);
        public Color textOff = new Color(0.72f, 0.66f, 0.56f, 1f);
    }
}
