using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A dry volume for <see cref="RainAroundCamera"/>: rain drops and splashes that enter (or spawn inside) this collider
/// are removed, so it does not rain under a roof. Put it on an object with a collider (usually a box from the roof down
/// to the ground; the editor menu SRPG/Rain/Add Rain Blocker To Selected makes one). The collider is made a trigger on
/// the Ignore Raycast layer, so the player, the camera and the game's ray casts never touch it.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(Collider))]
public class RainBlocker : MonoBehaviour
{
    static readonly List<RainBlocker> _all = new List<RainBlocker>();
    public static IReadOnlyList<RainBlocker> All => _all;
    public static int Version { get; private set; }

    Collider _col;
    public Collider Collider => _col != null ? _col : (_col = GetComponent<Collider>());

    void Reset() { Setup(); }
    void OnValidate() { Setup(); }

    void Setup()
    {
        var c = Collider;
        if (c != null) c.isTrigger = true;
        gameObject.layer = 2;   // Ignore Raycast
    }

    void OnEnable() { Setup(); if (!_all.Contains(this)) _all.Add(this); Version++; }
    void OnDisable() { _all.Remove(this); Version++; }
}
