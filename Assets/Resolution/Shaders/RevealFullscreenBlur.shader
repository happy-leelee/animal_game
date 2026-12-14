Shader "NatureReveal/Stencil Masked Pixelation"
{
    Properties
    {
        [HideInInspector] _StencilRef ("Stencil Reference", Float) = 0
        // Keep the serialized property name so existing reveal materials retain their value.
        _BlurRadius ("Pixel Block Size", Range(1, 64)) = 12
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "StencilMaskedPixelation"
            ZTest Always
            ZWrite Off
            Cull Off
            Blend Off
            Stencil
            {
                Ref [_StencilRef]
                Comp Equal
                Pass Keep
            }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _StencilRef;
                float _BlurRadius;
            CBUFFER_END

            // Progress only reduces pixelation in the rest of the scene.
            // The object being identified keeps one stable pixel size until it is fully revealed.
            float _BackgroundPixelationProgress;
            float _RevealSceneViewBypass;
            float _AnimalPixelationBlockSize;

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = saturate(input.texcoord);
                float2 resolution = _BlitTexture_TexelSize.zw;
                float4 originalColor = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                if (_RevealSceneViewBypass > 0.5)
                    return half4(originalColor);

                float blockSize = max(1.0, _BlurRadius);
                if (_StencilRef > 2.5)
                    blockSize = max(blockSize, _AnimalPixelationBlockSize);
                if (_StencilRef < 0.5)
                    blockSize = lerp(blockSize, 1.0, saturate(_BackgroundPixelationProgress));

                float2 pixelPosition = uv * resolution;
                float2 blockOrigin = floor(pixelPosition / blockSize) * blockSize;
                float2 blockCenter = min(blockOrigin + blockSize * 0.5, resolution - 0.5);
                float2 pixelatedUV = blockCenter / resolution;
                float4 pixelatedColor = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, pixelatedUV);

                return half4(pixelatedColor.rgb, originalColor.a);
            }
            ENDHLSL
        }
    }
}
