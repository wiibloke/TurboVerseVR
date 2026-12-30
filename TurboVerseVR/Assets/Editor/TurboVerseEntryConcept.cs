using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TurboVerse.Editor
{
    // Unlike the original mock-up, these captures use the actual race, HUD and camera.
    public static class TurboVerseEntryConcept
    {
        public static void Capture()
        {
            EditorSettings.asyncShaderCompilation=false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var world=new GameObject("Arcade World").AddComponent<ArcadeWorld>();
            world.Build();
            world.View.transform.localRotation=Quaternion.Euler(10,0,0);
            var hud=new GameObject("HUD").AddComponent<ArcadeHud>();
            hud.Build(world.View,world.Rig);
            var target=new RenderTexture(1280,720,24);
            var image=new Texture2D(1280,720,TextureFormat.RGB24,false);
            var previous=RenderTexture.active;
            world.View.targetTexture=target;
            world.View.aspect=1280f/720;
            var input=new RaceInput(0,true,false,false);
            void Save(string path)
            {
                Canvas.ForceUpdateCanvases();
                world.View.Render();
                RenderTexture.active=target;
                image.ReadPixels(new Rect(0,0,1280,720),0,0);
                File.WriteAllBytes(path,image.EncodeToJPG(96));
            }
            try
            {
                for(int level=3;level<=20;level++)
                {
                    var lane=TrackSchedule.Get(level).Entry;
                    if(lane==null)continue;
                    var output=Path.Combine("Builds","EntryGameplay","L"+level);
                    Directory.CreateDirectory(output);
                    var race=new RaceSimulation();
                    race.Start(level,RaceMode.LevelPreviewDemo,7);
                    TurboVerseCapture.Advance(race,()=>race.Distance>=lane.Start-48);
                    var cockpit=level==15||level==16;
                    world.SetCamera(cockpit?1:0,cockpit);
                    hud.Cockpit=cockpit;
                    var frame=0;
                    for(;frame<420;frame++)
                    {
                        race.Step(RaceSimulation.FixedStep,input);
                        race.Step(RaceSimulation.FixedStep,input);
                        world.RenderRace(race);
                        hud.UpdateHud(race,true,false,false,level,string.Empty);
                        var entered=lane.Space?race.Phase==RacePhase.SpaceBattle:race.Phase==RacePhase.TunnelBreaker;
                        if(level<=4||frame%10==0||entered)Save(Path.Combine(output,$"{frame:D4}.jpg"));
                        if(entered)break;
                    }
                    if(frame==420)throw new System.InvalidOperationException($"L{level} missed the entry: {race.Distance} {race.Phase}");
                    Debug.Log($"L{level}: {lane.Direction} {race.Phase} after {frame+1} frames");
                    race.Start(level,RaceMode.ExplicitLevel,7);
                    for(int i=0;i<12000&&!race.Finished&&!race.InMiniGame&&race.Distance<lane.Start+14;i++)
                        race.Step(RaceSimulation.FixedStep,new RaceInput(-race.Lateral,true,false,true));
                    if(race.InMiniGame||race.Distance<lane.Start+14)throw new System.InvalidOperationException($"L{level} failed to bypass the fork");
                    world.RenderRace(race);
                    hud.UpdateHud(race,true,false,false,level,string.Empty);
                    Save(Path.Combine(output,"bypass.jpg"));
                }
            }
            finally
            {
                RenderTexture.active=previous;
                world.View.targetTexture=null;
                Object.DestroyImmediate(target);Object.DestroyImmediate(image);
            }
        }
    }
}
