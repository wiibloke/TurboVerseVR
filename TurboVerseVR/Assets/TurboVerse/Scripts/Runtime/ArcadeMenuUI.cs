using System;
using UnityEngine;
using UnityEngine.UI;
using static TurboVerse.ArcadeArt;

namespace TurboVerse
{
    internal sealed class ArcadeMenuUI
    {
        private readonly RectTransform root,home,levels,options,preview,result,dock,left,right,prompt;
        private readonly Image veil,raceOutline;
        private readonly Text course,idle,optionTitle,optionValue,optionHelp,qualityHelp;
        private readonly Button music,play,demo,backLevels,close,levelsBack,optionsBack;
        private readonly Text previewTitle,previewDetails,previewFeatures,playLabel,levelsUnlock,previewUnlock;
        private readonly CourseMap overview,resultArt;
        private readonly Image nextArt,logoResult,promptBlocker;
        private readonly Text resultTitle,resultScore,resultLevel,bonusTitle,bonusRemaining,bonusPoints,bonusDetail,nextTitle,nextName,nextNotes,promptTitle,promptBody,initialsText;
        private readonly Button primary,homeResult,nextButton,settingsResult,trophyResult,allow,deny,closePrompt,save;
        private readonly Image[] resultActions=new Image[3];
        private readonly RectTransform flag;
        private readonly Image[] flagCells=new Image[60],homeButtons=new Image[ArcadeMenuState.HomeCount],cards=new Image[Progression.Order.Length],rows=new Image[ArcadeMenuState.ControlCount];
        private readonly Text[] rowLabels=new Text[ArcadeMenuState.ControlCount],rowValues=new Text[ArcadeMenuState.ControlCount],cardNames=new Text[Progression.Order.Length],cardStatus=new Text[Progression.Order.Length];
        private readonly Button[] buttons=new Button[Progression.Order.Length];
        private readonly Button[,] volumes=new Button[3,2];
        private readonly Font font;
        private readonly Sprite cell,plate,ring,logo,selection;
        private int option,lastLevel,lastUnlocked;
        private bool lastAll,flagAnimated;
        private float flagTime,painted=-1;
        private readonly Color dark=ColorFrom("#0C172A"),muted=ColorFrom("#9DB4D4"),highlight=ColorFrom("#16668B");
        public bool HomeVisible=>home.gameObject.activeSelf;
        public bool LevelsVisible=>levels.gameObject.activeSelf;
        public bool OptionsVisible=>options.gameObject.activeSelf;
        private bool anchored;
        private void Frame()
        {
            if(!ArcadeHud.Xr||anchored)return;
            var view=root.GetComponentInParent<Canvas>().worldCamera;
            if(!view)return;
            var camera=view.transform;
            // The overhead view tilts the tracking space, so "level" is the parent's up rather than the world's.
            var up=camera.parent?camera.parent.up:Vector3.up;
            var forward=Vector3.ProjectOnPlane(camera.forward,up);
            if(forward.sqrMagnitude<.01f)return;
            var rotation=Quaternion.LookRotation(forward.normalized,up);
            var position=camera.position+rotation*Vector3.forward*4;
            root.localPosition=root.parent.InverseTransformPoint(position);
            root.localRotation=Quaternion.Inverse(root.parent.rotation)*rotation;
            root.localScale=Vector3.one*ArcadeHud.MenuScale;
            anchored=true;
        }
        public void Recenter(){anchored=false;if(root.gameObject.activeSelf)Frame();}

