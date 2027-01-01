using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;
using static TurboVerse.ArcadeArt;

namespace TurboVerse
{
    public sealed class ArcadeWorld : MonoBehaviour
    {
        private readonly Dictionary<string,Material> materials=new Dictionary<string,Material>();
        private readonly Dictionary<string,Material[]> icons=new Dictionary<string,Material[]>();
        private readonly MeshRenderer[] pickups=new MeshRenderer[RaceSimulation.PickupCount];
        private readonly Transform[] shots=new Transform[RaceSimulation.ShotCount];
        private readonly Transform[] hazardRoots=new Transform[RaceSimulation.EnemyShotCount];
        private readonly Transform[] hazardBullets=new Transform[RaceSimulation.EnemyShotCount];
        private readonly Transform[] hazardMissiles=new Transform[RaceSimulation.EnemyShotCount];
        private readonly Transform[] hazardMines=new Transform[RaceSimulation.EnemyShotCount];
        private readonly ArcadeCars.Model[] rivals=new ArcadeCars.Model[18];
        private readonly Transform[] jets=new Transform[2];
        private readonly GameObject[] hexes=new GameObject[RaceSimulation.PickupCount];
        private readonly Transform[] cyclones=new Transform[3],roadBonuses=new Transform[2];
        private WeatherEffects weather;
        private DamageEffects damageEffects;
        private Material jetMaterial;
        private static readonly int CarScroll=Shader.PropertyToID("_TVCarScroll");
        private MovingRoad road;
        private Roadside roadside;
        private WorldGate gate;
        private MiniGameViews minis;
        private DragStripView dragStrip;
        public DragStripView DragStrip=>dragStrip;
        private ArcadeCars.Model player;
        private ArcadeCars cars;
        private readonly CarHandling handling=new CarHandling();
        private Transform sky,sun,sunHalo,moon,nightStars,previewRoot,flame,shield,traffic,ghostCar;
        private Material skyMaterial;
        private Texture2D horizon,nebula;
        private TrackDefinition theme;
        private WorldKind world;
        private bool spaceCamera, cockpit, front;
        private Transform headsetOrigin,cameraTilt;
        private TrackedPoseDriver headsetDriver;
        private XRInputSubsystem headsetInput;
        private readonly List<XRInputSubsystem> headsetInputs=new List<XRInputSubsystem>();
        private bool headsetAligned;
        private float headsetTrackingTime=-1;
        private Vector3 roadRig;
        private Quaternion roadLook=Quaternion.identity;
        private float roadFov=62;
        private bool overhead;
        public const float OverheadCameraHeight=14,OverheadCameraZ=-7.8f,OverheadPitch=36.5f,CloseCameraZ=1.2f,FrontCameraHeight=1.5f,FrontCameraAhead=2.6f,ClassicCameraOrthographicSize=14;
        private float lastGate=-1;
        private int gateLevel;
        private WorldKind gateFrom,gateTo;

        public Transform Car { get; private set; }
        public Transform Rig { get; private set; }
        public Camera View { get; private set; }
        public float Travel { get; private set; }
        public event System.Action HeadsetAligned;
        /// <summary>The driver's resting eye point in rig space. The headset reports its height from an arbitrary
        /// tracking origin, so the cabin is fitted to this point; the tracked camera is never moved.</summary>
        public Vector3 SeatEye=>headsetOrigin.localRotation*(cameraTilt.localRotation*restingHead);
        private Vector3 restingHead;
        private void FitSeat()=>restingHead=ArcadeHud.Xr?View.transform.localPosition:Vector3.zero;
        public bool Overhead=>overhead;
        // Only the overhead view tilts the headset's space, so its car sits in a level gaze.
        private void Tilt(float amount)=>cameraTilt.localRotation=Quaternion.Euler(ArcadeHud.Xr&&overhead?OverheadPitch*amount:0,0,0);
        public int WarmedVariants=>VisualWarmup.Variants;
        public bool Recenter()
        {
            if(!TryReadHeadsetAlignment(out var alignment))return false;
            ApplyHeadsetAlignment(alignment);
            return true;
        }

        private void LateUpdate()
        {
            if(headsetDriver==null)return;
            if(headsetInput==null||!headsetInput.running)
            {
                UnbindHeadsetInput();
                SubsystemManager.GetSubsystems(headsetInputs);
                headsetInput=headsetInputs.Find(input=>input.running);
                if(headsetInput==null)return;
                headsetInput.trackingOriginUpdated+=TrackingOriginUpdated;
                ResetHeadsetAlignment();
            }
            if(headsetAligned)return;
            if(!TryReadHeadsetAlignment(out var alignment)){headsetTrackingTime=-1;return;}
            if(headsetTrackingTime<0)headsetTrackingTime=Time.unscaledTime;
            if(Time.unscaledTime-headsetTrackingTime>=.25f)ApplyHeadsetAlignment(alignment);
        }

        private void OnDisable()=>UnbindHeadsetInput();

        private void UnbindHeadsetInput()
        {
            if(headsetInput!=null)headsetInput.trackingOriginUpdated-=TrackingOriginUpdated;
            headsetInput=null;
        }

        private void OnApplicationFocus(bool focused){if(focused)ResetHeadsetAlignment();}
        private void TrackingOriginUpdated(XRInputSubsystem input)=>ResetHeadsetAlignment();
        private void ResetHeadsetAlignment(){headsetAligned=false;headsetTrackingTime=-1;}

        private bool TryReadHeadsetAlignment(out Quaternion alignment)
        {
            alignment=Quaternion.identity;
            var action=headsetDriver?.trackingStateInput.action;
            return action!=null&&(action.ReadValue<int>()&(int)InputTrackingState.Rotation)!=0
                &&TryHeadsetAlignment(View.transform.localRotation,out alignment);
        }

        public static bool TryHeadsetAlignment(Quaternion pose,out Quaternion alignment)
        {
            var forward=Vector3.ProjectOnPlane(pose*Vector3.forward,Vector3.up);
            alignment=Quaternion.identity;
            if(forward.sqrMagnitude<.01f)return false;
            alignment=Quaternion.AngleAxis(Vector3.SignedAngle(forward,Vector3.forward,Vector3.up),Vector3.up);
            return true;
        }

