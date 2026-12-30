using System.Collections.Generic;
using UnityEngine;
using static TurboVerse.ArcadeArt;

namespace TurboVerse
{
    internal sealed class Roadside
    {
        private readonly Transform root;
        private readonly MovingRoad road;
        private readonly List<Transform> junctions=new List<Transform>(), obstacles=new List<Transform>();
        private readonly List<Transform> splitSigns=new List<Transform>();
        private readonly Transform[] billboards=new Transform[6];
        private readonly int[] billboardStations=new int[6];
        private static readonly string[] Ads={"NITRO!","ORBIT","TURBO TIRES","GO FASTER","HYPER FUEL","COAST CLUB","MOUNTAIN","FULL THROTTLE","RACE DAY","NEON NIGHTS","AFTERBURN","DRIVE FREE"};
        private readonly Material structure=Material(ColorFrom("#31495A"),false), neon=Material(Cyan,true);
        private readonly Material direction=Material(White,true,true);
        private readonly Material gold=Material(Gold,true), red=Material(ColorFrom("#FF405B"),true);
        private readonly Material hay=Material(ColorFrom("#C68D37")), bands=Material(ColorFrom("#654829"));
        private readonly Material dark=Material(ColorFrom("#142035")), white=Material(White,true);
        private readonly Dictionary<string,Material> signs=new Dictionary<string,Material>();
        private readonly Dictionary<string,Material> openSigns=new Dictionary<string,Material>();
        private static readonly Dictionary<string,Material> lettering=new Dictionary<string,Material>();
        private static Font signFont;
        private static Mesh roundedPanel,roundedFrame;
        private static readonly Dictionary<string,Material> rims=new Dictionary<string,Material>();
        private readonly Transform finish, finishLabel,bonus;
        private int level;
        private string finishText;

        public Roadside(Transform parent,MovingRoad moving)
        {
            if(signFont==null)
            {
                signFont=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                signFont.RequestCharactersInTexture("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789!-",64,FontStyle.Bold);
            }
            road=moving;
            direction.mainTexture=OpenRoad.Texture("Arrow");
            roundedPanel??=ArcadeArt.RoundedPanel();roundedFrame??=ArcadeArt.RoundedPanel(true);
            foreach(var label in new[]{"TERRA","NEON","SLOW","FINISH"})
            {
                var art=OpenRoad.Surface(null);
                art.mainTexture=OpenRoad.Texture(label);
                openSigns.Add(label,art);
            }
            root=new GameObject("Roadside signs and obstacles").transform;root.SetParent(parent,false);
            for(var i=0;i<4;i++) junctions.Add(Gantry("Junction "+i));
            bonus=Gantry("Bonus gantry");
            bonus.gameObject.SetActive(false);
            for(var i=0;i<4;i++) obstacles.Add(Obstacle(i));
            for(var i=0;i<3;i++) splitSigns.Add(Warning("Split warning "+i));
            for(var i=0;i<billboards.Length;i++)billboards[i]=Billboard(i);
            finish=Gantry("Finish");finishLabel=Board(finish,"Finish line label","FINISH!",true);
            Sign("SPLIT AHEAD",false);Sign("CHOOSE LANE",false);Sign("CONGRATULATIONS",true);
            SetSign(finish.Find("World sign"),"FINISH!",true);
            finishLabel.localPosition=new Vector3(0,.16f,1.4f);
            finishLabel.localRotation=Quaternion.Euler(90,0,0);
            finishLabel.localScale=new Vector3(15,2.8f,1);
            for(var i=0;i<24;i++)
            {
                var tile=Shape(finish,"Finish tile",PrimitiveType.Cube,i%2==0?white:dark,new Vector3((i-11.5f)*.62f,.08f,0),new Vector3(.62f,.08f,1.1f));
                tile.transform.localPosition=new Vector3((i-11.5f)*.62f,.08f,.5f);
            }
        }