        public ArcadeMenuUI(RectTransform canvas,Font font)
        {
            this.font=font;
            root=Rect("Front menu",canvas,0,0,1280,720);
            root.localScale=Vector3.one*ArcadeHud.MenuScale;
            root.localPosition=new Vector2(0,ArcadeHud.MenuY);
            cell=Sprite("Menu square",16,(x,y)=>Color.white);
            selection=Sprite("Menu selection",96,(x,y)=>x<4||x>91||y<4||y>91?White:Color.clear);
            plate=Sprite("Menu plate",96,(x,y)=>{
                if(x<4||x>91||y<4||y>91)return ColorFrom("#33B6E7");
                return (x<8||x>87||y<8||y>87)?ColorFrom("#133C60"):dark;
            });
            ring=Sprite("Menu ring",96,(x,y)=>{
                var r=Vector2.Distance(new Vector2(x,y),new Vector2(48,48));
                return r>33&&r<43?Color.white:Color.clear;
            });
            var tile=Sprite("Course tile",96,(x,y)=>{
                var dx=Mathf.Max(0,Mathf.Abs(x-47.5f)-42);var dy=Mathf.Max(0,Mathf.Abs(y-47.5f)-42);
                return dx*dx+dy*dy<=25?White:Color.clear;
            });
            var menuMetal=Sprite("Course menu carbon",128,(x,y)=>{
                var tint=Color.Lerp(dark,ColorFrom("#1A3454"),y/127f*.58f);
                return (x+y)%9<2?Color.Lerp(tint,White,.028f):tint;
            });
            var texture=Resources.Load<Texture2D>("Icons/TurboVerseLogo");
            logo=UnityEngine.Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),new Vector2(.5f,.5f));
            veil=Graphic("Home dim",root,0,0,4000,3000,cell,new Color(.025f,.045f,.085f,.52f));
            veil.raycastTarget=false;
            home=Rect("Home",root,0,0,1280,720);
            var brand=Graphic("Supplied Turbo Verse logo",home,0,275,635,318,logo,Color.white);
            brand.preserveAspect=true;brand.raycastTarget=false;
            music=Graphic("Enable music",home,0,40,220,42,plate,White).gameObject.AddComponent<Button>();
            music.GetComponent<Image>().raycastTarget=true;
            Text("Enable music label",music.GetComponent<RectTransform>(),0,0,205,28,"ENABLE MUSIC",19,White);
            music.gameObject.SetActive(false);
            for(var i=0;i<ArcadeMenuState.HomeCount;i++)
            {
                var name=i==0?"Settings":i==1?"Leaderboard":i==2?"Race":i==3?"Daily":"Endless";
                var button=Graphic(name,home,
                    i==0?-500:i==1?500:i==2?0:i==3?-250:250,
                    i==2?-120:i<2?390:-255,
                    i==2?322:i<2?160:230,
                    i==2?97:76,
                    i==2?cell:plate,Color.white);
                button.raycastTarget=true;
                homeButtons[i]=button;
                var icon=Graphic(name+" icon",button.rectTransform,0,i==2?0:12,i==2?0:42,i==2?0:42,ring,White);
                if(i==0)Wheel(icon);else if(i==1)Trophy(icon);else icon.gameObject.SetActive(false);
                var text=Text(name+" label",button.rectTransform,0,i==2?0:-18,i==2?270:i<2?145:190,i==2?62:22,i==2?"RACE":name.ToUpperInvariant(),i==2?40:17,White);
                text.fontStyle=FontStyle.BoldAndItalic;
            }
            flag=Rect("Checkered flag",home,0,-120,284,88);
            raceOutline=Graphic("Race selection",home,0,-120,340,108,selection,Gold);
            raceOutline.raycastTarget=false;
            flag.SetAsLastSibling();
            for(var i=0;i<60;i++)
            {
                var col=i%12;var row=i/12;
                flagCells[i]=Graphic("Checker "+i,flag,-130+col*23.65f,35-row*17.5f,24.2f,18,cell,Color.white);
                flagCells[i].raycastTarget=false;
            }
            var raceText=Text("Race title",flag,0,0,240,62,"RACE",45,White);raceText.fontStyle=FontStyle.BoldAndItalic;
            var outline=raceText.gameObject.AddComponent<Outline>();outline.effectColor=Navy;outline.effectDistance=new Vector2(3,-3);
            raceText.raycastTarget=false;
            flag.SetAsLastSibling();
            course=Text("Home level",home,0,-385,1050,35,"",28,Gold);
            idle=Text("Idle hint",home,0,-198,680,28,"",18,White);
            var hint=Text("Home controls",home,0,-425,1000,22,"A / ENTER  RACE   •   STICK / ARROWS  SELECT   •   B  BACK",18,muted);
            hint.raycastTarget=false;
            levels=Rect("Levels",root,0,0,1280,720);
            levels.localScale=Vector3.one*1.16f;
            CoursePanel(levels,"Selector backing",menuMetal);
            Text("Level title",levels,0,317,650,48,"SELECT LEVEL",36,Gold);
            levelsBack=Action("Selector home",levels,-532,317,166,43,"HOME",White);
            UseManualNavigation(levelsBack);
            levelsUnlock=Text("Selector unlock",levels,487,317,265,35,"",16,Cyan);
            for(var i=0;i<cards.Length;i++)
            {
                var col=i%ArcadeMenuState.LevelColumns;var row=i/ArcadeMenuState.LevelColumns;
                var card=Graphic("Level "+(i+1),levels,-542.5f+col*155,202-row*194,148,184,tile,White);
                card.raycastTarget=true;
                cards[i]=card;
                var data=TrackData.Get(Progression.At(i));
                Map("Course preview "+(i+1),card.rectTransform,0,28,134,113).Level=data.Id;
                cardNames[i]=Text("Course number "+(i+1),card.rectTransform,0,-35,142,41,Heading(data),17,White);
                Text("Course terrain "+(i+1),card.rectTransform,0,-67,144,22,data.Terrain+" • "+Weather(data),14,White);
                cardStatus[i]=Text("Course status "+(i+1),card.rectTransform,0,-81,140,17,"",12,Gold);
                buttons[i]=card.gameObject.AddComponent<Button>();UseManualNavigation(buttons[i]);
            }
            Text("Level helper",levels,0,-319,1140,35,"A / ENTER  COURSE MAP   •   STICK / ARROWS  NAVIGATE   •   B / ESC  HOME",19,muted);
            options=Rect("Options",root,0,0,1280,720);
            Text("Options title",options,0,298,800,60,"SETTINGS",36,Gold);
            optionsBack=Graphic("Options back button",options,0,-410,180,46,plate,White).gameObject.AddComponent<Button>();
            Text("Options back label",optionsBack.GetComponent<RectTransform>(),0,0,140,30,"BACK",21,White);
            optionTitle=Text("Options selected",options,0,251,900,32,"",19,White);
            for(var i=0;i<rows.Length;i++)
            {
                var y=196-i*37;
                var row=Graphic("Option "+i,options,0,y,780,35,plate,White);
                row.raycastTarget=true;
                rows[i]=row;
                rowLabels[i]=Text("Option label "+i,row.rectTransform,-163,0,360,30,"",22,White);
                rowLabels[i].alignment=TextAnchor.MiddleLeft;
                var volume=i>=ArcadeMenuState.MusicVolumeOption&&i<=ArcadeMenuState.EffectsVolumeOption;
                rowValues[i]=Text("Option value "+i,row.rectTransform,volume?120:148,0,volume?150:325,30,"",21,White);
                rowValues[i].alignment=TextAnchor.MiddleRight;
                if(volume)
                {
                    volumes[i-ArcadeMenuState.MusicVolumeOption,0]=VolumeAction("Volume down "+i,row.rectTransform,250,0,false);
                    volumes[i-ArcadeMenuState.MusicVolumeOption,1]=VolumeAction("Volume up "+i,row.rectTransform,315,0,true);
                }
            }
            optionValue=Text("Options value",options,0,-325,900,32,"",20,Cyan);
            optionHelp=Text("Options help",options,0,-365,1050,42,"",22,White);
            qualityHelp=Text("Quality help",options,0,-450,1100,28,"",16,muted);
            Text("Options back",options,0,-480,1100,28,"UP / DOWN  OPTION   •   LEFT / RIGHT  CHANGE   •   B / ESC  BACK",15,White);
            preview=Rect("Preview",root,0,0,1280,720);
            preview.localScale=levels.localScale;
            CoursePanel(preview,"Preview backing",menuMetal);
            previewTitle=Text("Preview title",preview,0,320,740,49,"",38,Gold);
            previewDetails=Text("Preview details",preview,0,279,1100,26,"",20,White);
            Graphic("Map rim",preview,0,6,1254,512,cell,ColorFrom("#30738C"));
            overview=Map("Preview course",preview,0,6,1248,506);
            previewFeatures=Text("Map features",preview,0,-265,1200,32,"",17,muted);
            previewUnlock=Text("Preview unlock",preview,488,-314,265,35,"ALL COURSES UNLOCKED",16,Cyan);
            play=Graphic("Play level",preview,-124,-314,226,49,tile,White).gameObject.AddComponent<Button>();
            playLabel=Text("Play label",play.GetComponent<RectTransform>(),0,0,220,42,"PLAY",25,Navy);
            demo=Action("Preview demo",preview,124,-314,226,49,"PREVIEW",White);
            backLevels=Action("Back to levels",preview,-508,317,226,43,"BACK TO LEVELS",White);
            close=Action("Close preview",preview,532,317,166,43,"HOME",White);
            play.GetComponent<Image>().raycastTarget=true;
            foreach(var button in new[]{play,demo,backLevels,close})UseManualNavigation(button);
            result=Rect("Result",root,0,0,1280,720);
            logoResult=Graphic("Result logo",result,0,275,635,318,logo,White);logoResult.preserveAspect=true;
            settingsResult=Icon("Result settings",result,-530,420,0);
            trophyResult=Icon("Result leaderboard",result,530,420,1);
            dock=Graphic("Result dock",result,0,-235,1100,285,plate,White).rectTransform;
            left=Rect("Result left",dock,-265,0,510,260);
            right=Rect("Result right",dock,265,0,510,260);
            resultTitle=Text("Result title",left,0,104,500,48,"",34,White);
            resultTitle.fontStyle=FontStyle.BoldAndItalic;
            resultScore=Text("Result score",left,0,63,510,34,"",22,Gold);
            var bonusPanel=Graphic("Result bonus",left,0,6,490,72,plate,White).rectTransform;
            bonusTitle=Text("Time bonus title",bonusPanel,-142,19,200,24,"",17,Cyan);
            bonusRemaining=Text("Time bonus seconds",bonusPanel,95,18,125,27,"",24,White);
            bonusPoints=Text("Time bonus points",bonusPanel,192,18,115,27,"",24,White);
            bonusDetail=Text("Time bonus detail",bonusPanel,0,-19,470,24,"",16,White);
            resultLevel=Text("Result level",left,0,-52,510,30,"",19,Gold);
            primary=Action("Primary result action",left,-112,-98,218,52,"NEXT LEVEL",Gold);
            homeResult=Action("Home result action",left,112,-98,190,52,"HOME",White);
            nextTitle=Text("Next heading",right,0,104,490,36,"NEXT LEVEL",25,Cyan);
            nextArt=Graphic("Next course card",right,0,16,340,148,plate,White);
            nextArt.raycastTarget=true;nextButton=nextArt.gameObject.AddComponent<Button>();
            resultArt=Map("Next artwork",nextArt.rectTransform,0,0,320,125);
            nextName=Text("Next course name",right,0,-74,500,28,"",21,White);
            nextNotes=Text("Next course notes",right,0,-105,500,25,"",17,muted);
            var cue=Text("Next course cue",nextArt.rectTransform,0,-48,280,25,"TAP TO CONTINUE",15,Gold);cue.raycastTarget=false;
            resultActions[0]=primary.GetComponent<Image>();resultActions[1]=homeResult.GetComponent<Image>();resultActions[2]=nextArt;
            promptBlocker=Graphic("Leaderboard blocker",result,0,0,1280,720,cell,new Color(0,0,0,.25f));promptBlocker.raycastTarget=true;
            prompt=Graphic("Leaderboard prompt",result,0,-20,660,385,plate,White).rectTransform;
            prompt.GetComponent<Image>().raycastTarget=true;
            promptTitle=Text("Prompt title",prompt,0,145,620,48,"TOP 10",35,Gold);
            promptBody=Text("Prompt body",prompt,0,64,590,120,"",21,White);
            initialsText=Text("Prompt initials",prompt,0,-4,450,55,"AAA",42,Cyan);
            allow=Action("Allow leaderboard",prompt,-115,-75,218,48,"ALLOW SCORES",White);
            deny=Action("Deny leaderboard",prompt,115,-75,218,48,"NO THANKS",White);
            save=Action("Save leaderboard",prompt,0,-75,218,48,"SAVE SCORE",Gold);
            closePrompt=Action("Close leaderboard",prompt,0,-140,160,42,"CLOSE",White);
            Hide();
        }

        private Button Icon(string name,RectTransform parent,float x,float y,int index)
        {
            var button=Graphic(name,parent,x,y,116,76,plate,White);button.raycastTarget=true;
            var icon=Graphic(name+" icon",button.rectTransform,0,12,42,42,ring,White);
            if(index==0)Wheel(icon);else Trophy(icon);
            Text(name+" label",button.rectTransform,0,-18,105,22,index==0?"SETTINGS":"LEADERBOARD",14,White);
            return button.gameObject.AddComponent<Button>();
        }
        private Button Action(string name,RectTransform parent,float x,float y,float w,float h,string title,Color tint)
        {
            var button=Graphic(name,parent,x,y,w,h,plate,White);button.raycastTarget=true;
            Text(name+" label",button.rectTransform,0,0,w-10,h-8,title,22,tint);
            return button.gameObject.AddComponent<Button>();
        }
        private Button VolumeAction(string name,RectTransform parent,float x,float y,bool plus)
        {
            var button=Graphic(name,parent,x,y,42,30,plate,White);button.raycastTarget=true;
            var horizontal=Graphic(name+" icon horizontal",button.rectTransform,0,0,15,3,cell,Cyan);
            horizontal.raycastTarget=false;
            if(plus)
            {
                var vertical=Graphic(name+" icon vertical",button.rectTransform,0,0,3,15,cell,Cyan);
                vertical.raycastTarget=false;
            }
            return button.gameObject.AddComponent<Button>();
        }

        public void Bind(Action<int> homeAction,Action<int> levelAction,Action<int> optionAction)
        {
            for(var i=0;i<ArcadeMenuState.HomeCount;i++)
            {
                var value=i;var button=homeButtons[i].gameObject.AddComponent<Button>();
                button.onClick.AddListener(()=>homeAction(value));
            }
            for(var i=0;i<buttons.Length;i++)
            {
                var value=Progression.At(i);buttons[i].onClick.AddListener(()=>levelAction(value));
            }
            for(var i=0;i<rows.Length;i++)
            {
                var value=i;rows[i].gameObject.AddComponent<Button>().onClick.AddListener(()=>optionAction(value));
            }
        }

        public void BindMusic(Action action)=>music.onClick.AddListener(()=>action());
        public void BindVolumes(Action<int,int> action)
        {
            for(var i=0;i<3;i++)
            {
                var option=i+ArcadeMenuState.MusicVolumeOption;
                volumes[i,0].onClick.AddListener(()=>action(option,-1));
                volumes[i,1].onClick.AddListener(()=>action(option,1));
            }
        }
        public void BindOptionsBack(Action action)=>optionsBack.onClick.AddListener(()=>action());
        public void BindLevelsBack(Action action)=>levelsBack.onClick.AddListener(()=>action());
        public void BindPreview(Action playAction,Action demoAction,Action levelsAction,Action closeAction)
        {
            play.onClick.AddListener(()=>playAction());demo.onClick.AddListener(()=>demoAction());
            backLevels.onClick.AddListener(()=>levelsAction());close.onClick.AddListener(()=>closeAction());
        }
        public void BindResult(Action next,Action home,Action settings,Action leaderboard,Action consent,Action refuse,Action close,Action submit)
        {
            primary.onClick.AddListener(()=>next());nextButton.onClick.AddListener(()=>next());homeResult.onClick.AddListener(()=>home());
            settingsResult.onClick.AddListener(()=>settings());trophyResult.onClick.AddListener(()=>leaderboard());
            allow.onClick.AddListener(()=>consent());deny.onClick.AddListener(()=>refuse());closePrompt.onClick.AddListener(()=>close());save.onClick.AddListener(()=>submit());
        }

        public void Hide()
        {
            root.gameObject.SetActive(false);
            home.gameObject.SetActive(false);levels.gameObject.SetActive(false);options.gameObject.SetActive(false);preview.gameObject.SetActive(false);result.gameObject.SetActive(false);
        }
        public void ShowHome(ArcadeMenuState state,int level,int unlocked,bool all,float time,bool muted)
        {
            Frame();
            root.gameObject.SetActive(true);veil.gameObject.SetActive(true);
            veil.color=new Color(.025f,.045f,.085f,.52f);
            home.gameObject.SetActive(true);levels.gameObject.SetActive(false);options.gameObject.SetActive(false);preview.gameObject.SetActive(false);result.gameObject.SetActive(false);
            course.text=ArcadeMenuState.Course(level);
            idle.text=state.IdleRemaining<=5&&state.Idle>0?"DEMO STARTS IN "+state.IdleRemaining:string.Empty;
            music.gameObject.SetActive(muted);
            for(var i=0;i<ArcadeMenuState.HomeCount;i++){homeButtons[i].color=i==2?new Color(0,0,0,0):White;if(i!=2)Mark(homeButtons[i],i==state.Home);}
            raceOutline.gameObject.SetActive(state.Home==2);
            var active=state.Quality!=QualityPreset.Medium;
            if(flagAnimated!=active){flagAnimated=active;painted=-1;}
            if(active)flagTime=time;else flagTime=0;
            if(painted<0||Mathf.Abs(flagTime-painted)>.08f){PaintFlag(flagTime);painted=flagTime;}
        }
        public void ShowLevels(int selected,int unlocked,bool all)
        {
            Frame();
            root.gameObject.SetActive(true);veil.gameObject.SetActive(true);
            home.gameObject.SetActive(false);levels.gameObject.SetActive(true);options.gameObject.SetActive(false);preview.gameObject.SetActive(false);result.gameObject.SetActive(false);
            if(lastLevel==selected&&lastUnlocked==unlocked&&lastAll==all)return;
            lastLevel=selected;lastUnlocked=unlocked;lastAll=all;
            levelsUnlock.text=all?"ALL COURSES UNLOCKED":unlocked<cards.Length?"A + B   UNLOCK ALL":string.Empty;
            levelsUnlock.color=all?Cyan:muted;
            for(var i=0;i<cards.Length;i++)
            {
                var card=cards[i];var n=Progression.At(i);
                Mark(card,n==selected);
                card.color=ColorFrom(n==selected?"#2B577E":"#1D3859");
                cardNames[i].color=n==selected?Gold:White;
                cardStatus[i].text=i+1<=unlocked||all?string.Empty:"PLAY LOCKED";
            }
        }
        public void ShowOptions(ArcadeMenuState state,QuestTier tier,RaceSimulation race)
        {
            Frame();
            root.gameObject.SetActive(true);veil.gameObject.SetActive(true);
            home.gameObject.SetActive(false);levels.gameObject.SetActive(false);options.gameObject.SetActive(true);preview.gameObject.SetActive(false);result.gameObject.SetActive(false);
            option=state.Option;
            optionTitle.text="CONTROLS AND QUALITY  /  "+(tier==QuestTier.Quest3?"QUEST 3":tier==QuestTier.Quest2?"QUEST 2":"HEADSET / DESKTOP");
            string[] labels={"CONTROLLER HAND","STEERING ASSIST","CAMERA MODE","QUALITY","COMFORT VIGNETTE","CONTROLLER VIBRATION","SPEED UNITS","RECENTER VIEW","RESET SETTINGS","MUSIC VOLUME","INTRO VOLUME","EFFECTS VOLUME","COMBAT"};
            string[] values={state.LeftHand?"LEFT HANDED":"RIGHT HANDED",race.SteeringAssist.ToString().ToUpperInvariant(),state.Immersive?"IMMERSIVE VR":"CLASSIC ARCADE",ArcadeMenuState.QualityLabel(state.Quality),state.Comfort?"ON":"OFF",state.Haptics?"ON":"OFF",state.Kph?"KPH":"MPH","A / ENTER","A / ENTER",Mathf.RoundToInt(state.MusicVolume*100)+"%",Mathf.RoundToInt(state.IntroVolume*100)+"%",Mathf.RoundToInt(state.EffectsVolume*100)+"%",state.Combat?"ON":"OFF"};
            for(var i=0;i<rows.Length;i++)
            {
                Mark(rows[i],i==option);
                rowLabels[i].text=labels[i];rowValues[i].text=values[i];
                rowLabels[i].color=i==option?Gold:White;rowValues[i].color=i==option?Cyan:White;
            }
            Mark(optionsBack.GetComponent<Image>(),option==ArcadeMenuState.BackOption);
            optionValue.text=option==ArcadeMenuState.BackOption?"BACK":values[option];
            optionHelp.text=option==ArcadeMenuState.BackOption?"A / ENTER  RETURN TO THE PREVIOUS SCREEN":
                option==0?(state.LeftHand?"LEFT HANDED: RIGHT STICK STEERS / RIGHT TRIGGER ACCELERATES":"RIGHT HANDED: LEFT STICK STEERS / LEFT TRIGGER ACCELERATES"):
                option==1?"OFF: PLAYER STEERS  /  LOW: 5%  /  MEDIUM: 10%  /  HIGH: 20%":
                option==2?"CLASSIC ARCADE IS A FLAT VIEW; IMMERSIVE VR USES PERSPECTIVE. Y CYCLES ALL FIVE CAMERAS.":
                option==3?ArcadeMenuState.QualityHint(state.Quality):
                option==4?"DIMS THE OUTER EDGE AT HIGH SPEED, WITH TURBO AND DURING BONUS ENTRY. IMMERSIVE VR ONLY.":
                option==5?"LIGHT PULSE WHEN FIRING; DAMAGE HITS SCALE WITH SEVERITY. PULSES BUILD BEFORE A MINI-GAME, NOT DURING IT.":
                option==6?"Dashboard speedometer in miles per hour (MPH) or kilometres per hour (KPH).":
                option==7?"Reset the headset-facing origin without changing the race.":
                option==8?"Restore controls and quality without deleting progress or scores.":
                option==9?"Race music volume. Left / right adjusts in 25% steps.":
                option==10?"Title music volume. Left / right adjusts in 25% steps.":
                option==ArcadeMenuState.CombatOption?"OFF for pure racing: no firing or enemy fire on the road. Space Battle keeps its weapons.":
                "Sound effects volume. Left / right adjusts in 25% steps.";
            if((option==7||option==8)&&state.Status.Length>0)optionHelp.text=state.Status;
            qualityHelp.text=tier==QuestTier.Quest3?"MEDIUM: 72 HZ  •  HIGH: 90 HZ  •  ULTRA: 120 HZ":tier==QuestTier.Quest2?"QUEST 2: MEDIUM / 72 HZ  •  HIGH AND ULTRA REQUIRE QUEST 3":"ULTRA REQUIRES QUEST 3  •  MEDIUM / HIGH AVAILABLE";
        }
        public void ShowPreview(int level,int selection,bool canPlay,bool all)
        {
            Frame();
            root.gameObject.SetActive(true);veil.gameObject.SetActive(true);
            home.gameObject.SetActive(false);levels.gameObject.SetActive(false);options.gameObject.SetActive(false);preview.gameObject.SetActive(true);result.gameObject.SetActive(false);
            var playImage=play.GetComponent<Image>();
            previewUnlock.gameObject.SetActive(all);
            Mark(playImage,canPlay&&selection==0);Mark(demo.GetComponent<Image>(),selection==1);
            playImage.color=ColorFrom(canPlay?"#FF9C38":"#334A65");
            Mark(backLevels.GetComponent<Image>(),selection==2);Mark(close.GetComponent<Image>(),selection==3);
            if(play.interactable!=canPlay||overview.Level!=level)
            {
                play.interactable=canPlay;
                playLabel.text=canPlay?"PLAY":"PLAY LOCKED";playLabel.color=canPlay?Navy:White;
                var d=TrackData.Get(level);var schedule=TrackSchedule.Get(level);
                previewTitle.text=Heading(d);
                previewDetails.text=d.Theme+"  •  "+Weather(d)+"  •  "+(d.Surface=="mixed pass"?"tarmac / gravel":d.Surface);
                var split=Array.Find(schedule.Splits,z=>!TrackSchedule.Feature(level,z.Id).HasValue);
                previewFeatures.text=(split.Lanes>0?split.Lanes+"-LANE "+(split.Wrap?"WRAP":"SPLIT")+"  •  ":"")+
                    (TrackSchedule.Bonus(level)?TrackSchedule.BonusName(level)+"  •  ":"")+"NEON: "+d.NeonNote;
                overview.Level=level;
            }
        }

        public void ShowResult(RaceSimulation race,ResultFlow flow,Leaderboard board,char[] initials,int cursor,bool submitted)
        {
            Frame();
            root.gameObject.SetActive(true);veil.gameObject.SetActive(true);veil.color=new Color(.025f,.045f,.085f,.62f);
            home.gameObject.SetActive(false);levels.gameObject.SetActive(false);options.gameObject.SetActive(false);preview.gameObject.SetActive(false);result.gameObject.SetActive(true);
            var over=race.State==RaceState.Over;var final=Progression.IsLast(race.Level)&&race.State==RaceState.Complete;var split=!over&&!final&&race.Mode!=RaceMode.DailyChallenge;
            dock.sizeDelta=new Vector2(split?1100:620,285);left.anchoredPosition=new Vector2(split?-265:0,0);right.gameObject.SetActive(split);
            resultTitle.text=over?(race.Drag&&race.Damage<100?"RIVAL WINS":"GAME OVER"):final?"CAMPAIGN COMPLETE":race.Mode==RaceMode.DailyChallenge?"DAILY CHALLENGE CLEAR":race.Mode==RaceMode.Endless?"ENDLESS STAGE CLEAR":race.Drag?"DRAG RACE WON":"LEVEL COMPLETE";
            resultScore.text="LEVEL SCORE: "+RaceResult.Score(race.DisplayedLevelScore)+" • TOTAL: "+RaceResult.Score(race.DisplayedScore);
            resultScore.fontSize=22;
            var rival=race.RivalDeltaSeconds==0?string.Empty:" • RIVAL "+(race.RivalDeltaSeconds<=0?"WIN ":"LOSS ")+(race.RivalDeltaSeconds>=0?"+":"")+race.RivalDeltaSeconds.ToString("0.0")+"s";
            var ghost=race.GhostDeltaSeconds==0?string.Empty:" • GHOST "+(race.GhostDeltaSeconds>=0?"+":"")+race.GhostDeltaSeconds.ToString("0.0")+"s";
            resultLevel.text=ArcadeMenuState.Course(race.Level)+rival+ghost;
            bonusTitle.transform.parent.gameObject.SetActive(!over);
            if(!over)
            {
                var time=race.Result;var display=time.Display;
                bonusTitle.text=time.Heading;bonusTitle.color=time.Penalty?ColorFrom("#FF6575"):Cyan;
                bonusRemaining.text=(display.Remaining>0?"+":display.Remaining<0?"-":"")+Mathf.Abs(display.Remaining)+"s";
                bonusPoints.text=RaceResult.Signed(display.Points);
                bonusDetail.text=(race.Drag?"AVERAGE x"+race.DragAverage.ToString("0.0")+" • ":"")+"TARGET "+RaceResult.Clock(time.TargetTime)+" • FINISH "+RaceResult.Clock(race.FinishTime)+(display.Complete&&time.Seconds!=0?" • "+Mathf.Abs(time.Seconds)+"s "+(time.Bonus?"FASTER":"SLOWER"):"");
            }
            primary.transform.Find("Primary result action label").GetComponent<Text>().text=over||race.Mode==RaceMode.DailyChallenge?"RETRY LEVEL":final?"RESTART CAMPAIGN":"NEXT LEVEL";
            for(var i=0;i<3;i++)Mark(resultActions[i],i==flow.Selection);
            if(split)
            {
                var data=TrackData.Get(Progression.Next(race.Level));
                nextName.text=Heading(data);nextNotes.text=data.Weather+" / "+data.Terrain;
                resultArt.Level=data.Id;
            }
            prompt.gameObject.SetActive(flow.Prompt);
            promptBlocker.gameObject.SetActive(flow.Prompt);
            if(!flow.Prompt)return;
            var consent=board.Consent;
            promptTitle.text="TOP 10";
            promptBody.text=consent==true?(submitted?"SCORE SAVED TO THIS HEADSET.":"ENTER THREE INITIALS TO SAVE YOUR SCORE.\n"+RaceResult.Score(race.Score)+"  •  LEVEL "+race.Level+"  •  "+race.LevelsPlayed+" LEVELS PLAYED"):
                "Scores stay only on this headset. Allow local storage to save three initials, score, level reached, levels played and date/time. No account, email or network.";
            if(board.LastError.Length>0)promptBody.text+="\n"+board.LastError;
            allow.gameObject.SetActive(consent!=true);deny.gameObject.SetActive(consent!=true);save.gameObject.SetActive(consent==true&&!submitted);
            Mark(allow.GetComponent<Image>(),flow.PromptSelection==0);Mark(deny.GetComponent<Image>(),flow.PromptSelection==1);Mark(closePrompt.GetComponent<Image>(),flow.PromptSelection==2);
            initialsText.gameObject.SetActive(consent==true&&!submitted);
            if(initialsText.gameObject.activeSelf)
            {
                var text=string.Empty;
                for(var i=0;i<3;i++)text+=i==cursor?"["+initials[i]+"]":" "+initials[i]+" ";
                initialsText.text=text;
            }
        }

        private void PaintFlag(float time)
        {
            for(var i=0;i<flagCells.Length;i++)
            {
                var x=i%12;var y=i/12;var u=x/11f;var phase=u*11-time*4;
                var fold=(Mathf.Sin(phase)*6+Mathf.Sin(u*19-time*6))*u;
                var item=flagCells[i].rectTransform;
                item.anchoredPosition=new Vector2(-130+x*23.65f,35-y*17.5f+fold);
                item.localRotation=Quaternion.Euler(0,0,Mathf.Cos(phase)*u*4);
                var darkCell=(x+y)%2==0;var shade=darkCell?.075f:1f;
                var tint=darkCell?Mathf.Max(0,Mathf.Cos(phase))*.13f:Mathf.Max(0,-Mathf.Cos(phase))*.25f;
                flagCells[i].color=new Color(shade+(darkCell?tint:-tint),shade+(darkCell?tint:-tint),shade+(darkCell?tint+.025f:-tint),1);
            }
        }
        private static void Wheel(Image icon)
        {
            var root=icon.rectTransform;
            for(var i=0;i<3;i++)
            {
                var spoke=Graphic("Wheel spoke",root,0,0,4,36,null,White);
                spoke.rectTransform.localRotation=Quaternion.Euler(0,0,i*120);
            }
        }
        private static void Trophy(Image icon)
        {
            var root=icon.rectTransform;
            Graphic("Trophy cup",root,0,4,20,21,null,White);
            Graphic("Trophy stem",root,0,-13,5,14,null,White);
            Graphic("Trophy foot",root,0,-19,23,4,null,White);
            for(var i=-1;i<=1;i+=2)Graphic("Trophy handle",root,i*15,8,13,4,null,White);
        }
        private static string Heading(TrackDefinition data)=>Progression.IsDrag(data.Id)?"DRAG x"+Progression.DragTarget(data.Id)+" • AIRFIELD":data.Id+" • "+data.Name;
        private void CoursePanel(RectTransform parent,string name,Sprite metal)
        {
            Graphic(name,parent,0,0,1280,704,metal,White);
            Graphic("Top accent",parent,0,350,1280,3,cell,ColorFrom("#37BCD9"));
            Graphic("Bottom accent",parent,0,-350,1280,3,cell,ColorFrom("#AF397D"));
        }
        private static string Weather(TrackDefinition data)=>data.Snowfall?"snowfall":data.Lighting=="night"&&data.Weather=="clear"?"clear night":data.Weather;
        private static void UseManualNavigation(Button button)
        {
            button.navigation=new Navigation{mode=Navigation.Mode.None};
            button.transition=Selectable.Transition.None;
        }
        private static CourseMap Map(string name,RectTransform parent,float x,float y,float w,float h)
        {
            var map=Rect(name,parent,x,y,w,h).gameObject.AddComponent<CourseMap>();
            map.raycastTarget=false;
            return map;
        }
        private static RectTransform Rect(string name,RectTransform parent,float x,float y,float w,float h)
        {
            var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);
            var rect=go.GetComponent<RectTransform>();rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);rect.anchoredPosition=new Vector2(x,y);rect.sizeDelta=new Vector2(w,h);return rect;
        }
        private static Image Graphic(string name,RectTransform parent,float x,float y,float w,float h,Sprite sprite,Color color)
        {
            var rect=Rect(name,parent,x,y,w,h);var image=rect.gameObject.AddComponent<Image>();image.sprite=sprite;image.color=color;image.raycastTarget=false;return image;
        }
        internal static void Mark(Image image,bool selected)
        {
            var outline=image.GetComponent<Outline>();if(outline==null)outline=image.gameObject.AddComponent<Outline>();
            outline.effectColor=Gold;outline.effectDistance=new Vector2(4,-4);outline.enabled=selected;
            image.color=selected?White:ColorFrom("#72849D");
        }
        private Text Text(string name,RectTransform parent,float x,float y,float w,float h,string text,int size,Color color)
        {
            var rect=Rect(name,parent,x,y,w,h);var label=rect.gameObject.AddComponent<Text>();label.font=font;label.fontSize=size;label.fontStyle=FontStyle.Bold;label.color=color;label.text=text;label.alignment=TextAnchor.MiddleCenter;label.raycastTarget=false;return label;
        }
    }
}
