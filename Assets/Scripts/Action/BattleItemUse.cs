using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Using an item of the party inventory in battle (items whose "useEffect" is set, in the Item Editor):
///   1. the Item window lists them;
///   2. here the player picks the target among the units that the item allows (Self / Ally / Enemy) within its
///      range (tiles, counted like movement): A/D or W/S (arrows, D-pad) change target, E / Enter use it, Cancel goes back;
///   3. the effect is applied (Heal, RestoreSP, RestoreAP, Damage, Cure), the item is used up if it is consumable,
///      and the unit's action is spent.
/// Created automatically by UnitActionController the first time an item is used.
/// </summary>
public class BattleItemUse : MonoBehaviour
{
    Unit _user;
    DbItem _item;
    Action<Unit> _onUsed;
    readonly List<Unit> _targets = new List<Unit>();
    int _index;
    int _startFrame;
    bool _stickHeld;

    public bool Active => _user != null;

    /// <summary>False when nobody in range can receive the item (nothing happens).</summary>
    public bool Begin(Unit user, DbItem item, Action<Unit> onUsed)
    {
        _user = user; _item = item; _onUsed = onUsed; _startFrame = Time.frameCount;
        _targets.Clear();
        _targets.AddRange(ValidTargets(user, item));
        _index = Mathf.Max(0, _targets.IndexOf(user));
        if (_targets.Count == 0)
        {
            Debug.Log("[Item] No valid target for " + item.name + " in range.");
            End(); return false;
        }
        // an item that can only go on the user is used right away
        if (_targets.Count == 1 && _targets[0] == user && string.Equals(item.useTarget, "Self", StringComparison.OrdinalIgnoreCase))
        {
            Use(user); return true;
        }
        Highlight(true);
        ShowPreview();
        return true;
    }

    public void Cancel()
    {
        Highlight(false);
        MiniHPBarsUI.EndPreview(true);
        End();
    }

    /// <summary>The HP the target would have after this item (null: the item does not change HP).</summary>
    public static int? HpAfter(DbItem item, Unit target)
    {
        if (item == null || target == null || target.Data == null) return null;
        switch ((item.useEffect ?? "").ToLowerInvariant())
        {
            case "heal": return Mathf.Min(target.Data.MaxHP, target.CurrentHP + Mathf.Max(0, item.useAmount));
            case "damage": return Mathf.Max(0, target.CurrentHP - Mathf.Max(0, item.useAmount));
            default: return null;
        }
    }

    // the chosen target's HP before -> after, on its mini HP bar, while the player picks
    void ShowPreview()
    {
        if (_index < 0 || _index >= _targets.Count) return;
        int? after = HpAfter(_item, _targets[_index]);
        if (after.HasValue) MiniHPBarsUI.ShowPreview(_targets[_index], after.Value);
        else MiniHPBarsUI.EndPreview(true);
    }

    void End() { _user = null; _item = null; _onUsed = null; _targets.Clear(); }

    public static List<Unit> ValidTargets(Unit user, DbItem item)
    {
        var list = new List<Unit>();
        if (user == null || item == null) return list;
        string t = string.IsNullOrEmpty(item.useTarget) ? "Ally" : item.useTarget;
        foreach (Unit u in FindObjectsOfType<Unit>())
        {
            if (u == null || !u.IsAlive) continue;
            bool ok = string.Equals(t, "Self", StringComparison.OrdinalIgnoreCase) ? u == user
                    : string.Equals(t, "Enemy", StringComparison.OrdinalIgnoreCase) ? user.IsHostileTo(u)
                    : u == user || user.IsAlliedWith(u);
            if (!ok) continue;
            if (u != user && Distance(user, u) > Mathf.Max(0, item.useRange)) continue;
            list.Add(u);
        }
        // nearest first, the user first of all
        list.Sort((a, b) => Distance(user, a).CompareTo(Distance(user, b)));
        return list;
    }

    static int Distance(Unit a, Unit b)
    {
        GridTile ta = a.EffectiveTile, tb = b.EffectiveTile;
        if (ta == null || tb == null) return a == b ? 0 : int.MaxValue;
        return Mathf.Abs(ta.X - tb.X) + Mathf.Abs(ta.Y - tb.Y);
    }

