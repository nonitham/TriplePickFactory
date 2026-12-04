using UnityEngine;
using UnityEngine.UI;

namespace TriplePick
{
    /// <summary>
    /// Photoshop-style colour adjustments for a SpriteRenderer or a UI Graphic (Image, RawImage, Text):
    /// Hue/Saturation/Lightness, then Levels (input shadows / midtones / highlights and output range).
    /// Ranges match Photoshop's dialogs.
    ///
    /// SpriteRenderer: uses the shared material Resources/SpriteColorAdjust.mat, settings go in a MaterialPropertyBlock.
    /// UI Graphic: uses the shared material Resources/UIColorAdjust.mat, settings go in the mesh's TEXCOORD1/2,
    /// so every adjusted Image shares one material and can still batch. Mask and RectMask2D keep working.
    /// Removing the component puts the previous material back.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("Rendering/Sprite Color Adjust")]
    public class SpriteColorAdjust : BaseMeshEffect
    {
        const string SpriteMaterialResource = "SpriteColorAdjust";
        const string SpriteShaderName = "TriplePick/Sprite Color Adjust";
        const string UIMaterialResource = "UIColorAdjust";
        const string UIShaderName = "TriplePick/UI Color Adjust";

        [Header("Hue / Saturation")]
        [Range(-180f, 180f)] public float hue = 0f;
        [Range(-100f, 100f)] public float saturation = 0f;
        [Range(-100f, 100f)] public float lightness = 0f;

        [Header("Levels - Input")]
        [Tooltip("Input black point. Everything at or below this becomes the output shadow value.")]
        [Range(0, 253)] public int shadows = 0;
        [Tooltip("Midtone gamma. Above 1 brightens the midtones, below 1 darkens them.")]
        [Range(0.01f, 9.99f)] public float midtones = 1f;
        [Tooltip("Input white point. Everything at or above this becomes the output highlight value.")]
        [Range(2, 255)] public int highlights = 255;

        [Header("Levels - Output")]
        [Range(0, 255)] public int outputShadows = 0;
        [Range(0, 255)] public int outputHighlights = 255;

        [SerializeField, HideInInspector] Material previousMaterial;

        static readonly int HueSatLightId = Shader.PropertyToID("_HueSatLight");
        static readonly int LevelsInId = Shader.PropertyToID("_LevelsIn");
        static readonly int LevelsOutId = Shader.PropertyToID("_LevelsOut");

        static Material spriteMaterial, uiMaterial;
        SpriteRenderer sr;
        MaterialPropertyBlock block;
        int appliedHash;

        // ------------------------------------------------------------------ lifecycle
        protected override void OnEnable()
        {
            base.OnEnable();
            // A UI Graphic wins if both exist (older versions of this component forced a SpriteRenderer onto UI objects).
            sr = graphic == null ? GetComponent<SpriteRenderer>() : null;
            if (sr != null) UseMaterial(SpriteMaterial(), SpriteShaderName);
            else if (graphic != null) { UseMaterial(UIMaterial(), UIShaderName); EnableCanvasChannels(); }
            else Debug.LogWarning("SpriteColorAdjust needs a SpriteRenderer or a UI Image on the same GameObject.", this);
            Apply();
        }

        protected override void OnDisable()
        {
            // Disabled = no adjustment: the sprite shader's defaults and empty UI vertex channels are both the identity.
            if (sr != null) sr.SetPropertyBlock(null);
            appliedHash = 0;
            base.OnDisable(); // redraws the UI mesh without our data
        }

        protected override void OnDestroy()
        {
            if (sr != null)
            {
                sr.SetPropertyBlock(null);
                if (UsesShader(sr.sharedMaterial, SpriteShaderName)) sr.sharedMaterial = previousMaterial;
            }
            else if (graphic != null && UsesShader(graphic.material, UIShaderName))
            {
                graphic.material = previousMaterial; // null = the Image's default UI material
            }
            base.OnDestroy();
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            if (highlights <= shadows + 1) highlights = Mathf.Min(255, shadows + 2);
            base.OnValidate();
            if (isActiveAndEnabled) Apply();
        }
#endif

