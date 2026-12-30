using System.Collections.Generic;
using UnityEngine;

namespace TurboVerse
{
    /// <summary>Shared cast-concrete surface and ceiling jet fans for the road tunnels and the Tunnel Breaker bore.</summary>
    internal static class TunnelKit
    {
        /// <summary>One texture tile covers this many metres of wall.</summary>
        public const float Tile=4;
        public static readonly Color Concrete=ArcadeArt.ColorFrom("#A9B0B6"),Plinth=ArcadeArt.ColorFrom("#5C6670");
        private static Texture2D texture;
        private static Mesh housing,blades;

        public static Texture2D ConcreteTexture()
        {
            if(texture!=null)return texture;
            const int size=512;
            texture=new Texture2D(size,size,TextureFormat.RGBA32,true){name="Cast concrete",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=4};
            var pixels=new Color[size*size];
            for(var y=0;y<size;y++)
            for(var x=0;x<size;x++)
            {
                // Tileable aggregate: wrapped noise octaves plus fine speckle.
                float Wrap(float s,float ox,float oy)
                {
                    var u=x/(float)size;var v=y/(float)size;
                    var a=Mathf.PerlinNoise(ox+u*s,oy+v*s);var b=Mathf.PerlinNoise(ox+(u-1)*s,oy+v*s);
                    var c=Mathf.PerlinNoise(ox+u*s,oy+(v-1)*s);var d=Mathf.PerlinNoise(ox+(u-1)*s,oy+(v-1)*s);
                    return Mathf.Lerp(Mathf.Lerp(a,b,u),Mathf.Lerp(c,d,u),v);
                }
                var cloud=Wrap(4,3.1f,7.7f)*.55f+Wrap(12,11.3f,2.9f)*.3f+Wrap(40,5.5f,17.2f)*.15f;
                var speck=Mathf.Repeat(Mathf.Sin(x*12.9898f+y*78.233f)*43758.5453f,1);
                var tone=.8f+(cloud-.5f)*.34f+(speck>.93f?-.1f:speck<.04f?.06f:0);
                // Formwork: a horizontal pour joint every 2 m, a board seam every 1 m and tie holes.
                var row=y%256;var column=x%256;
                if(row<3)tone-=.24f;else if(row<5)tone+=.05f;
                if(column<2&&row>=5)tone-=.12f;
                var hx=x%128-64;var hy=y%128-68;
                if(hx*hx+hy*hy<10)tone-=.32f;else if(hx*hx+hy*hy<18)tone-=.08f;
                // Water staining running down from each pour joint.
                var drip=Mathf.PerlinNoise(x*.21f,0)*Mathf.Clamp01(1-(row-5)/70f);
                if(row>=5)tone-=drip*.16f;
                tone=Mathf.Clamp(tone,.25f,1);
                pixels[y*size+x]=new Color(tone,tone*1.01f,tone*1.03f,1);
            }
            texture.SetPixels(pixels);texture.Apply(true);
            return texture;
        }

        public static Material ConcreteMaterial()
        {
            var material=ArcadeArt.Material(Color.white);
            material.mainTexture=ConcreteTexture();
            material.SetFloat("_Cull",0);
            return material;
        }

        /// <summary>Arch profile across a tunnel: vertical walls to <paramref name="spring"/>, then an elliptical vault to <paramref name="crown"/>.</summary>
        public static List<(float across,float up,float arc)> Profile(float half,float spring,float crown,int steps)
        {
            var list=new List<(float,float,float)>();
            var arc=0f;var last=new Vector2(-half,0);
            void Add(Vector2 p){arc+=Vector2.Distance(last,p);last=p;list.Add((p.x,p.y,arc));}
            list.Add((-half,0,0));
            Add(new Vector2(-half,1));Add(new Vector2(-half,spring));
            for(var i=1;i<steps;i++){var t=Mathf.PI*(1-i/(float)steps);Add(new Vector2(Mathf.Cos(t)*half,spring+Mathf.Sin(t)*(crown-spring)));}
            Add(new Vector2(half,spring));Add(new Vector2(half,1));Add(new Vector2(half,0));
            return list;
        }

