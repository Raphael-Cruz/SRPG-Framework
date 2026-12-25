using UnityEngine;
using System.Collections.Generic;

[RequireComponent(typeof(Collider))]
public class NPCDialogueTrigger : MonoBehaviour
{
    [Header("Dados do Diálogo")]
    [Tooltip("O arquivo único que contém a primeira conversa e as frases aleatórias.")]
    [SerializeField] private DialogueSequence dialogueData;

    [Header("Animação")]
    [Tooltip("Arraste o Animator deste NPC (opcional)")]
    [SerializeField] private Animator npcAnimator;

    private bool hasTalkedOnce = false;
    private bool isPlayerInRange = false;
    private bool isTalking = false; // Flag para garantir que o NPC continue virado
    private float cooldownTimer = 0f;
    private Transform playerTransform;

    [Header("Indicador (!)")]
    [Tooltip("Mostra um '!' flutuando sobre o NPC enquanto o player está no alcance para conversar.")]
    [SerializeField] private bool showIndicator = true;
    private InteractionIndicator indicator;

    // quests: what this NPC says depending on them (QuestDialogue next to it), and the entry being played
    private QuestDialogue questDialogue;
    private QuestDialogue.Entry questEntry;

    /// <summary>This NPC has its own talk right now (its dialogue, or a quest line): the Rumor Mill leaves it alone.</summary>
    public bool HasTalk
    {
        get
        {
            if (!isActiveAndEnabled) return false;
            if (dialogueData != null) return true;
            if (questDialogue == null) { questDialogue = GetComponent<QuestDialogue>(); if (questDialogue == null) questDialogue = GetComponentInParent<QuestDialogue>(); }
            return questDialogue != null && questDialogue.HasSomething;
        }
    }

    private void Start()
    {
        // already talked to in this game session (even if the scene was loaded again)
        if (WorldMemory.Has(WorldMemory.KeyOf(this, "talked"))) hasTalkedOnce = true;
        questDialogue = GetComponent<QuestDialogue>();
        if (questDialogue == null) questDialogue = GetComponentInParent<QuestDialogue>();
        if (!showIndicator) return;
        indicator = GetComponent<InteractionIndicator>();
        if (indicator == null) indicator = gameObject.AddComponent<InteractionIndicator>();
    }

    private void Update()
    {
        // the '!' shows while the player can talk to this NPC (in range, not talking, no window open)
        if (indicator != null)
            indicator.SetVisible(isPlayerInRange && !isTalking && IsClosestInRange() && (dialogueData != null || (questDialogue != null && questDialogue.HasSomething)) && !UIFocus.AnyOpen &&
                                 (DialogueManager.Instance == null || !DialogueManager.Instance.IsDialogueActive));

        if (cooldownTimer > 0f)
        {
            cooldownTimer -= Time.deltaTime;
        }

        // only the closest NPC in range answers, and never on the press that just closed another talk
        if (isPlayerInRange && !UIFocus.Blocked && GameInput.InteractDown && cooldownTimer <= 0f
            && !DialogueManager.JustEnded && IsClosestInRange())
        {
            if (DialogueManager.Instance != null && !DialogueManager.Instance.IsDialogueActive)
            {
                StartInteraction();
            }
        }
    }

    // (who looks at whom during the talk is DialogueFacing's job: everyone turns to the one speaking)

    /// <summary>Starts this NPC's talk now, wherever the player is (e.g. Mads calling the player when the scene starts).</summary>
    public bool TalkNow()
    {
        if (isTalking || DialogueManager.Instance == null || DialogueManager.Instance.IsDialogueActive) return false;
        if (playerTransform == null)
        {
            GameObject p = GameObject.FindWithTag("Player");
            if (p != null) playerTransform = p.transform;
        }
        StartInteraction();
        return isTalking;
    }

