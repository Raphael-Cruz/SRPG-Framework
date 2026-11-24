using UnityEngine;

/// <summary>
/// Opens a shop. Put it on a shopkeeper / trigger and call Open() from a UnityEvent (dialogue end, button,
/// interact...), or tick "Open On Trigger Enter" and give the object a Collider set as Trigger.
/// Nothing opens by itself: with "Open On Trigger Enter" off, something must call Open().
/// </summary>
public class ShopOpener : MonoBehaviour
{
    public ShopData shop;
    [Tooltip("The ShopUI of the scene. Empty = found automatically.")] public ShopUI ui;
    public bool openOnTriggerEnter = false;

    [ContextMenu("Open (test)")]
    public void Open()
    {
        if (shop == null) { Debug.LogWarning("[Shop] " + name + ": no ShopData assigned.", this); return; }
        if (ui == null) ui = ShopUI.Find();
        if (ui == null) { Debug.LogWarning("[Shop] No ShopUI in the scene. Run Tools > Shop > Create Shop UI.", this); return; }
        Debug.Log("[Shop] Opening '" + shop.name + "' from " + name, this);
        ui.Open(shop);
    }

    void OnTriggerEnter(Collider other)
    {
        if (!openOnTriggerEnter) return;
        if (other.GetComponentInParent<PlayerController>() == null) return;
        Open();
    }

    void Start()
    {
        if (!openOnTriggerEnter) return;
        var col = GetComponent<Collider>();
        if (col == null) Debug.LogWarning("[Shop] " + name + ": 'Open On Trigger Enter' needs a Collider on this object.", this);
        else if (!col.isTrigger) Debug.LogWarning("[Shop] " + name + ": the Collider must have 'Is Trigger' ticked.", this);
    }
}
