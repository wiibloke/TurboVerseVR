using System.Collections.Generic;
using UnityEngine;
using static TurboVerse.ArcadeArt;

namespace TurboVerse
{
    internal sealed class OpenRoad
    {
        private readonly Transform root,sky;
        private readonly Material backdrop=Surface("SKY"),track=Surface("TRACK"),wall=Surface(null);
        public Material TrackMaterial=>track;
        public Material WallMaterial=>wall;
        private readonly Material pines=Surface("CANOPY"),city=Surface("CITY");
        private readonly Mesh barrier=new Mesh {name="Open Road barriers"};
        private readonly Vector3[] vertices;
        private readonly Vector2[] uv;
        private readonly Mesh[] forest=new Mesh[6],district=new Mesh[6];
        private readonly MeshRenderer[] scenery;
        private readonly MeshFilter[] filters;
        private readonly GameObject[] arrows;
        private readonly Transform[] snow;
        private readonly Texture2D alpine=Texture("Alpine"),orbit=Texture("Orbit");
        private readonly Texture2D raceway=Texture("Raceway"),circuit=Texture("Circuit");
        private readonly Texture2D kerb=Texture("Kerb"),flux=Texture("Flux");
        private bool sci,snowTheme,snowfall,openPlains,outback,coastal;
        private int density=3,level=1;
        private string surface=string.Empty;
        private Texture2D themeSky;
        private static readonly Dictionary<int,Texture2D> skies=new Dictionary<int,Texture2D>();

        public static Texture2D Texture(string name)
        {
            var tex=Resources.Load<Texture2D>("OpenRoad/RL_"+name);
            if(!tex)throw new System.InvalidOperationException("Missing Open Road texture: "+name);
            return tex;
        }

        public static Material Surface(string keyword)
        {
            var m=new Material(Resources.Load<Shader>("OpenRoad/RL_OpenRoad")){enableInstancing=true};
            if(keyword!=null)m.EnableKeyword(keyword);
            return m;
        }

        public OpenRoad(Transform parent,int rows,int slots,string name="Open Road scenery")
        {
            root=new GameObject(name).transform;
            root.SetParent(parent,false);
            sky=ArcadeMesh.Attach(root,"Panorama",Sky(),backdrop).transform;
            sky.localPosition=Vector3.forward*8;
            backdrop.renderQueue=2490;
            vertices=new Vector3[rows*8];uv=new Vector2[vertices.Length];
            var triangles=new int[(rows-1)*24];
            for(int i=0;i<triangles.Length/6;i++)
            {
                var a=i*2;var t=i*6;
                triangles[t]=a;triangles[t+1]=a+8;triangles[t+2]=a+1;
                triangles[t+3]=a+1;triangles[t+4]=a+8;triangles[t+5]=a+9;
            }
            barrier.MarkDynamic();barrier.vertices=vertices;barrier.triangles=triangles;
            ArcadeMesh.Attach(root,"Continuous barriers",barrier,wall);
            pines.mainTexture=Texture("Spruce");
            city.mainTexture=Texture("Glass");
            for(var i=0;i<forest.Length;i++)
            {
                forest[i]=Forest(i);
                district[i]=District(i);
            }
            scenery=new MeshRenderer[slots*2];filters=new MeshFilter[scenery.Length];
            for(var i=0;i<scenery.Length;i++)
            {
                scenery[i]=ArcadeMesh.Attach(root,"Verge "+i,forest[i%6],pines);
                filters[i]=scenery[i].GetComponent<MeshFilter>();
            }
            arrows=new GameObject[slots];
            snow=new Transform[slots];
            var flakes=Flakes();
            var frost=Surface("FLURRY");
            var light=ArcadeArt.Material(Color.white,true,true);
            light.mainTexture=Texture("Arrow");
            for(var i=0;i<slots;i++)
            {
                arrows[i]=Shape(root,"Direction",PrimitiveType.Quad,light,Vector3.zero,Vector3.one);
                snow[i]=ArcadeMesh.Attach(root,"Flurry",flakes,frost).transform;
                snow[i].gameObject.SetActive(false);
            }
        }

