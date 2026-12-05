using UnityEngine;

/// <summary>
/// Shows this object on the minimap with an icon (a forge, an inn, a notice board...). Doors to other places
/// (SceneDoor) and shops (ShopOpener) show by themselves; this is for everything else. The icon hides while the
/// object is switched off.
/// </summary>
public class MinimapMarker : MonoBehaviour
{
    public enum Icon { Door, WarRoom, Shop, Forge, Point }
    public Icon icon = Icon.Point;
    [Tooltip("Optional: shown only while this is met (e.g. a quest stage).")]
    public QuestCondition when = new QuestCondition();

    public bool Visible => isActiveAndEnabled && when.Met();
}