        private void ApplyHeadsetAlignment(Quaternion alignment)
        {
            // Recenter only affects horizontal headset gaze; camera framing remains independent.
            headsetOrigin.localRotation=alignment;
            headsetAligned=true;
            FitSeat();
            HeadsetAligned?.Invoke();
        }
        public void MenuCamera(){if(!UnityEngine.XR.XRSettings.enabled)View.transform.localRotation=Quaternion.Euler(10,0,0);}

        private Material Mat(string key,Color color,bool glow=false,bool transparent=false)
        {
            if (!materials.TryGetValue(key,out var material))
            {
                material=ArcadeArt.Material(color,glow,transparent);
                materials.Add(key,material);
            }
            return material;
        }

        public void Build()
        {
            View=Camera.main;
            if (View==null) View=new GameObject("Main Camera",typeof(Camera),typeof(AudioListener)).GetComponent<Camera>();
            View.tag="MainCamera";
            Rig=new GameObject("Arcade Rig").transform;
            Rig.SetParent(transform,false);
            headsetOrigin=new GameObject("Headset Tracking Origin").transform;
            headsetOrigin.SetParent(Rig,false);
            cameraTilt=new GameObject("Camera framing").transform;
            cameraTilt.SetParent(headsetOrigin,false);
            View.transform.SetParent(cameraTilt,false);
            View.transform.localPosition=Vector3.zero;
            View.transform.localRotation=Quaternion.identity;
            if (UnityEngine.XR.XRSettings.enabled)
            {
                var driver=View.GetComponent<TrackedPoseDriver>();
                if (driver==null)
                {
                    driver=View.gameObject.AddComponent<TrackedPoseDriver>();
                    driver.positionInput=new InputActionProperty(new InputAction("Head position",binding:"<XRHMD>/centerEyePosition"));
                    driver.rotationInput=new InputActionProperty(new InputAction("Head rotation",binding:"<XRHMD>/centerEyeRotation"));
                    driver.trackingStateInput=new InputActionProperty(new InputAction("Head tracking",binding:"<XRHMD>/trackingState"));
                }
                driver.trackingType=TrackedPoseDriver.TrackingType.RotationAndPosition;
                headsetDriver=driver;
            }
            View.nearClipPlane=.05f;
            View.farClipPlane=450;
            View.clearFlags=CameraClearFlags.SolidColor;
            SetCamera(0,false);
            RenderSettings.fog=true;
            RenderSettings.fogMode=FogMode.Linear;
            RenderSettings.fogStartDistance=85;
            RenderSettings.fogEndDistance=325;
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
            road=new MovingRoad(transform);
            roadside=new Roadside(transform,road);
            gate=new WorldGate(transform);
            skyMaterial=ArcadeArt.Material(Color.white,true);
            skyMaterial.SetFloat("_Fog",0);
            skyMaterial.SetFloat("_SkyMode",1);
            horizon=SkyTexture(false);
            nebula=SkyTexture(true);
            sky=Shape(transform,"Arcade sky",PrimitiveType.Quad,skyMaterial,new Vector3(0,45,290),new Vector3(810,510,1)).transform;
            sun=Shape(transform,"Sun",PrimitiveType.Sphere,Mat("sun",Gold,true),new Vector3(-63,43,158),Vector3.one*10).transform;
            var halo=ArcadeArt.Material(ColorFrom("#FFD86A"),true,true);halo.SetFloat("_Fog",0);halo.color=new Color(.95f,.7f,.22f,.15f);
            sunHalo=Shape(transform,"Sun halo",PrimitiveType.Sphere,halo,new Vector3(-42,52,180),Vector3.one*36).transform;
            sunHalo.gameObject.SetActive(false);
            moon=Shape(transform,"Moon",PrimitiveType.Sphere,Mat("moon",ColorFrom("#DCEBFF"),true),new Vector3(-60,48,165),Vector3.one*6).transform;
            var stars=new ArcadeMesh();var random=new System.Random(18);
            for(var i=0;i<140;i++)stars.Box(White,new Vector3((float)random.NextDouble()*260-130,55+(float)random.NextDouble()*100,160),Vector3.one*(.15f+(float)random.NextDouble()*.4f));
            nightStars=ArcadeMesh.Attach(transform,"Night stars",stars.Bake("Night stars"),Mat("nightstars",White,true)).transform;

            cars=new ArcadeCars();
            Car=new GameObject("Player car").transform;
            Car.SetParent(transform,false);
            player=new ArcadeCars.Model(cars,Car,0);
            ghostCar=Shape(transform,"Ghost car",PrimitiveType.Cube,ArcadeArt.Material(new Color(.35f,.86f,1,.28f),true,true),new Vector3(0,.8f,8),new Vector3(1.7f,.95f,3.8f)).transform;
            ghostCar.gameObject.SetActive(false);
            traffic=new GameObject("Road traffic").transform;
            traffic.SetParent(transform,false);
            for (var i=0;i<rivals.Length;i++)
            {
                rivals[i]=new ArcadeCars.Model(cars,traffic,1);
                rivals[i].Root.gameObject.SetActive(false);
            }
            BuildRoadEffects();
            weather=new WeatherEffects(transform);
            damageEffects=new DamageEffects(Car);
            for(var i=0;i<cyclones.Length;i++)
            {
                var root=new GameObject("Cyclone "+i).transform;root.SetParent(traffic,false);
                for(var n=0;n<6;n++)
                {
                    var ring=ArcadeMesh.Attach(root,"Cyclone ring "+n,RingMesh(2.5f,2.1f,36),Mat("cyclone",new Color(.65f,.42f,.2f,.48f),true,true)).transform;
                    ring.localRotation=Quaternion.Euler(90,0,0);ring.localPosition=Vector3.up*(.3f+n*.8f);ring.localScale=Vector3.one*(1-n*.12f);
                }
                cyclones[i]=root;root.gameObject.SetActive(false);
            }
            for(var i=0;i<roadBonuses.Length;i++)
            {
                var root=new GameObject("B bonus "+i).transform;root.SetParent(traffic,false);
                var ring=ArcadeMesh.Attach(root,"Bonus ring",RingMesh(1.5f,1.2f),Mat("bonus",Gold,true)).transform;
                ring.localPosition=Vector3.up*1.6f;
                var label=new GameObject("B marker",typeof(TextMesh),typeof(MeshRenderer));label.transform.SetParent(root,false);
                label.transform.localPosition=new Vector3(0,1.6f,-.04f);var text=label.GetComponent<TextMesh>();text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");text.fontSize=64;text.characterSize=.15f;text.anchor=TextAnchor.MiddleCenter;text.alignment=TextAlignment.Center;text.text="B";text.color=Gold;
                roadBonuses[i]=root;root.gameObject.SetActive(false);
            }
            minis=new GameObject("Mini games",typeof(MiniGameViews)).GetComponent<MiniGameViews>();
            minis.transform.SetParent(transform,false);
            minis.Build((k,c,g)=>Mat(k,c,g),(parent,variant)=>
            {
                var model=new ArcadeCars.Model(cars,parent,variant%3+1);
                model.Show(variant%3+1,parent.name.StartsWith("Space"),false,true);
                model.Detail(2);
            },icons["Fire"][(int)WorldKind.SciFi]);
            dragStrip=new DragStripView(transform,(k,c,g)=>Mat(k,c,g),(parent,variant)=>
            {
                var model=new ArcadeCars.Model(cars,parent,variant%3+1);
                model.Show(variant%3+1,false,false,true);
                model.Detail(2);
            },icons["Turbo"][(int)WorldKind.Real]);
            SetLevel(1);
            SetWorld(WorldKind.Real);
            Advance(0,0,0,false);
        }