    private void StartInteraction()
    {
        // a quest gives this NPC something else to say right now
        questEntry = questDialogue != null ? questDialogue.Current() : null;
        if (questEntry == null && dialogueData == null) return;

        List<DialogueLine> linesToPlay = new List<DialogueLine>();

        if (questEntry != null)
        {
            linesToPlay = questDialogue.LinesOf(questEntry);
        }
        else if (!hasTalkedOnce && dialogueData.firstTimeLines != null && dialogueData.firstTimeLines.Count > 0)
        {
            linesToPlay = dialogueData.firstTimeLines;
        }
        else if (dialogueData.randomRepeatedLines != null && dialogueData.randomRepeatedLines.Count > 0)
        {
            int randomIndex = Random.Range(0, dialogueData.randomRepeatedLines.Count);
            linesToPlay.Add(dialogueData.randomRepeatedLines[randomIndex]);
        }
        else if (dialogueData.firstTimeLines != null && dialogueData.firstTimeLines.Count > 0)
        {
            linesToPlay = dialogueData.firstTimeLines;
        }

        if (linesToPlay.Count == 0) return;

        isTalking = true;

        // Rotação inicial do Player (o NPC começa a girar no Update)
        if (playerTransform != null)
        {
            Vector3 dirToNpc = (transform.position - playerTransform.position).normalized;
            dirToNpc.y = 0;
            if (dirToNpc != Vector3.zero)
            {
                PlayerController playerController = playerTransform.GetComponent<PlayerController>();
                if (playerController != null)
                {
                    playerController.SetLastDirection(dirToNpc);
                }
                else
                {
                    playerTransform.rotation = Quaternion.LookRotation(dirToNpc);
                }
            }
        }

        // Liga a animação no NPC
        if (npcAnimator != null)
        {
            npcAnimator.SetBool("TalkingWithThePlayer", true);
        }

        // this NPC is in the talk (it turns to the player while they speak): its body = the nearest object up the
        // hierarchy that holds the animated model
        Transform body = transform;
        while (body.parent != null && body.GetComponentInChildren<Animator>() == null) body = body.parent;
        DialogueFacing.Initiator = body;
        if (questEntry != null && questEntry.interview != null) DialogueFacing.Hold = true;   // questions follow: nobody turns away in between
        DialogueManager.Instance.StartInteractiveDialogue(linesToPlay, OnDialogueEnded);
    }

    private void OnDialogueEnded()
    {
        if (questEntry != null)
        {
            // a quest talk: the NPC's own first-time talk is not used up by it
            QuestDialogue.Entry done = questEntry;
            questEntry = null;
            questDialogue.Finished(done);
            isTalking = false;
            if (!isPlayerInRange) playerTransform = null;
            cooldownTimer = 1.5f;
            if (npcAnimator != null) npcAnimator.SetBool("TalkingWithThePlayer", false);
            return;
        }
        hasTalkedOnce = true;
        WorldMemory.Set(WorldMemory.KeyOf(this, "talked"));
        isTalking = false;
        cooldownTimer = 1.5f; // Trava por 1.5 segundos
        if (!isPlayerInRange) playerTransform = null;

        // Desliga a animação para voltar ao idle original
        if (npcAnimator != null)
        {
            npcAnimator.SetBool("TalkingWithThePlayer", false);
        }
    }

    // ---- several NPCs close together (a group): only the closest one can be talked to
    static readonly List<NPCDialogueTrigger> _inRange = new List<NPCDialogueTrigger>();

    bool IsClosestInRange()
    {
        if (_inRange.Count <= 1 || playerTransform == null) return true;
        float mine = (transform.position - playerTransform.position).sqrMagnitude;
        foreach (var other in _inRange)
            if (other != null && other != this && other.isActiveAndEnabled && (other.transform.position - playerTransform.position).sqrMagnitude < mine) return false;
        return true;
    }

    private void OnDisable() { _inRange.Remove(this); isPlayerInRange = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _inRange.Clear(); }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            isPlayerInRange = true;
            playerTransform = other.transform;
            if (!_inRange.Contains(this)) _inRange.Add(this);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            isPlayerInRange = false;
            _inRange.Remove(this);
            if (playerTransform == other.transform)
            {
                playerTransform = null;
            }
        }
    }
}
