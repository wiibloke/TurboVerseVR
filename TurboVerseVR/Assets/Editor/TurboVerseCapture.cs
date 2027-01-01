using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TurboVerse.Editor
{
    /// <summary>
    /// Renders reference frames for comparison with RebuildRequirements/Media.
    /// Run with graphics enabled (no -nographics):
    /// Unity -batchmode -quit -projectPath . -executeMethod TurboVerse.Editor.TurboVerseCapture.Capture
    /// </summary>
    public static class TurboVerseCapture
    {
        private const float Dt = RaceSimulation.FixedStep;

        public static void CaptureThemeSheet()
        {
            EditorSettings.asyncShaderCompilation=false;
            var output=Path.Combine(Directory.GetCurrentDirectory(),"Builds","ThemeSheet");Directory.CreateDirectory(output);
            for(var level=1;level<=20;level++)
            {
                var selected=level;
                Shot(output,$"level-{selected:00}",selected,race=>Advance(race,()=>race.Distance>120));
            }
        }

        public static void CaptureCorners()
        {
            EditorSettings.asyncShaderCompilation=false;
            var output=Path.Combine(Directory.GetCurrentDirectory(),"Builds","Corners");Directory.CreateDirectory(output);
            foreach(var level in new[]{4,12,18,19,20})
                foreach(var at in new[]{900,2100,3300,4500})
                {
                    var selected=level;var target=at;
                    Shot(output,$"level-{selected:00}-{target}",selected,race=>{race.SteeringAssist=Assist.High;Advance(race,()=>race.Distance>target);});
                }
        }

        public static void CaptureLaterScenery()
        {
            EditorSettings.asyncShaderCompilation=false;
            var output=Path.Combine(Directory.GetCurrentDirectory(),"Builds","LaterScenery");Directory.CreateDirectory(output);
            Shot(output,"level-02-terra",2,race=>Advance(race,()=>race.Distance>120));
            Shot(output,"level-03-neon",3,race=>{Advance(race,()=>race.Distance>120);race.SetWorld(WorldKind.Neon);});
            Shot(output,"level-07-terra",7,race=>Advance(race,()=>race.Distance>120));
            Shot(output,"level-20-neon",20,race=>{Advance(race,()=>race.Distance>120);race.SetWorld(WorldKind.Neon);});
        }

        public static void CaptureHud()
        {
            EditorSettings.asyncShaderCompilation=false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var output=Path.Combine(Directory.GetCurrentDirectory(),"Builds","Hud");Directory.CreateDirectory(output);
            var world=new GameObject("Arcade World").AddComponent<ArcadeWorld>();world.Build();
            var hud=new GameObject("HUD").AddComponent<ArcadeHud>();hud.Build(world.View,world.Rig);
            var rt=new RenderTexture(1280,720,24);var image=new Texture2D(1280,720,TextureFormat.RGB24,false);
            world.View.targetTexture=rt;world.View.aspect=1280f/720;
            var race=new RaceSimulation();race.Start(7);race.AccelerationAssist=Assist.Medium;
            for(var i=0;i<1500;i++)race.Step(Dt,new RaceInput(Mathf.Clamp(-race.Lateral*.5f,-1,1),true,false,false));
            world.SetLevel(7);
            void Shot(string name)
            {
                world.View.transform.localRotation=Quaternion.Euler(hud.Cockpit?14:10,0,0);
                for(var i=0;i<4;i++){world.RenderRace(race);hud.UpdateHud(race,true,false,false,race.Level,"");}
                UnityEngine.Canvas.ForceUpdateCanvases();world.View.Render();
                RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,1280,720),0,0);
                File.WriteAllBytes(Path.Combine(output,name+".png"),image.EncodeToPNG());
            }
            world.SetCamera(0,true);hud.Cockpit=false;hud.Immersive=true;Shot("chase");
            hud.Kph=true;Shot("chase-kph");hud.Kph=false;
            world.SetCamera(1,true);hud.Cockpit=true;Shot("cockpit");
            for(var i=0;i<20;i++)race.Step(Dt,new RaceInput(1,true,false,false));Shot("cockpit-steer");
            race.SetWorld(WorldKind.Neon);world.SetWorld(WorldKind.Neon);hud.SetWorld(WorldKind.Neon);Shot("cockpit-neon");
            world.SetCamera(0,true);hud.Cockpit=false;Shot("chase-neon");
            var state=new ArcadeMenuState{Option=7};
            hud.UpdateHud(race,false,false,false,race.Level,"");hud.Options(state,QuestTier.Quest3,race);
            UnityEngine.Canvas.ForceUpdateCanvases();world.View.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,1280,720),0,0);
            File.WriteAllBytes(Path.Combine(output,"settings-units.png"),image.EncodeToPNG());
            RenderTexture.active=null;world.View.targetTexture=null;Object.DestroyImmediate(rt);Object.DestroyImmediate(image);
        }

        public static void CaptureMaze()
        {
            EditorSettings.asyncShaderCompilation=false;
            var output=Path.Combine(Directory.GetCurrentDirectory(),"Builds","Maze");Directory.CreateDirectory(output);
            foreach(var xr in new[]{false,true})
            foreach(var level in new[]{3,19})
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                ArcadeHud.SimulateXr=xr;
                try
                {
                    var world=new GameObject("Arcade World").AddComponent<ArcadeWorld>();world.Build();
                    var hud=new GameObject("HUD").AddComponent<ArcadeHud>();hud.Build(world.View,world.Rig);
                    int w=xr?1024:1280,h=xr?1024:720;
                    var rt=new RenderTexture(w,h,24);var image=new Texture2D(w,h,TextureFormat.RGB24,false);
                    world.View.targetTexture=rt;
                    var race=new RaceSimulation();race.Start(level);world.SetLevel(level);
                    world.SetCamera(0,true);hud.Cockpit=false;hud.Immersive=true;
                    var lane=race.Entry;
                    RaceInput Drive()
                    {
                        if(race.Phase==RacePhase.Maze)
                        {
                            var m=race.Maze;var want=m.Upcoming!=null&&m.ToJunction<MazeRun.DecisionRange*1.6f?m.Upcoming.Correct*1.4f:0;
                            return new RaceInput(Mathf.Clamp((want-m.Lateral)*1.5f,-1,1),true,false,false);
                        }
                        return new RaceInput(Mathf.Clamp(((race.EntryAhead||race.OnEntryLane?lane.Centre:0)-race.Lateral)*3,-1,1),true,false,true);
                    }
                    void Shot(string name)
                    {
                        if(xr){world.View.transform.localRotation=Quaternion.identity;world.View.fieldOfView=95;world.View.aspect=1;}
                        else{world.View.aspect=(float)w/h;}
                        for(var i=0;i<4;i++){world.RenderRace(race);hud.HideFront();hud.UpdateHud(race,true,false,false,race.Level,"");}
                        UnityEngine.Canvas.ForceUpdateCanvases();world.View.Render();
                        RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,w,h),0,0);
                        File.WriteAllBytes(Path.Combine(output,(xr?"xr-":"desk-")+level+"-"+name+".png"),image.EncodeToPNG());
                    }
                    void Run(System.Func<bool> until){for(var i=0;i<60*400&&!until()&&!race.Finished;i++){race.Step(Dt,Drive());if(i%3==0)world.RenderRace(race);}}
                    Run(()=>race.Distance>600);Shot("0-road");Run(()=>race.Phase==RacePhase.EntryLane);Shot("a-lane");
                    Run(()=>race.Phase==RacePhase.TunnelBreakerTravel);Run(()=>race.MiniTime>.6f||race.Phase==RacePhase.Maze);Shot("b-travel");
                    Run(()=>race.Phase==RacePhase.Maze);for(var i=0;i<30;i++){race.Step(Dt,Drive());world.RenderRace(race);}Shot("c-start");
                    Run(()=>race.Maze.Upcoming!=null&&race.Maze.Current.Kind!=MazeRoadKind.Start&&race.Maze.ToJunction<14);Shot("d-fork");
                    Run(()=>race.Maze.Current.Kind==MazeRoadKind.Finish&&race.Maze.Current.Length-race.Maze.S<40);Shot("e-finish");
                    Run(()=>race.Maze.Phase==MazePhase.Won);Shot("f-won");
                    RenderTexture.active=null;world.View.targetTexture=null;Object.DestroyImmediate(rt);Object.DestroyImmediate(image);
                }
                finally{ArcadeHud.SimulateXr=false;}
            }
        }

        public static void CaptureTunnel()
        {
            EditorSettings.asyncShaderCompilation=false;
            var output=Path.Combine(Directory.GetCurrentDirectory(),"Builds","Tunnel");Directory.CreateDirectory(output);
            foreach(var level in new[]{2,3})
            foreach(var cockpit in new[]{false,true})
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                var world=new GameObject("Arcade World").AddComponent<ArcadeWorld>();world.Build();
                var hud=new GameObject("HUD").AddComponent<ArcadeHud>();hud.Build(world.View,world.Rig);
                const int w=1280,h=720;
                var rt=new RenderTexture(w,h,24);var image=new Texture2D(w,h,TextureFormat.RGB24,false);
                world.View.targetTexture=rt;world.View.aspect=(float)w/h;
                var race=new RaceSimulation();race.Start(level);world.SetLevel(level);
                world.SetCamera(cockpit?1:0,true);hud.Cockpit=cockpit;hud.Immersive=true;
                var lane=race.Entry;
                RaceInput Drive()=>new RaceInput(Mathf.Clamp(((race.EntryAhead||race.OnEntryLane?lane.Centre:0)-race.Lateral)*3,-1,1),true,false,true);
                void Shot(string name,System.Action headset=null)
                {
                    for(var i=0;i<4;i++){world.RenderRace(race);hud.HideFront();hud.UpdateHud(race,true,false,false,race.Level,"");}
                    headset?.Invoke();
                    UnityEngine.Canvas.ForceUpdateCanvases();world.View.Render();
                    RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,w,h),0,0);
                    File.WriteAllBytes(Path.Combine(output,level+(cockpit?"-cockpit-":"-chase-")+name+".png"),image.EncodeToPNG());
                }
                void Run(System.Func<bool> until){for(var i=0;i<60*400&&!until()&&!race.Finished;i++){race.Step(Dt,Drive());if(i%3==0)world.RenderRace(race);}}
                Run(()=>race.Distance>lane.Start-40);Shot("a-approach");
                Run(()=>race.OnEntryLane&&race.EntryDistance>lane.BendAt-30);Shot("b-bore");
                Run(()=>race.OnEntryLane&&race.EntryDistance>lane.BendAt+6);Shot("c-branch");
                if(level==2){Run(()=>race.Phase==RacePhase.TunnelBreaker);for(var i=0;i<120;i++)race.Step(Dt,Drive());Shot("d-breaker");
                    if(!cockpit){ArcadeHud.SimulateXr=true;try{Shot("e-breaker-xr",()=>{world.Rig.position=new Vector3(0,9,-6);world.View.transform.localRotation=Quaternion.Euler(12,0,0);world.View.fieldOfView=90;});}finally{ArcadeHud.SimulateXr=false;}}}
                RenderTexture.active=null;world.View.targetTexture=null;Object.DestroyImmediate(rt);Object.DestroyImmediate(image);
            }
        }

        // Approximates one Quest eye: level head, ~95 degree view, VR layout for menus and HUD.
        public static void CaptureHeadset()
        {
            EditorSettings.asyncShaderCompilation=false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var output=Path.Combine(Directory.GetCurrentDirectory(),"Builds","Headset");Directory.CreateDirectory(output);
            ArcadeHud.SimulateXr=true;
            try
            {
                var world=new GameObject("Arcade World").AddComponent<ArcadeWorld>();world.Build();
                var hud=new GameObject("HUD").AddComponent<ArcadeHud>();hud.Build(world.View,world.Rig);
                var rt=new RenderTexture(1024,1024,24);var image=new Texture2D(1024,1024,TextureFormat.RGB24,false);
                world.View.targetTexture=rt;
                var race=new RaceSimulation();race.Start(7);race.AccelerationAssist=Assist.Medium;
                for(var i=0;i<1500;i++)race.Step(Dt,new RaceInput(Mathf.Clamp(-race.Lateral*.5f,-1,1),true,false,false));
                world.SetLevel(7);
                void Save(string name)
                {
                    world.View.transform.localRotation=Quaternion.identity;world.View.fieldOfView=95;world.View.aspect=1;
                    UnityEngine.Canvas.ForceUpdateCanvases();world.View.Render();
                    RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,1024,1024),0,0);
                    File.WriteAllBytes(Path.Combine(output,name+".png"),image.EncodeToPNG());
                }
                void Race(string name,bool paused=false)
                {
                    for(var i=0;i<4;i++){world.RenderRace(race);hud.HideFront();hud.UpdateHud(race,true,paused,false,race.Level,"");}
                    Save(name);
                }
                world.SetCamera(0,true);hud.Cockpit=false;hud.Immersive=true;Race("chase");
                race.Start(1);race.AccelerationAssist=Assist.Medium;
                for(var i=0;i<1500;i++)race.Step(Dt,new RaceInput(Mathf.Clamp(-race.Lateral*.5f,-1,1),true,false,false));
                Race("level-01-chase");
                typeof(RaceSimulation).GetProperty(nameof(RaceSimulation.Turbo)).SetValue(race,1.5f);
                typeof(RaceSimulation).GetProperty(nameof(RaceSimulation.TurboPower)).SetValue(race,.7f);
                Race("level-01-boost");
                race.Start(21);race.AccelerationAssist=Assist.Medium;
                for(var i=0;i<1500;i++)race.Step(Dt,new RaceInput(0,true,false,false));
                Race("drag-chase");
                race.Start(7);race.AccelerationAssist=Assist.Medium;
                for(var i=0;i<1500;i++)race.Step(Dt,new RaceInput(Mathf.Clamp(-race.Lateral*.5f,-1,1),true,false,false));
                var edge=(UnityEngine.UI.Image)typeof(ArcadeHud).GetField("vignette",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(hud);
                edge.gameObject.SetActive(true);edge.color=new Color(0,0,0,.42f);Save("chase-vignette");edge.color=Color.clear;edge.gameObject.SetActive(false);
                world.SetCamera(1,true);hud.Cockpit=true;Race("cockpit");
                world.SetCamera(0,true);hud.Cockpit=false;Race("pause",true);
                var state=new ArcadeMenuState();var menus=new RaceSimulation();menus.Start(1);menus.Exit();
                void Menu(string name,System.Action show)
                {
                    world.Advance(0,0,0,false);world.Car.gameObject.SetActive(false);
                    hud.UpdateHud(menus,false,false,false,1,string.Empty);show();Save(name);
                }
                Menu("home",()=>hud.Home(state,1,1,false,false));
                Menu("levels",()=>hud.Levels(1,1,false));
                Menu("preview",()=>hud.PreviewLevel(5));
                Menu("settings",()=>hud.Options(state,QuestTier.Quest3,menus));
                RenderTexture.active=null;world.View.targetTexture=null;Object.DestroyImmediate(rt);Object.DestroyImmediate(image);
            }
            finally{ArcadeHud.SimulateXr=false;}
        }

        // Every camera in selection order, as one level Quest eye and on a desktop display.
        public static void CaptureCameras()
        {
            EditorSettings.asyncShaderCompilation=false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var output=Path.Combine(Directory.GetCurrentDirectory(),"Builds","Cameras");Directory.CreateDirectory(output);
            var world=new GameObject("Arcade World").AddComponent<ArcadeWorld>();world.Build();
            var hud=new GameObject("HUD").AddComponent<ArcadeHud>();hud.Build(world.View,world.Rig);
            var race=new RaceSimulation();race.Start(1);race.AccelerationAssist=Assist.Medium;
            for(var i=0;i<900;i++)race.Step(Dt,new RaceInput(Mathf.Clamp(-race.Lateral*.5f,-1,1),true,false,false));
            typeof(RaceSimulation).GetProperty(nameof(RaceSimulation.Turbo)).SetValue(race,2f);
            race.ApplyDamage(35);
            void Shot(string name,int mode,bool xr,float height=0,string toast=null)
            {
                ArcadeHud.SimulateXr=xr;
                var head=world.View.transform;head.localPosition=Vector3.up*height;head.localRotation=Quaternion.identity;
                world.SetCamera(mode,true);
                hud.Cockpit=mode==ArcadeMenuState.CockpitCamera;hud.Immersive=true;
                for(var i=0;i<4;i++){world.RenderRace(race);hud.HideFront();hud.UpdateHud(race,true,false,false,race.Level,"");if(toast!=null)hud.Toast(toast);}
                int width=xr?1024:1280,tall=xr?1024:720;
                var rt=new RenderTexture(width,tall,24){antiAliasing=4};var image=new Texture2D(width,tall,TextureFormat.RGB24,false);
                world.View.targetTexture=rt;world.View.aspect=width/(float)tall;if(xr)world.View.fieldOfView=95;
                for(var i=0;i<2;i++)hud.UpdateHud(race,true,false,false,race.Level,"");
                UnityEngine.Canvas.ForceUpdateCanvases();world.View.Render();
                RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,width,tall),0,0);
                File.WriteAllBytes(Path.Combine(output,name+".png"),image.EncodeToPNG());
                RenderTexture.active=null;world.View.targetTexture=null;Object.DestroyImmediate(rt);Object.DestroyImmediate(image);
            }
            try
            {
                for(var i=0;i<ArcadeMenuState.CameraOrder.Length;i++)
                {
                    var mode=ArcadeMenuState.CameraOrder[i];var name=i+1+"-"+ArcadeMenuState.CameraName(mode).ToLowerInvariant();
                    Shot(name,mode,true);Shot(name+"-raised",mode,true,.9f);Shot(name+"-desktop",mode,false);
                }
                hud.HudVisible=false;Shot("hud-off",ArcadeMenuState.ChaseCamera,true,0,"HUD OFF   •   B TO SHOW");hud.HudVisible=true;
                race.SetWorld(WorldKind.Neon);Shot("neon",ArcadeMenuState.ChaseCamera,true);
            }
            finally{ArcadeHud.SimulateXr=false;}
        }

        // One simulated Quest eye inside the cabin. "raised" repeats the view with the headset well above its
        // tracking origin, where a cabin fixed to the rig would sit far too low.
        public static void CaptureCockpit()
        {
            EditorSettings.asyncShaderCompilation=false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var output=Path.Combine(Directory.GetCurrentDirectory(),"Builds","Cockpit");Directory.CreateDirectory(output);
            ArcadeHud.SimulateXr=true;
            try
            {
                var world=new GameObject("Arcade World").AddComponent<ArcadeWorld>();world.Build();
                var hud=new GameObject("HUD").AddComponent<ArcadeHud>();hud.Build(world.View,world.Rig);
                var rt=new RenderTexture(1024,1024,24){antiAliasing=4};var image=new Texture2D(1024,1024,TextureFormat.RGB24,false);
                world.View.targetTexture=rt;
                var race=new RaceSimulation();
                void Drive(int level,int steps)
                {
                    race.Start(level);race.AccelerationAssist=Assist.Medium;
                    for(var i=0;i<steps;i++)race.Step(Dt,new RaceInput(Mathf.Clamp(-race.Lateral*.5f,-1,1),true,false,false));
                }
                void Shot(string name,float pitch=0,float yaw=0,float height=0)
                {
                    var head=world.View.transform;
                    head.localPosition=Vector3.up*height;head.localRotation=Quaternion.identity;
                    world.SetCamera(ArcadeMenuState.CockpitCamera,true);
                    hud.Cockpit=hud.Immersive=true;
                    for(var i=0;i<4;i++){world.RenderRace(race);hud.HideFront();hud.UpdateHud(race,true,false,false,race.Level,"");}
                    head.localRotation=Quaternion.Euler(pitch,yaw,0);
                    world.View.fieldOfView=95;world.View.aspect=1;
                    UnityEngine.Canvas.ForceUpdateCanvases();world.View.Render();
                    RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,1024,1024),0,0);
                    File.WriteAllBytes(Path.Combine(output,name+".png"),image.EncodeToPNG());
                }
                Drive(7,1500);
                Shot("ahead");Shot("raised",0,0,.9f);
                Shot("down-35",35);Shot("down-65",65);Shot("left",12,-55);Shot("right",12,55);Shot("up",-35);Shot("behind",15,150);
                for(var i=0;i<20;i++)race.Step(Dt,new RaceInput(1,true,false,false));
                Shot("steering");
                typeof(RaceSimulation).GetProperty(nameof(RaceSimulation.Turbo)).SetValue(race,2f);
                race.ApplyDamage(35);race.SetWorld(WorldKind.Neon);Shot("neon");Shot("neon-down",35);
                Drive(1,900);Shot("level-01");
                Drive(21,900);Shot("drag");
                RenderTexture.active=null;world.View.targetTexture=null;Object.DestroyImmediate(rt);Object.DestroyImmediate(image);
            }
            finally{ArcadeHud.SimulateXr=false;}
        }

        public static void CaptureGaps()
        {
            EditorSettings.asyncShaderCompilation=false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var output=Path.Combine(Directory.GetCurrentDirectory(),"Builds","Gaps");Directory.CreateDirectory(output);
            var world=new GameObject("Arcade World").AddComponent<ArcadeWorld>();world.Build();
            var hud=new GameObject("HUD").AddComponent<ArcadeHud>();hud.Build(world.View,world.Rig);
            var rt=new RenderTexture(1280,720,24);var image=new Texture2D(1280,720,TextureFormat.RGB24,false);
            world.View.targetTexture=rt;world.View.aspect=1280f/720;
            void ShotGap(string name,RaceSimulation race,System.Action setup)
            {
                setup();world.RenderRace(race);hud.UpdateHud(race,true,race.Paused,false,race.Level,"");
                UnityEngine.Canvas.ForceUpdateCanvases();world.View.Render();
                RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,1280,720),0,0);
                File.WriteAllBytes(Path.Combine(output,name+".png"),image.EncodeToPNG());
            }
            var race=new RaceSimulation();race.Start(1);race.AccelerationAssist=Assist.Medium;
            for(var i=0;i<race.Pickups.Length;i++)race.Pickups[i].Active=false;
            void Aim(float at,float target){for(var i=0;i<15000&&race.Distance<at;i++)race.Step(Dt,new RaceInput(Mathf.Clamp((target-race.Lateral)*.75f,-1,1),false,false,false));}
            Aim(760,0);Aim(820,-9);
            ShotGap("b-bonus",race,()=>{hud.Notify(race,GameEvent.RoadBonus);});
            race.Start(7);race.AccelerationAssist=Assist.Medium;
            for(var i=0;i<race.Pickups.Length;i++)race.Pickups[i].Active=false;
            var cyclone=TrackSchedule.Get(7).Cyclones[0];
            Aim(cyclone.At+8-70,0);Aim(cyclone.At+8-25,cyclone.Lane);
            ShotGap("cyclone",race,()=>{});
            ShotGap("pause",race,()=>{race.Pause();hud.BindPause(()=>{},()=>{},()=>{});});
            var state=new ArcadeMenuState();state.Option=5;
            hud.UpdateHud(race,false,false,false,race.Level,"");
            hud.Options(state,QuestTier.Quest3,race);
            UnityEngine.Canvas.ForceUpdateCanvases();world.View.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,1280,720),0,0);
            File.WriteAllBytes(Path.Combine(output,"controls.png"),image.EncodeToPNG());
            RenderTexture.active=null;world.View.targetTexture=null;Object.DestroyImmediate(rt);Object.DestroyImmediate(image);
        }

        public static void CaptureResults()
        {
            EditorSettings.asyncShaderCompilation=false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var output=Path.Combine(Directory.GetCurrentDirectory(),"Builds","Results");Directory.CreateDirectory(output);
            var world=new GameObject("Arcade World").AddComponent<ArcadeWorld>();world.Build();
            var hud=new GameObject("HUD").AddComponent<ArcadeHud>();hud.Build(world.View,world.Rig);
            var board=new Leaderboard();var flow=new ResultFlow();var initials=new[]{'A','A','A'};
            var rt=new RenderTexture(1280,720,24);var image=new Texture2D(1280,720,TextureFormat.RGB24,false);
            world.View.targetTexture=rt;world.View.aspect=1280f/720;
            void ShotResult(string name,int level,float actual,bool over=false,bool prompt=false,float age=0)
            {
                var race=new RaceSimulation();race.Start(level,RaceMode.Campaign,1);
                race.AddPickup(1976);
                if(over){race.ApplyDamage(100);for(var i=0;i<80&&race.State!=RaceState.Over;i++)race.Step(Dt,new RaceInput());}
                else race.CompleteLevel(actual);
                if(!over)race.AdvanceTimeBonus(age);
                flow.Reset();flow.Prompt=prompt;
                world.RenderRace(race);world.Car.gameObject.SetActive(!over);
                hud.UpdateHud(race,false,false,false,level,string.Empty);hud.Result(race,flow,board,initials,0,false);
                if(!over)hud.Celebrate(level==20,QualityPreset.High);
                hud.CelebrationTick(level==20?1.1f:.25f);
                UnityEngine.Canvas.ForceUpdateCanvases();world.View.Render();
                RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,1280,720),0,0);
                File.WriteAllBytes(Path.Combine(output,name+".png"),image.EncodeToPNG());
            }
            ShotResult("complete",1,150,false,false,2);
            ShotResult("counting",1,150,false,false,.35f);
            ShotResult("penalty",1,210,false,false,2);
            ShotResult("target",1,180);
            ShotResult("final",20,145,false,false,2);
            ShotResult("game-over",1,0,true);
            ShotResult("leaderboard",20,145,false,true,2);
            RenderTexture.active=null;world.View.targetTexture=null;Object.DestroyImmediate(rt);Object.DestroyImmediate(image);
        }

        public static void CaptureMenus()
        {
            EditorSettings.asyncShaderCompilation=false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var output=Path.Combine(Directory.GetCurrentDirectory(),"Builds","Menus");
            Directory.CreateDirectory(output);
            var world=new GameObject("Arcade World").AddComponent<ArcadeWorld>();world.Build();
            var hud=new GameObject("HUD").AddComponent<ArcadeHud>();hud.Build(world.View,world.Rig);
            var state=new ArcadeMenuState();var race=new RaceSimulation();race.Start(1);race.Exit();
            var rt=new RenderTexture(1280,720,24);var image=new Texture2D(1280,720,TextureFormat.RGB24,false);
            world.View.targetTexture=rt;world.View.aspect=1280f/720;
            void ShotMenu(string name,System.Action show)
            {
                world.Advance(0,0,0,false);world.Car.gameObject.SetActive(false);
                hud.UpdateHud(race,false,false,false,1,string.Empty);show();
                UnityEngine.Canvas.ForceUpdateCanvases();world.View.Render();
                RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,1280,720),0,0);
                File.WriteAllBytes(Path.Combine(output,name+".png"),image.EncodeToPNG());
            }
            ShotMenu("home",()=>hud.Home(state,1,1,false,false));
            state.Idle=27;ShotMenu("home-idle",()=>hud.Home(state,1,1,false,false));
            ShotMenu("levels",()=>hud.Levels(1,1,false));
            ShotMenu("levels-unlocked",()=>hud.Levels(20,1,true));
            ShotMenu("preview",()=>hud.PreviewLevel(5));
            ShotMenu("preview-locked",()=>hud.PreviewLevel(20,1,false));
            state.Option=4;ShotMenu("settings-quality",()=>hud.Options(state,QuestTier.Quest3,race));
            state.Quality=QualityPreset.Ultra;ShotMenu("settings-ultra",()=>hud.Options(state,QuestTier.Quest3,race));
            state.Quality=QualityPreset.Medium;ShotMenu("settings-quest2",()=>hud.Options(state,QuestTier.Quest2,race));
            state.Option=0;ShotMenu("settings-controls",()=>hud.Options(state,QuestTier.Quest3,race));
            RenderTexture.active=null;world.View.targetTexture=null;Object.DestroyImmediate(rt);Object.DestroyImmediate(image);
        }

        public static void CaptureOpenRoad()
        {
            EditorSettings.asyncShaderCompilation=false;
            var output=Path.Combine(Directory.GetCurrentDirectory(),"Builds","OpenRoad");
            Directory.CreateDirectory(output);
            foreach(var zone in new[]{WorldKind.Real,WorldKind.SciFi})
            foreach(var cockpit in new[]{false,true})
                Shot(output,zone+(cockpit?"-cockpit":"-chase"),1,race=>
                {
                    Advance(race,()=>race.Distance>120);
                    race.SetWorld(zone);
                },cockpit:cockpit);
            Shot(output,"corner",1,race=>Advance(race,()=>race.Distance>452));
            Shot(output,"gantry",1,race=>Advance(race,()=>race.Distance>1276));
            Shot(output,"slow",1,race=>Advance(race,()=>race.Distance>TrackSchedule.Get(1).Obstacles[1].At-21));
            Shot(output,"finish",1,race=>Advance(race,()=>race.Distance>2893));
            Shot(output,"start",1,race=>race.Enemies[0]=new Enemy{Variant=2,Active=true,Branch=1,X=3.5f,Z=4,Health=2},true);
            Shot(output,"level-02-control",2,race=>Advance(race,()=>race.Distance>120));
        }

        public static void CaptureGT()
        {
            EditorSettings.asyncShaderCompilation=false;
            var output=Path.Combine(Directory.GetCurrentDirectory(),"Builds","GT");
            Directory.CreateDirectory(output);
            System.Action<RaceSimulation> cruise=race=>Advance(race,()=>race.Distance>120);
            System.Action<RaceSimulation> steer=race=>
            {
                Advance(race,()=>race.Distance>120);
                for(var i=0;i<24;i++)race.Step(Dt,new RaceInput(1,true,false,false));
            };
            System.Action<ArcadeWorld> Orbit(Vector3 offset,float fov)=>world=>
            {
                world.Rig.position=world.Car.position+offset;
                world.View.transform.LookAt(world.Car.position+new Vector3(0,.55f,0));
                world.View.fieldOfView=fov;
            };
            Shot(output,"gt-chase",1,cruise);
            Shot(output,"gt-chase-steer",1,steer);
            Shot(output,"gt-corner",1,race=>Advance(race,()=>race.Distance>450));
            Shot(output,"gt-corner-close",1,race=>Advance(race,()=>race.Distance>450),frame:Orbit(new Vector3(-3.8f,1.5f,-5.6f),34));
            Shot(output,"gt-front34",1,cruise,frame:Orbit(new Vector3(3.6f,1.15f,5.6f),34));
            Shot(output,"gt-rear34",1,steer,frame:Orbit(new Vector3(-3.8f,1.5f,-5.6f),34));
            Shot(output,"gt-side",1,cruise,frame:Orbit(new Vector3(7.5f,.8f,.2f),32));
            Shot(output,"gt-top",1,cruise,frame:Orbit(new Vector3(2.2f,9.5f,.4f),34));
            Shot(output,"gt-parked",1,race=>{},frame:Orbit(new Vector3(3.6f,1.15f,5.6f),34));
            Shot(output,"gt-sci-front34",1,race=>{cruise(race);race.SetWorld(WorldKind.SciFi);},frame:Orbit(new Vector3(3.6f,1.15f,5.6f),34));
            Shot(output,"gt-sci-chase",1,race=>{steer(race);race.SetWorld(WorldKind.SciFi);});
            Shot(output,"gt-rivals",1,race=>
            {
                cruise(race);
                race.Enemies[0]=new Enemy{Active=true,Variant=0,Health=2,Branch=1,X=3.2f,Z=-9,Target=3,Timer=10,FireTimer=10};
                race.Enemies[1]=new Enemy{Active=true,Variant=1,Health=2,Branch=1,X=-3.4f,Z=-17,Target=-3,Timer=10,FireTimer=10};
                race.Enemies[2]=new Enemy{Active=true,Variant=2,Health=2,Branch=1,X=.4f,Z=-30,Target=0,Timer=10,FireTimer=10};
            });
            Debug.Log("TurboVerse GT captures written to "+output);
        }

        public static void CaptureGate()
        {
            EditorSettings.asyncShaderCompilation=false;
            var output=Path.Combine(Directory.GetCurrentDirectory(),"Builds","Gates");
            Directory.CreateDirectory(output);
            var junctions=TrackSchedule.Get(1).Junctions;
            for(var i=0;i<2;i++)
            {
                var index=i;var junction=junctions[index];
                foreach(var offset in new[]{70f,12f,-12f})
                {
                    var delta=offset;
                    Shot(output,(index==0?"terra-neon":"neon-terra")+"-"+(delta>0?delta.ToString("0"):"after"),1,race=>
                    {
                        if(index==1)
                        {
                            Advance(race,()=>race.Distance>junctions[0].At+35);
                            race.SetWorld(WorldKind.Neon);
                        }
                        Advance(race,()=>race.Distance>junction.At-250);
                        for(var n=0;n<1500&&race.Distance<junction.At-delta;n++)
                            race.Step(Dt,new RaceInput(junction.Side,true,false,false));
                    });
                }
            }
            Debug.Log("TurboVerse gate captures written to "+output);
        }

        public static void Capture()
        {
            EditorSettings.asyncShaderCompilation = false;
            var output = Path.Combine(Directory.GetCurrentDirectory(), "Builds", "Captures");
            Directory.CreateDirectory(output);
            Shot(output, "level-01-road", 1, race => Advance(race, () => race.Distance > 400));
            Shot(output, "level-01-approach", 1, race => Advance(race, () => race.Distance > race.Pickups[0].At-32));
            Shot(output, "level-01-pass", 1, race => Advance(race, () => race.Distance > race.Pickups[0].At-12));
            Shot(output, "level-01-cars", 1, race =>
            {
                race.Enemies[0]=new Enemy { Active=true, Variant=1, X=3.4f, Z=4, Branch=1, Health=2 };
                race.Pickups[0]=new Pickup { Active=true, Kind="fire", Lane=-3.5f, At=11 };
            }, true);
            Shot(output, "level-05-fire", 5, race =>
            {
                race.AddFire(2);
                for (var i=0;i<42;i++) race.Step(Dt,new RaceInput(0,true,false,true));
            });
            Shot(output, "level-03-tunnel-breaker", 3, race => Advance(race, () => race.Phase == RacePhase.TunnelBreaker && race.Breaker.Age > 3.5f));
            Shot(output, "level-04-space-launch", 4, race => Advance(race, () => race.Phase == RacePhase.SpaceLaunch && race.PhaseTime > 1.2f));
            Shot(output, "level-04-space-battle", 4, race => Advance(race, () => race.Phase == RacePhase.SpaceBattle && race.SpaceGame.PhaseTime > 2 && System.Linq.Enumerable.Count(race.SpaceGame.Enemies, e => e.Active && e.Z > -40) >= 2));
            Shot(output, "level-05-sci-fi", 5, race => Advance(race, () => race.World == WorldKind.SciFi && race.Distance > 900));
            Shot(output, "level-05-split", 5, race =>
            {
                Advance(race, () => race.Distance > 485);
                race.SetWorld(WorldKind.SciFi);
            });
            Shot(output, "level-01-junction", 1, race => Advance(race, () => race.Distance > 1200));
            Shot(output, "level-01-obstacle", 1, race => Advance(race, () => race.Distance > TrackSchedule.Get(1).Obstacles[0].At-35));
            Shot(output, "level-01-slow", 1, race => Advance(race, () => race.Distance > TrackSchedule.Get(1).Obstacles[1].At-35));
            Shot(output, "level-01-finish", 1, race => Advance(race, () => race.Distance > 2880));
            Shot(output, "level-01-corner", 1, race =>
            {
                Advance(race, () => race.Distance > 370);
                race.Enemies[0]=new Enemy{Active=true,Variant=1,Health=2,Branch=1,X=-2,Z=-45,Target=4,Timer=10,FireTimer=10};
                for(var i=0;i<20;i++)race.Step(Dt,new RaceInput(1,true,false,false));
            });
            Shot(output, "level-01-corner-close", 1, race =>
            {
                race.Enemies[0]=new Enemy{Active=true,Variant=1,Health=2,Branch=1,X=3.4f,Z=-6,Target=5,Timer=10,FireTimer=10};
                for(var i=0;i<20;i++)race.Step(Dt,new RaceInput(1,true,false,false));
            }, true);
            Debug.Log("TurboVerse captures written to " + output);
        }

        public static void CapturePremium()
        {
            EditorSettings.asyncShaderCompilation=false;
            var output=Path.Combine(Directory.GetCurrentDirectory(),"Builds","Premium");
            Directory.CreateDirectory(output);
            for(var level=1;level<=20;level++)
            {
                var selected=level;
                foreach(var world in new[]{WorldKind.Real,WorldKind.SciFi})
                {
                    var target=world;
                    Shot(output,$"level-{selected:00}-{(target==WorldKind.Real?"real":"sci-fi")}",selected,race=>
                    {
                        Advance(race,()=>race.Distance>120);
                        race.SetWorld(target);
                    });
                }
            }
            Debug.Log("TurboVerse premium reference captures written to "+output);
        }

        internal static void Advance(RaceSimulation race, System.Func<bool> done)
        {
            for (var i = 0; i < 60 * 240 && !done() && !race.Finished; i++)
                race.Step(Dt, new RaceInput(0, true, false, false));
            if(!done())throw new System.InvalidOperationException($"Level {race.Level} capture missed at {race.Distance} ({race.Phase})");
        }

        private static void Shot(string folder, string name, int level, System.Action<RaceSimulation> setup, bool closeUp=false,bool cockpit=false,System.Action<ArcadeWorld> frame=null)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var world = new GameObject("Arcade World").AddComponent<ArcadeWorld>();
            world.Build();
            world.SetCamera(cockpit?1:0,cockpit);
            world.View.transform.localRotation=Quaternion.Euler(10,0,0);
            var hud = new GameObject("HUD").AddComponent<ArcadeHud>();
            hud.Build(world.View, world.Rig);
            hud.Cockpit=cockpit;
            var race = new RaceSimulation();
            race.Start(level, RaceMode.LevelPreviewDemo, 7);
            setup(race);
            world.SetLevel(level);
            world.RenderRace(race);
            if(closeUp)
            {
                world.Rig.position=new Vector3(-3,2.3f,2.8f);
                world.View.transform.LookAt(world.Car.position+new Vector3(0,.8f,1));
                world.View.fieldOfView=46;
            }
            frame?.Invoke(world);
            hud.UpdateHud(race, true, false, false, level, string.Empty);
            Canvas.ForceUpdateCanvases();
            var texture = new RenderTexture(1280, 720, 24);
            world.View.targetTexture = texture;
            world.View.aspect = 1280f / 720f;
            world.View.Render();
            world.View.Render();
            RenderTexture.active = texture;
            var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            image.Apply();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG());
            RenderTexture.active = null;
            world.View.targetTexture = null;
            Object.DestroyImmediate(texture);
            Object.DestroyImmediate(image);
            Debug.Log($"Captured {name}: phase {race.Phase} distance {race.Distance:0.0} world {race.World}");
        }
    }
}
