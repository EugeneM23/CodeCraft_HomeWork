// Voxel water (VoxelWater, prototype): the pond's surface mesh (cell tops and open steps) and its spray drops (instanced). Per cell the
// water's texture (_WaterTex: x top over the level, y foam, z depth to the ground, w water) tells the colour
// (shallow to deep), the foam and the top's slope: the flat tops of the voxel columns take their neighbours'
// slope for their normal, so the sun or the moon glints off single cells as the waves run. A little see-through,
// glossy, lit like the voxels (GameLit.hlsl) plus a tight glint of the main light.
Shader "Game/VoxelWater"
{
    Properties
    {
        _Shallow ("Shallow (alpha: opacity)", Color) = (0.1, 0.2, 0.21, 0.88)
        _Deep ("Deep (alpha: opacity)", Color) = (0.03, 0.07, 0.09, 0.97)
        _FoamColor ("Foam / Drops", Color) = (0.78, 0.84, 0.86, 0.92)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.93
        _DeepAt ("Fully deep at (m)", Float) = 0.35
        _SlopeBoost ("Slope boost of the glints", Float) = 1.5
        _GlintSharpness ("Glint sharpness", Float) = 300
        _GlintStrength ("Glint strength", Float) = 3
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

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half3 normalWS = normalize(input.normalWS);
                float2 uv = (input.centreWS.xz - _WaterRect.xy) * _WaterRect.zw;
                float4 c = Cell(uv);

                half foam;
                half deep;
                half3 albedo;
                half alpha;
                if (_DropMode > 0.5)
                {
                    // A drop: light, foamy water.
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
                s.smoothness = lerp(_Smoothness, 0.45, foam);

                // The sun's or the moon's glint: tight and bright, off the open water only.
                Light main = GetMainLight();
                half3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half3 hv = SafeNormalize(main.direction + v);
                s.emission = main.color * (pow(saturate(dot(normalWS, hv)), _GlintSharpness) * _GlintStrength * (1.0 - foam));

                half4 color = GameLitFragment(s, input.positionCS, input.fogFactor);
                // Water seen at a glance reflects more and hides the bottom.
                half fresnel = GamePow5(1.0 - saturate(dot(normalWS, v)));
                color.a = saturate(alpha + fresnel * 0.4);
                return color;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