        private void BuildRoadEffects()
        {
            foreach (var name in new[]{"Speed","Shield","Health","Turbo","Fire","Bullet","Missile","Landmine"})
            {
                var pair=new Material[2];
                for (var i=0;i<2;i++)
                {
                    var path="Icons/"+name+(i==0 ? "_Real" : "_SciFi");
                    var texture=Resources.Load<Texture2D>(path);
                    if (texture==null) throw new System.InvalidOperationException("Missing road art: "+path);
                    pair[i]=ArcadeArt.Material(Color.white,true,true);
                    pair[i].mainTexture=texture;
                }
                icons.Add(name,pair);
            }
            var halo=RingMesh(1.43f,1.34f);
            var footprint=RingMesh(.92f,.78f);
            var rim=ArcadeArt.Material(new Color(.54f,1,1,.88f),true,true);
            var warning=ArcadeArt.Material(new Color(1,.08f,.05f,.94f),true,true);
            var glow=ArcadeArt.Material(new Color(.28f,.94f,1,.22f),true,true);
            var outer=RingMesh(1.57f,1.27f);
            var hex=ArcadeArt.Material(White,true,true);
            hex.mainTexture=OpenRoad.Texture("Hex");
            for (var i=0;i<pickups.Length;i++)
            {
                var marker=new GameObject("Road upgrade").transform;
                marker.SetParent(traffic,false);
                ArcadeMesh.Attach(marker,"Pickup halo",halo,rim);
                ArcadeMesh.Attach(marker,"Pickup glow",outer,glow);
                var ring=ArcadeMesh.Attach(marker,"Road ring",footprint,rim).transform;
                ring.localPosition=Vector3.down*1.36f;
                ring.localRotation=Quaternion.Euler(90,0,0);
                var icon=Shape(marker,"Pickup icon",PrimitiveType.Quad,icons["Speed"][0],new Vector3(0,0,-.04f),Vector3.one*2.5f);
                pickups[i]=icon.GetComponent<MeshRenderer>();
                hexes[i]=Shape(marker,"Hex beacon",PrimitiveType.Quad,hex,Vector3.zero,Vector3.one*3.2f);
                marker.gameObject.SetActive(false);
            }
            for (var i=0;i<hazardRoots.Length;i++)
            {
                var root=new GameObject("Enemy projectile").transform;
                root.SetParent(traffic,false);
                var bullet=Shape(root,"Bullet model",PrimitiveType.Cylinder,Mat("hazard-bullet",new Color(.98f,.84f,.22f,.95f),true,true),Vector3.zero,new Vector3(.16f,.48f,.16f)).transform;
                bullet.localRotation=Quaternion.Euler(90,0,0);
                var missile=new GameObject("Missile model").transform;
                missile.SetParent(root,false);
                var body=Shape(missile,"Missile body",PrimitiveType.Cylinder,Mat("hazard-missile",new Color(.9f,.32f,.22f,.95f),true,true),Vector3.zero,new Vector3(.22f,.62f,.22f)).transform;
                body.localRotation=Quaternion.Euler(90,0,0);
                for(var fin=0;fin<4;fin++)
                {
                    var wing=Shape(missile,"Missile fin "+fin,PrimitiveType.Cube,Mat("hazard-fin",new Color(.95f,.95f,.95f,.9f),true,true),Vector3.zero,new Vector3(.02f,.14f,.22f)).transform;
                    wing.localPosition=new Vector3(0,0,-.22f);
                    wing.localRotation=Quaternion.Euler(0,0,fin*90);
                }
                var mine=Shape(root,"Mine model",PrimitiveType.Sphere,Mat("hazard-mine",new Color(.9f,.56f,.2f,.96f),true,true),Vector3.zero,new Vector3(.5f,.22f,.5f)).transform;
                var beacon=Shape(mine,"Mine light",PrimitiveType.Sphere,Mat("hazard-mine-light",new Color(1,.15f,.12f,.85f),true,true),new Vector3(0,.35f,0),Vector3.one*.18f).transform;
                var ring=ArcadeMesh.Attach(root,"Mine warning",footprint,warning).transform;
                ring.localScale=Vector3.one*.5f;
                ring.localPosition=Vector3.down*.55f;
                hazardRoots[i]=root;
                hazardBullets[i]=bullet;
                hazardMissiles[i]=missile;
                hazardMines[i]=mine;
                root.gameObject.SetActive(false);
                bullet.gameObject.SetActive(false);
                missile.gameObject.SetActive(false);
                mine.gameObject.SetActive(false);
                beacon.gameObject.SetActive(true);
            }
            var bolt=new ArcadeMesh();
            bolt.Round(Gold,Vector3.zero,Vector3.one,10,(-.8f,.08f),(-.5f,.16f),(.18f,.16f),(.52f,.025f));
            bolt.Round(White,Vector3.zero,Vector3.one,10,(-.65f,.065f),(.2f,.065f),(.48f,.02f));
            bolt.Round(Cyan,Vector3.zero,Vector3.one,10,(-1.05f,.03f),(-.65f,.08f));
            var tracer=bolt.Bake("Plasma tracer");
            for (var i=0;i<shots.Length;i++)
            {
                shots[i]=ArcadeMesh.Attach(traffic,"Player shot",tracer,Mat("tracer",Color.white,true)).transform;
                shots[i].gameObject.SetActive(false);
            }
            var exhaust=new ArcadeMesh();
            exhaust.Round(ColorFrom("#FF873C"),Vector3.zero,Vector3.one,12,(0,.47f),(.12f,.5f),(1,.012f));
            exhaust.Round(ColorFrom("#FFE6A1"),Vector3.zero,Vector3.one,12,(-.04f,.31f),(.08f,.33f),(.77f,.01f));
            flame=ArcadeMesh.Attach(Car,"Afterburner",exhaust.Bake("Exhaust"),ArcadeArt.Material(new Color(1,1,1,.36f),true,true)).transform;
            flame.localPosition=new Vector3(0,.65f,-1.79f);
            flame.localRotation=Quaternion.Euler(-90,0,0);
            jetMaterial=ArcadeArt.Material(White,true,true);
            jetMaterial.mainTexture=OpenRoad.Texture("Boost");
            for(var i=0;i<2;i++)
            {
                jets[i]=Shape(Car,"Ion jet",PrimitiveType.Quad,jetMaterial,Vector3.zero,Vector3.one).transform;
                jets[i].localRotation=Quaternion.Euler(90,0,0);
                jets[i].gameObject.SetActive(false);
            }
            shield=Shape(Car,"Immunity field",PrimitiveType.Sphere,ArcadeArt.Material(new Color(.18f,.92f,1,.16f),true,true),
                new Vector3(0,.76f,0),new Vector3(3.1f,2.35f,4.7f)).transform;
            shield.gameObject.SetActive(false);
        }

