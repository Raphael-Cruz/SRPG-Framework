using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
using System.Collections;

[System.Serializable]
public class DialogueBoxUI
{
    [Tooltip("O objeto raiz/pai dessa caixa de diálogo específica.")]
    public GameObject root;
    public TMP_Text nameText;
    public TMP_Text dialogueText;
    public Image portraitImage;
    [System.NonSerialized] bool _fitted;
    
    [Tooltip("Arraste aqui a imagem (ex: triângulo piscando) que indica o fim da fala.")]
    public GameObject nextIcon;

    public void SetUpLine(DialogueLine line)
    {
        if (nameText != null)
        {
            // golden rule: every name fits its plate, whatever the NPC or the language (one line, the font shrinks)
            if (!_fitted) { TextFit.Auto(nameText, 0.35f); nameText.textWrappingMode = TextWrappingModes.NoWrap; nameText.overflowMode = TextOverflowModes.Ellipsis; }
            nameText.text = line.GetSpeakerName();
        }
        if (dialogueText != null)
        {
            if (!_fitted) { TextFit.Auto(dialogueText, 0.5f); dialogueText.overflowMode = TextOverflowModes.Ellipsis; }
            dialogueText.text = ""; // Limpa para o efeito de digitação
        }
        _fitted = true;
        if (nextIcon != null) nextIcon.SetActive(false); // Esconde o ícone no início
        
        if (portraitImage != null)
        {
            if (line.portrait != null)
            {
                portraitImage.sprite = line.portrait;
                portraitImage.gameObject.SetActive(true);
            }
            else
            {
                portraitImage.gameObject.SetActive(false);
            }
        }
    }

    public void Show()
    {
        if (root != null) root.SetActive(true);
    }

    public void Hide()
    {
        if (root != null) root.SetActive(false);
    }

    public bool IsActive => root != null && root.activeSelf;
}

public class DialogueManager : MonoBehaviour
{
    public static DialogueManager Instance;

    [Header("Painéis de Diálogo")]
    [Tooltip("Preencha aqui os elementos da UI da caixa do PLAYER")]
    [SerializeField] private DialogueBoxUI playerBox;
    
    [Tooltip("Preencha aqui os elementos da UI da caixa do NPC")]
    [SerializeField] private DialogueBoxUI npcBox;

    [Header("Configurações")]
    [Tooltip("Velocidade do efeito máquina de escrever (segundos por letra).")]
    public float typingSpeed = 0.02f;

    private System.Collections.Generic.List<DialogueLine> currentLines;
    private int currentLineIndex;
    
    private bool isTyping;
    private Coroutine typingCoroutine;

    // Ação chamada quando o diálogo termina
    private Action onDialogueEnded;

    public bool IsDialogueActive => playerBox.IsActive || npcBox.IsActive;

    /// <summary>The two dialogue boxes' root objects (a cutscene that hides the rest of the UI keeps these).</summary>
    public GameObject[] BoxRoots => new[] { playerBox != null ? playerBox.root : null, npcBox != null ? npcBox.root : null };

    /// <summary>After a battle loaded on top of the city is gone: the city's dialogue manager is the one again.</summary>
    public static void Reclaim()
    {
        if (Instance != null && Instance.isActiveAndEnabled) return;
        foreach (DialogueManager d in FindObjectsByType<DialogueManager>(FindObjectsSortMode.None))
            if (d.isActiveAndEnabled) { Instance = d; return; }
    }

    private void OnDestroy()
    {
        if (Instance == this) { Instance = null; Reclaim(); }
    }

    private void Awake()
    {
        Instance = this;
        playerBox.Hide();
        npcBox.Hide();
    }

    private void Update()
    {
        if (IsDialogueActive && !UIFocus.Blocked && GameInput.InteractDown)
        {
            OnActionPressed();
        }
    }

    public void StartInteractiveDialogue(System.Collections.Generic.List<DialogueLine> linesToPlay, Action onEnd = null)
    {
        currentLines = linesToPlay;
        currentLineIndex = 0;
        DialogueFacing.Begin(currentLines);   // the people in the talk turn to each other
        onDialogueEnded = onEnd; // Guarda o callback
        ShowLine(currentLines[currentLineIndex]);
    }

