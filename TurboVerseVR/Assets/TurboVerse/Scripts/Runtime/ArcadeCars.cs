using UnityEngine;
using static TurboVerse.ArcadeArt;

namespace TurboVerse
{
    internal sealed class ArcadeCars
    {
        private readonly Mesh[] bodies = new Mesh[4];
        private readonly Mesh wheels, hover, enemyHover;
        private readonly Material finish = ArcadeArt.Material(Color.white);
        private readonly Material flash = ArcadeArt.Material(Color.white,true);
        private readonly Material shadow = ArcadeArt.Material(new Color(0,0,.04f,.65f),true,true);
        private readonly Material lamps = ArcadeArt.Material(new Color(.74f,.92f,1,.53f),true,true);
        private readonly Material cyanGlow = ArcadeArt.Material(new Color(.1f,.91f,1,.64f),true,true);
        private readonly Material redGlow = ArcadeArt.Material(new Color(1,.08f,.16f,.6f),true,true);

        public ArcadeCars()
        {
            finish.SetFloat("_Gloss",.75f);
            finish.SetFloat("_Rim",.32f);
            bodies[0] = Body(ColorFrom("#173D60"),0);
            bodies[1] = Body(ColorFrom("#577DFF"),1);
            bodies[2] = Body(ColorFrom("#BA60F5"),2);
            bodies[3] = Body(ColorFrom("#FFCF43"),3);
            var tires = new ArcadeMesh();
            var pods = new ArcadeMesh();
            var rivals = new ArcadeMesh();
            for (var side = -1; side <= 1; side += 2)
            for (var axis = -1; axis <= 1; axis += 2)
            {
                var z = axis*1.15f;
                var center = new Vector3(side*1.06f,.45f,z);
                tires.Disc(ColorFrom("#10131B"),center,.43f,.34f);
                center.x = side*1.24f;
                tires.Disc(ColorFrom("#99AABB"),center,.32f,.045f);
                center.x = side*1.27f;
                tires.Disc(ColorFrom("#293441"),center,.265f,.025f);
                tires.Box(ColorFrom("#E93145"),center + new Vector3(side*.018f,0,.17f),new Vector3(.04f,.21f,.09f));
                for (var i = 0; i < 5; i++)
                {
                    var angle = i*72f;
                    var offset = Quaternion.Euler(angle,0,0)*Vector3.up*.14f;
                    tires.Box(White,center + offset + Vector3.right*(side*.045f),new Vector3(.05f,.3f,.05f),angle);
                }
                tires.Disc(Navy,center + Vector3.right*(side*.075f),.1f,.04f);
                var pod = new Vector3(side*1.1f,.38f,z);
                pods.Round(Cyan,pod,Vector3.one,12,(-.14f,.31f),(.09f,.27f),(.14f,.21f));
                rivals.Round(ColorFrom("#FF405F"),pod,Vector3.one,12,(-.14f,.31f),(.09f,.27f),(.14f,.21f));
            }
            wheels = tires.Bake("Alloys and brakes");
            hover = pods.Bake("Cyan hover pods");
            enemyHover = rivals.Bake("Red hover pods");
            var gradient = new Texture2D(64,64,TextureFormat.RGBA32,false) { wrapMode=TextureWrapMode.Clamp };
            for (var y=0;y<64;y++)
            for (var x=0;x<64;x++)
            {
                var r = new Vector2(x-31.5f,y-31.5f).magnitude/32;
                gradient.SetPixel(x,y,new Color(1,1,1,Mathf.SmoothStep(1,0,r)));
            }
            gradient.Apply(false,true);
            shadow.mainTexture = lamps.mainTexture = cyanGlow.mainTexture = redGlow.mainTexture = gradient;
            LoadGT();
        }

