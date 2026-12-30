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
        private const float XrRise=.2f;
        public bool Kph;
        private readonly RectTransform group,bar,car,left,right,hullCorner,boostCorner,scoreTab,pod;
        private readonly Text position,level,time,hullLabel,hullValue,speed,units,gear,score,boostLabel,fire,notice,status,statusDetail;
        private readonly Image hull,arc,firePower,bolt,entryPlate;
        private readonly Image[] cells=new Image[6];
        private readonly List<Image> rims=new List<Image>(),accents=new List<Image>();
        private readonly HudTrackMap map;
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

            left=Frame("Position wing",-500,260,220,130,(u,v)=>DashboardArt.Inside(DashboardArt.Wing,u,v),(u,v)=>u<.1f,false);
            var posDial=Image(left,"Position dial",0,-9,150,85,HalfDial());posDial.color=Cyan;
            Caption(left,"POS",0,34);
            position=Label(left,"Position",0,-5,75,130);
            level=Label(bar,"Level",-65,210,24,120);
            time=Label(bar,"Time",65,210,24,120);
            hullCorner=Rect("Hull corner",bar,-500,-260,180,120);
            Image(hullCorner,"Hull dial",0,-9,150,85,HalfDial()).color=Gold;
            hullLabel=Caption(hullCorner,"HULL",0,34);
            hullValue=Label(hullCorner,"Hull value",0,-5,34,110);
            hull=Meter(hullCorner,"Hull",0,-45,110,false);

            right=Frame("Boost wing",500,-260,180,130,(u,v)=>DashboardArt.Inside(DashboardArt.Wing,u,v),(u,v)=>u<.1f,true);
            Image(right,"Fire dial",0,-9,150,85,HalfDial()).color=Gold;
            Caption(right,"FIRE",0,34);
            fire=Label(right,"Fire",0,-5,34,100);
            firePower=Meter(right,"Fire power",0,-45,110,true);
            boostCorner=Rect("Boost corner",bar,0,-300,190,65);
            boostLabel=Label(boostCorner,"Boost label",0,20,18,130);
            bolt=Image(boostCorner,"Bolt",-65,20,14,20,DashboardArt.Solid("Bolt",32,48,(u,v)=>DashboardArt.Inside(DashboardArt.Bolt,u,v)));
            for(var i=0;i<cells.Length;i++)cells[i]=Image(boostCorner,"Boost "+i,-60+i*24,-8,20,16,DashboardArt.Segment());
            var mapFrame=Rect("Track map",bar,175,-300,64,46);
            map=mapFrame.gameObject.AddComponent<HudTrackMap>();map.raycastTarget=false;
            car=Image(mapFrame,"Car marker",0,0,12,12,ArcadeArt.Sprite("Marker",32,(x,y)=>{
                var r=Vector2.Distance(new Vector2(x,y),new Vector2(15.5f,15.5f));
                return r<12?ColorFrom("#FF2B2B"):r<15.5f?new Color(1,1,1,Mathf.Clamp01(15.5f-r)):Color.clear;
            })).rectTransform;

            pod=Frame("Speed pod",500,260,220,150,DashboardArt.Pod,(u,v)=>v<.3f,false);
            var track=Image(pod,"Speed arc track",0,-12,180,90,HalfDial());
            track.color=new Color(.17f,.26f,.37f,.7f);
            arc=Image(pod,"Speed arc",0,-12,180,90,DashboardArt.Arc());
            arc.type=UnityEngine.UI.Image.Type.Filled;arc.fillMethod=UnityEngine.UI.Image.FillMethod.Radial180;
            arc.fillOrigin=(int)UnityEngine.UI.Image.Origin180.Bottom;arc.fillClockwise=true;
            speed=Label(pod,"Speed",0,0,60,140);
            units=Label(pod,"Units",0,-32,15,85);
            gear=Label(pod,"Gear",0,48,15,150);
            scoreTab=Frame("Score tab",0,275,220,34,(u,v)=>DashboardArt.Inside(DashboardArt.Tab,u,v),null,false);
            score=Label(scoreTab,"Score value",0,0,26,210);

            notice=Label(group,"Message",0,0,26,700);
            entryPlate=Rect("Entry cue",group,0,0,480,96).gameObject.AddComponent<Image>();
            entryPlate.sprite=plate;
            status=Label(group,"Mini status",0,0,28,700);
            statusDetail=Label(group,"Mini detail",0,0,18,700);

            shell=new GameObject("Open Road interior").transform;
            shell.SetParent(rig,false);
            var black=ColorFrom("#101927");
            var column=new GameObject("Steering column").transform;
            column.SetParent(shell,false);
            column.localPosition=new Vector3(0,-1.07f,.9f);column.localRotation=Quaternion.Euler(24,0,0);column.localScale=Vector3.one*.75f;
            var rim=new ArcadeMesh();
            rim.Torus(black,Vector3.zero,.27f,.026f);
            rim.Torus(Gold,Vector3.zero,.271f,.029f,-.1f,.1f);
            rim.Box(black,new Vector3(-.15f,-.01f,.0f),new Vector3(.25f,.05f,.025f));
            rim.Box(black,new Vector3(.15f,-.01f,.0f),new Vector3(.25f,.05f,.025f));
            rim.Box(black,new Vector3(0,-.15f,0),new Vector3(.05f,.22f,.025f));
            rim.Oval(ColorFrom("#1A2536"),new Vector3(0,-.02f,-.01f),new Vector3(.085f,.07f,.04f));
            wheel=ArcadeMesh.Attach(column,"Steering wheel",rim.Bake("Racing wheel"),OpenRoad.Surface("PAINT")).transform;
            group.gameObject.SetActive(false);shell.gameObject.SetActive(false);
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
            var art=Rect("Frame",panel,0,0,width,height);
            art.localScale=new Vector3(mirror?-1:1,-1,1);
            Image(art,"Fill",0,0,width,height,DashboardArt.Panel(name,width,height,shape,DashboardArt.Layer.Fill));
            rims.Add(Image(art,"Rim",0,0,width,height,DashboardArt.Panel(name,width,height,shape,DashboardArt.Layer.Rim)));
            if(accent!=null)accents.Add(Image(art,"Accent",0,0,width,height,DashboardArt.Panel(name,width,height,shape,DashboardArt.Layer.Accent,accent)));
            art.gameObject.SetActive(false);
            return panel;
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
            var scale=dashEntry?.65f:xr?.95f:1.05f;
            var depth=dashEntry?2.4f:1.7f;
            if(xr&&view)
            {
                group.SetPositionAndRotation(view.transform.TransformPoint(0,XrRise*depth/1.7f,depth),view.transform.rotation);
            }
            else
            {
                group.localPosition=new Vector3(0,xr?-.35f:-.65f,-(3.5f-depth))/.0018f;
                group.localRotation=Quaternion.identity;
            }
            group.localScale=Vector3.one*scale;
            var edge=view&&view.aspect>0?Mathf.Tan(view.fieldOfView*.5f*Mathf.Deg2Rad)*depth*view.aspect:1.8f;
            var x=xr?520:Mathf.Clamp((edge-.18f)/(.0018f*scale)-80,145,760);
            left.anchoredPosition=new Vector2(-x,xr?260:320);
            pod.anchoredPosition=new Vector2(x,xr?260:320);
            hullCorner.anchoredPosition=new Vector2(-x,xr?-220:-320);
            right.anchoredPosition=new Vector2(x,xr?-220:-320);
            if(xr)
            {
                scoreTab.anchoredPosition=new Vector2(0,235);
                level.rectTransform.anchoredPosition=new Vector2(-65,180);
                time.rectTransform.anchoredPosition=new Vector2(65,180);
                boostCorner.anchoredPosition=new Vector2(0,-220);
                map.rectTransform.anchoredPosition=new Vector2(175,-220);
            }
            else
            {
                scoreTab.anchoredPosition=new Vector2(0,275);
                level.rectTransform.anchoredPosition=new Vector2(-65,210);
                time.rectTransform.anchoredPosition=new Vector2(65,210);
                boostCorner.anchoredPosition=new Vector2(0,-300);
                map.rectTransform.anchoredPosition=new Vector2(175,-300);
            }
            var narrow=x<280;
            boostCorner.gameObject.SetActive(!narrow);
            map.gameObject.SetActive(!narrow);
            left.localRotation=right.localRotation=Quaternion.identity;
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
            var place=race.Position;
            var suffix=place%100/10==1?"TH":place%10==1?"ST":place%10==2?"ND":place%10==3?"RD":"TH";
            position.text="<color=#FFD348>"+place+"</color><size=26>"+suffix+"</size>";
            level.text=race.Drag?"x"+race.DragAverage.ToString("0.0")+"<size=24>/x"+race.DragTarget+"</size>":race.Level.ToString("D2")+"<size=24>/"+TrackData.CircuitCount+"</size>";
            time.text=(remaining/60)+":"+(remaining%60).ToString("D2");
            var readout=Readout(race,multiplier,Kph);
            speed.text=Mathf.RoundToInt(readout).ToString();
            units.text=Kph?"KPH":"MPH";
            arc.fillAmount=1;
            gear.text="GEAR "+(race.SpeedGear+1)+"  •  x"+multiplier;
            gear.color=race.TurboActive?boostOn:cellOn;
            score.text=race.Score.ToString("D6");
            var shielded=race.Shield>0;
            hullLabel.text=shielded?"SHIELD":"HULL";
            hullValue.text=shielded?Mathf.CeilToInt(race.Shield)+"s":race.Damage+"%";
            hull.fillAmount=shielded?1:(100-race.Damage)/100f;
            hull.color=shielded?Cyan:race.Damage>=70?ColorFrom("#FF4C74"):Gold;
            fire.text="x"+race.FireMultiplier;
            firePower.fillAmount=race.FireMultiplier/8f;
            firePower.color=sci?Magenta:Gold;
            var turbo=race.TurboActive||race.EntryBoost;
            boostLabel.text=turbo?"TURBO":"BOOST";
            boostLabel.color=turbo?boostOn:White;
            bolt.color=turbo?boostOn:cellOn;
            for(var i=0;i<cells.Length;i++)
                cells[i].color=turbo?boostOn:i<race.SpeedGear?cellOn:i==race.SpeedGear?Color.Lerp(cellOff,cellOn,.35f+.65f*race.GearProgress):cellOff;
            map.Level=race.Level;
            car.anchoredPosition=map.Point(race.Distance);
            notice.text=entry?string.Empty:message;
            wheel.localRotation=Quaternion.Euler(0,0,-Mathf.Clamp(race.SteeringVelocity/RaceSimulation.SteerLimit(race.SpeedFraction),-1,1)*80f);
        }
    }
}
