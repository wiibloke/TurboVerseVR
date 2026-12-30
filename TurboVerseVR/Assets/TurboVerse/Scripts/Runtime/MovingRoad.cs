using UnityEngine;
using static TurboVerse.ArcadeArt;

namespace TurboVerse
{
    internal sealed class MovingRoad
    {
        private const int Rows = 161, Slots = 30;
        private const float Step = 2.5f, Spacing = 13;
        private readonly Transform road, real, sciFi;
        private readonly Mesh surface = new Mesh { name = "Course surface" };
        private readonly Mesh shoulder = new Mesh { name = "Course shoulders" };
        private readonly Mesh second = new Mesh { name = "Opposite branch" };
        private readonly Mesh terrain = new Mesh { name = "Graded terrain" };
        private readonly MeshRenderer secondRenderer;
        private readonly MeshRenderer roadRenderer;
        private readonly MeshRenderer previewRoad,previewEdges;
        private readonly OpenRoad open,preview;
        private readonly BonusLaneView entryView;
        private BonusLane entry;
        private readonly Transform starField;
        private readonly Vector3[] secondPoints = new Vector3[Rows*2];
        private readonly Vector3[] roadPoints = new Vector3[Rows*2], edgePoints = new Vector3[Rows*4];
        private readonly Vector2[] uvs = new Vector2[Rows*2];
        private readonly Vector3[] terrainPoints = new Vector3[Rows*2];
        private readonly Vector2[] terrainUV = new Vector2[Rows*2];
        private readonly Color[] roadColors=new Color[Rows*2];
        private readonly float[] barrierOffsets=new float[Rows*2];
        private readonly Material asphalt = ArcadeArt.Material(Color.white,true);
        private readonly Material previewAsphalt=ArcadeArt.Material(Color.white,true);
        private readonly Material edges = ArcadeArt.Material(Color.white,true);
        private readonly Material previewBorder=ArcadeArt.Material(Color.white,true);
        private readonly Material ground = ArcadeArt.Material(Color.white,true);
        private readonly Material groveMat = ArcadeArt.Material(Color.white);
        private readonly Material rail=ArcadeArt.Material(ColorFrom("#A8C2CD"),true);
        private readonly Material sciMaterial=ArcadeArt.Material(Color.white,true);
        private readonly Texture2D pavement = RoadTexture(WorldKind.Real), circuits = RoadTexture(WorldKind.SciFi);
        private readonly Transform[] landscape = new Transform[Slots*2], islands = new Transform[Slots], tunnel = new Transform[Slots];
        private readonly Mesh[] clusters = new Mesh[Slots*2];
        private readonly Mesh[] tunnelBays = new Mesh[Slots];
        private readonly Vector3[] tunnelTemplate,tunnelPoints;
        private readonly int[] tunnelSample;
        private readonly float[] tunnelFractions;
        private readonly Vector3[] tunnelCenters,tunnelAcross;
        private TrackDefinition theme;
        private TrackSampler track;
        private WorldKind world;
        private float reference, elevation, offset;
        private int branch;
        private bool gated;
        private float gateAt;
        private WorldKind from,to;