        public void SetLevel(int value)
        {
            level=value;finishText=null;
            for(var i=0;i<billboardStations.Length;i++)billboardStations[i]=-1;
            foreach(var obstacle in obstacles)
            {
                var sign=obstacle.Find("Sign");
                sign.localScale=Vector3.one;
                var board=sign.Find("SLOW");
                board.localPosition=new Vector3(1.3f,3.8f,-.2f);
                SetSign(board,"SLOW",false);
                var signal=obstacle.Find("Signal");
                for(int i=2;i<signal.childCount;i++)
                {
                    var bulb=signal.GetChild(i);
                    var p=bulb.localPosition;p.z=-.29f;bulb.localPosition=p;
                }
            }
            var gates=TrackSchedule.Get(value).Junctions;
            var lane=TrackSchedule.Get(value).Entry;
            bonus.gameObject.SetActive(false);
            if(lane!=null)
            {
                FitGantry(bonus,lane.RoadHalf*2);
                // Inside the tunnel, hang the board from the roof instead of using posts.
                for(int i=1;i<=4;i++)bonus.GetChild(i).gameObject.SetActive(lane.Space);
                var board=bonus.Find("World sign");
                board.localScale=new Vector3(7.2f,1.85f,1);
                board.localPosition=new Vector3(lane.Side*(lane.RoadHalf-3.6f),5.95f,-.53f);
                SetSign(board,lane.Name,true);
                var cue=bonus.Find("Lane cue");
                cue.gameObject.SetActive(true);
                cue.localPosition=new Vector3(lane.Centre,4.1f,-.55f);
            }
            for(int i=0;i<junctions.Count;i++)
                FitGantry(junctions[i],i<gates.Count?TrackSchedule.Width(gates[i].At,level):16);
            FitGantry(finish,TrackSchedule.Width(TrackSchedule.Length(level)-8,level));
            SetSign(finish.Find("World sign"),"FINISH!",true);
        }

        private Transform Billboard(int i)
        {
            var t=new GameObject("Billboard "+i).transform;t.SetParent(root,false);
            var ground=new GameObject("Ground mount").transform;ground.SetParent(t,false);
            for(var side=-1;side<=1;side+=2)
            {
                Box(ground,"Post",structure,new Vector3(side*2.1f,2,0),new Vector3(.28f,4,.35f));
                Box(ground,"Post stripe",gold,new Vector3(side*2.1f,2,-.2f),new Vector3(.09f,3.8f,.08f));
            }
            var floating=new GameObject("Jetpack mount").transform;floating.SetParent(t,false);
            for(var side=-1;side<=1;side+=2)
            {
                var stem=Shape(floating,"Jetpack stem",PrimitiveType.Cylinder,structure,new Vector3(side*2.7f,3.8f,.06f),new Vector3(.48f,1.05f,.48f)).transform;
                stem.localRotation=Quaternion.Euler(0,0,side*9);
                Shape(floating,"Jetpack collar",PrimitiveType.Sphere,neon,new Vector3(side*2.8f,4.6f,.06f),new Vector3(.53f,.3f,.53f));
                Shape(floating,"Jetpack exhaust",PrimitiveType.Sphere,red,new Vector3(side*2.6f,2.8f,.06f),new Vector3(.4f,.8f,.4f));
                Box(floating,"Jetpack light",neon,new Vector3(side*2.7f,3.8f,-.22f),new Vector3(.12f,1.2f,.12f));
            }
            var board=Board(t,"Ad","NITRO!",true);board.localPosition=new Vector3(0,4.25f,0);board.localScale=new Vector3(6.3f,1.9f,1);
            return t;
        }

        private bool BillboardSafe(TrackScheduleData data,float at)
        {
            if(at<150||at>TrackSchedule.Length(level)-200)return false;
            if(data.Entry!=null&&at>data.Entry.Start-220&&at<data.Entry.Start+150)return false;
            if(data.Junctions.Exists(j=>Mathf.Abs(at-j.At)<105))return false;
            if(data.Obstacles.Exists(o=>Mathf.Abs(o.At-at)<30))return false;
            if(System.Array.Exists(data.Splits,z=>at>z.At-70&&at<z.At+z.Length+70))return false;
            return true;
        }