        private static Texture2D SkyTexture(bool sci)
        {
            var texture=new Texture2D(256,128,TextureFormat.RGBA32,false) { wrapMode=TextureWrapMode.Mirror };
            var violet=ColorFrom("#825FDA");
            var blue=ColorFrom("#0A1430");
            for (var y=0;y<128;y++)
            for (var x=0;x<256;x++)
            {
                var h=(y-52)/128f;
                var cloud=Mathf.PerlinNoise(x*.057f,y*.31f);
                var band=Mathf.Exp(-Mathf.Abs(h+.035f*Mathf.Sin(x*.075f))*9);
                var color=sci ? Color.Lerp(blue,violet,band*cloud*1.45f) :
                    Color.white*Mathf.Lerp(.43f,1,band*.14f+Mathf.SmoothStep(0,1,Mathf.InverseLerp(.62f,.95f,cloud))*.35f);
                color.a=1;
                texture.SetPixel(x,y,color);
            }
            texture.Apply(false,true);
            return texture;
        }

        public void SetWorld(WorldKind value)
        {
            world=value;
            road.SetWorld(world);
            ApplyTheme();
        }

        public void SetLevel(int level)
        {
            var next=TrackData.Get(level);
            if (theme==next) return;
            theme=next;
            sky.GetComponent<MeshRenderer>().enabled=false;
            for(var i=0;i<pickups.Length;i++)
            {
                var marker=pickups[i].transform.parent;
                marker.Find("Pickup halo").gameObject.SetActive(false);
                marker.Find("Pickup glow").gameObject.SetActive(false);
                hexes[i].SetActive(true);
                pickups[i].transform.localScale=Vector3.one*1.68f;
            }
            road.SetLevel(theme);
            roadside.SetLevel(theme.Id);
            ApplyTheme();
        }

        public void PrepareLevel(int level)
        {
            var steps=PrepareLevelSteps(level);
            while(steps.MoveNext()){}
        }

        public System.Collections.IEnumerator PrepareLevelSteps(int level,System.Action<float,string> progress=null)
        {
            progress?.Invoke(.05f,"PREPARING LEVEL");
            yield return null;
            SetLevel(level);
            progress?.Invoke(.4f,"BUILDING SCENERY");
            yield return null;
            minis.Prepare(level);
            progress?.Invoke(.75f,"COMPILING SHADERS");
            yield return null;
            VisualWarmup.Warm(transform);
            progress?.Invoke(1,"READY");
            yield return null;
        }

        public void SetQuality(QualityPreset value)
        {
            RLVisuals.Quality(value);
            road.Quality();
        }

        private void ApplyTheme()
        {
            var sci=world==WorldKind.SciFi;
            sky.GetComponent<MeshRenderer>().enabled=false;
            View.backgroundColor=sci ? ColorFrom("#0A1430") : theme.Sky;
            RLVisuals.Lighting(theme,world);
            skyMaterial.color=Color.white;
            skyMaterial.SetFloat("_SkyMode",sci?0:1);
            skyMaterial.SetColor("_SkyTop",theme.Sky);
            skyMaterial.SetColor("_SkyBottom",theme.Horizon);
            skyMaterial.mainTexture=sci ? nebula : horizon;
            sun.gameObject.SetActive(!sci && theme.Lighting!="night" && theme.Lighting!="overcast");
            sun.localPosition=new Vector3(-63,43,158);sun.localScale=Vector3.one*10;
            sunHalo.gameObject.SetActive(false);
            moon.gameObject.SetActive(!sci&&RLVisuals.Night(theme));
            nightStars.gameObject.SetActive(!sci&&RLVisuals.Night(theme));
            materials["sun"].color=theme.Light;
        }

