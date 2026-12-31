using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static TurboVerse.ArcadeArt;

namespace TurboVerse
{
    // Four corner dials keep the road and cockpit wheel clear.
    public sealed class OpenRoadInstruments
    {
        public const float MphPerMultiplier=22.5f,KphPerMph=1.609344f,BottomXr=-500,BottomDesktop=-450;
        public bool Kph;
        private readonly RectTransform group,bar,right,hullCorner,boostCorner,scoreTab,pod;
        private readonly Text level,time,hullLabel,hullValue,speed,units,gear,score,boostLabel,fire,notice,status,statusDetail;
        private readonly Image hull,arc,firePower,bolt,entryPlate;
        private readonly Image[] cells=new Image[6];
        private readonly List<Image> rims=new List<Image>(),accents=new List<Image>();
        private readonly Transform shell,wheel;
        private readonly Font font;
        private readonly Camera view;
        private bool cockpit,entry;
        private WorldKind tinted=(WorldKind)(-1);
        private Color cellOn,cellOff,boostOn;
        private readonly Sprite plate=ArcadeArt.Sprite("Carbon plate",128,(x,y)=>
            x<22-y*.16f||x>105+y*.16f?Color.clear:new Color(.024f,.054f,.13f,.92f));

        public OpenRoadInstruments(RectTransform canvas,Transform rig,Font font)
        {
            this.font=font;
            view=canvas.GetComponent<Canvas>().worldCamera;
            group=Rect("Open Road HUD",canvas,0,0,1280,720);
            bar=Rect("Dashboard",group,0,0,1280,720);

            level=Label(bar,"Level",-85,210,24,170);
            time=Label(bar,"Time",85,210,24,140);
            hullCorner=Rect("Hull corner",bar,-500,-260,180,120);
            Style(hullCorner,180,120);
            hullLabel=Caption(hullCorner,"DAMAGE",0,34);
            hullValue=Label(hullCorner,"Hull value",0,-5,34,110);
            hull=Meter(hullCorner,"Hull",0,-45,110,false);

            right=Frame("Boost wing",500,-260,180,130,(u,v)=>DashboardArt.Inside(DashboardArt.Wing,u,v),(u,v)=>u<.1f,true);
            Caption(right,"FIRE",0,34);
            fire=Label(right,"Fire",0,-5,34,100);
            firePower=Meter(right,"Fire power",0,-45,110,true);
            pod=Frame("Speed pod",500,260,260,220,DashboardArt.Pod,(u,v)=>v<.3f,false);
            var track=Image(pod,"Speed arc track",0,12,160,80,HalfDial());
            track.color=new Color(.17f,.26f,.37f,.7f);
            arc=Image(pod,"Speed arc",0,12,160,80,DashboardArt.Arc());
            arc.type=UnityEngine.UI.Image.Type.Filled;arc.fillMethod=UnityEngine.UI.Image.FillMethod.Radial180;
            arc.fillOrigin=(int)UnityEngine.UI.Image.Origin180.Bottom;arc.fillClockwise=true;
            speed=Label(pod,"Speed",0,25,60,140);
            units=Label(pod,"Units",0,-15,15,85);
            Caption(pod,"SPEED",0,80);
            gear=Label(pod,"Gear",-55,-55,14,100);
            boostCorner=Rect("Boost corner",pod,0,-82,190,40);
            boostLabel=Label(boostCorner,"Boost label",58,20,13,110);
            bolt=Image(boostCorner,"Bolt",18,20,11,15,DashboardArt.Solid("Bolt",32,48,(u,v)=>DashboardArt.Inside(DashboardArt.Bolt,u,v)));
            for(var i=0;i<cells.Length;i++)
            {
                var x=-60+i*24;
                var empty=Image(boostCorner,"Boost track "+i,x,-8,20,14,DashboardArt.Segment());empty.color=ColorFrom("#16305A");
                cells[i]=Image(boostCorner,"Boost "+i,x,-8,20,14,DashboardArt.Segment());
                cells[i].type=UnityEngine.UI.Image.Type.Filled;cells[i].fillMethod=UnityEngine.UI.Image.FillMethod.Horizontal;cells[i].fillOrigin=0;cells[i].fillAmount=0;
            }
            scoreTab=Frame("Score tab",-500,275,360,220,(u,v)=>DashboardArt.Inside(DashboardArt.Tab,u,v),null,false);
            score=Label(scoreTab,"Score value",0,25,72,340);
            score.rectTransform.sizeDelta=new Vector2(340,100);
            var glow=score.gameObject.AddComponent<Outline>();glow.effectColor=Cyan;glow.effectDistance=new Vector2(3,-3);
            var glowWide=score.gameObject.AddComponent<Outline>();glowWide.effectColor=new Color(.05f,.35f,1,.5f);glowWide.effectDistance=new Vector2(6,-6);
            score.color=ColorFrom("#DCFDFF");
            scoreTab.SetAsFirstSibling();

            notice=Label(group,"Message",0,0,26,700);
            entryPlate=Rect("Entry cue",group,0,0,480,96).gameObject.AddComponent<Image>();
            entryPlate.sprite=plate;
            status=Label(group,"Mini status",0,0,28,700);
            statusDetail=Label(group,"Mini detail",0,0,18,700);

            shell=new GameObject("Open Road interior").transform;
            shell.SetParent(rig,false);
            wheel=BuildCockpit();
            group.gameObject.SetActive(false);shell.gameObject.SetActive(false);
        }

