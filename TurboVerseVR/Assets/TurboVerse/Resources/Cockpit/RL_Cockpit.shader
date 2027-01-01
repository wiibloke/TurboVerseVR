Shader "TurboVerse/Cockpit"
{
    // One material for the whole cabin (see Tools/Blender/turboverse_cockpit.py). Corner colours carry
    // R occlusion, G zone index / 15 and B light spilled from the cyan strips, so no realtime lights are needed.
    Properties
    {
        [NoScaleOffset] _Surface("Leather, carbon, brushed",2D)="gray"{}
        _Leather("Leather",Color)=(.075,.08,.09,1)
        _Suede("Suede",Color)=(.045,.047,.053,1)
        _Carbon("Carbon",Color)=(.05,.055,.065,1)
        _Metal("Metal",Color)=(.62,.65,.69,1)
        _Gunmetal("Gunmetal",Color)=(.17,.19,.22,1)
        _Paint("Paint",Color)=(.04,.3,.95,1)
        _Stripe("Stripe",Color)=(.95,.97,1,1)
        _Neon("Strip light",Color)=(.2,.9,1,1)
        _Amber("Highlights",Color)=(1,.75,.1,1)
        _NeonPower("Strip brightness",Float)=1
        _Spill("Strip spill",Float)=.3
        _Sky("Sky light",Color)=(.55,.68,.9,1)
        _Horizon("Horizon",Color)=(.9,.95,1,1)
        _Sun("Sun",Color)=(1,.93,.82,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry-10" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Surface); SAMPLER(sampler_Surface);
            CBUFFER_START(UnityPerMaterial)
                half4 _Leather,_Suede,_Carbon,_Metal,_Gunmetal,_Paint,_Stripe,_Neon,_Amber,_Sky,_Horizon,_Sun;
                half _NeonPower,_Spill;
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
                half3 bake : COLOR;
                half3 normal : TEXCOORD0;
                float3 view : TEXCOORD1;
                float2 uv : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Output Vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p=TransformObjectToWorld(v.pos);
                o.pos=TransformWorldToHClip(p);
                o.view=GetWorldSpaceViewDir(p);
                o.normal=TransformObjectToWorldNormal(v.normal);
                o.bake=half3(v.color.r,v.color.g*15,v.color.b);
                o.uv=v.uv;
                return o;
            }
            // What a glossy part sees: windscreen sky above a bright horizon, dark cabin below.
            half3 Surroundings(half3 r,half blur)
            {
                half edge=lerp(.03,.42,blur);
                half3 sky=lerp(_Horizon.rgb,_Sky.rgb,saturate(r.y*1.5));
                half3 c=lerp(half3(.018,.02,.026),sky,smoothstep(-edge,edge,r.y-.04));
                return c*lerp(1,smoothstep(-.9,.5,r.z),.65);
            }
            half4 Frag(Output i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                int zone=(int)round(i.bake.g);
                if(zone==4)return half4(_Neon.rgb*_NeonPower,1);
                half3 n=normalize(i.normal);
                half3 v=normalize(i.view);
                if(zone==13)
                {
                    half up=reflect(-v,n).y;
                    half3 road=lerp(half3(.20,.22,.25),half3(.09,.10,.12),saturate(-up*3));
                    return half4(lerp(road,lerp(_Horizon.rgb*.8,_Sky.rgb*.6,saturate(up*2.5)),smoothstep(-.012,.012,up))*(.35+.65*i.bake.r),1);
                }
                half3 base;half gloss=.15,coat=.03,metal=0;
                half3 surface=SAMPLE_TEXTURE2D(_Surface,sampler_Surface,i.uv*(zone==1?28:zone==2||zone==3?9:34)).rgb;
                if(zone==0){base=_Leather.rgb*(.86+surface.r*.28);gloss=.36;coat=.045;}
                else if(zone==10){base=_Suede.rgb*(.9+surface.r*.2);gloss=0;coat=.012;}
                else if(zone==1){base=_Carbon.rgb*(.35+surface.g*1.5);gloss=.9;coat=.055;}
                else if(zone==2){base=_Metal.rgb*(.84+surface.b*.32);gloss=.62;metal=1;}
                else if(zone==3){base=_Gunmetal.rgb*(.84+surface.b*.32);gloss=.5;metal=.8;}
                else if(zone==5)return half4(_Amber.rgb*(.72+.28*saturate(n.y*.5+.5)),1);
                else if(zone==6){base=half3(.006,.010,.016);gloss=.96;coat=.045;}
                else if(zone==7){base=half3(.8,.84,.88);gloss=.4;}
                else if(zone==8){base=_Paint.rgb;gloss=.95;coat=.06;}
                else if(zone==11){base=_Stripe.rgb;gloss=.95;coat=.06;}
                else if(zone==12)return half4(half3(.95,.06,.05)*(.7+.3*saturate(n.y*.5+.5)),1);
                else {base=half3(.010,.011,.013);gloss=.1;coat=.01;}
                half ao=i.bake.r*i.bake.r;
                half ndv=saturate(dot(n,v));
                half3 l=normalize(half3(-.32,.80,.42));
                half3 r=reflect(-v,n);
                half3 ambient=lerp(half3(.16,.17,.20),_Sky.rgb*.95+.1,n.y*.5+.5)*lerp(.72,1,saturate(n.z*.5+.6));
                // A soft fill from behind the driver keeps the surfaces facing them readable.
                half3 light=ambient+_Sun.rgb*(saturate(dot(n,l))*.85+saturate(dot(n,half3(.12,.35,-.93)))*.34);
                half3 c=base*light*(1-metal*.72)*ao;
                half fresnel=coat+(1-coat)*pow(1-ndv,5)*(zone==8||zone==11?.3:.25+gloss*.55);
                half3 env=Surroundings(r,1-gloss);
                c+=env*lerp(fresnel.xxx,base*1.05,metal)*lerp(.35,1,ao)*(zone==10?0:1);
                half s=saturate(dot(r,l));
                c+=_Sun.rgb*lerp(1,base,metal)*pow(s,lerp(6,160,gloss*gloss))*gloss*gloss*(metal>0?.75:.55)*ao;
                c+=(base*2.2+.035)*_Neon.rgb*(i.bake.b*_Spill*_NeonPower);
                return half4(c,1);
            }
            ENDHLSL
        }
    }
}
