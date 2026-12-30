using UnityEngine;
using UnityEngine.UI;
using static TurboVerse.ArcadeArt;

namespace TurboVerse
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class CourseMap : MaskableGraphic
    {
        private const int Samples=384;
        private static readonly Color Ink=ColorFrom("#070F21"),Asphalt=ColorFrom("#465469"),Lane=ColorFrom("#E2EEF7");
        private int level;
        public CourseMap()=>useLegacyMeshGeneration=false;
        public int Level
        {
            get=>level;
            set {if(level!=value){level=value;SetVerticesDirty();}}
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if(level==0)return;
            var rect=GetPixelAdjustedRect();
            if(rect.width<=0||rect.height<=0)return;
            var data=TrackData.Get(level);
            if(Progression.IsDrag(level)){Runway(mesh,rect,data);return;}
            var schedule=TrackSchedule.Get(level);
            var track=TrackCache.Get(level);
            var unit=Mathf.Min(rect.width,rect.height);
            var road=unit*.036f;
            var basePath=new Vector2[Samples+1];
            var branch=new Vector2[Samples+1];
            var divided=new bool[Samples+1];
            var surfaces=new Color[Samples];
            Vector2 At(float distance)
            {
                var p=track.Position(distance);
                return new Vector2(rect.center.x+(p.X-31)*rect.width/67,rect.center.y+(30-p.Y)*rect.height/51);
            }
            for(var i=0;i<=Samples;i++)
            {
                var distance=i*TrackSchedule.Length(level)/Samples;
                var p=At(distance);
                var direction=(At(distance+4)-At(distance-4)).normalized;
                var profile=TrackSchedule.Profile(distance,level,1);
                var offset=profile.Divided?new Vector2(-direction.y,direction.x)*(profile.Offset*road*.16f):Vector2.zero;
                basePath[i]=p-offset;branch[i]=p+offset;divided[i]=profile.Divided;
                if(i==Samples)continue;
                var sample=distance+TrackSchedule.Length(level)/(2*Samples);
                var patch=schedule.PatchAt(sample);
                surfaces[i]=Surface(patch?.Kind??TrackSchedule.SurfaceAt(level,sample),data.Rain);
            }
            Landscape(mesh,rect,data,basePath,unit);
            foreach(var junction in schedule.Junctions)
            {
                if(junction.Branch!=WorldKind.Neon)continue;
                var gate=At(junction.At);
                var inward=(rect.center-gate).normalized;
                var island=gate+inward*road*2.6f;
                OrbitalIsland(mesh,island,road*1.35f);
                OrbitalIsland(mesh,island+inward*road*1.9f,road*.63f);
            }
            Vector2[] Normals(Vector2[] points)
            {
                var normals=new Vector2[Samples+1];
                for(var i=0;i<Samples;i++)
                {
                    var before=(points[i]-(i==0&&!track.Closed?points[0]-(points[1]-points[0]):points[(i+Samples-1)%Samples])).normalized;
                    var after=(points[i+1]-points[i]).normalized;
                    var bisector=(before+after).normalized;
                    normals[i]=new Vector2(-bisector.y,bisector.x)/Mathf.Max(.62f,Vector2.Dot(bisector,after));
                }
                normals[Samples]=track.Closed?normals[0]:normals[Samples-1];
                return normals;
            }
            var mainNormals=Normals(basePath);var branchNormals=Normals(branch);
            void Stroke(Vector2[] points,Vector2[] normals,int i,float radius,Color tint,Color far,float shadow=0)
            {
                var offset=Vector2.down*shadow;
                var a=points[i]+offset;var b=points[i+1]+offset;var n=normals[i]*radius;var m=normals[i+1]*radius;
                Gradient(mesh,a-n,b-m,b+m,a+n,tint,tint,far,far);
            }
            for(var pass=0;pass<4;pass++)
            {
                for(var i=0;i<Samples;i++)
                {
                    var width=road*(pass==0?1.38f:pass==1?1.31f:pass==2?1.09f:.93f);
                    var tint=pass<=1?Ink:pass==2?Color.Lerp(surfaces[i],White,.44f):surfaces[i];
                    var far=pass==3?Color.Lerp(tint,Ink,.36f):tint;
                    Stroke(basePath,mainNormals,i,width,tint,far,pass==0?road*.38f:0);
                    if((divided[i]||divided[i+1])&&
                        ((basePath[i]-branch[i]).sqrMagnitude>road*road*.16f||(basePath[i+1]-branch[i+1]).sqrMagnitude>road*road*.16f))
                    {
                        var branchTint=pass<=1?Ink:Color.Lerp(tint,Cyan,pass==2?.51f:.17f);
                        Stroke(branch,branchNormals,i,width*.84f,branchTint,pass==3?Color.Lerp(branchTint,Ink,.34f):branchTint,pass==0?road*.38f:0);
                    }
                }
            }
            for(var i=0;i<Samples;i++)
            {
                if(i%12>=5)continue;
                Stroke(basePath,mainNormals,i,road*.095f,Lane,Lane);
                if(divided[i]&&divided[i+1]&&(basePath[i]-branch[i]).sqrMagnitude>road*road)
                    Stroke(branch,branchNormals,i,road*.095f,Cyan,Cyan);
            }
            foreach(var junction in schedule.Junctions)
            {
                var neon=junction.Branch==WorldKind.Neon;
                var p=At(junction.At);var r=road*.8f;
                Disc(mesh,p,r*1.44f,WithAlpha(neon?Magenta:Gold,.25f),16);
                Dot(mesh,p,r,neon?Magenta:Gold);
                Disc(mesh,p,r*.67f,Ink,12);
                Triangle(mesh,p+new Vector2(0,r*.57f),p+new Vector2(-r*.48f,-r*.35f),p+new Vector2(r*.48f,-r*.35f),neon?Cyan:White);
            }
            if(TrackSchedule.Bonus(level))
            {
                var space=schedule.Entry.Space;var p=At(schedule.Entry.Start);
                Disc(mesh,p,road*1.47f,WithAlpha(space?Cyan:Gold,.25f),18);
                Dot(mesh,p,road*1.08f,space?Cyan:Gold);
                var r=road*.64f;
                Triangle(mesh,p+new Vector2(0,r),p+new Vector2(-r,-r),p+new Vector2(r,-r),Ink);
                Triangle(mesh,p+new Vector2(0,r*.55f),p+new Vector2(-r*.48f,-r*.6f),p+new Vector2(r*.48f,-r*.6f),White);
            }
            void Checker(Vector2 point,Color outline)
            {
                var square=road*.47f;
                Box(mesh,point-new Vector2(square*2.3f,square*2.3f),point+new Vector2(square*2.3f,square*2.3f),outline);
                for(var x=0;x<4;x++)for(var y=0;y<4;y++)
                    if((x+y)%2==0)
                    {
                        var corner=point+new Vector2(x-2,y-2)*square;
                        Box(mesh,corner,corner+Vector2.one*square,White);
                    }
            }
            Checker(At(0)+Vector2.up*road*.96f,Ink);
            if(!track.Closed)Checker(At(TrackSchedule.Length(level))+Vector2.up*road*.96f,Gold);
        }

        private static Color Surface(string surface,bool rain)
        {
            switch(surface)
            {
                case "gravel":return ColorFrom("#B5A083");
                case "sand":return ColorFrom("#D4A56B");
                case "snow":return ColorFrom("#93B9CD");
                case "wet":return ColorFrom("#3F7097");
                case "water":return ColorFrom("#369AB9");
                default:return rain?ColorFrom("#3F7097"):Asphalt;
            }
        }
        private static void Landscape(VertexHelper mesh,Rect rect,TrackDefinition data,Vector2[] path,float unit)
        {
            var night=data.Lighting=="night";
            var ground=Color.Lerp(data.Ground,data.Sky,night?.62f:.37f);
            var hill=Color.Lerp(data.Hill,data.Sky,night?.58f:.26f);
            Vector2 Point(float x,float y)=>rect.min+new Vector2(x*rect.width,y*rect.height);
            Gradient(mesh,rect.min,Point(1,0),rect.max,Point(0,1),Color.Lerp(ground,Ink,.34f),ground,hill,Color.Lerp(ground,data.Sky,.45f));
            var random=new System.Random(data.Id*419);
            float Next()=>(float)random.NextDouble();
            for(var y=0;y<8;y++)for(var x=0;x<12;x++)
            {
                var u=x/12f;var v=y/8f;var du=1/12f;var dv=1/8f;
                var a=Point(u,v);var b=Point(u+du,v);var c=Point(u+du,v+dv);var d=Point(u,v+dv);
                Triangle(mesh,a,b,c,WithAlpha(Next()<.45f?Ink:data.Horizon,.018f+Next()*.065f));
                Triangle(mesh,a,c,d,WithAlpha(Next()<.45f?Ink:data.Horizon,.018f+Next()*.065f));
            }
            if(data.Coastal)
            {
                var sea=Color.Lerp(data.Water,data.Sky,night?.58f:.35f);
                Quad(mesh,Point(.84f,0),Point(.92f,0),Point(1,1),Point(.965f,1),data.Sand);
                Quad(mesh,Point(.92f,0),Point(1,0),Point(1,1),Point(.965f,1),sea);
                for(var i=0;i<6;i++)Line(mesh,Point(.94f+i*.007f,.08f+i*.15f),Point(.956f+i*.007f,.1f+i*.15f),unit*.004f,Color.Lerp(sea,White,.55f));
            }
            for(var i=0;i<52;i++)
            {
                var p=Point(.055f+Next()*(data.Coastal?.81f:.89f),.07f+Next()*.86f);
                var s=unit*(.014f+Next()*.022f);
                var near=false;
                for(var step=0;step<Samples;step+=3)
                    if((p-path[step]).sqrMagnitude<unit*unit*.0044f){near=true;break;}
                if(near)continue;
                Quad(mesh,p+new Vector2(-s,-s),p+new Vector2(s,-s),p+new Vector2(2*s,-s*1.5f),p+new Vector2(0,-s*1.65f),WithAlpha(Ink,.32f));
                if(data.Terrain=="outback"||data.Terrain=="sand")
                {
                    Mesa(mesh,p,s,data);
                }
                else if(data.Coastal)
                {
                    var crown=p+new Vector2(s*.18f,s*.58f);
                    Line(mesh,p-Vector2.up*s,crown,s*.12f,data.Sand);
                    for(var f=-2;f<=2;f++)
                    {
                        var end=p+new Vector2(f*s*.53f,s*(.87f-Mathf.Abs(f)*.42f));
                        var mid=Vector2.Lerp(crown,end,.58f)+Vector2.up*s*.31f;
                        Triangle(mesh,crown,mid,end,Color.Lerp(data.Tree,White,.12f+.04f*f));
                    }
                }
                else if(data.Terrain=="plains"||data.Terrain=="mountain"&&i%2==0)
                {
                    Triangle(mesh,p+new Vector2(-s*1.6f,-s*.55f),p+new Vector2(s*1.6f,-s*.55f),p+Vector2.up*s,Color.Lerp(hill,data.Tree,.4f));
                    Triangle(mesh,p-Vector2.up*s*.55f,p+new Vector2(s*1.6f,-s*.55f),p+Vector2.up*s,Color.Lerp(hill,ground,.3f));
                }
                else
                {
                    for(var tier=0;tier<3;tier++)
                    {
                        var center=p+Vector2.up*s*(tier*.46f-.78f);var size=s*(.86f-tier*.19f);
                        var top=center+Vector2.up*s*1.16f;
                        var leaves=data.Terrain=="snow"?Color.Lerp(data.Tree,White,.52f+tier*.16f):data.Tree;
                        Triangle(mesh,center+Vector2.left*size,center+Vector2.down*s*.13f,top,Color.Lerp(leaves,White,.14f));
                        Triangle(mesh,center+Vector2.down*s*.13f,center+Vector2.right*size,top,Color.Lerp(leaves,Ink,.37f));
                    }
                }
            }
            if(night||data.Snowfall||data.Rain||data.Wind>.2f)
                for(var i=0;i<22;i++)
                {
                    var p=Point(.035f+Next()*.91f,.055f+Next()*.88f);
                    var tint=Color.Lerp(hill,White,.73f);
                    if(data.Rain)Line(mesh,p,p+new Vector2(unit*.012f,unit*.028f),unit*.003f,tint);
                    else if(night||data.Snowfall)Disc(mesh,p,unit*(.002f+Next()*.004f),tint,6);
                    else Line(mesh,p,p+new Vector2(unit*.047f,unit*.014f),unit*.003f,tint);
                }
        }
        // Drag races are a straight six-lane runway with hangars alongside and a chequered finish.
        private static void Runway(VertexHelper mesh,Rect rect,TrackDefinition data)
        {
            Box(mesh,rect.min,rect.max,data.Ground);
            var half=rect.width*.16f;var x=rect.center.x;var bottom=rect.yMin+rect.height*.06f;var top=rect.yMax-rect.height*.1f;
            Box(mesh,new Vector2(x-half,bottom),new Vector2(x+half,top),Asphalt);
            for(var lane=1;lane<6;lane++)
            {
                var lx=x-half+lane*half/3;
                for(var y=bottom+4;y<top-6;y+=12)Box(mesh,new Vector2(lx-.6f,y),new Vector2(lx+.6f,Mathf.Min(top,y+6)),Lane);
            }
            for(var i=0;i<8;i++)Box(mesh,new Vector2(x-half+i*half/4,top-5+(i%2)*2.5f),new Vector2(x-half+(i+1)*half/4,top-2.5f+(i%2)*2.5f),i%2==0?Ink:Lane);
            for(var i=0;i<3;i++)
            {
                var y=bottom+rect.height*(.15f+i*.27f);
                Box(mesh,new Vector2(x+half*1.6f,y),new Vector2(x+half*2.4f,y+rect.height*.13f),data.Hill);
                Box(mesh,new Vector2(x-half*2.4f,y+rect.height*.08f),new Vector2(x-half*1.6f,y+rect.height*.2f),data.Hill);
            }
        }
        private static void Mesa(VertexHelper mesh,Vector2 p,float s,TrackDefinition data)
        {
            for(var tier=0;tier<3;tier++)
            {
                var h=tier*.56f-1;var w=1-tier*.24f;
                var a=p+new Vector2(-w,h)*s;var b=p+new Vector2(w,h)*s;
                var c=p+new Vector2(w*.71f,h+.59f)*s;var d=p+new Vector2(-w*.81f,h+.59f)*s;
                var tint=Color.Lerp(data.Hill,data.Sand,.12f+tier*.15f);
                Gradient(mesh,a,b,c,d,Color.Lerp(tint,Ink,.29f),Color.Lerp(tint,Ink,.5f),tint,Color.Lerp(tint,White,.16f));
            }
        }
        private static void OrbitalIsland(VertexHelper mesh,Vector2 p,float s)
        {
            Disc(mesh,p,s*1.34f,WithAlpha(Magenta,.13f),14);
            var left=p+new Vector2(-1.15f,0)*s;var right=p+new Vector2(1.05f,.18f)*s;
            var peak=p+new Vector2(-.24f,.55f)*s;var edge=p+new Vector2(.32f,-.22f)*s;
            var underside=p+new Vector2(-.18f,-.95f)*s;
            Triangle(mesh,left,peak,edge,ColorFrom("#204B6D"));
            Triangle(mesh,peak,right,edge,ColorFrom("#396B90"));
            Triangle(mesh,left,edge,underside,ColorFrom("#181C49"));
            Triangle(mesh,edge,right,underside,ColorFrom("#282761"));
            Line(mesh,left,peak,s*.042f,Cyan);Line(mesh,peak,right,s*.042f,Cyan);
            Line(mesh,edge,underside,s*.038f,Magenta);
        }
        private static Color WithAlpha(Color color,float alpha){color.a=alpha;return color;}
        private static void Dot(VertexHelper mesh,Vector2 p,float size,Color tint)
        {
            Disc(mesh,p,size*1.24f,Ink,16);
            Disc(mesh,p,size,tint,16);
        }
        private static void Line(VertexHelper mesh,Vector2 a,Vector2 b,float radius,Color tint)
        {
            var delta=b-a;
            var n=new Vector2(-delta.y,delta.x).normalized*radius;
            Quad(mesh,a-n,b-n,b+n,a+n,tint);
        }
        private static void Disc(VertexHelper mesh,Vector2 center,float radius,Color tint,int sides)
        {
            var first=mesh.currentVertCount;
            mesh.AddVert(center,tint,Vector2.zero);
            for(var i=0;i<sides;i++)
            {
                var angle=i*2*Mathf.PI/sides;
                mesh.AddVert(center+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius,tint,Vector2.zero);
                mesh.AddTriangle(first,first+1+(i+1)%sides,first+1+i);
            }
        }
        private static void Box(VertexHelper mesh,Vector2 min,Vector2 max,Color tint)=>
            Quad(mesh,min,new Vector2(max.x,min.y),max,new Vector2(min.x,max.y),tint);
        private static void Quad(VertexHelper mesh,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color tint)
            =>Gradient(mesh,a,b,c,d,tint,tint,tint,tint);
        private static void Gradient(VertexHelper mesh,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color ca,Color cb,Color cc,Color cd)
        {
            var first=mesh.currentVertCount;
            mesh.AddVert(a,ca,Vector2.zero);mesh.AddVert(b,cb,Vector2.zero);mesh.AddVert(c,cc,Vector2.zero);mesh.AddVert(d,cd,Vector2.zero);
            Face(mesh,first,first+1,first+2,a,b,c);
            Face(mesh,first,first+2,first+3,a,c,d);
        }
        private static void Triangle(VertexHelper mesh,Vector2 a,Vector2 b,Vector2 c,Color tint)
        {
            var first=mesh.currentVertCount;
            mesh.AddVert(a,tint,Vector2.zero);mesh.AddVert(b,tint,Vector2.zero);mesh.AddVert(c,tint,Vector2.zero);
            Face(mesh,first,first+1,first+2,a,b,c);
        }
        private static void Face(VertexHelper mesh,int a,int b,int c,Vector2 p,Vector2 q,Vector2 r)
        {
            var u=q-p;var v=r-p;
            if(u.x*v.y-u.y*v.x>0)mesh.AddTriangle(a,c,b);
            else mesh.AddTriangle(a,b,c);
        }
    }
}
