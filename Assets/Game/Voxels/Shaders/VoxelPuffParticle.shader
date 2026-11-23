// See-through smoke cubes as particles (the tanks' exhaust: a ParticleSystem in Mesh mode with a cube): the same look
// as Game/VoxelPuff — faces lit softly by the main light and the ambient, so the cubes keep their shape — but the colour
// (alpha included) is the particle's, from its vertex colour or, GPU-instanced, from the particle instance data.
Shader "Game/VoxelPuffParticle"
{
    Properties
    {
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _LightShare ("Main Light Share", Range(0, 1)) = 0.55
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        Pass
        {
            Name "Puff"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:ParticleInstancingSetup
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ParticlesInstancing.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _LightShare;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
                half fogFactor : TEXCOORD1;
                half4 color : COLOR;
            };

            // The particle's colour: the mesh's vertex colour, times the instance's when instanced (as URP's particles).
            half4 ParticleColor(half4 color)
            {
            #if defined(UNITY_PARTICLE_INSTANCING_ENABLED)
                UNITY_PARTICLE_INSTANCE_DATA data = unity_ParticleInstanceData[unity_InstanceID];
                color = lerp(half4(1.0, 1.0, 1.0, 1.0), color, unity_ParticleUseMeshColors);
                color *= half4(UnpackFromR8G8B8A8(data.color));
            #endif
                return color;
            }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                o.color = ParticleColor(input.color);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 c = input.color * _Color;
                half3 n = normalize(input.normalWS);
                Light sun = GetMainLight();
                // Wrapped lighting: smoke scatters light, its shadowed side is not black.
                half wrap = saturate(dot(n, sun.direction) * 0.5 + 0.5);
                half3 ambient = SampleSH(n);
                half3 light = ambient + sun.color * wrap * _LightShare;
                c.rgb *= light;
                c.rgb = MixFog(c.rgb, input.fogFactor);
                return c;
            }
            ENDHLSL
        }
    }
}