        private Transform BuildCockpit()
        {
            var material=ArcadeArt.Material(White,true);
            material.SetFloat("_Fog",0);material.SetFloat("_Cull",0);
            var dark=ColorFrom("#101927");var edge=ColorFrom("#1C3048");var spoke=ColorFrom("#3B526D");var cyan=ColorFrom("#36DFFF");var amber=ColorFrom("#FFBE38");
            var dash=new ArcadeMesh();
            // The curved dashboard and side pillars frame the road; none of this geometry enters the forward sightline.
            dash.Panel(new Vector3(-1.3f,-.48f,1.18f),new Vector3(1.3f,-.48f,1.18f),new Vector3(1.3f,-.65f,.7f),new Vector3(-1.3f,-.65f,.7f),edge);
            dash.Panel(new Vector3(-1.3f,-.65f,.7f),new Vector3(1.3f,-.65f,.7f),new Vector3(1.3f,-.96f,.65f),new Vector3(-1.3f,-.96f,.65f),dark);
            dash.Panel(new Vector3(-1.3f,-.48f,1.18f),new Vector3(1.3f,-.48f,1.18f),new Vector3(1.3f,-.53f,1.13f),new Vector3(-1.3f,-.53f,1.13f),dark);
            dash.Panel(new Vector3(-1.3f,-.49f,1.13f),new Vector3(1.3f,-.49f,1.13f),new Vector3(1.3f,-.50f,1.10f),new Vector3(-1.3f,-.50f,1.10f),ColorFrom("#245D80"));
            for(var side=-1;side<=1;side+=2)
            {
                var outer=side*1.34f;var inner=side*1.09f;
                dash.Panel(new Vector3(inner,-.48f,1.18f),new Vector3(inner,.30f,1.18f),new Vector3(outer,.52f,.67f),new Vector3(outer,-.78f,.67f),dark);
                dash.Panel(new Vector3(inner,-.48f,1.18f),new Vector3(inner,.30f,1.18f),new Vector3(inner+side*.065f,.34f,1.10f),new Vector3(inner+side*.065f,-.54f,1.10f),edge);
                dash.Panel(new Vector3(inner+side*.015f,-.43f,1.16f),new Vector3(inner+side*.015f,.24f,1.16f),new Vector3(inner+side*.032f,.25f,1.14f),new Vector3(inner+side*.032f,-.45f,1.14f),cyan);
                dash.Panel(new Vector3(side*.25f,-.51f,1.08f),new Vector3(side*.64f,-.51f,1.08f),new Vector3(side*.73f,-.57f,.91f),new Vector3(side*.35f,-.57f,.91f),dark);
                dash.Panel(new Vector3(side*.28f,-.50f,1.065f),new Vector3(side*.62f,-.50f,1.065f),new Vector3(side*.70f,-.56f,.90f),new Vector3(side*.36f,-.56f,.90f),cyan);
                dash.Panel(new Vector3(side*.72f,-.56f,.91f),new Vector3(side*.83f,-.56f,.91f),new Vector3(side*.91f,-.60f,.80f),new Vector3(side*.80f,-.60f,.80f),amber);
            }
            dash.Panel(new Vector3(-.30f,-.505f,1.10f),new Vector3(.30f,-.505f,1.10f),new Vector3(.30f,-.525f,1.05f),new Vector3(-.30f,-.525f,1.05f),dark);
            dash.Panel(new Vector3(-.25f,-.505f,1.085f),new Vector3(.25f,-.505f,1.085f),new Vector3(.25f,-.515f,1.06f),new Vector3(-.25f,-.515f,1.06f),cyan);
            dash.Panel(new Vector3(-.09f,-.49f,1.08f),new Vector3(.09f,-.49f,1.08f),new Vector3(.065f,-.52f,1.02f),new Vector3(-.065f,-.52f,1.02f),spoke);
            ArcadeMesh.Attach(shell,"Fixed dashboard",dash.Bake("Fixed cockpit dashboard"),material);

            var column=new GameObject("Steering column").transform;
            column.SetParent(shell,false);
            column.localPosition=new Vector3(0,-.52f,.82f);column.localRotation=Quaternion.Euler(24,0,0);column.localScale=Vector3.one*.9f;
            var mount=new ArcadeMesh();
            mount.Box(dark,new Vector3(0,-.20f,.13f),new Vector3(.12f,.38f,.15f),-12);
            ArcadeMesh.Attach(column,"Wheel mount",mount.Bake("Cockpit wheel mount"),material);
            var rim=new ArcadeMesh();
            rim.Torus(dark,Vector3.zero,.29f,.035f);
            rim.Torus(edge,Vector3.zero,.288f,.040f,-.095f,.095f);
            rim.Torus(amber,Vector3.zero,.291f,.043f,-.045f,.045f);
            rim.Box(spoke,new Vector3(-.15f,-.01f,0),new Vector3(.25f,.05f,.025f));
            rim.Box(spoke,new Vector3(.15f,-.01f,0),new Vector3(.25f,.05f,.025f));
            rim.Box(spoke,new Vector3(0,-.15f,0),new Vector3(.055f,.23f,.025f));
            rim.Oval(dark,new Vector3(0,-.02f,-.025f),new Vector3(.095f,.08f,.055f));
            rim.Oval(spoke,new Vector3(0,-.02f,-.055f),new Vector3(.072f,.06f,.035f));
            return ArcadeMesh.Attach(column,"Steering wheel",rim.Bake("Racing wheel"),material).transform;
        }