        private void RenderBillboards(RaceSimulation race,TrackScheduleData data)
        {
            var first=Mathf.FloorToInt((race.Distance-180)/450f);
            for(var i=0;i<billboards.Length;i++)
            {
                var station=first+i;var at=station*450f+180;
                var board=billboards[i];var visible=station>=0&&BillboardSafe(data,at)&&at-race.Distance>-30&&at-race.Distance<300;
                board.gameObject.SetActive(visible);
                if(!visible)continue;
                var side=station%2==0?-1:1;
                road.Place(board,at-3,side*(TrackSchedule.Width(at,level)*.5f+5.5f),0);
                board.Find("Ground mount").gameObject.SetActive(race.World==WorldKind.Terra);
                board.Find("Jetpack mount").gameObject.SetActive(race.World==WorldKind.Neon);
                if(billboardStations[i]!=station)
                {
                    billboardStations[i]=station;
                    var text=Ads[(station*7+level*3)%Ads.Length];
                    SetSign(board.Find("Ad"),text,true);
                }
            }
        }

        private void FitGantry(Transform t,float width)
        {
            var upgraded=true;
            var span=upgraded?width+4.8f:18;
            var beam=t.Find("Beam");
            beam.localScale=new Vector3(span+.5f,upgraded?1.05f:.3f,upgraded?.86f:.4f);
            for(int i=1;i<=4;i++)
            {
                var post=t.GetChild(i);
                var strip=i%2==0;
                post.localPosition=new Vector3((i<3?-1:1)*span*.5f,2.9f,strip?(upgraded?-.46f:-.22f):0);
                post.localScale=strip?new Vector3(upgraded?.18f:.08f,5.6f,.035f):
                    new Vector3(upgraded?.76f:.4f,5.8f,upgraded?.9f:.4f);
            }
            var board=t.Find("World sign");
            board.localPosition=new Vector3(0,upgraded?5.95f:6.2f,upgraded?-.52f:.35f);
            board.localScale=upgraded?new Vector3(10,2.5f,1):new Vector3(8,2.5f,1);
            var trim=t.Find("Beam light");
            trim.gameObject.SetActive(upgraded);
            trim.localScale=new Vector3(span,.09f,.04f);
            t.Find("Lane cue").gameObject.SetActive(false);
        }

        private Transform Gantry(string name)
        {
            var t=new GameObject(name).transform;t.SetParent(root,false);
            Box(t,"Beam",structure,new Vector3(0,5.8f,0),new Vector3(18,.3f,.4f));
            for(var side=-1;side<=1;side+=2)
            {
                Box(t,"Post",structure,new Vector3(side*9,2.9f,0),new Vector3(.4f,5.8f,.4f));
                Box(t,"Neon post",neon,new Vector3(side*9,2.9f,-.22f),new Vector3(.08f,5.6f,.035f));
            }
            var board=Board(t,"World sign","TERRA",true);board.localPosition=new Vector3(0,6.2f,.35f);
            Box(t,"Beam light",neon,new Vector3(0,5.45f,-.46f),Vector3.one);
            var cue=Shape(t,"Lane cue",PrimitiveType.Quad,direction,Vector3.zero,new Vector3(1.65f,1.65f,1));
            cue.transform.localRotation=Quaternion.Euler(0,0,-90);
            return t;
        }

        private Transform Warning(string name)
        {
            var t=new GameObject(name).transform;t.SetParent(root,false);
            Box(t,"Post",gold,new Vector3(-2.1f,1.4f,0),new Vector3(.2f,2.8f,.2f));
            var board=Board(t,"Warning","JUMP AHEAD",false);board.localPosition=new Vector3(0,2.7f,0);
            board=Board(t,"Instruction","HOLD GAS",false);board.localPosition=new Vector3(0,1.3f,0);
            return t;
        }

