using UnityEngine;
using static TurboVerse.ArcadeArt;
using static TurboVerse.BonusLane;

namespace TurboVerse
{
    // Bake once per course. Only the fork's transform moves with the authored road.
    internal sealed class BonusLaneView
    {
        private static readonly Color Amber=ColorFrom("#FFB21F"),Stone=ColorFrom("#344960"),Deck=ColorFrom("#0B1530");
        private readonly Transform root,hyper;
        private readonly Material light=Material(Color.white,true),glow=Material(Color.white,true,true),stone;
        private readonly Material concrete=TunnelKit.ConcreteMaterial(),metal=Material(Color.white);
        private readonly System.Collections.Generic.List<Transform> fans=new System.Collections.Generic.List<Transform>();
        private readonly Transform fanRoot;
        private readonly Mesh shell=new Mesh(),asphalt=new Mesh(),walls=new Mesh(),rails=new Mesh(),lights=new Mesh(),pad=new Mesh(),floor=new Mesh();
        private readonly Mesh tunnel=new Mesh(),trails=new Mesh(),hyperRoad=new Mesh();
        private BonusLane lane;
        private Station Gate=>lane.Path[lane.Path.Count-1];

        public BonusLaneView(Transform parent,Material road,Material barrier,Material rock)
        {
            root=new GameObject("Bonus lane").transform;root.SetParent(parent,false);
            hyper=new GameObject("Hyperspeed").transform;hyper.SetParent(root,false);
            light.SetFloat("_Cull",0);
            glow.SetFloat("_Fog",0);
            stone=new Material(rock);stone.SetFloat("_Cull",0);
            ArcadeMesh.Attach(root,"Single lane",asphalt,road);
            ArcadeMesh.Attach(root,"Bore and deck",walls,stone);
            ArcadeMesh.Attach(root,"Concrete tunnel",shell,concrete);
            fanRoot=new GameObject("Jet fans").transform;fanRoot.SetParent(root,false);
            ArcadeMesh.Attach(root,"Slip barriers",rails,barrier);
            ArcadeMesh.Attach(root,"Lane lights",lights,light);
            ArcadeMesh.Attach(root,"Entry floor speed markers",floor,light);
            ArcadeMesh.Attach(root,"Boost pad",pad,glow);
            ArcadeMesh.Attach(hyper,"Portal and rings",tunnel,light);
            ArcadeMesh.Attach(hyper,"Speed trails",trails,glow);
            ArcadeMesh.Attach(hyper,"Hyper lane",hyperRoad,road);
            root.gameObject.SetActive(false);
        }

        public void SetLane(BonusLane value)
        {
            root.gameObject.SetActive(false);
            lane=value;
            if(lane==null)return;
            var road=new ArcadeMesh();var body=new ArcadeMesh();var rim=new ArcadeMesh();
            var marks=new ArcadeMesh();var effect=new ArcadeMesh();var cast=new ArcadeMesh();
            fans.Clear();
            for(var i=fanRoot.childCount-1;i>=0;i--)Remove(fanRoot.GetChild(i).gameObject);
            for(int i=0;i<lane.Path.Count-1;i++)Surface(road,lane.Path[i],lane.Path[i+1]);
            FloorMarkers();
            Boost(marks,effect);
            if(lane.Space)Ramp(body,rim,marks);
            else
            {
                Bore(body,cast,marks);
                Hyperspeed();
            }
            cast.Bake("Concrete tunnel",shell);
            road.Bake("Single lane",asphalt);
            body.Bake("Bore and deck",walls,true);
            rim.Bake("Slip barriers",rails);
            marks.Bake("Lane lights",lights);
            effect.Bake("Boost pad",pad);
        }

