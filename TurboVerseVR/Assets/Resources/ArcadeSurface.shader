Shader "TurboVerse/ArcadeSurface"
{
    Properties
    {
        [MainTexture] _BaseMap("Texture", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        _Lit("Lighting", Float) = 1
        _Gloss("Gloss", Float) = 0
        _Fog("Distance fog", Float) = 1
        _AlphaMask("Use texture alpha only", Float) = 0
        _DetailMap("Detail", 2D) = "white" {}
        _DetailBlend("Detail strength", Float) = 0
        _DetailGray("Detail grayscale", Float) = 0
        _DetailGain("Detail gain", Float) = 1.65
        _NormalMap("Surface normal", 2D) = "bump" {}
        _EmissionMap("Emission", 2D) = "black" {}
        _EmissionColor("Emission tint", Color) = (0,0,0,0)
        _Rim("Rim light", Float) = 0
        _SkyMode("Sky gradient", Float) = 0
        _SkyTop("Sky top", Color) = (.08,.18,.35,1)
        _SkyBottom("Sky horizon", Color) = (.4,.6,.8,1)
        _Cull("Cull", Float) = 2
        _ZWrite("Depth write", Float) = 1
        _SrcBlend("Source", Float) = 1
        _DstBlend("Destination", Float) = 0
        _TVGateSide("World gate side",Float)=0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull [_Cull]
            ZWrite [_ZWrite]
            Blend [_SrcBlend] [_DstBlend]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_DetailMap);
            SAMPLER(sampler_DetailMap);
            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);
            TEXTURE2D(_EmissionMap);
            SAMPLER(sampler_EmissionMap);
            half4 _RLKeyColor;
            half _TVUltra,_TVDetail;
            float4 _TVGate,_TVGateColor;
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor, _EmissionColor, _SkyTop, _SkyBottom;
                half _Lit, _Gloss, _Fog, _AlphaMask, _DetailBlend, _DetailGray, _DetailGain, _Rim, _SkyMode, _TVGateSide;
            CBUFFER_END
            struct Attributes
            {
                float3 position : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                half2 fogSpec : TEXCOORD1;
                half rim : TEXCOORD2;
                float worldZ : TEXCOORD3;
                half3 normal : TEXCOORD4;
                half3 view : TEXCOORD5;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = TransformObjectToWorld(v.position);
                o.position = TransformWorldToHClip(p);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                half3 n = SafeNormalize(TransformObjectToWorldNormal(v.normal, false));
                half3 light = normalize(half3(-0.45, 0.85, -0.38));
                half3 view = GetWorldSpaceNormalizeViewDir(p);
                half shine = pow(saturate(dot(n, normalize(light + view))), 22.0h);
                o.color = v.color * _BaseColor;
                o.color.rgb *= lerp(1.0h, 0.48h + 0.68h * saturate(dot(n, light)), _Lit);
                o.color.rgb *= lerp(1.0h, _RLKeyColor.rgb, saturate(dot(_RLKeyColor.rgb,1.0h)));
                o.fogSpec = half2(ComputeFogFactor(o.position.z), shine * _Gloss);
                o.rim = pow(1-saturate(dot(n,view)),3)*_Rim;
                o.worldZ=p.z;
                o.normal=n;
                o.view=view;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                if(_TVGate.y>0 && _TVGateSide>0)
                    clip(_TVGateSide<1.5 ? _TVGate.x-i.worldZ : i.worldZ-_TVGate.x);
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * i.color;
                c.rgb = lerp(c.rgb, i.color.rgb, _AlphaMask);
                half3 detail = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, i.uv*3).rgb;
                detail=lerp(detail,dot(detail,half3(.299h,.587h,.114h)),_DetailGray);
                c.rgb*=lerp(1.0h,detail*_DetailGain,_DetailBlend);
                half3 bump=UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap,sampler_NormalMap,i.uv*3));
                half3 normal=SafeNormalize(i.normal+half3(bump.x*.24h,bump.z*.08h,bump.y*.24h)*_TVUltra);
                half3 light=normalize(half3(-.45h,.85h,-.38h));
                half spec=pow(saturate(dot(reflect(-SafeNormalize(i.view),normal),light)),36);
                c.rgb*=1+_TVUltra*.08h*(saturate(dot(normal,light))-.5h);
                c.rgb+=spec*_TVUltra*_Lit*half3(.16h,.2h,.25h);
                c.rgb+=SAMPLE_TEXTURE2D(_EmissionMap,sampler_EmissionMap,i.uv*3).rgb*_EmissionColor.rgb;
                c.rgb+=i.rim*half3(.28h,.55h,.8h);
                if(_SkyMode>0)
                {
                    half3 sky=lerp(_SkyBottom.rgb,_SkyTop.rgb,smoothstep(.35h,.95h,i.uv.y));
                    sky+=max(0,c.r-.58h)*.34h;
                    c.rgb=sky;
                }
                c.rgb += i.fogSpec.y;
                c.rgb = lerp(c.rgb, MixFog(c.rgb, i.fogSpec.x), _Fog);
                if(_TVGate.y>0 && _TVGateSide>1.5)
                    c.rgb=lerp(c.rgb,_TVGateColor.rgb,_TVGate.z*smoothstep(_TVGate.x,_TVGate.x+14,i.worldZ));
                return c;
            }
            ENDHLSL
        }
    }
}