        public MovingRoad(Transform parent)
        {
            road = new GameObject("Road").transform;
            real = new GameObject("Real world").transform;
            sciFi = new GameObject("Sci-fi world").transform;
            road.SetParent(parent,false); real.SetParent(parent,false); sciFi.SetParent(parent,false);
            roadRenderer=ArcadeMesh.Attach(road,"Authored road",surface,asphalt);
            open=new OpenRoad(road,Rows,Slots);
            preview=new OpenRoad(road,Rows,Slots,"Open Road destination");
            previewRoad=ArcadeMesh.Attach(road,"Destination road",surface,previewAsphalt);
            previewRoad.enabled=false;
            secondRenderer=ArcadeMesh.Attach(road,"Other carriageway",second,asphalt);
            second.MarkDynamic();
            second.vertices=secondPoints;
            second.triangles=Strip(1);
            ArcadeMesh.Attach(road,"Authored track edges",shoulder,edges);
            previewEdges=ArcadeMesh.Attach(road,"Destination track edges",shoulder,previewBorder);
            previewEdges.enabled=false;
            surface.MarkDynamic(); shoulder.MarkDynamic();
            surface.vertices = roadPoints;
            shoulder.vertices = edgePoints;
            var normals=new Vector3[Rows*2];for(var i=0;i<normals.Length;i++)normals[i]=Vector3.up;
            surface.normals=normals;second.normals=normals;
            var edgeNormals=new Vector3[Rows*4];for(var i=0;i<edgeNormals.Length;i++)edgeNormals[i]=Vector3.up;
            shoulder.normals=edgeNormals;
            surface.triangles = Strip(1);
            shoulder.triangles = Strip(2);
            var noise = new Texture2D(128,128,TextureFormat.RGBA32,true) { filterMode = FilterMode.Trilinear };
            for (var y=0;y<128;y++)
            for (var x=0;x<128;x++)
            {
                var t = .76f + .23f*Mathf.PerlinNoise(x*.08f,y*.08f) + .16f*Mathf.PerlinNoise(x*.64f,y*.64f);
                noise.SetPixel(x,y,new Color(t,t,t));
            }
            noise.Apply(true,true);
            ground.mainTexture = noise;
            terrain.MarkDynamic();
            terrain.vertices=terrainPoints;
            terrain.triangles=Strip(1);
            ArcadeMesh.Attach(real,"Terrain",terrain,ground);
            groveMat.mainTexture=noise;groveMat.mainTextureScale=Vector2.one*2;
            groveMat.SetFloat("_Cull",0);
            if(RLVisuals.Library!=null){RLVisuals.Detail(groveMat,RLVisuals.Library.Grass,.28f);groveMat.SetTexture("_NormalMap",RLVisuals.Library.GrassNormal);}
            entryView=new BonusLaneView(parent,open.TrackMaterial,open.WallMaterial,groveMat);
            var bore = Tunnel();
            tunnelTemplate=bore.vertices;
            tunnelPoints=new Vector3[tunnelTemplate.Length];
            tunnelSample=new int[tunnelTemplate.Length];
            var fractions=new System.Collections.Generic.List<float>();
            for(var i=0;i<tunnelTemplate.Length;i++)
            {
                var fraction=tunnelTemplate[i].z/Spacing+.5f;
                var sample=fractions.IndexOf(fraction);
                if(sample<0){sample=fractions.Count;fractions.Add(fraction);}
                tunnelSample[i]=sample;
            }
            tunnelFractions=fractions.ToArray();
            tunnelCenters=new Vector3[fractions.Count];
            tunnelAcross=new Vector3[fractions.Count];
            for (var i=0;i<clusters.Length;i++)
            {
                clusters[i] = new Mesh { name = "Roadside grove" };
                landscape[i] = ArcadeMesh.Attach(real,"Grove "+i,clusters[i],groveMat).transform;
                if(i>=Slots)continue;
                islands[i] = ArcadeMesh.Attach(sciFi,"Floating shelf "+i,Island(i),sciMaterial).transform;
                tunnelBays[i]=i==0?bore:Object.Instantiate(bore);
                tunnelBays[i].MarkDynamic();
                tunnel[i] = ArcadeMesh.Attach(real,"Tunnel bay",tunnelBays[i],groveMat).transform;
                tunnel[i].gameObject.SetActive(false);
            }
            var stars = new ArcadeMesh();
            var random = new System.Random(42);
            for (var i=0;i<650;i++)
            {
                var p = new Vector3((float)random.NextDouble()*530-265,(float)random.NextDouble()*240-95,165);
                stars.Box(White,p,Vector3.one*(.13f+(float)random.NextDouble()*.55f));
            }
            starField=ArcadeMesh.Attach(sciFi,"Star field",stars.Bake("Stars"),sciMaterial).transform;
            var guard=new ArcadeMesh();
            for(var side=-1;side<=1;side+=2)
            {
                guard.Box(ColorFrom("#768999"),new Vector3(side*8.6f,.45f,0),new Vector3(.15f,.13f,13));
                guard.Box(ColorFrom("#B6D1DC"),new Vector3(side*8.6f,.74f,0),new Vector3(.14f,.1f,13));
                for(var n=-1;n<=1;n++)guard.Box(ColorFrom("#495F75"),new Vector3(side*8.6f,.38f,n*4.8f),new Vector3(.18f,.76f,.18f));
            }
            var railMesh=guard.Bake("Guardrail");
            for(var i=0;i<Slots;i++)
            {
                var marker=ArcadeMesh.Attach(real,"Guardrail "+i,railMesh,rail).transform;
                rails[i]=marker;
            }
            var library=RLVisuals.Library;
            if(library!=null)
            {
                for(var i=0;i<realProps.Length;i++)
                {
                    realProps[i]=Object.Instantiate(i%3!=2?library.Pine:library.RockCluster,real).transform;
                    realProps[i].localScale=Vector3.one*(i%3!=2?3f:2.2f);
                    sciProps[i]=Object.Instantiate(i%3==0?library.Tower:i%3==1?library.Pylon:library.Crystal,sciFi).transform;
                    sciProps[i].localScale=Vector3.one*(i%3==0?1.7f:2f);
                }
            }
            preview.Visible(false);
        }

        private readonly Transform[] rails=new Transform[Slots];
        private readonly Transform[] realProps=new Transform[8], sciProps=new Transform[8];
        private static readonly float[] Anchors={220,620,1050,1480,1900,2250,2600,2820};

        private static int[] Strip(int bands)
        {
            var triangles = new int[(Rows-1)*6*bands];
            for (var i=0;i<(Rows-1)*bands;i++)
            {
                var v = i*2; var t = i*6; var next = v+bands*2;
                triangles[t]=v; triangles[t+1]=next; triangles[t+2]=v+1;
                triangles[t+3]=v+1; triangles[t+4]=next; triangles[t+5]=next+1;
            }
            return triangles;
        }