        public void Theme(TrackDefinition theme)
        {
            level=theme.Id;
            snowTheme=theme.Terrain=="snow";
            snowfall=theme.Snowfall&&theme.Weather!="mixed"&&theme.Weather!="storm";
            openPlains=theme.Terrain=="plains";outback=theme.Terrain=="outback"||theme.Terrain=="sand";
            coastal=theme.Coastal;
            Quality();
            backdrop.SetColor("_Tint",Color.white);
            if(theme.Id!=1)backdrop.SetColor("_Tint",RLVisuals.Night(theme)?ColorFrom("#9CAFE8"):Color.Lerp(Color.white,theme.Horizon,.52f));
            backdrop.SetTexture("_Grain",alpine);
            pines.SetColor("_Tint",snowTheme?Color.white:Color.Lerp(Color.white,theme.Tree,.42f));
            if(!skies.TryGetValue(theme.Id,out themeSky)||!themeSky)
            {
                const int width=512,height=256;
                themeSky=new Texture2D(width,height,TextureFormat.RGBA32,true){name="Theme sky "+theme.Id,wrapMode=TextureWrapMode.Mirror};
                for(var y=0;y<height;y++)for(var x=0;x<width;x++)
                {
                    var h=y/(float)(height-1);
                    var color=h<.5f?Color.Lerp(theme.Ground,theme.Horizon,Mathf.SmoothStep(.2f,.5f,h)):
                        Color.Lerp(theme.Horizon,theme.Sky,Mathf.SmoothStep(.5f,.9f,h));
                    var cloud=Mathf.PerlinNoise(x*.014f,y*.045f);
                    var veil=Mathf.SmoothStep(.53f,.82f,cloud)*Mathf.SmoothStep(.45f,.72f,h)*(1-Mathf.SmoothStep(.85f,1,h));
                    color=Color.Lerp(color,Color.Lerp(theme.Horizon,White,.45f),veil*.45f);
                    for(var layer=0;layer<3;layer++)
                    {
                        var ridge=.36f+layer*.055f+Mathf.Sin(x*.0145f+layer*2.1f+theme.Id)*(.035f+layer*.012f)+Mathf.Sin(x*.0355f+layer*3f)*.018f;
                        if(outback)ridge=.34f+Mathf.Floor(Mathf.Sin(x*.0175f+layer)*3)*.025f+layer*.04f;
                        if(h>ridge||h<.15f)continue;
                        var shade=Color.Lerp(theme.Hill,theme.Sky,layer*.19f);
                        if(theme.Terrain=="sand")shade=Color.Lerp(theme.Sand,theme.Hill,.55f+layer*.15f);
                        var cap=Mathf.SmoothStep(ridge-.018f,ridge+.009f,h);
                        shade=Color.Lerp(shade,Color.Lerp(theme.Horizon,White,theme.Terrain=="snow"?.75f:.18f),cap*.75f);
                        color=Color.Lerp(color,shade,.82f);
                    }
                    color.a=1;themeSky.SetPixel(x,y,color);
                }
                themeSky.Apply(true,true);skies[theme.Id]=themeSky;
            }
        }

        public Material Select(bool orbital)
        {
            sci=orbital;
            var library=RLVisuals.Library;
            backdrop.mainTexture=sci?orbit:level==1?alpine:themeSky;
            backdrop.SetFloat("_Orbit",!sci&&level==1?1:0);
            sky.gameObject.SetActive(true);
            track.mainTexture=sci?circuit:raceway;
            track.mainTexture.anisoLevel=RLVisuals.Ultra?16:8;
            track.SetTexture("_Grain",sci?library.Deck:library.Asphalt);
            track.SetTexture("_Normal",sci?library.DeckNormal:library.AsphaltNormal);
            track.SetTexture("_Lights",library.DeckEmission);
            track.SetFloat("_Orbit",sci?1:0);
            wall.mainTexture=sci?flux:kerb;
            var haze=sci?ColorFrom("#512C9B"):ColorFrom("#9FCBFC");
            wall.SetColor("_FogTint",haze);track.SetColor("_FogTint",haze);
            pines.SetColor("_FogTint",haze);city.SetColor("_FogTint",haze);
            for(var i=0;i<scenery.Length;i++)
            {
                filters[i].sharedMesh=sci?district[i%6]:forest[i%6];
                scenery[i].sharedMaterial=sci?city:pines;
            }
            return track;
        }

