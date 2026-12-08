using UnityEngine;
using System.Collections;
using System.Collections.Generic;

[RequireComponent(typeof(Collider))]
public class AmbientConversationTrigger : MonoBehaviour
{
    [Header("Conversa de Cenário")]
    [Tooltip("O arquivo que contém as falas da conversa.")]
    public DialogueSequence conversationData;

    [Tooltip("Pausa de silêncio (em segundos) entre um balão apagar e o próximo NPC responder.")]
    public float pauseBetweenLines = 0.5f;

    [Tooltip("Se marcado, a conversa principal (firstTimeLines) vai repetir SEMPRE que o player entrar no radius. As falas random só serão usadas se isso estiver desmarcado.")]
    public bool loopMainConversation = false;

    // Rastreia se a conversa principal (firstTimeLines) já foi completada ATÉ O FIM
    private bool firstTimeCompleted = false;
    private Coroutine conversationCoroutine;
    
    private List<SpeechBubbleUI> activeBubbles = new List<SpeechBubbleUI>();
    private SpeechBubbleUI lastBubble = null;

    private void Start()
    {
        if (WorldMemory.Has(WorldMemory.KeyOf(this, "played"))) firstTimeCompleted = true;
    }

    /// <summary>Silenced by the Rumor Mill (this NPC has its own dialogue, or its partner speaks for both).</summary>
    [System.NonSerialized] public bool muted;

    /// <summary>Rumor Mill: what this NPC says now. A talk in progress stops when it changes.</summary>
    public void SetConversation(DialogueSequence data, bool loop, bool mute)
    {
        if (data != conversationData || mute != muted) StopTalk();
        conversationData = data; loopMainConversation = loop; muted = mute;
    }

    void StopTalk()
    {
        if (conversationCoroutine != null) { StopCoroutine(conversationCoroutine); conversationCoroutine = null; }
        foreach (var bubble in activeBubbles) if (bubble != null) bubble.HideSpeech();
        activeBubbles.Clear();
        lastBubble = null;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        if (muted || !isActiveAndEnabled) return;
        if (conversationCoroutine != null) return;
        if (conversationData == null) return;

        // Se o loop está ativo, SEMPRE toca a conversa principal
        if (loopMainConversation)
        {
            if (conversationData.firstTimeLines != null && conversationData.firstTimeLines.Count > 0)
            {
                conversationCoroutine = StartCoroutine(PlaySequence(conversationData.firstTimeLines, false));
            }
            return;
        }

        // Fluxo normal: primeira vez = sequência principal, depois = random
        if (!firstTimeCompleted)
        {
            if (conversationData.firstTimeLines != null && conversationData.firstTimeLines.Count > 0)
            {
                conversationCoroutine = StartCoroutine(PlaySequence(conversationData.firstTimeLines, true));
            }
        }
        else
        {
            if (conversationData.randomRepeatedLines != null && conversationData.randomRepeatedLines.Count > 0)
            {
                int randomIndex = Random.Range(0, conversationData.randomRepeatedLines.Count);
                DialogueLine randomLine = conversationData.randomRepeatedLines[randomIndex];
                
                List<DialogueLine> singleLine = new List<DialogueLine> { randomLine };
                conversationCoroutine = StartCoroutine(PlaySequence(singleLine, false));
            }
        }
    }

    // switched off mid-talk (the district changed, the NPC left): the talk ends cleanly and can play again later
    private void OnDisable()
    {
        if (conversationCoroutine != null) { StopCoroutine(conversationCoroutine); conversationCoroutine = null; }
        foreach (var bubble in activeBubbles) if (bubble != null) bubble.HideSpeech();
        activeBubbles.Clear();
        lastBubble = null;
    }

