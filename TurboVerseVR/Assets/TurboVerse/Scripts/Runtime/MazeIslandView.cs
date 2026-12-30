using System.Collections.Generic;
using UnityEngine;

namespace TurboVerse
{
    /// <summary>
    /// Diorama of the Island Maze: a cliff-edged island in a deep blue sea, raised asphalt roads with glowing
    /// chevrons, trees and lit towers. The island stays north-up and slides under the car so the view never turns.
    /// </summary>
    internal sealed class MazeIslandView
    {
        public const float RoadHeight=1.1f, Cliff=11;
        private static readonly Color Asphalt=ArcadeArt.ColorFrom("#3A4252"), Wall=ArcadeArt.ColorFrom("#2C3342"), Grass=ArcadeArt.ColorFrom("#2A6A2C"),
            Rock=ArcadeArt.ColorFrom("#6E5C4A"), RockDark=ArcadeArt.ColorFrom("#4A3D33"), ChevronBlue=ArcadeArt.ColorFrom("#3FA8FF"), Ocean=ArcadeArt.ColorFrom("#0C4A8C");
        public static readonly Color Sea=ArcadeArt.ColorFrom("#0A3A73");

        private readonly Transform root,arrows;
        private readonly Transform[] arrow=new Transform[2];
        private readonly Material lit,glow,water,chosen,other;
        private Mesh litMesh,glowMesh;
        private Transform signs;
        private int level=-1,roadCount;
        private readonly Dictionary<Color,Material> signMaterials=new Dictionary<Color,Material>();
        private Material Sign(Color c,bool glowing=true){if(!signMaterials.TryGetValue(c,out var m))signMaterials.Add(c,m=ArcadeArt.Material(c,glowing));return m;}

