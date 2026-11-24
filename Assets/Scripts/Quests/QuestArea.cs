using UnityEngine;

/// <summary>
/// "Reach a place": an objective done when the player walks into this trigger, while the condition is met
/// (e.g. 'return to Mads' during the stage where he is gone).
/// </summary>
[RequireComponent(typeof(Collider))]
public class QuestArea : MonoBehaviour
{
    public QuestCondition when = new QuestCondition();
    public string objectiveId;

    void Reset() { var c = GetComponent<Collider>(); if (c != null) c.isTrigger = true; }

    void OnTriggerEnter(Collider other) { Check(other); }
    void OnTriggerStay(Collider other) { Check(other); }   // already inside when the stage starts

    void Check(Collider other)
    {
        if (when.quest == null || other.GetComponentInParent<PlayerController>() == null) return;
        if (!when.Met() || QuestLog.IsDone(when.quest, objectiveId)) return;
        QuestLog.Complete(when.quest, objectiveId);
    }
}
