using UnityEngine;
using UnityEngine.SceneManagement;

namespace ForestIntro
{
    /// <summary>
    /// When the ChapelScene ritual ends (BishopProcession fades to black), load the forest intro instead of
    /// leaving Play Mode. Nothing has to be added to the chapel scene: this hooks itself when that scene loads.
    /// The forest scene starts black, so the fade continues without a flash.
    /// </summary>
    public static class ChapelToForestLink
    {
        public const string ChapelScene = "ChapelScene";
        public const string ForestScene = "IntroMontainScene";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
            Hook(SceneManager.GetActiveScene());     // Play pressed directly in the chapel
        }

        static void OnLoaded(Scene scene, LoadSceneMode mode) => Hook(scene);

        static void Hook(Scene scene)
        {
            if (scene.name != ChapelScene) return;
            int hooked = 0;
            foreach (var bishop in Object.FindObjectsByType<Ritual.BishopProcession>(FindObjectsInactive.Include))
            {
                if (bishop.gameObject.scene != scene) continue;
                hooked++;
                bishop.stopPlayModeInEditor = false;
                if (bishop.onFinished == null) bishop.onFinished = new UnityEngine.Events.UnityEvent();
                bishop.onFinished.RemoveListener(LoadForest);
                bishop.onFinished.AddListener(LoadForest);
            }
            if (hooked == 0) Debug.LogWarning("[ForestIntro] No BishopProcession found in '" + ChapelScene + "': the forest intro will not follow the chapel.");
            else Debug.Log("[ForestIntro] Chapel linked: after the bishop's fade, '" + ForestScene + "' loads.");
        }

        static void LoadForest()
        {
            if (!Application.CanStreamedLevelBeLoaded(ForestScene))
            {
                Debug.LogWarning("[ForestIntro] '" + ForestScene + "' is not in the Build Settings (run Tools > Cutscenes > Build Forest Intro once).");
                return;
            }
            // async: the chapel stays on its black frame while the forest loads (no frozen picture)
            LoadingScreen.ShowNow();                    // the chapel has faded to black
            var op = SceneManager.LoadSceneAsync(ForestScene);   // the forest hides the loading screen when it is ready
        }
    }
}