        public void SetLevel(TrackDefinition level)
        {
            if (theme==level) return;
            theme=level;
            track=TrackCache.Get(level.Id);
            entry=TrackSchedule.Get(level.Id).Entry;
            entryView.SetLane(entry);
            open.Theme(level);preview.Theme(level);
            ground.color=theme.Ground;
            RLVisuals.Ground(ground,theme);
            if(level.Id==1)
            {
                ground.color=ColorFrom("#DEEEFF");
                ground.SetFloat("_DetailBlend",.21f);
            }
            starField.gameObject.SetActive(level.Id!=1);
            for(var i=0;i<Slots;i++)islands[i].gameObject.SetActive(level.Id!=1);
            for (var i=0;i<clusters.Length;i++) Grove(i).Bake("Roadside grove",clusters[i],textureTerrain:true);
            SetWorld(world);
        }

        public void Quality()
        {
            open.Quality();preview.Quality();
        }

        public void SetWorld(WorldKind value)
        {
            world=value;
            asphalt.mainTexture=world==WorldKind.Real ? pavement : circuits;
            RLVisuals.Road(asphalt,world);
            edges.color=world==WorldKind.Real ? ColorFrom("#89734C") : Cyan;
            open.Visible(true);
            roadRenderer.sharedMaterial=open.Select(world==WorldKind.SciFi);
            secondRenderer.sharedMaterial=roadRenderer.sharedMaterial;
            edges.color=world==WorldKind.Real?ColorFrom("#455979"):ColorFrom("#162369");
            Visible(true);
        }

        public void Visible(bool visible)
        {
            road.gameObject.SetActive(visible);
            real.gameObject.SetActive(visible && (world==WorldKind.Real||gated));
            sciFi.gameObject.SetActive(visible && (world==WorldKind.SciFi||gated));
        }

        public void Gate(float distance,WorldKind origin,WorldKind destination,float at,bool active,float veil)
        {
            gated=active;gateAt=at;from=origin;to=destination;
            Shader.SetGlobalVector("_TVGate",new Vector4(8+track.Frame(at,distance).y,active?1:0,veil,0));
            Shader.SetGlobalColor("_TVGateColor",ColorFrom("#A8E8FF"));
            open.Gate(active?1:0);
            preview.Gate(active?2:0);
            preview.Visible(active);
            previewRoad.enabled=previewEdges.enabled=active;
            asphalt.SetFloat("_TVGateSide",active?1:0);
            previewAsphalt.SetFloat("_TVGateSide",active?2:0);
            edges.SetFloat("_TVGateSide",active?1:0);
            previewBorder.SetFloat("_TVGateSide",active?2:0);
            ground.SetFloat("_TVGateSide",active?(origin==WorldKind.Terra?1:2):0);
            groveMat.SetFloat("_TVGateSide",active?(origin==WorldKind.Terra?1:2):0);
            rail.SetFloat("_TVGateSide",active?(origin==WorldKind.Terra?1:2):0);
            sciMaterial.SetFloat("_TVGateSide",active?(origin==WorldKind.Neon?1:2):0);
            if(active)
            {
                previewAsphalt.mainTexture=destination==WorldKind.Terra?pavement:circuits;
                RLVisuals.Road(previewAsphalt,destination);
                previewBorder.color=destination==WorldKind.Terra?ColorFrom("#455979"):ColorFrom("#162369");
                previewRoad.sharedMaterial=preview.Select(destination==WorldKind.Neon);
                previewRoad.sharedMaterial.SetFloat("_TVGateSide",2);
            }
            Visible(road.gameObject.activeSelf);
        }

        public void ClearGate() => Gate(reference,world,world,reference,false,0);

        private SplitProfile Profile(float at) => TrackSchedule.Profile(at,theme.Id,branch,world);
        private static Vector3 Across(Vector3 frame) => new Vector3(Mathf.Cos(frame.z),0,Mathf.Sin(frame.z));
        private Vector3 Center(Vector3 frame,SplitProfile profile) =>
            TrackSampler.RoadPoint(frame,profile.Offset,offset,profile.Height-elevation);

        private float GroundY(float at,SplitProfile terra)
        {
            // Keep the ground below both decks at an over/under crossing.
            var bottom=terra.Divided?Mathf.Min(terra.Height,TrackSchedule.Profile(at,theme.Id,-branch).Height):terra.Height;
            return bottom-elevation-.13f;
        }

        public Vector3 ProjectilePosition(Projectile shot,float height) =>
            new Vector3(shot.Position.x,shot.Height-elevation+height,16-shot.Position.y);

        public float Heading(float at,int side,bool ahead=false)
        {
            var frame=track.Frame(ahead?at+28:at,ahead?at:reference);
            return -frame.z+TrackSchedule.Heading(at,theme.Id,side);
        }

        public float Pitch(float at,int side)=>-Mathf.Atan(TrackSchedule.Grade(theme.Id,at,side,world))*Mathf.Rad2Deg;

        public Vector3 ChasePosition(float x,float height,float z)
        {
            var at=reference+z-8;
            if(world==WorldKind.Real)
            {
                var overhead=0f;
                foreach(var zone in TrackSchedule.Get(theme.Id).Splits)
                    if(TrackSchedule.Feature(theme.Id,zone.Id)==WorldKind.Real)
                        overhead=Mathf.Max(overhead,Mathf.SmoothStep(0,1,
                            Mathf.Min((at-zone.At+32)/31,(zone.At+zone.Length+33-at)/32)));
                height=Mathf.Lerp(height,Mathf.Min(height,5.2f),overhead);
            }
            return new Vector3(x,Profile(at).Height-elevation+height,z);
        }

