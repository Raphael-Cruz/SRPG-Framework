using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class DialogueLine
{
    [Header("Identificação")]
    public string speakerName;
    public string speakerID;
    
    [Tooltip("Marque se esta fala for do Player. Se desmarcado, será considerado NPC.")]
    public bool isPlayer; 

    [Header("Visual")]
    public Sprite portrait;

    [Header("Conteúdo")]
    [Tooltip("Texto antigo (um idioma só). Usado apenas se o texto localizado abaixo estiver vazio.")]
    [TextArea(3, 5)]
    public string text;

    [Header("Localização (EN / PT)")]
    [Tooltip("Fala em inglês e português. Se preenchida, substitui o campo 'text'.")]
    public LocalizedText localizedText;

    [Tooltip("Nome de quem fala em inglês e português (opcional; vazio usa 'speakerName').")]
    public LocalizedText localizedSpeakerName;

    // The line in the current game language (falls back to the old single-language field).
    public string GetText()
    {
        string localized = localizedText.Current;
        return !string.IsNullOrEmpty(localized) ? localized : text;
    }

    public string GetSpeakerName()
    {
        string localized = localizedSpeakerName.Current;
        return !string.IsNullOrEmpty(localized) ? localized : speakerName;
    }
    
    public float displayTime = 3f;

    [Header("Voz (opcional)")]
    [Tooltip("Áudio da fala (mp3/wav/ogg). Toca quando a fala aparece e para quando passa para a próxima.")]
    public AudioClip voiceClip;
    [Range(0f, 1.5f)] public float voiceVolume = 1f;

    [Header("Animações (opcional)")]
    [Tooltip("Animações desta fala: de quem fala (Actor ID vazio) ou de outros personagens (Actor ID deles). "
           + "Cada uma toca no início da fala, no fim, ou em loop enquanto a fala estiver na tela. "
           + "Os personagens precisam do componente DialogueActor.")]
    public List<DialogueAnimation> animations = new List<DialogueAnimation>();

    [Header("Evento (opcional)")]
    [Tooltip("Algo que acontece quando esta fala termina (ao apertar para passar da fala). Se for a última fala, acontece depois que a caixa fecha.")]
    public DialogueEventType eventType = DialogueEventType.None;

    [Tooltip("Loja a abrir (usado quando o evento é Open Shop).")]
    public ShopData shop;

    [Tooltip("Nome do evento (usado quando o evento é Custom Event): quem quiser ouvir usa DialogueManager.OnCustomEvent.")]
    public string customEventName;
}

public enum DialogueEventType
{
    None,
    OpenShop,
    CustomEvent
}

[CreateAssetMenu(fileName = "New Dialogue Sequence", menuName = "SRPG/Dialogue/Sequence")]
public class DialogueSequence : ScriptableObject
{
    [Header("Primeira Conversa (Sequencial)")]
    [Tooltip("Estas falas tocarão em ordem, uma após a outra, na primeira vez que falar com o NPC.")]
    public List<DialogueLine> firstTimeLines;

    [Header("Conversas Seguintes (Sorteio)")]
    [Tooltip("Após a primeira vez, o NPC sorteará apenas UMA destas linhas para falar por interação.")]
    public List<DialogueLine> randomRepeatedLines;
}