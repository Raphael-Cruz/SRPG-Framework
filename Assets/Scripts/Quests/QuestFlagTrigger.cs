using UnityEngine;

/// <summary>
/// Makes the world remember a fact (WorldMemory flag) once the player does something while a quest condition is met:
///  - walks into this object's trigger collider (e.g. past a street lamp, past the messenger boy), and/or
///  - Leaves This District: walks out of this scene's district (any door to another part of the city).
/// QuestPresence objects with the same World Flag then switch on / off (e.g. the party leaves the meeting spot and
/// waits in the War Room). The flag is kept in the save.
/// </summary>
public class QuestFlagTrigger : MonoBehaviour
{
    public QuestCondition when = new QuestCondition();
    [Tooltip("The fact remembered (WorldMemory key). Use the same text on the QuestPresence objects that react to it.")]
    public string worldFlag = "";
    [Tooltip("ON: also set when the player goes to another district (through any door) while the condition is met. " +
             "No collider needed for this.")]
    public bool leavesThisDistrict = false;

    void Reset() { var c = GetComponent<Collider>(); if (c != null) c.isTrigger = true; }

    void OnTriggerEnter(Collider other) { if (other.GetComponentInParent<PlayerController>() != null) TrySet(); }

    // (listened to from Awake to OnDestroy: the district switches this object off as the player leaves it)
    void Awake() { if (leavesThisDistrict) ExplorationDistrict.Switching += OnSwitching; }
    void OnDestroy() { ExplorationDistrict.Switching -= OnSwitching; }

    void OnSwitching(ExplorationDistrict from, ExplorationDistrict to)
    {
        if (this == null) return;
        if (from != null && from.gameObject.scene == gameObject.scene && to != from) TrySet();
    }

    void TrySet()
    {
        if (string.IsNullOrEmpty(worldFlag) || WorldMemory.Has(worldFlag)) return;
        if (when.quest != null && !when.Met()) return;
        WorldMemory.Set(worldFlag);
    }

    void OnDrawGizmos()
    {
        var box = GetComponent<BoxCollider>();
        if (box == null) return;
        Gizmos.color = new Color(0.9f, 0.4f, 1f, 0.25f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawCube(box.center, box.size);
    }
}