        public void Render(MovingRoad road,RaceSimulation race)
        {
            var show=lane!=null&&race!=null&&race.World==lane.World&&
                (race.OnEntryLane||race.Distance>=lane.Start-175&&race.Distance<=lane.Start+(lane.Space?160:110));
            root.gameObject.SetActive(show);
            if(!show)return;
            road.Place(root,lane.Start,0,0);
            hyper.gameObject.SetActive(!lane.Space&&race.OnEntryLane&&race.EntryDistance>=lane.BendAt);
            TunnelKit.Spin(fans,race.VisualTime);
        }

        public void Follow(RaceSimulation race,Transform car,Transform rig,bool cockpit)
        {
            var s=race.EntryDistance;
            var pose=lane.Sample(s);
            var position=pose.P+pose.R*race.EntryOffset;
            car.SetPositionAndRotation(root.TransformPoint(position),root.rotation*Quaternion.LookRotation(pose.F,pose.N));
            if(cockpit)
            {
                rig.SetPositionAndRotation(car.position+car.up*1.3f,car.rotation);
                return;
            }
            var chase=lane.Sample(s-7.3f);
            var eye=chase.P+chase.N*2.05f+chase.R*race.EntryOffset*.65f;
            var ahead=lane.Sample(s+4);
            var forward=ahead.P-chase.P+ahead.R*race.EntryOffset*.35f;
            rig.SetPositionAndRotation(root.TransformPoint(eye),root.rotation*Quaternion.LookRotation(forward));
        }

        private void Surface(ArcadeMesh mesh,Station a,Station b)
        {
            // Sample only the outer strips of the four-lane texture, without its lane dividers.
            for(int side=-1;side<=1;side+=2)
            {
                var p=a.P+a.N*.025f;var q=b.P+b.N*.025f;
                var edge=side==-1?0f:1f;var mid=edge-side*.125f;
                // On two-lane roads the slip lane overlaps the centre until the split opens.
                var narrowFork=side!=lane.Side&&lane.RoadHalf<Width;
                float Edge(float s)=>narrowFork?Mathf.Lerp(edge-side*.055f,edge,Mathf.InverseLerp(14,24,s)):edge;
                mesh.Panel(p,p+a.R*(side*Half),q+b.R*(side*Half),q,Color.white,
                    new Vector2(mid,a.S/13),new Vector2(Edge(a.S),a.S/13),new Vector2(Edge(b.S),b.S/13),new Vector2(mid,b.S/13));
            }
        }

        private static void Arrows(ArcadeMesh mesh,Vector3 centre,Vector3 forward,Vector3 across,Color tint)
        {
            for(int n=-1;n<=1;n+=2)
            for(int side=-1;side<=1;side+=2)
            {
                var tip=centre+forward*(.22f+n*.19f);
                var end=tip+side*across*.5f-forward*.39f;
                mesh.Panel(tip,end,end-forward*.16f,tip-forward*.16f,tint);
            }
        }

        private void FloorMarkers()
        {
            var mesh=new ArcadeMesh();
            var approach=lane.Space?ColorFrom("#D987EC"):ColorFrom("#FFC16B");
            var end=lane.Gate;
            void Strip(float start,float finish,float inner,float outer,Color tint)
            {
                var a=lane.Sample(start);var b=lane.Sample(finish);
                var p=a.P+a.N*.064f;var q=b.P+b.N*.064f;
                mesh.Panel(p+a.R*inner,p+a.R*outer,q+b.R*outer,q+b.R*inner,tint);
            }
            for(var s=0f;s<end-.6f;s+=3.4f)
            {
                var boosted=s>=lane.BoostAt;
                var finish=Mathf.Min(end,s+.55f);
                if(!boosted)finish=Mathf.Min(finish,lane.BoostAt);
                var tint=boosted?ColorFrom("#8CEAFF"):approach;
                Strip(s,finish,-Half+.14f,-Half+.88f,tint);
                Strip(s,finish,Half-.88f,Half-.14f,tint);
                if(!boosted)Strip(s,finish,-.25f,.25f,Color.Lerp(tint,White,.45f));
            }
            mesh.Bake("Entry floor speed markers",floor);
        }

