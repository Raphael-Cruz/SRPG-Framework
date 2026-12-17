using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Marks a root made by "SRPG/Performance/Merge Selected District": the hundreds of small kitbash pieces of each
/// building are drawn as a few merged meshes (one per material, two LODs). The original pieces stay in the scene,
/// untouched except that their MeshRenderers are switched off - colliders and everything else still work.
/// To edit the district: "Unmerge Selected District" turns the originals back on and this root off.
/// </summary>
public class MergedGroup : MonoBehaviour
{
    [Tooltip("The district root these meshes were merged from.")]
    public GameObject source;
    [Tooltip("The original renderers switched off by the merge (switched back on by Unmerge).")]
    public List<Renderer> originals = new List<Renderer>();
}
