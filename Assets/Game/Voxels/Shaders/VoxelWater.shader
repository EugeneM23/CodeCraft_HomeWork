// Voxel water (VoxelWater, prototype): the pond's surface mesh (cell tops and open steps) and its spray drops (instanced). Per cell the
// water's texture (_WaterTex: x top over the level, y foam, z depth to the ground, w water) tells the colour
// (shallow to deep), the foam and the top's slope: the flat tops of the voxel columns take their neighbours'
// slope for their normal, so the sun or the moon glints off single cells as the waves run. Murky bog water (the user):
// brown mud, nearly opaque, cells a shade apart, patches of green scum; lit like the voxels (GameLit.hlsl) plus a glint.
Shader "Game/VoxelWater"
{
    Properties
    {
        _Shallow ("Shallow (alpha: opacity)", Color) = (0.27, 0.2, 0.11, 0.97)
        _Deep ("Deep (alpha: opacity)", Color) = (0.13, 0.11, 0.06, 0.99)
        _FoamColor ("Foam / Drops", Color) = (0.42, 0.36, 0.24, 0.95)
        _Scum ("Scum (green bog skin)", Color) = (0.2, 0.24, 0.08, 1)
        _ScumScale ("Scum patch scale (1/m)", Float) = 0.45
        _ScumAmount ("Scum threshold (lower: more)", Range(0, 1)) = 0.55
        _Smoothness ("Smoothness", Range(0, 1)) = 0.55
        _DeepAt ("Fully deep at (m)", Float) = 0.35
        _SlopeBoost ("Slope boost of the glints", Float) = 1.5
        _GlintSharpness ("Glint sharpness", Float) = 120
        _GlintStrength ("Glint strength", Float) = 1.5
        _DropMode ("Drops (1) or columns (0)", Float) = 0
        [NoScaleOffset] _WaterTex ("Water cells", 2D) = "black" {}
        _WaterRect ("Rect: x0 z0 1/sx 1/sz", Vector) = (0, 0, 1, 1)
        _WaterTexel ("1/nx 1/nz cell level", Vector) = (1, 1, 0.1, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        // First the columns' depth alone (URP draws SRPDefaultUnlit before UniversalForward for each draw): the lit
        // pass then colours only the water's front faces, not the inner sides of the columns through each other.
        Pass
        {
            Name "WaterDepth"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZWrite On
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct DepthAttributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 DepthVert(DepthAttributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS.xyz);
            }

            half4 DepthFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Assets/Game/Shaders/Common/GameLit.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow;
                half4 _Deep;
                half4 _FoamColor;
                half4 _Scum;
                float _ScumScale;
                half _ScumAmount;
                half _Smoothness;
                float _DeepAt;
                float _SlopeBoost;
                float _GlintSharpness;
                float _GlintStrength;
                float _DropMode;
                float4 _WaterRect;
                float4 _WaterTexel;
            CBUFFER_END

            TEXTURE2D(_WaterTex);
            SAMPLER(sampler_WaterTex);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 cellXZ : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                float3 centreWS : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = position.positionCS;
                o.positionWS = position.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.fogFactor = ComputeFogFactor(position.positionCS.z);
                // The surface mesh carries its cell's centre in uv; a drop (instanced cube) is its own cell.
                o.centreWS = _DropMode > 0.5 ? TransformObjectToWorld(float3(0, 0, 0)) : float3(input.cellXZ.x, 0, input.cellXZ.y);
                return o;
            }

            float4 Cell(float2 uv)
            {
                return SAMPLE_TEXTURE2D_LOD(_WaterTex, sampler_WaterTex, uv, 0);
            }

            float WaterHash(float2 p)
            {
                p = frac(p * float2(0.3183099, 0.3678794) + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * (p.x + p.y));
            }

            // Smooth value noise over the pond: patches of scum, not one even skin.
            float WaterNoise(float2 x)
            {
                float2 i = floor(x);
                float2 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(WaterHash(i), WaterHash(i + float2(1, 0)), f.x),
                            lerp(WaterHash(i + float2(0, 1)), WaterHash(i + float2(1, 1)), f.x), f.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half3 normalWS = normalize(input.normalWS);
                float2 uv = (input.centreWS.xz - _WaterRect.xy) * _WaterRect.zw;
                float4 c = Cell(uv);

                half foam;
                half deep;
                half scum = 0;
                half3 albedo;
                half alpha;
                if (_DropMode > 0.5)
                {
                    // A drop: muddy water.
                    foam = 1;
                    deep = 0;
                    albedo = _FoamColor.rgb;
                    alpha = _FoamColor.a;
                }
                else
                {
                    foam = saturate(c.y);
                    deep = saturate(c.z / _DeepAt);
                    half4 water = lerp(_Shallow, _Deep, deep);
                    // Murky: each cell a shade off its neighbours, and patches of green scum (a bog), all on the voxel grid.
                    float2 at = input.centreWS.xz;
                    water.rgb *= 0.9 + 0.2 * WaterHash(floor(at * 10.0 + 0.5));
                    float n = WaterNoise(at * _ScumScale) * 0.7 + WaterNoise(at * _ScumScale * 3.3 + 5.1) * 0.3;
                    scum = smoothstep(_ScumAmount, _ScumAmount + 0.08, n) * (1.0 - foam);
                    water.rgb = lerp(water.rgb, _Scum.rgb * (0.85 + 0.3 * WaterHash(floor(at * 10.0 + 0.5) + 7.0)), scum);
                    albedo = lerp(water.rgb, _FoamColor.rgb, foam);
                    alpha = lerp(water.a, _FoamColor.a, foam);

                    // A column's top takes the slope of the water round it: the glints run with the waves.
                    if (normalWS.y > 0.5)
                    {
                        float2 t = _WaterTexel.xy;
                        float h = c.x;
                        float4 l = Cell(uv - float2(t.x, 0));
                        float4 r = Cell(uv + float2(t.x, 0));
                        float4 d = Cell(uv - float2(0, t.y));
                        float4 u = Cell(uv + float2(0, t.y));
                        float hl = l.w > 0.5 ? l.x : h;
                        float hr = r.w > 0.5 ? r.x : h;
                        float hd = d.w > 0.5 ? d.x : h;
                        float hu = u.w > 0.5 ? u.x : h;
                        normalWS = normalize(float3((hl - hr) * _SlopeBoost, 2.0 * _WaterTexel.z, (hd - hu) * _SlopeBoost));
                    }
                    else
                    {
                        // The sides of a step in the water: darker, the body of the water seen edge on; lit nearly as
                        // the tops (a vertical face mirrors the bright sky and the steps came out as pale loops).
                        albedo *= 0.75;
                        normalWS = normalize(lerp(normalWS, half3(0, 1, 0), 0.75));
                        alpha = min(1.0, alpha + 0.1);
                    }
                }

                GameSurface s = GameSurfaceDefault(input.positionWS, normalWS);
                s.albedo = albedo;
                s.metallic = 0;
                // Wet mud gleams, but less than clear water; scum and froth are dull.
                s.smoothness = lerp(lerp(_Smoothness, 0.3, scum), 0.3, foam);

                // The sun's or the moon's glint: off the open water only.
                Light main = GetMainLight();
                half3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half3 hv = SafeNormalize(main.direction + v);
                s.emission = main.color * (pow(saturate(dot(normalWS, hv)), _GlintSharpness) * _GlintStrength * (1.0 - foam) * (1.0 - scum));

                half4 color = GameLitFragment(s, input.positionCS, input.fogFactor);
                // Seen at a glance it reflects more and hides the bottom.
                half fresnel = GamePow5(1.0 - saturate(dot(normalWS, v)));
                color.a = saturate(alpha + fresnel * 0.4);
                return color;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