    void Update()
    {
        if (!Active || Time.frameCount == _startFrame) return;
        Keyboard kb = Keyboard.current; Gamepad pad = Gamepad.current;
        int step = 0;
        if (kb != null)
        {
            if (kb.dKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) step = 1;
            if (kb.aKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) step = -1;
        }
        if (pad != null)
        {
            if (pad.dpad.right.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame) step = 1;
            if (pad.dpad.left.wasPressedThisFrame || pad.dpad.up.wasPressedThisFrame) step = -1;
            Vector2 st = pad.leftStick.ReadValue(); bool held = st.magnitude > 0.6f;
            if (held && !_stickHeld) step = (st.x > 0.3f || st.y < -0.3f) ? 1 : -1;
            _stickHeld = held;
        }
        if (step != 0 && _targets.Count > 1)
        {
            Highlight(false);
            _index = (_index + step + _targets.Count) % _targets.Count;
            Highlight(true);
            ShowPreview();
        }
        bool confirm = (kb != null && (kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                       || (pad != null && pad.buttonSouth.wasPressedThisFrame);
        if (confirm && _index < _targets.Count) Use(_targets[_index]);
    }

    void Highlight(bool on)
    {
        if (_index < 0 || _index >= _targets.Count) return;
        Unit t = _targets[_index];
        if (t != null && t.Visual != null) t.Visual.SetHoveredTarget(on, _user != null && (_user == t || _user.IsAlliedWith(t)));
    }

    void Use(Unit target)
    {
        Highlight(false);
        Unit user = _user; DbItem item = _item; Action<Unit> done = _onUsed;
        Apply(item, target);
        if (item.consumable && !PartyInventory.Remove(PartyInventory.Key(user.Data), item.name)) PartyInventory.Remove(item.name);   // from the user's bag
        Debug.Log("[Item] " + user.name + " used " + item.name + " on " + target.name);
        End();
        user.ActionUsed();
        StartCoroutine(AfterEffect(user, done));
    }

    // the turn goes on (or ends) only once the item's effect and the HP bar have been seen
    System.Collections.IEnumerator AfterEffect(Unit user, Action<Unit> done)
    {
        InputManager input = InputManager.Instance;
        bool blockedBefore = input != null && input.GameplayBlocked;
        if (input != null) input.GameplayBlocked = true;
        float t = 0f;
        while (t < MinShow || (t < MaxShow && MiniHPBarsUI.Visible)) { t += Time.deltaTime; yield return null; }
        if (input != null && !blockedBefore) input.GameplayBlocked = false;
        done?.Invoke(user);
    }

    const float MinShow = 1.5f, MaxShow = 3.5f;

    // default effect per use: healing items -> the red healing circle (Resources/Effects/HealPotion)
    const string HealVfx = "Effects/HealPotion/HealPotion_Red";

    /// <summary>The item's visual effect on the target (DbItem.useVfx, or the default of its effect).</summary>
    public static void PlayVfx(DbItem item, Unit target)
    {
        if (item == null || target == null) return;
        string path = item.useVfx;
        if (string.IsNullOrEmpty(path) && (item.useEffect ?? "").ToLowerInvariant() == "heal") path = HealVfx;
        if (string.IsNullOrEmpty(path)) return;
        var prefab = Resources.Load<GameObject>(path);
        if (prefab == null) { Debug.LogWarning("[Item] VFX not found in Resources: " + path); return; }
        var fx = Instantiate(prefab, target.transform.position + Vector3.up * 0.02f, Quaternion.identity);
        Destroy(fx, 3f);   // safety: the effect removes itself after ~2 s when its particles end
    }

    public static void Apply(DbItem item, Unit target)
    {
        if (item == null || target == null) return;
        PlayVfx(item, target);
        // HP items: the target's mini HP bar shows the change live (it starts at the old HP)
        string fx = (item.useEffect ?? "").ToLowerInvariant();
        bool hpChange = fx == "heal" || fx == "damage";
        if (hpChange) MiniHPBarsUI.ShowFor(target);
        switch ((item.useEffect ?? "").ToLowerInvariant())
        {
            case "heal": target.Heal(item.useAmount); break;
            case "restoresp": target.RestoreSP(item.useAmount); break;
            case "restoreap": target.RestoreAPAmount(item.useAmount); break;
            case "damage": target.TakeDamage(item.useAmount); break;
            case "cure":
                if (target.Status != null) target.Status.RemoveDebuffs(99);
                break;
        }
        if (hpChange) MiniHPBarsUI.HideSoon();   // leaves once the bar has finished moving
    }
}