        public void Place(Transform obj,float at,float lane,float height,int side=0)
        {
            var frame=track.Frame(at,reference);
            var profile=side==0?Profile(at):TrackSchedule.Profile(at,theme.Id,side,world);
            obj.SetPositionAndRotation(Center(frame,profile)+Vector3.up*height+Across(frame)*lane,
                Quaternion.Euler(0,-frame.z*Mathf.Rad2Deg,0));
        }

        public void FollowEntry(RaceSimulation race,Transform car,Transform rig,bool cockpit)
            =>entryView.Follow(race,car,rig,cockpit);

        private void SetReference(float distance,int side)
        {
            reference=distance; branch=side;
            var here=Profile(reference);
            elevation=here.Height;offset=here.Offset;
        }

        public void RenderEntryOnly(RaceSimulation race)
        {
            if(race!=null)SetReference(race.Distance,race.Branch);
            entryView.Render(this,race);
        }

        public void Render(float distance,int side,RaceSimulation race=null)
        {
            SetReference(distance,side);
            entryView.Render(this,race);
            var fork=entry!=null&&race!=null&&entry.World==world;
            // Sample fixed course stations. The same texel and the same tree pass the car together.
            var first=Mathf.Floor(distance/Step)*Step-40;
            var realVisible=world==WorldKind.Real||gated;
            var splits=TrackSchedule.Get(theme.Id).Splits;
            var divided=false;
            for(var i=0;i<roadColors.Length;i++)roadColors[i]=Color.white;
            for (var i=0;i<Rows;i++)
            {
                var at=first+i*Step;
                var patch=world==WorldKind.Terra?TrackSchedule.Get(theme.Id).PatchAt(at):null;
                var surface=TrackSchedule.SurfaceAt(theme.Id,at,world);
                if(surface=="gravel"||surface=="sand"||surface=="snow"||surface=="ice"||surface=="wet")
                {
                    var tint=surface=="snow"||surface=="ice"?ColorFrom("#DDEFFF"):surface=="gravel"||surface=="sand"?ColorFrom("#D7B07A"):ColorFrom("#91B8D8");
                    roadColors[2*i]=roadColors[2*i+1]=Color.Lerp(Color.white,tint,.55f);
                }
                if(patch.HasValue)
                {
                    var p=patch.Value;
                    var color=p.Kind=="snow"?ColorFrom("#E4F5FF"):p.Kind=="gravel"?ColorFrom("#E2BA82"):p.Kind=="sand"?ColorFrom("#F0C78A"):ColorFrom("#91C9E6");
                    var fade=p.Fade?Mathf.SmoothStep(0,1,Mathf.Min((at-p.At)/8,(p.At+p.Length-at)/8)):1;
                    color=Color.Lerp(Color.white,color,fade);
                    roadColors[2*i]=roadColors[2*i+1]=color;
                }
                var frame=track.Frame(at,reference);
                var profile=Profile(at);
                var center=Center(frame,profile);
                var right=Across(frame);
                if(realVisible)
                {
                    var terra=world==WorldKind.Real?profile:TrackSchedule.Profile(at,theme.Id,side);
                    var groundCenter=TrackSampler.RoadPoint(frame,0,offset,GroundY(at,terra));
                    terrainPoints[2*i]=groundCenter-right*110;
                    terrainPoints[2*i+1]=groundCenter+right*110;
                    terrainUV[2*i]=new Vector2(-5.5f,at/20);
                    terrainUV[2*i+1]=new Vector2(5.5f,at/20);
                }
                var half=profile.Width(at)*.5f;
                var leftEdge=center-right*half;
                var rightEdge=center+right*half;
                var border=profile.Divided?(world==WorldKind.Real?.95f:.28f):2.55f;
                var leftBorder=border;
                var rightBorder=border;
                roadPoints[2*i]=leftEdge; roadPoints[2*i+1]=rightEdge;
                secondPoints[2*i]=secondPoints[2*i+1]=center;
                if(profile.Divided)
                {
                    var other=TrackSchedule.Profile(at,theme.Id,-side,world);
                    var opposite=Center(frame,other);
                    // At the fork, only extend the exposed half to avoid overlapping asphalt.
                    var gap=Mathf.Abs(other.Offset-profile.Offset)-half*2;
                    var clip=profile.Blend<1 ? Mathf.Max(0,-gap) : 0;
                    var onLeft=other.Offset<0 || other.Offset==0 && side>0;
                    secondPoints[2*i]=opposite-right*(half-(onLeft?0:clip));
                    secondPoints[2*i+1]=opposite+right*(half-(onLeft?clip:0));
                    if(profile.Blend<1)
                    {
                        if(onLeft)leftBorder=Mathf.Clamp(gap,0,border);
                        else rightBorder=Mathf.Clamp(gap,0,border);
                    }
                    divided=true;
                }
                uvs[2*i]=new Vector2(0,at/Spacing); uvs[2*i+1]=new Vector2(1,at/Spacing);
                edgePoints[4*i]=leftEdge-right*leftBorder; edgePoints[4*i+1]=leftEdge;
                edgePoints[4*i+2]=rightEdge; edgePoints[4*i+3]=rightEdge+right*rightBorder;
                barrierOffsets[2*i]=leftBorder;barrierOffsets[2*i+1]=rightBorder;
                if(fork&&at>=entry.Start-Step&&at<entry.Start+75)
                {
                    var exitIndex=2*i+(entry.Side>0?1:0);
                    // Leave the side open up to the divider, then bring back the main rail.
                    barrierOffsets[exitIndex]=at<entry.Path[entry.Nose].At?-1:
                        Mathf.Lerp(.28f,border,Mathf.InverseLerp(entry.Start+60,entry.Start+75,at));
                }
            }
            surface.vertices=roadPoints; surface.uv=uvs;surface.colors=roadColors;surface.RecalculateNormals();surface.RecalculateBounds();
            secondRenderer.enabled=divided;
            if(divided){second.vertices=secondPoints;second.uv=uvs;second.colors=roadColors;second.RecalculateNormals();second.RecalculateBounds();}
            shoulder.vertices=edgePoints;shoulder.RecalculateNormals();shoulder.RecalculateBounds();
            open.Render(roadPoints,uvs,track.Tangent(distance),barrierOffsets);
            open.RoadSurface(TrackSchedule.SurfaceAt(theme.Id,distance,world));
            if(gated)preview.Render(roadPoints,uvs,track.Tangent(distance),barrierOffsets);
            if(realVisible)
            {
                terrain.vertices=terrainPoints;terrain.uv=terrainUV;terrain.RecalculateNormals();terrain.RecalculateBounds();
            }
            var start=Mathf.FloorToInt(distance/Spacing)-4;
            for (var n=start;n<start+Slots;n++)
            {
                var slot=(n%Slots+Slots)%Slots;
                var at=n*Spacing;
                var frame=track.Frame(at,distance);
                var rotation=Quaternion.Euler(0,-frame.z*Mathf.Rad2Deg,0);
                var profile=Profile(at);
                var origin=TrackSampler.RoadPoint(frame,profile.Offset,offset,profile.Height-elevation-.12f);
                var terra=world==WorldKind.Real?profile:TrackSchedule.Profile(at,theme.Id,side);
                var groundOrigin=new Vector3(origin.x,GroundY(at,terra),origin.z);
                var opening=fork&&at>=entry.Start-20&&at<=entry.Start+(entry.Space?140:98);
                open.Place(slot,world==WorldKind.Real?groundOrigin:origin,rotation,profile.Width(at)*.5f,track.Curvature(at),profile.Divided,opening?entry.Side:0);
                open.Snow(slot,origin,at-distance);
                if(gated)
                {
                    preview.Place(slot,to==WorldKind.Real?groundOrigin:origin,rotation,profile.Width(at)*.5f,track.Curvature(at),profile.Divided);
                    preview.Snow(slot,origin,at-distance);
                }
                var clearance=Across(frame)*Mathf.Max(0,profile.Width(at)*.5f-8);
                if (world!=WorldKind.Real||gated)
                {
                    islands[slot].gameObject.SetActive(theme.Id!=1&&(!opening||(slot%2==0?-1:1)!=entry.Side));
                    islands[slot].SetPositionAndRotation(origin+(slot%2==0?-clearance:clearance),rotation);
                }
                if(!realVisible)continue;
                landscape[slot].gameObject.SetActive((!opening||entry.Side>0)&&(!profile.Divided||branch<0));
                landscape[slot+Slots].gameObject.SetActive((!opening||entry.Side<0)&&(!profile.Divided||branch>0));
                landscape[slot].SetPositionAndRotation(groundOrigin-clearance,rotation);
                landscape[slot+Slots].SetPositionAndRotation(groundOrigin+clearance,rotation);
                rails[slot].SetPositionAndRotation(origin,rotation);
                rails[slot].gameObject.SetActive(!opening&&(theme.Id%4==0 || profile.Active));
                PlaceTunnel(slot,at,splits,fork&&!entry.Space);
            }
            for(var i=0;i<realProps.Length;i++)
            {
                var at=Anchors[i];var ahead=at-distance;                var outback=theme.Terrain=="outback"||theme.Terrain=="sand";
                var plains=theme.Terrain=="plains";
                var active=theme.Id!=1&&ahead>-45&&ahead<360&&(!outback||i%3==2)&&(!plains||i%2==0);
                if(fork&&at>=entry.Start-12&&at<=entry.Start+140)active=false;
                if(realProps[i]!=null)
                {
                    realProps[i].gameObject.SetActive(active);
                    if(active)
                    {
                        var frame=track.Frame(at,reference);
                        var terra=TrackSchedule.Profile(at,theme.Id,branch);
                        realProps[i].SetPositionAndRotation(TrackSampler.RoadPoint(frame,
                            terra.Offset+(i%2==0?-1:1)*(i%3!=2?18:23),offset,GroundY(at,terra)),
                            Quaternion.Euler(0,-frame.z*Mathf.Rad2Deg,0));
                    }
                }
                if(sciProps[i]!=null)
                {
                    sciProps[i].gameObject.SetActive(active);
                    if(active)Place(sciProps[i],at,(i%2==0?-1:1)*(i%3==0?30:24),i%3==0?-.5f:0);
                }
                if(gated&&active)
                {
                    var gateZ=8+track.Frame(gateAt,distance).y;
                    if(realProps[i]!=null)realProps[i].gameObject.SetActive(from==WorldKind.Terra?realProps[i].position.z<gateZ:realProps[i].position.z>gateZ);
                    if(sciProps[i]!=null)sciProps[i].gameObject.SetActive(from==WorldKind.Neon?sciProps[i].position.z<gateZ:sciProps[i].position.z>gateZ);
                }
            }
        }

