using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Controla a esteira horizontal de 5 slots da ordem de turnos (Direita -> Esquerda).
/// O 3º objeto (Slot Central) é SEMPRE o personagem da vez, com escala 1.0.
/// Os 4 objetos laterais (2 à esquerda, 2 à direita) possuem escala 0.75.
/// O container permanece 100% fixo no seu lugar na UI.
/// </summary>
public class TurnOrderRouletteUI : MonoBehaviour
{
    [Header("Configuração de Prefab e Container")]
    [Tooltip("Prefab do cartão com o componente TurnOrderCardUI.")]
    [SerializeField] private GameObject cardPrefab;

    [Tooltip("Transform onde os cartões serão instanciados.")]
    [SerializeField] private RectTransform container;

    [Header("Layout Horizontal")]
    [Tooltip("Espaçamento em pixels entre cada um dos 5 cartões.")]
    [SerializeField] private float slotSpacing = 95f;

    [Header("Animação da Esteira")]
    [Tooltip("Duração da transição da esteira deslizando para a esquerda.")]
    [SerializeField] private float slideDuration = 0.35f;

    [Header("Destaque e Escalas")]
    [SerializeField] private float centerScale = 1.0f;
    [SerializeField] private float sideScale = 0.75f;
    [SerializeField] private float sideAlpha = 0.75f;

    // 5 slots visuais fixos
    // Índice 0 = Passado -2 (Esquerda extrema)
    // Índice 1 = Passado -1 (Esquerda imediata)
    // Índice 2 = CENTRO (Vez Atual)
    // Índice 3 = Futuro +1 (Direita imediata)
    // Índice 4 = Futuro +2 (Direita extrema)
    private TurnOrderCardUI[] activeCards = new TurnOrderCardUI[5];
    private Vector2[] slotAnchoredPositions = new Vector2[5];

    // Histórico de turnos passados
    private List<Unit> recentHistory = new List<Unit>();

    private Coroutine slideCoroutine;

    private void Awake()
    {
        if (container == null)
            container = GetComponent<RectTransform>();

        // Desativa HorizontalLayoutGroup se existir para evitar conflitos de posição/escala
        HorizontalLayoutGroup hlg = container.GetComponent<HorizontalLayoutGroup>();
        if (hlg != null)
        {
            hlg.enabled = false;
        }

        // Garante que o container tenha RectMask2D para nada vazar para fora do painel
        if (container.GetComponent<RectMask2D>() == null && container.GetComponent<Mask>() == null)
        {
            container.gameObject.AddComponent<RectMask2D>();
        }

        CalculateSlotPositions();
        InitializeCards();
    }