    // the speaker's bubble; the player (e.g. Ivar at a grave) gets one made from this NPC's own bubble
    SpeechBubbleUI BubbleFor(DialogueLine line)
    {
        if (SpeechBubbleUI.Registry.TryGetValue(line.speakerID, out SpeechBubbleUI b) && b != null) return b;
        PlayerController player = FindAnyObjectByType<PlayerController>();
        if (player == null) return null;
        bool isPlayer = line.isPlayer || (player.name.StartsWith(line.speakerID) || (player.GetComponentInChildren<Animator>() != null && player.GetComponentInChildren<Animator>().name.StartsWith(line.speakerID)));
        if (!isPlayer) return null;
        SpeechBubbleUI template = null;
        foreach (SpeechBubbleUI s in GetComponentsInParent<SpeechBubbleUI>(true)) { template = s; break; }
        if (template == null && transform.parent != null) template = transform.parent.GetComponentInChildren<SpeechBubbleUI>(true);
        if (template == null) foreach (SpeechBubbleUI s in SpeechBubbleUI.Registry.Values) { template = s; break; }
        if (template == null) return null;
        GameObject copy = Instantiate(template.gameObject, player.transform);
        copy.name = "PlayerBubble (" + line.speakerID + ")";
        // the same size in the world as the NPC's bubble, whatever the player's own scale
        Vector3 want = template.transform.lossyScale, ps = player.transform.lossyScale;
        copy.transform.localScale = new Vector3(want.x / Mathf.Max(1e-6f, ps.x), want.y / Mathf.Max(1e-6f, ps.y), want.z / Mathf.Max(1e-6f, ps.z));
        SpeechBubbleUI pb = copy.GetComponent<SpeechBubbleUI>();
        pb.speakerID = line.speakerID;
        SpeechBubbleUI.Registry[line.speakerID] = pb;
        float h = 2.1f;
        Collider c = player.GetComponent<Collider>(); if (c != null) h = c.bounds.max.y - player.transform.position.y + 0.35f;
        pb.Follow(player.transform, h);
        return pb;
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        // Para a conversa na hora
        if (conversationCoroutine != null)
        {
            StopCoroutine(conversationCoroutine);
            conversationCoroutine = null;
        }

        // Apaga todos os balões ativos
        foreach (var bubble in activeBubbles)
        {
            if (bubble != null) bubble.HideSpeech();
        }
        activeBubbles.Clear();
        lastBubble = null;
    }

    private IEnumerator PlaySequence(List<DialogueLine> lines, bool markAsFirstTimeCompleted)
    {
        bool isSingleLine = lines.Count == 1;

        for (int i = 0; i < lines.Count; i++)
        {
            DialogueLine line = lines[i];

            SpeechBubbleUI bubble = BubbleFor(line);
            if (bubble != null)
            {
                // Se mudou de personagem, apaga o balão anterior
                if (lastBubble != null && lastBubble != bubble)
                {
                    lastBubble.HideSpeech();
                    activeBubbles.Remove(lastBubble);
                }

                bubble.ShowSpeech(line.GetText());
                DialogueAnimator.LineStarted(line.animations, line.speakerID);
                DialogueVoice.Play(line);

                if (!activeBubbles.Contains(bubble)) activeBubbles.Add(bubble);
                lastBubble = bubble;

                // the whole line is typed (all its pages), then it stays 'displayTime' (or the whole voice, if longer)
                float started = Time.time;
                yield return null;
                while (bubble != null && bubble.Busy && Time.time - started < 60f) yield return null;
                float rest = Mathf.Max(line.displayTime, DialogueVoice.Length(line) + 0.2f - (Time.time - started));
                if (rest > 0f) yield return new WaitForSeconds(rest);
                DialogueAnimator.LineEnded(line.animations, line.speakerID);

                // Pausa entre falas (se não for a última)
                if (i < lines.Count - 1)
                {
                    yield return new WaitForSeconds(pauseBetweenLines);
                }
            }
        }

        // A sequência terminou com sucesso (o player não saiu no meio)
        if (markAsFirstTimeCompleted)
        {
            firstTimeCompleted = true;
            WorldMemory.Set(WorldMemory.KeyOf(this, "played"));
        }

        if (!isSingleLine)
        {
            // Conversa com múltiplas falas: apaga o último balão
            if (lastBubble != null)
            {
                lastBubble.HideSpeech();
                activeBubbles.Remove(lastBubble);
            }
        }
        else if (lastBubble != null)
        {
            // a single line stays a moment longer, then goes (it never stays stuck if the player is taken elsewhere)
            yield return new WaitForSeconds(2.5f);
            lastBubble.HideSpeech();
            activeBubbles.Remove(lastBubble);
            lastBubble = null;
        }

        conversationCoroutine = null;
    }
}
