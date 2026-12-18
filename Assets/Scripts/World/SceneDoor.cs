using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// A door (or any trigger area) that takes the player somewhere when he presses the action button inside it.
//
// Setup: put this on the door object, give it a Collider marked as Trigger (added automatically) and size it
// to the area where the player can "use" the door. Then choose what happens:
//  - Target Scene: name of the scene to load (must be in the Build Profile). Empty = stay in this scene
//    (useful for interiors in the same scene: just teleport + activate/deactivate objects).
//  - Spawn Point Name: name of an empty object in the target scene where the player appears. In the same
//    scene you can drag a Transform into Spawn Point instead.
//  - Scenes To Load / Unload: extra scenes opened additively or closed during the transition.
//  - Objects To Activate / Deactivate: objects of THIS scene switched on/off while the screen is black.
// Everything happens behind a built-in fade to black, so the player never sees the swap.
[RequireComponent(typeof(Collider))]
public class SceneDoor : MonoBehaviour
{
    [Header("Entrada")]
    [Tooltip("Tecla de acao (a mesma dos dialogos).")]
    [SerializeField] private KeyCode actionKey = KeyCode.E;
    [Tooltip("Botao de controle (opcional). JoystickButton0 = A / X.")]
    [SerializeField] private KeyCode gamepadKey = KeyCode.JoystickButton0;
    [Tooltip("LIGADO: entra sozinho ao pisar na area, sem apertar nada.")]
    [SerializeField] private bool useOnEnter = false;
    [Tooltip("Opcional: rotulo flutuante ('[E] SAIR') que acende quando o personagem pode usar a porta.")]
    [SerializeField] private InteractPrompt prompt;

    [Header("Destino")]
    [Tooltip("Cena para carregar (precisa estar no Build Profile). Vazio = continua nesta cena.")]
    [SerializeField] private string targetScene = "";
    /// <summary>The scene this door leads to (empty = a spot in this same scene). Read by the minimap.</summary>
    public string TargetScene => targetScene;
    [Tooltip("Single = troca a cena inteira. Additive = abre a cena por cima desta.")]
    [SerializeField] private LoadSceneMode loadMode = LoadSceneMode.Single;
    [Tooltip("Nome do objeto vazio na cena de destino onde o personagem aparece. Vazio = posicao da propria cena.")]
    [SerializeField] private string spawnPointName = "";
    [Tooltip("Ponto de chegada nesta mesma cena (quando Target Scene esta vazio).")]
    [SerializeField] private Transform spawnPoint;

    [Header("Cenas extras")]
    [Tooltip("Cenas abertas por cima (aditivas) durante a transicao.")]
    [SerializeField] private List<string> scenesToLoad = new List<string>();
    [Tooltip("Cenas fechadas durante a transicao.")]
    [SerializeField] private List<string> scenesToUnload = new List<string>();

    [Header("Objetos desta cena")]
    [Tooltip("Objetos que LIGAM com a tela preta.")]
    [SerializeField] private List<GameObject> objectsToActivate = new List<GameObject>();
    [Tooltip("Objetos que DESLIGAM com a tela preta.")]
    [SerializeField] private List<GameObject> objectsToDeactivate = new List<GameObject>();

    [Header("Fade")]
    [SerializeField] private float fadeOutTime = 0.6f;
    [Tooltip("Tempo parado na tela preta antes de clarear.")]
    [SerializeField] private float holdTime = 0.2f;
    [SerializeField] private float fadeInTime = 0.6f;
    [SerializeField] private Color fadeColor = Color.black;

    private bool playerInside;
    private static bool busy;

