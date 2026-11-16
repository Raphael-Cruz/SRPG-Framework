using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Battle QUICK-SAVE (a "suspend" save, like Fire Emblem's): Battle menu > Quick-Save writes the battle as it is and
/// goes to the title screen; the title screen then shows QUICK-RESUME, which puts the player back at that moment.
/// The file is used up when resumed (one quick-save at a time).
///
/// What is kept: every unit (tile, facing, HP, SP, AP, what it already did this round), the units already gone, the
/// round, the turn order and whose turn it is, the scenario events that already played, the party inventory.
/// Not kept (yet): status effects, buffs and skill cooldowns.
///
/// A battle loaded on top of another scene (the mountain intro) is resumed through that scene: it is loaded first and
/// its director goes straight back into the battle (see ForestIntroDirector), so the story continues after it.
/// File: Application.persistentDataPath/quicksave.json
/// </summary>
public static class QuickSave
{
    [Serializable]
    public class UnitState
    {
        public string key;          // UnitData asset name + "#" + nth unit with that data
        public bool alive;
        public int x, y;
        public float facing;
        public int hp, sp, ap;
        public bool moved, acted;
    }

    [Serializable]
    public class Data
    {
        public string battleScene;
        public string returnScene;          // the scene the battle was loaded on top of ("" = none)
        public int round;
        public int turnIndex;
        public List<string> turnOrder = new List<string>();
        public List<UnitState> units = new List<UnitState>();
        public List<int> firedEvents = new List<int>();
        public List<PartyInventory.Entry> inventory = new List<PartyInventory.Entry>();
        public string savedAt;
    }

    static string FilePath => Path.Combine(Application.persistentDataPath, "quicksave.json");

    /// <summary>The save being resumed right now (set by Resume, used up when the battle is restored).</summary>
    public static Data Pending { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Pending = null; _battleStartInventory = null; }

    public static bool Exists => File.Exists(FilePath);

    // ------------------------------------------------------------------ save

    public static bool SaveBattle()
    {
        var tm = TurnManager.Instance;
        var ios = InitiativeOrderSystem.Instance;
        if (tm == null || ios == null) { Debug.LogWarning("[QuickSave] No battle running."); return false; }

        var d = new Data();
        var gm = GameManager.Instance;
        d.battleScene = gm != null && gm.InAdditiveBattle ? gm.AdditiveBattleScene : SceneManager.GetActiveScene().name;
        d.returnScene = gm != null && gm.InAdditiveBattle ? gm.AdditiveReturnScene : "";

        var keys = KeysFor(ios.AllUnits);
        foreach (var kv in keys)
        {
            Unit u = kv.Key;
            var st = new UnitState { key = kv.Value, alive = u != null && u.IsAlive };
            if (st.alive)
            {
                st.x = u.CurrentTile != null ? u.CurrentTile.X : 0;
                st.y = u.CurrentTile != null ? u.CurrentTile.Y : 0;
                st.facing = u.transform.eulerAngles.y;
                st.hp = u.CurrentHP; st.sp = u.CurrentSP; st.ap = u.CurrentAP;
                st.moved = u.HasMoved; st.acted = u.HasActed;
            }
            d.units.Add(st);
        }

        tm.GetSaveState(out var order, out int index, out int round);
        d.round = round; d.turnIndex = index;
        foreach (var u in order) d.turnOrder.Add(u != null && keys.TryGetValue(u, out var k) ? k : "");

        var dir = UnityEngine.Object.FindFirstObjectByType<BattleScenarioDirector>();
        if (dir != null) d.firedEvents = dir.FiredEventIndices();

        foreach (var e in PartyInventory.Items) d.inventory.Add(new PartyInventory.Entry { itemName = e.itemName, quantity = e.quantity });
        d.savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");

        try { File.WriteAllText(FilePath, JsonUtility.ToJson(d, true)); }
        catch (Exception ex) { Debug.LogError("[QuickSave] Could not write " + FilePath + ": " + ex.Message); return false; }
        Debug.Log("[QuickSave] Saved to " + FilePath);
        return true;
    }

    // "Bandit#0", "Bandit#1"... in a stable order (the registration order of the units)
    static Dictionary<Unit, string> KeysFor(IReadOnlyList<Unit> units)
    {
        var map = new Dictionary<Unit, string>();
        var count = new Dictionary<string, int>();
        foreach (var u in units)
        {
            if (u == null || u.Data == null || map.ContainsKey(u)) continue;
            string n = u.Data.name;
            count.TryGetValue(n, out int c);
            map[u] = n + "#" + c;
            count[n] = c + 1;
        }
        return map;
    }

    // ------------------------------------------------------------------ resume

    /// <summary>Title screen > QUICK-RESUME: loads the saved battle (through the scene it was on top of, if any).</summary>
    public static void Resume()
    {
        Data d = Read();
        if (d == null) return;
        Pending = d;
        string scene = !string.IsNullOrEmpty(d.returnScene) ? d.returnScene : d.battleScene;
        LoadingScreen.ShowNow();
        LoadingScreen.Load(scene);
    }

    /// <summary>For the scene the battle was loaded on top of: true when it must go straight back into that battle.</summary>
    public static bool IsResumingInto(string returnScene, string battleScene)
        => Pending != null && Pending.returnScene == returnScene && Pending.battleScene == battleScene;

    static Data Read()
    {
        try { return Exists ? JsonUtility.FromJson<Data>(File.ReadAllText(FilePath)) : null; }
        catch (Exception ex) { Debug.LogError("[QuickSave] Could not read " + FilePath + ": " + ex.Message); return null; }
    }

    public static void Delete()
    {
        try { if (Exists) File.Delete(FilePath); } catch (Exception ex) { Debug.LogWarning("[QuickSave] " + ex.Message); }
    }

    /// <summary>BattleManager.StartBattle: when this battle is the one being resumed, puts the saved state back and
    /// continues the turn flow from there. Returns false (normal start) otherwise.</summary>
    public static bool TryResumeBattle(BattleManager bm, TurnManager tm, Action<Unit> onTurnEnded, Action<BattleState> setState)
    {
        var d = Pending;
        if (d == null || bm == null || tm == null) return false;
        if (bm.gameObject.scene.name != d.battleScene) return false;
        Pending = null;
        Delete();                                   // a quick-save is used once

        var ios = InitiativeOrderSystem.Instance;
        var keys = KeysFor(ios.AllUnits);
        var byKey = new Dictionary<string, Unit>();
        foreach (var kv in keys) byKey[kv.Value] = kv.Key;

        // inventory as it was
        PartyInventory.ReplaceAll(d.inventory);

        // the director must not replay what already happened (the opening dialogue, TO ARMS, tips...)
        var dir = UnityEngine.Object.FindFirstObjectByType<BattleScenarioDirector>();
        if (dir != null) dir.MarkEventsFired(d.firedEvents);

        // first free every saved tile, then place the units (so two units never fight for one tile)
        foreach (var u in keys.Keys) if (u != null && u.CurrentTile != null && u.CurrentTile.Occupant == u) u.CurrentTile.ClearOccupant();
        UnitState current = null;
        Unit currentUnit = null;
        string currentKey = d.turnIndex >= 0 && d.turnIndex < d.turnOrder.Count ? d.turnOrder[d.turnIndex] : "";
        foreach (var st in d.units)
        {
            if (!byKey.TryGetValue(st.key, out Unit u) || u == null) continue;
            if (!st.alive) { u.RemoveSilently(); continue; }
            GridTile tile = GridManager.Instance != null ? GridManager.Instance.GetTile(st.x, st.y) : null;
            u.ApplySavedState(tile, st.facing, st.hp, st.sp, st.ap, st.moved, st.acted);
            if (st.key == currentKey) { current = st; currentUnit = u; }
        }
        // units the save did not know about (should not happen): keep them where they are
        foreach (var u in keys.Keys) if (u != null && u.CurrentTile != null && u.CurrentTile.Occupant == null) u.CurrentTile.SetOccupant(u);

        var order = new List<Unit>();
        foreach (string k in d.turnOrder) { byKey.TryGetValue(k, out Unit u); order.Add(u != null && u.IsAlive && u.CurrentHP > 0 ? u : null); }
        order.RemoveAll(u => u == null);
        int index = currentUnit != null ? order.IndexOf(currentUnit) : 0;
        if (index < 0) index = 0;

        setState(BattleState.Preparing);
        setState(BattleState.Fighting);
        tm.OnUnitTurnEnded += onTurnEnded;
        BattleVoices.OnBattleStarted();
        var cur = current; var cu = currentUnit;
        tm.ResumeBattle(order, index, Mathf.Max(1, d.round), () =>
        {
            // what the current unit had already done before the save (its turn start reset it)
            if (cu != null && cur != null) cu.ApplySavedState(null, cu.transform.eulerAngles.y, cur.hp, cur.sp, cur.ap, cur.moved, cur.acted);
        });
        Debug.Log("[QuickSave] Battle resumed: round " + d.round + ", " + (currentUnit != null ? currentUnit.name : "?") + "'s turn.");
        return true;
    }

    // ------------------------------------------------------------------ retreat

    static List<PartyInventory.Entry> _battleStartInventory;

    /// <summary>BattleManager.StartBattle: remembers the inventory as the battle begins (Retreat puts it back).</summary>
    public static void SnapshotBattleStart()
    {
        _battleStartInventory = new List<PartyInventory.Entry>();
        foreach (var e in PartyInventory.Items) _battleStartInventory.Add(new PartyInventory.Entry { itemName = e.itemName, quantity = e.quantity });
    }

    /// <summary>Retreat: the items used in this battle come back.</summary>
    public static void RestoreBattleStart()
    {
        if (_battleStartInventory != null) PartyInventory.ReplaceAll(_battleStartInventory);
    }
}
