using System;
using UnityEngine;

public enum BattleState
{
    Preparing,
    Fighting,
    Victory,
    Defeat
}


// The battle director. Answers "is a battle happening, and who's winning" -
// nothing more. It does not move units, decide AI actions, calculate
// damage, or decide encounter composition; those stay in MovementSystem/
// UnitMovementController, (future) EnemyAI, (future) CombatSystem, and
// (future) EncounterManager respectively. BattleManager only starts/stops
// the systems that do that work and tracks win/loss.
public class BattleManager : MonoBehaviour
{
    public static BattleManager Instance { get; private set; }

    [SerializeField] private TurnManager turnManager;
    [SerializeField] private InitiativeOrderSystem initiativeOrder;

    [Header("Conditions")]
    [Tooltip("Lista de condições para o jogador ganhar. Se QUALQUER UMA for atingida, é Vitória.")]
    public System.Collections.Generic.List<BattleCondition> winConditions;
    
    [Tooltip("Lista de condições para o jogador perder. Se QUALQUER UMA for atingida, é Derrota.")]
    public System.Collections.Generic.List<BattleCondition> lossConditions;

    [Header("Defeated playable characters")]
    [Tooltip("O que acontece com um personagem jogável que cai nesta batalha. " +
             "Follow Difficulty: segue a dificuldade do jogo (Rookie = K.O., só some em fade e volta depois; Veteran = morre). " +
             "Always Knock Out: ninguém morre nesta batalha, em qualquer dificuldade (ex.: a batalha da intro). " +
             "Always Die: morre sempre, em qualquer dificuldade (para testar a morte / a cena do túmulo).")]
    [UnityEngine.Serialization.FormerlySerializedAs("playersOnlyWithdraw")]
    public PlayerDefeatRule playerDefeat = PlayerDefeatRule.FollowDifficulty;

    /// <summary>(old name) true when nobody dies in this battle.</summary>
    public bool playersOnlyWithdraw => playerDefeat == PlayerDefeatRule.AlwaysKnockOut;

    [Header("Units that can't fall")]
    [Tooltip("Units (by their UnitData) that never fall in this battle: when their HP drops below 1 they shout " +
             "(Last Stand State) and get all their HP back - e.g. Mads in the intro battle.")]
    public System.Collections.Generic.List<UnitData> unitsThatCantFall = new System.Collections.Generic.List<UnitData>();
    [Tooltip("Animator state played by such a unit when it rallies.")]
    public string lastStandState = "Standing Taunt Battlecry";

    /// <summary>True when this unit may not fall in this battle (it rallies instead).</summary>
    public bool CantFall(Unit u) => u != null && u.Data != null && unitsThatCantFall != null && unitsThatCantFall.Contains(u.Data);

    [Header("Rewards (victory screen)")]
    [Tooltip("EXP every party member who did not fall gets for winning this battle (on top of what it earned fighting). " +
             "100 EXP = one level.")]
    public int victoryBonusExp = 0;
    [Tooltip("If set, the Victory Bonus EXP is only given when THIS unit was defeated in the battle (e.g. the bandit " +
             "leader, who may run away). Empty = always given for winning.")]
    public UnitData bonusExpOnlyIfDefeated;

    [Tooltip("Optional goals shown in Battle menu > Conditions (EN / PT), e.g. \"Free the hostage\". Text only: what " +
             "happens is done by the scene's scripts (HostageRescue, LeaderEscape...).")]
    public System.Collections.Generic.List<LocalizedText> optionalObjectives = new System.Collections.Generic.List<LocalizedText>();

    [Header("Party")]
    [Tooltip("Characters who join the party for good when this battle is WON (after the victory screen's EXP): their " +
             "level becomes the party's highest (e.g. Mads after the intro battle). See UnitData.joinsLater.")]
    public System.Collections.Generic.List<UnitData> partyJoinsOnVictory = new System.Collections.Generic.List<UnitData>();

    /// <summary>The bonus EXP the party really gets for winning (0 when its unit had to be defeated and was not).</summary>
    public int VictoryBonusExp => bonusExpOnlyIfDefeated == null || _bonusUnitDefeated ? Mathf.Max(0, victoryBonusExp) : 0;
    bool _bonusUnitDefeated;
    bool _listeningDeaths;

    void OnAnyUnitDied(Unit u)
    {
        if (u != null && bonusExpOnlyIfDefeated != null && u.Data == bonusExpOnlyIfDefeated) _bonusUnitDefeated = true;
    }

    void OnDestroy()
    {
        if (_listeningDeaths && UnitManager.Instance != null) UnitManager.Instance.OnUnitDied -= OnAnyUnitDied;
    }
    [Tooltip("Gold the party gets for winning.")]
    public int rewardGold = 0;
    [Tooltip("Items the party gets for winning (names in the item database). Enemies' drops are added to these.")]
    [ItemSearch] public System.Collections.Generic.List<string> rewardItems = new System.Collections.Generic.List<string>();

    public BattleState State { get; private set; } = BattleState.Preparing;