        public void Advance(float delta,float distance,float lateral,bool boosting)
        {
            Travel=distance;
            if (!sky.gameObject.activeSelf)
            {
                minis.Hide();
                sky.gameObject.SetActive(true);
                ApplyTheme();
            }
            if (spaceCamera)
            {
                if (spaceCamera && !UnityEngine.XR.XRSettings.enabled) View.transform.localRotation=roadLook;
                spaceCamera=false;
            }
            road.Visible(true);
            road.ClearGate();
            gate.Render(road,0,0,false,false,1);
            road.Render(distance,1);
            traffic.gameObject.SetActive(false);
            roadside.Visible(false);
            damageEffects.Hide();
            Car.position=new Vector3(lateral,0,8);
            foreach(var jet in jets)jet.gameObject.SetActive(false);
            Rig.position=new Vector3(0,3.25f,-1);
            Rig.rotation=Quaternion.identity;
            flame.gameObject.SetActive(boosting);
            if(theme!=null)
            {
                if(TrackSchedule.TunnelAt(distance,theme.Id,world,TrackSchedule.Get(theme.Id)))weather.Hide();
                else weather.Render(theme,world,distance,Time.unscaledTime);
            }
        }

        public void RenderRace(RaceSimulation race)
        {
            SetLevel(race.Level);
            if (world!=race.World) SetWorld(race.World);
            Travel=race.Distance;
            var sci=world==WorldKind.SciFi;
            Car.position=new Vector3(race.Lateral,0,8);
            // The drag strip is dead straight, so the car is not yawed by the hidden circuit's bends.
            var heading=race.Drag?0:road.Heading(race.Distance,race.Branch,true);
            var spin=race.ReturnSpin/TunnelBreaker.ReturnSpinDuration*720+(race.Spin>0?(1-race.Spin/1.1f)*360:0);
            handling.Update(race,heading,sci||minis.SpaceVisible,race.Lateral*.78f);
            Car.rotation=Quaternion.Euler(race.InMiniGame||race.Drag?0:road.Pitch(race.Distance,race.Branch),handling.Yaw*Mathf.Rad2Deg+spin,0);
            var maze=race.Entry!=null&&race.Entry.Maze;
            var mazeScale=race.Phase==RacePhase.Maze?MazeRun.CarScale:maze&&race.Phase==RacePhase.TunnelBreakerTravel?Mathf.Lerp(1,MazeRun.CarScale,TunnelBreaker.Transition(!race.BreakerReturning,race.BreakerTravelProgress).x):1;
            Car.localScale=Vector3.one*mazeScale;
            var tunnelOnly=race.OnEntryLane&&!race.Entry.Space&&race.EntryDistance>=race.Entry.BendAt;
            var drag=dragStrip.Render(race);
            var hidden=drag||minis.Render(race,Car)||tunnelOnly;
            var inside=cockpit&&(!race.InMiniGame||race.OnEntryLane);
            player.Root.gameObject.SetActive(!inside&&race.State!=RaceState.Over);
            var hover=sci || minis.SpaceVisible;
            player.Show(0,hover,false,true);
            player.Detail(0);
            player.Pose(handling.Roll,handling.Pitch,handling.Bob+(hover?.12f+.025f*Mathf.Sin(race.VisualTime*3.1f):0));
            player.Spin(race.OnEntryLane?race.Entry.Start+race.EntryDistance:race.Distance,handling.Steer);
            player.Lift(0);
            cars.Blur(Mathf.SmoothStep(0,.85f,Mathf.InverseLerp(6,16,handling.Speed)));
            cars.Brake(Mathf.Clamp01(handling.Pitch/1.1f));
            Shader.SetGlobalFloat(CarScroll,Mathf.Repeat(race.Distance*.02f,1));
            var burn=race.EntryBoost||race.Phase==RacePhase.Maze&&race.Maze.BoostTime>0||!race.InMiniGame && race.Afterburner && race.Recovery<=0;
            flame.gameObject.SetActive(false);
            var width=race.EntryBoost?2.5f:race.FlameWidth;
            var length=race.EntryBoost?(race.Phase==RacePhase.EntryLane?14:18):race.FlameLength;
            for(var i=0;i<jets.Length;i++)
            {
                var jet=jets[i];
                jet.gameObject.SetActive(!inside&&burn);
                if(!jet.gameObject.activeSelf)continue;
                var trail=length*(.98f+.02f*Mathf.Sin(race.VisualTime*32));
                var pipe=cars.Exhaust*ArcadeCars.GTScale;
                jet.localScale=new Vector3(.3f+width*.34f,trail,1);
                jet.localPosition=new Vector3((i==0?-1:1)*pipe.x,pipe.y,pipe.z-trail*.5f);
                jetMaterial.color=race.EntryBoost?(sci?Magenta:Cyan):sci?new Color(.95f,.32f,1,.94f):new Color(.36f,.84f,1,.72f);
            }
            flame.localScale=new Vector3(width,length*(1+.035f*Mathf.Sin(race.VisualTime*30)),width*.73f);
            shield.gameObject.SetActive(!hidden&&!race.OnEntryLane&&race.Shield>0 && (race.Shield>2 || Mathf.Repeat(race.VisualTime,.25f)<.15f));
            road.Visible(!hidden);
            roadside.Visible(!hidden);
            traffic.gameObject.SetActive(!hidden&&!race.OnEntryLane);
            sky.gameObject.SetActive(!hidden||drag);
            if (hidden)
            {
                ghostCar.gameObject.SetActive(false);
                road.RenderEntryOnly(tunnelOnly?race:null);
                road.ClearGate();
                gate.Render(road,0,0,false,false,1);
                sky.GetComponent<MeshRenderer>().enabled=drag;
                sun.gameObject.SetActive(drag&&!sci);
                sunHalo.gameObject.SetActive(drag&&!sci);
                if(drag&&!sci)
                {
                    sun.localPosition=new Vector3(-42,52,180);sun.localScale=Vector3.one*24;
                    materials["sun"].color=ColorFrom("#FFF0A0");
                }
                moon.gameObject.SetActive(false);
                nightStars.gameObject.SetActive(false);
                View.backgroundColor=drag ? theme.Horizon : minis.SpaceVisible ? ColorFrom("#030818") : minis.MazeVisible ? MazeIslandView.Sea : ColorFrom("#0B1722");
                RenderSettings.fogColor=View.backgroundColor;
            }
            else
            {
                sky.GetComponent<MeshRenderer>().enabled=false;
                if (spaceCamera&&!race.OnEntryLane) ApplyTheme();
                if(!sci)skyMaterial.mainTextureOffset=new Vector2(race.VisualTime*.0015f,0);
                UpdateGate(race);
                road.Render(race.Distance,race.Branch,race);
                roadside.Render(race);
                if(!race.OnEntryLane)RenderTraffic(race);
            }
            UpdateSpaceCamera(race);
            RenderRoadHazards(race);
            var tunnel=tunnelOnly||minis.BreakerVisible||race.Phase==RacePhase.TunnelBreakerTravel&&!maze||
                TrackSchedule.TunnelAt(race.Distance,race.Level,world,race.Schedule);
            if(tunnel)weather.Hide();
            else weather.Render(theme,world,race.Distance,race.VisualTime);
            if (cockpit && !race.InMiniGame) Rig.position=Car.position+Vector3.up*1.3f;
            else if(front&&!race.InMiniGame)Rig.position=FrontPosition()-SeatEye;
            else if(drag)Rig.position=new Vector3(handling.CameraX,ChaseHeight,ChaseZ)-SeatEye;
            else if(!spaceCamera)Rig.position=RoadChasePosition();
            // After the cameras have moved, so the discs face the final view.
            if(race.InMiniGame||hidden&&!drag)damageEffects.Hide();
            else damageEffects.Render(race.DamageTier,race.VisualTime,View.transform);
        }

