using UnityEngine;

namespace TurboVerse
{
    internal sealed class WorldGate
    {
        private const int Segments=64;
        private readonly Transform root,veil,halo;
        private readonly Mesh arch;
        private readonly Color32[] colors=new Color32[(Segments+1)*2];
        private readonly Material line,haloMaterial;
        private readonly Material mist;
        private float width;

        public WorldGate(Transform parent)
        {
            root=new GameObject("World gate effect").transform;root.SetParent(parent,false);
            arch=new Mesh{name="World gate arch"};
            var vertices=new Vector3[colors.Length];var triangles=new int[Segments*6];
            for(var i=0;i<=Segments;i++)
            {
                var angle=Mathf.PI*i/Segments;
                var x=Mathf.Cos(angle);var y=Mathf.Sin(angle);
                vertices[i*2]=new Vector3(x, y*5.85f,0);
                vertices[i*2+1]=new Vector3(x*.986f,y*5.85f-.08f,0);
                if(i==Segments)continue;
                var t=i*6;var v=i*2;
                triangles[t]=v;triangles[t+1]=v+1;triangles[t+2]=v+2;
                triangles[t+3]=v+1;triangles[t+4]=v+3;triangles[t+5]=v+2;
            }
            arch.vertices=vertices;arch.triangles=triangles;arch.colors32=colors;arch.RecalculateBounds();
            line=ArcadeArt.Material(new Color(.34f,.94f,1,.55f),true,true);
            line.renderQueue=3002;
            ArcadeMesh.Attach(root,"Sweep",arch,line);
            haloMaterial=ArcadeArt.Material(ArcadeArt.Cyan,true,true);haloMaterial.renderQueue=3001;
            halo=ArcadeMesh.Attach(root,"Sweep halo",arch,haloMaterial).transform;
            halo.localScale=Vector3.one*1.04f;
            mist=ArcadeArt.Material(new Color(.62f,.88f,1,.25f),true,true);
            mist.mainTexture=VeilTexture();mist.renderQueue=3001;
            veil=ArcadeArt.Shape(root,"Destination veil",PrimitiveType.Quad,mist,new Vector3(0,4.6f,2.8f),new Vector3(22,13,1)).transform;
            root.gameObject.SetActive(false);
        }

        public void Destination(WorldKind value)
        {
            var color=value==WorldKind.Neon?ArcadeArt.Cyan:ArcadeArt.Gold;
            line.color=color;haloMaterial.color=color;
            mist.color=value==WorldKind.Neon?ArcadeArt.ColorFrom("#9FE1FF"):ArcadeArt.ColorFrom("#FFE0A0");
        }

        public void Render(MovingRoad road,float at,float ahead,bool preview,bool crossing,int level)
        {
            root.gameObject.SetActive(preview||crossing);
            if(!root.gameObject.activeSelf)return;
            road.Place(root,at,0,0);
            if(crossing&&root.position.z<3)
                root.position+=root.rotation*Vector3.forward*(3-root.position.z);
            var span=TrackSchedule.Width(at,level)*.5f+2.2f;
            if(Mathf.Abs(span-width)>.05f)
            {
                width=span;root.localScale=new Vector3(span,1,1);
                veil.localScale=new Vector3(2.1f,13,1);
            }
            var approach=Mathf.Clamp01(ahead/140f);
            var near=Mathf.Clamp01(1-ahead/22f);
            var fade=crossing?Mathf.Clamp01(1+ahead/24f):1;
            var opacity=(preview?Mathf.Lerp(.1f,.25f,1-approach):.6f)*fade;
            var color=line.color;color.a=opacity;line.color=color;
            var glow=haloMaterial.color;glow.a=opacity*.28f;haloMaterial.color=glow;
            halo.localScale=new Vector3(1.04f,1.04f+Mathf.Sin(Time.unscaledTime*3)*.012f,1);
            var mistColor=mist.color;mistColor.a=preview?Mathf.Lerp(.15f,.32f,1-approach)*Mathf.Clamp01(ahead/6f):0;mist.color=mistColor;
            veil.gameObject.SetActive(preview&&ahead>3);
            for(var i=0;i<=Segments;i++)
            {
                var center=Mathf.Abs(i-Segments*.5f)/(Segments*.5f);
                var sweep=preview&&ahead>22?1:Mathf.SmoothStep(0,1,Mathf.InverseLerp(center*.65f,center*.65f+.35f,near));
                var alpha=(byte)Mathf.RoundToInt(Mathf.Lerp(.35f,1,sweep)*255);
                colors[i*2]=colors[i*2+1]=new Color32(255,255,255,alpha);
            }
            arch.colors32=colors;
        }

        private static Texture2D VeilTexture()
        {
            const int size=64;
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,false){name="World gate mist",wrapMode=TextureWrapMode.Clamp};
            for(var y=0;y<size;y++)for(var x=0;x<size;x++)
            {
                var u=(x+.5f)/size;var v=(y+.5f)/size;
                var edge=Mathf.SmoothStep(0,1,Mathf.Min(Mathf.Min(u,1-u)*3,Mathf.Min(v,1-v)*3));
                var cloud=Mathf.PerlinNoise(x*.085f,y*.085f)*.7f+Mathf.PerlinNoise(x*.19f+8,y*.19f)*.3f;
                texture.SetPixel(x,y,new Color(1,1,1,edge*(.35f+cloud*.65f)));
            }
            texture.Apply(false,true);
            return texture;
        }
    }
}
