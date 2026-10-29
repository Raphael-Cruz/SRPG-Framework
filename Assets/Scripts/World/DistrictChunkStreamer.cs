using System.Collections.Generic;
using UnityEngine;

// Turns district chunks on and off by distance to the player, so only the area around the player is rendered
// and simulated (NPCs, props, lights).
//
// Setup: add this to the district root (e.g. "IndustrialDistrict"). Every direct child whose name starts with
// "Chunk_" is treated as a chunk. The player is found by the "Player" tag unless a target is assigned.
// A chunk turns on when it is closer than Active Radius and only turns off again past Active Radius + Hysteresis,
// so chunks do not flicker at the edge.
public class DistrictChunkStreamer : MonoBehaviour
{
    [Tooltip("Who to measure the distance from. Empty = the object tagged Player.")]
    public Transform target;

    [Tooltip("Chunks closer than this (meters, measured to the chunk's edge on the ground plane) are active.")]
    public float activeRadius = 60f;

    [Tooltip("Extra distance a chunk must be away before it turns off again.")]
    public float hysteresis = 15f;

    [Tooltip("Seconds between distance checks.")]
    public float checkInterval = 0.25f;

    [Tooltip("Name prefix that marks a child as a chunk.")]
    public string chunkPrefix = "Chunk_";

    class Chunk
    {
        public GameObject go;
        public Bounds bounds;
        public bool active;
    }

    readonly List<Chunk> chunks = new List<Chunk>();
    float nextCheck;

    public int ActiveChunkCount
    {
        get
        {
            int n = 0;
            foreach (var c in chunks) if (c.active) n++;
            return n;
        }
    }

    public int ChunkCount { get { return chunks.Count; } }

    void Awake()
    {
        Collect();
    }

    void Collect()
    {
        chunks.Clear();
        foreach (Transform child in transform)
        {
            if (!child.name.StartsWith(chunkPrefix)) continue;

            var renderers = child.GetComponentsInChildren<Renderer>(true);
            Bounds b = new Bounds(child.position, Vector3.zero);
            bool first = true;
            foreach (var r in renderers)
            {
                if (first) { b = r.bounds; first = false; }
                else b.Encapsulate(r.bounds);
            }

            chunks.Add(new Chunk { go = child.gameObject, bounds = b, active = child.gameObject.activeSelf });
        }
    }

    void Update()
    {
        if (Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + checkInterval;

        if (target == null)
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player == null) return;
            target = player.transform;
        }

        Evaluate(target.position);
    }

    // Public so tests and cutscenes can force an evaluation from any position.
    public void Evaluate(Vector3 position)
    {
        foreach (var c in chunks)
        {
            float d = DistanceToBounds(position, c.bounds);
            bool want = c.active ? d <= activeRadius + hysteresis : d < activeRadius;
            if (want == c.active) continue;
            c.active = want;
            c.go.SetActive(want);
        }
    }

    static float DistanceToBounds(Vector3 p, Bounds b)
    {
        float dx = Mathf.Max(Mathf.Max(b.min.x - p.x, 0f), p.x - b.max.x);
        float dz = Mathf.Max(Mathf.Max(b.min.z - p.z, 0f), p.z - b.max.z);
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    void OnDrawGizmosSelected()
    {
        if (target == null) return;
        Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.8f);
        Gizmos.DrawWireSphere(target.position, activeRadius);
        Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.6f);
        Gizmos.DrawWireSphere(target.position, activeRadius + hysteresis);
    }
}