        private float ChaseHeight=>roadRig.y>=10?roadRig.y:roadRig.y>3?3.25f:2.05f;
        private float ChaseZ=>overhead?OverheadCameraZ:roadRig.y>3?-1:CloseCameraZ;
        // Exterior views subtract the resting eye point, so they sit at their designed height in any tracking origin.
        private Vector3 RoadChasePosition()=>
            road.ChasePosition(handling.CameraX,ChaseHeight,ChaseZ)-SeatEye;
        // Just ahead of the nose, following the grade but not the body's cosmetic slip.
        private Vector3 FrontPosition()=>
            Car.position+new Vector3(0,FrontCameraHeight+Car.forward.y*FrontCameraAhead,FrontCameraAhead);
        /// <summary>Downward tilt of the current headset view; menus are level and the race HUD follows it.</summary>
        public Quaternion ViewTilt=>cameraTilt.localRotation;
        public void LevelView()=>cameraTilt.localRotation=Quaternion.identity;

        private void UpdateGate(RaceSimulation race)
        {
            if(gateLevel!=race.Level||race.Distance<lastGate-50){lastGate=-1;gateLevel=race.Level;}
            var found=false;var preview=false;var crossing=false;var at=0f;var ahead=0f;var veil=.48f;
            foreach(var junction in TrackSchedule.Get(race.Level).Junctions)
            {
                var delta=junction.At-race.Distance;
                if(delta<=-24||delta>=170)continue;
                found=true;at=junction.At;ahead=delta;
                var branch=Mathf.Sign(race.Lateral)==junction.Side&&Mathf.Abs(race.Lateral)>=TrackSchedule.Width(junction.At,race.Level)*.5f-.8f;
                var target=branch?junction.Branch:junction.Main;
                var displayed=target;
                if(ahead>0&&displayed!=race.World)
                {
                    if(Mathf.Abs(lastGate-at)<.1f&&gateFrom==race.World&&gateFrom!=gateTo){displayed=gateTo;}
                    else {lastGate=at;gateFrom=race.World;gateTo=displayed;}
                    preview=true;
                    if(target==race.World)veil=.72f;
                }
                if(ahead<=0&&lastGate<0&&race.World==junction.Branch&&junction.Branch!=junction.Main)
                {lastGate=at;gateFrom=junction.Main;gateTo=junction.Branch;}
                if(ahead<=0&&Mathf.Abs(lastGate-at)<.1f&&race.World==gateTo&&gateFrom!=gateTo)crossing=true;
                break;
            }
            if(!found){road.ClearGate();gate.Render(road,0,0,false,false,1);return;}
            gate.Destination(preview?gateTo:race.World);
            road.Gate(race.Distance,preview?gateFrom:race.World,preview?gateTo:race.World,at,preview,veil);
            gate.Render(road,at,ahead,preview,crossing,race.Level);
        }

