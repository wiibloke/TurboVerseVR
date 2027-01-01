using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static TurboVerse.ArcadeArt;

namespace TurboVerse
{
    // One set of live readouts with two homes. Exterior views show a score ribbon and two angled clusters
    // clear of the road; the in-car view moves them onto the dashboard screens.
    public sealed class OpenRoadInstruments
    {
        public const float MphPerMultiplier=22.5f,KphPerMph=1.609344f,BottomXr=-500,BottomDesktop=-450;
        public bool Kph;
        /// <summary>From above, the road ahead fills the middle of the view, so the ribbon moves aside.</summary>
        public bool Overhead;
        private readonly RectTransform group,bar,right,hullCorner,boostCorner,scoreTab,pod,statusPanel;
        private readonly Text level,time,hullLabel,hullValue,fireLabel,speed,units,gear,score,boostLabel,fire,notice,status,statusDetail;
        private readonly Image hull,arc,firePower,bolt,entryPlate;
        private readonly Image[] cells=new Image[6];
        private readonly List<Image> rims=new List<Image>(),accents=new List<Image>();
        private readonly Transform shell,wheel,rig,vehicle;
        private readonly RaceLegendsCockpitTelemetry telemetry=new RaceLegendsCockpitTelemetry();
        private readonly RectTransform physical,leftScreen,rightScreen;
        private readonly Image arcTrack;
        private readonly CockpitTheme theme;
        private bool physicalMode;
        private readonly GameObject compactScore;
        private readonly List<GameObject> scoreRibbon;
        private readonly Font font;
        private readonly Camera view;
        private bool cockpit,entry;
        private WorldKind tinted=(WorldKind)(-1);
        private Color cellOn,cellOff,boostOn;
        private readonly Sprite plate=ArcadeArt.Sprite("Carbon plate",128,(x,y)=>
            x<22-y*.16f||x>105+y*.16f?Color.clear:new Color(.024f,.054f,.13f,.92f));

        public OpenRoadInstruments(RectTransform canvas,Transform rig,Font font,Transform vehicle=null)
        {
            this.font=font;
            this.rig=rig;
            this.vehicle=vehicle;
            view=canvas.GetComponent<Canvas>().worldCamera;
            group=Rect("Open Road HUD",canvas,0,0,1280,720);
            bar=Rect("Dashboard",group,0,0,1280,720);

            scoreTab=Rect("Score tab",bar,0,0,360,220);
            compactScore=Style(scoreTab,360,220);
            scoreRibbon=Glass(scoreTab,680,96,34,34);
            level=Label(scoreTab,"Level",-85,-60,24,220);
            time=Label(scoreTab,"Time",85,-60,24,220);

            statusPanel=Rect("Status panel",bar,0,0,330,172);
            Glass(statusPanel,330,172,0,30);
            hullCorner=Rect("Hull corner",bar,0,0,180,120);
            hullLabel=Caption(hullCorner,"DAMAGE",0,34);
            hullValue=Label(hullCorner,"Hull value",0,-5,34,110);
            hull=Meter(hullCorner,"Hull",0,-45,110,false);
            right=Rect("Boost wing",bar,0,0,180,130);
            fireLabel=Caption(right,"FIRE",0,34);
            fire=Label(right,"Fire",0,-5,34,100);
            firePower=Meter(right,"Fire power",0,-45,110,true);

            pod=Rect("Speed pod",bar,0,0,380,172);
            Glass(pod,380,172,30,0);
            arcTrack=Image(pod,"Speed arc track",0,12,160,80,HalfDial());
            arcTrack.color=new Color(.17f,.26f,.37f,.7f);
            arc=Image(pod,"Speed arc",0,12,160,80,DashboardArt.Arc());
            arc.type=UnityEngine.UI.Image.Type.Filled;arc.fillMethod=UnityEngine.UI.Image.FillMethod.Radial180;
            arc.fillOrigin=(int)UnityEngine.UI.Image.Origin180.Bottom;arc.fillClockwise=true;
            speed=Label(pod,"Speed",0,25,60,140);
            units=Label(pod,"Units",0,-15,15,85);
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
            score=Label(scoreTab,"Score value",0,25,72,340);
            score.rectTransform.sizeDelta=new Vector2(340,100);
            var glow=score.gameObject.AddComponent<Outline>();glow.effectColor=Cyan;glow.effectDistance=new Vector2(3,-3);
            var glowWide=score.gameObject.AddComponent<Outline>();glowWide.effectColor=new Color(.05f,.35f,1,.5f);glowWide.effectDistance=new Vector2(6,-6);
            score.color=ColorFrom("#DCFDFF");

            notice=Label(group,"Message",0,0,26,700);
            entryPlate=Rect("Entry cue",group,0,0,480,96).gameObject.AddComponent<Image>();
            entryPlate.sprite=plate;
            status=Label(group,"Mini status",0,0,28,700);
            statusDetail=Label(group,"Mini detail",0,0,18,700);

            shell=new GameObject("Open Road interior").transform;
            shell.SetParent(rig,false);
            wheel=BuildCockpit();
            telemetry.SteeringWheel=wheel;
            theme=shell.GetComponent<CockpitTheme>();
            physical=Screen("Cockpit digital display",0,430,135);
            leftScreen=Screen("Cockpit damage display",-1,185,122);
            rightScreen=Screen("Cockpit fire display",1,185,122);
            Label(physical,"RPM",-62,-50,11,40);
            Arrange(false);
            group.gameObject.SetActive(false);shell.gameObject.SetActive(false);
        }

