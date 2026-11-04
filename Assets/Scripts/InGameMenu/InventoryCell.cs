using UnityEngine;
using InGameMenu.Data;

namespace InGameMenu.UI
{
    /// <summary>One cell of the inventory grid (the MenuItemSlotBackground made by InventoryGridUI): remembers which
    /// item stack it shows (null = empty cell). Used by the menu's keyboard navigation.</summary>
    public class InventoryCell : MonoBehaviour
    {
        public InventoryStack Stack { get; set; }
    }
}
