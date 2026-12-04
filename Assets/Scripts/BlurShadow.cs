using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TriplePick
{
    /// <summary>
    /// A UI Shadow with a Blur setting and an optional Outline.
    /// With Blur at 0 and Outline off it is identical to Unity's Shadow.
    /// Blur draws several faint copies of the shadow spread around the offset (Gaussian-weighted rings),
    /// which reads as a soft shadow. Outline draws copies of the graphic in a ring around it, behind it.
    /// Draw order, back to front: shadow, outline, graphic.
    /// </summary>
    [AddComponentMenu("UI/Effects/Blur Shadow", 15)]
    public class BlurShadow : Shadow
    {
        [Header("Shadow")]
        [Tooltip("Turn the drop shadow off to use this component as an outline only.")]
        [SerializeField] bool m_DrawShadow = true;

        [Tooltip("How far the shadow is softened, in canvas units. 0 = hard shadow (same as Shadow).")]
        [SerializeField, Range(0f, 30f)] float m_Blur = 0f;

        [Tooltip("Rings of samples used for the blur. More is smoother but adds more vertices.")]
        [SerializeField, Range(1, 5)] int m_BlurQuality = 3;

        [Header("Outline")]
        [SerializeField] bool m_Outline = false;

        [SerializeField] Color m_OutlineColor = Color.black;

        [Tooltip("Outline width in canvas units.")]
        [SerializeField, Range(0f, 20f)] float m_OutlineThickness = 2f;

        [Tooltip("Copies placed around the ring. More gives rounder, smoother outlines on thick settings.")]
        [SerializeField, Range(4, 32)] int m_OutlineQuality = 12;

        // UI meshes are limited to 65k vertices; stay well under it for long texts.
        const int MaxVertices = 60000;

        struct Copy { public Vector2 offset; public Color color; }
        static readonly List<Copy> copies = new List<Copy>();
        static readonly List<Vector2> kernel = new List<Vector2>();
        static readonly List<float> weights = new List<float>();
        static readonly List<UIVertex> verts = new List<UIVertex>();

        public bool drawShadow { get { return m_DrawShadow; } set { m_DrawShadow = value; Dirty(); } }
        public float blur { get { return m_Blur; } set { m_Blur = Mathf.Max(0f, value); Dirty(); } }
        public int blurQuality { get { return m_BlurQuality; } set { m_BlurQuality = Mathf.Clamp(value, 1, 5); Dirty(); } }
        public bool outline { get { return m_Outline; } set { m_Outline = value; Dirty(); } }
        public Color outlineColor { get { return m_OutlineColor; } set { m_OutlineColor = value; Dirty(); } }
        public float outlineThickness { get { return m_OutlineThickness; } set { m_OutlineThickness = Mathf.Max(0f, value); Dirty(); } }
        public int outlineQuality { get { return m_OutlineQuality; } set { m_OutlineQuality = Mathf.Clamp(value, 4, 32); Dirty(); } }

        void Dirty() { if (graphic != null) graphic.SetVerticesDirty(); }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive()) return;

            bool hardShadowOnly = m_DrawShadow && m_Blur <= 0.01f && !OutlineOn;
            if (hardShadowOnly) { base.ModifyMesh(vh); return; }

            verts.Clear();
            vh.GetUIVertexStream(verts);
            if (verts.Count == 0) return;

            copies.Clear();
            if (m_DrawShadow) AddShadowCopies();
            if (OutlineOn) AddOutlineCopies();
            if (copies.Count == 0) return;

            // Keep the mesh under Unity's vertex limit (very long texts): drop the faintest shadow samples first.
            int maxCopies = Mathf.Max(1, MaxVertices / verts.Count - 1);
            if (copies.Count > maxCopies) copies.RemoveRange(0, copies.Count - maxCopies);

            // Each call puts one copy in front of the original; the original always stays the last block,
            // so copies are drawn in list order (shadow first, then outline, then the graphic itself).
            int start = 0, end = verts.Count;
            for (int i = 0; i < copies.Count; i++)
            {
                ApplyShadowZeroAlloc(verts, copies[i].color, start, end, copies[i].offset.x, copies[i].offset.y);
                start = end;
                end = verts.Count;
            }

            vh.Clear();
            vh.AddUIVertexTriangleStream(verts);
        }

        bool OutlineOn { get { return m_Outline && m_OutlineThickness > 0.01f && m_OutlineColor.a > 0f; } }

        void AddShadowCopies()
        {
            var dist = effectDistance;
            if (m_Blur <= 0.01f)
            {
                copies.Add(new Copy { offset = dist, color = effectColor });
                return;
            }

            kernel.Clear();
            weights.Clear();
            kernel.Add(Vector2.zero);
            weights.Add(1f);
            int rings = m_BlurQuality;
            for (int r = 1; r <= rings; r++)
            {
                float radius = m_Blur * r / rings;
                int samples = 6 * r;
                float t = (float)r / rings;
                float w = Mathf.Exp(-2.5f * t * t); // Gaussian falloff towards the edge
                float phase = r * 0.5f;
                for (int s = 0; s < samples; s++)
                {
                    float ang = phase + s * Mathf.PI * 2f / samples;
                    kernel.Add(new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * radius);
                    weights.Add(w);
                }
            }

            // Per-copy alpha chosen so that where every copy overlaps the shadow reaches
            // exactly effectColor.a: 1 - prod(1 - a_i) = A  with  a_i = 1 - (1 - A)^(w_i / sum w).
            float sum = 0f;
            for (int i = 0; i < weights.Count; i++) sum += weights[i];
            float keep = Mathf.Max(1e-4f, 1f - Mathf.Clamp01(effectColor.a));

            // Outermost (faintest) samples first, so they're the first dropped if the mesh is too big.
            for (int i = kernel.Count - 1; i >= 0; i--)
            {
                var c = effectColor;
                c.a = 1f - Mathf.Pow(keep, weights[i] / sum);
                copies.Add(new Copy { offset = dist + kernel[i], color = c });
            }
        }

        void AddOutlineCopies()
        {
            int n = m_OutlineQuality;
            // Thick outlines also get an inner ring so concave shapes (text) have no gaps.
            int rings = m_OutlineThickness > 6f ? 2 : 1;
            for (int r = rings; r >= 1; r--)
            {
                float radius = m_OutlineThickness * r / rings;
                for (int s = 0; s < n; s++)
                {
                    float ang = (s + (r == 1 && rings > 1 ? .5f : 0f)) * Mathf.PI * 2f / n;
                    copies.Add(new Copy { offset = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * radius, color = m_OutlineColor });
                }
            }
        }
    }
}