        private void Boost(ArcadeMesh marks,ArcadeMesh effect)
        {
            var length=lane.Space?16:14;
            for(int i=0;i<length;i++)
            {
                var a=lane.Sample(lane.BoostAt+i);var b=lane.Sample(a.S+1);
                var p=a.P+a.N*.05f;var q=b.P+b.N*.05f;
                effect.Panel(p-2*a.R,p+2*a.R,q+2*b.R,q-2*b.R,new Color(0,.9f,1,.28f));
                for(int side=-1;side<=1;side+=2)
                    marks.Panel(p+side*2*a.R,p+side*1.84f*a.R,q+side*1.84f*b.R,q+side*2*b.R,Cyan);
                if(i%3==1)Arrows(marks,p+a.N*.025f,a.F*2.4f,a.R*3.4f,Cyan);
            }
        }

        private void Bore(ArcadeMesh body,ArcadeMesh cast,ArcadeMesh marks)
        {
            var side=lane.Side;
            var nose=lane.Path[lane.Nose];
            const float radius=Half+.6f,spring=5,crown=8.5f,tile=TunnelKit.Tile;
            var width=lane.RoadHalf+.6f;
            var shoulder=ColorFrom("#1E2A38");
            var inset=Vector3.up*.012f;var up=Vector3.up;
            var rib=Color.Lerp(TunnelKit.Concrete,TunnelKit.Plinth,.3f);
            void Concrete(Vector3 a,Vector3 b,Vector3 c,Vector3 e,float sa,float sb,float va,float vb,Color tint)=>
                cast.Panel(a,b,c,e,tint,new Vector2(sa/tile,va/tile),new Vector2(sb/tile,va/tile),new Vector2(sb/tile,vb/tile),new Vector2(sa/tile,vb/tile));
            void Wall(Vector3 a,Vector3 b,float sa,float sb,float top=8)
            {
                Concrete(a-up*.2f,b-up*.2f,b+up,a+up,sa,sb,-.2f,1,TunnelKit.Plinth);
                Concrete(a+up,b+up,b+up*top,a+up*top,sa,sb,1,top,TunnelKit.Concrete);
            }
            Vector3 Main(int d,float across)=>lane.Main(d,across);
            // The through road runs in a cast arch: straight walls to the springing line, then an elliptical vault.
            var profile=TunnelKit.Profile(width,spring,crown,16);
            for(int d=-10;d<69;d++)
            {
                var opening=d>=0&&d<lane.Nose;
                for(int j=0;j<profile.Count-1;j++)
                {
                    var p=profile[j];var q=profile[j+1];
                    var wall=Mathf.Approximately(p.across,q.across);
                    if(wall&&opening&&Mathf.Sign(p.across)==side)continue;
                    var tint=wall&&Mathf.Max(p.up,q.up)<=1.01f?TunnelKit.Plinth:d%8==0&&!wall?rib:TunnelKit.Concrete;
                    Concrete(Main(d,p.across)+up*p.up,Main(d+1,p.across)+up*p.up,Main(d+1,q.across)+up*q.up,Main(d,q.across)+up*q.up,
                        d,d+1,p.arc,q.arc,tint);
                }
                // A header beam carries the vault across the mouth of the slip bore.
                if(opening)Concrete(Main(d,side*width)+up*spring,Main(d+1,side*width)+up*spring,
                    Main(d+1,side*width)+up*8,Main(d,side*width)+up*8,d,d+1,spring,8,rib);
            }
            float Lift(float across)=>spring+(crown-spring)*Mathf.Sqrt(1-across*across/(width*width));
            for(int d=6;d<66;d+=24)
            {
                var forward=Main(d+1,0)-Main(d,0);
                for(int dir=-1;dir<=1;dir+=2)
                {
                    var across=dir*Mathf.Min(1.7f,width*.3f);
                    fans.Add(TunnelKit.Fan(fanRoot,metal,Main(d,across)+up*(Lift(across)-1.25f),Quaternion.LookRotation(forward,up)));
                }
            }
            float Spring(Station p)=>Mathf.SmoothStep(1.6f,2.5f,Mathf.InverseLerp(0,16,lane.Gate-p.S));
            Vector3 Roof(Station p,float angle,float r)=>p.P+p.R*(Mathf.Cos(angle)*r)+p.N*(Spring(p)+Mathf.Sin(angle)*r);
            for(int i=0;i<lane.Path.Count-1;i++)
            {
                var a=lane.Path[i];var b=lane.Path[i+1];
                var outer=a.P+side*radius*a.R;var next=b.P+side*radius*b.R;
                var inner=a.P-side*radius*a.R;var nextInner=b.P-side*radius*b.R;
                body.Panel(outer+inset,next+inset,b.P+side*Half*b.R+inset,a.P+side*Half*a.R+inset,shoulder);
                if(i<lane.Nose)
                {
                    Wall(outer,next,a.S,b.S);
                    var roof=up*7.99f;
                    Concrete(outer+roof,next+roof,Main(i+1,side*width)+roof,Main(i,side*width)+roof,a.S,b.S,0,width,TunnelKit.Concrete);
                    // The branch overlaps the through lane until its inner edge clears the kerb.
                    var edge=Main(i,side*width);var edgeNext=Main(i+1,side*width);
                    var p=a.P-side*Half*a.R;var q=b.P-side*Half*b.R;
                    if(Vector3.Dot(q-edgeNext,side*b.R)>0)
                    {
                        if(Vector3.Dot(p-edge,side*a.R)<0)p=edge;
                        body.Panel(p+inset,q+inset,edgeNext+inset,edge+inset,shoulder);
                    }
                    continue;
                }
                for(int dir=-1;dir<=1;dir+=2)
                {
                    var p=a.P+dir*radius*a.R;var q=b.P+dir*radius*b.R;
                    Concrete(p-up*.2f,q-up*.2f,q+b.N,p+a.N,a.S,b.S,-.2f,1,TunnelKit.Plinth);
                    Concrete(p+a.N,q+b.N,q+b.N*Spring(b),p+a.N*Spring(a),a.S,b.S,1,Spring(a),TunnelKit.Concrete);
                }
                body.Panel(inner,nextInner,b.P-side*Half*b.R,a.P-side*Half*a.R,shoulder);
                var tint=Color.Lerp(Amber,Cyan,Mathf.InverseLerp(24,6,lane.Gate-a.S));
                for(int k=0;k<24;k++)
                {
                    var t=k*Mathf.PI/24;var u=(k+1)*Mathf.PI/24;
                    var p=Roof(a,t,radius);var q=Roof(a,u,radius);
                    var va=Spring(a)+t*radius;var vb=Spring(a)+u*radius;
                    Concrete(p,Roof(b,t,radius),Roof(b,u,radius),q,a.S,b.S,va,vb,Mathf.Repeat(a.S,6)<.8f?rib:TunnelKit.Concrete);
                    if(i==lane.Nose)Concrete(p,q,q+a.N*6,p+a.N*6,a.S,a.S+.01f,va,vb,rib);
                    if(k==3||k==20||k==11&&a.S%5<2)
                        marks.Panel(Roof(a,t,radius-.04f),Roof(b,t,radius-.04f),Roof(b,u,radius-.04f),Roof(a,u,radius-.04f),k==11?White:tint);
                }
                for(int dir=-1;dir<=1;dir+=2)
                {
                    var p=a.P+dir*(radius-.05f)*a.R+a.N*.35f;var q=b.P+dir*(radius-.05f)*b.R+b.N*.35f;
                    marks.Panel(p,q,q+b.N*.15f,p+a.N*.15f,Cyan);
                }
            }
            for(float s=nose.S+10;s<lane.Gate-12;s+=20)
            {
                var a=lane.Sample(s);
                fans.Add(TunnelKit.Fan(fanRoot,metal,a.P+a.N*(Spring(a)+radius-.82f),Quaternion.LookRotation(a.F,a.N),.6f));
            }
            var face=nose.P-side*radius*nose.R;var main=Main(lane.Nose,side*width);
            Wall(face,main,0,Vector3.Distance(face,main));
            for(int i=0;i<3;i++)
                Arrows(marks,(face+main)*.5f-nose.F*.15f+Vector3.up*(1+i*.8f),side*nose.R*.85f,Vector3.up*.62f,Amber);
            Arch(marks,nose.P+nose.N*Spring(nose)-nose.F*.04f,nose,radius,.16f,12,2,Amber,Amber);
            for(float s=lane.BendAt-6;s<lane.Gate-22;s+=2.6f)
            {
                var a=lane.Sample(s);
                Arrows(marks,a.P-side*(radius-.09f)*a.R+a.N*2.1f,a.F*1.9f,a.N*1.4f,Amber);
            }
        }