        private void PlaceTunnel(int slot,float at,SplitZone[] splits,bool fork)
        {
            var start=at-Spacing*.5f;
            var end=at+Spacing*.5f;
            foreach(var zone in splits)
            {
                if(TrackSchedule.Feature(theme.Id,zone.Id)!=WorldKind.Real)continue;
                var first=Mathf.Max(start,zone.At);
                var last=Mathf.Min(end,zone.At+zone.Length);
                if(fork&&first<entry.Start+68&&last>entry.Start-8)
                {
                    if(first<entry.Start-8)last=entry.Start-8;
                    else first=Mathf.Max(first,entry.Start+68);
                }
                if(first>=last)continue;
                tunnel[slot].gameObject.SetActive(true);
                for(var i=0;i<tunnelFractions.Length;i++)
                {
                    var station=Mathf.Lerp(first,last,tunnelFractions[i]);
                    var frame=track.Frame(station,reference);
                    var profile=TrackSchedule.Profile(station,theme.Id,branch);
                    tunnelCenters[i]=Center(frame,profile);
                    tunnelAcross[i]=Across(frame)*(profile.Width(station)/16);
                }
                for(var i=0;i<tunnelTemplate.Length;i++)
                {
                    var p=tunnelTemplate[i];var sample=tunnelSample[i];
                    tunnelPoints[i]=tunnelCenters[sample]+tunnelAcross[sample]*p.x+Vector3.up*p.y;
                }
                var mesh=tunnelBays[slot];
                mesh.vertices=tunnelPoints;mesh.RecalculateNormals();mesh.RecalculateBounds();
                return;
            }
            tunnel[slot].gameObject.SetActive(false);
        }

