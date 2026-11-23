// Voxel water (VoxelWater): the pond's surface and its spray drops (instanced). The surface is one static mesh made once,
// a top and four sides for every cell of the basin, all at the level; the vertex shader lifts it from the cells' texture
// (_WaterTex: x top over the level, y foam, z depth, w 1 + scum for water, 0 dry) and the ground's (_FloorTex): a dry cell,
// or a side with nothing lower beside it, folds to nothing. The flat tops take their neighbours' slope for their normal.
// Boggy mud (the user: not see-through, no glinting): opaque thick brown-green muck, only a faint dull sheen, patches of
// green scum the simulation drifts; lit like the voxels.
Shader "Game/VoxelWater"
{
    Properties
    {
        _Shallow ("Shallow", Color) = (0.25, 0.2, 0.11, 1)
        _Deep ("Deep", Color) = (0.17, 0.16, 0.08, 1)
        _FoamColor ("Foam / Drops", Color) = (0.36, 0.3, 0.19, 1)
        _Scum ("Scum (green bog skin)", Color) = (0.21, 0.25, 0.08, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.42
        _DeepAt ("Fully deep at (m)", Float) = 0.9
        _SlopeBoost ("Slope boost of the glints", Float) = 1.5
        _GlintSharpness ("Glint sharpness", Float) = 40
        _GlintStrength ("Glint strength", Float) = 0.08
        _DropMode ("Drops (1) or surface (0)", Float) = 0
        [NoScaleOffset] _WaterTex ("Water cells", 2D) = "black" {}
        [NoScaleOffset] _FloorTex ("Ground under the cells", 2D) = "black" {}
        _WaterRect ("Rect: x0 z0 1/sx 1/sz", Vector) = (0, 0, 1, 1)
        _WaterTexel ("1/nx 1/nz cell level", Vector) = (1, 1, 0.1, 0)
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    CBUFFER_START(UnityPerMaterial)
        half4 _Shallow;
        half4 _Deep;
        half4 _FoamColor;
        half4 _Scum;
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
    TEXTURE2D(_FloorTex);
    SAMPLER(sampler_FloorTex);

    struct Attributes
    {
        float4 positionOS : POSITION;
        float3 normalOS : NORMAL;
        float2 cellXZ : TEXCOORD0;
        UNITY_VERTEX_INPUT_INSTANCE_ID
    };

    float4 WaterCell(float2 uv)
    {
        return SAMPLE_TEXTURE2D_LOD(_WaterTex, sampler_WaterTex, uv, 0);
    }

    float WaterFloor(float2 uv)
    {
        return SAMPLE_TEXTURE2D_LOD(_FloorTex, sampler_FloorTex, uv, 0).r;
    }

    // Where a vertex goes (world). A drop is an instanced cube; the surface's vertices stand at their cell's x and z with
    // their role in y (0 a top's corner, 1 a side's top edge, 2 a side's bottom edge) and are lifted to the water's heights.
    float3 WaterPositionWS(Attributes input)
    {
        if (_DropMode > 0.5)
            return TransformObjectToWorld(input.positionOS.xyz);

        float2 uv = (input.cellXZ - _WaterRect.xy) * _WaterRect.zw;
        float4 c = WaterCell(uv);
        float level = _WaterTexel.w;
        float3 p = input.positionOS.xyz;
        if (c.w < 0.5)
            return float3(input.cellXZ.x, level - 100.0, input.cellXZ.y); // dry: the whole cell folds to one point
        if (p.y < 0.5)
            return float3(p.x, level + c.x, p.z);

        // A side: from this cell's top down to the lower neighbour's top, or the ground of a dry one; nothing lower: folds.
        float2 nuv = uv + input.normalOS.xz * _WaterTexel.xy;
        float floorHere = WaterFloor(uv);
        float bottom;
        if (any(nuv < 0.0) || any(nuv > 1.0))
            bottom = floorHere;
        else
        {
            float4 n = WaterCell(nuv);
            bottom = n.w > 0.5 ? n.x : max(WaterFloor(nuv), floorHere);
        }
        bottom = min(bottom, c.x);
        return float3(p.x, level + (p.y < 1.5 ? c.x : bottom), p.z);
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" "RenderPipeline" = "UniversalPipeline" }

        // Depth for the depth prepass (SSAO): the muck is opaque, the ground under it is hidden.
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            float4 DepthVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformWorldToHClip(WaterPositionWS(input));
            }

            half DepthFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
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
                float3 positionWS = WaterPositionWS(input);
                o.positionWS = positionWS;
                o.positionCS = TransformWorldToHClip(positionWS);
                // The surface mesh is in world space already (drawn with the identity); a drop is its own cell.
                o.normalWS = _DropMode > 0.5 ? TransformObjectToWorldNormal(input.normalOS) : input.normalOS;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                o.centreWS = _DropMode > 0.5 ? TransformObjectToWorld(float3(0, 0, 0)) : float3(input.cellXZ.x, 0, input.cellXZ.y);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half3 normalWS = normalize(input.normalWS);
                float2 uv = (input.centreWS.xz - _WaterRect.xy) * _WaterRect.zw;
                float4 c = WaterCell(uv);

                half foam;
                half deep;
                half scum = 0;
                half3 albedo;
                if (_DropMode > 0.5)
                {
                    // A drop: the same muck.
                    foam = 1;
                    deep = 0;
                    albedo = _FoamColor.rgb;
                }
                else
                {
                    foam = saturate(c.y);
                    deep = saturate(c.z / _DeepAt);
                    half4 water = lerp(_Shallow, _Deep, deep);
                    // Scum: the simulation carries it (w = 1 + scum), it drifts and mixes as the water is stirred.
                    scum = smoothstep(0.15, 0.75, saturate(c.w - 1.0)) * (1.0 - foam);
                    water.rgb = lerp(water.rgb, _Scum.rgb, scum);
                    albedo = lerp(water.rgb, _FoamColor.rgb, foam);

                    // A top takes the slope of the water round it.
                    if (normalWS.y > 0.5)
                    {
                        float2 t = _WaterTexel.xy * 2.0; // two cells each way: the light rolls with the waves, not per cell
                        float h = c.x;
                        float4 l = WaterCell(uv - float2(t.x, 0));
                        float4 r = WaterCell(uv + float2(t.x, 0));
                        float4 d = WaterCell(uv - float2(0, t.y));
                        float4 u = WaterCell(uv + float2(0, t.y));
                        float hl = l.w > 0.5 ? l.x : h;
                        float hr = r.w > 0.5 ? r.x : h;
                        float hd = d.w > 0.5 ? d.x : h;
                        float hu = u.w > 0.5 ? u.x : h;
                        normalWS = normalize(float3((hl - hr) * _SlopeBoost, 4.0 * _WaterTexel.z, (hd - hu) * _SlopeBoost));
                    }
                    else
                    {
                        // The sides of a step: darker, lit nearly as the tops.
                        albedo *= 0.75;
                        normalWS = normalize(lerp(normalWS, half3(0, 1, 0), 0.75));
                    }
                }

                GameSurface s = GameSurfaceDefault(input.positionWS, normalWS);
                s.albedo = albedo;
                s.metallic = 0;
                // Wet muck has a faint dull sheen; scum and froth none.
                s.smoothness = lerp(lerp(_Smoothness, 0.2, scum), 0.25, foam);

                Light main = GetMainLight();
                half3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half3 hv = SafeNormalize(main.direction + v);
                s.emission = main.color * (pow(saturate(dot(normalWS, hv)), _GlintSharpness) * _GlintStrength * (1.0 - foam) * (1.0 - scum));

                half4 color = GameLitFragment(s, input.positionCS, input.fogFactor);
                color.a = 1; // opaque muck
                return color;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