        private void Ramp(ArcadeMesh body,ArcadeMesh rim,ArcadeMesh marks)
        {
            for(int i=0;i<lane.Path.Count-1;i++)
            {
                var a=lane.Path[i];var b=lane.Path[i+1];
                for(int side=-1;side<=1;side+=2)
                {
                    if(side!=lane.Side&&i<lane.Nose)continue;
                    var p=a.P+side*(Half+.28f)*a.R;var q=b.P+side*(Half+.28f)*b.R;
                    var top=p+a.N*.69f+side*.18f*a.R;var end=q+b.N*.69f+side*.18f*b.R;
                    var u=a.S*1.5f/13;var v=b.S*1.5f/13;
                    rim.Panel(p-a.N*.15f,q-b.N*.15f,end,top,Color.white,
                        new Vector2(u,0),new Vector2(v,0),new Vector2(v,1),new Vector2(u,1));
                    rim.Panel(top,end,end+side*b.R*.31f,top+side*a.R*.31f,Color.white,
                        new Vector2(u,.88f),new Vector2(v,.88f),new Vector2(v,1),new Vector2(u,1));
                    body.Panel(p,q,q-b.N*1.45f,p-a.N*1.45f,Deck);
                    body.Panel(p-a.N*.02f,q-b.N*.02f,b.P-b.N*.02f,a.P-a.N*.02f,Deck);
                    marks.Panel(p-a.N*.3f,q-b.N*.3f,q-b.N*.43f,p-a.N*.43f,Cyan);
                }
                if(i>60&&i%5==0)Arrows(marks,a.P+a.N*.075f,a.F*2.6f,a.R*3.5f,Magenta);
            }
            var nose=lane.Path[lane.Nose];
            var centre=(nose.P-lane.Side*Half*nose.R+lane.Main(lane.Nose,lane.Side*lane.RoadHalf))*.5f;
            var left=centre-nose.R*.72f;var right=centre+nose.R*.72f;
            body.Panel(left,right,right+nose.N*1.1f,left+nose.N*1.1f,Deck);
            Arrows(marks,centre+nose.N*.6f-nose.F*.1f,lane.Side*nose.R*1.3f,nose.N*.9f,Magenta);
            Arch(marks,Gate.P,Gate,Half+1.1f,.42f,9,3,Magenta,Cyan);
        }

