using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// The investigation's runtime (made by itself, lives the whole game):
///  - who the player is (PlayAsZone of the current district -> PlayerAvatarSwap, behind a short black fade);
///  - Gunnar's Instinct: hold F / RT - cold, desaturated picture, clues pulse (ClueSpot), hidden traces show (InstinctTrace);
///  - Gunnar's Journal: J / View-Select opens the in-game menu on its JOURNAL tab (JournalPanelUI); the small icon in the
///    corner of the screen shows the button (JournalShortcutUI).
/// </summary>
public class InvestigationRuntime : MonoBehaviour
{
    static InvestigationRuntime _inst;

    public static bool InstinctActive { get; private set; }
    /// <summary>0..1, eased (for markers and overlays).</summary>
    public static float InstinctLevel { get; private set; }

    static readonly LocalizedText HInstinct = new LocalizedText("GUNNAR'S INSTINCT", "INSTINTO DO GUNNAR");
    static readonly LocalizedText TInstinctKb = new LocalizedText("Hold F to read the place: clues and traces stand out. J opens Gunnar's journal.",
                                                                  "Segure F para ler o lugar: pistas e rastros se destacam. J abre o diário do Gunnar.");
    static readonly LocalizedText TInstinctPad = new LocalizedText("Hold RT to read the place: clues and traces stand out. View opens Gunnar's journal.",
                                                                   "Segure RT para ler o lugar: pistas e rastros se destacam. View abre o diário do Gunnar.");

    bool _swapping;
    PlayAsZone _lastZone;
    PlayerController _pc;
    Volume _volume;
    CanvasGroup _overlay;
    UniversalAdditionalCameraData _camData;
    bool _camPostWas;
    LayerMask _camMaskWas;
    bool _camTouched;

    public static void Ensure()
    {
        if (_inst != null || !Application.isPlaying) return;
        var go = new GameObject("InvestigationRuntime");
        DontDestroyOnLoad(go);
        _inst = go.AddComponent<InvestigationRuntime>();
        var shortcut = Resources.Load<GameObject>("UI/Investigation/JournalShortcut");
        if (shortcut != null) Instantiate(shortcut, go.transform).name = "JournalShortcut";
    }

    void Update()
    {
        UpdateAvatar();
        UpdateInstinct();
        if (PlayerAvatarSwap.IsInvestigator && NotebookDown() && !UIFocus.Blocked && !SceneFader.IsCovering && !Talking())
            InGameMenu.UI.InGameMenuController.OpenJournal();
    }

    static bool Talking() => DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive;

    static bool NotebookDown()
    {
        var kb = Keyboard.current; var pad = Gamepad.current;
        return (kb != null && kb.jKey.wasPressedThisFrame) || (pad != null && pad.selectButton.wasPressedThisFrame);
    }

    static bool InstinctHeld()
    {
        var kb = Keyboard.current; var pad = Gamepad.current;
        return (kb != null && kb.fKey.isPressed) || (pad != null && pad.rightTrigger.ReadValue() > 0.4f);
    }

    // ------------------------------------------------------------------ who the player is

    void UpdateAvatar()
    {
        if (_swapping) return;
        if (_pc == null) _pc = FindAnyObjectByType<PlayerController>();
        PlayerController pc = _pc;
        if (pc == null) return;
        PlayAsZone z = PlayAsZone.Wanted();
        var swap = pc.GetComponent<PlayerAvatarSwap>();
        GameObject want = z != null ? z.model : null;
        GameObject have = swap != null ? swap.Prefab : null;
        if (want == have) return;
        if (swap == null) swap = pc.gameObject.AddComponent<PlayerAvatarSwap>();
        StartCoroutine(Swap(swap, z));
    }

