using UnityEngine;

/// <summary>
/// Shows a weapon model on the character only while a matching weapon is equipped (PartyEquipment).
/// E.g. Einer's staff in his right hand: hidden until he holds a staff.
/// Put it on the character's prefab (on the root or anywhere under it); 'Model' = the weapon object.
/// </summary>
public class EquippedWeaponVisual : MonoBehaviour
{
    [Tooltip("The weapon model to show / hide.")]
    public GameObject model;
    [Tooltip("Shown when the equipped weapon's name contains any of these words (case does not matter).")]
    public string[] nameContains = { "Staff" };

    UnitData _data;

    void OnEnable()
    {
        PartyEquipment.Changed += OnChanged;
        Refresh();
    }

    void OnDisable() { PartyEquipment.Changed -= OnChanged; }

    void Start() { Refresh(); }   // the unit's data is set by the spawner after Awake

    void OnChanged(UnitData u) { if (u == Data()) Refresh(); }

    UnitData Data()
    {
        if (_data == null) { Unit unit = GetComponentInParent<Unit>(); if (unit != null) _data = unit.Data; }
        return _data;
    }

    public void Refresh()
    {
        if (model == null) return;
        UnitData d = Data();
        DbItem w = d != null ? PartyEquipment.Get(d, EquipSlot.Weapon) : null;
        bool on = false;
        if (w != null && nameContains != null)
            foreach (string k in nameContains)
                if (!string.IsNullOrEmpty(k) && w.name.IndexOf(k, System.StringComparison.OrdinalIgnoreCase) >= 0) { on = true; break; }
        if (model.activeSelf != on) model.SetActive(on);
    }
}