        private void RenderTraffic(RaceSimulation race)
        {
            var sci=world==WorldKind.SciFi;
            for (var i=0;i<pickups.Length;i++)
            {
                var pickup=race.Pickups[i];
                var icon=pickups[i];
                var marker=icon.transform.parent;
                var ahead=pickup.At-race.Distance;
                var visible=pickup.Active && ahead>-4 && ahead<170;
                marker.gameObject.SetActive(visible);
                if (!visible) continue;
                var name=pickup.Kind switch
                {
                    "speed"=>"Speed", "fire"=>"Fire", "ammo"=>pickup.Missile?"Missile":"Bullet", "shield"=>"Shield",
                    "health"=>"Health", "turbo"=>"Turbo",
                    _=>throw new System.InvalidOperationException("Unknown pickup: "+pickup.Kind)
                };
                icon.sharedMaterial=icons[name][(int)world];
                road.Place(marker,pickup.At,pickup.Lane,1.48f);
                var direction=marker.position-View.transform.position;
                direction.y=0;
                if(direction.sqrMagnitude>.001f)marker.rotation=Quaternion.LookRotation(direction);
            }

            for (var i=0;i<rivals.Length;i++)
            {
                var enemy=race.Enemies[i];
                var rival=rivals[i];
                rival.Root.gameObject.SetActive(enemy.Active);
                if (!enemy.Active) continue;
                rival.Show(enemy.Variant+1,sci,enemy.Flash>0,true);
                road.Place(rival.Root,race.Distance+8-enemy.Z,enemy.X,0,enemy.Branch);
                var at=race.Distance+8-enemy.Z;
                var yaw=road.Heading(at,enemy.Branch)+road.Heading(at,enemy.Branch,true)*.5f+enemy.Steering*.2f;
                rival.Root.rotation=Quaternion.Euler(road.Pitch(at,enemy.Branch),yaw*Mathf.Rad2Deg,0);
                rival.Detail((rival.Root.position-View.transform.position).sqrMagnitude<28*28?1:2);
                rival.Pose(sci?-enemy.Steering*8:enemy.Steering*2.6f,0,sci?.12f+.025f*Mathf.Sin(race.VisualTime*3.1f+i):0);
                rival.Spin(at,enemy.Steering*18);
                rival.Lift(0);
                // Flash three times a second as a warning, then stay lit during the attack.
                var warning=enemy.Move==TrafficMove.Signal&&Mathf.Repeat(enemy.Clock*3,1)<.6f||enemy.Move==TrafficMove.Strike;
                // A tailgater flashes alternate sides; the others show the side they are about to move to.
                var side=enemy.Style==TrafficStyle.Tailgater?Mathf.FloorToInt(enemy.Clock*3)%2*2-1:enemy.Style==TrafficStyle.BrakeChecker?0:-enemy.Side;
                rival.Signal(warning,side);
            }
            var ghostActive=race.GhostVisible&&!race.IsDemo&&race.GhostDistance>race.Distance-5&&race.GhostDistance<race.Distance+170;
            ghostCar.gameObject.SetActive(ghostActive);
            if(ghostActive)
            {
                road.Place(ghostCar,race.GhostDistance,race.GhostLateral,.82f,race.GhostBranch);
                var heading=road.Heading(race.GhostDistance,race.GhostBranch,true);
                ghostCar.rotation=Quaternion.Euler(road.Pitch(race.GhostDistance,race.GhostBranch),heading*Mathf.Rad2Deg,0);
            }
            for (var i=0;i<shots.Length;i++)
            {
                var shot=race.Shots[i];
                var tracer=shots[i];
                tracer.gameObject.SetActive(shot.Active);
                if (!shot.Active) continue;
                tracer.position=road.ProjectilePosition(shot,0);
                var direction=new Vector3(shot.Vx,shot.Vy,shot.Vz);
                tracer.rotation=Quaternion.LookRotation(direction,Vector3.up)*Quaternion.Euler(90,0,0);
                tracer.localScale=cockpit||front?Vector3.one*.55f:Vector3.one;
            }
            for (var i=0;i<hazardRoots.Length;i++)
            {
                var shot=race.EnemyShots[i];
                var root=hazardRoots[i];
                root.gameObject.SetActive(shot.Active);
                if (!shot.Active) continue;
                var bullet=hazardBullets[i];
                var missile=hazardMissiles[i];
                var mine=hazardMines[i];
                bullet.gameObject.SetActive(shot.Kind==0);
                missile.gameObject.SetActive(shot.Kind==1);
                mine.gameObject.SetActive(shot.Kind==2);
                root.position=road.ProjectilePosition(shot,shot.Kind==2?.65f:.15f);
                var previous=shot;
                previous.Position=shot.PreviousPosition;
                var previousWorld=road.ProjectilePosition(previous,shot.Kind==2?.65f:.15f);
                var direction=(root.position-previousWorld);
                if(direction.sqrMagnitude<.0001f)direction=Vector3.forward;
                var ring=root.Find("Mine warning");
                ring.gameObject.SetActive(shot.Kind==2);
                if(shot.Kind==2)
                {
                    var at=race.Distance+8-shot.Z;
                    root.rotation=Quaternion.Euler(road.Pitch(at,shot.Branch),road.Heading(at,shot.Branch,true)*Mathf.Rad2Deg,0);
                    ring.localRotation=Quaternion.Euler(90,0,0);
                    var beacon=mine.Find("Mine light");
                    if(beacon!=null)beacon.gameObject.SetActive(Mathf.Repeat(race.VisualTime*5+i*.37f,1)<.45f);
                }
                else
                {
                    root.rotation=Quaternion.LookRotation(direction.normalized,Vector3.up);
                    if(shot.Kind==1)missile.localRotation=Quaternion.Euler(0,0,Mathf.Clamp(-shot.Vx*7,-32,32));
                }
            }
        }

        private void RenderRoadHazards(RaceSimulation race)
        {
            for(var i=0;i<cyclones.Length;i++)
            {
                var root=cyclones[i];var valid=i<race.Schedule.Cyclones.Count&&race.World==WorldKind.Terra&&!race.InMiniGame;
                root.gameObject.SetActive(valid);
                if(!valid)continue;
                var c=race.Schedule.Cyclones[i];var ahead=c.At-(race.Distance-8);
                root.gameObject.SetActive(ahead>-25&&ahead<140);
                if(!root.gameObject.activeSelf)continue;
                road.Place(root,c.At,c.X(race.Distance-8),0);
                for(var n=0;n<root.childCount;n++)root.GetChild(n).localRotation=Quaternion.Euler(90,0,race.VisualTime*(n%2==0?65:-80)+n*35);
            }
            for(var i=0;i<roadBonuses.Length;i++)
            {
                var root=roadBonuses[i];var at=TrackSchedule.BonusPosition(i,race.Level);var ahead=at-(race.Distance-8);
                root.gameObject.SetActive(ahead>-5&&ahead<125&&!race.InMiniGame&&!race.RoadBonusCollected(i));
                if(!root.gameObject.activeSelf)continue;
                road.Place(root,at,TrackSchedule.BonusSide[i]*(TrackSchedule.Width(at,race.Level)*.5f-1),0);
                root.rotation=Quaternion.LookRotation(root.position-View.transform.position,Vector3.up);
            }
        }

        public void SetCamera(int mode,bool immersive)
        {
            cockpit=mode==ArcadeMenuState.CockpitCamera;
            overhead=mode==ArcadeMenuState.OverheadCamera;
            front=mode==ArcadeMenuState.FrontCamera;
            roadRig=cockpit ? new Vector3(0,1.3f,8) : mode==ArcadeMenuState.ChaseCamera ? new Vector3(0,5.3f,-8) : overhead?new Vector3(0,OverheadCameraHeight,OverheadCameraZ):front?new Vector3(0,FrontCameraHeight,8+FrontCameraAhead):new Vector3(0,2.4f,CloseCameraZ);
            Rig.position=roadRig;
            roadFov=cockpit||front ? 72 : overhead?65:62;
            var xr=UnityEngine.XR.XRSettings.enabled||ArcadeHud.SimulateXr;
            View.orthographic=!immersive;
            if(View.orthographic)View.orthographicSize=ClassicCameraOrthographicSize;
            if(!UnityEngine.XR.XRSettings.enabled)View.fieldOfView=roadFov;
            if(!xr){View.transform.localRotation=Quaternion.Euler(overhead?OverheadPitch:10,0,0);roadLook=View.transform.localRotation;}
            else if(!UnityEngine.XR.XRSettings.enabled)View.transform.localRotation=Quaternion.identity;
            Tilt(1);
            FitSeat();
        }

