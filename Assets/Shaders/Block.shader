// Draws everything made of blocks. How bright each corner is comes from the light levels, which the meshes carry in
// their colours: red is light from the sky, green is light from torches and lava, blue is a flash when something is
// hurt and alpha is how much it shines by itself. See MeshData.
Shader "MinerBuilder/Block"
{
    Properties
    {
        [MainTexture] _BaseMap("Blocks", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1, 1, 1, 1)
        _Smoothness("Smoothness", Range(0.0, 1.0)) = 0.0
        [ToggleOff] _SpecularHighlights("Shiny", Float) = 1.0
        [HideInInspector] _Surface("Surface", Float) = 0.0
        [HideInInspector] _Cull("Cull", Float) = 2.0
        [HideInInspector] _SrcBlend("Source", Float) = 1.0
        [HideInInspector] _DstBlend("Destination", Float) = 0.0
        [HideInInspector] _SrcBlendAlpha("Source Alpha", Float) = 1.0
        [HideInInspector] _DstBlendAlpha("Destination Alpha", Float) = 0.0
        [HideInInspector] _ZWrite("Write Depth", Float) = 1.0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        // The same in every pass, or the SRP batcher can't put the chunks together.
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Smoothness;
            half _Surface;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        // Leaves out the see-through pixels of plants. From far away smaller pictures are used, where those are mixed with
        // the rest and whole plants would vanish, so this always looks at the full one.
        void CutOut(float2 uv)
        {
            #ifdef _ALPHATEST_ON
            clip(SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv, 0).a - 0.5);
            #endif
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Blend [_SrcBlend] [_DstBlend], [_SrcBlendAlpha] [_DstBlendAlpha]
            ZWrite [_ZWrite]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex BlockVertex
            #pragma fragment BlockFragment

            #pragma shader_feature_local_fragment _SPECULARHIGHLIGHTS_OFF
            #pragma shader_feature_local_fragment _ALPHATEST_ON

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _EXPOSURE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"

            // Warm like a flame.
            static const half3 LampColor = half3(1.15, 0.82, 0.5);
            // What is left where no light gets to. Just enough to find the way.
            static const half3 DarkColor = half3(0.035, 0.04, 0.055);
            static const half3 HurtColor = half3(0.9, 0.08, 0.05);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 light : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 light : TEXCOORD3;
            };

            Varyings BlockVertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.normalWS = half3(TransformObjectToWorldNormal(input.normalOS));
                output.light = input.light;
                return output;
            }

            // Light levels go down evenly, but eyes want the first steps away from a light to count most.
            half Brightness(half level)
            {
                return level / (4.0 - 3.0 * level);
            }

            half4 BlockFragment(Varyings input) : SV_Target
            {
                CutOut(input.uv);
                bool seeThrough = _Surface > 0.5;
                half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                half3 albedo = lerp(base.rgb, HurtColor, input.light.b * 0.6);
                half3 normal = normalize(input.normalWS);
                half sky = Brightness(input.light.r);
                half lamp = Brightness(input.light.g);

                AmbientOcclusionFactor occlusion = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(input.positionCS), seeThrough);
                float4 shadowCoord = MainLightShadowsAvailable() ? TransformWorldToShadowCoord(input.positionWS, seeThrough) : float4(0.0, 0.0, 0.0, 0.0);
                Light sun = GetMainLight(shadowCoord, input.positionWS, half4(1.0, 1.0, 1.0, 1.0), true, seeThrough);
                // Shadows end a little way off. The light level keeps the sun out of caves behind that.
                half3 sunlight = sun.color * (sun.shadowAttenuation * saturate(dot(normal, sun.direction)) * sky * occlusion.directAmbientOcclusion);

                // Without a direction of its own, lamplight needs some difference between the sides to show shapes.
                half3 side = abs(normal);
                half shape = side.y * (normal.y > 0.0 ? 1.0 : 0.7) + side.x * 0.88 + side.z * 0.78;
                half3 around = max(SampleSH(normal), 0.0) * sky + (LampColor * lamp + DarkColor) * shape;
                around *= occlusion.indirectAmbientOcclusion;

                half3 color = albedo * lerp(around + sunlight, half3(1.25, 1.25, 1.25), input.light.a);
                #ifndef _SPECULARHIGHLIGHTS_OFF
                half3 halfway = normalize(sun.direction + GetWorldSpaceNormalizeViewDir(input.positionWS));
                color += sunlight * (pow(saturate(dot(normal, halfway)), exp2(10.0 * _Smoothness + 1.0)) * _Smoothness * 3.0);
                #endif

                color = BlendDistanceFog(color, input.positionCS);
                return half4(ClampExposed(GetPreExposureMultiplier() * color), seeThrough ? base.a : 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            float4 ShadowVertex(float4 positionOS : POSITION, float3 normalOS : NORMAL) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(positionOS.xyz);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 direction = normalize(_LightPosition - positionWS);
                #else
                float3 direction = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, TransformObjectToWorldNormal(normalOS), direction)));
            }

            half4 ShadowFragment() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            #pragma shader_feature_local_fragment _ALPHATEST_ON

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings DepthVertex(float4 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS.xyz);
                output.uv = TRANSFORM_TEX(uv, _BaseMap);
                return output;
            }

            half DepthFragment(Varyings input) : SV_Target
            {
                CutOut(input.uv);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        // For the soft shading in corners.
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex NormalsVertex
            #pragma fragment NormalsFragment
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };

            Varyings NormalsVertex(float4 positionOS : POSITION, float3 normalOS : NORMAL, float2 uv : TEXCOORD0)
            {
                Varyings output;
                output.uv = TRANSFORM_TEX(uv, _BaseMap);
                output.positionCS = TransformObjectToHClip(positionOS.xyz);
                output.normalWS = half3(TransformObjectToWorldNormal(normalOS));
                return output;
            }

            void NormalsFragment(Varyings input
                , out half4 outNormal : SV_Target0
                #ifdef _WRITE_RENDERING_LAYERS
                , out uint outLayers : SV_Target1
                #endif
            )
            {
                CutOut(input.uv);
                outNormal = half4(PackNormalWSToTexture(normalize(input.normalWS)), 0.0);
                #ifdef _WRITE_RENDERING_LAYERS
                outLayers = EncodeMeshRenderingLayer();
                #endif
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Simple Lit"
}
