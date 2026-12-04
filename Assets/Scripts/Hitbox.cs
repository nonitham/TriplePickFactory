using UnityEngine;
using UnityEngine.UI;

namespace TriplePick
{
    /// <summary>An invisible Graphic that only receives raycasts (draws nothing).</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class Hitbox : Graphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
        }
    }
}
