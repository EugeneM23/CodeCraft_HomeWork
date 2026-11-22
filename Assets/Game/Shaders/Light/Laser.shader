// The cannon's laser sight: a thin line facing the camera (LineRenderer, View alignment, Stretch: uv.x along it,
// uv.y across) and the dot where it lands (_Dot = 1: soft both ways). Added onto the frame, fading in the fog.
Shader "Game/Laser"
{
    Properties
    {
        _Color ("Colour (HDR)", Color) = (4, 0.3, 0.15, 1)
        _Fade ("Fade Along", Range(0, 1)) = 0.6
        _Dot ("Dot", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "Laser"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Fade;
                half _Dot;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                half fogFactor : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                o.color = input.color;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half across = 1.0 - abs(input.uv.y * 2.0 - 1.0);
                across = across * across;                        // a bright core, soft sides
                half along = lerp(1.0, 1.0 - input.uv.x, _Fade);  // the line: dimmer towards its far end
                half round = 1.0 - abs(input.uv.x * 2.0 - 1.0);   // the dot: soft every way
                half shape = lerp(across * along, across * round * round * 1.5, _Dot);
                half3 c = _Color.rgb * input.color.a * shape;
                c = MixFogColor(c, half3(0, 0, 0), input.fogFactor);
                return half4(c, 0);
            }
            ENDHLSL
        }
    }
}