        private Transform Obstacle(int i)
        {
            var t=new GameObject("Obstacle "+i).transform;t.SetParent(root,false);
            var b=new GameObject("Hay").transform;b.SetParent(t,false);
            Box(b,"Bale",hay,new Vector3(0,.48f,0),new Vector3(1.6f,.95f,1.2f));
            for(var x=-1;x<=1;x+=2) Box(b,"Band",bands,new Vector3(x*.5f,.5f,0),new Vector3(.13f,1,1.25f));
            var s=new GameObject("Signal").transform;s.SetParent(t,false);
            Box(s,"Pole",structure,new Vector3(0,1.75f,0),new Vector3(.2f,3.5f,.2f));
            Box(s,"Housing",dark,new Vector3(0,3,0),new Vector3(.8f,1.4f,.5f));
            for(var j=0;j<3;j++)
            {
                var lamp=Shape(s,"Lamp",PrimitiveType.Sphere,j==0?red:structure,new Vector3(0,3.45f-j*.45f,.29f),Vector3.one*.32f);
                lamp.transform.localScale=new Vector3(.32f,.32f,.17f);
            }
            var sign=new GameObject("Sign").transform;sign.SetParent(t,false);
            Box(sign,"Pole",structure,new Vector3(0,1.9f,0),new Vector3(.25f,3.8f,.25f));
            var board=Board(sign,"SLOW","SLOW",false);board.localPosition=new Vector3(1.3f,3.8f,0);board.localScale=new Vector3(3.4f,1.05f,1);
            return t;
        }

        private static void Box(Transform t,string name,Material material,Vector3 position,Vector3 size)
        {
            Shape(t,name,PrimitiveType.Cube,material,position,size);
        }

        private Transform Board(Transform parent,string name,string text,bool world)
        {
            var board=Shape(parent,name,PrimitiveType.Quad,Sign(text,world),Vector3.zero,world?new Vector3(8,2.5f,1):new Vector3(4.2f,1.3f,1)).transform;
            board.GetComponent<MeshFilter>().sharedMesh=roundedPanel;
            var rim=ArcadeMesh.Attach(board,"Rounded rim",roundedFrame,Rim(text));
            rim.transform.localPosition=Vector3.back*.025f;
            board.gameObject.AddComponent<RoadsideLabel>().Text=text;
            Label(board,text,world);
            return board;
        }

        private static Material Rim(string text)
        {
            var color=text=="NEON"||text=="SPACE BATTLE"?Cyan:text=="TUNNEL BREAKER"?ColorFrom("#FFB21F"):Gold;
            var key=color.ToString();
            if(!rims.TryGetValue(key,out var material)){material=Material(color,true);material.SetFloat("_Cull",0);rims.Add(key,material);}
            return material;
        }

        private Material Sign(string text,bool world)
        {
            var key=text+(world?":world":":warning");
            if(signs.TryGetValue(key,out var value))return value;
            var sci=text=="NEON"||text=="SPACE BATTLE";
            var finish=text.StartsWith("FINISH")||text=="CONGRATULATIONS";
            var texture=new Texture2D(512,160,TextureFormat.RGBA32,false){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp,name=text};
            var darkColor=sci||text=="TUNNEL BREAKER"?ColorFrom("#07122D"):finish?ColorFrom("#08172A"):world?ColorFrom("#553821"):ColorFrom("#172238");
            var outline=text=="SPACE BATTLE"?Magenta:sci?Cyan:finish?Gold:world?ColorFrom("#D5A957"):Gold;
            for(var y=0;y<160;y++) for(var x=0;x<512;x++)
            {
                var edge=x<7||x>=505||y<7||y>=153;
                var stripe=(y==20||y==140)&&x>16&&x<496;
                var c=edge?outline:stripe?Color.Lerp(darkColor,outline,.35f):darkColor;
                if(!edge&&!stripe)c=Color.Lerp(c,outline,.08f*(1-Mathf.Abs(y-80)/80f));
                texture.SetPixel(x,y,c);
            }
            texture.Apply(false,true);
            var mat=Material(Color.white,true);
            mat.mainTexture=texture;
            signs.Add(key,mat);
            return mat;
        }