        // Picks up changes made from other scripts or animation.
        void LateUpdate()
        {
            if (Hash() != appliedHash) Apply();
        }

        [ContextMenu("Reset Adjustments")]
        public void ResetAdjustments()
        {
            hue = saturation = lightness = 0f;
            shadows = 0; midtones = 1f; highlights = 255;
            outputShadows = 0; outputHighlights = 255;
            Apply();
        }

        /// <summary>Pushes the current settings to the renderer or UI graphic. Called automatically.</summary>
        public void Apply()
        {
            if (sr != null)
            {
                if (block == null) block = new MaterialPropertyBlock();
                sr.GetPropertyBlock(block);
                block.SetVector(HueSatLightId, new Vector4(hue, saturation / 100f, lightness / 100f, 0f));
                block.SetVector(LevelsInId, new Vector4(shadows / 255f, highlights / 255f, midtones, 0f));
                block.SetVector(LevelsOutId, new Vector4(outputShadows / 255f, outputHighlights / 255f, 0f, 0f));
                sr.SetPropertyBlock(block);
            }
            else if (graphic != null)
            {
                EnableCanvasChannels();
                graphic.SetVerticesDirty();
            }
            appliedHash = Hash();
        }

        // ------------------------------------------------------------------ UI path
        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || sr != null) return;

            // Packed so that all-zero means "no change" (what the shader sees when this component is off).
            var a1 = new Vector4(hue / 360f, saturation / 100f, lightness / 100f, shadows / 255f);
            var a2 = new Vector4(1f - highlights / 255f, midtones - 1f, outputShadows / 255f, 1f - outputHighlights / 255f);

            var v = new UIVertex();
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                v.uv1 = a1;
                v.uv2 = a2;
                vh.SetUIVertex(v, i);
            }
        }

        // The canvas must pass TEXCOORD1/2 through to the shader.
        void EnableCanvasChannels()
        {
            var canvas = graphic != null ? graphic.canvas : null;
            if (canvas == null) return;
            const AdditionalCanvasShaderChannels needed = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2;
            foreach (var c in new[] { canvas, canvas.rootCanvas })
                if (c != null && (c.additionalShaderChannels & needed) != needed)
                    c.additionalShaderChannels |= needed;
        }

        // ------------------------------------------------------------------ materials
        void UseMaterial(Material mat, string shaderName)
        {
            if (mat == null) return;
            if (sr != null)
            {
                if (sr.sharedMaterial == mat) return;
                if (!UsesShader(sr.sharedMaterial, shaderName)) previousMaterial = sr.sharedMaterial;
                sr.sharedMaterial = mat;
            }
            else
            {
                var current = graphic.material; // returns the default UI material when none is set
                if (current == mat) return;
                if (!UsesShader(current, shaderName))
                    previousMaterial = current == graphic.defaultMaterial ? null : current;
                graphic.material = mat;
            }
        }

        static bool UsesShader(Material m, string shaderName)
        {
            return m != null && m.shader != null && m.shader.name == shaderName;
        }

        static Material SpriteMaterial() { return Load(ref spriteMaterial, SpriteMaterialResource, SpriteShaderName); }
        static Material UIMaterial() { return Load(ref uiMaterial, UIMaterialResource, UIShaderName); }

        static Material Load(ref Material cache, string resource, string shaderName)
        {
            if (cache != null) return cache;
            cache = Resources.Load<Material>(resource);
            if (cache == null)
            {
                Debug.LogWarning("SpriteColorAdjust: Resources/" + resource + ".mat is missing. " +
                                 "Create a material with the '" + shaderName + "' shader there.");
                var shader = Shader.Find(shaderName);
                if (shader != null) cache = new Material(shader) { hideFlags = HideFlags.DontSave };
            }
            return cache;
        }

        int Hash()
        {
            unchecked
            {
                int h = hue.GetHashCode();
                h = h * 31 + saturation.GetHashCode();
                h = h * 31 + lightness.GetHashCode();
                h = h * 31 + shadows;
                h = h * 31 + midtones.GetHashCode();
                h = h * 31 + highlights;
                h = h * 31 + outputShadows;
                h = h * 31 + outputHighlights;
                return h == 0 ? 1 : h;
            }
        }
    }
}