        private Transform BuildCockpit()
        {
            return RaceLegendsCockpitBuilder.Build(vehicle,shell);
        }

        private RectTransform Screen(string name,int side,int width,int height)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Canvas));
            go.transform.SetParent(shell,false);
            var canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=view;canvas.sortingOrder=101;
            var rect=go.GetComponent<RectTransform>();rect.sizeDelta=new Vector2(width,height);rect.localScale=Vector3.one*.001f;
            CockpitInterior.Mount(rect,side);
            return rect;
        }

        // The same readouts move between the race HUD and the dashboard screens, so nothing is shown twice.
        private void MoveDisplay(bool inside)
        {
            if(physicalMode==inside)return;
            physicalMode=inside;Arrange(inside);
        }

        private void Arrange(bool inside)
        {
            pod.gameObject.SetActive(!inside);statusPanel.gameObject.SetActive(!inside);
            compactScore.SetActive(inside);foreach(var layer in scoreRibbon)layer.SetActive(!inside);
            void Place(RectTransform rect,RectTransform parent,float x,float y,float scale=1)
            {rect.SetParent(parent,false);rect.localPosition=Vector3.zero;rect.localRotation=Quaternion.identity;rect.localScale=Vector3.one*scale;rect.anchoredPosition=new Vector2(x,y);}
            void Write(Text text,float x,float y,int size,int width,TextAnchor anchor=TextAnchor.MiddleCenter)
            {
                text.rectTransform.anchoredPosition=new Vector2(x,y);text.rectTransform.sizeDelta=new Vector2(width,size*1.5f);
                text.fontSize=size;text.alignment=anchor;
            }
            void Row(Text label,Text value,Image fill,bool fromRight)
            {
                if(inside){Write(label,0,34,22,110);Write(value,0,-5,34,110);}
                else{Write(label,-22,9,24,220,TextAnchor.MiddleLeft);Write(value,-2,11,36,200,TextAnchor.MiddleRight);}
                var size=inside?new Vector2(110,10):new Vector2(230,12);
                var track=(RectTransform)fill.rectTransform.parent;
                track.sizeDelta=fill.rectTransform.sizeDelta=size;track.anchoredPosition=new Vector2(inside?0:-17,inside?-45:-20);
                fill.fillOrigin=inside&&fromRight?1:0;
            }
            Write(level,inside?-85:-216,inside?-60:3,inside?24:27,220);
            Write(time,inside?85:216,inside?-60:3,inside?24:30,220);
            var home=inside?physical:pod;float dial=inside?0:-58;
            Place(arcTrack.rectTransform,home,dial,inside?-2:2,inside?1.25f:1.45f);
            Place(arc.rectTransform,home,dial,inside?-2:2,inside?1.25f:1.45f);
            Place(speed.rectTransform,home,dial,0);Write(speed,dial,inside?-6:-14,60,170);
            Place(units.rectTransform,home,dial,0);Write(units,dial,inside?-42:-56,inside?15:18,85);
            Place(gear.rectTransform,home,0,0);Write(gear,inside?-140:112,inside?-4:34,inside?26:32,150);
            Place(boostCorner,home,inside?128:110,inside?-8:-28,inside?.78f:.95f);
            Write(boostLabel,6,18,18,120);bolt.rectTransform.anchoredPosition=new Vector2(-50,18);
            Place(hullCorner,inside?leftScreen:statusPanel,0,inside?0:38);
            Place(right,inside?rightScreen:statusPanel,0,inside?0:-36);
            Row(hullLabel,hullValue,hull,false);Row(fireLabel,fire,firePower,true);
        }

        public static float Readout(RaceSimulation race,float multiplier,bool kph)
        {
            var mph=Mathf.Min(race.Speed,25)/25*multiplier*MphPerMultiplier*(1-race.CornerDrag)*race.SpeedPenalty;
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

        private List<GameObject> Glass(RectTransform parent,int width,int height,float slantLeft,float slantRight)
        {
            var fill=Image(parent,"Glass",0,0,width,height,DashboardArt.Glass(width,height,slantLeft,slantRight,DashboardArt.Layer.Fill));
            var rim=Image(parent,"Light line",0,0,width,height,DashboardArt.Glass(width,height,slantLeft,slantRight,DashboardArt.Layer.Rim));
            var accent=Image(parent,"Flash",0,0,width,height,DashboardArt.Glass(width,height,slantLeft,slantRight,DashboardArt.Layer.Accent));
            rims.Add(rim);accents.Add(accent);
            return new List<GameObject>{fill.gameObject,rim.gameObject,accent.gameObject};
        }

        private static GameObject Style(RectTransform parent,int width,int height)=>
            Image(parent,"Styled panel",0,0,width+12,height+12,DashboardArt.Styled(parent.name,width,height)).gameObject;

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
            var rim=neon?Cyan:ColorFrom("#2FC4EE");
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
            var half=edge/(.0018f*scale);
            if(inside)
            {
                var x=xr?750:Mathf.Clamp(half-180,145,430);
                scoreTab.anchoredPosition=new Vector2(-x,xr?400:320);
                score.fontSize=xr?72:52;score.rectTransform.anchoredPosition=new Vector2(0,25);
            }
            else
            {
                // In the headset the clusters sit just under eye level and turn towards the driver.
                var x=xr?640:Mathf.Clamp(half-205,200,760);var y=xr?-400:-300;
                scoreTab.anchoredPosition=new Vector2(!Overhead?0:xr?-x-75:-Mathf.Max(0,half-380),xr?150:372);
                score.fontSize=62;score.rectTransform.anchoredPosition=new Vector2(0,3);
                statusPanel.anchoredPosition=new Vector2(-x,y);pod.anchoredPosition=new Vector2(x,y);
                statusPanel.localRotation=Quaternion.Euler(0,xr?-20:0,0);pod.localRotation=Quaternion.Euler(0,xr?20:0,0);
            }
            entryPlate.gameObject.SetActive(entry);
            // Cues hang below the ribbon outside and keep their place under the mirror inside.
            var drop=inside?0:xr?115:-75;
            var centre=(entry?155:170)-drop;
            entryPlate.rectTransform.anchoredPosition=new Vector2(0,centre);
            status.fontSize=entry?38:28;
            statusDetail.fontSize=entry?20:18;
            statusDetail.rectTransform.sizeDelta=new Vector2(700,entry?30:26);
            status.rectTransform.sizeDelta=new Vector2(700,entry?54:40);
            notice.rectTransform.anchoredPosition=new Vector2(0,115-drop);
            status.rectTransform.anchoredPosition=new Vector2(0,entry?centre+16:centre);
            statusDetail.rectTransform.anchoredPosition=new Vector2(0,entry?centre-20:centre-30);
        }

        public void Status(string title,string detail)
        {
            status.text=title;statusDetail.text=detail;
            status.gameObject.SetActive(!string.IsNullOrEmpty(title));
            statusDetail.gameObject.SetActive(!string.IsNullOrEmpty(detail));
        }

        public void Show(bool active,bool visible,bool inside,Vector3 seatEye,RaceSimulation race,int remaining,int multiplier,string message)
        {
            if(inside)RaceLegendsCockpitBuilder.Seat(shell,rig,seatEye);
            shell.gameObject.SetActive(inside);
            MoveDisplay(inside);
            var showingEntry=race.EntryAhead||race.OnEntryLane||race.Phase==RacePhase.SpaceLaunch;
            if(active)Layout(inside,showingEntry);
            group.gameObject.SetActive(active&&visible);
            if(!active)return;
            var sci=race.World==WorldKind.SciFi;
            if(tinted!=race.World)Tint(race.World);
            if(theme)theme.Apply(race.World);
            status.color=entry?(race.EntryBoost?Cyan:sci?Cyan:Gold):White;
            level.text=race.Drag?"AVG x"+race.DragAverage.ToString("0.0")+"/x"+race.DragTarget:"LEVEL "+race.Level.ToString("D2")+" / "+TrackData.CircuitCount;
            time.text="TIME "+(remaining/60)+":"+(remaining%60).ToString("D2");
            var readout=Readout(race,multiplier,Kph);
            speed.text=Mathf.RoundToInt(readout).ToString();
            speed.color=inside&&sci?Cyan:White;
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
            fire.text=race.CombatEnabled?"x"+race.FireMultiplier:"OFF";
            firePower.fillAmount=race.CombatEnabled?race.FireMultiplier/8f:0;
            firePower.color=sci?Magenta:Gold;
            var turbo=race.TurboActive||race.EntryBoost;
            var driftBoost=race.DriftBoostTime>0;
            var driftTier=race.DriftTier>0;
            if(race.TurboActive)boostLabel.text="BOOST "+race.Turbo.ToString("0.0")+"s";
            else if(driftBoost)boostLabel.text="DRIFT T"+race.DriftTier+" "+race.DriftBoostTime.ToString("0.0")+"s";
            else boostLabel.text=driftTier?"DRIFT T"+race.DriftTier+" "+Mathf.RoundToInt(race.DriftCharge*100)+"%":"BOOST";
            boostLabel.color=turbo?boostOn:White;
            bolt.color=turbo||driftBoost?boostOn:cellOn;
            var boost=race.EntryBoost?1:race.TurboActive?Mathf.Clamp01(race.Turbo/RaceSimulation.TurboDuration):driftBoost?Mathf.Clamp01(race.DriftBoostTime/RaceSimulation.DriftTierDuration[Mathf.Clamp(race.DriftTier,1,3)-1]):race.DriftCharge;
            for(var i=0;i<cells.Length;i++)
            {
                cells[i].color=turbo||driftTier?boostOn:cellOn;
                cells[i].fillAmount=Mathf.Clamp01(boost*cells.Length-i);
            }
            var ghost=race.GhostVisible?"GHOST "+(race.GhostDeltaSeconds>=0?"+":"")+race.GhostDeltaSeconds.ToString("0.0")+"s":string.Empty;
            notice.text=entry?string.Empty:string.IsNullOrEmpty(message)?ghost:string.IsNullOrEmpty(ghost)?message:message+"  •  "+ghost;
            telemetry.SetTelemetry(readout,race.SpeedGear+1,race.GearProgress,boost,race.SteeringVelocity/RaceSimulation.SteerLimit(race.SpeedFraction));
            telemetry.Apply();
        }
    }
}
