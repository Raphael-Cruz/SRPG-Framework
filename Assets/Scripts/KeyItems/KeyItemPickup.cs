using UnityEngine;

/// <summary>
/// A key item lying in the world (e.g. a magazine cover on a wall). When the player is close and in front of it, the
/// prompt (KeyItemPromptUI, prefab Resources/UI/KeyItems/KeyItemPrompt: TAKE / PEGAR) appears; the action button puts the item
/// in the Bag (KeyItemBag), plays the pickup sound and shows the pickup banner (ItemPickupBanner) with the item's icon.
/// The object's renderers then switch off, and it stays taken: WorldMemory remembers it (saved with the game).
/// "Front" is the side the object faces: -forward (a LocalizedPoster) or +forward, see Facing.
/// </summary>
public class KeyItemPickup : MonoBehaviour
{
    public enum Facing { Any, BackOfForward, Forward }

    [Tooltip("The KeyItemData id (Resources/KeyItems).")]
    public string itemId;
    [Tooltip("How close the player must be (m).")]
    public float radius = 2.2f;
    [Tooltip("Which side the player must stand on: a poster faces -forward.")]
    public Facing facing = Facing.BackOfForward;
    [Tooltip("Where the prompt floats, from the object (along its front, then up).")]
    public float promptOut = 0.3f, promptUp = 0.45f;
    [Tooltip("Remembered as taken under this key (empty = 'keyitem:' + the item id, so one item = one pickup).")]
    public string memoryKey;
    Transform _player;
    bool _taken;

    string Key => string.IsNullOrEmpty(memoryKey) ? "keyitem:" + itemId : memoryKey;

    Vector3 Front
    {
        get
        {
            Vector3 f = facing == Facing.Forward ? transform.forward : -transform.forward;
            f.y = 0f;
            return f.sqrMagnitude > 0.001f ? f.normalized : Vector3.forward;
        }
    }

    void OnEnable() { WorldMemory.Changed += Refresh; Refresh(); }
    void OnDisable() { WorldMemory.Changed -= Refresh; }

    // taken (or a save where it was not taken yet was loaded): show / hide the object
    void Refresh()
    {
        _taken = WorldMemory.Has(Key);
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) r.enabled = !_taken;
    }

    void Update()
    {
        if (_taken || !Application.isPlaying) return;
        if (_player == null)
        {
            var pc = FindAnyObjectByType<PlayerController>();
            if (pc == null) return;
            _player = pc.transform;
        }
        bool close = PlayerClose();
        bool busy = UIFocus.AnyOpen || SceneFader.IsCovering || (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive);
        if (!close || busy) return;
        KeyItemPromptUI.Track(transform.position + Front * promptOut + Vector3.up * promptUp);
        if (!UIFocus.Blocked && GameInput.InteractDown) Collect();
    }

    bool PlayerClose()
    {
        if (_player == null || !_player.gameObject.activeInHierarchy) return false;
        Vector3 d = _player.position - transform.position;
        if (Mathf.Abs(d.y + 1f) > 2.5f) return false;                 // the player's feet are about a metre below a wall poster
        d.y = 0f;
        if (d.magnitude > radius) return false;
        return facing == Facing.Any || Vector3.Dot(d.normalized, Front) > 0.1f;
    }

    /// <summary>Takes the item (also callable from a UnityEvent / another script).</summary>
    public void Collect()
    {
        if (_taken) return;
        KeyItemData item = KeyItemBag.Find(itemId);
        if (item == null) Debug.LogWarning("[KeyItemPickup] No key item '" + itemId + "' in Resources/KeyItems.", this);
        KeyItemBag.Add(itemId);
        WorldMemory.Set(Key);                                             // -> Refresh hides the object and the prompt
        ItemPickupBanner.Show(item);
        Refresh();
    }
}