        public static float Readout(RaceSimulation race,float multiplier,bool kph)
        {
            var mph=Mathf.Min(race.Speed,25)/25*multiplier*MphPerMultiplier*(1-race.CornerDrag);
            return kph?mph*KphPerMph:mph;
        }

        private static RectTransform Rect(string name,Transform parent,float x,float y,float width,float height)
        {
            var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent,false);rect.sizeDelta=new Vector2(width,height);
            rect.anchoredPosition=new Vector2(x,y);
            return rect;
        }

        private static Image Image(RectTransform parent,string name,float x,float y,float width,float height,Sprite sprite)
        {
            var image=Rect(name,parent,x,y,width,height).gameObject.AddComponent<Image>();
            image.sprite=sprite;image.raycastTarget=false;
            return image;
        }

        private RectTransform Frame(string name,float x,float y,int width,int height,System.Func<float,float,bool> shape,System.Func<float,float,bool> accent,bool mirror)
        {
            var panel=Rect(name,bar,x,y,width,height);
            Style(panel,width,height);
            var art=Rect("Frame",panel,0,0,width,height);
            art.localScale=new Vector3(mirror?-1:1,-1,1);
            Image(art,"Fill",0,0,width,height,DashboardArt.Panel(name,width,height,shape,DashboardArt.Layer.Fill));
            rims.Add(Image(art,"Rim",0,0,width,height,DashboardArt.Panel(name,width,height,shape,DashboardArt.Layer.Rim)));
            if(accent!=null)accents.Add(Image(art,"Accent",0,0,width,height,DashboardArt.Panel(name,width,height,shape,DashboardArt.Layer.Accent,accent)));
            art.gameObject.SetActive(false);
            return panel;
        }