    IEnumerator Swap(PlayerAvatarSwap swap, PlayAsZone z)
    {
        _swapping = true;
        bool covered = SceneFader.IsCovering;
        if (!covered)
        {
            while (Talking() || UIFocus.AnyOpen) yield return null;
            yield return SceneFader.Fade(1f, 0.45f, Color.black);
        }
        if (z != null) swap.Show(z.characterId, z.model); else swap.Clear();
        PlayAsZone ended = z == null ? _lastZone : null;
        _lastZone = z;
        if (ended != null && !string.IsNullOrEmpty(ended.returnScene))
        {
            ExplorationDistrict d = ExplorationDistrict.Of(ended.returnScene);
            if (d != null)
            {
                d.Enter();
                Transform sp = d.FindInScene(ended.returnSpawn);
                if (sp != null) MovePlayer(swap.transform, sp);
            }
        }
        yield return new WaitForSecondsRealtime(0.25f);
        if (!covered) yield return SceneFader.Fade(0f, 0.6f, Color.clear);
        if (z != null && !string.IsNullOrEmpty(z.takeOverHeader.Current))
        {
            string key = WorldMemory.KeyOf(z, "takeover");
            if (!WorldMemory.Has(key))
            {
                WorldMemory.Set(key);
                QuestLog.Notify(z.takeOverHeader.Current, z.takeOverText.Current);
                if (PlayerAvatarSwap.IsInvestigator)
                    QuestLog.Notify(HInstinct.Current, InputGlyphs.UsingPad ? TInstinctPad.Current : TInstinctKb.Current);
            }
        }
        _swapping = false;
    }

    static void MovePlayer(Transform player, Transform spawn)
    {
        var rb = player.GetComponent<Rigidbody>();
        if (rb != null) { rb.linearVelocity = Vector3.zero; rb.position = spawn.position; rb.rotation = spawn.rotation; }
        player.SetPositionAndRotation(spawn.position, spawn.rotation);
        var pc = player.GetComponent<PlayerController>();
        if (pc != null) pc.SetLastDirection(spawn.forward);
        var orbit = FindFirstObjectByType<ThirdPersonOrbitCamBasic>();
        if (orbit != null) orbit.SnapFor(0.8f);
        Physics.SyncTransforms();
    }

    // ------------------------------------------------------------------ Gunnar's Instinct

    void UpdateInstinct()
    {
        bool can = PlayerAvatarSwap.IsInvestigator && !UIFocus.AnyOpen && !SceneFader.IsCovering && !Talking();
        InstinctActive = can && InstinctHeld();
        InstinctLevel = Mathf.MoveTowards(InstinctLevel, InstinctActive ? 1f : 0f, Time.unscaledDeltaTime / (InstinctActive ? 0.35f : 0.5f));
        Apply(InstinctLevel);
    }

    void Apply(float k)
    {
        if (k <= 0f && _volume == null && _overlay == null) return;
        Camera cam = Camera.main;
        if (k > 0f)
        {
            if (_volume == null) MakeVolume();
            if (_overlay == null) MakeOverlay();
            if (cam != null && !_camTouched && cam.TryGetComponent(out _camData))
            {
                _camPostWas = _camData.renderPostProcessing; _camMaskWas = _camData.volumeLayerMask;
                _camData.renderPostProcessing = true;
                _camData.volumeLayerMask = _camMaskWas | (1 << _volume.gameObject.layer);
                _camTouched = true;
            }
        }
        if (_volume != null) _volume.weight = k;
        if (_overlay != null) _overlay.alpha = k;
        if (k <= 0f && _camTouched)
        {
            if (_camData != null) { _camData.renderPostProcessing = _camPostWas; _camData.volumeLayerMask = _camMaskWas; }
            _camTouched = false; _camData = null;
        }
    }

    void MakeVolume()
    {
        var go = new GameObject("Instinct Volume");
        go.transform.SetParent(transform, false);
        go.layer = 2;   // Ignore Raycast: only this volume is added to the camera's volume mask while the Instinct is on
        _volume = go.AddComponent<Volume>();
        _volume.isGlobal = true;
        _volume.priority = 500f;
        _volume.weight = 0f;
        var profile = Resources.Load<VolumeProfile>("Investigation/InstinctProfile");
        _volume.sharedProfile = profile != null ? profile : ScriptableObject.CreateInstance<VolumeProfile>();
    }

    void MakeOverlay()
    {
        var prefab = Resources.Load<CanvasGroup>("UI/Investigation/InstinctOverlay");
        if (prefab == null) return;
        _overlay = Instantiate(prefab, transform);
        _overlay.alpha = 0f;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _inst = null; InstinctActive = false; InstinctLevel = 0f; }
}