        public MazeIslandView(Transform parent,System.Func<string,Color,bool,Material> mat)
        {
            root=new GameObject("Island Maze").transform;root.SetParent(parent,false);
            lit=mat("mazelit",Color.white,false);glow=mat("mazeglow",Color.white,true);
            water=mat("mazesea",Ocean,false);
            water.SetFloat("_Gloss",.35f);water.SetFloat("_Rim",.08f);
            if(RLVisuals.Library!=null){RLVisuals.Detail(lit,RLVisuals.Library.Grass,.35f);lit.SetTexture("_NormalMap",RLVisuals.Library.GrassNormal);}
            chosen=mat("mazechoice",ArcadeArt.Gold,true);other=mat("mazeother",ArcadeArt.ColorFrom("#7FA6C8"),true);
            var sea=ArcadeArt.Shape(root,"Sea",PrimitiveType.Quad,water,new Vector3(0,-Cliff+.6f,0),new Vector3(2400,2400,1));
            sea.transform.localRotation=Quaternion.Euler(90,0,0);
            litMesh=new Mesh{name="Island",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
            glowMesh=new Mesh{name="Island lights",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
            ArcadeMesh.Attach(root,"Island body",litMesh,lit);
            ArcadeMesh.Attach(root,"Island lights",glowMesh,glow);
            arrows=new GameObject("Junction choice").transform;arrows.SetParent(root,false);
            var shape=ArrowMesh();
            for(var i=0;i<2;i++)
            {
                arrow[i]=new GameObject(i==0?"Left choice":"Right choice",typeof(MeshFilter),typeof(MeshRenderer)).transform;
                arrow[i].SetParent(arrows,false);arrow[i].GetComponent<MeshFilter>().sharedMesh=shape;
            }
            root.gameObject.SetActive(false);
        }

        public bool Visible{get=>root.gameObject.activeSelf;set=>root.gameObject.SetActive(value);}

        public void Prepare(int value)
        {
            if(level==value)return;
            var maze=new MazeRun();maze.Start(value);Build(maze);
        }

        public void Render(MazeRun maze,Transform car,float carZ)
        {
            if(maze.Roads.Count==0){Visible=false;return;}
            if(level!=maze.Level||roadCount!=maze.Roads.Count)Build(maze);
            Visible=true;
            var p=maze.Position(out var f);
            var look=p+f*5;
            root.localPosition=new Vector3(-look.x,0,carZ-look.y);
            var lost=maze.Phase==MazePhase.Lost&&(maze.Reason==MazeEnd.DeadEnd||maze.Reason==MazeEnd.Loop||maze.Reason==MazeEnd.Walls);
            car.localPosition=root.localPosition+new Vector3(p.x,RoadHeight,p.y);
            var shake=lost?Mathf.Sin(maze.ResultTime*50)*Mathf.Max(0,1-maze.ResultTime)*8:0;
            car.localRotation=Quaternion.Euler(0,Mathf.Atan2(f.x,f.y)*Mathf.Rad2Deg+maze.Heading+shake,0);
            var j=maze.Upcoming;
            var show=j!=null&&maze.Phase==MazePhase.Playing&&maze.ToJunction<MazeRun.DecisionRange*1.8f;
            arrows.gameObject.SetActive(show);
            if(!show)return;
            for(var i=0;i<2;i++)
            {
                var side=i==0?-1:1;var road=maze.Roads[j.Exit(side)];
                var at=road.At(12,out var dir);
                var pick=maze.Choice==side;
                arrow[i].localPosition=new Vector3(at.x,RoadHeight+.12f+(pick?.05f*Mathf.Sin(maze.Age*9):0),at.y);
                arrow[i].localRotation=Quaternion.Euler(0,Mathf.Atan2(dir.x,dir.y)*Mathf.Rad2Deg,0);
                arrow[i].localScale=Vector3.one*(pick?1.15f:.8f);
                arrow[i].GetComponent<MeshRenderer>().sharedMaterial=pick?chosen:other;
            }
        }

        private static Mesh ArrowMesh()
        {
            var m=new ArcadeMesh();
            for(var k=0;k<2;k++)Chevron(m,new Vector3(0,0,-1.6f+k*2.2f),Vector3.forward,Vector3.right,2.1f,.55f,Color.white);
            return m.Bake("Choice arrow");
        }

        // Upward quad from four corners in left-start, right-start, right-end, left-end order.
        private static void Up(ArcadeMesh m,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color)
        {
            if(Vector3.Dot(Vector3.Cross(b-a,d-a),Vector3.up)>0)m.Panel(a,d,c,b,color);else m.Panel(a,b,c,d,color);
        }
        private static void Face(ArcadeMesh m,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 outward,Color color)
        {
            if(Vector3.Dot(Vector3.Cross(b-a,d-a),outward)>0)m.Panel(a,d,c,b,color);else m.Panel(a,b,c,d,color);
        }
        private static void Chevron(ArcadeMesh m,Vector3 tip,Vector3 forward,Vector3 right,float span,float thick,Color color)
        {
            for(var s=-1;s<=1;s+=2)
            {
                var outer=tip-forward*span*.6f+right*s*span*.5f;
                var a=tip;var b=tip-forward*thick;var c=outer-forward*thick;var d=outer;
                Up(m,a,b,c,d,color);
            }
        }

        private static Vector3 V(Vector2 p,float y)=>new Vector3(p.x,y,p.y);

        private void Build(MazeRun maze)
        {
            level=maze.Level;roadCount=maze.Roads.Count;
            if(signs!=null)ArcadeArt.Remove(signs.gameObject);
            signs=new GameObject("Signs").transform;signs.SetParent(root,false);
            var body=new ArcadeMesh();var lights=new ArcadeMesh();
            var rng=new System.Random(maze.Level*131+5);
            float R()=>(float)rng.NextDouble();
            var segments=new List<(Vector2 a,Vector2 b)>();
            var half=MazeRun.RoadWidth*.5f;
            void Ribbon(MazeRoad road,float from,float to,bool edges,bool fork)
            {
                var pts=road.Points;var along=road.Along;
                for(var i=1;i<pts.Length;i++)
                {
                    if(along[i]<from||along[i-1]>to)continue;
                    var a=pts[i-1];var b=pts[i];var d=b-a;if(d.sqrMagnitude<.0001f)continue;
                    var fa=Tangent(pts,i-1);var fb=Tangent(pts,i);
                    var ra=new Vector2(fa.y,-fa.x)*half;var rb=new Vector2(fb.y,-fb.x)*half;
                    segments.Add((a,b));
                    Up(body,V(a-ra,RoadHeight),V(a+ra,RoadHeight),V(b+rb,RoadHeight),V(b-rb,RoadHeight),Asphalt);
                    for(var s=-1;s<=1;s+=2)
                    {
                        var oa=a+ra*s*1.02f;var ob=b+rb*s*1.02f;
                        Face(body,V(oa,RoadHeight),V(ob,RoadHeight),V(ob,-.2f),V(oa,-.2f),V(ra*s,0),Wall);
                        if(edges&&(!fork||along[i-1]>12))
                        {
                            var ia=a+ra*s*.86f;var ib=b+rb*s*.86f;var wa=a+ra*s*.96f;var wb=b+rb*s*.96f;
                            Up(lights,V(ia,RoadHeight+.03f),V(wa,RoadHeight+.03f),V(wb,RoadHeight+.03f),V(ib,RoadHeight+.03f),ArcadeArt.White);
                        }
                    }
                }
                if(!edges)return;
                for(var s=fork?14f:5f;s<Mathf.Min(to,road.Length)-3;s+=9)
                {
                    var p=road.At(s,out var f);var r=new Vector2(f.y,-f.x);
                    Chevron(lights,V(p,RoadHeight+.04f),V(f,0),V(r,0),2.4f,.5f,ChevronBlue);
                }
            }
            for(var i=0;i<maze.Roads.Count;i++)
            {
                var road=maze.Roads[i];
                Ribbon(road,0,road.Drawn,true,road.Kind!=MazeRoadKind.Start);
                if(road.Boost)BoostPad(lights,road);
                if(road.Kind==MazeRoadKind.DeadEnd)Barrier(body,lights,road);
            }
            foreach(var coast in maze.Coasts)if(coast!=null)Ribbon(coast,0,coast.Length,true,false);
            var finishRoad=new List<Vector2>{maze.Finish,maze.Finish+Vector2.up*22};
            var stub=new MazeRoad(MazeRoadKind.Finish,finishRoad);Ribbon(stub,0,stub.Length,true,false);
            Island(body,maze.Bounds,R);
            bool Clear(Vector2 p,float gap)
            {
                foreach(var s in segments)if(Distance(p,s.a,s.b)<half+gap)return false;
                return true;
            }
            var bounds=maze.Bounds;var used=new List<(Vector2 p,float r)>();
            bool Free(Vector2 p,float r){foreach(var u in used)if((u.p-p).sqrMagnitude<(u.r+r)*(u.r+r))return false;return true;}
            bool Inside(Vector2 p,float inset)=>Shore(bounds,p)>inset;
            var palette=new[]{ArcadeArt.ColorFrom("#3FA9FF"),ArcadeArt.ColorFrom("#FF4FB8"),ArcadeArt.ColorFrom("#FFB347"),ArcadeArt.Cyan,ArcadeArt.ColorFrom("#B98CFF")};
            var area=bounds.width*bounds.height;
            var buildings=Mathf.RoundToInt(area/1100);
            for(var n=0;n<buildings*12&&buildings>0;n++)
            {
                var p=new Vector2(Mathf.Lerp(bounds.xMin,bounds.xMax,R()),Mathf.Lerp(bounds.yMin,bounds.yMax,R()));
                var size=4+R()*4;
                if(!Inside(p,size+3)||!Clear(p,size*.75f+2.5f)||!Free(p,size+2))continue;
                used.Add((p,size));buildings--;
                Building(body,lights,p,size,R,palette[rng.Next(palette.Length)]);
            }
            for(var n=0;n<2600;n++)
            {
                var p=new Vector2(Mathf.Lerp(bounds.xMin,bounds.xMax,R()),Mathf.Lerp(bounds.yMin,bounds.yMax,R()));
                var r=1.2f+R()*1.3f;
                if(!Inside(p,2.5f)||!Clear(p,r+1)||!Free(p,r*.6f))continue;
                used.Add((p,r*.6f));Tree(body,p,r,R);
            }
            for(int n=0,boats=0;n<200&&boats<14;n++)
            {
                var a=R()*Mathf.PI*2;var dist=1.05f+R()*.6f;
                var p=bounds.center+new Vector2(Mathf.Cos(a)*bounds.width*.5f*dist,Mathf.Sin(a)*bounds.height*.5f*dist);
                if(Shore(bounds,p)>-8)continue;
                Boat(body,lights,p,R()*360,R);boats++;
            }
            body.Bake("Island",litMesh,true);lights.Bake("Island lights",glowMesh);
            litMesh.RecalculateBounds();glowMesh.RecalculateBounds();
            Signs(maze);
        }

        private static Vector2 Tangent(Vector2[] p,int i)
        {
            var a=p[Mathf.Max(0,i-1)];var b=p[Mathf.Min(p.Length-1,i+1)];
            var d=b-a;return d.sqrMagnitude<.0001f?Vector2.up:d.normalized;
        }
        private static float Distance(Vector2 p,Vector2 a,Vector2 b)
        {
            var ab=b-a;var t=Mathf.Clamp01(Vector2.Dot(p-a,ab)/Mathf.Max(.0001f,ab.sqrMagnitude));
            return Vector2.Distance(p,a+ab*t);
        }

        // Signed distance inside the rounded-rectangle shore (positive inland).
        private static float Shore(Rect b,Vector2 p)
        {
            var corner=Mathf.Min(b.width,b.height)*.22f;
            var q=new Vector2(Mathf.Abs(p.x-b.center.x),Mathf.Abs(p.y-b.center.y))-(b.size*.5f-Vector2.one*corner);
            var outside=new Vector2(Mathf.Max(q.x,0),Mathf.Max(q.y,0)).magnitude+Mathf.Min(Mathf.Max(q.x,q.y),0);
            return corner-outside;
        }

        private static void Island(ArcadeMesh m,Rect b,System.Func<float> R)
        {
            const int count=120;
            var ring=new Vector2[count];var seed=R()*10;
            var corner=Mathf.Min(b.width,b.height)*.22f;
            for(var i=0;i<count;i++)
            {
                // Walk the rounded rectangle outline by angle, then roughen it.
                var a=i/(float)count*Mathf.PI*2;var dir=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                var lo=0f;var hi=Mathf.Max(b.width,b.height);
                for(var k=0;k<24;k++){var mid=(lo+hi)*.5f;if(Shore(b,b.center+dir*mid)>0)lo=mid;else hi=mid;}
                var wobble=1+.025f*Mathf.Sin(a*7+seed)+.018f*Mathf.Sin(a*13-seed*2);
                ring[i]=b.center+dir*lo*wobble;
            }
            var centre=V(b.center,0);
            for(var i=0;i<count;i++)
            {
                var a=ring[i];var c=ring[(i+1)%count];
                Up(m,centre,V(a,0),V(c,0),centre,Grass);
                var outA=(a-b.center).normalized;var outC=(c-b.center).normalized;
                var mid=-Cliff*.55f;
                var ja=1.6f+Mathf.Sin(i*2.3f+seed)*.9f;var jc=1.6f+Mathf.Sin((i+1)*2.3f+seed)*.9f;
                Face(m,V(a,0),V(c,0),V(c+outC*jc,mid),V(a+outA*ja,mid),V(outA+outC,0),i%3==0?RockDark:Rock);
                Face(m,V(a+outA*ja,mid),V(c+outC*jc,mid),V(c+outC*(jc+1.4f),-Cliff),V(a+outA*(ja+1.4f),-Cliff),V(outA+outC,0),i%2==0?RockDark:Rock);
                Face(m,V(a+outA*.2f,.25f),V(c+outC*.2f,.25f),V(c+outC*.6f,-.6f),V(a+outA*.6f,-.6f),V(outA+outC,0),ArcadeArt.ColorFrom("#2F6E2C"));
            }
        }

        private static void Tree(ArcadeMesh m,Vector2 p,float r,System.Func<float> R)
        {
            var greens=new[]{"#2E7D32","#3C9A3A","#1F5E2A","#4FAE48","#27693A"};
            var c=ArcadeArt.ColorFrom(greens[Mathf.Min(greens.Length-1,(int)(R()*greens.Length))]);
            var h=r*(1.6f+R()*1.2f);
            m.Box(ArcadeArt.ColorFrom("#5A3E2A"),V(p,h*.18f),new Vector3(.35f,h*.36f,.35f));
            if(R()<.55f)
            {
                m.Round(c,V(p,h*.25f),new Vector3(r,h*.8f,r),7,(0,1f),(.55f,.55f),(1,.03f));
            }
            else m.Oval(c,V(p,h*.6f),new Vector3(r,h*.45f,r));
        }

        private static void Building(ArcadeMesh m,ArcadeMesh lights,Vector2 p,float size,System.Func<float> R,Color window)
        {
            var tall=R()<.35f;var height=tall?14+R()*12:5+R()*6;
            var w=size*(tall?.8f:1.1f);var d=size*(tall?.8f:.9f);
            var bodyColor=ArcadeArt.ColorFrom(R()<.5f?"#1F2C48":"#2A3550");
            m.Box(bodyColor,V(p,height*.5f),new Vector3(w,height,d));
            m.Box(ArcadeArt.ColorFrom("#3A4766"),V(p,height+.25f),new Vector3(w*1.05f,.5f,d*1.05f));
            var floors=Mathf.FloorToInt(height/2.2f);
            for(var f=0;f<floors;f++)
            {
                var y=1.2f+f*2.2f;if(y>height-.8f)break;
                if(R()<.12f)continue;
                var lit=window;lit.a=1;
                var hw=w*.5f+.03f;var hd=d*.5f+.03f;
                Face(lights,new Vector3(p.x-w*.4f,y,p.y-hd),new Vector3(p.x+w*.4f,y,p.y-hd),new Vector3(p.x+w*.4f,y+.9f,p.y-hd),new Vector3(p.x-w*.4f,y+.9f,p.y-hd),Vector3.back,lit);
                Face(lights,new Vector3(p.x-hw,y,p.y+d*.4f),new Vector3(p.x-hw,y,p.y-d*.4f),new Vector3(p.x-hw,y+.9f,p.y-d*.4f),new Vector3(p.x-hw,y+.9f,p.y+d*.4f),Vector3.left,lit);
                Face(lights,new Vector3(p.x+hw,y,p.y-d*.4f),new Vector3(p.x+hw,y,p.y+d*.4f),new Vector3(p.x+hw,y+.9f,p.y+d*.4f),new Vector3(p.x+hw,y+.9f,p.y-d*.4f),Vector3.right,lit);
            }
            var top=height+.5f;
            if(!tall&&R()<.45f)
            {
                // Rooftop helipad: dark pad, white H and a light ring.
                var r=Mathf.Min(w,d)*.42f;
                m.Round(ArcadeArt.ColorFrom("#27324A"),V(p,top),new Vector3(r,.15f,r),16,(0,1f),(1,1f));
                lights.Box(ArcadeArt.White,V(p+new Vector2(-r*.35f,0),top+.2f),new Vector3(r*.14f,.05f,r*.9f));
                lights.Box(ArcadeArt.White,V(p+new Vector2(r*.35f,0),top+.2f),new Vector3(r*.14f,.05f,r*.9f));
                lights.Box(ArcadeArt.White,V(p,top+.2f),new Vector3(r*.7f,.05f,r*.14f));
                for(var k=0;k<8;k++){var a=k*Mathf.PI/4;lights.Box(window,V(p+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r*1.02f,top+.2f),Vector3.one*.25f);}
            }
            else if(tall)
            {
                lights.Box(window,V(p,top+.2f),new Vector3(w*.9f,.25f,d*.9f));
                if(R()<.5f){m.Box(ArcadeArt.ColorFrom("#9AA6B8"),V(p,top+2),new Vector3(.18f,4,.18f));lights.Box(ArcadeArt.ColorFrom("#FF4A6A"),V(p,top+4.1f),Vector3.one*.45f);}
            }
        }

        private static void Boat(ArcadeMesh m,ArcadeMesh lights,Vector2 p,float yaw,System.Func<float> R)
        {
            var q=Quaternion.Euler(0,yaw,0);var y=-Cliff+.75f;
            var basePoint=new Vector3(p.x,y,p.y);
            var l=3+R()*3;
            m.Round(ArcadeArt.White,basePoint,new Vector3(l*.2f,.7f,l*.5f),8,(0,.7f),(1,1f));
            m.Box(ArcadeArt.ColorFrom("#D8E4F0"),basePoint+Vector3.up*.9f,new Vector3(l*.25f,.6f,l*.35f));
            var back=q*Vector3.back;var side=q*Vector3.right;
            for(var s=-1;s<=1;s+=2)
                lights.Streak(basePoint+q*new Vector3(s*l*.18f,-.15f,-l*.45f)+back*l*2.6f+side*s*l*.6f,basePoint+q*new Vector3(s*l*.18f,-.15f,-l*.45f),Vector3.up*.02f+side*.25f,new Color(.85f,.95f,1,.8f));
        }

        private static void BoostPad(ArcadeMesh lights,MazeRoad road)
        {
            for(var k=0;k<3;k++)
            {
                var p=road.At(road.BoostAt-3+k*2.2f,out var f);var r=new Vector2(f.y,-f.x);
                Chevron(lights,V(p,RoadHeight+.07f),V(f,0),V(r,0),4.6f,.75f,k%2==0?ArcadeArt.Cyan:ArcadeArt.Magenta);
            }
            var c=road.At(road.BoostAt-1,out var g);var side=new Vector2(g.y,-g.x);
            for(var s=-1;s<=1;s+=2)lights.Box(ArcadeArt.Cyan,V(c+side*s*(MazeRun.RoadWidth*.5f-.2f),RoadHeight+.25f),new Vector3(.3f,.4f,.3f));
        }

        private static void Barrier(ArcadeMesh body,ArcadeMesh lights,MazeRoad road)
        {
            var p=road.At(road.Length,out var f);var r=new Vector2(f.y,-f.x);
            var half=MazeRun.RoadWidth*.5f;
            // Red and white striped board across the road end, with its top facing the camera above.
            for(var k=0;k<7;k++)
            {
                var a=p+r*(-half+k*MazeRun.RoadWidth/7);var b=a+r*MazeRun.RoadWidth/7;
                var color=k%2==0?ArcadeArt.ColorFrom("#E8303F"):ArcadeArt.White;
                Face(lights,V(a,RoadHeight),V(b,RoadHeight),V(b,RoadHeight+1.4f),V(a,RoadHeight+1.4f),V(-f,0),color);
                Up(body,V(a,RoadHeight+1.4f),V(b,RoadHeight+1.4f),V(b+f*.5f,RoadHeight+1.4f),V(a+f*.5f,RoadHeight+1.4f),color);
            }
            for(var s=-1;s<=1;s+=2)lights.Box(ArcadeArt.ColorFrom("#FF3B4E"),V(p+r*s*(half+.4f),RoadHeight+1.9f),Vector3.one*.6f);
            Up(body,V(p-r*half,RoadHeight),V(p+r*half,RoadHeight),V(p+r*half+f*3,RoadHeight),V(p-r*half+f*3,RoadHeight),Wall);
        }

        private void Signs(MazeRun maze)
        {
            var start=maze.StartPoint+Vector2.down*12;
            var board=Board("START",ArcadeArt.ColorFrom("#1FA34A"),ArcadeArt.Gold,new Vector3(start.x,4.2f,start.y),new Vector2(9,3));
            board.localRotation=Quaternion.Euler(38,0,0);
            var finish=maze.Finish;
            var postMat=Sign(ArcadeArt.ColorFrom("#C9D3E0"),false);
            for(var s=-1;s<=1;s+=2)ArcadeArt.Shape(signs,"Finish post",PrimitiveType.Cube,postMat,new Vector3(finish.x+s*(MazeRun.RoadWidth*.5f+.6f),RoadHeight+3,finish.y),new Vector3(.5f,6,.5f));
            var banner=new GameObject("Finish banner").transform;banner.SetParent(signs,false);
            banner.localPosition=new Vector3(finish.x,RoadHeight+6.6f,finish.y);banner.localRotation=Quaternion.Euler(30,0,0);
            var black=Sign(ArcadeArt.ColorFrom("#101418"));var white=Sign(ArcadeArt.White);
            const int cols=12,rows=3;var cell=(MazeRun.RoadWidth+2)/cols;
            for(var x=0;x<cols;x++)for(var y=0;y<rows;y++)
                ArcadeArt.Shape(banner,"Check",PrimitiveType.Quad,(x+y)%2==0?black:white,new Vector3((x-(cols-1)*.5f)*cell,(y-(rows-1)*.5f)*cell-1.1f,0),new Vector3(cell,cell,1));
            var label=Board("FINISH",ArcadeArt.White,ArcadeArt.ColorFrom("#101418"),Vector3.zero,new Vector2(8,1.9f),banner,ArcadeArt.ColorFrom("#101418"));
            label.localPosition=new Vector3(0,1.1f,0);label.localRotation=Quaternion.identity;
            var line=ArcadeArt.Shape(signs,"Finish line",PrimitiveType.Quad,white,new Vector3(finish.x,RoadHeight+.06f,finish.y),new Vector3(MazeRun.RoadWidth,1.2f,1));
            line.transform.localRotation=Quaternion.Euler(90,0,0);
        }

        private Transform Board(string text,Color face,Color frame,Vector3 at,Vector2 size,Transform parent=null,Color? ink=null)
        {
            var t=new GameObject(text+" sign").transform;t.SetParent(parent??signs,false);t.localPosition=at;
            ArcadeArt.Shape(t,"Frame",PrimitiveType.Quad,Sign(frame),new Vector3(0,0,.02f),new Vector3(size.x+.5f,size.y+.5f,1));
            ArcadeArt.Shape(t,"Face",PrimitiveType.Quad,Sign(face),Vector3.zero,new Vector3(size.x,size.y,1));
            if(parent==null)ArcadeArt.Shape(t,"Post",PrimitiveType.Cube,Sign(ArcadeArt.ColorFrom("#56606E"),false),new Vector3(0,-size.y*.5f-1.6f,.3f),new Vector3(.4f,3.2f,.4f));
            var label=new GameObject("Label",typeof(TextMesh),typeof(MeshRenderer));label.transform.SetParent(t,false);
            label.transform.localPosition=new Vector3(0,0,-.03f);
            var mesh=label.GetComponent<TextMesh>();mesh.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.GetComponent<MeshRenderer>().sharedMaterial=mesh.font.material;
            mesh.fontSize=96;mesh.characterSize=size.y*.09f;mesh.fontStyle=FontStyle.Bold;mesh.anchor=TextAnchor.MiddleCenter;mesh.alignment=TextAlignment.Center;
            mesh.text=text;mesh.color=ink??ArcadeArt.White;
            return t;
        }
    }
}
