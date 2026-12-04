// Unlit sprite shader with Photoshop-style Hue/Saturation and Levels.
// Driven per renderer by the SpriteColorAdjust component (MaterialPropertyBlock), so one material serves every sprite.
Shader "TriplePick/Sprite Color Adjust"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}

        // x = hue shift (-180..180 deg), y = saturation (-1..1), z = lightness (-1..1)
        [HideInInspector] _HueSatLight ("Hue Sat Light", Vector) = (0, 0, 0, 0)
        // x = input shadows, y = input highlights (0..1), z = midtones gamma (0.01..9.99)
        [HideInInspector] _LevelsIn ("Levels Input", Vector) = (0, 1, 1, 0)
        // x = output shadows, y = output highlights (0..1)
        [HideInInspector] _LevelsOut ("Levels Output", Vector) = (0, 1, 0, 0)

        [HideInInspector] _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] PixelSnap ("Pixel snap", Float) = 0
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _AlphaTex ("External Alpha", 2D) = "white" {}
        [HideInInspector] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
        #include "ColorAdjust.hlsl"

        struct Attributes
        {
            float3 positionOS : POSITION;
            float4 color      : COLOR;
            float2 uv         : TEXCOORD0;
            UNITY_SKINNED_VERTEX_INPUTS
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float4 color      : COLOR;
            float2 uv         : TEXCOORD0;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);

        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            float4 _HueSatLight;
            float4 _LevelsIn;
            float4 _LevelsOut;
        CBUFFER_END

        Varyings Vert(Attributes v)
        {
            Varyings o = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            UNITY_SKINNED_VERTEX_COMPUTE(v);
            SetUpSpriteInstanceProperties();
            v.positionOS = UnityFlipSprite(v.positionOS, unity_SpriteProps.xy);
            o.positionCS = TransformObjectToHClip(v.positionOS);
            o.uv = v.uv;
            o.color = v.color * _Color * unity_SpriteColor;
            return o;
        }

        float3 Adjust(float3 c)
        {
            return CA_Adjust(c, _HueSatLight.x, _HueSatLight.y, _HueSatLight.z,
                             _LevelsIn.x, _LevelsIn.y, _LevelsIn.z, _LevelsOut.x, _LevelsOut.y);
        }

        float4 Frag(Varyings i) : SV_Target
        {
            float4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
            float3 c = tex.rgb;
            // Photoshop adjusts gamma-encoded (sRGB) values, so do the maths there.
            #if !defined(UNITY_COLORSPACE_GAMMA)
            c = LinearToSRGB(c);
            #endif
            c = Adjust(c);
            #if !defined(UNITY_COLORSPACE_GAMMA)
            c = SRGBToLinear(c);
            #endif
            return float4(c, tex.a) * i.color;
        }
        ENDHLSL

        // Universal (forward) renderer
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ SKINNED_SPRITE
            ENDHLSL
        }

        // 2D renderer
        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ SKINNED_SPRITE
            ENDHLSL
        }
    }
}