        private static void Pine(ArcadeMesh mesh,Vector3 p,float scale,Color leaves)
        {
            mesh.Round(ColorFrom("#755544"),p,Vector3.one*scale,7,(0,.23f),(2.4f,.14f));
            for (var tier=0;tier<3;tier++)
            {
                var r=1.25f-tier*.21f;
                var tint=Color.Lerp(leaves,White,tier*.055f);
                mesh.Round(tint,p+Vector3.up*scale*(1.05f+tier*.85f),Vector3.one*scale,12,
                    (0,r*.79f),(.18f,r),(.78f,r*.65f),(1.94f,.04f));
                for(var branch=0;branch<6;branch++)
                {
                    var a=branch*Mathf.PI/3;
                    var offset=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*r*.66f;
                    mesh.Round(Color.Lerp(tint,ColorFrom("#0C373E"),.25f),p+Vector3.up*scale*(1.4f+tier*.85f)+offset*scale,Vector3.one*scale,6,
                        (0,.03f),(.22f,.19f),(.8f,.025f));
                    mesh.Oval(Color.Lerp(tint,leaves,.25f),p+Vector3.up*scale*(1.1f+tier*.75f)+offset*scale,new Vector3(.32f,.22f,.38f)*scale);
                }
            }
        }

        private ArcadeMesh Grove(int i)
        {
            var mesh=new ArcadeMesh();
            var random=new System.Random(100*theme.Id+i);
            float Range(float min,float max) => Mathf.Lerp(min,max,(float)random.NextDouble());
            var side=i<Slots?-1:1;
            var outback=theme.Terrain=="outback"||theme.Terrain=="sand";
            var plains=theme.Terrain=="plains";
            var coast=theme.Coastal&&(theme.Id==20||side==(theme.Id==18?-1:1));
            {
                var shore=side<0 && theme.River && i%15<4 && !theme.Coastal;
                if (shore)
                {
                    var lake=new Vector3(-26,0,0);
                    if (theme.Beach) mesh.Oval(theme.Sand,lake,new Vector3(14,.09f,12));
                    mesh.Oval(theme.Water,lake,new Vector3(12,.13f,11));
                }
                else
                {
                    if(theme.Id!=1&&!outback&&!plains&&!coast)
                    {
                        Pine(mesh,new Vector3(side*Range(13,21),0,Range(-5,5)),Range(.72f,1.33f),theme.Tree);
                        Pine(mesh,new Vector3(side*Range(24,35),0,Range(-5,5)),Range(.9f,1.6f),theme.Tree);
                    }
                    if (!outback&&!plains&&!coast&&i%3==0)
                    {
                        var sheep=new Vector3(side*Range(15,20),0,5);
                        mesh.Oval(i%2==0 ? White : ColorFrom("#CBAF84"),sheep+Vector3.up*.65f,new Vector3(.69f,.42f,.39f));
                        mesh.Oval(Navy,sheep+new Vector3(.6f,.57f,0),new Vector3(.22f,.25f,.24f));
                        for (var leg=0;leg<4;leg++)
                            mesh.Box(Navy,sheep+new Vector3((leg%2-.5f)*.76f,.26f,(leg/2-.5f)*.43f),new Vector3(.09f,.52f,.09f));
                    }
                }
                if(theme.Id==1)
                {
                    for(var j=0;j<4;j++)
                    {
                        var p=new Vector3(side*Range(13.5f,16),-.16f,j*3-5);
                        var size=new Vector3(Range(1,2),Range(.5f,1.4f),2.4f);
                        mesh.Round(ColorFrom("#5E83BE"),p,size,8,(0,1),(.7f,.75f));
                        mesh.Round(White,p,size,8,(.6f,.87f),(.9f,.62f),(1,.18f));
                    }
                    return mesh;
                }

                if(coast)
                {
                    var a=new Vector3(side*18,.04f,-6);var b=new Vector3(side*75,.04f,-6);
                    var c=new Vector3(side*75,.04f,6);var d=new Vector3(side*18,.04f,6);
                    mesh.Panel(a,b,c,d,theme.Water);
                    mesh.Panel(new Vector3(side*11,.13f,-6),new Vector3(side*20,.13f,-6),new Vector3(side*20,.13f,6),new Vector3(side*11,.13f,6),theme.Sand);
                    Palm(mesh,new Vector3(side*16,0,-3),1.4f);Palm(mesh,new Vector3(side*21,0,3),1.1f);
                    if(i%3==0)House(mesh,new Vector3(side*29,0,0),1.4f);
                }
                if(outback)
                {
                    var mesa=new Vector3(side*(28+i%4*6),0,(i%2==0?-3:3));
                    if(theme.Id==4)
                    {
                        mesh.Box(Color.Lerp(theme.Hill,theme.Sand,.3f),mesa+Vector3.up*3,new Vector3(7,6,8));
                        mesh.Box(theme.Hill,mesa+Vector3.up*7,new Vector3(5,2.4f,6));
                        mesh.Mountain(theme.Hill,mesa+Vector3.right*side*10,new Vector3(8,6,9),i);
                    }
                    else if(theme.Id==5)
                    {
                        mesh.Mountain(theme.Hill,mesa,new Vector3(10,13,9),i);
                        mesh.Mountain(Color.Lerp(theme.Hill,theme.Sand,.4f),mesa+Vector3.right*side*9,new Vector3(6,8,7),i+2);
                        mesh.Box(theme.Sand,mesa+Vector3.up*2,new Vector3(3,4,3));
                    }
                    else
                    {
                        mesh.Mountain(theme.Hill,mesa,new Vector3(9,15,10),i);
                        mesh.Mountain(Color.Lerp(theme.Hill,theme.Sky,.32f),mesa+Vector3.right*side*9,new Vector3(5,9,7),i+3);
                        if(i%3==0)mesh.Box(ColorFrom("#6EE8FF"),mesa+Vector3.up*6,new Vector3(.32f,5,.32f));
                    }
                }
                if(theme.Id==3&&i%4==0)
                {
                    var rock=new Vector3(side*29,0,2);
                    mesh.Mountain(theme.Hill,rock,new Vector3(6,9,7),i);
                    for(var n=0;n<3;n++)mesh.Oval(ColorFrom("#67DCD6"),new Vector3(side*(14+n*1.2f),.7f,-3+n*.8f),new Vector3(.4f,.22f,.4f));
                }
                if(plains&&i%4==0)
                {
                    mesh.Oval(theme.Hill,new Vector3(side*24,0,0),new Vector3(14,.6f,8));
                    mesh.Oval(theme.Ground,new Vector3(side*18,0,4),new Vector3(8,.3f,5));
                }
                var bush=new Vector3(side*Range(11.8f,13.5f),.24f,Range(-5,5));
                for (var tuft=0;tuft<3;tuft++)
                    mesh.Oval(Color.Lerp(theme.Tree,theme.Ground,.62f),bush+Vector3.right*(tuft-.9f)*.6f,new Vector3(.65f,Range(.4f,.73f),.6f));
                for (var stone=0;stone<4;stone++)
                    mesh.Oval(theme.Hill,new Vector3(side*Range(10.8f,11.8f),0,Range(-6,6)),Vector3.one*Range(.1f,.28f));
                if (i%4==0&&!outback&&!coast||theme.Terrain=="mountain"&&i%2==0)
                {
                    var hill=new Vector3(side*Range(64,83),-.4f,0);
                    var size=new Vector3(26,plains?Range(3,6):Range(9,18),27);
                    mesh.Mountain(theme.Hill,hill,size,i*.7f);
                    var snow=theme.Terrain=="snow"||theme.Id==1||theme.Id==6||theme.Id==13;
                    if(snow)mesh.Mountain(Color.Lerp(theme.Hill,White,.62f),hill+Vector3.up*size.y*.64f,new Vector3(size.x*.42f,size.y*.42f,size.z*.42f),i*.7f);
                }
            }
            return mesh;
        }