        private static void Arch(ArcadeMesh mesh,Vector3 centre,Station axis,float radius,float thickness,
            int count,float gap,Color first,Color second)
        {
            Vector3 Point(float degrees,float r)
            {
                var a=degrees*Mathf.Deg2Rad;
                return centre+r*(axis.R*Mathf.Cos(a)+axis.N*Mathf.Sin(a));
            }
            float span=180f/count;
            for(int k=0;k<count;k++)
            for(int j=0;j<3;j++)
            {
                var a=k*span+gap*.5f+(span-gap)*j/3;
                var b=a+(span-gap)/3;
                mesh.Panel(Point(a,radius-thickness),Point(b,radius-thickness),Point(b,radius),Point(a,radius),k%2==0?first:second);
            }
        }

        private void Hyperspeed()
        {
            var gate=Gate;var shell=new ArcadeMesh();var glowMesh=new ArcadeMesh();var road=new ArcadeMesh();
            var mint=ColorFrom("#27FFD6");var navy=ColorFrom("#020925").linear;var teal=ColorFrom("#06435B").linear;
            Vector3 Axis(float z)=>gate.P+gate.F*z+gate.N*.35f;
            Vector3 Radial(float a)=>gate.R*Mathf.Cos(a)+gate.N*Mathf.Sin(a);
            float Radius(float z)=>Mathf.SmoothStep(2.84f,5.4f,z/18);
            for(int z=0;z<240;z+=4)
            {
                Surface(road,lane.Sample(lane.Gate+z),lane.Sample(lane.Gate+z+4));
                var c0=Axis(z);var c1=Axis(z+4);
                var r0=Radius(z);var r1=Radius(z+4);
                for(int k=0;k<48;k++)
                {
                    var d0=Radial(k*Mathf.PI/24);var d1=Radial((k+1)*Mathf.PI/24);
                    shell.Panel(c0+d0*r0,c1+d0*r1,c1+d1*r1,c0+d1*r0,k%3==0?teal:navy);
                    if(k%2!=0)continue;
                    var edge=Radial(k*Mathf.PI/24+.009f);
                    shell.Panel(c0+d0*(r0-.04f),c1+d0*(r1-.04f),c1+edge*(r1-.04f),c0+edge*(r0-.04f),k%4==0?mint:Cyan);
                }
                for(int side=-1;side<=1;side+=2)
                {
                    var edge=gate.P+gate.F*z+gate.R*(side*Half)+gate.N*.04f;
                    var ahead=gate.F*4;var inward=-side*gate.R;
                    shell.Panel(edge,edge+ahead,edge+ahead+inward*.11f,edge+inward*.11f,Cyan);
                    glowMesh.Streak(edge+ahead*.5f+inward,edge+ahead*.5f,ahead*.5f,new Color(0,.9f,1,.48f));
                }
            }
            Arch(shell,Axis(239),gate,5.5f,5.5f,32,0,Cyan,Cyan);
            for(int z=-10;z<230;z+=z<2?3:8)
            {
                var r=Radius(z)-.05f;
                Arch(shell,Axis(z),gate,r,.21f,16,1.4f,White,mint);
                Arch(shell,Axis(z+.3f),gate,r-.25f,.045f,16,0,Cyan,Cyan);
                for(int i=1;i<=3;i++)
                {
                    var tint=new Color(0,1,.95f,.13f);
                    Arch(glowMesh,Axis(z-.03f),gate,r,.24f+i*.085f,16,0,tint,tint);
                }
            }
            var rng=new System.Random(7);float R()=>(float)rng.NextDouble();
            for(int i=0;i<1100;i++)
            {
                var a=R()*Mathf.PI*2;var z=12+R()*210;
                var offset=Radial(a)*(3.2f+R()*1.7f);
                glowMesh.Streak(Axis(z)+offset,Axis(z+6+R()*32)+offset,Radial(a+Mathf.PI*.5f)*(.008f+R()*.036f),
                    i%3==0?White:i%2==0?mint:Cyan);
            }
            shell.Bake("Hyperspeed tube",tunnel);
            glowMesh.Bake("Hyperspeed streaks",trails);
            road.Bake("Hyperspeed road",hyperRoad);
        }
    }
}