        private static void Style(RectTransform parent,int width,int height)
        {
            var image=Image(parent,"Styled panel",0,0,width+12,height+12,DashboardArt.Styled(parent.name,width,height));
            image.rectTransform.SetAsFirstSibling();
        }

        private static Sprite HalfDial()=>ArcadeArt.Sprite("Low HUD half dial",128,(x,y)=>{
            var radius=Vector2.Distance(new Vector2(x,y),new Vector2(63.5f,0));
            return radius>=55&&radius<=62?new Color(1,1,1,Mathf.Clamp01(Mathf.Min(radius-55,62-radius))):Color.clear;
        });

        private Text Label(RectTransform parent,string name,float x,float y,int size,int width)
        {
            var text=Rect(name,parent,x,y,width,size*1.4f).gameObject.AddComponent<Text>();
            text.text=name;text.font=font;text.fontSize=size;text.fontStyle=FontStyle.BoldAndItalic;
            text.alignment=TextAnchor.MiddleCenter;text.color=White;text.raycastTarget=false;
            text.horizontalOverflow=HorizontalWrapMode.Overflow;
            var shadow=text.gameObject.AddComponent<Outline>();
            shadow.effectColor=Navy;shadow.effectDistance=new Vector2(2,-2);
            return text;
        }

        private Text Caption(RectTransform parent,string content,float x,float y){var label=Label(parent,content,x,y,22,110);label.text=content;return label;}

        private Image Meter(RectTransform parent,string name,float x,float y,float width,bool fromRight)
        {
            var slant=DashboardArt.Solid("Meter",256,16,(u,v)=>u-.04f*v>=0&&u+.04f*(1-v)<=1);
            var track=Image(parent,name+" track",x,y,width,10,slant);
            track.color=ColorFrom("#1B2B48");
            var fill=Image(track.rectTransform,name,0,0,width,10,slant);
            fill.type=UnityEngine.UI.Image.Type.Filled;fill.fillMethod=UnityEngine.UI.Image.FillMethod.Horizontal;
            fill.fillOrigin=fromRight?1:0;
            return fill;
        }

        private void Tint(WorldKind world)
        {
            tinted=world;
            var neon=world==WorldKind.Neon;
            var rim=neon?Cyan:ColorFrom("#1E8BFF");
            var accent=neon?Magenta:ColorFrom("#FFC21A");
            foreach(var image in rims)image.color=rim;
            foreach(var image in accents)image.color=accent;
            cellOn=neon?Cyan:ColorFrom("#2AB8FF");cellOff=ColorFrom("#16305A");
            boostOn=neon?Magenta:Gold;
            bolt.color=cellOn;
        }

        private void Layout(bool inside,bool showingEntry)
        {
            cockpit=inside;
            entry=showingEntry;
            var xr=ArcadeHud.Xr;
            var dashEntry=inside&&entry;
            var scale=dashEntry?.65f:xr?1f:1.05f;
            var depth=dashEntry?2.4f:xr?2.3f:1.7f;
            group.localPosition=new Vector3(0,xr?0:-.65f,-((xr?4:3.5f)-depth))/.0018f;
            group.localRotation=Quaternion.identity;
            group.localScale=Vector3.one*scale;
            var edge=view&&view.aspect>0?Mathf.Tan(view.fieldOfView*.5f*Mathf.Deg2Rad)*depth*view.aspect:1.8f;
            var x=xr?750:Mathf.Clamp((edge-.18f)/(.0018f*scale)-80,145,760);
            pod.anchoredPosition=new Vector2(x,xr?400:320);
            hullCorner.anchoredPosition=new Vector2(-x,xr?-580:-320);
            right.anchoredPosition=new Vector2(x,xr?-580:-320);
            if(xr)
            {
                scoreTab.anchoredPosition=new Vector2(-x,400);
                level.rectTransform.anchoredPosition=new Vector2(-x-85,340);
                time.rectTransform.anchoredPosition=new Vector2(-x+85,340);
            }
            else
            {
                scoreTab.anchoredPosition=new Vector2(-x,320);
                level.rectTransform.anchoredPosition=new Vector2(-x-85,260);
                time.rectTransform.anchoredPosition=new Vector2(-x+85,260);
            }
            score.fontSize=xr?72:52;
            right.localRotation=Quaternion.identity;
            entryPlate.gameObject.SetActive(entry);
            var centre=entry?155:170;
            entryPlate.rectTransform.anchoredPosition=new Vector2(0,centre);
            status.fontSize=entry?38:28;
            statusDetail.fontSize=entry?20:18;
            statusDetail.rectTransform.sizeDelta=new Vector2(700,entry?30:26);
            status.rectTransform.sizeDelta=new Vector2(700,entry?54:40);
            notice.rectTransform.anchoredPosition=new Vector2(0,115);
            status.rectTransform.anchoredPosition=new Vector2(0,entry?centre+16:170);
            statusDetail.rectTransform.anchoredPosition=new Vector2(0,entry?centre-20:140);
        }