        private static void Palm(ArcadeMesh mesh,Vector3 p,float scale)
        {
            mesh.Round(ColorFrom("#886344"),p,Vector3.one*scale,7,(0,.22f),(2,.16f),(5,.08f));
            for(var i=0;i<7;i++)
            {
                var a=i*Mathf.PI*2/7;var dir=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var tip=p+Vector3.up*4.4f*scale+dir*3.4f*scale;
                var mid=p+Vector3.up*5.3f*scale+dir*1.8f*scale;
                var across=new Vector3(-dir.z,0,dir.x)*.45f*scale;
                mesh.Panel(p+Vector3.up*5*scale,mid+across,tip,mid-across,ColorFrom(i%2==0?"#45BD7C":"#238D61"));
            }
        }
        private static void House(ArcadeMesh mesh,Vector3 p,float scale)
        {
            mesh.Box(ColorFrom("#E7D7B1"),p+Vector3.up*1.5f*scale,new Vector3(4,3,3)*scale);
            mesh.Box(ColorFrom("#397A83"),p+new Vector3(0,3.2f*scale,0),new Vector3(4.6f,.45f,3.6f)*scale);
            mesh.Box(ColorFrom("#153E61"),p+new Vector3(0,1.6f*scale,1.52f*scale),new Vector3(1.2f,1.2f,.08f)*scale);
            mesh.Box(ColorFrom("#F5E6B0"),p+new Vector3(1.3f*scale,1.8f*scale,1.52f*scale),new Vector3(.7f,.8f,.08f)*scale);
        }