        public void Quality()
        {
            density=level==1?3:openPlains?6:outback?5:2;
            if(RLVisuals.Ultra)density=Mathf.Max(1,density-1);
            if(track.mainTexture!=null)track.mainTexture.anisoLevel=RLVisuals.Ultra?16:8;
        }

        public void RoadSurface(string value)
        {
            if(surface==value)return;
            surface=value;
            track.SetFloat("_RoadWet",value=="wet"||value=="ice"?.85f:value=="snow"?.15f:0);
        }

        public void Visible(bool value)=>root.gameObject.SetActive(value);

        public void Gate(int side)
        {
            track.SetFloat("_TVGateSide",side);wall.SetFloat("_TVGateSide",side);
            pines.SetFloat("_TVGateSide",side);city.SetFloat("_TVGateSide",side);
            backdrop.SetFloat("_TVGateSide",side);
            backdrop.SetFloat("_ZWrite",side==2?0:1);
            backdrop.SetFloat("_SrcBlend",side==2?5:1);
            backdrop.SetFloat("_DstBlend",side==2?10:0);
            backdrop.renderQueue=side==2?2491:2490;
            foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                if(renderer.sharedMaterial!=null)renderer.sharedMaterial.SetFloat("_TVGateSide",side);
        }

        public void Render(Vector3[] points,Vector2[] stations,TrackPoint heading,float[] offsets=null)
        {
            sky.localRotation=Quaternion.Euler(0,-Mathf.Atan2(heading.Y,heading.X)*Mathf.Rad2Deg,0);
            for(var i=0;i<points.Length;i++)
            {
                var outwards=(points[i]-points[i^1]).normalized;
                var offset=offsets==null?2.35f:offsets[i];
                var at=i*4;
                if(offset<0)
                {
                    vertices[at]=vertices[at+1]=vertices[at+2]=vertices[at+3]=points[i]-Vector3.up*.15f;
                    continue;
                }
                var bottom=points[i]+outwards*offset-Vector3.up*.15f;
                var top=bottom+Vector3.up*(sci?.84f:1.04f)+outwards*.18f;
                vertices[at]=bottom;vertices[at+1]=top;
                vertices[at+2]=top;vertices[at+3]=top+outwards*.31f;
                var u=stations[i].y*1.5f;
                uv[at]=new Vector2(u,0);uv[at+1]=new Vector2(u,1);
                uv[at+2]=new Vector2(u,.88f);uv[at+3]=new Vector2(u,1);
            }
            barrier.vertices=vertices;barrier.uv=uv;barrier.RecalculateBounds();
        }

        public void Place(int slot,Vector3 center,Quaternion rotation,float half,float curve,bool divided=false,int exitSide=0)
        {
            var right=rotation*Vector3.right;
            for(var i=0;i<2;i++)
            {
                var dir=i==0?-1:1;
                var item=scenery[slot+i*arrows.Length];
                item.enabled=dir!=exitSide&&!divided&&((!sci&&(snowTheme||!outback&&!openPlains&&!coastal&&(slot+i)%density==0)) || (sci && (slot+i)%density==0));
                item.transform.SetPositionAndRotation(center+right*(half+2.5f)*dir,rotation);
                item.transform.localScale=new Vector3(dir,1,1);
            }
            var arrow=arrows[slot];
            arrow.SetActive(exitSide==0&&!divided&&Mathf.Abs(curve)>.001f && slot%2==0);
            if(!arrow.activeSelf)return;
            var turn=Mathf.Sign(curve);
            arrow.transform.SetPositionAndRotation(center-right*(half+2.85f)*turn+Vector3.up*1.94f,rotation);
            arrow.transform.localScale=new Vector3(2.1f*turn,1.85f,1);
        }

        public void Snow(int slot,Vector3 center,float ahead,bool tunnel=false)
        {
            var flurry=snow[slot];
            var visible=!sci&&snowfall&&!tunnel&&ahead>=-18&&ahead<75;
            flurry.gameObject.SetActive(visible);
            if(visible)flurry.position=center;
        }