        public void Status(string title,string detail)
        {
            status.text=title;statusDetail.text=detail;
            status.gameObject.SetActive(!string.IsNullOrEmpty(title));
            statusDetail.gameObject.SetActive(!string.IsNullOrEmpty(detail));
        }

        public void Show(bool active,bool inside,RaceSimulation race,int remaining,int multiplier,string message)
        {
            shell.gameObject.SetActive(inside);
            var showingEntry=race.EntryAhead||race.OnEntryLane||race.Phase==RacePhase.SpaceLaunch;
            if(active)Layout(inside,showingEntry);
            group.gameObject.SetActive(active);
            if(!active)return;
            var sci=race.World==WorldKind.SciFi;
            if(tinted!=race.World)Tint(race.World);
            status.color=entry?(race.EntryBoost?Cyan:sci?Cyan:Gold):White;
            level.text=race.Drag?"AVG x"+race.DragAverage.ToString("0.0")+"/x"+race.DragTarget:"LEVEL "+race.Level.ToString("D2")+" / "+TrackData.CircuitCount;
            time.text="TIME "+(remaining/60)+":"+(remaining%60).ToString("D2");
            var readout=Readout(race,multiplier,Kph);
            speed.text=Mathf.RoundToInt(readout).ToString();
            units.text=Kph?"KPH":"MPH";
            arc.fillAmount=race.GearProgress;
            gear.text="GEAR "+(race.SpeedGear+1);
            gear.color=race.TurboActive?boostOn:cellOn;
            score.text=race.Score.ToString("D6");
            var shielded=race.Shield>0;
            hullLabel.text=shielded?"SHIELD":"DAMAGE";
            hullValue.text=shielded?Mathf.CeilToInt(race.Shield)+"s":race.Damage+"%";
            hull.fillAmount=shielded?1:race.Damage/100f;
            hull.color=shielded?Cyan:race.Damage>=70?ColorFrom("#FF4C74"):Gold;
            fire.text="x"+race.FireMultiplier;
            firePower.fillAmount=race.FireMultiplier/8f;
            firePower.color=sci?Magenta:Gold;
            var turbo=race.TurboActive||race.EntryBoost;
            boostLabel.text=race.TurboActive?"BOOST "+race.Turbo.ToString("0.0")+"s":"BOOST";
            boostLabel.color=turbo?boostOn:White;
            bolt.color=turbo?boostOn:cellOn;
            var boost=race.EntryBoost?1:Mathf.Clamp01(race.Turbo/RaceSimulation.TurboDuration);
            for(var i=0;i<cells.Length;i++)
            {
                cells[i].color=turbo?boostOn:cellOn;
                cells[i].fillAmount=Mathf.Clamp01(boost*cells.Length-i);
            }
            notice.text=entry?string.Empty:message;
            wheel.localRotation=Quaternion.Euler(0,0,-Mathf.Clamp(race.SteeringVelocity/RaceSimulation.SteerLimit(race.SpeedFraction),-1,1)*80f);
        }
    }
}