        private static Mesh Island(int i)
        {
            var mesh=new ArcadeMesh();
            var side=i%2==0 ? -1 : 1;
            var p=new Vector3(side*(19+i%5*4),-1-i%3,0);
            var size=new Vector3(7+i%4,1,7);
            mesh.Round(ColorFrom("#0C1B30"),p,size,9,(-8,.4f),(-4,.62f));
            mesh.Round(ColorFrom("#142B48"),p,size,9,(-4,.67f),(-2,.84f));
            mesh.Round(ColorFrom("#1B3553"),p,size,9,(-2,.88f),(-.24f,1));
            mesh.Round(Cyan,p,size,9,(-.25f,1),(-.12f,1));
            mesh.Round(ColorFrom("#1D3556"),p,size,9,(-.12f,1),(0,.96f));
            for(var shelf=0;shelf<3;shelf++)
                mesh.Box(ColorFrom("#315A82"),p+new Vector3(0,-2.3f-shelf*1.7f,0),new Vector3(8-shelf*1.4f,.15f,7-shelf*1.3f));
            mesh.Box(ColorFrom("#62E9FF"),p+new Vector3(0,.08f,6.4f),new Vector3(7,.1f,.12f));
            if (i%3==0)
                mesh.Round(ColorFrom("#C588FF"),p,Vector3.one,5,(0,.04f),(3,1.6f),(7,.04f));
            else if (i%3==1)
            {
                mesh.Round(ColorFrom("#305999"),p,Vector3.one,8,(0,1.6f),(5,.8f),(7,.3f));
                for (var y=1;y<=5;y+=2) mesh.Round(Cyan,p,Vector3.one,8,(y,1.7f-y*.16f),(y+.13f,1.7f-y*.16f));
                if(i%2==0)
                {
                    for(var x=-1;x<=1;x+=2)
                    {
                        var tower=p+new Vector3(x*2,0,0);
                        mesh.Box(ColorFrom("#385F91"),tower+Vector3.up*2,new Vector3(1.2f,4,1.4f));
                        mesh.Box(ColorFrom("#6CDCEB"),tower+Vector3.up*3.95f,new Vector3(1.4f,.15f,1.6f));
                        for(var y=1;y<4;y++)mesh.Box(Cyan,tower+new Vector3(0,y,0.72f),new Vector3(.7f,.16f,.04f));
                    }
                }
            }
            else for (var j=-1;j<=1;j++) Pine(mesh,p+new Vector3(j*2,0,j%2),.79f,ColorFrom("#82F2DF"));
            return mesh.Bake("Neon mesa");
        }

        private static Mesh Tunnel()
        {
            var mesh=new ArcadeMesh();
            var stone=ColorFrom("#344960");
            void Strip(float x0,float y0,float x1,float y1)
            {
                for(var i=0;i<6;i++)
                {
                    var a=Spacing*(i/6f-.5f);
                    var b=Spacing*((i+1)/6f-.5f);
                    mesh.Panel(new Vector3(x0,y0,a),new Vector3(x1,y1,a),
                        new Vector3(x1,y1,b),new Vector3(x0,y0,b),stone);
                }
            }
            Strip(9,7.775f,-9,7.775f);
            Strip(-9,8.225f,9,8.225f);
            for (var side=-1;side<=1;side+=2)
            {
                Strip(side*9,-.5f,side*9,8.225f);
                mesh.Box(ColorFrom("#8296A2"),new Vector3(side*8.52f,4,0),new Vector3(.4f,8,.6f));
                mesh.Box(Cyan,new Vector3(side*8.25f,6,0),new Vector3(.24f,.25f,4));
            }
            return mesh.Bake("Tunnel");
        }
    }
}
