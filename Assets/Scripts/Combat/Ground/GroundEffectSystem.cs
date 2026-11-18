using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Keeps the ground effects (GroundEffect) that are on the grid during a battle: their tile effects, how many rounds
/// are left, and the damage to whoever starts a turn on them. Created on demand in the battle scene.
/// </summary>
public class GroundEffectSystem : MonoBehaviour
{
    class Active
    {
        public GroundEffect effect;
        public Unit source;
        public int roundsLeft;
        public GameObject vfx;
    }

    static GroundEffectSystem _instance;
    readonly Dictionary<GridTile, Active> _tiles = new Dictionary<GridTile, Active>();
    TurnManager _hooked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _instance = null; }

    public static GroundEffectSystem Get(Component near)
    {
        if (_instance != null) return _instance;
        var go = new GameObject("GroundEffects");
        if (near != null && near.gameObject.scene.IsValid())
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, near.gameObject.scene);
        _instance = go.AddComponent<GroundEffectSystem>();
        return _instance;
    }

    /// <summary>The ground effect on a tile (null = none).</summary>
    public static GroundEffect On(GridTile tile)
    {
        return _instance != null && tile != null && _instance._tiles.TryGetValue(tile, out Active a) ? a.effect : null;
    }

    void Update()
    {
        // hook the turn flow once it exists (the battle may start after this object)
        if (_hooked == null && TurnManager.Instance != null)
        {
            _hooked = TurnManager.Instance;
            _hooked.OnRoundStarted += HandleRoundStarted;
            _hooked.OnUnitTurnStarted += HandleTurnStarted;
        }
    }

    void OnDestroy()
    {
        if (_hooked != null)
        {
            _hooked.OnRoundStarted -= HandleRoundStarted;
            _hooked.OnUnitTurnStarted -= HandleTurnStarted;
        }
        if (_instance == this) _instance = null;
    }

    /// <summary>Puts the effect on these tiles (renews it where it already is).</summary>
    public void Place(GroundEffect effect, IEnumerable<GridTile> tiles, Unit source)
    {
        if (effect == null || tiles == null) return;
        foreach (GridTile t in tiles)
        {
            if (t == null || t.IsBlocked) continue;
            if (_tiles.TryGetValue(t, out Active old)) Remove(t, old);

            var a = new Active { effect = effect, source = source, roundsLeft = effect.Rounds };
            if (effect.TileVfx != null)
            {
                a.vfx = Instantiate(effect.TileVfx, t.transform.position, Quaternion.identity, transform);
                a.vfx.transform.localScale = effect.TileVfx.transform.localScale * effect.TileVfxScale;
            }
            _tiles[t] = a;

            if (effect.DamageOnCreate && t.Occupant != null && t.Occupant.IsAlive)
                Hurt(t.Occupant, a);
        }
    }

    void HandleRoundStarted(int round)
    {
        // one round has passed: the effects get shorter, the finished ones go
        foreach (GridTile t in new List<GridTile>(_tiles.Keys))
        {
            Active a = _tiles[t];
            a.roundsLeft--;
            if (a.roundsLeft <= 0) Remove(t, a);
        }
    }

    void HandleTurnStarted(Unit unit)
    {
        if (unit == null || !unit.IsAlive || unit.CurrentTile == null) return;
        if (_tiles.TryGetValue(unit.CurrentTile, out Active a) && a.effect.DamagePerTurn > 0)
            Hurt(unit, a);
    }

    void Hurt(Unit unit, Active a)
    {
        GroundEffect e = a.effect;
        if (e.DamageVfx != null)
            SkillPresentation.PlayVfx(e.DamageVfx, SkillPresentation.AnchorPoint(unit.transform, VfxAnchor.Body), Quaternion.identity);
        if (e.DamageSound != null)
            AudioManager.PlayAt(e.DamageSound, Camera.main != null ? Camera.main.transform.position : unit.transform.position,
                                e.DamageSoundVolume, AudioCategory.SFX, 0f);
        unit.Visual?.TriggerHit();
        unit.TakeDamage(e.DamagePerTurn);
    }

    void Remove(GridTile t, Active a)
    {
        if (a.vfx != null) Destroy(a.vfx);
        _tiles.Remove(t);
    }
}
