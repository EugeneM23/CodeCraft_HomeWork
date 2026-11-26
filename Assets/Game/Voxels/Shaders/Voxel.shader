// Voxels: chunk meshes carry their colour in the vertices, debris cubes in an instanced
// property. _Color tints both (the tank wreck darkens its skin through it).
// Alpha of the voxel colour is its dryness: 1 is dry, lower is wet (mud) — darker and glossy.
// URP: lit like URP's Lit (GameLit.hlsl). Material properties sit in UnityPerMaterial for the SRP
// Batcher; _InstColor moves to the instancing buffer in the instanced variant (debris and smoke
// cubes drawn with DrawMeshInstanced).
Shader "Game/Voxel"
{
    Properties
    {
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _InstColor ("Instance Colour", Color) = (1, 1, 1, 1)
        _Glossiness ("Smoothness", Range(0, 1)) = 0.12
        _Metallic ("Metallic", Range(0, 1)) = 0
        _WetSmoothness ("Wet Smoothness", Range(0, 1)) = 0.65
        _WetDarken ("Wet Darkening", Range(0, 1)) = 0.4
        _WetPatches ("Wet Patch Contrast", Range(0, 1)) = 0.35
        _WetPatchScale ("Wet Patch Scale", Float) = 0.6
        // Blood (wet and clearly red: drops, goo, stains soaked in): glossy like a liquid, its highlight broken up by a
        // procedural bump so a drop reads round, not as a flat cube (the user, 2026-11-25).
        _BloodSmoothness ("Blood Smoothness", Range(0, 1)) = 0.85
        _BloodBump ("Blood Bump", Range(0, 1)) = 0.3
        _BloodBumpScale ("Blood Bump Scale (1/m)", Float) = 9
        _BloodGlint ("Blood Glint", Range(0, 8)) = 0.8
        _BloodGlintSharpness ("Blood Glint Sharpness", Range(8, 512)) = 256
        // 0 on renderers a real flash Light already reaches (VoxelFlash.LitByLight).
        [HideInInspector] _VoxelFlashReceive ("Blast Flash", Float) = 1
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    CBUFFER_START(UnityPerMaterial)
        half4 _Color;
        // The same layout in every variant, or the SRP batcher drops the shader and every chunk is drawn
        // on its own (twice: colour and shadow). Instanced variants read the colour from VoxelProps below.
        #if !defined(UNITY_INSTANCING_ENABLED)
        float4 _InstColor;
        #else
        float4 _InstColorUnused;
        #endif
        half _Glossiness;
        half _Metallic;
        half _WetSmoothness;
        half _WetDarken;
        half _WetPatches;
        float _WetPatchScale;
        half _BloodSmoothness;
        half _BloodBump;
        float _BloodBumpScale;
        half _BloodGlint;
        half _BloodGlintSharpness;
        half _VoxelFlashReceive;
    CBUFFER_END

    #if defined(UNITY_INSTANCING_ENABLED)
    UNITY_INSTANCING_BUFFER_START(VoxelProps)
        UNITY_DEFINE_INSTANCED_PROP(float4, _InstColor)
    UNITY_INSTANCING_BUFFER_END(VoxelProps)
    #define VOXEL_INSTANCE_COLOR UNITY_ACCESS_INSTANCED_PROP(VoxelProps, _InstColor)
    #else
    #define VOXEL_INSTANCE_COLOR _InstColor
    #endif

    // A blast's flash, set globally (VoxelFlash): xyz position, w range; rgb linear colour ×
    // intensity, a > 0 while it burns. Lit here, in the base pass, as a point light without
    // shadows would light it: a real light would draw every chunk in its reach once more.
    float4 _VoxelFlashPos;
    float4 _VoxelFlashColor;

    struct Attributes
    {
        float4 positionOS : POSITION;
        float3 normalOS : NORMAL;
        half4 color : COLOR;
        UNITY_VERTEX_INPUT_INSTANCE_ID
    };
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            // Debris and smoke cubes are scaled evenly: half the per-instance data, no inverse matrices.
            #pragma instancing_options assumeuniformscaling

            #include "Assets/Game/Shaders/Common/GameLit.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 color : COLOR;
                half fogFactor : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            // Globals (SandboxAtmosphere): how far (m) the fog's edge strays, and the size of its tongues (1/m). 0 — straight.
            float _FogNoise;
            float _FogNoiseScale;
            // Global (SandboxAtmosphere): x height (m, world) over which up faces are wet roofs, y their smoothness,
            // z how much darker wet makes them, w on (> 0) / off.
            float4 _RoofSheen;
            float4 _RoofGlint;
            float4 _GroundPuddles;
            // Global (VoxelRain): 0 dry .. 1 soaked while it rains.
            float _RainWet;

            // The moon in the wet: a tight, bright reflection of the main light on top of the BRDF's own (the moon is
            // dim, its lobe alone hardly showed). _RoofGlint: x sharpness, y strength, z the puddles' share of it.
            half3 MoonGlint(half3 normalWS, float3 positionWS)
            {
                Light moon = GetMainLight();
                half3 h = SafeNormalize(moon.direction + GetWorldSpaceNormalizeViewDir(positionWS));
                return moon.color * (pow(saturate(dot(normalWS, h)), _RoofGlint.x) * _RoofGlint.y);
            }

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            // Smooth value noise: puddles and drier crusts across the mud, not one even sheen.
            float Noise(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x),
                                 lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x),
                                 lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = position.positionCS;
                o.positionWS = position.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.color = input.color;
                o.fogFactor = ComputeFogFactor(position.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float4 instance = VOXEL_INSTANCE_COLOR;
                half3 normalWS = normalize(input.normalWS);
                GameSurface s = GameSurfaceDefault(input.positionWS, normalWS);

                float3 albedo = input.color.rgb * _Color.rgb * instance.rgb;
                float wet = saturate(1.0 - input.color.a * instance.a);
                s.smoothness = _Glossiness;
                if (wet > 0.0)
                {
                    // Water pools on top faces; sides drain and stay a little duller.
                    float up = saturate(normalWS.y);
                    float patches = Noise(input.positionWS * _WetPatchScale) * 0.65 + Noise(input.positionWS * _WetPatchScale * 3.1) * 0.35;
                    float sheen = wet * lerp(0.75, 1.0, up) * lerp(1.0, saturate(patches * 1.6 - 0.1), _WetPatches);
                    albedo *= 1.0 - _WetDarken * wet;
                    s.smoothness = lerp(_Glossiness, _WetSmoothness, saturate(sheen));

                    // Blood: clearly red (linear: red well over green and blue; brown mud is not). Mirror-smooth, the
                    // normal stirred by noise (a procedural normal map: a drop looks rounded, a stain puddled), and a
                    // tight glint of the main light on top, so it shines wet.
                    float3 c = input.color.rgb * instance.rgb;
                    if (c.r > 0.004 && c.r > c.g * 4.0 && c.r > c.b * 2.0)
                    {
                        float3 p = input.positionWS * _BloodBumpScale;
                        float3 bump = float3(Noise(p), Noise(p + 17.3), Noise(p + 41.7)) * 2.0 - 1.0;
                        bump -= normalWS * dot(bump, normalWS);
                        normalWS = normalize(normalWS + bump * _BloodBump);
                        s.normalWS = normalWS;
                        // Only fresh drops (wet 0.7..0.9) shine fully; blood soaked into the ground (wet 0.4 and drier)
                        // stays a wet stain without the glint - it glared white in specks (the user).
                        float soak = saturate((wet - 0.45) * 2.5);
                        s.smoothness = lerp(s.smoothness, _BloodSmoothness, soak);
                        Light sun = GetMainLight();
                        half3 h = SafeNormalize(sun.direction + GetWorldSpaceNormalizeViewDir(input.positionWS));
                        s.emission += sun.color * (pow(saturate(dot(normalWS, h)), _BloodGlintSharpness) * _BloodGlint * soak);
                    }
                }

                // Rain (the user: the tank wet in the rain): every voxel surface darkens a little and turns glossy -
                // tops the most, sides less, in soft patches where the water runs and gathers.
                if (_RainWet > 0.0)
                {
                    float up = saturate(normalWS.y);
                    float runs = Noise(input.positionWS * float3(2.3, 0.7, 2.3)) * 0.6 + 0.4;
                    float w = _RainWet * lerp(0.55, 1.0, up) * runs;
                    albedo *= 1.0 - 0.3 * w;
                    s.smoothness = max(s.smoothness, lerp(_Glossiness, 0.8, w));
                }

                // Wet roofs under the moon (the sandbox's mood, the user: glints on the roofs): faces looking up, high
                // over the ground, turn glossy in patches - the moon's highlight runs over them.
                if (_RoofSheen.w > 0.0 && normalWS.y > 0.5 && input.positionWS.y > _RoofSheen.x)
                {
                    float patches = Noise(input.positionWS * 1.3) * 0.7 + Noise(input.positionWS * 4.1) * 0.3;
                    float k = saturate((input.positionWS.y - _RoofSheen.x) * 2.0) * lerp(0.45, 1.0, saturate(patches * 1.4 - 0.15));
                    s.smoothness = max(s.smoothness, lerp(_Glossiness, _RoofSheen.y, k));
                    albedo *= 1.0 - _RoofSheen.z * k;
                    // Only where water stands (the wettest patches), so the moon breaks into glints, not one white roof.
                    s.emission += MoonGlint(normalWS, input.positionWS) * (k * smoothstep(0.55, 0.8, patches));
                }

                // Puddles on the grass (the user): level ground faces whose colour is the grass's (olive: much less blue
                // than red and green; the grey stones stay dry) lie under water in noise patches a few metres across -
                // darker, mirror-smooth, the moon glinting in them. _GroundPuddles: x up to what height (m), y noise
                // scale (1/m), z the share of the grass under water (0..1), w on.
                if (_GroundPuddles.w > 0.0 && normalWS.y > 0.5 && input.positionWS.y < _GroundPuddles.x)
                {
                    float top = max(albedo.r, albedo.g);
                    float grass = saturate(((albedo.r + albedo.g) * 0.5 - albedo.b) / max(top, 1e-3) * 3.0 - 0.6);
                    float n = Noise(input.positionWS * _GroundPuddles.y) * 0.75 + Noise(input.positionWS * _GroundPuddles.y * 3.3) * 0.25;
                    float edge = 1.0 - _GroundPuddles.z;
                    float water = smoothstep(edge, edge + 0.06, n) * grass;
                    albedo *= 1.0 - 0.45 * water;
                    s.smoothness = lerp(s.smoothness, 0.93, water);
                    // A whole puddle faces the moon at once: a share of the roofs' glint (_RoofGlint.z), or it goes white.
                    s.emission += MoonGlint(normalWS, input.positionWS) * (water * _RoofGlint.z);
                }

                s.albedo = albedo;
                s.metallic = _Metallic;

                if (_VoxelFlashColor.a * _VoxelFlashReceive > 0.0)
                {
                    float3 toLight = _VoxelFlashPos.xyz - input.positionWS;
                    float d2 = dot(toLight, toLight);
                    float r2 = _VoxelFlashPos.w * _VoxelFlashPos.w;
                    if (d2 < r2)
                    {
                        // Built-in's point-light falloff, 1 / (1 + 25 d²/r²) faded out over the last
                        // fifth of r², which the flash was tuned against.
                        float x = d2 / r2;
                        float atten = saturate(5.0 * (1.0 - x)) / (1.0 + 25.0 * x);
                        float ndl = saturate(dot(normalWS, toLight * rsqrt(max(d2, 1e-4))));
                        s.emission += albedo * (1.0 - _Metallic) * _VoxelFlashColor.rgb * (atten * ndl);
                    }
                }

                // A ragged edge to the fog (the sandbox's mood, the user): the depth it is taken at strays by world-space
                // noise, creeping slowly, so the fog comes in tongues and banks, not along one straight line.
                half fog = input.fogFactor;
                if (_FogNoise > 0.0)
                {
                    float3 view = TransformWorldToView(input.positionWS);
                    float2 xz = input.positionWS.xz * _FogNoiseScale;
                    float n = Noise(float3(xz, _Time.y * 0.06)) * 0.65 + Noise(float3(xz * 2.7, _Time.y * 0.11 + 7.0)) * 0.35;
                    fog = ComputeFogFactorZ0ToFar(max(0.0, -view.z + (n * 2.0 - 1.0) * _FogNoise));
                }

                return GameLitFragment(s, input.positionCS, fog);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Assets/Game/Shaders/Common/GameLit.hlsl"

            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return GameShadowCasterPositionCS(TransformObjectToWorld(input.positionOS.xyz), TransformObjectToWorldNormal(input.normalOS));
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling

            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS.xyz);
            }

            half Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling

            #include "Assets/Game/Shaders/Common/GameLit.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target { return GameDepthNormalsOutput(input.normalWS); }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