        private static Mesh Body(Color paint,int variant)
        {
            var mesh = new ArcadeMesh();
            var dark = ColorFrom("#111A29");
            var trim = ColorFrom("#C8D8E3");
            var accent = variant==2 ? Gold : variant==3 ? ColorFrom("#FF6B45") : Cyan;
            mesh.Loft(paint,(-2.05f,.8f,.48f,.82f),(-1.75f,.98f,.5f,.96f),(-1.2f,1.1f,.48f,1.08f),
                (-.25f,1.04f,.48f,1.06f),(.8f,1.08f,.48f,1.08f),(1.55f,1.02f,.48f,1.02f),(2.05f,.72f,.42f,.72f));
            mesh.Loft(ColorFrom("#0C213B"),(-.83f,.76f,1.02f,1.08f),(-.4f,.58f,1.08f,1.62f),
                (.3f,.61f,1.08f,1.62f),(.78f,.78f,1.02f,1.08f));
            mesh.Loft(ColorFrom("#557596"),(-.58f,.58f,1.37f,1.41f),(-.4f,.52f,1.57f,1.63f));
            mesh.Loft(paint,(-.42f,.6f,1.58f,1.66f),(-.08f,.64f,1.6f,1.71f),(.25f,.62f,1.58f,1.68f));
            mesh.Box(dark,new Vector3(0,.4f,0),new Vector3(1.85f,.18f,3.5f));
            mesh.Box(dark,new Vector3(0,.42f,-2.02f),new Vector3(1.66f,.15f,.28f));
            mesh.Box(dark,new Vector3(0,.59f,-2.05f),new Vector3(1.26f,.15f,.08f));
            mesh.Box(dark,new Vector3(0,.39f,2.02f),new Vector3(1.65f,.12f,.28f));
            for(var i=-2;i<=2;i++)
                mesh.Box(dark,new Vector3(i*.14f,.32f,-2.08f),new Vector3(.04f,.18f,.34f));
            for(var i=0;i<3;i++)
                mesh.Box(dark,new Vector3(0,1.08f,-1.02f-i*.13f),new Vector3(1.25f,.04f,.07f));
            for (var side=-1;side<=1;side+=2)
            {
                mesh.Box(paint,new Vector3(side*.94f,1.08f,.48f),new Vector3(.28f,.07f,.09f));
                mesh.Oval(paint,new Vector3(side*1.04f,1.12f,.48f),new Vector3(.16f,.07f,.1f));
                mesh.Oval(White,new Vector3(side*.68f,.85f,1.84f),new Vector3(.3f,.12f,.16f));
                mesh.Oval(ColorFrom("#FF294B"),new Vector3(side*.67f,.82f,-1.92f),new Vector3(.3f,.1f,.15f));
                mesh.Box(ColorFrom("#FFA384"),new Vector3(side*.65f,.84f,-2.06f),new Vector3(.35f,.04f,.04f));
                mesh.Box(ColorFrom("#FF5269"),new Vector3(side*.69f,.89f,-2.08f),new Vector3(.38f,.055f,.045f));
                mesh.Box(ColorFrom("#FFB0A5"),new Vector3(side*.72f,.91f,-2.11f),new Vector3(.3f,.025f,.025f));
                mesh.Box(Color.Lerp(paint,White,.28f),new Vector3(side*.84f,1.06f,-1.04f),new Vector3(.12f,.06f,.76f));
                mesh.Box(trim,new Vector3(side*.86f,1.04f,-.1f),new Vector3(.09f,.08f,.65f));
                mesh.Box(dark,new Vector3(side*1.02f,.46f,-.15f),new Vector3(.18f,.12f,2.3f));
                mesh.Box(accent,new Vector3(side*1.11f,.5f,-.15f),new Vector3(.04f,.05f,2.1f));
                mesh.Box(dark,new Vector3(side*1.05f,.74f,-.6f),new Vector3(.08f,.23f,.55f));
                mesh.Box(trim,new Vector3(side*.47f,.45f,-2.15f),new Vector3(.25f,.18f,.14f));
                mesh.Box(dark,new Vector3(side*.47f,.45f,-2.23f),new Vector3(.18f,.12f,.04f));
                if (variant!=2) mesh.Box(dark,new Vector3(side*.72f,1.1f,-1.62f),new Vector3(.12f,.43f,.15f));
            }
            if (variant!=2) mesh.Loft(paint,(-1.87f,1.08f,1.3f,1.41f),(-1.47f,1.05f,1.27f,1.36f));
            mesh.Box(accent,new Vector3(0,1.08f,-1.16f),new Vector3(variant==2 ? 1.1f : .21f,.03f,.65f));
            return mesh.Bake("Supercar "+variant);
        }

