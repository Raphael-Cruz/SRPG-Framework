using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// "A window has the focus": while the shop or the in-game menu is open, the rest of the game must not react
/// (talking to NPCs, doors, battle triggers, the dialogue box, walking). Windows call Push() when they open and
/// Pop() when they close; world scripts check UIFocus.Blocked before reacting to a key.
/// Blocked also stays true for a short moment after the last window closed, so the key that closed it does not
/// also start something in the world on the same press.
/// </summary>
public static class UIFocus
{
    const float ReleaseGrace = 0.2f;
    static readonly HashSet<object> _owners = new HashSet<object>();
    static float _releasedAt = -10f;
    static readonly List<Behaviour> _lockedPlayer = new List<Behaviour>();

    public static bool Blocked => _owners.Count > 0 || Time.unscaledTime - _releasedAt < ReleaseGrace;
    public static bool AnyOpen => _owners.Count > 0;

    public static void Push(object owner)
    {
        if (owner == null || !_owners.Add(owner)) return;
        if (_owners.Count == 1) LockPlayer(true);
    }

    public static void Pop(object owner)
    {
        if (owner == null || !_owners.Remove(owner)) return;
        if (_owners.Count == 0) { LockPlayer(false); _releasedAt = Time.unscaledTime; }
    }

    // the third-person controller (BasicBehaviour and its behaviours) stops while a window is open
    static void LockPlayer(bool on)
    {
        if (on)
        {
            _lockedPlayer.Clear();
            var player = Object.FindObjectOfType<BasicBehaviour>();
            if (player == null) return;
            if (player.enabled) _lockedPlayer.Add(player);
            foreach (var gb in player.GetComponents<GenericBehaviour>()) if (gb.enabled) _lockedPlayer.Add(gb);
            foreach (var b in _lockedPlayer) b.enabled = false;
        }
        else
        {
            foreach (var b in _lockedPlayer) if (b != null) b.enabled = true;
            _lockedPlayer.Clear();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _owners.Clear(); _lockedPlayer.Clear(); _releasedAt = -10f; }
}