    public void OnActionPressed()
    {
        if (!IsDialogueActive) return;

        if (isTyping)
        {
            // Se apertar enquanto digita, o texto se completa instantaneamente
            DialogueBoxUI currentBox = currentLines[currentLineIndex].isPlayer ? playerBox : npcBox;
            CompleteTyping(currentBox, currentLines[currentLineIndex].GetText());
        }
        else
        {
            // Se já acabou de digitar, avança para a próxima fala
            NextLine();
        }
    }

    private void NextLine()
    {
        DialogueLine finished = currentLines[currentLineIndex];
        DialogueAnimator.LineEnded(finished.animations, finished.speakerID);
        currentLineIndex++;
        if (currentLineIndex < currentLines.Count)
        {
            RunLineEvent(finished);
            ShowLine(currentLines[currentLineIndex]);
        }
        else
        {
            EndDialogue();
            RunLineEvent(finished);   // after the boxes closed, so e.g. the shop opens on a clean screen
        }
    }

    /// <summary>Raised by a line whose event is "Custom Event" (the line's customEventName).</summary>
    public static event Action<string> OnCustomEvent;

    private void RunLineEvent(DialogueLine line)
    {
        switch (line.eventType)
        {
            case DialogueEventType.OpenShop:
                ShopUI ui = ShopUI.Find();
                if (line.shop == null) Debug.LogWarning("[Dialogue] A line has the event Open Shop but no Shop Data.", this);
                else if (ui == null) Debug.LogWarning("[Dialogue] No ShopUI in the scene.", this);
                else ui.Open(line.shop);
                break;
            case DialogueEventType.CustomEvent:
                if (!string.IsNullOrEmpty(line.customEventName)) OnCustomEvent?.Invoke(line.customEventName);
                break;
        }
    }

    private void ShowLine(DialogueLine line)
    {
        DialogueAnimator.LineStarted(line.animations, line.speakerID);
        DialogueFacing.Line(line);
        DialogueVoice.Play(line);   // the line's voice clip (if any); cuts the previous one
        playerBox.Hide();
        npcBox.Hide();

        if (typingCoroutine != null) StopCoroutine(typingCoroutine);

        if (line.isPlayer)
        {
            playerBox.SetUpLine(line);
            playerBox.Show();
            typingCoroutine = StartCoroutine(TypeDialogue(line.GetText(), playerBox));
        }
        else
        {
            npcBox.SetUpLine(line);
            npcBox.Show();
            typingCoroutine = StartCoroutine(TypeDialogue(line.GetText(), npcBox));
        }
    }

    private IEnumerator TypeDialogue(string fullText, DialogueBoxUI box)
    {
        if (box.dialogueText == null)
        {
            Debug.LogError("[DialogueManager] 'Dialogue Text' is not assigned on the " + (box == playerBox ? "Player Box" : "NPC Box") + " - drag the TMP text of that box into the DialogueManager Inspector.", this);
            isTyping = false;
            yield break;
        }

        isTyping = true;
        // the whole line is set at once (so the box sizes the font for ALL of it) and revealed letter by letter
        box.dialogueText.text = fullText;
        box.dialogueText.maxVisibleCharacters = 0;
        box.dialogueText.ForceMeshUpdate();
        int total = box.dialogueText.textInfo.characterCount;
        for (int shown = 1; shown <= total; shown++)
        {
            box.dialogueText.maxVisibleCharacters = shown;
            yield return new WaitForSeconds(typingSpeed);
        }

        CompleteTyping(box, fullText);
    }

    private void CompleteTyping(DialogueBoxUI box, string fullText)
    {
        isTyping = false;
        if (typingCoroutine != null) StopCoroutine(typingCoroutine);
        
        box.dialogueText.text = fullText;
        box.dialogueText.maxVisibleCharacters = 99999;
        if (box.nextIcon != null) box.nextIcon.SetActive(true); // Mostra o triângulo indicativo
    }

    static float _endedAt = -10f;
    /// <summary>A talk ended a moment ago: the press that closed it must not open another one.</summary>
    public static bool JustEnded => Time.unscaledTime - _endedAt < 0.35f;

    private void EndDialogue()
    {
        _endedAt = Time.unscaledTime;
        DialogueVoice.Stop();
        DialogueFacing.End();
        playerBox.Hide();
        npcBox.Hide();
        currentLines = null;

        // Dispara o callback para o NPC saber que acabou e reseta
        onDialogueEnded?.Invoke();
        onDialogueEnded = null;
    }
}