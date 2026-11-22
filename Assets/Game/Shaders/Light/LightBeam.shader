// A soft visible light beam (the searchlight's): an open cone added onto the frame. It fades along its length
// (uv.y 0 at the lamp, 1 at the far end), towards its silhouette (faces seen edge-on), where it goes into the
// ground or a wall (the depth texture: no hard line) and in the fog. No lighting, no texture.
Shader "Game/LightBeam"
{
    Properties
    {
        _Color ("Colour (HDR)", Color) = (1, 0.96, 0.88, 1)
        _Strength ("Strength", Range(0, 4)) = 0.35
        _Falloff ("Fade Along (power)", Range(0.2, 6)) = 1.6
        _Edge ("Edge Softness (power)", Range(0.2, 8)) = 2
        _DepthFade ("Depth Fade (m)", Range(0.05, 5)) = 1.2
        _Dust ("Dust Drift", Range(0, 1)) = 0.25
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "Beam"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Strength;
                half _Falloff;
                half _Edge;
                half _DepthFade;
                half _Dust;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float4 screen : TEXCOORD3;
                half fogFactor : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = input.uv;
                o.screen = ComputeScreenPos(p.positionCS);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 view = normalize(GetWorldSpaceViewDir(input.positionWS));
                half edge = pow(saturate(abs(dot(normalize(input.normalWS), view))), _Edge);
                half along = pow(saturate(1.0 - input.uv.y), _Falloff);
                // Near the lamp the cone is thin: a short ramp in so the lens does not end in a bright ring.
                along *= saturate(input.uv.y * 25.0);

                float2 uv = input.screen.xy / input.screen.w;
                float scene = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float self = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                half depth = saturate((scene - self) / _DepthFade);

                // Slow dust drifting through it: two soft bands along the beam, across its round.
                half t = _Time.y;
                half dust = 1.0 - _Dust * (0.5 + 0.5 * sin(input.uv.y * 23.0 - t * 0.9) * sin(input.uv.x * 6.2832 * 3.0 + t * 0.4));

                half a = _Strength * edge * along * depth * dust;
                half3 c = _Color.rgb * a;
                c = MixFogColor(c, half3(0, 0, 0), input.fogFactor);
                return half4(c, 0);
            }
            ENDHLSL
        }
    }
}