        /// <summary>Hangs a jet fan with its axis along local forward. Returns the blade hub so callers can spin it.</summary>
        public static Transform Fan(Transform parent,Material metal,Vector3 position,Quaternion rotation,float scale=1)
        {
            Build();
            var fan=new GameObject("Jet fan").transform;
            fan.SetParent(parent,false);fan.localPosition=position;fan.localRotation=rotation;fan.localScale=Vector3.one*scale;
            ArcadeMesh.Attach(fan,"Fan housing",housing,metal);
            var hub=new GameObject("Fan blades").transform;hub.SetParent(fan,false);
            ArcadeMesh.Attach(hub,"Blades",blades,metal);
            return hub;
        }

        public static void Spin(List<Transform> hubs,float time)
        {
            var angle=Quaternion.Euler(0,0,time*720%360);
            foreach(var hub in hubs)if(hub!=null)hub.localRotation=angle;
        }

        private static void Build()
        {
            if(housing!=null)return;
            const float radius=.58f,length=2.8f;const int sides=20;
            var shell=new ArcadeMesh();
            var steel=ArcadeArt.ColorFrom("#B9C2CB");var dark=ArcadeArt.ColorFrom("#141B24");var band=ArcadeArt.ColorFrom("#E3A21A");
            Vector3 Ring(float angle,float r,float z)=>new Vector3(Mathf.Cos(angle)*r,Mathf.Sin(angle)*r,z);
            for(var i=0;i<sides;i++)
            {
                var a=i*Mathf.PI*2/sides;var b=(i+1)*Mathf.PI*2/sides;
                // Outer casing with flared silencer lips and a safety band.
                shell.Panel(Ring(a,radius,-length*.5f),Ring(b,radius,-length*.5f),Ring(b,radius,length*.5f),Ring(a,radius,length*.5f),steel);
                shell.Panel(Ring(a,radius*1.04f,-.15f),Ring(b,radius*1.04f,-.15f),Ring(b,radius*1.04f,.15f),Ring(a,radius*1.04f,.15f),band);
                for(var end=-1;end<=1;end+=2)
                {
                    var z=end*length*.5f;
                    shell.Panel(Ring(a,radius,z),Ring(b,radius,z),Ring(b,radius*1.12f,z+end*.12f),Ring(a,radius*1.12f,z+end*.12f),steel);
                    shell.Panel(Ring(a,radius*.97f,z-end*.6f),Ring(b,radius*.97f,z-end*.6f),Ring(b,radius,z),Ring(a,radius,z),dark);
                    shell.Panel(Ring(a,radius*.97f,z-end*.6f),Ring(b,radius*.97f,z-end*.6f),Ring(b,.12f,z-end*.6f),Ring(a,.12f,z-end*.6f),dark);
                }
            }
            // Two hanger brackets up to the soffit.
            for(var end=-1;end<=1;end+=2)shell.Box(dark,new Vector3(0,radius+.35f,end*.8f),new Vector3(.1f,.75f,.12f));
            housing=shell.Bake("Jet fan housing");
            var rotor=new ArcadeMesh();
            for(var end=-1;end<=1;end+=2)
            {
                var z=end*(length*.5f-.45f);
                for(var k=0;k<6;k++)
                {
                    var a=k*Mathf.PI/3;var b=a+.42f;
                    rotor.Panel(Ring(a,.12f,z),Ring(a+.15f,.5f,z+.05f),Ring(b+.15f,.5f,z-.05f),Ring(b,.12f,z),steel);
                }
                rotor.Oval(band,new Vector3(0,0,z),new Vector3(.14f,.14f,.18f));
            }
            blades=rotor.Bake("Jet fan blades");
        }
    }
}