    private void Reset()
    {
        Collider c = GetComponent<Collider>();
        if (c != null) c.isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsPlayer(other)) return;
        playerInside = true;
        if (useOnEnter) Use();
    }

    private void OnTriggerExit(Collider other)
    {
        if (IsPlayer(other)) playerInside = false;
    }

    private void OnDisable()
    {
        playerInside = false;
    }

    private void Update()
    {
        if (prompt != null)
        {
            bool hide = busy || UIFocus.AnyOpen || SceneFader.IsCovering || (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive);
            prompt.SetHidden(hide);
            prompt.SetActive(playerInside && !hide);
        }
        if (!playerInside || useOnEnter || busy) return;
        if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive) return;
        if (!UIFocus.Blocked && (Input.GetKeyDown(actionKey) || InteractPrompt.PressedFor(prompt))) Use();
    }

    private static bool IsPlayer(Collider other)
    {
        return other.GetComponentInParent<PlayerController>() != null;
    }

    // Can also be called from a UnityEvent / animation / another script.
    public void Use()
    {
        if (busy) return;
        busy = true;
        playerInside = false;
        SceneFader.Run(Transition());
    }

    private IEnumerator Transition()
    {
        // Copy everything first: in Single mode this door is destroyed when the new scene loads.
        string target = targetScene;
        LoadSceneMode mode = loadMode;
        string spawnName = spawnPointName;
        Transform localSpawn = spawnPoint;
        var load = new List<string>(scenesToLoad);
        var unload = new List<string>(scenesToUnload);
        var on = new List<GameObject>(objectsToActivate);
        var off = new List<GameObject>(objectsToDeactivate);
        float hold = holdTime, inTime = fadeInTime;

        // the music of where we are fades out with the picture (when the other side has its own track)
        MusicManager music = !string.IsNullOrEmpty(target) ? MusicManager.Get() : null;
        if (music != null) music.FadeOutForScene(target, fadeOutTime);
        yield return SceneFader.Fade(1f, fadeOutTime, fadeColor);

        // another district of the city, already loaded: switch to it (nothing is loaded or destroyed, so both keep
        // their state) and put the player on ITS spawn point
        ExplorationDistrict district = !string.IsNullOrEmpty(target) ? ExplorationDistrict.Of(target) : null;
        if (district != null)
        {
            foreach (var go in off) if (go != null) go.SetActive(false);
            foreach (var go in on) if (go != null) go.SetActive(true);
            district.Enter();
            Transform districtSpawn = district.FindInScene(spawnName);
            if (districtSpawn == null && !string.IsNullOrEmpty(spawnName)) Debug.LogWarning("[SceneDoor] Spawn point '" + spawnName + "' not found in " + target + ".");
            if (districtSpawn != null) MovePlayer(districtSpawn);
            else if (localSpawn != null) MovePlayer(localSpawn);
            yield return SettleCamera(hold);
            yield return SceneFader.Fade(0f, inTime, Color.clear);
            busy = false;
            yield break;
        }

        LoadingScreen.ShowNow();                       // the door's fade is black already
        foreach (var go in off) if (go != null) go.SetActive(false);
        foreach (var go in on) if (go != null) go.SetActive(true);

        foreach (var s in unload)
        {
            Scene sc = SceneManager.GetSceneByName(s);
            if (sc.isLoaded) yield return SceneManager.UnloadSceneAsync(sc);
        }

        if (!string.IsNullOrEmpty(target))
        {
            yield return SceneManager.LoadSceneAsync(target, mode);
            if (mode == LoadSceneMode.Additive) SceneManager.SetActiveScene(SceneManager.GetSceneByName(target));
        }

        foreach (var s in load)
        {
            if (!SceneManager.GetSceneByName(s).isLoaded) yield return SceneManager.LoadSceneAsync(s, LoadSceneMode.Additive);
        }

        // place the player
        Transform spawn = localSpawn;
        if (!string.IsNullOrEmpty(spawnName))
        {
            GameObject found = GameObject.Find(spawnName);
            if (found != null) spawn = found.transform;
            else Debug.LogWarning("[SceneDoor] Spawn point '" + spawnName + "' nao encontrado.");
        }
        if (spawn != null) MovePlayer(spawn);
        yield return LoadingScreen.WaitUntilReady();
        LoadingScreen.HideNow();                       // the door fades the picture back in itself

        yield return SettleCamera(hold);
        yield return SceneFader.Fade(0f, inTime, Color.clear);
        busy = false;
    }

    // The screen stays black until the camera is in its place by the player: the camera zones of the new place have
    // had physics steps to notice the player, and the camera jumps (no glide across the map) the whole time.
    private static IEnumerator SettleCamera(float hold)
    {
        float wait = Mathf.Max(hold, MinBlack);
        var orbit = FindObjectOfType<ThirdPersonOrbitCamBasic>();
        if (orbit != null) orbit.SnapFor(wait + 0.1f);
        Physics.SyncTransforms();
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();
        if (orbit != null) orbit.SnapFor(wait);
        yield return new WaitForSecondsRealtime(wait);
    }

    /// <summary>The shortest time the screen stays black after the player was moved.</summary>
    private const float MinBlack = 0.5f;

    private static void MovePlayer(Transform spawn)
    {
        PlayerController player = FindObjectOfType<PlayerController>();
        if (player == null) return;
        Rigidbody rb = player.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.position = spawn.position;
            rb.rotation = spawn.rotation;
        }
        player.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
        player.SetLastDirection(spawn.forward);
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.35f);
        Collider c = GetComponent<Collider>();
        if (c != null) Gizmos.DrawCube(c.bounds.center, c.bounds.size);
        if (spawnPoint != null)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(spawnPoint.position, 0.4f);
            Gizmos.DrawLine(spawnPoint.position, spawnPoint.position + spawnPoint.forward);
        }
    }
}

// Full-screen fade that survives scene loads. Created on demand; no setup needed.
public class SceneFader : MonoBehaviour
{
    private static SceneFader instance;
    private Image image;

    private static SceneFader Instance
    {
        get
        {
            if (instance != null) return instance;
            var go = new GameObject("SceneFader");
            DontDestroyOnLoad(go);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            var imgGo = new GameObject("Fade");
            imgGo.transform.SetParent(go.transform, false);
            var img = imgGo.AddComponent<Image>();
            img.raycastTarget = true;
            img.color = new Color(0f, 0f, 0f, 0f);
            var rt = img.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            instance = go.AddComponent<SceneFader>();
            instance.image = img;
            img.enabled = false;
            return instance;
        }
    }

    public static Coroutine Run(IEnumerator routine) { return Instance.StartCoroutine(routine); }

    /// <summary>The fade is (partly) covering the screen right now.</summary>
    public static bool IsCovering => instance != null && instance.image != null && instance.image.enabled && instance.image.color.a > 0.01f;

    // alpha 1 = tela coberta, 0 = livre. color so e usado quando cobre (clear = manter a cor atual).
    public static IEnumerator Fade(float targetAlpha, float duration, Color color)
    {
        var img = Instance.image;
        img.enabled = true;
        Color c = img.color;
        if (color.a > 0f) { c.r = color.r; c.g = color.g; c.b = color.b; }
        float start = c.a;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            c.a = Mathf.Lerp(start, targetAlpha, duration > 0f ? t / duration : 1f);
            img.color = c;
            yield return null;
        }
        c.a = targetAlpha;
        img.color = c;
        img.enabled = targetAlpha > 0f;
    }
}
