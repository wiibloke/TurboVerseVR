Shader "TurboVerse/OpenRoad"
{
    Properties
    {
        [MainTexture] _BaseMap("Artwork",2D)="white"{}
        _Grain("Surface",2D)="white"{}
        _Normal("Normal",2D)="bump"{}
        _Lights("Deck lights",2D)="black"{}
        _Orbit("Orbital palette",Float)=0
        _FogTint("Haze",Color)=(.4,.6,.9,1)
        _Tint("Panorama tint",Color)=(1,1,1,1)
        _TVGateSide("World gate side",Float)=0
        _RoadWet("Wet surface",Float)=0
        _SrcBlend("Source",Float)=1
        _DstBlend("Destination",Float)=0
        _ZWrite("Depth write",Float)=1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            ZWrite [_ZWrite]
            Blend [_SrcBlend] [_DstBlend]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ TRACK CANOPY PAINT SKY CITY FLURRY
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Grain); SAMPLER(sampler_Grain);
            TEXTURE2D(_Normal); SAMPLER(sampler_Normal);
            TEXTURE2D(_Lights); SAMPLER(sampler_Lights);
            float4 _TVGate,_TVGateColor;
            half _TVUltra,_TVDetail;
            CBUFFER_START(UnityPerMaterial)
                half4 _FogTint,_Tint;
                half _Orbit,_TVGateSide,_RoadWet;
            CBUFFER_END
            struct Input
            {
                float3 pos : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 tint : COLOR;
                half3 normal : TEXCOORD1;
                half3 view : TEXCOORD2;
                float worldZ : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Output Vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p=TransformObjectToWorld(v.pos);
                #if defined(FLURRY)
                    float drop=frac((p.y-_Time.y*1.4)/14);
                    p.y=drop*14;
                    p.x+=sin(_Time.y+v.pos.z)*.65;
                    p.xy+=v.uv*.032*smoothstep(3,12,length(GetWorldSpaceViewDir(p)));
                #endif
                o.pos=TransformWorldToHClip(p);
                o.uv=v.uv;
                #if defined(CITY)
                    o.uv=float2((v.pos.x+v.pos.z)*.235,v.pos.y*.066);
                #endif
                o.view=GetWorldSpaceViewDir(p);
                o.normal=TransformObjectToWorldNormal(v.normal,false);
                o.worldZ=p.z;
                o.tint=half4(SRGBToLinear(v.color.rgb),saturate((length(o.view)-52)/225));
                return o;
            }
            half GateVeil(float z)
            {
                return _TVGate.y>0 && _TVGateSide>1.5 ? _TVGate.z*smoothstep(_TVGate.x,_TVGate.x+14,z) : 0;
            }
            half4 Frag(Output i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                #if !defined(SKY)
                    if(_TVGate.y>0 && _TVGateSide>0)
                        clip(_TVGateSide<1.5 ? _TVGate.x-i.worldZ : i.worldZ-_TVGate.x);
                #endif
                #if defined(PAINT)
                    half3 n=SafeNormalize(i.normal);
                    half3 view=SafeNormalize(i.view);
                    half3 r=reflect(-view,n);
                    half3 c=i.tint.rgb;
                    half light=saturate(dot(n,half3(-.55,.78,-.3)));
                    half rim=1-saturate(dot(n,view));
                    half band=smoothstep(.14,.28,r.y)*(1-smoothstep(.33,.49,r.y));
                    half3 sheen=lerp(half3(.46,.75,1),half3(.68,.17,1),_Orbit);
                    c=c*(.33+light*.98)+sheen*(band*.25+rim*rim*.21);
                    c+=pow(saturate(dot(r,half3(-.48,.8,-.36))),48)*.8;
                    c+=i.tint.rgb*step(.88,max(i.tint.r,i.tint.g))*.65;
                #else
                    half4 tex=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);
                    #if defined(SKY)
                        half alpha=1;
                        if(_TVGate.y>0 && _TVGateSide>1.5)
                            alpha=smoothstep(_TVGate.x-70,_TVGate.x+90,i.worldZ);
                        if(_Orbit>.5)
                        {
                            half3 ridge=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,i.uv).rgb;
                            half3 themed=lerp(ridge,ridge*_Tint.rgb,.7);
                            half mountain=smoothstep(.22,.38,i.uv.y)*(1-smoothstep(.62,.74,i.uv.y));
                            tex.rgb=lerp(tex.rgb,themed,mountain*.92);
                        }
                        return half4(lerp(tex.rgb*i.tint.rgb*(_Orbit>.5?1:_Tint.rgb),_TVGateColor.rgb,GateVeil(i.worldZ)*.48),alpha);
                    #endif
                    half3 c=tex.rgb*i.tint.rgb;
                    #if defined(CITY)
                        half3 neon=i.tint.rgb;
                        c=lerp(tex.rgb*1.45,neon*1.45,step(.19,max(neon.g,neon.r)));
                        if(neon.b<.06)c=half3(.016,.026,.086)*(.8+tex.b);
                        c*=.72+.28*saturate(i.normal.y+.4);
                    #elif defined(CANOPY)
                        c*= _Tint.rgb;
                        clip(tex.a-.42);
                    #elif defined(TRACK)
                        float2 uv=i.uv*float2(4,3);
                        half3 grain=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,uv).rgb;
                        half2 bump=UnpackNormal(SAMPLE_TEXTURE2D(_Normal,sampler_Normal,uv)).xy;
                        half3 v=SafeNormalize(i.view);
                        half3 n=SafeNormalize(i.normal+half3(bump.x*.5h,0,bump.y*.5h));
                        half fresnel=1-saturate(v.y+bump.y*.26);
                        half edge=abs(i.uv.x-.5)*2;
                        half streak=saturate(1-abs(edge-.79+bump.x*.14)*5);
                        c*=.82+grain*3.2;
                        half3 key=normalize(half3(-.45h,.85h,-.38h));
                        half spec=pow(saturate(dot(reflect(-v,n),key)),lerp(36,70,_RoadWet));
                        c+=spec*(.035h+_RoadWet*.18h+_TVUltra*.08h)*half3(.8h,.9h,1);
                        c+=fresnel*fresnel*lerp(half3(.075,.12,.21),half3(.025,.03,.1),_Orbit);
                        c+=streak*streak*lerp(half3(.04,.06,.09),half3(.14,.02,.28),_Orbit)*(1+_TVUltra*.3h);
                        if(_Orbit>.5)
                            c+=SAMPLE_TEXTURE2D(_Lights,sampler_Lights,i.uv).rgb*(.18h+_TVUltra*.12h);
                    #endif
                #endif
                c=lerp(c,_FogTint.rgb,i.tint.a);
                return half4(lerp(c,_TVGateColor.rgb,GateVeil(i.worldZ)),1);
            }
            ENDHLSL
        }
    }
}
