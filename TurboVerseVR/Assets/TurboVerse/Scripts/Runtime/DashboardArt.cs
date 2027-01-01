using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TurboVerse
{
    // Procedural panel art for the integrated race dashboard. Each panel is baked as three
    // layers (dark fill, glowing rim, accent) so the rim and accent can be tinted per world.
    internal static class DashboardArt
    {
        public enum Layer { Fill, Rim, Accent }
        private static readonly Dictionary<string,Sprite> cache=new Dictionary<string,Sprite>();

        public static readonly Vector2[] Wing={new Vector2(0,.45f),new Vector2(.1f,.97f),new Vector2(.8f,.97f),new Vector2(.88f,.82f),new Vector2(1,.82f),new Vector2(1,.1f),new Vector2(.94f,.03f),new Vector2(.1f,.03f)};
        public static readonly Vector2[] Tab={new Vector2(0,.97f),new Vector2(1,.97f),new Vector2(.9f,.03f),new Vector2(.1f,.03f)};
        public static readonly Vector2[] Bolt={new Vector2(.62f,.98f),new Vector2(.12f,.42f),new Vector2(.44f,.42f),new Vector2(.3f,.02f),new Vector2(.9f,.6f),new Vector2(.56f,.6f),new Vector2(.8f,.98f)};

        public static bool Inside(Vector2[] polygon,float u,float v)
        {
            var inside=false;
            for(int i=0,j=polygon.Length-1;i<polygon.Length;j=i++)
            {
                var a=polygon[i];var b=polygon[j];
                if((a.y>v)!=(b.y>v)&&u<(b.x-a.x)*(v-a.y)/(b.y-a.y)+a.x)inside=!inside;
            }
            return inside;
        }

        public static bool Pod(float u,float v)
        {
            var x=(u-.5f)/.49f;
            if(Mathf.Abs(x)>1||v<.03f)return false;
            var top=.4f+.56f*Mathf.Sqrt(Mathf.Max(0,1-x*x*x*x));
            var flare=Mathf.Max(0,Mathf.Abs(x)-.84f)*1.6f;
            return v<=top&&v>=.03f+flare;
        }

        public static Sprite Styled(string name,int width,int height)
        {
            var key="Styled "+name;
            if(cache.TryGetValue(key,out var sprite)&&sprite)return sprite;
            var textureWidth=width+12;var textureHeight=height+12;
            var pixels=new Color32[textureWidth*textureHeight];
            for(var y=0;y<textureHeight;y++)for(var x=0;x<textureWidth;x++)
            {
                var px=x-6;var py=y-6;
                var edge=Mathf.Min(Mathf.Min(px,width-1-px),Mathf.Min(py,height-1-py));
                var cut=Mathf.Min(Mathf.Min(px+py,width-1-px+py),Mathf.Min(px+height-1-py,width-1-px+height-1-py));
                var inside=edge>=0&&cut>=12;
                var distance=inside?Mathf.Min(edge,cut-12):Mathf.Max(-edge,12-cut);
                var color=Color.clear;
                if(inside)
                {
                    color=Color.Lerp(ArcadeArt.ColorFrom("#07101D"),ArcadeArt.ColorFrom("#112740"),py/(float)height);
                    if(py%12==0)color=Color.Lerp(color,ArcadeArt.ColorFrom("#254365"),.35f);
                    color.a=.94f;
                    if(distance<3)color=ArcadeArt.ColorFrom("#51CAFF");
                    if(distance<8&&distance>=3)color=Color.Lerp(color,ArcadeArt.ColorFrom("#1B6295"),.65f);
                    if(py==height-6&&px>18&&px<width-18)color=ArcadeArt.ColorFrom("#A8F3FF");
                    if(px+py<35||width-1-px+py<35||px+height-1-py<35||width-1-px+height-1-py<35)
                        if(distance>4&&distance<8)color=ArcadeArt.ColorFrom("#FFC43D");
                }
                else if(distance<9)
                {
                    var glow=Mathf.Clamp01(1-distance/9f);
                    color=new Color(.12f,.65f,1,glow*glow*.45f);
                }
                pixels[y*textureWidth+x]=color;
            }
            sprite=Bake(key,textureWidth,textureHeight,pixels);cache[key]=sprite;return sprite;
        }

        /// <summary>Smoked-glass HUD panel baked at twice its size. Slants lean each end inwards towards the bottom;
        /// the white Rim (light line) and Accent (corner flash) layers are tinted per world.</summary>
        public static Sprite Glass(int width,int height,float slantLeft,float slantRight,Layer layer)
        {
            var key="Glass "+width+"x"+height+" "+slantLeft+" "+slantRight+" "+layer;
            if(cache.TryGetValue(key,out var sprite)&&sprite)return sprite;
            int w=width*2,h=height*2;
            var pixels=new Color32[w*h];
            Color bottom=ArcadeArt.ColorFrom("#0A0E15"),top=ArcadeArt.ColorFrom("#1D2632");
            var leanLeft=height/Mathf.Sqrt(height*height+slantLeft*slantLeft);var leanRight=height/Mathf.Sqrt(height*height+slantRight*slantRight);
            for(var y=0;y<h;y++)for(var x=0;x<w;x++)
            {
                float px=(x+.5f)*.5f,py=(y+.5f)*.5f,v=py/height;
                var left=(px-slantLeft*(1-v))*leanLeft;var right=(width-px-slantRight*(1-v))*leanRight;
                var edge=Mathf.Min(Mathf.Min(left,right),Mathf.Min(py,height-py));
                var cover=Mathf.Clamp01(edge*2);
                var c=Color.clear;
                if(layer==Layer.Fill)
                {
                    c=Color.Lerp(bottom,top,v*v);
                    c=Color.Lerp(c,Color.white,.05f*Mathf.Clamp01((v-.62f)*30));
                    c=Color.Lerp(c,ArcadeArt.ColorFrom("#8FA3BC"),.55f*Mathf.Clamp01(1.6f-edge));
                    c.a=.95f*cover;
                }
                else if(layer==Layer.Rim)
                {
                    var middle=1-Mathf.Abs(px/width*2-1);
                    c=new Color(1,1,1,cover*(Mathf.Clamp01(3.2f-py)+.30f*Mathf.Clamp01(1-(py-3)/9f)*Mathf.Clamp01(py-2))*Mathf.SmoothStep(.25f,1,middle*2.2f));
                }
                else
                {
                    var near=slantLeft>=slantRight?left:right;
                    c=new Color(1,1,1,Mathf.Clamp01((near-7)*2)*Mathf.Clamp01((11-near)*2)*Mathf.Clamp01((py-14)*2)*Mathf.Clamp01((height-14-py)*2));
                }
                pixels[y*w+x]=c;
            }
            var texture=new Texture2D(w,h,TextureFormat.RGBA32,true){name=key,filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp};
            texture.SetPixels32(pixels);texture.Apply(true,true);
            sprite=Sprite.Create(texture,new Rect(0,0,w,h),new Vector2(.5f,.5f),100);cache[key]=sprite;return sprite;
        }

        public static Sprite Panel(string name,int width,int height,Func<float,float,bool> inside,Layer layer,Func<float,float,bool> accent=null)
        {
            var key=name+"/"+layer;
            if(cache.TryGetValue(key,out var sprite)&&sprite)return sprite;
            var mask=new bool[width*height];
            for(var y=0;y<height;y++)for(var x=0;x<width;x++)mask[y*width+x]=inside((x+.5f)/width,(y+.5f)/height);
            var toEdge=Distance(mask,width,height,false);
            var toShape=Distance(mask,width,height,true);
            var pixels=new Color32[width*height];
            Color top=ArcadeArt.ColorFrom("#15264A"),bottom=ArcadeArt.ColorFrom("#050A17");
            for(var y=0;y<height;y++)
            for(var x=0;x<width;x++)
            {
                var i=y*width+x;var u=(x+.5f)/width;var v=(y+.5f)/height;
                var c=Color.clear;
                if(layer==Layer.Fill&&mask[i])
                {
                    c=Color.Lerp(bottom,top,v*v);
                    c=Color.Lerp(c,Color.black,Mathf.Clamp01(1-toEdge[i]/14f)*.35f);
                    c.a=.95f*Mathf.Clamp01(toEdge[i]);
                }
                else if(layer==Layer.Rim)
                {
                    if(mask[i])
                    {
                        var d=toEdge[i];
                        var line=Mathf.Clamp01(3.6f-d)+.45f*Mathf.Clamp01(1-Mathf.Abs(d-7.5f));
                        c=new Color(1,1,1,Mathf.Clamp01(line));
                    }
                    else
                    {
                        var glow=Mathf.Clamp01(1-toShape[i]/9f);
                        c=new Color(1,1,1,glow*glow*.6f);
                    }
                }
                else if(layer==Layer.Accent&&mask[i]&&accent!=null&&accent(u,v))
                {
                    var d=toEdge[i];
                    c=new Color(1,1,1,Mathf.Clamp01(d-4.5f)*Mathf.Clamp01(15-d));
                }
                pixels[i]=c;
            }
            sprite=Bake(key,width,height,pixels);
            cache[key]=sprite;
            return sprite;
        }

        // Upper half of a gauge ring, coloured blue through yellow, for a Radial180 fill.
        public static Sprite Arc()
        {
            const string key="Speed arc";
            if(cache.TryGetValue(key,out var sprite)&&sprite)return sprite;
            const int width=256,height=128;
            var pixels=new Color32[width*height];
            Color low=ArcadeArt.ColorFrom("#1E9BFF"),high=ArcadeArt.ColorFrom("#FFD21E");
            for(var y=0;y<height;y++)
            for(var x=0;x<width;x++)
            {
                var p=new Vector2((x+.5f-128)/128f,(y+.5f)/128f);
                var r=p.magnitude;
                var alpha=Mathf.Clamp01((r-.78f)*128)*Mathf.Clamp01((.97f-r)*128);
                var t=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.42f,.6f,1-Mathf.Atan2(p.y,p.x)/Mathf.PI));
                var c=Color.Lerp(low,high,t);c.a=alpha;
                pixels[y*width+x]=c;
            }
            sprite=Bake(key,width,height,pixels);
            cache[key]=sprite;
            return sprite;
        }

        public static Sprite Segment()=>Solid("Boost cell",48,32,(u,v)=>u-.3f*v>=.04f&&u-.3f*v<=.7f&&v>.08f&&v<.92f);

        public static Sprite Solid(string name,int width,int height,Func<float,float,bool> inside)
        {
            if(cache.TryGetValue(name,out var sprite)&&sprite)return sprite;
            var pixels=new Color32[width*height];
            const int ss=3;
            for(var y=0;y<height;y++)
            for(var x=0;x<width;x++)
            {
                var hits=0;
                for(var sy=0;sy<ss;sy++)for(var sx=0;sx<ss;sx++)
                    if(inside((x+(sx+.5f)/ss)/width,(y+(sy+.5f)/ss)/height))hits++;
                pixels[y*width+x]=new Color(1,1,1,hits/(float)(ss*ss));
            }
            sprite=Bake(name,width,height,pixels);
            cache[name]=sprite;
            return sprite;
        }

        private static Sprite Bake(string name,int width,int height,Color32[] pixels)
        {
            var texture=new Texture2D(width,height,TextureFormat.RGBA32,false){name=name,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            texture.SetPixels32(pixels);texture.Apply(false,true);
            return Sprite.Create(texture,new Rect(0,0,width,height),new Vector2(.5f,.5f),100);
        }

        // Two-pass chamfer distance from each pixel to the nearest pixel whose mask equals target.
        private static float[] Distance(bool[] mask,int width,int height,bool target)
        {
            const float straight=1,diagonal=1.4142f,far=1e6f;
            var d=new float[mask.Length];
            for(var i=0;i<d.Length;i++)d[i]=mask[i]==target?0:far;
            for(var y=0;y<height;y++)
            for(var x=0;x<width;x++)
            {
                var i=y*width+x;var best=d[i];
                if(x>0)best=Mathf.Min(best,d[i-1]+straight);
                if(y>0)
                {
                    best=Mathf.Min(best,d[i-width]+straight);
                    if(x>0)best=Mathf.Min(best,d[i-width-1]+diagonal);
                    if(x<width-1)best=Mathf.Min(best,d[i-width+1]+diagonal);
                }
                d[i]=best;
            }
            for(var y=height-1;y>=0;y--)
            for(var x=width-1;x>=0;x--)
            {
                var i=y*width+x;var best=d[i];
                if(x<width-1)best=Mathf.Min(best,d[i+1]+straight);
                if(y<height-1)
                {
                    best=Mathf.Min(best,d[i+width]+straight);
                    if(x<width-1)best=Mathf.Min(best,d[i+width+1]+diagonal);
                    if(x>0)best=Mathf.Min(best,d[i+width-1]+diagonal);
                }
                d[i]=best;
            }
            // Edge pixels outside the image count as outside the shape.
            if(!target)
                for(var y=0;y<height;y++)
                for(var x=0;x<width;x++)
                {
                    var i=y*width+x;
                    d[i]=Mathf.Min(d[i],Mathf.Min(Mathf.Min(x,width-1-x),Mathf.Min(y,height-1-y))+1);
                }
            return d;
        }
    }

    // White outlined course trace for the dashboard map; the car marker is a separate child.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class HudTrackMap : MaskableGraphic
    {
        private const int Samples=180;
        private int level;
        private Vector2 min,max;
        public HudTrackMap()=>useLegacyMeshGeneration=false;

        public int Level
        {
            get=>level;
            set
            {
                if(level==value)return;
                level=value;
                if(Progression.IsDrag(level)){SetVerticesDirty();return;}
                var track=TrackCache.Get(level);
                min=Vector2.one*float.MaxValue;max=Vector2.one*float.MinValue;
                for(var i=0;i<Samples;i++)
                {
                    var p=track.Position(i*TrackSchedule.Length(level)/Samples);
                    var q=new Vector2(p.X,-p.Y);
                    min=Vector2.Min(min,q);max=Vector2.Max(max,q);
                }
                SetVerticesDirty();
            }
        }

        public Vector2 Point(float distance)
        {
            if(level==0)return Vector2.zero;
            var rect=rectTransform.rect;
            if(Progression.IsDrag(level))
            {
                var dragMargin=Mathf.Min(rect.width,rect.height)*16f/46f;
                return new Vector2(rect.center.x,Mathf.Lerp(-rect.height*.5f+dragMargin,rect.height*.5f-dragMargin,Mathf.Clamp01(distance/RaceSimulation.DragLength))+rect.center.y);
            }
            var p=TrackCache.Get(level).Position(distance);
            var q=new Vector2(p.X,-p.Y);
            var span=max-min;
            var margin=Mathf.Min(rect.width,rect.height)*16f/46f;
            var scale=Mathf.Min((rect.width-margin)/Mathf.Max(.01f,span.x),(rect.height-margin)/Mathf.Max(.01f,span.y));
            return (q-(min+max)*.5f)*scale+rect.center;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if(level==0)return;
            var points=new Vector2[Samples];
            var length=Progression.IsDrag(level)?RaceSimulation.DragLength:TrackSchedule.Length(level);
            for(var i=0;i<Samples;i++)points[i]=Point(i*length/(Samples-1));
            var size=Mathf.Min(rectTransform.rect.width,rectTransform.rect.height)/46f;
            var closed=!Progression.IsDrag(level);
            Strip(mesh,points,6.5f*size,new Color(0,0,0,.9f),closed);
            Strip(mesh,points,3.4f*size,Color.white,closed);
        }

        private static void Strip(VertexHelper mesh,Vector2[] points,float half,Color color,bool closed)
        {
            var start=mesh.currentVertCount;
            for(var i=0;i<points.Length;i++)
            {
                var before=points[i==0?(closed?points.Length-1:1):i-1];var after=points[i==points.Length-1?(closed?0:i-1):i+1];
                var direction=(after-before).normalized;
                var normal=new Vector2(-direction.y,direction.x)*half;
                mesh.AddVert(points[i]-normal,color,Vector2.zero);
                mesh.AddVert(points[i]+normal,color,Vector2.zero);
            }
            for(var i=0;i<points.Length-(closed?0:1);i++)
            {
                var a=start+i*2;var b=start+(i+1)%points.Length*2;
                mesh.AddTriangle(a,b,a+1);mesh.AddTriangle(a+1,b,b+1);
            }
        }
    }
}