        private void UpdateSpaceCamera(RaceSimulation race)
        {
            var xr=UnityEngine.XR.XRSettings.enabled;
            if(!spaceCamera)roadLook=View.transform.localRotation;
            Tilt(1);
            var warpEye=new Vector3(0,2.8f,-1.2f);
            if(race.OnEntryLane||race.Phase==RacePhase.SpaceLaunch)
            {
                spaceCamera=true;
                var join=Mathf.SmoothStep(0,1,race.EntryDistance/14);
                if(race.OnEntryLane)
                {
                    var roadPosition=RoadChasePosition();
                    Tilt(1-join);
                    var roadHeading=Car.rotation;
                    road.FollowEntry(race,Car,Rig,cockpit||front);
                    if(front)Rig.position+=Car.up*(FrontCameraHeight-1.3f)+Car.forward*FrontCameraAhead;
                    if(!cockpit)Rig.position-=Rig.rotation*SeatEye;
                    if(!cockpit&&!front&&join<1)
                    {
                        Rig.position=Vector3.Lerp(roadPosition,Rig.position,join);
                        Rig.rotation=Quaternion.Slerp(Quaternion.identity,Rig.rotation,join);
                        Car.rotation=Quaternion.Slerp(roadHeading,Car.rotation,join);
                    }
                }
                else {Tilt(0);Rig.SetPositionAndRotation(warpEye-SeatEye,Quaternion.identity);}
                if(!xr)
                {
                    var load=Mathf.InverseLerp(race.Entry.BoostAt,race.Entry.BoostAt+10,race.EntryDistance);
                    var warp=Mathf.InverseLerp(race.Entry.Gate-6,race.Entry.Gate+12,race.EntryDistance);
                    View.fieldOfView=roadFov+load*5+warp*(race.Entry.Space?17:10);
                    View.transform.localRotation=Quaternion.Slerp(roadLook,Quaternion.Euler((cockpit||front)&&race.OnEntryLane?0:8,0,0),join);
                }
                return;
            }
            Rig.rotation=Quaternion.identity;
            var space=minis.SpaceVisible&&race.Phase!=RacePhase.SpaceLaunch;
            var breaker=race.Phase==RacePhase.TunnelBreaker||race.Phase==RacePhase.TunnelBreakerTravel||race.Phase==RacePhase.Maze;
            var maze=breaker&&race.Entry!=null&&race.Entry.Maze;
            if(!space&&!breaker)
            {
                if(spaceCamera)
                {
                    Rig.position=roadRig;
                    if(!xr){View.transform.localRotation=roadLook;View.fieldOfView=roadFov;}
                    spaceCamera=false;
                }
                return;
            }
            spaceCamera=true;
            Vector3 target;float look,fov,blend;
            if(space)
            {
                target=xr?new Vector3(0,14,-4):new Vector3(0,52,MiniGameViews.ToUnityZ(34,SpaceBattle.PlayerZ));look=MiniGameViews.ToUnityZ(-16,SpaceBattle.PlayerZ);
                blend=race.Phase==RacePhase.SpaceFlight?SpaceBattle.CameraBlend(race.SpaceGame.PhaseTime):1;
                fov=race.Phase==RacePhase.SpaceFlight?60:race.Phase==RacePhase.SpaceBattle?60-5*TunnelBreaker.Smooth(race.SpaceGame.PhaseTime/1.2f):55;
            }
            else
            {
                var progress=race.BreakerTravelProgress;
                target=maze?xr?new Vector3(0,13,-8):new Vector3(0,34,MiniGameViews.CarZ-25):xr?new Vector3(0,9,-6):new Vector3(0,30,MiniGameViews.ToUnityZ(TunnelBreaker.PlayerZ+18,TunnelBreaker.PlayerZ));
                look=maze?MiniGameViews.CarZ+5:MiniGameViews.ToUnityZ(-12,TunnelBreaker.PlayerZ);
                blend=race.Phase==RacePhase.TunnelBreaker||race.Phase==RacePhase.Maze?1:TunnelBreaker.Smooth(race.BreakerReturning?1-progress:Mathf.InverseLerp(.78f,1,progress));fov=55;
            }
            var entering=space?race.Phase==RacePhase.SpaceFlight:!race.BreakerReturning;
            var start=entering?space?warpEye:new Vector3(0,2.05f,MiniGameViews.CarZ-7.3f):roadRig;
            Tilt(entering?blend:1);
            Rig.position=Vector3.Lerp(start,target,blend)-SeatEye;
            if(xr)return;
            var pitch=Mathf.Atan2(target.y,look-target.z)*Mathf.Rad2Deg;
            var startLook=entering?Quaternion.Euler(8,0,0):roadLook;
            View.transform.localRotation=Quaternion.Slerp(startLook,Quaternion.Euler(pitch,0,0),blend);
            View.fieldOfView=Mathf.Lerp(entering?roadFov+(space?22:15):roadFov,fov,blend);
        }

        public void Preview(int level,bool visible)
        {
            if (previewRoot==null)
            {
                if (!visible) return;
                previewRoot=new GameObject("Course preview").transform;
                previewRoot.SetParent(transform,false);
                for(var i=0;i<100;i++)
                    Shape(previewRoot,"Preview road",PrimitiveType.Cube,Mat("preview",Cyan,true),Vector3.zero,new Vector3(.3f,.1f,1));
            }
            previewRoot.gameObject.SetActive(visible);
            if (!visible) return;
            var track=TrackCache.Get(level);
            for (var i=0;i<100;i++)
            {
                var a=track.Position(i/100f*TrackSchedule.Length(level));
                var b=track.Position((i+1)/100f*TrackSchedule.Length(level));
                var mark=previewRoot.GetChild(i);
                mark.position=new Vector3((a.X-30)*.14f,1,(a.Y-30)*.14f+3);
                mark.localScale=new Vector3(.18f,.08f,Mathf.Max(.2f,(b-a).Length*.14f));
                mark.rotation=Quaternion.Euler(0,-Mathf.Atan2(b.X-a.X,b.Y-a.Y)*Mathf.Rad2Deg,0);
            }
        }
    }
}
