using UnityEngine;
using UnityEngine.Playables;

/// <summary>Keeps a finishing move's last pose on the victim until the body is gone (destroys the graph with it).</summary>
public class FinisherPoseKeeper : MonoBehaviour
{
    public PlayableGraph graph;
    void OnDestroy() { if (graph.IsValid()) graph.Destroy(); }
}
