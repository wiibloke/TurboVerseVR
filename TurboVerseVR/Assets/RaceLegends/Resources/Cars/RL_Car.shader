Shader "TurboVerse/Car"
{
    // Shades the Blender-built GT from the zone code baked in vertex alpha
    // (see Tools/Blender/turboverse_gt.py): paint, accent, glow, lamps, glass, metal, satin, rubber.
    Properties
    {
        _Paint("Paint",Color)=(.04,.3,.95,1)
        _Accent("Accent",Color)=(1,.35,.07,1)
        _Glow("Glow",Color)=(.2,.9,1,1)
        _Stripe("Stripe",Color)=(1,1,1,1)
        _StripeWidth("Stripe width",Float)=0
        _Sky("Sky reflection",Color)=(.42,.62,.95,1)
        _Horizon("Horizon reflection",Color)=(.9,.95,1,1)
        _Ground("Ground reflection",Color)=(.07,.08,.1,1)
        _Streak("Passing reflections",Color)=(1,1,1,1)
        _Sun("Key light",Color)=(1,.93,.8,1)
        _FogTint("Haze",Color)=(.62,.8,.99,1)
        _Brake("Brake lamps",Float)=0
        _Flash("Hit flash",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Paint,_Accent,_Glow,_Stripe,_Sky,_Horizon,_Ground,_Streak,_Sun,_FogTint;
                half _StripeWidth,_Brake,_Flash;
            CBUFFER_END
            float _TVCarScroll;
            struct Input
            {
                float3 pos : POSITION;
                float3 normal : NORMAL;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output
            {
                float4 pos : SV_POSITION;
                half4 base : COLOR;
                half3 normal : TEXCOORD0;
                float3 view : TEXCOORD1;
                float3 local : TEXCOORD2;
                half4 extra : TEXCOORD3;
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
                o.normal=TransformObjectToWorldNormal(v.normal,true);
                o.local=v.pos;
                o.base=half4(SRGBToLinear(v.color.rgb),v.color.a*255);
                o.extra=half4(v.normal.y,saturate((length(o.view)-52)/225),0,0);
                return o;
            }
            half3 Environment(half3 r)
            {
                half up=r.y;
                half3 sky=lerp(_Horizon.rgb,_Sky.rgb,saturate(up*1.7));
                half3 ground=lerp(_Ground.rgb,_Horizon.rgb*.3,saturate(1+up*5));
                half3 c=lerp(ground,sky,smoothstep(-.035,.025,up));
                c+=_Horizon.rgb*.3*exp(-abs(up-.015)*55);
                half ridge=.07+.045*sin(r.z*17+r.x*11)+.03*sin(r.z*41);
                half skyline=smoothstep(.005,.025,up)*(1-smoothstep(ridge,ridge+.03,up));
                c=lerp(c,_Ground.rgb*1.6,skyline*.85);
                half lane=frac(r.z*1.35-_TVCarScroll);
                half band=smoothstep(0,.035,lane)*(1-smoothstep(.07,.14,lane));
                half side=saturate(abs(r.x)*1.4-.15)*smoothstep(-.12,.02,up)*(1-smoothstep(.16,.36,up));
                return c+_Streak.rgb*band*side*.55;
            }
            half4 Frag(Output i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 n=SafeNormalize(i.normal);
                half3 v=SafeNormalize(i.view);
                half3 r=reflect(-v,n);
                half3 l=half3(-.5,.78,-.37);
                half ndl=saturate(dot(n,l));
                half ndv=saturate(dot(n,v));
                half fres=pow(1-ndv,5);
                half3 amb=lerp(_Ground.rgb*1.5+.05,_Sky.rgb*1.05,n.y*.5+.5);
                half3 env=Environment(r);
                half rl=saturate(dot(r,l));
                half occlusion=lerp(.42,1,smoothstep(.12,.5,i.local.y));
                half zone=i.base.a;
                half3 base=i.base.rgb;
                half3 c;
                if(zone>205)
                {
                    half stripe=0;
                    if(zone>237&&_StripeWidth>0)
                    {
                        half d=abs(abs(i.local.x)-.17);
                        half aa=fwidth(d)+.002;
                        stripe=(1-smoothstep(_StripeWidth-aa,_StripeWidth+aa,d))*smoothstep(.2,.45,i.extra.x);
                    }
                    base=zone>237?lerp(_Paint.rgb,_Stripe.rgb,stripe):_Accent.rgb;
                    half coat=.045+.955*fres;
                    c=base*(amb*.5+ndl*_Sun.rgb*.82)*occlusion;
                    c+=base*pow(rl,14)*.4;
                    c=lerp(c,env,coat*.82*occlusion);
                    c+=_Sun.rgb*(pow(rl,260)*3+pow(rl,48)*.18);
                }
                else if(zone>175)
                    c=_Glow.rgb*1.9;
                else if(zone>145)
                {
                    half red=step(base.g*6,base.r);
                    c=base*(2.1+red*_Brake*2.4);
                }
                else if(zone>115)
                    c=base+env*(.1+.88*fres)+_Sun.rgb*pow(rl,300)*3;
                else if(zone>80)
                    c=base*(env*1.05+ndl*.25)*occlusion+_Sun.rgb*pow(rl,70)*.7;
                else if(zone>40)
                    c=(base*(amb*.7+ndl*.55)+env*(.03+.32*fres))*occlusion+_Sun.rgb*pow(rl,36)*.08;
                else
                    c=base*(amb*.6+ndl*.45)*occlusion+env*fres*.06;
                c=lerp(c,half3(1.5,1.55,1.6),_Flash*.72);
                return half4(lerp(c,_FogTint.rgb,i.extra.y),1);
            }
            ENDHLSL
        }
    }
}
