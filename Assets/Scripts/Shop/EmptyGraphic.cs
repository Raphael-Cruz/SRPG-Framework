using UnityEngine;
using UnityEngine.UI;

/// <summary>An invisible Graphic: it draws nothing but still receives mouse hover/click (used as the hit area of list slots).</summary>
[RequireComponent(typeof(CanvasRenderer))]
public class EmptyGraphic : MaskableGraphic
{
    protected override void OnPopulateMesh(VertexHelper vh) { vh.Clear(); }
}