    public event Action<BattleState> OnBattleStateChanged;
    public event Action OnVictory;
    public event Action OnDefeat;


    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }


    // Call once units already exist and are registered with
    // InitiativeOrderSystem - spawning enemies, placing units, and any
    // other "Preparing" work belongs to EncounterManager, upstream of this
    // call, not inside it.
    public void StartBattle()
    {
        // a quick-saved battle being resumed: put its state back instead of starting from the beginning
        VictoryPoses.HideDeadScene();      // the dead-player mini scene is only for the victory
        GridManager.Instance?.Refine();    // the map is fully loaded now: rocks / walls block their tiles
        if (!_listeningDeaths && UnitManager.Instance != null) { UnitManager.Instance.OnUnitDied += OnAnyUnitDied; _listeningDeaths = true; }
        if (QuickSave.TryResumeBattle(this, turnManager, HandleUnitTurnEnded, SetState)) return;

        QuickSave.SnapshotBattleStart();   // what Retreat puts back (the inventory as the battle began)
        BattleStats.Reset();               // the victory screen's numbers start here
        BattleRewards.Reset(rewardGold, rewardItems);
        SetState(BattleState.Preparing);

        SetState(BattleState.Fighting);

        turnManager.OnUnitTurnEnded += HandleUnitTurnEnded;

        turnManager.StartBattle();
    }


    // A turn ending is a cheap, convenient moment to double-check win/loss
    // as a safety net. The primary trigger is still expected to be
    // whatever combat/death system reduces a unit's HP to 0 calling
    // CheckBattleEnd() directly, right after marking that unit dead.
    private void HandleUnitTurnEnded(Unit unit)
    {
        CheckBattleEnd();
    }


    // Call this after any unit dies. Public so a future CombatSystem (or
    // anything else that can kill a unit) can trigger the check without
    // BattleManager needing to know how or why a unit died.
    public void CheckBattleEnd()
    {
        if (State != BattleState.Fighting)
        {
            Debug.LogWarning($"CheckBattleEnd chamado mas o estado atual é {State}");
            return;
        }

        Debug.Log("Verificando fim de batalha...");

        // Verifica primeiro as condições de Derrota
        if (lossConditions != null && lossConditions.Count > 0)
        {
            foreach (var condition in lossConditions)
            {
                if (condition != null && condition.IsConditionMet(this))
                {
                    Debug.Log($"Condição de derrota atingida: {condition.name}");
                    Defeat();
                    return; // Interrompe pois a batalha acabou
                }
            }
        }
        else
        {
            Debug.Log("Nenhuma condição de derrota configurada na lista Loss Conditions.");
        }

        // Se não perdeu, verifica as condições de Vitória
        if (winConditions != null && winConditions.Count > 0)
        {
            foreach (var condition in winConditions)
            {
                if (condition != null)
                {
                    bool met = condition.IsConditionMet(this);
                    Debug.Log($"Checando condição de vitória '{condition.name}': {met}");
                    if (met)
                    {
                        Victory();
                        return; // Interrompe pois a batalha acabou
                    }
                }
            }
        }
        else
        {
            Debug.LogWarning("A lista Win Conditions está vazia ou nula no BattleManager!");
        }
    }


    private void Victory()
    {
        SetState(BattleState.Victory);
        EndBattle();

        Debug.Log("Battle Won");
        OnVictory?.Invoke();
        // (the win line is spoken in the victory scene, once the last death / dialogue is over: VictoryScreenUI)

        // the victory scene and screen (EXP, rewards, grade); Continue goes back to exploration (or to the scene that
        // opened the battle on top, like the intro)
        VictoryScreenUI.Play(() =>
        {
            // new party members, at the level the party reached on the victory screen
            if (partyJoinsOnVictory != null)
                foreach (UnitData d in partyJoinsOnVictory)
                    if (!HostageRescue.IsUnfreedHostage(d)) PartyJoin.Join(d);   // a hostage never freed is gone
            // a talk on the battle map before going home (PostVictoryScene), if the battle has one
            StartCoroutine(AfterVictoryScreen());
        });
    }


    private System.Collections.IEnumerator AfterVictoryScreen()
    {
        PostVictoryScene scene = PostVictoryScene.Find();
        if (scene != null) yield return scene.Play();
        if (GameManager.Instance != null) GameManager.Instance.ReturnFromBattle(true);
    }


    private void Defeat()
    {
        SetState(BattleState.Defeat);
        EndBattle();

        Debug.Log("Battle Lost");
        OnDefeat?.Invoke();

        // O ideal seria chamar GameManager.Instance.GoToGameOverScene()
        // Mas como ainda não foi criada, vamos apenas voltar para a cena de exploração
        if (GameManager.Instance != null)
        {
            GameManager.Instance.ReturnFromBattle(false);
        }
    }


    private void EndBattle()
    {
        // The party "sleeps and rests": AP is restored for the next battle.
        if (InitiativeOrderSystem.Instance != null)
        {
            foreach (Unit unit in InitiativeOrderSystem.Instance.AllUnits)
                if (unit != null) unit.RestoreAP();
        }

        turnManager.OnUnitTurnEnded -= HandleUnitTurnEnded;
        turnManager.Halt();
    }


    private void SetState(BattleState newState)
    {
        State = newState;
        OnBattleStateChanged?.Invoke(newState);
    }
}