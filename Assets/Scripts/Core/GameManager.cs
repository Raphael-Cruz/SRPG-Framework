using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    // Guarda o nome da cena de exploração para podermos voltar depois
    public string PreviousSceneName { get; private set; }

    private void Awake()
    {
        // Singleton pattern
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    public void GoToBattleScene(string battleSceneName)
    {
        // from the city (Kirkestrand and its districts): the battle goes ON TOP, the city sleeps and comes back as it was
        if (ExplorationDistrict.Any) { ExplorationDistrict.GoToBattle(battleSceneName); return; }

        // Salva a cena atual antes de mudar
        PreviousSceneName = SceneManager.GetActiveScene().name;
        
        // Carrega a cena de batalha (com a tela de loading)
        LoadingScreen.Load(battleSceneName);
    }

    // ------------------------------------------------------------------ battle on top of the current scene

    /// <summary>True while a battle runs loaded additively over a scene that is waiting to continue.</summary>
    public bool InAdditiveBattle { get; private set; }
    string _battleScene;
    Scene _returnScene;
    Action<bool> _onBattleDone;
    System.Collections.Generic.HashSet<GameObject> _strayCheck;

    /// <summary>The GameManager, created if the scene has none (e.g. the intro cutscenes).</summary>
    public static GameManager Ensure()
    {
        if (Instance == null) new GameObject("GameManager").AddComponent<GameManager>();
        return Instance;
    }

    /// <summary>
    /// Loads a battle scene ADDITIVELY: the current scene is not destroyed (the caller hides what it needs to) and
    /// gets control back with the result when the battle ends (onDone(victory)).
    /// </summary>
    public void StartBattleAdditive(string battleSceneName, Action<bool> onDone)
    {
        StartCoroutine(LoadBattleRoutine(battleSceneName, onDone));
    }

    IEnumerator LoadBattleRoutine(string battleSceneName, Action<bool> onDone)
    {
        _returnScene = SceneManager.GetActiveScene();
        PreviousSceneName = _returnScene.name;
        _battleScene = battleSceneName;
        _onBattleDone = onDone;
        InAdditiveBattle = true;
        // what the waiting scene has now: anything new that appears in it during the battle was made BY the battle
        // (units spawned while it was still the active scene) and must leave with the battle
        var before = new System.Collections.Generic.HashSet<GameObject>(_returnScene.GetRootGameObjects());
        UnityEngine.Events.UnityAction<Scene, LoadSceneMode> onLoaded = (sc, m) => { if (sc.name == battleSceneName) SceneManager.SetActiveScene(sc); };
        SceneManager.sceneLoaded += onLoaded;
        LoadingScreen.ShowNow();                                    // the caller has already faded to black
        var op = SceneManager.LoadSceneAsync(battleSceneName, LoadSceneMode.Additive);
        while (!op.isDone) yield return null;
        SceneManager.sceneLoaded -= onLoaded;
        var battle = SceneManager.GetSceneByName(battleSceneName);
        if (battle.IsValid()) SceneManager.SetActiveScene(battle);   // its lighting / render settings, and new objects go there
        // a few frames for the battle's Start() to spawn its units, then move strays into the battle scene
        for (int i = 0; i < 10; i++)
        {
            yield return null;
            if (!battle.IsValid()) break;
            foreach (var go in _returnScene.GetRootGameObjects())
                if (!before.Contains(go)) SceneManager.MoveGameObjectToScene(go, battle);
        }
        _strayCheck = before;
        yield return LoadingScreen.WaitUntilReady();
        LoadingScreen.Hide();
    }

    /// <summary>Called by the BattleManager when the battle is over.</summary>
    public void ReturnFromBattle(bool victory)
    {
        if (!InAdditiveBattle) { ReturnToExploration(); return; }
        StartCoroutine(UnloadBattleRoutine(victory));
    }

    IEnumerator UnloadBattleRoutine(bool victory)
    {
        InAdditiveBattle = false;
        if (!victory) yield return new WaitForSecondsRealtime(1.2f);  // let the last blow land (a victory already had its screen)
        var battleScene = SceneManager.GetSceneByName(_battleScene);
        if (_strayCheck != null && battleScene.IsValid() && _returnScene.IsValid())
            foreach (var go in _returnScene.GetRootGameObjects())
                if (!_strayCheck.Contains(go)) SceneManager.MoveGameObjectToScene(go, battleScene);   // leaves with the battle
        var op = SceneManager.UnloadSceneAsync(_battleScene);
        while (op != null && !op.isDone) yield return null;
        if (_returnScene.IsValid() && _returnScene.isLoaded) SceneManager.SetActiveScene(_returnScene);
        var done = _onBattleDone; _onBattleDone = null;
        done?.Invoke(victory);
        // the victory screen leaves black + LOADING up: if the waiting scene did not take it away itself, it goes
        // once that scene is drawing smoothly again
        if (LoadingScreen.IsShowing)
        {
            yield return LoadingScreen.WaitUntilReady();
            LoadingScreen.Hide();
        }
    }

    /// <summary>The battle running now (additive) and the scene waiting under it (empty when not additive).</summary>
    public string AdditiveBattleScene => InAdditiveBattle ? _battleScene : "";
    public string AdditiveReturnScene => InAdditiveBattle && _returnScene.IsValid() ? _returnScene.name : "";

    /// <summary>Battle menu > Retreat: the battle starts again from the beginning (same scene, same result callback).</summary>
    public void RestartBattle()
    {
        ResetForRestart();
        if (InAdditiveBattle) { StartCoroutine(RestartAdditiveRoutine()); return; }
        LoadingScreen.ShowNow();
        LoadingScreen.Load(SceneManager.GetActiveScene().name);
    }

    // What lives on between scenes and must start over with the battle (Retreat): the battle's music restarts from
    // the beginning (the scene asks for the same track, which is ignored while it is still playing), no voice line or
    // floating damage number carries over, and the effects are not left ducked.
    static void ResetForRestart()
    {
        if (MusicManager.instance != null) MusicManager.instance.StopNow();   // a fade would still be "playing" when the scene asks for the track again
        BattleVoices.StopAll();
        DialogueVoice.Stop();
        DamageNumbersUI.ClearAll();
        AudioManager.SetEffectsDuck(1f);
    }

    IEnumerator RestartAdditiveRoutine()
    {
        string scene = _battleScene;
        var onDone = _onBattleDone;
        LoadingScreen.ShowNow();
        yield return null;
        var battleScene = SceneManager.GetSceneByName(scene);
        if (_strayCheck != null && battleScene.IsValid() && _returnScene.IsValid())
            foreach (var go in _returnScene.GetRootGameObjects())
                if (!_strayCheck.Contains(go)) SceneManager.MoveGameObjectToScene(go, battleScene);   // leaves with the battle
        if (_returnScene.IsValid() && _returnScene.isLoaded) SceneManager.SetActiveScene(_returnScene);
        var op = SceneManager.UnloadSceneAsync(scene);
        while (op != null && !op.isDone) yield return null;
        InAdditiveBattle = false;
        yield return LoadBattleRoutine(scene, onDone);
    }

    /// <summary>Quick-Save: the battle is left for the title screen; nothing waits for its result any more.</summary>
    public void AbandonAdditiveBattle()
    {
        InAdditiveBattle = false;
        _onBattleDone = null;
        _strayCheck = null;
    }

    public void ReturnToExploration()
    {
        if (!string.IsNullOrEmpty(PreviousSceneName))
        {
            LoadingScreen.Load(PreviousSceneName);
        }
        else
        {
            Debug.LogWarning("Nenhuma cena anterior salva!");
            LoadingScreen.Hide();   // (a battle played on its own in the Editor: nowhere to go, do not stay black)
        }
    }
}