        // GT: modelled in Blender (Tools/Blender/turboverse_gt.py) and shaded by TurboVerse/Car,
        // which reads the paint/accent/glow/lamp/glass/metal/rubber zone from the vertex alpha.
        public const float GTScale=.88f,WheelRadius=.37f;
        private static readonly string[] HubNames={"Wheel FL","Wheel FR","Wheel RL","Wheel RR"};
        private static readonly string[] Paints={"#0A4BF2","#E3201B","#7B1FF2","#FFB000"};
        private static readonly string[] Accents={"#FF5A14","#F4F7FF","#33E8FF","#141820"};
        private static readonly string[] Glows={"#33E8FF","#FF3B4E","#FF3B4E","#FF3B4E"};
        private static readonly string[] Stripes={"#F4F7FF","","#33E8FF","#141820"};
        private readonly Vector3[] hubs=new Vector3[4];
        private readonly Material[] gtPaint=new Material[8],gtFlash=new Material[8];
        private Mesh gtBody,gtNear,gtFar,gtWheel,gtWheelFar,gtCaliper,gtPod,blurDisc;
        private Material gtShadow,blur;
        public Vector3 Exhaust {get;private set;}

        private void LoadGT()
        {
            var kit=Resources.Load<GameObject>("Cars/RL_TurboverseGT");
            if(kit==null)throw new System.InvalidOperationException("Missing Resources/Cars/RL_TurboverseGT.fbx; regenerate it with Tools/Blender/turboverse_gt.py.");
            Mesh Part(string name)
            {
                var part=kit.transform.Find(name);
                var filter=part!=null?part.GetComponent<MeshFilter>():null;
                if(filter==null||filter.sharedMesh==null)throw new System.InvalidOperationException("RL_TurboverseGT has no mesh "+name);
                return filter.sharedMesh;
            }
            Vector3 Mount(string name)
            {
                var part=kit.transform.Find(name);
                if(part==null)throw new System.InvalidOperationException("RL_TurboverseGT has no mount "+name);
                return part.localPosition;
            }
            gtBody=Part("Body");gtNear=Part("BodyLOD1");gtFar=Part("BodyLOD2");
            gtWheel=Part("Wheel");gtWheelFar=Part("WheelLOD");gtCaliper=Part("Caliper");gtPod=Part("HoverPod");
            hubs[0]=Mount("Wheel_FL");hubs[1]=Mount("Wheel_FR");hubs[2]=Mount("Wheel_RL");hubs[3]=Mount("Wheel_RR");
            Exhaust=Mount("Exhaust_R");
            var shader=Resources.Load<Shader>("Cars/RL_Car");
            if(shader==null)throw new System.InvalidOperationException("Missing Resources/Cars/RL_Car.shader");
            for(var world=0;world<2;world++)
            for(var variant=0;variant<4;variant++)
            {
                var paint=new Material(shader){name=$"GT {(world==0?"alpine":"orbital")} {variant}",enableInstancing=true};
                paint.SetColor("_Paint",ColorFrom(Paints[variant]));
                paint.SetColor("_Accent",ColorFrom(Accents[variant]));
                paint.SetColor("_Glow",ColorFrom(Glows[variant]));
                paint.SetFloat("_StripeWidth",Stripes[variant].Length>0?.055f:0);
                if(Stripes[variant].Length>0)paint.SetColor("_Stripe",ColorFrom(Stripes[variant]));
                var sci=world==1;
                paint.SetColor("_Sky",ColorFrom(sci?"#3A1A8C":"#5E8FD8"));
                paint.SetColor("_Horizon",ColorFrom(sci?"#FF5FD6":"#DCEBFF"));
                paint.SetColor("_Ground",ColorFrom(sci?"#0B0820":"#23282E"));
                paint.SetColor("_Streak",ColorFrom(sci?"#33E8FF":"#FFFFFF"));
                paint.SetColor("_Sun",ColorFrom(sci?"#C9D8FF":"#FFF1DC"));
                paint.SetColor("_FogTint",ColorFrom(sci?"#512C9B":"#9FCBFC"));
                gtPaint[world*4+variant]=paint;
                var flash=new Material(paint){name=paint.name+" hit"};
                flash.SetFloat("_Flash",1);
                gtFlash[world*4+variant]=flash;
            }
            gtShadow=ArcadeArt.Material(new Color(0,.005f,.02f,1),true,true);
            gtShadow.mainTexture=ShadowTexture();
            blur=ArcadeArt.Material(new Color(1,1,1,.7f),true,true);
            blur.mainTexture=BlurTexture();
            blurDisc=Disc(.166f,.262f,40);
            turnLeft=Signals(-1);turnRight=Signals(1);brakeLights=Signals(0);
            amber=ArcadeArt.Material(new Color(1,.6f,.04f,1),true,true);
            red=ArcadeArt.Material(new Color(1,.06f,.04f,1),true,true);
            amber.mainTexture=red.mainTexture=shadow.mainTexture;
        }