        public static void Label(Transform board,string text,bool world)
        {
            if(string.IsNullOrEmpty(text))return;
            var existing=board.GetComponent<RoadsideLabel>();existing.Text=text;
            var current=board.Find("Lettering");
            if(current==null)
            {
                current=new GameObject("Lettering").transform;current.SetParent(board,false);
                current.localPosition=Vector3.zero;
                current.localScale=new Vector3(1/board.localScale.x,1/board.localScale.y,1);
                for(var i=0;i<5;i++)
                {
                    var part=new GameObject(i==4?"Text":"Outline "+i,typeof(TextMesh),typeof(MeshRenderer)).transform;
                    part.SetParent(current,false);
                    var mesh=part.GetComponent<TextMesh>();
                    mesh.font=signFont;mesh.fontSize=64;mesh.fontStyle=FontStyle.Bold;mesh.characterSize=.1f;
                    mesh.anchor=TextAnchor.MiddleCenter;mesh.alignment=TextAlignment.Center;mesh.richText=false;
                    part.GetComponent<MeshRenderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    if(i==4)part.GetComponent<MeshRenderer>().sortingOrder=1;
                }
            }
            var color=text=="TERRA"?ColorFrom("#FFE0A0"):text=="NEON"?ColorFrom("#AEFCFF"):White;
            for(var i=0;i<5;i++)
            {
                var part=current.GetChild(i);
                var mesh=part.GetComponent<TextMesh>();mesh.text=text;mesh.color=i==4?color:ColorFrom("#061328");
                part.GetComponent<MeshRenderer>().sharedMaterial=LetterMaterial(i==4?color:ColorFrom("#061328"));
                part.localPosition=i==4?new Vector3(0,0,-.07f):new Vector3(i%2==0?-.055f:.055f,i<2?-.055f:.055f,-.045f);
            }
            Fit(board,current);
        }

        private static Material LetterMaterial(Color color)
        {
            var key=color.ToString();
            if(lettering.TryGetValue(key,out var mat))return mat;
            mat=Material(color,true,true);
            mat.mainTexture=signFont.material.mainTexture;
            // The runtime font atlas stores coverage in alpha, not colour in RGB.
            mat.SetFloat("_AlphaMask",1);
            mat.SetFloat("_Cull",0);
            lettering.Add(key,mat);
            return mat;
        }

        private static void Fit(Transform board,Transform lettering)
        {
            var mesh=lettering.Find("Text").GetComponent<MeshRenderer>();
            var bounds=mesh.localBounds.size;
            if(bounds.x<.001f||bounds.y<.001f)return;
            var width=board.localScale.x*.83f;
            var height=board.localScale.y*.58f;
            var scale=Mathf.Min(width/bounds.x,height/bounds.y);
            lettering.localScale=new Vector3(scale/board.localScale.x,scale/board.localScale.y,1);
        }

        private void SetSign(Transform board,string text,bool world)
        {
            var rim=board.Find("Rounded rim");
            if(rim!=null)rim.GetComponent<MeshRenderer>().sharedMaterial=Rim(text);
            var baked=openSigns.TryGetValue(text=="FINISH!"?"FINISH":text,out var art);
            board.Find("Lettering").gameObject.SetActive(!baked);
            if(baked)
            {
                board.GetComponent<MeshRenderer>().sharedMaterial=art;
                if(board.GetComponent<RoadsideLabel>().Text!=text)Label(board,text,world);
                return;
            }
            board.GetComponent<MeshRenderer>().sharedMaterial=Sign(text,world);
            if(board.GetComponent<RoadsideLabel>().Text!=text)Label(board,text,world);
            var lettering=board.Find("Lettering");
            if(lettering!=null)Fit(board,lettering);
        }