        private static Mesh Flakes()
        {
            var random=new System.Random(7);
            var m=new ArcadeMesh();
            for(var i=0;i<100;i++)
            {
                var p=new Vector3((float)random.NextDouble()*32-16,(float)random.NextDouble()*14,(float)random.NextDouble()*13-6);
                m.Panel(p,p,p,p,White);
            }
            return m.Bake("Snow crystals");
        }

        private static Mesh Sky()
        {
            const int slices=96,rows=32;
            var v=new Vector3[(slices+1)*(rows+1)];
            var tex=new Vector2[v.Length];
            var indices=new int[slices*rows*6];
            for(int y=0;y<=rows;y++)
            for(int x=0;x<=slices;x++)
            {
                var u=(float)x/slices;var h=(float)y/rows;
                var a=(u-.5f)*2*Mathf.PI;var b=(h-.5f)*Mathf.PI;
                var n=y*(slices+1)+x;
                v[n]=new Vector3(Mathf.Sin(a)*Mathf.Cos(b),Mathf.Sin(b),Mathf.Cos(a)*Mathf.Cos(b))*390;
                tex[n]=new Vector2(Mathf.Abs(Mathf.Repeat(2*u+.5f,2)-1),.5f+.5f*(float)System.Math.Tanh((h-.5f)*4.35f));
                if(x==slices||y==rows)continue;
                var t=(y*slices+x)*6;
                indices[t]=n;indices[t+1]=n+1;indices[t+2]=n+slices+1;
                indices[t+3]=n+1;indices[t+4]=n+slices+2;indices[t+5]=n+slices+1;
            }
            return new Mesh{name="Alpine and orbital sky",vertices=v,uv=tex,triangles=indices};
        }

        private static Mesh Forest(int index)
        {
            var random=new System.Random(index+123);
            float Range(float low,float high)=>Mathf.Lerp(low,high,(float)random.NextDouble());
            var m=new ArcadeMesh();
            for(var i=0;i<12;i++)
            {
                var p=new Vector3(Range(3,11)+i*2.1f,0,Range(-6,6));
                var h=Range(3.8f,8)+i*.25f;
                var color=Color.Lerp(ColorFrom("#709DD3"),White,Range(.25f,1));
                for(var j=0;j<(i<4?2:1);j++)
                {
                    var a=Range(-.36f,.36f)+j*1.57f;
                    var r=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*h*.24f;
                    m.Panel(p-r,p+r,p+r+Vector3.up*h,p-r+Vector3.up*h,color);
                }
            }
            return m.Bake("Frost forest "+index);
        }

        private static Mesh District(int index)
        {
            var m=new ArcadeMesh();
            var p=new Vector3(14+index*3,(index%3)*4,0);
            var neon=index%2==0?Cyan:Magenta;
            var metal=ColorFrom("#20336A");
            m.Round(Navy,p,Vector3.one,16,(-12,1),(-6,5),(-2,8),(0,9));
            m.Round(Cyan,p,Vector3.one,16,(-5,5.92f),(-4.85f,6.07f));
            m.Round(neon,p,Vector3.one,16,(-9,3.12f),(-8.72f,3.26f));
            m.Round(neon,p,Vector3.one,16,(-1.2f,8.8f),(-.89f,8.9f));
            m.Round(ColorFrom("#819CFF"),p,Vector3.one,16,(0,9),(.5f,8.5f));
            for(var j=-2;j<=2;j++)
            {
                var tower=p+new Vector3(j*2.45f,0,Mathf.Abs(j)*1.8f);
                var h=4+(index*5+j*7+14)%9+(j==0?6:0);
                m.Round(metal,tower,Vector3.one,8,(0,1.9f),(h*.65f,1.4f),(h,1),(h+1,.4f));
                m.Round(neon,tower,Vector3.one,8,(h,.99f),(h+.25f,.96f));
                m.Box(neon,tower+Vector3.up*(h+1.8f),new Vector3(.09f,2,.09f));
                m.Box(neon,tower+new Vector3(-1,h*.4f,-1.24f),new Vector3(.16f,h*.73f,.27f));
            }
            return m.Bake("Orbital district "+index);
        }
    }
}