        private Mesh turnLeft,turnRight,brakeLights;
        private Material amber,red;

        // Warning lights for a rival about to attack: lamps visible from behind and beside it, and a pool of
        // light on the road showing which way it will go, which also reads from the overhead camera.
        private static Mesh Signals(int side)
        {
            var vertices=new System.Collections.Generic.List<Vector3>();
            var uv=new System.Collections.Generic.List<Vector2>();
            var triangles=new System.Collections.Generic.List<int>();
            void Glow(Vector3 centre,Vector3 across,Vector3 up)
            {
                var v=vertices.Count;
                vertices.AddRange(new[]{centre-across-up,centre+across-up,centre+across+up,centre-across+up});
                uv.AddRange(new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up});
                triangles.AddRange(new[]{v,v+2,v+1,v,v+3,v+2});
            }
            if(side==0)
            {
                for(var x=-1;x<=1;x+=2)Glow(new Vector3(x*.72f,.82f,-2.4f),Vector3.right*.85f,Vector3.up*.6f);
                Glow(new Vector3(0,.07f,-3.9f),Vector3.right*1.7f,Vector3.forward*1.9f);
            }
            else
            {
                foreach(var z in new[]{-2.4f,2.3f})Glow(new Vector3(side*.95f,.85f,z),Vector3.right*.8f,Vector3.up*.65f);
                Glow(new Vector3(side*1.2f,.85f,0),Vector3.forward*1.5f,Vector3.up*.5f);
                Glow(new Vector3(side*2.5f,.07f,0),Vector3.right*1.5f,Vector3.forward*3);
            }
            var mesh=new Mesh{name=side==0?"Brake warning":"Turn signal"};
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);
            var colors=new Color[vertices.Count];for(var i=0;i<colors.Length;i++)colors[i]=Color.white;
            mesh.colors=colors;mesh.RecalculateBounds();mesh.RecalculateNormals();
            return mesh;
        }

        private Material Paint(int variant,bool sciFi,bool hit)=>(hit?gtFlash:gtPaint)[(sciFi?4:0)+variant];

        public void Blur(float amount)=>blur.color=new Color(1,1,1,Mathf.Clamp01(amount));

        public void Brake(float amount)
        {
            gtPaint[0].SetFloat("_Brake",amount);
            gtPaint[4].SetFloat("_Brake",amount);
        }

        // Car-space size of the contact shadow quad: a soft halo about half a metre past the sills, nose and tail.
        private static readonly Vector2 ShadowSize=new Vector2(4.4f,7f);

        // Soft footprint of the body with darker tyre patches, so the car reads as sitting on the asphalt.
        // The falloff is square-rooted because blending is linear: a plain ramp all but vanishes on dark asphalt.
        private Texture2D ShadowTexture()
        {
            const int w=64,h=128;
            var texture=new Texture2D(w,h,TextureFormat.RGBA32,false){name="GT contact shadow",wrapMode=TextureWrapMode.Clamp};
            for(var y=0;y<h;y++)
            for(var x=0;x<w;x++)
            {
                var p=new Vector2(((x+.5f)/w-.5f)*ShadowSize.x,((y+.5f)/h-.5f)*ShadowSize.y);
                var body=Mathf.Sqrt(1-Edge(-.45f,1f,Box(p,new Vector2(1.05f,2.3f),.7f)));
                var tyres=0f;
                for(var i=0;i<4;i++)
                    tyres=Mathf.Max(tyres,1-Edge(-.06f,.12f,Box(p-new Vector2(hubs[i].x,hubs[i].z),new Vector2(.14f,.22f),.08f)));
                texture.SetPixel(x,y,new Color(1,1,1,Mathf.Max(body*.94f,tyres)));
            }
            texture.Apply(false,true);
            return texture;
        }

        private static float Edge(float from,float to,float x)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(from,to,x));

        private static float Box(Vector2 p,Vector2 half,float radius)
        {
            var q=new Vector2(Mathf.Abs(p.x)-half.x+radius,Mathf.Abs(p.y)-half.y+radius);
            return new Vector2(Mathf.Max(q.x,0),Mathf.Max(q.y,0)).magnitude+Mathf.Min(Mathf.Max(q.x,q.y),0)-radius;
        }

        // Rotationally symmetric smear of the ten-spoke rim; it fades in with speed over the spinning wheel.
        // The hub stays clear and the smear translucent, so the centre lock and spokes still flicker through.
        private static Texture2D BlurTexture()
        {
            const int size=128;
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,true){name="GT wheel blur",wrapMode=TextureWrapMode.Clamp};
            var gunmetal=new Color(.17f,.2f,.24f);
            var metal=new Color(.66f,.7f,.76f);
            for(var y=0;y<size;y++)
            for(var x=0;x<size;x++)
            {
                var d=new Vector2((x+.5f)/size-.5f,(y+.5f)/size-.5f);
                var r=d.magnitude*2;
                var light=.5f+.5f*Mathf.Clamp01(d.y*2+.35f);
                var lip=Edge(.88f,.93f,r);
                var c=Color.Lerp(gunmetal,metal,.08f+.05f*Mathf.Sin(r*48)+lip*.35f);
                c*=.75f+.35f*light;
                c.a=Edge(.16f,.3f,r)*(1-Edge(.96f,1,r))*Mathf.Lerp(.62f,.42f,lip);
                texture.SetPixel(x,y,c);
            }
            texture.Apply(true,true);
            return texture;
        }

        private static Mesh Disc(float x,float radius,int segments)
        {
            var vertices=new Vector3[segments+1];
            var uv=new Vector2[segments+1];
            var colors=new Color32[segments+1];
            var triangles=new int[segments*3];
            vertices[0]=new Vector3(x,0,0);uv[0]=new Vector2(.5f,.5f);colors[0]=new Color32(255,255,255,255);
            for(var i=0;i<segments;i++)
            {
                var a=i*Mathf.PI*2/segments;
                vertices[i+1]=new Vector3(x,Mathf.Sin(a)*radius,Mathf.Cos(a)*radius);
                uv[i+1]=new Vector2(.5f+Mathf.Cos(a)*.5f,.5f+Mathf.Sin(a)*.5f);
                colors[i+1]=colors[0];
                triangles[i*3]=0;triangles[i*3+1]=i+1;triangles[i*3+2]=(i+1)%segments+1;
            }
            var mesh=new Mesh{name="GT wheel blur",vertices=vertices,uv=uv,colors32=colors,triangles=triangles};
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public sealed class Model
        {
            private static readonly Vector3 LegacyScale=new Vector3(.8f,.84f,.85f);
            private static readonly Vector3 Pivot=new Vector3(0,.42f,0);
            private readonly MeshFilter body, drive;
            private readonly MeshRenderer renderer;
            private readonly MeshRenderer gear;
            private readonly MeshRenderer contact;
            private readonly Transform coachwork,shade,rig;
            private readonly MeshRenderer signal;
            private readonly MeshFilter signalShape;
            private readonly Transform[] headlights=new Transform[2];
            private readonly Transform[] knuckles=new Transform[4],rims=new Transform[4];
            private readonly MeshFilter[] tyres=new MeshFilter[4];
            private readonly MeshRenderer[] parts=new MeshRenderer[12];
            private readonly GameObject[] blurs=new GameObject[4];
            private readonly ArcadeCars cars;
            private int variant=-1,detail;
            private bool sciFi,hit,open;
            private float angle,rolled=float.NaN;
            public readonly Transform Root;

            public Model(ArcadeCars cars,Transform parent,int variant)
            {
                this.cars = cars;
                Root = new GameObject("Supercar").transform;
                Root.SetParent(parent,false);
                Root.localScale = LegacyScale;
                renderer = ArcadeMesh.Attach(Root,"Coachwork",cars.bodies[variant],cars.finish);
                body = renderer.GetComponent<MeshFilter>();
                coachwork=renderer.transform;
                gear=ArcadeMesh.Attach(Root,"Running gear",cars.wheels,cars.finish);
                drive = gear.GetComponent<MeshFilter>();
                var shape = Shape(Root,"Contact shadow",PrimitiveType.Quad,cars.shadow,new Vector3(0,.04f,0),new Vector3(4,5.5f,1));
                contact=shape.GetComponent<MeshRenderer>();
                shade=shape.transform;
                shade.localRotation = Quaternion.Euler(90,0,0);
                if (variant==0)
                {
                    for (var side=-1;side<=1;side+=2)
                    {
                        var beam = Shape(Root,"Headlight",PrimitiveType.Quad,cars.lamps,new Vector3(side*1.5f,.54f,9),new Vector3(2.6f,14,1));
                        beam.transform.localRotation = Quaternion.Euler(88,side*6,0);
                        headlights[(side+1)/2]=beam.transform;
                    }
                }
                rig=new GameObject("Wheels").transform;
                rig.SetParent(gear.transform,false);
                for(var i=0;i<4;i++)
                {
                    var hub=new GameObject(HubNames[i]).transform;
                    hub.SetParent(rig,false);
                    hub.localPosition=cars.hubs[i];
                    // Left wheels are mirrored, not turned round, so their calipers stay behind the axle and they spin the same way.
                    knuckles[i]=new GameObject("Knuckle").transform;
                    knuckles[i].SetParent(hub,false);
                    knuckles[i].localScale=new Vector3(i%2==0?-1:1,1,1);
                    parts[i]=ArcadeMesh.Attach(knuckles[i],"Rim",cars.gtWheel,cars.gtPaint[0]);
                    rims[i]=parts[i].transform;
                    tyres[i]=parts[i].GetComponent<MeshFilter>();
                    parts[4+i]=ArcadeMesh.Attach(knuckles[i],"Caliper",cars.gtCaliper,cars.gtPaint[0]);
                    blurs[i]=ArcadeMesh.Attach(knuckles[i],"Blur",cars.blurDisc,cars.blur).gameObject;
                    parts[8+i]=ArcadeMesh.Attach(hub,"Pod",cars.gtPod,cars.gtPaint[0]);
                }
                rig.gameObject.SetActive(false);
                signal=ArcadeMesh.Attach(Root,"Attack signal",cars.turnLeft,cars.amber);
                signalShape=signal.GetComponent<MeshFilter>();
                signal.gameObject.SetActive(false);
            }

            /// <summary>Shows the turn signal on one side (-1 or 1), or brake lights (0), while lit.</summary>
            public void Signal(bool lit,int side)
            {
                signal.gameObject.SetActive(lit);
                if(!lit)return;
                signalShape.sharedMesh=side==0?cars.brakeLights:side<0?cars.turnLeft:cars.turnRight;
                signal.sharedMaterial=side==0?cars.red:cars.amber;
            }

            public void Show(int variant,bool sciFi,bool hit,bool open=false)
            {
                if(variant==this.variant&&sciFi==this.sciFi&&hit==this.hit&&open==this.open)return;
                this.variant=variant;this.sciFi=sciFi;this.hit=hit;this.open=open;
                if(variant==0)foreach(var beam in headlights)beam.gameObject.SetActive(!open);
                rig.gameObject.SetActive(open);
                gear.enabled=!open;
                if(!open)
                {
                    Root.localScale=LegacyScale;
                    body.sharedMesh=cars.bodies[variant];
                    drive.sharedMesh = sciFi ? (variant==0 ? cars.hover : cars.enemyHover) : cars.wheels;
                    contact.sharedMaterial = sciFi ? (variant==0 ? cars.cyanGlow : cars.redGlow) : cars.shadow;
                    renderer.sharedMaterial = hit ? cars.flash : cars.finish;
                    shade.localPosition=new Vector3(0,.04f,0);
                    shade.localScale=new Vector3(4,5.5f,1);
                    coachwork.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
                    gear.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
                    return;
                }
                Root.localScale=Vector3.one*GTScale;
                var paint=cars.Paint(variant,sciFi,hit);
                renderer.sharedMaterial=paint;
                foreach(var part in parts)part.sharedMaterial=paint;
                contact.sharedMaterial=sciFi?(variant==0?cars.cyanGlow:cars.redGlow):cars.gtShadow;
                shade.localScale=sciFi?new Vector3(2.6f,4.6f,1):new Vector3(ShadowSize.x,ShadowSize.y,1);
                ApplyDetail();
            }

            // 0 = player hero mesh, 1 = nearby rival, 2 = distant rival (no calipers or blur, 224-triangle wheels).
            public void Detail(int level)
            {
                if(level==detail)return;
                detail=level;
                if(open)ApplyDetail();
            }

            private void ApplyDetail()
            {
                body.sharedMesh=detail==0?cars.gtBody:detail==1?cars.gtNear:cars.gtFar;
                for(var i=0;i<4;i++)
                {
                    tyres[i].sharedMesh=detail<2?cars.gtWheel:cars.gtWheelFar;
                    parts[i].gameObject.SetActive(!sciFi);
                    parts[4+i].gameObject.SetActive(!sciFi&&detail<2);
                    blurs[i].SetActive(!sciFi&&detail<2);
                    parts[8+i].gameObject.SetActive(sciFi);
                }
            }

            // Body roll/pitch (degrees) and lift (model units) act on the sprung body only; the wheels stay on
            // the road. In Sci-Fi the hover pods bank with the body.
            public void Pose(float roll,float pitch,float lift)
            {
                var rotation=Quaternion.Euler(pitch,0,roll);
                var offset=Pivot-rotation*Pivot+Vector3.up*lift;
                coachwork.SetLocalPositionAndRotation(offset,rotation);
                if(sciFi)gear.transform.SetLocalPositionAndRotation(offset,rotation);
                else gear.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            }

            // Rolls the wheels by the road distance covered and turns the fronts by steer degrees. Each frame's
            // spin is capped below half a spoke pitch so the rims never strobe backwards under the blur disc.
            public void Spin(float travelled,float steer)
            {
                var delta=float.IsNaN(rolled)?0:(travelled-rolled)/(WheelRadius*GTScale)*Mathf.Rad2Deg;
                rolled=travelled;
                angle=Mathf.Repeat(angle+Mathf.Clamp(delta,-14,14),360);
                var spin=Quaternion.Euler(angle,0,0);
                for(var i=0;i<4;i++)rims[i].localRotation=spin;
                knuckles[0].localRotation=knuckles[1].localRotation=Quaternion.Euler(0,steer,0);
            }

            // Keeps the contact shadow on the road while the car is airborne, shrinking it with height.
            public void Lift(float height)
            {
                if(!open)return;
                var spread=1/(1+Mathf.Max(0,height)*.18f);
                shade.localPosition=new Vector3(0,.045f-height/GTScale,0);
                shade.localScale=sciFi?new Vector3(2.6f*spread,4.6f*spread,1):new Vector3(ShadowSize.x*spread,ShadowSize.y*spread,1);
            }
        }
    }
}