        public void Render(RaceSimulation race)
        {
            var distance=race.Distance;
            var data=TrackSchedule.Get(level);
            var lane=data.Entry;
            RenderBillboards(race,data);
            var show=lane!=null&&race.World==lane.World&&distance>=lane.Start-165&&distance<lane.Start+5;
            bonus.gameObject.SetActive(show);
            if(show)road.Place(bonus,lane.Start-8,0,0);
            for(var i=0;i<junctions.Count;i++)
            {
                var t=junctions[i];var valid=i<data.Junctions.Count;
                if(!valid){t.gameObject.SetActive(false);continue;}
                var j=data.Junctions[i];var ahead=j.At-distance;
                var branch=Mathf.Sign(race.Lateral)==j.Side && Mathf.Abs(race.Lateral)>=TrackSchedule.Width(j.At,level)*.5f-.8f;
                var target=branch?j.Branch:j.Main;
                var displayed=target;
                var visible=ahead>-24&&ahead<170&&displayed!=race.World;
                t.gameObject.SetActive(visible);
                if(!visible)continue;
                road.Place(t,j.At,0,0);
                var cue=t.Find("Lane cue");
                cue.gameObject.SetActive(displayed==j.Branch);
                cue.localPosition=new Vector3(j.Side*(TrackSchedule.Width(j.At,level)*.5f-.35f),5.8f,-.55f);
                SetSign(t.Find("World sign"),WorldName(displayed),true);
            }
            for(var i=0;i<obstacles.Count;i++)
            {
                var t=obstacles[i];var valid=i<data.Obstacles.Count;
                t.gameObject.SetActive(valid);
                if(!valid)continue;
                var o=data.Obstacles[i];var ahead=o.At-distance;
                t.gameObject.SetActive(ahead>-12&&ahead<160&&!race.HitObstacles.Contains(o.Id));
                if(!t.gameObject.activeSelf)continue;
                var x=o.Side*(TrackSchedule.Width(o.At,level)*.5f+(o.Kind==0?.4f:1));
                road.Place(t,o.At,x,0);
                for(var n=0;n<3;n++)t.GetChild(n).gameObject.SetActive(n==o.Kind);
                if(o.Kind==2)
                {
                    t.Find("Sign/SLOW").localPosition=new Vector3(-o.Side*1.3f,3.8f,-.2f);
                }
            }
            for(var i=0;i<splitSigns.Count;i++)
            {
                var t=splitSigns[i];var valid=i<data.Splits.Length;
                t.gameObject.SetActive(valid);
                if(!valid)continue;
                var split=data.Splits[i];var at=split.At-165;var ahead=at-distance;
                t.gameObject.SetActive(ahead>-8&&ahead<165);
                if(!t.gameObject.activeSelf)continue;
                SetSign(t.Find("Warning"),"SPLIT AHEAD",false);
                SetSign(t.Find("Instruction"),"CHOOSE LANE",false);
                road.Place(t,at,TrackSchedule.Width(at,level)*.5f+.7f,0);
            }
            var atFinish=TrackSchedule.Length(level)-8;var finishAhead=atFinish-distance;
            finish.gameObject.SetActive(finishAhead>-15&&finishAhead<100);
            if(finish.gameObject.activeSelf)
            {
                road.Place(finish,atFinish,0,0);
                var text=level==20?"CONGRATULATIONS":"FINISH!";
                if(finishText!=text){finishText=text;SetSign(finish.Find("World sign"),text,true);SetSign(finishLabel,text,true);}
            }
        }
        public void Visible(bool value) => root.gameObject.SetActive(value);
    }

    internal sealed class RoadsideLabel : MonoBehaviour
    {
        public string Text;
        private void Start() {if(!string.IsNullOrEmpty(Text)&&transform.Find("Lettering")==null)Roadside.Label(transform,Text,Text=="TERRA"||Text=="NEON"||Text=="FINISH!"||Text=="CONGRATULATIONS");}
        private void OnEnable() {if(Application.isPlaying&&!string.IsNullOrEmpty(Text)&&transform.Find("Lettering")==null)Roadside.Label(transform,Text,Text=="TERRA"||Text=="NEON"||Text=="FINISH!"||Text=="CONGRATULATIONS");}
    }
}