    private void Start()
    {
        FindRoundTexts();
        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnUnitTurnStarted += HandleUnitTurnStarted;
            TurnManager.Instance.OnRoundStarted += HandleRoundStarted;
            RefreshRouletteImmediate();
        }
        RefreshRound();
    }

    private void OnDestroy()
    {
        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnUnitTurnStarted -= HandleUnitTurnStarted;
            TurnManager.Instance.OnRoundStarted -= HandleRoundStarted;
        }
    }

    // ------------------------------------------------------------------ round counter
    // "Round" label + its child "Output" (the number of the current round: 1, 2, 3...).

    [Header("Round counter")]
    [Tooltip("The 'Round' label. Empty = the child named 'Round' is found by itself.")]
    [SerializeField] private TMPro.TMP_Text roundLabel;
    [Tooltip("The round number. Empty = the child 'Output' of the Round label.")]
    [SerializeField] private TMPro.TMP_Text roundOutput;

    private static readonly LocalizedText RoundWord = new LocalizedText("Round", "Rodada");
    private string roundLabelTail = "";      // keeps whatever followed the word in your label (e.g. a line break)

    private void FindRoundTexts()
    {
        if (roundLabel == null)
            foreach (var t in GetComponentsInChildren<TMPro.TMP_Text>(true))
                if (t.name == "Round") { roundLabel = t; break; }
        if (roundOutput == null && roundLabel != null)
        {
            var o = roundLabel.transform.Find("Output");
            if (o != null) roundOutput = o.GetComponent<TMPro.TMP_Text>();
        }
        if (roundLabel != null)
        {
            string s = roundLabel.text ?? "";
            int i = 0; while (i < s.Length && !char.IsWhiteSpace(s[i])) i++;
            roundLabelTail = s.Substring(i);
        }
    }

    private void HandleRoundStarted(int round) { RefreshRound(); }

    private void RefreshRound()
    {
        if (roundLabel != null) roundLabel.text = RoundWord.Current + roundLabelTail;
        if (roundOutput != null)
        {
            int r = TurnManager.Instance != null ? TurnManager.Instance.RoundNumber : 0;
            roundOutput.text = r > 0 ? r.ToString() : "";
        }
    }

    private void CalculateSlotPositions()
    {
        // Centro (índice 2) fica exatamente no (0, 0) local do container
        // Slots da esquerda: -2 * spacing e -1 * spacing
        // Slots da direita: +1 * spacing e +2 * spacing
        for (int i = 0; i < 5; i++)
        {
            float xOffset = (i - 2) * slotSpacing;
            slotAnchoredPositions[i] = new Vector2(xOffset, 0f);
        }
    }

    private void InitializeCards()
    {
        if (cardPrefab == null || container == null) return;

        for (int i = 0; i < 5; i++)
        {
            GameObject obj = Instantiate(cardPrefab, container);
            RectTransform rt = obj.GetComponent<RectTransform>();
            if (rt != null)
            {
                // Trava âncoras e pivot no centro para controle matemático exato
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = slotAnchoredPositions[i];
            }

            TurnOrderCardUI card = obj.GetComponent<TurnOrderCardUI>();
            activeCards[i] = card;

            ApplySlotStyling(card, i);
            card.SetUnit(null);
        }
    }

    private void ApplySlotStyling(TurnOrderCardUI card, int slotIndex)
    {
        if (card == null) return;

        if (slotIndex == 2) // Centro (Vez Atual)
        {
            card.SetScale(centerScale);
            card.SetAlpha(1.0f);
            card.transform.SetAsLastSibling(); // renderiza sobreposto se encostar
        }
        else // Laterais (2 à esquerda e 2 à direita)
        {
            card.SetScale(sideScale);
            card.SetAlpha(sideAlpha);
        }
    }

    private void HandleUnitTurnStarted(Unit currentUnit)
    {
        if (currentUnit == null) return;

        if (slideCoroutine != null)
        {
            StopCoroutine(slideCoroutine);
            slideCoroutine = null;
        }

        slideCoroutine = StartCoroutine(SlideRoutine(currentUnit));
    }

    // ------------------------------------------------------------------ Fog of Intent
    // The enemy phase is one "?" card: nobody knows who strikes next. It stays in the middle until the enemy phase
    // is over (no slide between enemies), then the roulette moves on.

    private struct Entry { public Unit unit; public bool mystery; }
    private bool centerIsMystery;

    // the round as the roulette shows it: every non-enemy unit, and one "?" for each run of enemies
    private List<Entry> FogEntries()
    {
        var list = new List<Entry>();
        if (TurnManager.Instance == null || TurnManager.Instance.TurnOrder == null) return list;
        foreach (Unit u in TurnManager.Instance.TurnOrder)
        {
            if (u == null || !u.IsAlive) continue;
            if (u.Team == UnitTeam.Enemy)
            {
                if (list.Count > 0 && list[list.Count - 1].mystery) continue;
                list.Add(new Entry { mystery = true });
            }
            else list.Add(new Entry { unit = u });
        }
        // the round goes on round after round: a "?" at both ends is the same enemy phase
        if (list.Count > 1 && list[0].mystery && list[list.Count - 1].mystery) list.RemoveAt(list.Count - 1);
        return list;
    }

    private Entry[] Calculate5Fog(Unit current)
    {
        var result = new Entry[5];
        List<Entry> e = FogEntries();
        if (e.Count == 0) { result[2] = new Entry { unit = current }; return result; }
        int c = -1;
        for (int i = 0; i < e.Count; i++)
            if ((current != null && current.Team == UnitTeam.Enemy) ? e[i].mystery : e[i].unit == current) { c = i; break; }
        if (c < 0) { result[2] = current != null && current.Team == UnitTeam.Enemy ? new Entry { mystery = true } : new Entry { unit = current }; return result; }
        for (int k = -2; k <= 2; k++)
        {
            if (k != 0 && Mathf.Abs(k) >= e.Count) continue;           // too few entries: no repeats around the middle
            result[k + 2] = e[((c + k) % e.Count + e.Count) % e.Count];
        }
        return result;
    }

    private void ApplyEntries(Entry[] entries)
    {
        for (int i = 0; i < 5; i++)
        {
            if (activeCards[i] == null) continue;
            if (entries[i].mystery) activeCards[i].SetMystery(); else activeCards[i].SetUnit(entries[i].unit);
            ApplySlotStyling(activeCards[i], i);
        }
        centerIsMystery = entries[2].mystery;
    }

    private IEnumerator SlideRoutine(Unit newCurrentUnit)
    {
        if (BattleFog.IntentHidden)
        {
            Entry[] target = Calculate5Fog(newCurrentUnit);
            bool stay = centerIsMystery && target[2].mystery;          // the next enemy of the same phase: the "?" stays
            if (!stay && recentHistory.Count > 0 && slideDuration > 0f) yield return SlideLeft();
            ApplyEntries(target);
            UpdateHistory(newCurrentUnit);
            slideCoroutine = null;
            yield break;
        }
        centerIsMystery = false;

        Unit[] targetUnits = Calculate5Units(newCurrentUnit);

        // Se for o primeiro turno da partida, já nasce diretamente no centro com 2 para cada lado
        if (recentHistory.Count == 0 || slideDuration <= 0f)
        {
            ApplyUnitsToCards(targetUnits);
            UpdateHistory(newCurrentUnit);
            yield break;
        }

        // Animação da esteira: desliza suavemente para a esquerda (-slotSpacing)
        float elapsed = 0f;
        Vector2[] startPos = new Vector2[5];
        for (int i = 0; i < 5; i++)
        {
            RectTransform rt = activeCards[i].GetComponent<RectTransform>();
            startPos[i] = rt.anchoredPosition;
        }

        while (elapsed < slideDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / slideDuration);
            t = Mathf.SmoothStep(0f, 1f, t);

            for (int i = 0; i < 5; i++)
            {
                RectTransform rt = activeCards[i].GetComponent<RectTransform>();
                rt.anchoredPosition = Vector2.Lerp(startPos[i], startPos[i] - new Vector2(slotSpacing, 0f), t);
            }
            yield return null;
        }

        // Retorna as posições das âncoras para os slots cravados
        for (int i = 0; i < 5; i++)
        {
            RectTransform rt = activeCards[i].GetComponent<RectTransform>();
            rt.anchoredPosition = slotAnchoredPositions[i];
        }

        // Atualiza os portraits e escalas para a nova rodada
        ApplyUnitsToCards(targetUnits);
        UpdateHistory(newCurrentUnit);
        slideCoroutine = null;
    }

    private IEnumerator SlideLeft()
    {
        float elapsed = 0f;
        var startPos = new Vector2[5];
        for (int i = 0; i < 5; i++) startPos[i] = activeCards[i].GetComponent<RectTransform>().anchoredPosition;
        while (elapsed < slideDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / slideDuration));
            for (int i = 0; i < 5; i++)
                activeCards[i].GetComponent<RectTransform>().anchoredPosition = Vector2.Lerp(startPos[i], startPos[i] - new Vector2(slotSpacing, 0f), t);
            yield return null;
        }
        for (int i = 0; i < 5; i++) activeCards[i].GetComponent<RectTransform>().anchoredPosition = slotAnchoredPositions[i];
    }

    private void UpdateHistory(Unit currentUnit)
    {
        recentHistory.Add(currentUnit);
        if (recentHistory.Count > 10)
        {
            recentHistory.RemoveAt(0);
        }
    }

    /// <summary>
    /// Calcula os 5 combatentes garantindo que o Slot 2 seja o centro,
    /// preenchendo circularmente caso o histórico ainda não tenha 2 turnos passados.
    /// </summary>
    private Unit[] Calculate5Units(Unit currentUnit)
    {
        Unit[] result = new Unit[5];

        // Slot 2 = CENTRO (Vez Atual)
        result[2] = currentUnit;

        // Se já temos histórico real de jogadas passadas
        if (recentHistory.Count >= 2)
        {
            result[1] = recentHistory[recentHistory.Count - 1];
            result[0] = recentHistory[recentHistory.Count - 2];
        }
        else if (recentHistory.Count == 1)
        {
            result[1] = recentHistory[0];
            // Para o slot 0, busca quem viria antes no ciclo
            List<Unit> previous = GetPreviousAliveUnits(currentUnit, 2);
            if (previous.Count >= 2) result[0] = previous[1];
            else if (previous.Count >= 1) result[0] = previous[0];
        }
        else
        {
            // Início da partida: preenche os 2 slots da esquerda com os anteriores do ciclo
            List<Unit> previous = GetPreviousAliveUnits(currentUnit, 2);
            if (previous.Count >= 1) result[1] = previous[0];
            if (previous.Count >= 2) result[0] = previous[1];
        }

        // Futuro (+1 e +2) a partir da lista viva do TurnManager
        List<Unit> upcoming = GetUpcomingAliveUnits(currentUnit, 2);
        if (upcoming.Count >= 1) result[3] = upcoming[0];
        if (upcoming.Count >= 2) result[4] = upcoming[1];

        return result;
    }

    private List<Unit> GetPreviousAliveUnits(Unit currentUnit, int countNeeded)
    {
        List<Unit> list = new List<Unit>();
        if (TurnManager.Instance == null) return list;

        IReadOnlyList<Unit> turnOrder = TurnManager.Instance.TurnOrder;
        if (turnOrder == null || turnOrder.Count == 0) return list;

        int currentIdx = GetCurrentUnitIndex(currentUnit, turnOrder);
        int searchIdx = currentIdx - 1;
        int maxLoop = turnOrder.Count * 2;
        int loops = 0;

        while (list.Count < countNeeded && loops < maxLoop)
        {
            if (searchIdx < 0)
                searchIdx = turnOrder.Count - 1;

            Unit candidate = turnOrder[searchIdx];
            if (candidate != null && candidate.IsAlive && candidate != currentUnit && !list.Contains(candidate))
            {
                list.Add(candidate);
            }

            searchIdx--;
            loops++;
        }

        return list;
    }

    private List<Unit> GetUpcomingAliveUnits(Unit currentUnit, int countNeeded)
    {
        List<Unit> list = new List<Unit>();
        if (TurnManager.Instance == null) return list;

        IReadOnlyList<Unit> turnOrder = TurnManager.Instance.TurnOrder;
        if (turnOrder == null || turnOrder.Count == 0) return list;

        int currentIdx = GetCurrentUnitIndex(currentUnit, turnOrder);
        int searchIdx = currentIdx + 1;
        int maxLoop = turnOrder.Count * 2;
        int loops = 0;

        while (list.Count < countNeeded && loops < maxLoop)
        {
            if (searchIdx >= turnOrder.Count)
                searchIdx = 0;

            Unit candidate = turnOrder[searchIdx];
            if (candidate != null && candidate.IsAlive && candidate != currentUnit && !list.Contains(candidate))
            {
                list.Add(candidate);
            }

            searchIdx++;
            loops++;
        }

        return list;
    }

    private int GetCurrentUnitIndex(Unit currentUnit, IReadOnlyList<Unit> turnOrder)
    {
        for (int i = 0; i < turnOrder.Count; i++)
        {
            if (turnOrder[i] == currentUnit) return i;
        }
        return 0;
    }

    private void ApplyUnitsToCards(Unit[] units)
    {
        for (int i = 0; i < 5; i++)
        {
            if (activeCards[i] != null)
            {
                activeCards[i].SetUnit(units[i]);
                ApplySlotStyling(activeCards[i], i);
            }
        }
    }

    public void RefreshRouletteImmediate()
    {
        if (TurnManager.Instance != null && TurnManager.Instance.CurrentUnit != null && BattleFog.IntentHidden)
        {
            ApplyEntries(Calculate5Fog(TurnManager.Instance.CurrentUnit));
            return;
        }
        if (TurnManager.Instance != null && TurnManager.Instance.CurrentUnit != null)
        {
            Unit[] targetUnits = Calculate5Units(TurnManager.Instance.CurrentUnit);
            ApplyUnitsToCards(targetUnits);
        }
    }
}
